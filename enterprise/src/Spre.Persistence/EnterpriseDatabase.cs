using System.Data.Common;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Spre.Persistence;

public static class EnterpriseDatabase
{
    public static async Task InitializeAsync(EnterpriseDbContext database, bool adoptLegacySchema = false)
    {
        var applied = (await database.Database.GetAppliedMigrationsAsync()).ToArray();
        var schema = await ReadSchemaAsync(database.Database.GetDbConnection());
        if (applied.Length == 0 && schema.Count > 0)
        {
            if (!adoptLegacySchema)
                throw new InvalidOperationException("Legacy database detected. Back it up, then explicitly set SPRE_ADOPT_LEGACY_SCHEMA=true to validate and adopt it.");
            var initial = database.Database.GetMigrations().First();
            await using var memory = new SqliteConnection("Data Source=:memory:");
            await memory.OpenAsync();
            await using var expected = new EnterpriseDbContext(new DbContextOptionsBuilder<EnterpriseDbContext>().UseSqlite(memory).Options);
            await expected.GetService<IMigrator>().MigrateAsync(initial);
            var expectedSchema = await ReadSchemaAsync(memory);
            if (schema.Count != expectedSchema.Count || schema.Any(pair =>
                !expectedSchema.TryGetValue(pair.Key, out var sql) || sql != pair.Value))
                throw new InvalidOperationException("Legacy schema differs from the verified initial schema. Automatic adoption refused.");
            await using var transaction = await database.Database.BeginTransactionAsync();
            var history = database.GetService<IHistoryRepository>();
            await database.Database.ExecuteSqlRawAsync(history.GetCreateIfNotExistsScript());
            await database.Database.ExecuteSqlRawAsync(history.GetInsertScript(new HistoryRow(initial, ProductInfo.GetVersion())));
            await transaction.CommitAsync();
        }
        await database.Database.MigrateAsync();
    }

    private static async Task<SortedDictionary<string, string>> ReadSchemaAsync(DbConnection connection)
    {
        var wasClosed = connection.State != System.Data.ConnectionState.Open;
        if (wasClosed) await connection.OpenAsync();
        try
        {
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT type || ':' || name, sql FROM sqlite_master " +
                "WHERE type IN ('table','index') AND sql IS NOT NULL " +
                "AND name NOT LIKE 'sqlite_%' AND name NOT IN ('__EFMigrationsHistory','__EFMigrationsLock') ORDER BY type,name";
            using var reader = await command.ExecuteReaderAsync();
            var result = new SortedDictionary<string, string>(StringComparer.Ordinal);
            while (await reader.ReadAsync())
                result.Add(reader.GetString(0), Regex.Replace(reader.GetString(1), @"\s+", "").TrimEnd(';'));
            return result;
        }
        finally { if (wasClosed) await connection.CloseAsync(); }
    }
}
