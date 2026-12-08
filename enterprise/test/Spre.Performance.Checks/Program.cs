using System.Diagnostics;
using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Spre.Application;
using Spre.Domain;
using Spre.Persistence;

const string rpId = "accounts.example.test";
const string origin = "https://accounts.example.test";

foreach (var count in new[] { 1_000, 5_000, 10_000 })
    await RunSerial(count);

foreach (var employees in new[] { 5, 10, 25, 50, 100 })
    await RunConcurrent(employees);

async Task RunSerial(int count)
{
    using var connection = new SqliteConnection("Data Source=:memory:");
    await connection.OpenAsync();
    await using var db = new EnterpriseDbContext(new DbContextOptionsBuilder<EnterpriseDbContext>().UseSqlite(connection).Options);
    await db.Database.EnsureCreatedAsync();
    var organizationId = Guid.NewGuid();
    var employeeId = Guid.NewGuid();
    db.Organizations.Add(new OrganizationRow { Id = organizationId, Name = "Synthetic performance company" });
    db.Members.Add(new MemberRow { Id = employeeId, OrganizationId = organizationId, Username = "synthetic-employee",
        PasswordHash = "synthetic", Role = (int)MemberRole.Employee, State = (int)MemberState.Active });
    db.RelyingPartyRules.Add(new RelyingPartyRuleRow { OrganizationId = organizationId, RelyingPartyId = rpId, Origin = origin });
    await db.SaveChangesAsync();

    var clock = TimeProvider.System;
    var sessions = new SessionService(db, clock, new SessionPolicy(RequireMfa: true));
    var token = await sessions.CreateAsync(employeeId, mfaVerified: true);
    var device = new DeviceRow { Id = Guid.NewGuid(), OrganizationId = organizationId, MemberId = employeeId,
        Name = "Synthetic performance device", CredentialId = "synthetic", PublicKey = [], State = 1,
        BackupEligible = false, CreatedAtUnixSeconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds() };
    db.Devices.Add(device);
    var tokenHash = HashToken(token);
    var session = await db.Sessions.SingleAsync(s => s.TokenHash == tokenHash);
    session.DeviceId = device.Id;
    var credentials = new List<CredentialRow>(count);
    var assignments = new List<AssignmentRow>(count);
    for (var index = 0; index < count; index++)
    {
        var credentialId = Guid.NewGuid();
        credentials.Add(new CredentialRow { Id = credentialId, OrganizationId = organizationId, CreatorId = employeeId,
            RelyingPartyId = rpId, AccountLabel = $"synthetic-{index:D5}@example.test", State = (int)CredentialState.Active });
        assignments.Add(new AssignmentRow { OrganizationId = organizationId, CredentialId = credentialId, MemberId = employeeId });
    }
    db.Credentials.AddRange(credentials);
    db.Assignments.AddRange(assignments);
    await db.SaveChangesAsync();

    var management = new OrganizationManagementService(db, new PasswordHasher<MemberRow>(), sessions, clock);
    var deviceService = new DeviceService(db, sessions, new PasswordHasher<MemberRow>(), new DevicePolicy("https://company.example.test"), clock);
    var managed = new ManagedCredentialService(db, sessions, deviceService, management,
        new CredentialTransferService(db, clock), new EphemeralDataProtectionProvider(), clock);
    var hint = $"synthetic-{count - 1:D5}@example.test";
    await managed.AuthorizeExternalUseAsync(employeeId, token, rpId, origin, hint);
    var authorizeTimes = new List<double>(3);
    var pageTimes = new List<double>(3);
    for (var repetition = 0; repetition < 3; repetition++)
    {
        var authorizeWatch = Stopwatch.StartNew();
        var authorization = await managed.AuthorizeExternalUseAsync(employeeId, token, rpId, origin, hint);
        authorizeWatch.Stop();
        if (!authorization.HasManagedMetadata) throw new InvalidOperationException("Synthetic metadata authorization was not found.");
        authorizeTimes.Add(authorizeWatch.Elapsed.TotalMilliseconds);

        var pageWatch = Stopwatch.StartNew();
        var page = await management.ListCredentialsAsync(employeeId, offset: count - 100, limit: 100);
        pageWatch.Stop();
        if (page.Count != 100) throw new InvalidOperationException("Synthetic credential page was not bounded to 100 records.");
        pageTimes.Add(pageWatch.Elapsed.TotalMilliseconds);
    }
    authorizeTimes.Sort();
    pageTimes.Sort();
    Console.WriteLine($"SPRE performance count={count} authorize_p50_ms={authorizeTimes[1]:F2} credentials_page_p50_ms={pageTimes[1]:F2}");
}

