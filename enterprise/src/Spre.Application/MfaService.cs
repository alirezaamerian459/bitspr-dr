using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using OtpNet;
using Spre.Domain;
using Spre.Persistence;

namespace Spre.Application;

public sealed record LoginChallenge(string Status, string Ticket, int ExpiresInSeconds = 300);
public sealed record MfaEnrollment(string Secret, string ProvisioningUri);
public sealed record MfaLoginResult(string AccessToken, IReadOnlyList<string> RecoveryCodes, int ExpiresInSeconds = 28800);

/// <summary>Only BeginAsync may follow password verification. Tickets grant no management access.</summary>
public sealed class MfaService(EnterpriseDbContext database, SessionService sessions,
    IDataProtectionProvider protection, TimeProvider clock, IPasswordHasher<MemberRow> passwords)
{
    private IDataProtector SecretProtector => protection.CreateProtector("SPR.Mfa.Secret.v1");

    public async Task<LoginChallenge> BeginAsync(Guid memberId)
    {
        var member = await database.Members.AsNoTracking().SingleOrDefaultAsync(m => m.Id == memberId &&
            m.State == (int)MemberState.Active && !m.MustChangePassword) ?? throw new UnauthorizedAccessException();
        var enrolled = await database.Mfa.AnyAsync(m => m.MemberId == memberId && m.Enabled);
        var ticket = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        database.LoginChallenges.Add(new LoginChallengeRow { Id = Guid.NewGuid(), MemberId = memberId,
            OrganizationId = member.OrganizationId, TokenHash = Hash(ticket), Enrollment = !enrolled,
            ExpiresAtUnixSeconds = clock.GetUtcNow().AddMinutes(5).ToUnixTimeSeconds() });
        await database.SaveChangesAsync();
        return new LoginChallenge(enrolled ? "mfa_required" : "mfa_enrollment", ticket);
    }

    public async Task<MfaEnrollment> BeginEnrollmentAsync(string ticket)
    {
        var challenge = await RequireChallengeAsync(ticket);
        if (!challenge.Enrollment) throw new UnauthorizedAccessException();
        var member = await database.Members.AsNoTracking().SingleAsync(m => m.Id == challenge.MemberId);
        var mfa = await database.Mfa.SingleOrDefaultAsync(m => m.MemberId == member.Id);
        if (mfa?.Enabled == true) throw new UnauthorizedAccessException();
        var now = clock.GetUtcNow().ToUnixTimeSeconds();
        if (mfa is null)
        {
            mfa = new MfaRow { MemberId = member.Id, OrganizationId = member.OrganizationId,
                ProtectedSecret = SecretProtector.Protect(Base32Encoding.ToString(KeyGeneration.GenerateRandomKey(20))),
                SetupExpiresAtUnixSeconds = challenge.ExpiresAtUnixSeconds };
            database.Mfa.Add(mfa);
        }
        else if (mfa.SetupExpiresAtUnixSeconds <= now)
        {
            mfa.ProtectedSecret = SecretProtector.Protect(Base32Encoding.ToString(KeyGeneration.GenerateRandomKey(20)));
            mfa.SetupExpiresAtUnixSeconds = challenge.ExpiresAtUnixSeconds;
        }
        await database.SaveChangesAsync();
        var secret = SecretProtector.Unprotect(mfa.ProtectedSecret);
        var label = Uri.EscapeDataString($"SPR Enterprise:{member.Username}");
        return new MfaEnrollment(secret, $"otpauth://totp/{label}?secret={secret}&issuer=SPR%20Enterprise&algorithm=SHA1&digits=6&period=30");
    }

    public async Task<MfaLoginResult?> CompleteAsync(string ticket, string code)
    {
        if (string.IsNullOrWhiteSpace(code) || code.Length > 128) return null;
        await using var transaction = await database.Database.BeginTransactionAsync();
        var challenge = await RequireChallengeAsync(ticket);
        var claimed = await database.LoginChallenges.Where(c => c.Id == challenge.Id && !c.Used && c.Attempts < 5)
            .ExecuteUpdateAsync(setters => setters.SetProperty(c => c.Attempts, c => c.Attempts + 1));
        if (claimed != 1) return null;
        var mfa = await database.Mfa.SingleOrDefaultAsync(m => m.MemberId == challenge.MemberId);
        var now = clock.GetUtcNow();
        var valid = false;
        if (mfa is not null && mfa.LockedUntilUnixSeconds <= now.ToUnixTimeSeconds() &&
            (mfa.Enabled || (challenge.Enrollment && mfa.SetupExpiresAtUnixSeconds > now.ToUnixTimeSeconds())))
        {
            valid = await ConsumeFactorAsync(mfa, code, allowRecovery: !challenge.Enrollment);
        }
        if (!valid)
        {
            if (mfa is not null) RecordFailure(mfa);
            await database.SaveChangesAsync();
            await transaction.CommitAsync();
            return null;
        }
        mfa!.FailedAttempts = 0; mfa.LockedUntilUnixSeconds = 0;
        var recoveryCodes = new List<string>();
        if (challenge.Enrollment)
        {
            if (mfa!.Enabled) throw new UnauthorizedAccessException();
            mfa.Enabled = true;
            await sessions.RevokeMemberAsync(challenge.MemberId);
            for (var i = 0; i < 10; i++)
            {
                var recovery = Convert.ToHexString(RandomNumberGenerator.GetBytes(12));
                recoveryCodes.Add(string.Join("-", Enumerable.Range(0, 4).Select(part => recovery.Substring(part * 6, 6))));
                database.RecoveryCodes.Add(new RecoveryCodeRow { MemberId = challenge.MemberId, CodeHash = Hash(recovery) });
            }
        }
        challenge.Used = true;
        database.Audit.Add(new AuditRow { Id = Guid.NewGuid(), OrganizationId = challenge.OrganizationId,
            ActorId = challenge.MemberId, TargetId = challenge.MemberId,
            Action = challenge.Enrollment ? "mfa.enroll" : "session.login_mfa", Result = "success", OccurredAtUtc = now });
        await database.SaveChangesAsync();
        var token = await sessions.CreateAsync(challenge.MemberId, mfaVerified: true);
        await transaction.CommitAsync();
        return new MfaLoginResult(token, recoveryCodes);
    }

    public async Task<IReadOnlyList<string>> RegenerateRecoveryCodesAsync(Guid actorId, string token, string password, string code)
    {
        await sessions.RequireCurrentSessionIdAsync(actorId, token);
        var actor = await database.Members.SingleAsync(m => m.Id == actorId);
        if (string.IsNullOrEmpty(password) || passwords.VerifyHashedPassword(actor, actor.PasswordHash, password) == PasswordVerificationResult.Failed)
            throw new UnauthorizedAccessException();
        await using var transaction = await database.Database.BeginTransactionAsync();
        var mfa = await database.Mfa.SingleOrDefaultAsync(m => m.MemberId == actorId && m.Enabled) ?? throw new UnauthorizedAccessException();
        if (string.IsNullOrWhiteSpace(code) || code.Length > 128 || mfa.LockedUntilUnixSeconds > clock.GetUtcNow().ToUnixTimeSeconds() ||
            !await ConsumeFactorAsync(mfa, code, allowRecovery: true))
        {
            RecordFailure(mfa); await database.SaveChangesAsync(); await transaction.CommitAsync();
            throw new UnauthorizedAccessException();
        }
        mfa.FailedAttempts = 0; mfa.LockedUntilUnixSeconds = 0;
        await database.RecoveryCodes.Where(c => c.MemberId == actorId).ExecuteDeleteAsync();
        var codes = new List<string>();
        for (var i = 0; i < 10; i++)
        {
            var raw = Convert.ToHexString(RandomNumberGenerator.GetBytes(12));
            codes.Add(string.Join("-", Enumerable.Range(0, 4).Select(part => raw.Substring(part * 6, 6))));
            database.RecoveryCodes.Add(new RecoveryCodeRow { MemberId = actorId, CodeHash = Hash(raw) });
        }
        database.Audit.Add(new AuditRow { Id = Guid.NewGuid(), OrganizationId = actor.OrganizationId, ActorId = actorId,
            TargetId = actorId, Action = "mfa.recovery_regenerate", Result = "success", OccurredAtUtc = clock.GetUtcNow() });
        await database.SaveChangesAsync(); await transaction.CommitAsync(); return codes;
    }
    private async Task<bool> ConsumeFactorAsync(MfaRow mfa, string code, bool allowRecovery)
    {
        var normalized = code.Replace(" ", "").Replace("-", "").ToUpperInvariant();
        if (normalized.Length == 6 && normalized.All(char.IsAsciiDigit))
        {
            var key = Base32Encoding.ToBytes(SecretProtector.Unprotect(mfa.ProtectedSecret));
            try
            {
                var valid = new Totp(key).VerifyTotp(clock.GetUtcNow().UtcDateTime, normalized, out var step,
                    VerificationWindow.RfcSpecifiedNetworkDelay) && step > mfa.LastUsedStep;
                if (valid) mfa.LastUsedStep = step;
                return valid;
            }
            finally { CryptographicOperations.ZeroMemory(key); }
        }
        if (allowRecovery && mfa.Enabled && normalized.Length == 24)
        {
            var hash = Hash(normalized);
            return await database.RecoveryCodes.Where(c => c.MemberId == mfa.MemberId && c.CodeHash == hash).ExecuteDeleteAsync() == 1;
        }
        return false;
    }
    private void RecordFailure(MfaRow mfa)
    {
        var now = clock.GetUtcNow().ToUnixTimeSeconds();
        if (mfa.LockedUntilUnixSeconds > now) return;
        if (mfa.FailedAttempts >= 5) mfa.FailedAttempts = 0;
        mfa.FailedAttempts++;
        if (mfa.FailedAttempts >= 5) mfa.LockedUntilUnixSeconds = clock.GetUtcNow().AddMinutes(5).ToUnixTimeSeconds();
    }

    private async Task<LoginChallengeRow> RequireChallengeAsync(string? ticket)
    {
        if (string.IsNullOrWhiteSpace(ticket) || ticket.Length > 128) throw new UnauthorizedAccessException();
        var hash = Hash(ticket);
        var now = clock.GetUtcNow().ToUnixTimeSeconds();
        // WebAuthn login tickets are handled only by WindowsHelloLoginService. Keeping
        // them out of this protocol prevents a ticket from being replayed as an MFA code.
        var challenge = await database.LoginChallenges.SingleOrDefaultAsync(c => c.TokenHash == hash &&
            !c.WebAuthn && !c.Used && c.Attempts < 5 && c.ExpiresAtUnixSeconds > now) ?? throw new UnauthorizedAccessException();
        if (!await database.Members.AnyAsync(m => m.Id == challenge.MemberId && m.OrganizationId == challenge.OrganizationId &&
            m.State == (int)MemberState.Active && !m.MustChangePassword)) throw new UnauthorizedAccessException();
        return challenge;
    }

    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}
