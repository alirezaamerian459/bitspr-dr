using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Spre.Persistence;

namespace Spre.Application;

/// <summary>
/// Explicit, opt-in audit retention. Zero disables deletion. Retention is an operational
/// policy and does not replace tamper-evident off-host audit storage.
/// </summary>
public sealed record AuditRetentionPolicy(int Days);

public sealed class AuditRetentionHostedService(
    IServiceScopeFactory scopes,
    AuditRetentionPolicy policy,
    TimeProvider clock,
    ILogger<AuditRetentionHostedService> logger) : BackgroundService
{
    private const int BatchSize = 10_000;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (policy.Days == 0) return;
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1), clock);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                var database = scope.ServiceProvider.GetRequiredService<EnterpriseDbContext>();
                await PurgeBatchAsync(database, clock.GetUtcNow(), policy.Days, BatchSize, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { return; }
            catch (Exception error)
            {
                logger.LogError("Audit retention failed ({FailureType}).", error.GetType().Name);
            }
            try
            {
                if (!await timer.WaitForNextTickAsync(stoppingToken)) return;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { return; }
        }
    }

    public static async Task<int> PurgeBatchAsync(EnterpriseDbContext database, DateTimeOffset now,
        int retentionDays, int batchSize = 10_000, CancellationToken cancellationToken = default)
    {
        if (retentionDays < 1 || batchSize is < 1 or > 10_000)
            throw new ArgumentException("Invalid audit retention policy.");
        var cutoff = now.AddDays(-retentionDays);
        var ids = await database.Audit.AsNoTracking()
            .Where(a => a.OccurredAtUtc < cutoff)
            .OrderBy(a => a.OccurredAtUtc).ThenBy(a => a.Id)
            .Take(batchSize).Select(a => a.Id).ToArrayAsync(cancellationToken);
        if (ids.Length == 0) return 0;
        return await database.Audit.Where(a => ids.Contains(a.Id)).ExecuteDeleteAsync(cancellationToken);
    }
}
