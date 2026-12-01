using System.Diagnostics;
using System.Security.Cryptography;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Spre.Persistence;

var root = Path.Combine(Path.GetTempPath(), $"spre-backup-check-{Guid.NewGuid():N}");
Directory.CreateDirectory(root);
var source = Path.Combine(root, "source.db");
var encrypted = Path.Combine(root, "backup.spre");
var restored = Path.Combine(root, "restored.db");
var badRestore = Path.Combine(root, "bad.db");
var tool = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
    $"../../../../../tools/Spre.Backup/bin/Debug/{Path.GetFileName(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory))}/Spre.Backup.dll"));
try
{
    var organizationId = Guid.NewGuid();
    var memberId = Guid.NewGuid();
    var schemaOptions = new DbContextOptionsBuilder<EnterpriseDbContext>()
        .UseSqlite($"Data Source={source};Pooling=False").Options;
    using (var context = new EnterpriseDbContext(schemaOptions))
    {
        context.Database.EnsureCreated();
        context.Organizations.Add(new OrganizationRow { Id = organizationId, Name = "Synthetic organization" });
        context.Members.Add(new MemberRow { Id = memberId, OrganizationId = organizationId,
            Username = "synthetic-suspended", PasswordHash = "synthetic-unused-hash", Role = 0, State = 2 });
        context.Sessions.Add(new SessionRow { Id = Guid.NewGuid(), OrganizationId = organizationId,
            MemberId = memberId, TokenHash = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)),
            ExpiresAtUnixSeconds = DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds() });
        context.SaveChanges();
    }
    using (var db = new SqliteConnection($"Data Source={source};Pooling=False"))
    {
        db.Open();
        using var command = db.CreateCommand();
        command.CommandText = "CREATE TABLE probe(value TEXT); INSERT INTO probe VALUES ('synthetic-marker');";
        command.ExecuteNonQuery();
    }
    var passphrase = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
    Check(await Run("backup", source, encrypted, passphrase) == 0, "backup succeeds");
    if (!OperatingSystem.IsWindows())
        Check((File.GetUnixFileMode(encrypted) & (UnixFileMode.GroupRead | UnixFileMode.GroupWrite |
            UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherWrite | UnixFileMode.OtherExecute)) == 0,
            "backup file is private");
    Check(File.ReadAllBytes(encrypted).AsSpan().IndexOf("synthetic-marker"u8) < 0,
        "backup does not contain plaintext marker");
    Check(await Run("restore", encrypted, badRestore, "incorrect-passphrase-123456789") != 0 &&
        !File.Exists(badRestore), "wrong passphrase cannot restore");
    Check(await Run("restore", encrypted, restored, passphrase) == 0, "restore succeeds");
    using (var db = new SqliteConnection($"Data Source={restored};Pooling=False"))
    {
        db.Open();
        using var command = db.CreateCommand();
        command.CommandText = "SELECT value FROM probe";
        Check(command.ExecuteScalar()?.ToString() == "synthetic-marker", "restored data matches");
        command.CommandText = "SELECT COUNT(*) FROM Sessions";
        Check(Convert.ToInt64(command.ExecuteScalar()) == 0, "restore clears pre-existing sessions");
        command.CommandText = "SELECT State FROM Members WHERE Username = 'synthetic-suspended'";
        Check(Convert.ToInt32(command.ExecuteScalar()) == 2, "restore preserves recorded suspension");
    }
    Check(await Run("restore", encrypted, restored, passphrase) != 0,
        "restore refuses to overwrite existing database");
    var tampered = Path.Combine(root, "tampered.spre");
    var bytes = await File.ReadAllBytesAsync(encrypted);
    bytes[^1] ^= 1;
    await File.WriteAllBytesAsync(tampered, bytes);
    Check(await Run("restore", tampered, badRestore, passphrase) != 0 && !File.Exists(badRestore),
        "tampered backup cannot restore");
    Console.WriteLine($"SPRE backup checks passed ({(OperatingSystem.IsWindows() ? 9 : 10)} assertions).");
}
finally
{
    Directory.Delete(root, recursive: true);
}

async Task<int> Run(string operation, string input, string output, string phrase)
{
    using var process = new Process();
    process.StartInfo.FileName = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(typeof(object).Assembly.Location)!,
        "../../../dotnet" + (OperatingSystem.IsWindows() ? ".exe" : "")));
    process.StartInfo.ArgumentList.Add(tool);
    process.StartInfo.ArgumentList.Add(operation);
    process.StartInfo.ArgumentList.Add(input);
    process.StartInfo.ArgumentList.Add(output);
    process.StartInfo.Environment["SPRE_BACKUP_PASSPHRASE"] = phrase;
    process.StartInfo.RedirectStandardOutput = true;
    process.StartInfo.RedirectStandardError = true;
    process.Start();
    await process.WaitForExitAsync();
    return process.ExitCode;
}

static void Check(bool condition, string name)
{
    if (!condition) throw new Exception($"Failed: {name}");
}
