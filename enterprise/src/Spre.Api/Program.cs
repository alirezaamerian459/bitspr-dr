using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.DataProtection;
using System.Security.Cryptography.X509Certificates;
using System.Net;
using System.Threading.RateLimiting;
using Fido2NetLib;
using Microsoft.EntityFrameworkCore;
using Spre.Application;
using Spre.Domain;
using Spre.Persistence;

// The local container probe pins this service's configured certificate. It never disables
// certificate validation for application requests or remote clients.
if (args.Contains("--health-check"))
{
    try
    {
        var origin = new Uri(Environment.GetEnvironmentVariable("SPRE_PUBLIC_ORIGIN")!);
        using var expected = LoadCertificate("SPRE_TLS_CERT_PATH", "SPRE_TLS_CERT_PASSWORD_FILE");
        using var handler = new HttpClientHandler();
        handler.ServerCertificateCustomValidationCallback = (_, certificate, _, errors) => certificate is not null &&
            certificate.GetCertHashString(System.Security.Cryptography.HashAlgorithmName.SHA256) ==
            expected.GetCertHashString(System.Security.Cryptography.HashAlgorithmName.SHA256) &&
            (errors & System.Net.Security.SslPolicyErrors.RemoteCertificateNameMismatch) == 0;
        using var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(5) };
        using var request = new HttpRequestMessage(HttpMethod.Get,
            $"https://127.0.0.1:{Environment.GetEnvironmentVariable("SPRE_PORT") ?? "8443"}/health");
        request.Headers.Host = origin.Authority;
        using var response = await client.SendAsync(request);
        Environment.ExitCode = response.IsSuccessStatusCode ? 0 : 1;
    }
    catch { Environment.ExitCode = 1; }
    return;
}

var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    WebRootPath = Path.Combine(AppContext.BaseDirectory, "wwwroot")
});
builder.Logging.ClearProviders();
builder.Logging.AddConsole();
// Framework request/EF diagnostics may include query strings or parameter values.
// Keep operational failures to safe codes/types; audit records carry explicit safe fields.
builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning);
builder.Logging.AddFilter("Microsoft.EntityFrameworkCore.Database.Command", LogLevel.None);
builder.Logging.AddFilter("Microsoft.AspNetCore.Diagnostics.ExceptionHandlerMiddleware", LogLevel.None);
var accessMode = Environment.GetEnvironmentVariable("SPRE_ACCESS_MODE") ?? "loopback";
if (accessMode is not ("loopback" or "staging")) throw new InvalidOperationException("SPRE_ACCESS_MODE must be loopback or staging.");
var staging = accessMode == "staging";
var managedEnabled = Environment.GetEnvironmentVariable("SPRE_ENABLE_MANAGED_CREDENTIALS") == "true";
if (managedEnabled && !staging) throw new InvalidOperationException("Managed credential testing requires HTTPS staging mode.");
var port = Environment.GetEnvironmentVariable("SPRE_PORT") ?? "5274";
if (!int.TryParse(port, out var portNumber) || portNumber is < 1024 or > 65535)
    throw new InvalidOperationException("SPRE_PORT must be between 1024 and 65535.");
var requireMfa = Environment.GetEnvironmentVariable("SPRE_REQUIRE_MFA") != "false";
var loginMethod = Environment.GetEnvironmentVariable("SPRE_LOGIN_METHOD") ?? (staging ? "windows-hello" : "totp");
if (loginMethod is not ("totp" or "windows-hello"))
    throw new InvalidOperationException("SPRE_LOGIN_METHOD must be totp or windows-hello.");
if (staging && loginMethod == "totp" && Environment.GetEnvironmentVariable("SPRE_ALLOW_LEGACY_TOTP_TEST") != "true")
    throw new InvalidOperationException("HTTPS staging requires password plus Windows Hello; legacy TOTP is test-only.");
