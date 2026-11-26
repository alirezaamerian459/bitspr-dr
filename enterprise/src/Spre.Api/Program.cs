using Microsoft.AspNetCore.Identity;
using System.Net;
using System.Threading.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Spre.Application;
using Spre.Domain;
using Spre.Persistence;

var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    WebRootPath = Path.Combine(AppContext.BaseDirectory, "wwwroot")
});
builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.WebHost.UseUrls("http://127.0.0.1:5274");
var databasePath = Environment.GetEnvironmentVariable("SPRE_DEV_DB_PATH")
    ?? Path.Combine(AppContext.BaseDirectory, "spre-development.db");
builder.Services.AddDbContext<EnterpriseDbContext>(options =>
    options.UseSqlite($"Data Source={databasePath}"));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<IPasswordHasher<MemberRow>, PasswordHasher<MemberRow>>();
builder.Services.AddScoped<EmployeeIdentityService>();
builder.Services.AddScoped<SessionService>();
builder.Services.AddScoped<OrganizationManagementService>();
builder.Services.AddRateLimiter(options => options.AddPolicy("authentication", context =>
    RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 5, Window = TimeSpan.FromMinutes(1), QueueLimit = 0
        })));

var app = builder.Build();
app.Use(async (context, next) =>
{
    if (context.Connection.RemoteIpAddress is not { } remoteAddress ||
        !IPAddress.IsLoopback(remoteAddress))
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return;
    }
    context.Response.Headers.CacheControl = "no-store";
    context.Response.Headers.XContentTypeOptions = "nosniff";
    context.Response.Headers.XFrameOptions = "DENY";
    context.Response.Headers.ContentSecurityPolicy =
        "default-src 'none'; script-src 'self'; style-src 'self'; img-src 'self' data:; " +
        "connect-src 'self'; base-uri 'none'; form-action 'self'; frame-ancestors 'none'";
    await next();
});
app.UseRateLimiter();
app.UseDefaultFiles();
app.UseStaticFiles();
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

app.MapGet("/api/v1/me/sessions", async (HttpContext context, SessionService sessions) =>
{
    var actor = await ResolveActor(context, sessions);
    if (actor is null) return Results.Unauthorized();
    return Results.Ok(await sessions.ListOwnAsync(actor.Id, context.Request.Headers.Authorization.ToString()[7..]));
});

app.MapDelete("/api/v1/me/sessions/{id:guid}", async (HttpContext context, Guid id, SessionService sessions) =>
{
    if (await ResolveActor(context, sessions) is null) return Results.Unauthorized();
    return await sessions.RevokeOwnAsync(context.Request.Headers.Authorization.ToString()[7..], id)
        ? Results.NoContent() : Results.NotFound();
});

app.MapPost("/api/v1/logout", async (HttpContext context, SessionService sessions) =>
{
    var header = context.Request.Headers.Authorization.ToString();
    if (header.StartsWith("Bearer ", StringComparison.Ordinal))
        await sessions.RevokeTokenAsync(header[7..]);
    return Results.NoContent();
});

app.MapGet("/api/v1/employees", async (HttpContext context, SessionService sessions,
    OrganizationManagementService management) =>
{
    var actor = await ResolveActor(context, sessions);
    if (actor is null) return Results.Unauthorized();
    if (actor.Role != MemberRole.Administrator) return Results.StatusCode(403);
    return Results.Ok(await management.ListEmployeesAsync(actor.Id));
});

