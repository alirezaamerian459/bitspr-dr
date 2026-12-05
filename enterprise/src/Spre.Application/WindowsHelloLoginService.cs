using System.Security.Cryptography;
using System.Text.Json;
using Fido2NetLib;
using Microsoft.EntityFrameworkCore;
using Spre.Domain;
using Spre.Persistence;

namespace Spre.Application;

public sealed record WindowsHelloLoginChallenge(string Status, string Ticket, JsonElement PublicKey,
    int ExpiresInSeconds = 120);

public sealed class WindowsHelloLoginService(EnterpriseDbContext database, DeviceService devices,
    SessionService sessions, TimeProvider clock)
{
    public async Task<WindowsHelloLoginChallenge> BeginAsync(Guid memberId)
    {
        var member = await database.Members.AsNoTracking().SingleOrDefaultAsync(m =>
            m.Id == memberId && m.State == (int)MemberState.Active && !m.MustChangePassword)
            ?? throw new UnauthorizedAccessException();
        var existing = await database.Devices.Where(d => d.MemberId == memberId && d.OrganizationId == member.OrganizationId &&
            d.State != 2 && !d.BackupEligible).OrderBy(d => d.CreatedAtUnixSeconds).ToListAsync();
        var registration = existing.Count == 0;
        var optionsJson = registration
            ? devices.LoginRegistrationOptions(member.Id, member.Username, existing).ToJson()
            : devices.LoginOptions(existing).ToJson();
        var ticket = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var now = clock.GetUtcNow();
        database.LoginChallenges.Add(new LoginChallengeRow
        {
            Id = Guid.NewGuid(), MemberId = member.Id, OrganizationId = member.OrganizationId,
            TokenHash = Hash(ticket), Enrollment = registration, WebAuthn = true,
            WebAuthnOptionsJson = optionsJson,
            ExpiresAtUnixSeconds = now.AddMinutes(2).ToUnixTimeSeconds()
        });
        await database.SaveChangesAsync();
        return new WindowsHelloLoginChallenge(registration ? "webauthn_enrollment" : "webauthn_required",
            ticket, JsonSerializer.Deserialize<JsonElement>(optionsJson));
    }

    public async Task<string?> CompleteAsync(string ticket, AuthenticatorAttestationRawResponse? registration,
        AuthenticatorAssertionRawResponse? assertion)
    {
        if (string.IsNullOrWhiteSpace(ticket) || ticket.Length > 128) return null;
        await using var transaction = await database.Database.BeginTransactionAsync();
        var now = clock.GetUtcNow();
        var challenge = await database.LoginChallenges.SingleOrDefaultAsync(c => c.WebAuthn && !c.Used &&
            c.TokenHash == Hash(ticket) && c.ExpiresAtUnixSeconds > now.ToUnixTimeSeconds());
        if (challenge is null || challenge.WebAuthnOptionsJson is null) return null;
        if (await database.LoginChallenges.Where(c => c.Id == challenge.Id && !c.Used && c.Attempts < 5)
            .ExecuteUpdateAsync(setters => setters.SetProperty(c => c.Attempts, c => c.Attempts + 1)) != 1)
            return null;

        try
        {
            var member = await database.Members.SingleOrDefaultAsync(m => m.Id == challenge.MemberId &&
                m.OrganizationId == challenge.OrganizationId && m.State == (int)MemberState.Active && !m.MustChangePassword);
            if (member is null) { await transaction.CommitAsync(); return null; }

            DeviceRow? device;
            if (challenge.Enrollment)
            {
                if (registration is null) { await transaction.CommitAsync(); return null; }
                var created = await devices.CreateLoginDeviceAsync(member, challenge.WebAuthnOptionsJson, registration);
                device = created.Device;
                database.Audit.Add(new AuditRow { Id = Guid.NewGuid(), OrganizationId = member.OrganizationId,
                    ActorId = member.Id, TargetId = device.Id, Action = "device.enroll", Result = "success", OccurredAtUtc = now });
                if (created.AutoApproved)
                    database.Audit.Add(new AuditRow { Id = Guid.NewGuid(), OrganizationId = member.OrganizationId,
                        ActorId = member.Id, TargetId = device.Id, Action = "device.approve", Result = "success", OccurredAtUtc = now });
            }
            else
            {
                if (assertion is null) { await transaction.CommitAsync(); return null; }
                var credentialId = Convert.ToBase64String(assertion.RawId);
                device = await database.Devices.SingleOrDefaultAsync(d => d.MemberId == member.Id &&
                    d.OrganizationId == member.OrganizationId && d.CredentialId == credentialId &&
                    d.State != 2 && !d.BackupEligible);
                if (device is null) { await transaction.CommitAsync(); return null; }
                await devices.VerifyLoginProofAsync(device, challenge.WebAuthnOptionsJson, assertion, member.Id);
            }

            challenge.Used = true;
            database.Audit.Add(new AuditRow { Id = Guid.NewGuid(), OrganizationId = member.OrganizationId,
                ActorId = member.Id, TargetId = member.Id, Action = "session.login_windows_hello", Result = "success", OccurredAtUtc = now });
            await database.SaveChangesAsync();
            var session = await sessions.CreateAsync(member.Id, mfaVerified: true,
                deviceId: device.State == 1 ? device.Id : null);
            await transaction.CommitAsync();
            return session;
        }
        catch (Fido2VerificationException)
        {
            // Keep the failed-attempt increment while discarding any partial ceremony state.
            await transaction.CommitAsync();
            throw;
        }
        catch (UnauthorizedAccessException)
        {
            await transaction.CommitAsync();
            throw;
        }
        catch (InvalidOperationException)
        {
            await transaction.CommitAsync();
            throw;
        }
    }

    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(value)));
}