async Task RunConcurrent(int employeeCount)
{
    const int credentialsPerEmployee = 100;
    var databasePath = Path.Combine(Path.GetTempPath(), $"spre-concurrency-{Guid.NewGuid():N}.db");
    try
    {
        var seeds = await SeedConcurrentDatabase(databasePath, employeeCount, credentialsPerEmployee);
        var process = Process.GetCurrentProcess();
        long peakWorkingSet = process.WorkingSet64;
        using var samplerCancellation = new CancellationTokenSource();
        var sampler = SampleWorkingSetAsync(process, samplerCancellation.Token, () => peakWorkingSet,
            value => { if (value > peakWorkingSet) peakWorkingSet = value; });

        var cpuBefore = process.TotalProcessorTime;
        var wall = Stopwatch.StartNew();
        var results = await Task.WhenAll(seeds.Select(seed => RunWorker(databasePath, seed, credentialsPerEmployee)));
        wall.Stop();
        samplerCancellation.Cancel();
        try { await sampler; } catch (OperationCanceledException) { }
        process.Refresh();
        if (process.WorkingSet64 > peakWorkingSet) peakWorkingSet = process.WorkingSet64;

        var samples = results.SelectMany(result => result.LatenciesMs).OrderBy(value => value).ToArray();
        var errors = results.Sum(result => result.Errors);
        var operations = samples.Length + errors;
        var cpuMilliseconds = (process.TotalProcessorTime - cpuBefore).TotalMilliseconds;
        var cpuPercent = wall.Elapsed.TotalMilliseconds <= 0 || Environment.ProcessorCount == 0
            ? 0
            : cpuMilliseconds / wall.Elapsed.TotalMilliseconds / Environment.ProcessorCount * 100;
        Console.WriteLine($"SPRE concurrent employees={employeeCount} operations={operations} successes={samples.Length} errors={errors} " +
            $"error_rate_pct={Percent(errors, operations):F2} wall_ms={wall.Elapsed.TotalMilliseconds:F2} " +
            $"cpu_pct={cpuPercent:F2} peak_rss_mb={peakWorkingSet / 1024d / 1024d:F2} " +
            $"latency_p50_ms={Percentile(samples, 0.50):F2} latency_p95_ms={Percentile(samples, 0.95):F2} latency_p99_ms={Percentile(samples, 0.99):F2}");
    }
    finally
    {
        DeleteIfPresent(databasePath);
        DeleteIfPresent(databasePath + "-wal");
        DeleteIfPresent(databasePath + "-shm");
    }
}

async Task<IReadOnlyList<WorkerSeed>> SeedConcurrentDatabase(string path, int employeeCount, int credentialsPerEmployee)
{
    await using var connection = new SqliteConnection(ConnectionString(path));
    await connection.OpenAsync();
    await using (var pragma = connection.CreateCommand())
    {
        pragma.CommandText = "PRAGMA journal_mode=WAL;";
        await pragma.ExecuteNonQueryAsync();
        pragma.CommandText = "PRAGMA busy_timeout=30000;";
        await pragma.ExecuteNonQueryAsync();
    }
    await using var db = new EnterpriseDbContext(new DbContextOptionsBuilder<EnterpriseDbContext>().UseSqlite(connection).Options);
    await db.Database.EnsureCreatedAsync();
    var organizationId = Guid.NewGuid();
    db.Organizations.Add(new OrganizationRow { Id = organizationId, Name = $"Synthetic concurrency company ({employeeCount})" });
    db.RelyingPartyRules.Add(new RelyingPartyRuleRow { OrganizationId = organizationId, RelyingPartyId = rpId, Origin = origin });
    var seeds = new List<WorkerSeed>(employeeCount);
    for (var employeeIndex = 0; employeeIndex < employeeCount; employeeIndex++)
    {
        var memberId = Guid.NewGuid();
        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var deviceId = Guid.NewGuid();
        var username = $"synthetic-employee-{employeeIndex:D3}";
        db.Members.Add(new MemberRow { Id = memberId, OrganizationId = organizationId, Username = username,
            PasswordHash = "synthetic", Role = (int)MemberRole.Employee, State = (int)MemberState.Active });
        db.Devices.Add(new DeviceRow { Id = deviceId, OrganizationId = organizationId, MemberId = memberId,
            Name = $"Synthetic device {employeeIndex:D3}", CredentialId = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
            PublicKey = [], State = 1, BackupEligible = false, CreatedAtUnixSeconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds() });
        db.Sessions.Add(new SessionRow { Id = Guid.NewGuid(), OrganizationId = organizationId, MemberId = memberId,
            TokenHash = HashToken(token), ExpiresAtUnixSeconds = DateTimeOffset.UtcNow.AddHours(8).ToUnixTimeSeconds(),
            MfaVerified = true, DeviceId = deviceId });
        for (var credentialIndex = 0; credentialIndex < credentialsPerEmployee; credentialIndex++)
        {
            var credentialId = Guid.NewGuid();
            db.Credentials.Add(new CredentialRow { Id = credentialId, OrganizationId = organizationId, CreatorId = memberId,
                RelyingPartyId = rpId, AccountLabel = $"employee-{employeeIndex:D3}-credential-{credentialIndex:D3}@example.test",
                State = (int)CredentialState.Active });
            db.Assignments.Add(new AssignmentRow { OrganizationId = organizationId, CredentialId = credentialId, MemberId = memberId });
        }
        seeds.Add(new WorkerSeed(employeeIndex, memberId, token,
            $"employee-{employeeIndex:D3}-credential-{credentialsPerEmployee - 1:D3}@example.test"));
    }
    await db.SaveChangesAsync();
    return seeds;
}

