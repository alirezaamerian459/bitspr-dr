using System.Text.Json;
using Fido2NetLib;
using Spre.Application;
using Spre.Domain;

internal static class ManagedEndpoints
{
    internal static void MapManagedEndpoints(this WebApplication app, bool enabled)
    {
        // The native Bitwarden authenticator is the provider-facing path. Central
        // server-side signing stays isolated unless explicitly enabled for a reviewed
        // staging experiment.
        var centralEnabled = Environment.GetEnvironmentVariable("SPRE_ENABLE_CENTRAL_AUTHENTICATOR") == "true";
        var routes = app.MapGroup("/api/v1/managed").RequireRateLimiting("managed");
        routes.MapGet("/status", async (HttpContext context, SessionService sessions) =>
            await sessions.ResolveAsync(Token(context)) is null ? Results.Unauthorized() : Results.Ok(new {
                enabled, credentialMode = centralEnabled ? "central" : "external",
                providerCompatibility = centralEnabled ? "unverified" : "bitwarden-native",
                requiresPerOperationAuthenticator = centralEnabled }));
        routes.MapPost("/external-credentials", async (HttpContext context, ExternalCredentialRequest request,
            SessionService sessions, ManagedCredentialService keys) =>
        {
            var actor = await sessions.ResolveAsync(Token(context));
            if (actor is null) return Results.Unauthorized();
            if (!enabled) return Disabled();
            return await Run(async () => Results.Ok(new {
                credentialId = await keys.RegisterExternalCredentialAsync(actor.Id, Token(context),
                    request.RelyingPartyId, request.Origin, request.AccountLabel, request.ProviderCredentialId) }));
        });
        routes.MapPost("/external-credentials/reconcile", async (HttpContext context,
            ExternalCredentialObservation request, SessionService sessions, ManagedCredentialService keys) =>
        {
            var actor = await sessions.ResolveAsync(Token(context));
            if (actor is null) return Results.Unauthorized();
            if (!enabled) return Disabled();
            return await Run(async () => Results.Ok(await keys.ObserveExternalBindingAsync(actor.Id, Token(context), request)));
        });
        routes.MapPost("/external-use", async (HttpContext context, ExternalUseRequest request,
            SessionService sessions, ManagedCredentialService keys) =>
        {
            var actor = await sessions.ResolveAsync(Token(context));
            if (actor is null) return Results.Unauthorized();
            if (!enabled) return Disabled();
            return await Run(async () => Results.Ok(await keys.AuthorizeExternalUseAsync(actor.Id, Token(context),
                request.RelyingPartyId, request.Origin, request.AccountHint)));
        });
        routes.MapPost("/candidates", async (HttpContext context, CandidateRequest request, SessionService sessions, ManagedCredentialService keys) =>
        {
            var actor = await sessions.ResolveAsync(Token(context));
            if (actor is null) return Results.Unauthorized();
            if (!enabled || !centralEnabled) return Disabled();
            return await Run(async () => Results.Ok(await keys.CandidatesAsync(actor.Id, Token(context), request.RelyingPartyId, request.Origin, request.AllowCredentialIds, request.AccountHint)));
        });
        routes.MapPost("/candidates/page", async (HttpContext context, CandidatePageRequest request,
            SessionService sessions, ManagedCredentialService keys) =>
        {
            var actor = await sessions.ResolveAsync(Token(context));
            if (actor is null) return Results.Unauthorized();
            if (!enabled || !centralEnabled) return Disabled();
            return await Run(async () => Results.Ok(await keys.CandidatesPageAsync(actor.Id, Token(context),
                request.RelyingPartyId, request.Origin, request.AllowCredentialIds, request.AccountHint,
                request.Offset ?? 0, request.Limit ?? 100)));
        });
        routes.MapPost("/registration/options", async (HttpContext context, ManagedRegistrationRequest request, SessionService sessions, ManagedCredentialService keys) =>
        {
            var actor = await sessions.ResolveAsync(Token(context));
            if (actor is null) return Results.Unauthorized();
            if (!enabled || !centralEnabled) return Disabled();
            return await Run(async () => Results.Ok(await keys.BeginRegistrationAsync(actor.Id, Token(context), request)));
        });
        routes.MapPost("/assertion/options", async (HttpContext context, ManagedAssertionRequest request, SessionService sessions, ManagedCredentialService keys) =>
        {
            var actor = await sessions.ResolveAsync(Token(context));
            if (actor is null) return Results.Unauthorized();
            if (!enabled || !centralEnabled) return Disabled();
            return await Run(async () => Results.Ok(await keys.BeginAssertionAsync(actor.Id, Token(context), request)));
        });
        routes.MapGet("/operations/{id:guid}", async (HttpContext context, Guid id, SessionService sessions, ManagedCredentialService keys) =>
        {
            var actor = await sessions.ResolveAsync(Token(context));
            if (actor is null) return Results.Unauthorized();
            if (!enabled || !centralEnabled) return Disabled();
            return await Run(async () => Results.Ok(await keys.GetOperationAsync(actor.Id, Token(context), id)));
        });
        routes.MapPost("/operations/{id:guid}/complete", async (HttpContext context, Guid id, CompleteOperationRequest request,
            SessionService sessions, ManagedCredentialService keys) =>
        {
            var actor = await sessions.ResolveAsync(Token(context));
            if (actor is null) return Results.Unauthorized();
            if (!enabled || !centralEnabled) return Disabled();
            if (request.Proof is null) return Results.BadRequest(new { error = "invalid_input" });
            return await Run(async () => Results.Ok(await keys.CompleteAsync(actor.Id, Token(context), id, request.Proof)));
        });
        routes.MapDelete("/operations/{id:guid}", async (HttpContext context, Guid id, SessionService sessions, ManagedCredentialService keys) =>
        {
            var actor = await sessions.ResolveAsync(Token(context));
            if (actor is null) return Results.Unauthorized();
            if (!enabled || !centralEnabled) return Disabled();
            return await Run(async () => { await keys.CancelAsync(actor.Id, Token(context), id); return Results.NoContent(); });
        });
        routes.MapGet("/permissions", async (HttpContext context, SessionService sessions, ManagedPolicyService policy) =>
        {
            var actor = await sessions.ResolveAsync(Token(context));
            if (actor is null) return Results.Unauthorized();
            if (actor.Role != MemberRole.Administrator) return Results.StatusCode(403);
            return Results.Ok(await policy.ListPermissionsAsync(actor.Id));
        });
        routes.MapPut("/permissions/{id:guid}", async (HttpContext context, Guid id, PermissionRequest request,
            SessionService sessions, ManagedPolicyService policy, OrganizationManagementService management) =>
        {
            var actor = await sessions.ResolveAsync(Token(context));
            if (actor is null) return Results.Unauthorized();
            if (actor.Role != MemberRole.Administrator) return Results.StatusCode(403);
            if (!await management.VerifyAdministratorPasswordAsync(actor.Id, request.CurrentPassword)) return Results.BadRequest(new { error = "invalid_password" });
            return await Run(async () => { await policy.SetPermissionsAsync(actor.Id, id, request.CanRegister, request.CanUse); return Results.NoContent(); });
        });
        routes.MapGet("/rules", async (HttpContext context, SessionService sessions, ManagedPolicyService policy) =>
        {
            var actor = await sessions.ResolveAsync(Token(context));
            if (actor is null) return Results.Unauthorized();
            if (actor.Role != MemberRole.Administrator) return Results.StatusCode(403);
            return Results.Ok(await policy.ListRulesAsync(actor.Id));
        });
        routes.MapPost("/rules", async (HttpContext context, RuleRequest request, SessionService sessions,
            ManagedPolicyService policy, OrganizationManagementService management) =>
        {
            var actor = await sessions.ResolveAsync(Token(context));
            if (actor is null) return Results.Unauthorized();
            if (actor.Role != MemberRole.Administrator) return Results.StatusCode(403);
            if (!await management.VerifyAdministratorPasswordAsync(actor.Id, request.CurrentPassword)) return Results.BadRequest(new { error = "invalid_password" });
            if (request.Enabled && !request.CompanyAccountsAcknowledged) return Results.BadRequest(new { error = "invalid_input" });
            return await Run(async () => { await policy.SetRuleAsync(actor.Id, request.RelyingPartyId, request.Origin, request.Enabled); return Results.NoContent(); });
        });
    }
    private static IResult Disabled() => Results.Conflict(new { error = "managed_disabled" });
    private static string Token(HttpContext context)
    {
        var header = context.Request.Headers.Authorization.ToString();
        return header.StartsWith("Bearer ", StringComparison.Ordinal) ? header[7..] : "";
    }
    private static async Task<IResult> Run(Func<Task<IResult>> work)
    {
        try { return await work(); }
        catch (ManagedAccessException error) { return Results.Json(new { error = error.Code }, statusCode: StatusCodes.Status403Forbidden); }
        catch (UnauthorizedAccessException) { return Results.StatusCode(403); }
        catch (KeyNotFoundException) { return Results.NotFound(); }
        catch (JsonException) { return Results.BadRequest(new { error = "invalid_input" }); }
        catch (Fido2VerificationException) { return Results.BadRequest(new { error = "invalid_device_proof" }); }
        catch (ArgumentException) { return Results.BadRequest(new { error = "invalid_input" }); }
        catch (InvalidOperationException) { return Results.Conflict(new { error = "invalid_transition" }); }
        catch (Microsoft.EntityFrameworkCore.DbUpdateException) { return Results.Conflict(new { error = "conflict" }); }
    }
    private sealed record CandidateRequest(string RelyingPartyId, string Origin, string[]? AllowCredentialIds, string? AccountHint);
    private sealed record CandidatePageRequest(string RelyingPartyId, string Origin, string[]? AllowCredentialIds,
        string? AccountHint, int? Offset, int? Limit);
    private sealed record ExternalCredentialRequest(string RelyingPartyId, string Origin, string AccountLabel,
        string? ProviderCredentialId);
    private sealed record ExternalUseRequest(string RelyingPartyId, string Origin, string? AccountHint);
    private sealed record CompleteOperationRequest(AuthenticatorAssertionRawResponse Proof);
    private sealed record PermissionRequest(bool CanRegister, bool CanUse, string CurrentPassword);
    private sealed record RuleRequest(string RelyingPartyId, string Origin, bool Enabled, bool CompanyAccountsAcknowledged, string CurrentPassword);
}