app.MapPatch("/api/v1/employees/{id:guid}/state", async (HttpContext context, Guid id,
    ChangeStateRequest request, SessionService sessions, OrganizationManagementService management) =>
{
    var actor = await ResolveActor(context, sessions);
    if (actor is null) return Results.Unauthorized();
    if (actor.Role != MemberRole.Administrator) return Results.StatusCode(403);
    if (!await management.VerifyAdministratorPasswordAsync(actor.Id, request.CurrentPassword))
        return Results.BadRequest(new { error = "invalid_password" });
    if (!Enum.TryParse<MemberState>(request.State, true, out var state))
        return Results.BadRequest(new { error = "invalid_state" });
    try { return Results.Ok(await management.ChangeEmployeeStateAsync(actor.Id, id, state)); }
    catch (KeyNotFoundException) { return Results.NotFound(); }
    catch (InvalidOperationException) { return Results.Conflict(new { error = "invalid_transition" }); }
    catch (ArgumentException) { return Results.BadRequest(new { error = "invalid_state" }); }
});

app.MapPatch("/api/v1/employees/{id:guid}/role", async (HttpContext context, Guid id,
    ChangeRoleRequest request, SessionService sessions, OrganizationManagementService management) =>
{
    var actor = await ResolveActor(context, sessions);
    if (actor is null) return Results.Unauthorized();
    if (actor.Role != MemberRole.Administrator) return Results.StatusCode(403);
    if (!await management.VerifyAdministratorPasswordAsync(actor.Id, request.CurrentPassword))
        return Results.BadRequest(new { error = "invalid_password" });
    if (!Enum.TryParse<MemberRole>(request.Role, true, out var role))
        return Results.BadRequest(new { error = "invalid_role" });
    try { return Results.Ok(await management.ChangeRoleAsync(actor.Id, id, role)); }
    catch (KeyNotFoundException) { return Results.NotFound(); }
    catch (InvalidOperationException) { return Results.Conflict(new { error = "invalid_transition" }); }
    catch (ArgumentException) { return Results.BadRequest(new { error = "invalid_role" }); }
});

app.MapPost("/api/v1/employees/{id:guid}/reset-password", async (HttpContext context, Guid id,
    ResetPasswordRequest request, SessionService sessions, OrganizationManagementService management) =>
{
    var actor = await ResolveActor(context, sessions);
    if (actor is null) return Results.Unauthorized();
    if (actor.Role != MemberRole.Administrator) return Results.StatusCode(403);
    if (!await management.VerifyAdministratorPasswordAsync(actor.Id, request.CurrentPassword))
        return Results.BadRequest(new { error = "invalid_password" });
    try { await management.ResetEmployeePasswordAsync(actor.Id, id, request.TemporaryPassword);
        return Results.NoContent(); }
    catch (KeyNotFoundException) { return Results.NotFound(); }
    catch (InvalidOperationException) { return Results.Conflict(new { error = "invalid_transition" }); }
    catch (ArgumentException) { return Results.BadRequest(new { error = "invalid_input" }); }
});

app.MapPost("/api/v1/employees/{id:guid}/revoke-sessions", async (HttpContext context, Guid id,
    AdminPasswordRequest request, SessionService sessions, OrganizationManagementService management) =>
{
    var actor = await ResolveActor(context, sessions);
    if (actor is null) return Results.Unauthorized();
    if (actor.Role != MemberRole.Administrator) return Results.StatusCode(403);
    if (!await management.VerifyAdministratorPasswordAsync(actor.Id, request.CurrentPassword))
        return Results.BadRequest(new { error = "invalid_password" });
    try { await management.RevokeEmployeeSessionsAsync(actor.Id, id); return Results.NoContent(); }
    catch (KeyNotFoundException) { return Results.NotFound(); }
});

app.MapPut("/api/v1/me/profile", async (HttpContext context, ChangeProfileRequest request,
    SessionService sessions, OrganizationManagementService management) =>
{
    var actor = await ResolveActor(context, sessions);
    if (actor is null) return Results.Unauthorized();
    try { return Results.Ok(await management.ChangeOwnCredentialsAsync(actor.Id,
        request.CurrentPassword, request.Username, request.NewPassword ?? "")); }
    catch (UnauthorizedAccessException) { return Results.Unauthorized(); }
    catch (ArgumentException) { return Results.BadRequest(new { error = "invalid_input" }); }
    catch (InvalidOperationException) { return Results.Conflict(new { error = "conflict" }); }
});

