using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.DataProtection;
using System.Security.Cryptography.X509Certificates;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Spre.Persistence;

internal static class RecoveryBundleTool
{
    private static readonly byte[] Magic = Encoding.ASCII.GetBytes("SPREBUNDLE1");
    private const int Limit = 256 * 1024 * 1024;
    internal static async Task<int> RunAsync(string[] args)
    {
        if ((args[0] == "bundle-backup" && args.Length != 3) || (args[0] == "bundle-restore" && args.Length != 5))
        {
            Console.Error.WriteLine("Usage: bundle-backup <manifest.json> <new-backup.sprebundle> | bundle-restore <backup.sprebundle> <new-directory> <recovery-admin-id> <temporary-password-file>");
            return 2;
        }
        var passphraseFile = Environment.GetEnvironmentVariable("SPRE_BACKUP_PASSPHRASE_FILE");
        string? phrase;
        try
        {
            if (!string.IsNullOrEmpty(passphraseFile) && new FileInfo(passphraseFile).Length > 4096)
                throw new IOException();
            phrase = !string.IsNullOrEmpty(passphraseFile) ? File.ReadAllText(passphraseFile).TrimEnd('\r', '\n') :
                Environment.GetEnvironmentVariable("SPRE_BACKUP_PASSPHRASE");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine("Cannot read the recovery passphrase file."); return 2;
        }
        if (string.IsNullOrEmpty(phrase) || phrase.Length < 20)
        {
            Console.Error.WriteLine("A strong independent backup passphrase is required."); return 2;
        }
        var output = Path.GetFullPath(args[2]);
        if (File.Exists(output) || Directory.Exists(output)) { Console.Error.WriteLine("Output must be a new path."); return 2; }
        var parent = Path.GetDirectoryName(output)!;
        if (!Directory.Exists(parent) || new DirectoryInfo(parent).LinkTarget is not null)
        { Console.Error.WriteLine("Output parent must be an existing non-linked private directory."); return 2; }
        var temporary = Path.Combine(parent, $".spre-bundle-{Guid.NewGuid():N}");
        Directory.CreateDirectory(temporary);
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(temporary, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        var createdOutput = false;
        var stage = "configuration";
        try
        {
            if (args[0] == "bundle-backup")
            {
                var manifest = JsonSerializer.Deserialize<BundleManifest>(await File.ReadAllTextAsync(args[1]), JsonOptions)
                    ?? throw new InvalidDataException();
                stage = "snapshot";
                var snapshot = Path.Combine(temporary, "snapshot.db");
                using (var source = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = manifest.DatabasePath, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString()))
                using (var target = new SqliteConnection($"Data Source={snapshot};Pooling=False"))
                { source.Open(); target.Open(); source.BackupDatabase(target); }
                if (new FileInfo(snapshot).Length > 128 * 1024 * 1024) throw new InvalidDataException("Snapshot exceeds tested bundle size.");
                using (var check = Context(snapshot))
                    if (!await check.Members.AnyAsync() || !(await check.Database.GetAppliedMigrationsAsync()).Any()) throw new InvalidDataException("Not a migrated enterprise database.");
                var keyDirectory = new DirectoryInfo(manifest.KeyRingPath);
                stage = "key_assets";
                if (keyDirectory.LinkTarget is not null) throw new InvalidDataException("Linked key directory refused.");
                var files = keyDirectory.GetFiles("key-*.xml");
                if (files.Length is < 1 or > 128) throw new InvalidDataException("Invalid key-ring size.");
                var keys = new List<BundleKeyFile>();
                foreach (var file in files)
                {
                    if (file.LinkTarget is not null || file.Length > 1024 * 1024) throw new InvalidDataException("Invalid key file.");
                    if ((await File.ReadAllTextAsync(file.FullName)).Contains("DpapiXmlDecryptor", StringComparison.Ordinal))
                        throw new InvalidDataException("Portable recovery requires a certificate-protected key ring.");
                    keys.Add(new BundleKeyFile(file.Name, await File.ReadAllBytesAsync(file.FullName)));
                }
                stage = "asset_verification";
                await VerifyRecoveryAssetsAsync(snapshot, manifest.KeyRingPath, manifest.ProtectionCertificatePath, manifest.ProtectionCertificatePasswordFile);
                var bundle = new RecoveryBundle(1, await File.ReadAllBytesAsync(snapshot), keys,
                    await ReadBoundedAsync(manifest.ProtectionCertificatePath, 4 * 1024 * 1024),
                    await ReadBoundedAsync(manifest.ProtectionCertificatePasswordFile, 4096), manifest.PublicOrigin);
                var bytes = JsonSerializer.SerializeToUtf8Bytes(bundle, JsonOptions);
                try
                {
                    stage = "encryption";
                    if (bytes.Length > Limit) throw new InvalidDataException("Bundle exceeds size limit.");
                    var encrypted = Encrypt(bytes, phrase);
                    await using (var stream = new FileStream(output, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        createdOutput = true;
                        await stream.WriteAsync(encrypted);
                        stream.Flush(flushToDisk: true);
                    }
                    if (!OperatingSystem.IsWindows())
                        File.SetUnixFileMode(output, UnixFileMode.UserRead | UnixFileMode.UserWrite);
                }
                finally { CryptographicOperations.ZeroMemory(bytes); Clear(bundle); }
                Console.WriteLine("Encrypted application recovery bundle created. Keep its passphrase independently.");
            }
            else
            {
                stage = "decryption";
                if (!Guid.TryParse(args[3], out var recoveryAdminId)) throw new InvalidDataException("Invalid recovery administrator ID.");
                var temporaryPassword = (await File.ReadAllTextAsync(args[4])).TrimEnd('\r', '\n');
                if (temporaryPassword.Length is < 15 or > 1024) throw new InvalidDataException("Invalid temporary password.");
                var file = new FileInfo(args[1]);
                if (file.Length < Magic.Length + 44 || file.Length > Limit + Magic.Length + 44) throw new InvalidDataException("Invalid bundle size.");
                var bytes = Decrypt(await File.ReadAllBytesAsync(args[1]), phrase);
                RecoveryBundle bundle;
                try { bundle = JsonSerializer.Deserialize<RecoveryBundle>(bytes, JsonOptions) ?? throw new InvalidDataException(); }
                finally { CryptographicOperations.ZeroMemory(bytes); }
                try
                {
                    if (bundle.Version != 1 || bundle.Keys.Count is < 1 or > 128 || bundle.Database.Length > 128 * 1024 * 1024 ||
                        bundle.ProtectionCertificate.Length > 4 * 1024 * 1024 || bundle.ProtectionPassword.Length > 4096)
                        throw new InvalidDataException("Invalid bundle content.");
                    var databasePath = Path.Combine(temporary, "database.db");
                    stage = "lockdown";
                    await File.WriteAllBytesAsync(databasePath, bundle.Database);
                    await LockDownRestoreAsync(databasePath, recoveryAdminId, temporaryPassword);
                    var keyPath = Path.Combine(temporary, "keys"); Directory.CreateDirectory(keyPath);
                    foreach (var key in bundle.Keys)
                    {
                        if (key.Name != Path.GetFileName(key.Name) || !key.Name.StartsWith("key-", StringComparison.Ordinal) ||
                            !key.Name.EndsWith(".xml", StringComparison.Ordinal) || key.Contents.Length > 1024 * 1024)
                            throw new InvalidDataException("Invalid key-file name.");
                        await WritePrivateAsync(Path.Combine(keyPath, key.Name), key.Contents);
                    }
                    await WritePrivateAsync(Path.Combine(temporary, "protection.pfx"), bundle.ProtectionCertificate);
                    await WritePrivateAsync(Path.Combine(temporary, "protection-password"), bundle.ProtectionPassword);
                    await File.WriteAllTextAsync(Path.Combine(temporary, "recovery.json"), JsonSerializer.Serialize(new {
                        previousPublicOrigin = bundle.PublicOrigin, requiresReconciliation = true, allDevicesRevoked = true,
                        otherMembersSuspended = true, recoveryAdminRequiresPasswordChangeAndMfaEnrollment = true }, JsonOptions));
                }
                finally { Clear(bundle); }
                Directory.Move(temporary, output);
                Console.WriteLine("Application bundle restored under lockdown. Recovery administrator must change the temporary password and enroll MFA. Reconcile users, rules and assignments before reactivation.");
            }
            return 0;
        }
        catch (Exception error) when (error is IOException or InvalidDataException or JsonException or CryptographicException or
            InvalidOperationException or SqliteException or DbUpdateException)
        {
            Console.Error.WriteLine($"Recovery operation failed ({stage}): {error.GetType().Name}.");
            if (createdOutput && File.Exists(output)) File.Delete(output);
            return 1;
        }
        finally
        {
            if (Directory.Exists(temporary) && Path.GetDirectoryName(Path.GetFullPath(temporary)) == parent &&
                Path.GetFileName(temporary).StartsWith(".spre-bundle-", StringComparison.Ordinal)) Directory.Delete(temporary, recursive: true);
        }
    }

    private static async Task LockDownRestoreAsync(string path, Guid adminId, string temporaryPassword)
    {
        using var db = Context(path);
        await db.Database.OpenConnectionAsync();
        using (var integrity = db.Database.GetDbConnection().CreateCommand())
        {
            integrity.CommandText = "PRAGMA integrity_check";
            if (integrity.ExecuteScalar()?.ToString() != "ok") throw new InvalidDataException("SQLite integrity failed.");
        }
        var admin = await db.Members.SingleOrDefaultAsync(m => m.Id == adminId && m.Role == 1 && m.State != 3)
            ?? throw new InvalidDataException("Designated recovery administrator is unavailable.");
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.Sessions.ExecuteDeleteAsync(); await db.LoginChallenges.ExecuteDeleteAsync();
        await db.DeviceCeremonies.ExecuteDeleteAsync(); await db.ManagedOperations.ExecuteDeleteAsync();
        await db.RecoveryCodes.ExecuteDeleteAsync();
        await db.Devices.ExecuteUpdateAsync(setters => setters.SetProperty(d => d.State, 2));
        await db.Members.Where(m => m.Id != adminId && m.State != 3).ExecuteUpdateAsync(setters => setters.SetProperty(m => m.State, 2));
        await db.Mfa.Where(m => m.MemberId == adminId).ExecuteDeleteAsync();
        admin.State = 0; admin.MustChangePassword = true; admin.TemporaryPasswordExpiresUtc = DateTimeOffset.UtcNow.AddHours(24);
        admin.PasswordHash = new PasswordHasher<MemberRow>().HashPassword(admin, temporaryPassword);
        db.Audit.Add(new AuditRow { Id = Guid.NewGuid(), OrganizationId = admin.OrganizationId, ActorId = Guid.Empty,
            TargetId = adminId, Action = "system.restore_lockdown", Result = "success", OccurredAtUtc = DateTimeOffset.UtcNow });
        await db.SaveChangesAsync(); await transaction.CommitAsync();
    }
    private static EnterpriseDbContext Context(string path) => new(new DbContextOptionsBuilder<EnterpriseDbContext>()
        .UseSqlite(new SqliteConnectionStringBuilder { DataSource = path, Mode = SqliteOpenMode.ReadWrite, Pooling = false }.ToString()).Options);
    private static async Task<byte[]> ReadBoundedAsync(string path, int maximum)
    {
        var info = new FileInfo(path);
        if (info.LinkTarget is not null || info.Length > maximum) throw new InvalidDataException("Invalid recovery asset.");
        return await File.ReadAllBytesAsync(path);
    }
    private static async Task VerifyRecoveryAssetsAsync(string databasePath, string keysPath, string certificatePath, string passwordPath)
    {
        var certificatePassword = (await File.ReadAllTextAsync(passwordPath)).TrimEnd('\r', '\n');
        if (OperatingSystem.IsWindows() && (certificatePassword.Length > 32 ||
            certificatePassword.Any(character => !IsAsciiLetterOrDigit(character))))
            throw new InvalidDataException("Protection certificate password must use at most 32 ASCII letters or digits on Windows.");
        using var certificate = X509CertificateLoader.LoadPkcs12FromFile(certificatePath,
            certificatePassword, OperatingSystem.IsWindows() ? X509KeyStorageFlags.MachineKeySet : X509KeyStorageFlags.EphemeralKeySet);
        if (!certificate.HasPrivateKey) throw new InvalidDataException("Protection certificate has no private key.");
        var provider = DataProtectionProvider.Create(new DirectoryInfo(keysPath), builder => builder
            .SetApplicationName("SPR Enterprise").UnprotectKeysWithAnyCertificate(certificate).DisableAutomaticKeyGeneration());
        try
        {
            using var db = Context(databasePath);
            foreach (var row in await db.ProtectedPasskeys.AsNoTracking().ToListAsync())
            {
                var protector = provider.CreateProtector("SPR.Passkey.v1", row.OrganizationId.ToString("N"), row.Id.ToString("N"));
                var privateBytes = protector.Unprotect(Convert.FromBase64String(row.ProtectedPrivateKey));
                using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
                try
                {
                    try { key.ImportECPrivateKey(privateBytes, out _); }
                    catch (CryptographicException) { key.ImportPkcs8PrivateKey(privateBytes, out _); }
                }
                finally { CryptographicOperations.ZeroMemory(privateBytes); }
                if (!key.ExportSubjectPublicKeyInfo().SequenceEqual(row.PublicKey)) throw new InvalidDataException("Recovery key does not match its public key.");
            }
            foreach (var row in await db.Mfa.AsNoTracking().ToListAsync())
            {
                _ = provider.CreateProtector("SPR.Mfa.Secret.v1").Unprotect(row.ProtectedSecret);
            }
        }
        finally { if (provider is IDisposable disposable) disposable.Dispose(); }
    }
    private static async Task WritePrivateAsync(string path, byte[] bytes)
    {
        await using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None)) await stream.WriteAsync(bytes);
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
    }

    private static bool IsAsciiLetterOrDigit(char character) =>
        character is >= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= '0' and <= '9';

    private static byte[] Encrypt(byte[] plaintext, string phrase)
    {
        var salt = RandomNumberGenerator.GetBytes(16); var nonce = RandomNumberGenerator.GetBytes(12);
        var key = Rfc2898DeriveBytes.Pbkdf2(phrase, salt, 600_000, HashAlgorithmName.SHA256, 32);
        try
        {
            var output = new byte[Magic.Length + 44 + plaintext.Length];
            Magic.CopyTo(output, 0); salt.CopyTo(output, Magic.Length); nonce.CopyTo(output, Magic.Length + 16);
            using var cipher = new AesGcm(key, 16);
            cipher.Encrypt(nonce, plaintext, output.AsSpan(Magic.Length + 44), output.AsSpan(Magic.Length + 28, 16), output.AsSpan(0, Magic.Length + 28));
            return output;
        }
        finally { CryptographicOperations.ZeroMemory(key); }
    }
    private static byte[] Decrypt(byte[] input, string phrase)
    {
        if (!input.AsSpan(0, Magic.Length).SequenceEqual(Magic)) throw new InvalidDataException("Invalid bundle format.");
        var key = Rfc2898DeriveBytes.Pbkdf2(phrase, input.AsSpan(Magic.Length, 16), 600_000, HashAlgorithmName.SHA256, 32);
        var plaintext = new byte[input.Length - Magic.Length - 44];
        try
        {
            using var cipher = new AesGcm(key, 16);
            cipher.Decrypt(input.AsSpan(Magic.Length + 16, 12), input.AsSpan(Magic.Length + 44),
                input.AsSpan(Magic.Length + 28, 16), plaintext, input.AsSpan(0, Magic.Length + 28));
            return plaintext;
        }
        catch { CryptographicOperations.ZeroMemory(plaintext); throw; }
        finally { CryptographicOperations.ZeroMemory(key); }
    }
    private static void Clear(RecoveryBundle bundle)
    {
        CryptographicOperations.ZeroMemory(bundle.Database); CryptographicOperations.ZeroMemory(bundle.ProtectionCertificate);
        CryptographicOperations.ZeroMemory(bundle.ProtectionPassword); foreach (var key in bundle.Keys) CryptographicOperations.ZeroMemory(key.Contents);
    }
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private sealed record BundleManifest(string DatabasePath, string KeyRingPath, string ProtectionCertificatePath, string ProtectionCertificatePasswordFile, string PublicOrigin);
    private sealed record BundleKeyFile(string Name, byte[] Contents);
    private sealed record RecoveryBundle(int Version, byte[] Database, List<BundleKeyFile> Keys, byte[] ProtectionCertificate, byte[] ProtectionPassword, string PublicOrigin);
}
