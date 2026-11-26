using Spre.Application;
using Spre.Domain;

internal static class CredentialLifecycleEndpoints
{
    internal static void MapCredentialLifecycle(this WebApplication app)
    {
        app.MapPost("/api/v1/credentials/{id:guid}/deletion", async (HttpContext context, Guid id, DeletionRequest request,
            SessionService sessions, OrganizationManagementService management) =>
        {
            var header = context.Request.Headers.Authorization.ToString();
            var actor = await sessions.ResolveAsync(header.StartsWith("Bearer ", StringComparison.Ordinal) ? header[7..] : null);
            if (actor is null) return Results.Unauthorized();
            if (actor.Role != MemberRole.Administrator) return Results.StatusCode(403);
            if (!await management.VerifyAdministratorPasswordAsync(actor.Id, request.CurrentPassword)) return Results.BadRequest(new { error = "invalid_password" });
            try
            {
                switch (request.Action)
                {
                    case "request": await management.RequestCredentialDeletionAsync(actor.Id, id, request.AlternativeAccessAcknowledged); break;
                    case "cancel": await management.CancelCredentialDeletionAsync(actor.Id, id); break;
                    case "finalize": await management.FinalizeCredentialDeletionAsync(actor.Id, id, request.ConfirmationLabel ?? "", request.AlternativeAccessAcknowledged); break;
                    default: return Results.BadRequest(new { error = "invalid_input" });
                }
                return Results.NoContent();
            }
            catch (KeyNotFoundException) { return Results.NotFound(); }
            catch (ArgumentException) { return Results.BadRequest(new { error = "invalid_input" }); }
            catch (InvalidOperationException) { return Results.Conflict(new { error = "invalid_transition" }); }
        }).RequireRateLimiting("managed");
    }
    private sealed record DeletionRequest(string Action, string CurrentPassword, bool AlternativeAccessAcknowledged, string? ConfirmationLabel);
}
