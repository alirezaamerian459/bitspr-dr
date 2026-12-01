using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;

const int MaxDatabaseBytes = 256 * 1024 * 1024;
const int Iterations = 600_000;
var magic = Encoding.ASCII.GetBytes("SPREBACKUP1");
if (args.Length > 0 && args[0] is "bundle-backup" or "bundle-restore")
    return await RecoveryBundleTool.RunAsync(args);
if (args.Length != 3 || args[0] is not ("backup" or "restore"))
{
    Console.Error.WriteLine("Usage: Spre.Backup backup <database.db> <backup.spre> | restore <backup.spre> <new-database.db>");
    return 2;
}
var passphrase = Environment.GetEnvironmentVariable("SPRE_BACKUP_PASSPHRASE");
if (string.IsNullOrEmpty(passphrase) || passphrase.Length < 20)
{
    Console.Error.WriteLine("Set SPRE_BACKUP_PASSPHRASE to a strong, independent passphrase (at least 20 characters).");
    return 2;
}
var input = Path.GetFullPath(args[1]);
var output = Path.GetFullPath(args[2]);
if (!File.Exists(input) || File.Exists(output) || input == output)
{
    Console.Error.WriteLine("Input must exist and output must be a new path.");
    return 2;
}
var temporary = Path.Combine(Path.GetDirectoryName(output)!, $".spre-{Guid.NewGuid():N}.tmp");
var createdOutput = false;
try
{
    if (args[0] == "backup")
    {
        using (var source = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = input,
            Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString()))
        using (var destination = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = temporary,
            Mode = SqliteOpenMode.ReadWriteCreate, Pooling = false }.ToString()))
        {
            source.Open(); destination.Open(); source.BackupDatabase(destination);
        }
        if (new FileInfo(temporary).Length > MaxDatabaseBytes)
            throw new InvalidOperationException("Database exceeds backup size limit.");
        var plaintext = await File.ReadAllBytesAsync(temporary);
        var salt = RandomNumberGenerator.GetBytes(16);
        var nonce = RandomNumberGenerator.GetBytes(12);
        var key = Rfc2898DeriveBytes.Pbkdf2(passphrase, salt, Iterations, HashAlgorithmName.SHA256, 32);
        var ciphertext = new byte[plaintext.Length];
        var tag = new byte[16];
        var header = magic.Concat(salt).Concat(nonce).ToArray();
        using (var cipher = new AesGcm(key, 16)) cipher.Encrypt(nonce, plaintext, ciphertext, tag, header);
        await using (var stream = new FileStream(output, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            createdOutput = true;
            await stream.WriteAsync(header);
            await stream.WriteAsync(tag);
            await stream.WriteAsync(ciphertext);
            await stream.FlushAsync();
        }
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(output, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        CryptographicOperations.ZeroMemory(key);
        CryptographicOperations.ZeroMemory(plaintext);
        Console.WriteLine("Encrypted SQLite snapshot created.");
    }
    else
    {
        var headerLength = magic.Length + 16 + 12;
        var fileLength = new FileInfo(input).Length;
        if (fileLength < headerLength + 16 || fileLength > headerLength + 16 + MaxDatabaseBytes)
            throw new InvalidDataException("Invalid backup format or size.");
        var file = await File.ReadAllBytesAsync(input);
        if (!file.AsSpan(0, magic.Length).SequenceEqual(magic))
            throw new InvalidDataException("Invalid backup format or size.");
        var header = file.AsSpan(0, headerLength).ToArray();
        var salt = file.AsSpan(magic.Length, 16).ToArray();
        var nonce = file.AsSpan(magic.Length + 16, 12).ToArray();
        var tag = file.AsSpan(headerLength, 16).ToArray();
        var ciphertext = file.AsSpan(headerLength + 16).ToArray();
        var plaintext = new byte[ciphertext.Length];
        var key = Rfc2898DeriveBytes.Pbkdf2(passphrase, salt, Iterations, HashAlgorithmName.SHA256, 32);
        using (var cipher = new AesGcm(key, 16)) cipher.Decrypt(nonce, ciphertext, tag, plaintext, header);
        CryptographicOperations.ZeroMemory(key);
        await File.WriteAllBytesAsync(temporary, plaintext);
        CryptographicOperations.ZeroMemory(plaintext);
        using (var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = temporary,
            Mode = SqliteOpenMode.ReadWrite, Pooling = false }.ToString()))
        {
            db.Open();
            using var command = db.CreateCommand();
            command.CommandText = "PRAGMA integrity_check;";
            if (!string.Equals(command.ExecuteScalar()?.ToString(), "ok", StringComparison.Ordinal))
                throw new InvalidDataException("Restored SQLite integrity check failed.");
            command.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'Sessions';";
            if (Convert.ToInt64(command.ExecuteScalar()) == 1)
            {
                // Never revive bearer tokens captured before a later revocation or employee reset.
                command.CommandText = "DELETE FROM Sessions;";
                command.ExecuteNonQuery();
            }
        }
        File.Move(temporary, output);
        Console.WriteLine("Backup authenticated and restored to a new database path.");
    }
    return 0;
}
catch (Exception error) when (error is IOException or InvalidDataException or InvalidOperationException or
    CryptographicException or SqliteException)
{
    Console.Error.WriteLine($"Backup operation failed: {error.GetType().Name}.");
    if (createdOutput && File.Exists(output)) File.Delete(output);
    return 1;
}
finally
{
    if (File.Exists(temporary)) File.Delete(temporary);
}