async Task<WorkerResult> RunWorker(string path, WorkerSeed seed, int credentialsPerEmployee)
{
    await using var db = new EnterpriseDbContext(CreateOptions(path));
    var clock = TimeProvider.System;
    var sessions = new SessionService(db, clock, new SessionPolicy(RequireMfa: true));
    var management = new OrganizationManagementService(db, new PasswordHasher<MemberRow>(), sessions, clock);
    var deviceService = new DeviceService(db, sessions, new PasswordHasher<MemberRow>(), new DevicePolicy("https://company.example.test"), clock);
    var managed = new ManagedCredentialService(db, sessions, deviceService, management,
        new CredentialTransferService(db, clock), new EphemeralDataProtectionProvider(), clock);
    var latencies = new List<double>();
    var errors = 0;
    for (var repetition = 0; repetition < 3; repetition++)
    {
        await Measure(() => managed.AuthorizeExternalUseAsync(seed.MemberId, seed.Token, rpId, origin, seed.AccountHint), latencies, () => errors++);
        await Measure(() => managed.CandidatesPageAsync(seed.MemberId, seed.Token, rpId, origin, null, seed.AccountHint, 0, 100), latencies, () => errors++);
    }
    var registrationLabel = $"employee-{seed.Index:D3}-registration@example.test";
    await Measure(() => managed.RegisterExternalCredentialAsync(seed.MemberId, seed.Token, rpId, origin, registrationLabel), latencies, () => errors++);
    return new WorkerResult(latencies, errors);
}

async Task Measure(Func<Task> operation, ICollection<double> latencies, Action onError)
{
    var watch = Stopwatch.StartNew();
    try
    {
        await operation();
        watch.Stop();
        latencies.Add(watch.Elapsed.TotalMilliseconds);
    }
    catch (Exception)
    {
        watch.Stop();
        onError();
    }
}

async Task SampleWorkingSetAsync(Process process, CancellationToken cancellationToken, Func<long> currentPeak, Action<long> observe)
{
    while (!cancellationToken.IsCancellationRequested)
    {
        process.Refresh();
        if (process.WorkingSet64 > currentPeak()) observe(process.WorkingSet64);
        await Task.Delay(25, cancellationToken);
    }
}

DbContextOptions<EnterpriseDbContext> CreateOptions(string path) =>
    new DbContextOptionsBuilder<EnterpriseDbContext>().UseSqlite(ConnectionString(path)).Options;

static string ConnectionString(string path) => $"Data Source={path};Cache=Shared;Default Timeout=30";

static string HashToken(string token) => Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(token)));

static double Percent(int numerator, int denominator) => denominator == 0 ? 0 : numerator * 100d / denominator;

static double Percentile(IReadOnlyList<double> values, double percentile)
{
    if (values.Count == 0) return 0;
    var position = (values.Count - 1) * percentile;
    var lower = (int)Math.Floor(position);
    var upper = (int)Math.Ceiling(position);
    if (lower == upper) return values[lower];
    return values[lower] + (values[upper] - values[lower]) * (position - lower);
}

static void DeleteIfPresent(string path)
{
    try { if (File.Exists(path)) File.Delete(path); } catch { }
}

file sealed record WorkerSeed(int Index, Guid MemberId, string Token, string AccountHint);
file sealed record WorkerResult(IReadOnlyList<double> LatenciesMs, int Errors);