app.MapGet("/api/v1/credentials", async (HttpContext context, SessionService sessions,
    OrganizationManagementService management) =>
{
    var actor = await ResolveActor(context, sessions);
    return actor is null ? Results.Unauthorized() : Results.Ok(await management.ListCredentialsAsync(actor.Id));
});

app.MapGet("/api/v1/credentials/{id:guid}/access", async (HttpContext context, Guid id,
    SessionService sessions, OrganizationManagementService management) =>
{
    var actor = await ResolveActor(context, sessions);
    if (actor is null) return Results.Unauthorized();
    return await management.CanUseCredentialAsync(actor.Id, id)
        ? Results.Ok(new { allowed = true }) : Results.NotFound();
});

app.MapGet("/api/v1/vaults", async (HttpContext context, SessionService sessions,
    OrganizationManagementService management) =>
{
    var actor = await ResolveActor(context, sessions);
    return actor is null ? Results.Unauthorized() : Results.Ok(await management.ListVirtualVaultsAsync(actor.Id));
});

app.MapPost("/api/v1/credentials/{id:guid}/assignments/{memberId:guid}", async (
    HttpContext context, Guid id, Guid memberId, AssignmentRequest request, SessionService sessions,
    OrganizationManagementService management) =>
    await UpdateAssignment(context, id, memberId, request, sessions, management));

app.MapPut("/api/v1/credentials/{id:guid}/assignments", async (HttpContext context, Guid id,
    ReplaceAssignmentsRequest request, SessionService sessions, OrganizationManagementService management) =>
{
    var actor = await ResolveActor(context, sessions);
    if (actor is null) return Results.Unauthorized();
    if (actor.Role != MemberRole.Administrator) return Results.StatusCode(403);
    if (!await management.VerifyAdministratorPasswordAsync(actor.Id, request.CurrentPassword))
        return Results.BadRequest(new { error = "invalid_password" });
    try
    {
        await management.ReplaceAssignmentsAsync(actor.Id, id, request.ExpectedMemberIds, request.MemberIds);
        return Results.NoContent();
    }
    catch (KeyNotFoundException) { return Results.NotFound(); }
    catch (InvalidOperationException) { return Results.Conflict(new { error = "conflict" }); }
    catch (ArgumentException) { return Results.BadRequest(new { error = "invalid_input" }); }
});

app.MapPost("/api/v1/credentials/{id:guid}/transfer", async (HttpContext context, Guid id,
    TransferAssignmentRequest request, SessionService sessions, OrganizationManagementService management) =>
{
    var actor = await ResolveActor(context, sessions);
    if (actor is null) return Results.Unauthorized();
    if (actor.Role != MemberRole.Administrator) return Results.StatusCode(403);
    if (!await management.VerifyAdministratorPasswordAsync(actor.Id, request.CurrentPassword))
        return Results.BadRequest(new { error = "invalid_password" });
    try
    {
        await management.TransferAssignmentAsync(actor.Id, id, request.FromMemberId, request.ToMemberId);
        return Results.NoContent();
    }
    catch (KeyNotFoundException) { return Results.NotFound(); }
    catch (InvalidOperationException) { return Results.Conflict(new { error = "conflict" }); }
    catch (ArgumentException) { return Results.BadRequest(new { error = "invalid_input" }); }
});

