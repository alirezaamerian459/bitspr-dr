using Fido2NetLib;
using Spre.Application;
using Spre.Domain;

internal static class DeviceEndpoints
{
    internal static void MapDeviceEndpoints(this WebApplication app)
    {
        var routes = app.MapGroup("/api/v1/devices").RequireRateLimiting("mfa");
        routes.MapGet("", async (HttpContext context, SessionService sessions, DeviceService devices) =>
        {
            var actor = await sessions.ResolveAsync(Token(context));
            return actor is null ? Results.Unauthorized() : Results.Ok(new { available = devices.Available, items = await devices.ListAsync(actor.Id) });
        });
        routes.MapPost("/registration/options", async (HttpContext context, RegisterDeviceRequest request,
            SessionService sessions, DeviceService devices) =>
        {
            var actor = await sessions.ResolveAsync(Token(context));
            if (actor is null) return Results.Unauthorized();
            return await Run(async () => Results.Ok(await devices.BeginRegistrationAsync(actor.Id, Token(context), request.Name, request.CurrentPassword)));
        });
        routes.MapPost("/registration/complete", async (HttpContext context, CompleteRegistrationRequest request,
            SessionService sessions, DeviceService devices) =>
        {
            var actor = await sessions.ResolveAsync(Token(context));
            if (actor is null) return Results.Unauthorized();
            if (request.Credential is null) return Results.BadRequest(new { error = "invalid_input" });
            return await Run(async () => Results.Ok(await devices.CompleteRegistrationAsync(actor.Id, Token(context), request.CeremonyId, request.Credential)));
        });
        routes.MapPatch("/{id:guid}/state", async (HttpContext context, Guid id, DeviceStateRequest request,
            SessionService sessions, DeviceService devices, OrganizationManagementService management) =>
        {
            var actor = await sessions.ResolveAsync(Token(context));
            if (actor is null) return Results.Unauthorized();
            if (actor.Role != MemberRole.Administrator) return Results.StatusCode(403);
            if (!await management.VerifyAdministratorPasswordAsync(actor.Id, request.CurrentPassword))
                return Results.BadRequest(new { error = "invalid_password" });
            return await Run(async () => { await devices.ChangeStateAsync(actor.Id, id, request.State); return Results.NoContent(); });
        });
        routes.MapPost("/{id:guid}/binding/options", async (HttpContext context, Guid id,
            SessionService sessions, DeviceService devices) =>
        {
            var actor = await sessions.ResolveAsync(Token(context));
            if (actor is null) return Results.Unauthorized();
            return await Run(async () => Results.Ok(await devices.BeginBindingAsync(actor.Id, Token(context), id)));
        });
        routes.MapPost("/binding/complete", async (HttpContext context, CompleteBindingRequest request,
            SessionService sessions, DeviceService devices) =>
        {
            var actor = await sessions.ResolveAsync(Token(context));
            if (actor is null) return Results.Unauthorized();
            if (request.Credential is null) return Results.BadRequest(new { error = "invalid_input" });
            return await Run(async () => { await devices.CompleteBindingAsync(actor.Id, Token(context), request.CeremonyId, request.Credential); return Results.NoContent(); });
        });
    }
    private static string Token(HttpContext context)
    {
        var header = context.Request.Headers.Authorization.ToString();
        return header.StartsWith("Bearer ", StringComparison.Ordinal) ? header[7..] : "";
    }
    private static async Task<IResult> Run(Func<Task<IResult>> work)
    {
        try { return await work(); }
        catch (UnauthorizedAccessException) { return Results.Unauthorized(); }
        catch (KeyNotFoundException) { return Results.NotFound(); }
        catch (NotSupportedException) { return Results.Conflict(new { error = "device_unavailable" }); }
        catch (Fido2VerificationException) { return Results.BadRequest(new { error = "invalid_device_proof" }); }
        catch (ArgumentException) { return Results.BadRequest(new { error = "invalid_input" }); }
        catch (InvalidOperationException) { return Results.Conflict(new { error = "invalid_transition" }); }
        catch (Microsoft.EntityFrameworkCore.DbUpdateException) { return Results.Conflict(new { error = "conflict" }); }
    }
    private sealed record RegisterDeviceRequest(string Name, string CurrentPassword);
    private sealed record CompleteRegistrationRequest(Guid CeremonyId, AuthenticatorAttestationRawResponse Credential);
    private sealed record CompleteBindingRequest(Guid CeremonyId, AuthenticatorAssertionRawResponse Credential);
    private sealed record DeviceStateRequest(int State, string CurrentPassword);
}
