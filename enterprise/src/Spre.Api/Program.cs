using Microsoft.AspNetCore.Identity;
using System.Threading.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Spre.Application;
using Spre.Domain;
using Spre.Persistence;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls("http://127.0.0.1:5274");
var databasePath = Environment.GetEnvironmentVariable("SPRE_DEV_DB_PATH")
    ?? Path.Combine(AppContext.BaseDirectory, "spre-development.db");
builder.Services.AddDbContext<EnterpriseDbContext>(options =>
    options.UseSqlite($"Data Source={databasePath}"));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<IPasswordHasher<MemberRow>, PasswordHasher<MemberRow>>();
builder.Services.AddScoped<EmployeeIdentityService>();
builder.Services.AddScoped<SessionService>();
builder.Services.AddRateLimiter(options => options.AddPolicy("authentication", context =>
    RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 5, Window = TimeSpan.FromMinutes(1), QueueLimit = 0
        })));

var app = builder.Build();
app.UseRateLimiter();
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<EnterpriseDbContext>();
    await db.Database.EnsureCreatedAsync();
    if (!await db.Organizations.AnyAsync())
    {
        var adminPassword = Environment.GetEnvironmentVariable("SPRE_DEV_ADMIN_PASSWORD");
        if (string.IsNullOrEmpty(adminPassword) || adminPassword.Length < 15)
            throw new InvalidOperationException("Set SPRE_DEV_ADMIN_PASSWORD before first local startup.");
        var org = new OrganizationRow { Id = Guid.NewGuid(), Name = "Local Development Organization" };
        var admin = new MemberRow
        {
            Id = Guid.NewGuid(), OrganizationId = org.Id, Username = "ceo",
            PasswordHash = "", Role = (int)MemberRole.Administrator, State = (int)MemberState.Active
        };
        admin.PasswordHash = scope.ServiceProvider.GetRequiredService<IPasswordHasher<MemberRow>>()
            .HashPassword(admin, adminPassword);
        db.Organizations.Add(org);
        db.Members.Add(admin);
        await db.SaveChangesAsync();
    }
}

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.MapPost("/api/v1/login", async (LoginRequest request, EnterpriseDbContext db,
    EmployeeIdentityService identities, SessionService sessions) =>
{
    var org = await db.Organizations.SingleOrDefaultAsync();
    if (org is null) return Results.Unauthorized();
    var member = await identities.VerifyActiveCredentialsAsync(org.Id, request.Username, request.Password);
    if (member is null) return Results.Unauthorized();
    var token = await sessions.CreateAsync(member.Id);
    return Results.Ok(new { accessToken = token, expiresInSeconds = 8 * 60 * 60 });
}).RequireRateLimiting("authentication");

app.MapGet("/api/v1/me", async (HttpContext context, SessionService sessions) =>
{
    var actor = await ResolveActor(context, sessions);
    return actor is null ? Results.Unauthorized() : Results.Ok(actor);
});

app.MapPost("/api/v1/employees", async (HttpContext context, CreateEmployeeRequest request,
    SessionService sessions, EmployeeIdentityService identities) =>
{
    var actor = await ResolveActor(context, sessions);
    if (actor is null) return Results.Unauthorized();
    try
    {
        var employee = await identities.CreateEmployeeAsync(actor.Id, request.Username, request.TemporaryPassword);
        return Results.Created($"/api/v1/employees/{employee.Id}", employee);
    }
    catch (UnauthorizedAccessException) { return Results.Forbid(); }
    catch (ArgumentException) { return Results.BadRequest(new { error = "invalid_input" }); }
    catch (DbUpdateException) { return Results.Conflict(new { error = "conflict" }); }
});

app.MapPost("/api/v1/first-password-change", async (FirstPasswordChangeRequest request,
    EnterpriseDbContext db, EmployeeIdentityService identities) =>
{
    var org = await db.Organizations.SingleOrDefaultAsync();
    if (org is null) return Results.Unauthorized();
    var member = await db.Members.SingleOrDefaultAsync(m => m.OrganizationId == org.Id &&
        m.Username == request.Username.Trim().ToLowerInvariant());
    if (member is null) return Results.Unauthorized();
    try
    {
        await identities.ChangeInitialPasswordAsync(member.Id, request.TemporaryPassword, request.NewPassword);
        return Results.NoContent();
    }
    catch (UnauthorizedAccessException) { return Results.Unauthorized(); }
    catch (ArgumentException) { return Results.BadRequest(new { error = "invalid_input" }); }
}).RequireRateLimiting("authentication");

await app.RunAsync();

static async Task<MemberSummary?> ResolveActor(HttpContext context, SessionService sessions)
{
    var header = context.Request.Headers.Authorization.ToString();
    return header.StartsWith("Bearer ", StringComparison.Ordinal)
        ? await sessions.ResolveAsync(header[7..]) : null;
}

internal sealed record LoginRequest(string Username, string Password);
internal sealed record CreateEmployeeRequest(string Username, string TemporaryPassword);
internal sealed record FirstPasswordChangeRequest(string Username, string TemporaryPassword, string NewPassword);
