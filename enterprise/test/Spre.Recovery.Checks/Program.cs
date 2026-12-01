using System.Diagnostics;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Spre.Persistence;

var root = Path.Combine(Path.GetTempPath(), $"spre-recovery-{Guid.NewGuid():N}"); Directory.CreateDirectory(root);
var source = Path.Combine(root, "source.db"); var keys = Path.Combine(root, "keys"); Directory.CreateDirectory(keys);
var pfx = Path.Combine(root, "protection.pfx"); var pfxPasswordFile = Path.Combine(root, "protection-password");
var tempPasswordFile = Path.Combine(root, "temporary-password");
// Windows' PFX importer rejects slash-containing passwords; use a portable hex secret.
// Keep the synthetic certificate password within the portable Windows PFX policy.
var certificatePassword = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
var temporaryPassword = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
var phrase = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
var orgId = Guid.NewGuid(); var adminId = Guid.NewGuid(); var employeeId = Guid.NewGuid(); var credentialId = Guid.NewGuid();
var publicKey = Array.Empty<byte>(); var assertions = 0;
try
{
    using var rsa = RSA.Create(2048);
    var request = new CertificateRequest("CN=SPRE-Synthetic-Recovery", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
    using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddDays(1));
    await File.WriteAllBytesAsync(pfx, certificate.Export(X509ContentType.Pfx, certificatePassword));
    await File.WriteAllTextAsync(pfxPasswordFile, certificatePassword);
    await File.WriteAllTextAsync(tempPasswordFile, temporaryPassword);
    var provider = DataProtectionProvider.Create(new DirectoryInfo(keys), builder => builder.SetApplicationName("SPR Enterprise").ProtectKeysWithCertificate(certificate));
    using (var db = Context(source))
    {
        await EnterpriseDatabase.InitializeAsync(db);
        db.Organizations.Add(new OrganizationRow { Id = orgId, Name = "Synthetic organization" });
        foreach (var id in new[] { adminId, employeeId }) db.Members.Add(new MemberRow { Id = id, OrganizationId = orgId,
            Username = "synthetic-" + id.ToString("N"), PasswordHash = "synthetic-unused-hash", State = 1, Role = id == adminId ? 1 : 0 });
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256); publicKey = key.ExportSubjectPublicKeyInfo();
        var privateBytes = key.ExportECPrivateKey();
        string encrypted;
        try { encrypted = Convert.ToBase64String(provider.CreateProtector("SPR.Passkey.v1", orgId.ToString("N"), credentialId.ToString("N")).Protect(privateBytes)); }
        finally { CryptographicOperations.ZeroMemory(privateBytes); }
        db.Credentials.Add(new CredentialRow { Id = credentialId, OrganizationId = orgId, CreatorId = employeeId, RelyingPartyId = "example.test", AccountLabel = "Synthetic account", State = 1 });
        db.ProtectedPasskeys.Add(new ProtectedPasskeyRow { Id = credentialId, OrganizationId = orgId, PublicKey = publicKey,
            ProtectedPrivateKey = encrypted, WebAuthnCredentialId = "synthetic-public-id", UserHandle = RandomNumberGenerator.GetBytes(16), UserName = "synthetic@example.test" });
        db.Assignments.Add(new AssignmentRow { OrganizationId = orgId, CredentialId = credentialId, MemberId = employeeId });
        db.Mfa.Add(new MfaRow { MemberId = adminId, OrganizationId = orgId, Enabled = true,
            ProtectedSecret = provider.CreateProtector("SPR.Mfa.Secret.v1").Protect("synthetic-unused-secret") });
        db.Sessions.Add(new SessionRow { Id = Guid.NewGuid(), MemberId = adminId, OrganizationId = orgId,
            TokenHash = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)), ExpiresAtUnixSeconds = DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds(), MfaVerified = true });
        db.RecoveryCodes.Add(new RecoveryCodeRow { MemberId = adminId, CodeHash = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)) });
        await db.SaveChangesAsync();
    }
    if (provider is IDisposable oldProvider) oldProvider.Dispose();
    var manifest = Path.Combine(root, "manifest.json");
    await File.WriteAllTextAsync(manifest, JsonSerializer.Serialize(new { databasePath = source, keyRingPath = keys,
        protectionCertificatePath = pfx, protectionCertificatePasswordFile = pfxPasswordFile, publicOrigin = "https://company.example.test" }));
    var archive = Path.Combine(root, "backup.sprebundle"); var restored = Path.Combine(root, "restored");
    Check(await Run(["bundle-backup", manifest, archive]) == 0, "application bundle created");
    Check(await Run(["bundle-restore", archive, restored, adminId.ToString(), tempPasswordFile]) == 0, "application bundle restored");
    using (var db = Context(Path.Combine(restored, "database.db")))
    {
        Check(!await db.Sessions.AnyAsync() && !await db.RecoveryCodes.AnyAsync(), "sessions and old recovery codes invalidated");
        var admin = await db.Members.SingleAsync(m => m.Id == adminId);
        Check(admin.State == 0 && admin.MustChangePassword &&
            new PasswordHasher<MemberRow>().VerifyHashedPassword(admin, admin.PasswordHash, temporaryPassword) != PasswordVerificationResult.Failed,
            "designated administrator requires a new initial password");
        Check(!await db.Mfa.AnyAsync(m => m.MemberId == adminId), "recovery administrator must enroll new MFA");
        Check((await db.Members.SingleAsync(m => m.Id == employeeId)).State == 2, "other members remain suspended for reconciliation");
        Check(await db.Assignments.AnyAsync(a => a.MemberId == employeeId && a.CredentialId == credentialId), "organization assets and assignments preserved");
        using var restoredCertificate = X509CertificateLoader.LoadPkcs12FromFile(Path.Combine(restored, "protection.pfx"),
            await File.ReadAllTextAsync(Path.Combine(restored, "protection-password")), OperatingSystem.IsWindows()
                ? X509KeyStorageFlags.MachineKeySet : X509KeyStorageFlags.EphemeralKeySet);
        var recoveredProvider = DataProtectionProvider.Create(new DirectoryInfo(Path.Combine(restored, "keys")), builder => builder
            .SetApplicationName("SPR Enterprise").UnprotectKeysWithAnyCertificate(restoredCertificate).DisableAutomaticKeyGeneration());
        try
        {
            var row = await db.ProtectedPasskeys.SingleAsync();
            var bytes = recoveredProvider.CreateProtector("SPR.Passkey.v1", orgId.ToString("N"), credentialId.ToString("N"))
                .Unprotect(Convert.FromBase64String(row.ProtectedPrivateKey));
            using var privateKey = ECDsa.Create();
            try
            {
                try { privateKey.ImportECPrivateKey(bytes, out _); }
                catch (CryptographicException) { privateKey.ImportPkcs8PrivateKey(bytes, out _); }
            }
            finally { CryptographicOperations.ZeroMemory(bytes); }
            using var verifier = ECDsa.Create(); verifier.ImportSubjectPublicKeyInfo(publicKey, out _);
            var data = RandomNumberGenerator.GetBytes(32);
            Check(verifier.VerifyData(data, privateKey.SignData(data, HashAlgorithmName.SHA256), HashAlgorithmName.SHA256),
                "restored protected key signs correctly with recovered protection assets");
        }
        finally { if (recoveredProvider is IDisposable disposable) disposable.Dispose(); }
    }
    var wrong = Path.Combine(root, "wrong");
    Check(await Run(["bundle-restore", archive, wrong, adminId.ToString(), tempPasswordFile], "incorrect-independent-passphrase") != 0 && !Directory.Exists(wrong), "wrong passphrase cannot publish restored assets");
    Console.WriteLine($"SPRE application recovery checks passed ({assertions} assertions). Synthetic data only.");
}
finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }

EnterpriseDbContext Context(string path) => new(new DbContextOptionsBuilder<EnterpriseDbContext>().UseSqlite($"Data Source={path};Pooling=False").Options);
void Check(bool condition, string name) { assertions++; if (!condition) throw new Exception($"Failed: {name}"); }
async Task<int> Run(string[] arguments, string? passphrase = null)
{
    var framework = Path.GetFileName(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory));
    var tool = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, $"../../../../../tools/Spre.Backup/bin/Debug/{framework}/Spre.Backup.dll"));
    var host = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(typeof(object).Assembly.Location)!, "../../../dotnet" + (OperatingSystem.IsWindows() ? ".exe" : "")));
    using var process = new Process { StartInfo = new ProcessStartInfo(host) { RedirectStandardError = true, RedirectStandardOutput = true, CreateNoWindow = true } };
    process.StartInfo.ArgumentList.Add(tool); foreach (var argument in arguments) process.StartInfo.ArgumentList.Add(argument);
    process.StartInfo.Environment.Remove("SPRE_BACKUP_PASSPHRASE_FILE"); process.StartInfo.Environment["SPRE_BACKUP_PASSPHRASE"] = passphrase ?? phrase;
    process.Start(); var stdout = process.StandardOutput.ReadToEndAsync(); var stderr = process.StandardError.ReadToEndAsync();
    await process.WaitForExitAsync(); await Task.WhenAll(stdout, stderr);
    if (process.ExitCode != 0 && passphrase is null) foreach (var line in stderr.Result.Split('\n').Where(line => line.StartsWith("Recovery operation failed (", StringComparison.Ordinal)))
        Console.Error.WriteLine(line.Trim());
    return process.ExitCode;
}
