using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Spre.Persistence;

var count = 0;
var migrationCount = 0;
using (var connection = new SqliteConnection("Data Source=:memory:"))
{
    connection.Open();
    using var database = Context(connection);
    await EnterpriseDatabase.InitializeAsync(database);
    migrationCount = database.Database.GetMigrations().Count();
    Check((await database.Database.GetAppliedMigrationsAsync()).Count() == migrationCount, "fresh schema applies all migrations");
    await EnterpriseDatabase.InitializeAsync(database);
    Check((await database.Database.GetPendingMigrationsAsync()).Count() == 0, "initialization is repeatable");
}
using (var connection = new SqliteConnection("Data Source=:memory:"))
{
    connection.Open();
    using var database = Context(connection);
    await database.GetService<IMigrator>().MigrateAsync(database.Database.GetMigrations().First());
    await database.Database.ExecuteSqlRawAsync("DROP TABLE __EFMigrationsHistory;");
    var id = Guid.NewGuid();
    database.Organizations.Add(new OrganizationRow { Id = id, Name = "Synthetic legacy organization" });
    await database.SaveChangesAsync();
    var auditId = Guid.NewGuid();
    var auditTime = DateTimeOffset.Parse("2026-04-02T04:05:06.123+03:30", System.Globalization.CultureInfo.InvariantCulture);
    await database.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO Audit (Id,OrganizationId,ActorId,TargetId,Action,Result,OccurredAtUtc) VALUES ({auditId},{id},{Guid.Empty},{id},{"synthetic.legacy"},{"success"},{auditTime});");
    await Denied(() => EnterpriseDatabase.InitializeAsync(database), "legacy adoption must be explicit");
    await EnterpriseDatabase.InitializeAsync(database, adoptLegacySchema: true);
    Check((await database.Database.GetAppliedMigrationsAsync()).Count() == migrationCount &&
        await database.Organizations.AnyAsync(o => o.Id == id), "legacy adoption preserves rows and upgrades schema");
    Check((await database.Audit.AsNoTracking().SingleAsync(a => a.Id == auditId)).OccurredAtUtc.ToUnixTimeMilliseconds() == auditTime.ToUnixTimeMilliseconds(),
        "legacy audit timestamp and offset preserved to milliseconds");
}
using (var connection = new SqliteConnection("Data Source=:memory:"))
{
    connection.Open();
    using var database = Context(connection);
    await database.GetService<IMigrator>().MigrateAsync(database.Database.GetMigrations().First());
    await database.Database.ExecuteSqlRawAsync("DROP TABLE __EFMigrationsHistory; ALTER TABLE Members ADD COLUMN Unexpected TEXT;");
    await Denied(() => EnterpriseDatabase.InitializeAsync(database, true), "unknown legacy schema rejected");
}
Console.WriteLine($"SPRE migration checks passed ({count} assertions).");
EnterpriseDbContext Context(SqliteConnection connection) => new(new DbContextOptionsBuilder<EnterpriseDbContext>().UseSqlite(connection).Options);
void Check(bool condition, string message) { count++; if (!condition) throw new Exception($"Failed: {message}"); }
async Task Denied(Func<Task> action, string message)
{
    try { await action(); }
    catch (InvalidOperationException) { count++; return; }
    throw new Exception($"Failed: {message}");
}