var auditRetentionDays = ParseAuditRetentionDays();
Uri? publicOrigin = null;
if (staging)
{
    if (!requireMfa) throw new InvalidOperationException("Staging requires MFA.");
    if (!Uri.TryCreate(Environment.GetEnvironmentVariable("SPRE_PUBLIC_ORIGIN"), UriKind.Absolute, out publicOrigin) ||
        publicOrigin.Scheme != "https" || publicOrigin.AbsolutePath != "/" ||
        !string.IsNullOrEmpty(publicOrigin.UserInfo + publicOrigin.Query + publicOrigin.Fragment))
        throw new InvalidOperationException("Staging requires an HTTPS SPRE_PUBLIC_ORIGIN containing only the server origin.");
    var tls = LoadCertificate("SPRE_TLS_CERT_PATH", "SPRE_TLS_CERT_PASSWORD_FILE", forTls: true);
    var bindAddress = Environment.GetEnvironmentVariable("SPRE_BIND_ADDRESS") ?? "0.0.0.0";
    if (!IPAddress.TryParse(bindAddress, out var bind)) throw new InvalidOperationException("Invalid SPRE_BIND_ADDRESS.");
    builder.WebHost.ConfigureKestrel(options => options.Listen(bind, portNumber, endpoint => endpoint.UseHttps(tls)));
}
else builder.WebHost.UseUrls($"http://127.0.0.1:{portNumber}");
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 128 * 1024);
var databasePath = Environment.GetEnvironmentVariable("SPRE_DATABASE_PATH") ?? Environment.GetEnvironmentVariable("SPRE_DEV_DB_PATH")
    ?? Path.Combine(AppContext.BaseDirectory, "spre-development.db");
if (staging && (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("SPRE_DATABASE_PATH")) ||
    string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("SPRE_KEY_RING_PATH"))))
    throw new InvalidOperationException("Staging requires explicit persistent database and key-ring paths.");
var keyRingPath = Environment.GetEnvironmentVariable("SPRE_KEY_RING_PATH")
    ?? Path.Combine(Path.GetDirectoryName(Path.GetFullPath(databasePath))!, ".spre-keys");
Directory.CreateDirectory(keyRingPath);
if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(keyRingPath,
    UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
var dataProtection = builder.Services.AddDataProtection().SetApplicationName("SPR Enterprise")
    .PersistKeysToFileSystem(new DirectoryInfo(keyRingPath));
var protectionCertificatePath = Environment.GetEnvironmentVariable("SPRE_PROTECTION_CERT_PATH");
if (!string.IsNullOrEmpty(protectionCertificatePath))
{
    dataProtection.ProtectKeysWithCertificate(LoadCertificate("SPRE_PROTECTION_CERT_PATH", "SPRE_PROTECTION_CERT_PASSWORD_FILE"));
}
else if (staging || (!OperatingSystem.IsWindows() && requireMfa))
    throw new InvalidOperationException("A protection certificate is required for staging and Linux MFA.");
else if (OperatingSystem.IsWindows()) dataProtection.ProtectKeysWithDpapi();
builder.Services.AddDbContext<EnterpriseDbContext>(options =>
    options.UseSqlite(new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder { DataSource = databasePath }.ToString()));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(new SessionPolicy(requireMfa));
builder.Services.AddSingleton(new DevicePolicy(staging ? publicOrigin!.GetLeftPart(UriPartial.Authority) : null));
builder.Services.AddScoped<IPasswordHasher<MemberRow>, PasswordHasher<MemberRow>>();
builder.Services.AddScoped<EmployeeIdentityService>();
builder.Services.AddScoped<SessionService>();
builder.Services.AddScoped<OrganizationManagementService>();
builder.Services.AddScoped<MfaService>();
builder.Services.AddScoped<DeviceService>();
builder.Services.AddScoped<WindowsHelloLoginService>();
builder.Services.AddScoped<ManagedCredentialService>();
builder.Services.AddScoped<CredentialTransferService>();
builder.Services.AddScoped<NativeTransferAuthorizationService>();
builder.Services.AddScoped<ManagedPolicyService>();
builder.Services.AddSingleton(new AuditRetentionPolicy(auditRetentionDays));
builder.Services.AddHostedService<AuditRetentionHostedService>();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("authentication", context =>
    RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 5, Window = TimeSpan.FromMinutes(1), QueueLimit = 0
        }));
    options.AddPolicy("mfa", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("managed", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 120, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});