app.MapPatch("/api/v1/credentials/{id:guid}/state", async (HttpContext context, Guid id,
    ChangeCredentialStateRequest request, SessionService sessions, OrganizationManagementService management) =>
{
    var actor = await ResolveActor(context, sessions);
    if (actor is null) return Results.Unauthorized();
    if (actor.Role != MemberRole.Administrator) return Results.StatusCode(403);
    if (!await management.VerifyAdministratorPasswordAsync(actor.Id, request.CurrentPassword))
        return Results.BadRequest(new { error = "invalid_password" });
    if (!Enum.TryParse<CredentialState>(request.State, true, out var state))
        return Results.BadRequest(new { error = "invalid_state" });
    try { return Results.Ok(await management.SetCredentialStateAsync(actor.Id, id, state)); }
    catch (KeyNotFoundException) { return Results.NotFound(); }
    catch (InvalidOperationException) { return Results.Conflict(new { error = "invalid_transition" }); }
    catch (ArgumentException) { return Results.BadRequest(new { error = "invalid_state" }); }
});

app.MapGet("/api/v1/audit", async (HttpContext context, SessionService sessions,
    OrganizationManagementService management) =>
{
    var actor = await ResolveActor(context, sessions);
    if (actor is null) return Results.Unauthorized();
    if (actor.Role != MemberRole.Administrator) return Results.StatusCode(403);
    return Results.Ok(await management.ListAuditAsync(actor.Id));
});

app.MapGet("/api/v1/me/activity", async (HttpContext context, SessionService sessions,
    OrganizationManagementService management) =>
{
    var actor = await ResolveActor(context, sessions);
    return actor is null ? Results.Unauthorized() : Results.Ok(await management.ListOwnAuditAsync(actor.Id));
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
    catch (UnauthorizedAccessException) { return Results.StatusCode(403); }
    catch (ArgumentException) { return Results.BadRequest(new { error = "invalid_input" }); }
    catch (DbUpdateException) { return Results.Conflict(new { error = "conflict" }); }
});

app.MapPost("/api/v1/first-password-change", async (FirstPasswordChangeRequest request,
    EnterpriseDbContext db, EmployeeIdentityService identities) =>
{
    if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrEmpty(request.TemporaryPassword) ||
        string.IsNullOrEmpty(request.NewPassword)) return Results.BadRequest(new { error = "invalid_input" });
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

static async Task<IResult> UpdateAssignment(HttpContext context, Guid credentialId, Guid memberId,
    AssignmentRequest request, SessionService sessions, OrganizationManagementService management)
{
    var actor = await ResolveActor(context, sessions);
    if (actor is null) return Results.Unauthorized();
    if (actor.Role != MemberRole.Administrator) return Results.StatusCode(403);
    if (!await management.VerifyAdministratorPasswordAsync(actor.Id, request.CurrentPassword))
        return Results.BadRequest(new { error = "invalid_password" });
    try { await management.SetAssignmentAsync(actor.Id, credentialId, memberId, request.Assigned);
        return Results.NoContent(); }
    catch (KeyNotFoundException) { return Results.NotFound(); }
    catch (InvalidOperationException) { return Results.Conflict(new { error = "invalid_transition" }); }
}

internal sealed record LoginRequest(string Username, string Password);
internal sealed record CreateEmployeeRequest(string Username, string TemporaryPassword);
internal sealed record FirstPasswordChangeRequest(string Username, string TemporaryPassword, string NewPassword);
internal sealed record ChangeStateRequest(string State, string CurrentPassword);
internal sealed record ChangeRoleRequest(string Role, string CurrentPassword);
internal sealed record ResetPasswordRequest(string TemporaryPassword, string CurrentPassword);
internal sealed record ChangeProfileRequest(string CurrentPassword, string Username, string? NewPassword);
internal sealed record ChangeCredentialStateRequest(string State, string CurrentPassword);
internal sealed record AssignmentRequest(bool Assigned, string CurrentPassword);
internal sealed record ReplaceAssignmentsRequest(Guid[] ExpectedMemberIds, Guid[] MemberIds, string CurrentPassword);
internal sealed record TransferAssignmentRequest(Guid FromMemberId, Guid ToMemberId, string CurrentPassword);
internal sealed record AdminPasswordRequest(string CurrentPassword);