var app = builder.Build();
app.UseExceptionHandler(handler => handler.Run(async context =>
{
    var failure = context.Features.Get<Microsoft.AspNetCore.Diagnostics.IExceptionHandlerFeature>()?.Error;
    app.Logger.LogError("Request failed ({FailureType}); trace {TraceId}.", failure?.GetType().Name ?? "Unknown", context.TraceIdentifier);
    context.Response.StatusCode = StatusCodes.Status500InternalServerError;
    await context.Response.WriteAsJsonAsync(new { error = "server_error" });
}));
app.Use(async (context, next) =>
{
    if (context.Connection.RemoteIpAddress is not { } remoteAddress ||
        (!staging && !IPAddress.IsLoopback(remoteAddress)) || (staging && !context.Request.IsHttps))
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return;
    }
    if (staging && (!string.Equals(context.Request.Host.Host, publicOrigin!.Host, StringComparison.OrdinalIgnoreCase) ||
        (context.Request.Host.Port ?? 443) != publicOrigin.Port))
    {
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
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
    await EnterpriseDatabase.InitializeAsync(db, Environment.GetEnvironmentVariable("SPRE_ADOPT_LEGACY_SCHEMA") == "true");
    if (!await db.Organizations.AnyAsync())
    {
        var bootstrapFile = Environment.GetEnvironmentVariable("SPRE_BOOTSTRAP_PASSWORD_FILE");
        var adminPassword = !string.IsNullOrEmpty(bootstrapFile) ? File.ReadAllText(bootstrapFile).TrimEnd('\r', '\n') :
            !staging ? Environment.GetEnvironmentVariable("SPRE_DEV_ADMIN_PASSWORD") : null;
        if (string.IsNullOrEmpty(adminPassword) || adminPassword.Length < 15)
            throw new InvalidOperationException("A bootstrap password file (or loopback development password) is required for first startup.");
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

app.MapGet("/health", async (EnterpriseDbContext db) => await db.Database.CanConnectAsync()
    ? Results.Ok(new { status = "ok" }) : Results.StatusCode(503));
app.MapDeviceEndpoints();
app.MapManagedEndpoints(managedEnabled);
app.MapCredentialLifecycle();

app.MapPost("/api/v1/login", async (LoginRequest request, EnterpriseDbContext db,
    EmployeeIdentityService identities, SessionService sessions, MfaService mfa,
    WindowsHelloLoginService windowsHello) =>
{
    var org = await db.Organizations.SingleOrDefaultAsync();
    if (org is null) return Results.Unauthorized();
    var member = await identities.VerifyActiveCredentialsAsync(org.Id, request.Username, request.Password);
    if (member is null) return Results.Unauthorized();
    if (loginMethod == "windows-hello")
        return Results.Ok(await windowsHello.BeginAsync(member.Id));
    if (requireMfa || await db.Mfa.AnyAsync(m => m.MemberId == member.Id && m.Enabled))
        return Results.Ok(await mfa.BeginAsync(member.Id));
    var token = await sessions.CreateAsync(member.Id);
    return Results.Ok(new { accessToken = token, expiresInSeconds = 8 * 60 * 60 });
}).RequireRateLimiting("authentication");

app.MapPost("/api/v1/login/windows-hello", async (WindowsHelloLoginRequest request,
    WindowsHelloLoginService windowsHello) =>
{
    try
    {
        var token = await windowsHello.CompleteAsync(request.Ticket, request.Registration, request.Assertion);
        return token is null ? Results.Unauthorized() : Results.Ok(new { accessToken = token, expiresInSeconds = 8 * 60 * 60 });
    }
    catch (UnauthorizedAccessException) { return Results.Unauthorized(); }
    catch (Fido2VerificationException) { return Results.BadRequest(new { error = "invalid_windows_hello" }); }
    catch (InvalidOperationException) { return Results.Conflict(new { error = "windows_hello_unavailable" }); }
}).RequireRateLimiting("authentication");

app.MapPost("/api/v1/mfa/enrollment", async (MfaTicketRequest request, MfaService mfa) =>
{
    try { return Results.Ok(await mfa.BeginEnrollmentAsync(request.Ticket)); }
    catch (UnauthorizedAccessException) { return Results.Unauthorized(); }
}).RequireRateLimiting("mfa");

app.MapPost("/api/v1/mfa/complete", async (MfaCodeRequest request, MfaService mfa) =>
{
    try
    {
        var result = await mfa.CompleteAsync(request.Ticket, request.Code);
        return result is null ? Results.Unauthorized() : Results.Ok(result);
    }
    catch (UnauthorizedAccessException) { return Results.Unauthorized(); }
    catch (DbUpdateConcurrencyException) { return Results.Unauthorized(); }
}).RequireRateLimiting("mfa");

app.MapPost("/api/v1/me/recovery-codes", async (HttpContext context, RecoveryCodesRequest request, SessionService sessions, MfaService mfa) =>
{
    var actor = await ResolveActor(context, sessions);
    if (actor is null) return Results.Unauthorized();
    try { return Results.Ok(new { recoveryCodes = await mfa.RegenerateRecoveryCodesAsync(actor.Id,
        context.Request.Headers.Authorization.ToString()[7..], request.CurrentPassword, request.Code) }); }
    catch (UnauthorizedAccessException) { return Results.BadRequest(new { error = "invalid_verification" }); }
    catch (DbUpdateConcurrencyException) { return Results.BadRequest(new { error = "invalid_verification" }); }
}).RequireRateLimiting("mfa");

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

app.MapPost("/api/v1/employees/{id:guid}/reset-mfa", async (HttpContext context, Guid id,
    AdminPasswordRequest request, SessionService sessions, OrganizationManagementService management) =>
{
    var actor = await ResolveActor(context, sessions);
    if (actor is null) return Results.Unauthorized();
    if (actor.Role != MemberRole.Administrator) return Results.StatusCode(403);
    if (!await management.VerifyAdministratorPasswordAsync(actor.Id, request.CurrentPassword))
        return Results.BadRequest(new { error = "invalid_password" });
    try { await management.ResetEmployeeMfaAsync(actor.Id, id); return Results.NoContent(); }
    catch (KeyNotFoundException) { return Results.NotFound(); }
    catch (InvalidOperationException) { return Results.Conflict(new { error = "invalid_transition" }); }
}).RequireRateLimiting("mfa");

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

app.MapGet("/api/v1/credentials/summary", async (HttpContext context, SessionService sessions,
    OrganizationManagementService management) =>
{
    var actor = await ResolveActor(context, sessions);
    return actor is null ? Results.Unauthorized() : Results.Ok(await management.CredentialSummaryAsync(actor.Id));
});

app.MapGet("/api/v1/credentials", async (HttpContext context, int? offset, int? limit, string? search, Guid? assigneeId, bool? publicOnly, SessionService sessions,
    OrganizationManagementService management) =>
{
    var actor = await ResolveActor(context, sessions);
    if (actor is null) return Results.Unauthorized();
    try { return Results.Ok(await management.ListCredentialsAsync(actor.Id, offset ?? 0, limit ?? 100, search, assigneeId, publicOnly ?? false)); }
    catch (ArgumentException) { return Results.BadRequest(new { error = "invalid_input" }); }
    catch (UnauthorizedAccessException) { return Results.NotFound(); }
});

app.MapGet("/api/v1/credentials/{id:guid}/access", async (HttpContext context, Guid id,
    SessionService sessions, OrganizationManagementService management) =>
{
    var actor = await ResolveActor(context, sessions);
    if (actor is null) return Results.Unauthorized();
    return await management.CanUseCredentialAsync(actor.Id, id)
        ? Results.Ok(new { allowed = true }) : Results.NotFound();
});

app.MapGet("/api/v1/credentials/{id:guid}/external-binding", async (HttpContext context, Guid id,
    SessionService sessions, ManagedCredentialService managedCredentials) =>
{
    var actor = await ResolveActor(context, sessions);
    if (actor is null) return Results.Unauthorized();
    var binding = await managedCredentials.GetExternalBindingAsync(actor.Id, id);
    return binding is null ? Results.NotFound() : Results.Ok(binding);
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

// Native transfer coordination. SPR never receives or exports a Bitwarden
// vault file; employees complete the encrypted native export/import themselves.
app.MapPost("/api/v1/transfers", async (HttpContext context, CredentialTransferRequest request,
    SessionService sessions, OrganizationManagementService management, CredentialTransferService transfers) =>
{
    var actor = await ResolveActor(context, sessions);
    if (actor is null) return Results.Unauthorized();
    if (actor.Role != MemberRole.Administrator) return Results.StatusCode(403);
    if (!await management.VerifyAdministratorPasswordAsync(actor.Id, request.CurrentPassword))
        return Results.BadRequest(new { error = "invalid_password" });
    if (!Enum.TryParse<CredentialTransferKind>(request.Kind, true, out var kind))
        return Results.BadRequest(new { error = "invalid_kind" });
    try
    {
        return Results.Ok(await transfers.PrepareAsync(actor.Id, kind, request.SourceMemberId,
            request.DestinationMemberId, request.CredentialIds));
    }
    catch (KeyNotFoundException) { return Results.NotFound(); }
    catch (InvalidOperationException error) { return Results.Conflict(new { error = error.Message }); }
    catch (ArgumentException) { return Results.BadRequest(new { error = "invalid_input" }); }
});

app.MapGet("/api/v1/transfers", async (HttpContext context, int? offset, int? limit,
    SessionService sessions, CredentialTransferService transfers) =>
{
    var actor = await ResolveActor(context, sessions);
    if (actor is null) return Results.Unauthorized();
    if (actor.Role != MemberRole.Administrator) return Results.StatusCode(403);
    try { return Results.Ok(await transfers.ListAsync(actor.Id, offset ?? 0, limit ?? 50)); }
    catch (ArgumentException) { return Results.BadRequest(new { error = "invalid_input" }); }
});

app.MapGet("/api/v1/transfers/{id:guid}", async (HttpContext context, Guid id,
    SessionService sessions, CredentialTransferService transfers) =>
{
    var actor = await ResolveActor(context, sessions);
    if (actor is null) return Results.Unauthorized();
    if (actor.Role != MemberRole.Administrator) return Results.StatusCode(403);
    try { return Results.Ok(await transfers.GetAsync(actor.Id, id)); }
    catch (KeyNotFoundException) { return Results.NotFound(); }
});

app.MapPost("/api/v1/transfers/{id:guid}/cancel", async (HttpContext context, Guid id,
    AdminPasswordRequest request, SessionService sessions, OrganizationManagementService management,
    CredentialTransferService transfers) =>
{
    var actor = await ResolveActor(context, sessions);
    if (actor is null) return Results.Unauthorized();
    if (actor.Role != MemberRole.Administrator) return Results.StatusCode(403);
    if (!await management.VerifyAdministratorPasswordAsync(actor.Id, request.CurrentPassword))
        return Results.BadRequest(new { error = "invalid_password" });
    try { await transfers.CancelAsync(actor.Id, id); return Results.NoContent(); }
    catch (KeyNotFoundException) { return Results.NotFound(); }
    catch (InvalidOperationException) { return Results.Conflict(new { error = "closed_transfer" }); }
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

app.MapPatch("/api/v1/credentials/{id:guid}/visibility", async (HttpContext context, Guid id,
    ChangeCredentialVisibilityRequest request, SessionService sessions, OrganizationManagementService management) =>
{
    var actor = await ResolveActor(context, sessions);
    if (actor is null) return Results.Unauthorized();
    if (actor.Role != MemberRole.Administrator) return Results.StatusCode(403);
    if (!await management.VerifyAdministratorPasswordAsync(actor.Id, request.CurrentPassword))
        return Results.BadRequest(new { error = "invalid_password" });
    try { return Results.Ok(await management.SetCredentialVisibilityAsync(actor.Id, id, request.IsPublic)); }
    catch (KeyNotFoundException) { return Results.NotFound(); }
    catch (InvalidOperationException) { return Results.Conflict(new { error = "invalid_transition" }); }
});

app.MapGet("/api/v1/audit", async (HttpContext context, int? offset, int? limit, string? action, Guid? actorId,
    DateTimeOffset? fromUtc, DateTimeOffset? toUtc, SessionService sessions,
    OrganizationManagementService management) =>
{
    var actor = await ResolveActor(context, sessions);
    if (actor is null) return Results.Unauthorized();
    if (actor.Role != MemberRole.Administrator) return Results.StatusCode(403);
    try { return Results.Ok(await management.ListAuditAsync(actor.Id, offset ?? 0, limit ?? 100,
        new AuditFilter(action, actorId, fromUtc, toUtc))); }
    catch (ArgumentException) { return Results.BadRequest(new { error = "invalid_input" }); }
});

app.MapGet("/api/v1/audit/export", async (HttpContext context, string? action, Guid? actorId,
    DateTimeOffset? fromUtc, DateTimeOffset? toUtc, SessionService sessions,
    OrganizationManagementService management) =>
{
    var actor = await ResolveActor(context, sessions);
    if (actor is null) return Results.Unauthorized();
    if (actor.Role != MemberRole.Administrator) return Results.StatusCode(403);
    try
    {
        var rows = await management.ExportAuditAsync(actor.Id, new AuditFilter(action, actorId, fromUtc, toUtc));
        var csv = new System.Text.StringBuilder("id,actorId,targetId,action,result,occurredAtUtc\r\n");
        foreach (var row in rows)
        {
            csv.Append(Csv(row.Id.ToString("D"))).Append(',')
                .Append(Csv(row.ActorId.ToString("D"))).Append(',')
                .Append(Csv(row.TargetId.ToString("D"))).Append(',')
                .Append(Csv(row.Action)).Append(',')
                .Append(Csv(row.Result)).Append(',')
                .Append(Csv(row.OccurredAtUtc.ToUniversalTime().ToString("O")))
                .Append("\r\n");
        }
        return Results.File(System.Text.Encoding.UTF8.GetBytes(csv.ToString()), "text/csv; charset=utf-8", "audit.csv");
    }
    catch (ArgumentException) { return Results.BadRequest(new { error = "invalid_input" }); }
    catch (InvalidOperationException) { return Results.StatusCode(StatusCodes.Status413PayloadTooLarge); }
});

app.MapGet("/api/v1/me/activity", async (HttpContext context, int? offset, int? limit, SessionService sessions,
    OrganizationManagementService management) =>
{
    var actor = await ResolveActor(context, sessions);
    if (actor is null) return Results.Unauthorized();
    try { return Results.Ok(await management.ListOwnAuditAsync(actor.Id, offset ?? 0, limit ?? 100)); }
    catch (ArgumentException) { return Results.BadRequest(new { error = "invalid_input" }); }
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

static string Csv(string value) => $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";

static int ParseAuditRetentionDays()
{
    var value = Environment.GetEnvironmentVariable("SPRE_AUDIT_RETENTION_DAYS");
    if (string.IsNullOrWhiteSpace(value)) return 0;
    if (!int.TryParse(value, out var days) || days is < 30 or > 3650)
        throw new InvalidOperationException("SPRE_AUDIT_RETENTION_DAYS must be empty/0 or between 30 and 3650.");
    return days;
}

static X509Certificate2 LoadCertificate(string pathSetting, string passwordFileSetting, bool forTls = false)
{
    var path = Environment.GetEnvironmentVariable(pathSetting) ?? throw new InvalidOperationException($"{pathSetting} is required.");
    var passwordFile = Environment.GetEnvironmentVariable(passwordFileSetting) ?? throw new InvalidOperationException($"{passwordFileSetting} is required.");
    // Windows Schannel and ASP.NET Data Protection need a persisted key container;
    // ephemeral import can fail later when the key is used by the provider.
    var storage = OperatingSystem.IsWindows()
        ? X509KeyStorageFlags.MachineKeySet
        : X509KeyStorageFlags.EphemeralKeySet;
    var certificate = X509CertificateLoader.LoadPkcs12FromFile(path, File.ReadAllText(passwordFile).TrimEnd('\r', '\n'), storage);
    if (!certificate.HasPrivateKey || certificate.NotBefore.ToUniversalTime() > DateTime.UtcNow || certificate.NotAfter.ToUniversalTime() <= DateTime.UtcNow)
        throw new InvalidOperationException("Certificate requires a private key and current validity.");
    return certificate;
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
internal sealed record WindowsHelloLoginRequest(string Ticket,
    AuthenticatorAttestationRawResponse? Registration,
    AuthenticatorAssertionRawResponse? Assertion);
internal sealed record MfaTicketRequest(string Ticket);
internal sealed record MfaCodeRequest(string Ticket, string Code);
internal sealed record RecoveryCodesRequest(string CurrentPassword, string Code);
internal sealed record CreateEmployeeRequest(string Username, string TemporaryPassword);
internal sealed record FirstPasswordChangeRequest(string Username, string TemporaryPassword, string NewPassword);
internal sealed record ChangeStateRequest(string State, string CurrentPassword);
internal sealed record ChangeRoleRequest(string Role, string CurrentPassword);
internal sealed record ResetPasswordRequest(string TemporaryPassword, string CurrentPassword);
internal sealed record ChangeProfileRequest(string CurrentPassword, string Username, string? NewPassword);
internal sealed record ChangeCredentialStateRequest(string State, string CurrentPassword);
internal sealed record ChangeCredentialVisibilityRequest(bool IsPublic, string CurrentPassword);
internal sealed record AssignmentRequest(bool Assigned, string CurrentPassword);
internal sealed record ReplaceAssignmentsRequest(Guid[] ExpectedMemberIds, Guid[] MemberIds, string CurrentPassword);
internal sealed record TransferAssignmentRequest(Guid FromMemberId, Guid ToMemberId, string CurrentPassword);
internal sealed record CredentialTransferRequest(string Kind, Guid? SourceMemberId, Guid? DestinationMemberId,
    Guid[]? CredentialIds, string CurrentPassword);
internal sealed record AdminPasswordRequest(string CurrentPassword);
