using System.Security.Cryptography;
using System.Text.Json;
using Fido2NetLib;
using Fido2NetLib.Objects;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Spre.Application;
using Spre.Domain;
using Spre.Persistence;

using var connection = new SqliteConnection("Data Source=:memory:"); connection.Open();
using var db = new EnterpriseDbContext(new DbContextOptionsBuilder<EnterpriseDbContext>().UseSqlite(connection).Options);
db.Database.EnsureCreated();
var clock = new TestClock();
var orgId = Guid.NewGuid(); var adminId = Guid.NewGuid(); var employeeId = Guid.NewGuid(); var otherId = Guid.NewGuid(); var untrustedId = Guid.NewGuid();
var password = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
var hasher = new PasswordHasher<MemberRow>();
db.Organizations.Add(new OrganizationRow { Id = orgId, Name = "Synthetic company" });
foreach (var id in new[] { adminId, employeeId, otherId, untrustedId })
{
    var row = new MemberRow { Id = id, OrganizationId = orgId, Username = "synthetic-" + id.ToString("N"),
        PasswordHash = "", Role = id == adminId ? 1 : 0, State = 1 };
    row.PasswordHash = hasher.HashPassword(row, password); db.Members.Add(row);
}
db.SaveChanges();
var sessions = new SessionService(db, clock, new SessionPolicy(true));
var token = await sessions.CreateAsync(employeeId, mfaVerified: true);
var otherToken = await sessions.CreateAsync(otherId, mfaVerified: true);
const string companyOrigin = "https://company.example.test";
const string rpId = "accounts.example.test";
const string rpOrigin = "https://accounts.example.test";
var deviceService = new DeviceService(db, sessions, hasher, new DevicePolicy(companyOrigin), clock);
var management = new OrganizationManagementService(db, hasher, sessions, clock);
var policy = new ManagedPolicyService(db, clock);
var protectedKeys = new ManagedCredentialService(db, sessions, deviceService, management,
    new CredentialTransferService(db, clock), new EphemeralDataProtectionProvider(), clock);
using var authenticator = new SyntheticAuthenticator();
using var destinationAuthenticator = new SyntheticAuthenticator();
var enrollmentOptions = await deviceService.BeginRegistrationAsync(employeeId, token, "Synthetic managed authenticator", password);
var device = await deviceService.CompleteRegistrationAsync(employeeId, token, enrollmentOptions.CeremonyId, authenticator.Register(enrollmentOptions, companyOrigin));
await deviceService.ChangeStateAsync(adminId, device.Id, 1);
var binding = await deviceService.BeginBindingAsync(employeeId, token, device.Id);
await deviceService.CompleteBindingAsync(employeeId, token, binding.CeremonyId, authenticator.Assert(binding, companyOrigin, employeeId));
uint counter = 2;
var assertions = 0;
var externalRp = new Fido2(new Fido2Configuration { RPID = rpId, RPName = "Synthetic external RP", Origins = new HashSet<string> { rpOrigin } });
var user = new Fido2User { Id = RandomNumberGenerator.GetBytes(32), Name = "synthetic@example.test", DisplayName = "Synthetic account" };
var original = externalRp.RequestNewCredential(new RequestNewCredentialParams { User = user,
    AuthenticatorSelection = new AuthenticatorSelection { UserVerification = UserVerificationRequirement.Required },
    AttestationPreference = AttestationConveyancePreference.None });
var registrationClient = ClientData("webauthn.create", original.Challenge, rpOrigin);
var registration = new ManagedRegistrationRequest(rpId, Encode(registrationClient), Encode(user.Id), user.Name, [-7],
    RequireResidentKey: true, RequireUserVerification: true);
await Denied<UnauthorizedAccessException>(async () => { await protectedKeys.BeginRegistrationAsync(employeeId, token, registration); }, "unapproved RP rejected");
await Denied<UnauthorizedAccessException>(async () => { await policy.ListRulesAsync(employeeId); }, "employee cannot list administrative RP rules");
await policy.SetRuleAsync(adminId, rpId, rpOrigin, enabled: true);
var externalMetadataId = await protectedKeys.RegisterExternalCredentialAsync(employeeId, token, rpId, rpOrigin, user.Name);
var externalMetadata = await db.Credentials.SingleAsync(c => c.Id == externalMetadataId);
Check(externalMetadata.State == (int)CredentialState.Active &&
    !await db.ProtectedPasskeys.AnyAsync(k => k.Id == externalMetadataId) &&
    await db.Assignments.AnyAsync(a => a.CredentialId == externalMetadataId && a.MemberId == employeeId),
    "native Bitwarden registration records active ownership metadata without a signing key");
Check((await protectedKeys.AuthorizeExternalUseAsync(employeeId, token, rpId, rpOrigin, user.Name)).HasManagedMetadata,
    "native Bitwarden use is authorized by the active company metadata assignment");
await Denied<UnauthorizedAccessException>(async () =>
    await protectedKeys.AuthorizeExternalUseAsync(employeeId, token, rpId, rpOrigin, "missing@example.test"),
    "native Bitwarden account hint cannot bypass company assignment");
await management.SetCredentialStateAsync(adminId, externalMetadataId, CredentialState.Disabled);
await Denied<UnauthorizedAccessException>(async () =>
    await protectedKeys.AuthorizeExternalUseAsync(employeeId, token, rpId, rpOrigin, user.Name),
    "disabled external metadata cannot silently fall back to a native credential");
await management.SetCredentialStateAsync(adminId, externalMetadataId, CredentialState.Active);
Check((await protectedKeys.AuthorizeExternalUseAsync(employeeId, token, rpId, rpOrigin, user.Name)).HasManagedMetadata,
    "re-enabled external metadata authorizes native use again");
var emptyPage = await protectedKeys.CandidatesPageAsync(employeeId, token, rpId, rpOrigin, [], "missing@example.test", 0, 100);
Check(emptyPage.Candidates.Count == 0 && emptyPage.DiagnosticCode == "no_eligible_company_credential",
    "empty managed inventory returns a redacted diagnostic code");
await Denied<UnauthorizedAccessException>(async () => { await protectedKeys.BeginRegistrationAsync(otherId, otherToken, registration); }, "unbound session denied");
var destinationEnrollment = await deviceService.BeginRegistrationAsync(otherId, otherToken, "Synthetic destination authenticator", password);
var destinationDevice = await deviceService.CompleteRegistrationAsync(otherId, otherToken, destinationEnrollment.CeremonyId,
    destinationAuthenticator.Register(destinationEnrollment, companyOrigin));
await deviceService.ChangeStateAsync(adminId, destinationDevice.Id, 1);
var destinationBinding = await deviceService.BeginBindingAsync(otherId, otherToken, destinationDevice.Id);
await deviceService.CompleteBindingAsync(otherId, otherToken, destinationBinding.CeremonyId,
    destinationAuthenticator.Assert(destinationBinding, companyOrigin, otherId));
Check(await sessions.RequireCurrentSessionIdAsync(otherId, otherToken) != Guid.Empty,
    "destination native session is bound before transfer verification");
var operation = await protectedKeys.BeginRegistrationAsync(employeeId, token, registration);
await Denied<Fido2VerificationException>(async () => { await protectedKeys.CompleteAsync(employeeId, token, operation.Id,
    authenticator.Assert(operation.Approval, companyOrigin, employeeId, counter++, verified: false)); }, "registration requires verified operation proof");
var created = await protectedKeys.CompleteAsync(employeeId, token, operation.Id,
    authenticator.Assert(operation.Approval, companyOrigin, employeeId, counter++));
Check(await db.ProtectedPasskeys.CountAsync() == 1 && await db.Assignments.AnyAsync(a => a.CredentialId == created.Id && a.MemberId == employeeId),
    "created key belongs to organization with creator assignment");
Check(!JsonSerializer.Serialize(created).Contains("PrivateKey", StringComparison.OrdinalIgnoreCase), "response exposes no private-key field");
var registered = await externalRp.MakeNewCredentialAsync(new MakeNewCredentialParams {
    OriginalOptions = original, IsCredentialIdUniqueToUserCallback = (_, _) => Task.FromResult(true),
    AttestationResponse = new AuthenticatorAttestationRawResponse { Id = created.CredentialId, RawId = Decode(created.CredentialId),
        Type = PublicKeyCredentialType.PublicKey, ClientExtensionResults = new AuthenticationExtensionsClientOutputs(),
        Response = new AuthenticatorAttestationRawResponse.AttestationResponse { AttestationObject = Decode(created.AttestationObject!),
            ClientDataJson = registrationClient, Transports = [] } } });
Check(registered.PublicKey.Length > 0 && !registered.IsBackupEligible && !registered.IsBackedUp, "independent RP verifier accepts non-backup-eligible registration");
Check((Decode(created.AuthenticatorData)[32] & 0x04) == 0x04,
    "managed registration preserves the relying party's user-verification requirement");
Check((await management.ListCredentialsAsync(adminId)).Single(c => c.Id == created.Id).State == CredentialState.Pending,
    "provider registration remains pending until independent acceptance is confirmed");
await management.SetCredentialStateAsync(adminId, created.Id, CredentialState.Active);
await Denied<UnauthorizedAccessException>(async () => { await protectedKeys.CompleteAsync(employeeId, token, operation.Id,
    authenticator.Assert(operation.Approval, companyOrigin, employeeId, counter++)); }, "registration operation cannot replay");
var originalAssertion = externalRp.GetAssertionOptions(new GetAssertionOptionsParams {
    AllowedCredentials = [new PublicKeyCredentialDescriptor(registered.Id)], UserVerification = UserVerificationRequirement.Required });
var assertionClient = ClientData("webauthn.get", originalAssertion.Challenge, rpOrigin);
var assertion = new ManagedAssertionRequest(created.Id, rpId, Encode(assertionClient), [created.CredentialId], RequireUserVerification: true);
var candidates = await protectedKeys.CandidatesAsync(employeeId, token, rpId, rpOrigin, [created.CredentialId]);
Check(candidates.Count == 1 && candidates[0].Id == created.Id, "eligible candidate scoped to allowed descriptor");
var missingAccountPage = await protectedKeys.CandidatesPageAsync(employeeId, token, rpId, rpOrigin, [], "missing@example.test", 0, 100);
Check(missingAccountPage.Candidates.Count == 0 && missingAccountPage.DiagnosticCode == "account_hint_no_match",
    "non-matching account hint fails closed with a redacted diagnostic code");
for (var index = 0; index < 101; index++)
{
    var id = Guid.NewGuid();
    var label = index == 100 ? user.Name : $"synthetic-{index}@example.test";
    db.Credentials.Add(new CredentialRow { Id = id, OrganizationId = orgId, CreatorId = employeeId,
        RelyingPartyId = rpId, AccountLabel = label, State = (int)CredentialState.Active });
    // Candidate metadata deliberately cannot sign; no private-key fixture is introduced.
    db.ProtectedPasskeys.Add(new ProtectedPasskeyRow { Id = id, OrganizationId = orgId,
        WebAuthnCredentialId = Encode(RandomNumberGenerator.GetBytes(32)), PublicKey = [],
        ProtectedPrivateKey = "synthetic-unusable", UserHandle = [1], UserName = label });
    db.Assignments.Add(new AssignmentRow { OrganizationId = orgId, MemberId = employeeId, CredentialId = id });
}
await db.SaveChangesAsync();
Check((await protectedKeys.CandidatesAsync(employeeId, token, rpId, rpOrigin, [], user.Name)).Count == 2,
    "full authorized inventory preserves duplicate exact matches beyond picker limit");
var firstCandidatePage = await protectedKeys.CandidatesPageAsync(employeeId, token, rpId, rpOrigin, [], null, 0, 100);
var secondCandidatePage = await protectedKeys.CandidatesPageAsync(employeeId, token, rpId, rpOrigin, [], null, 100, 100);
Check(firstCandidatePage.Candidates.Count == 100 && firstCandidatePage.HasMore &&
    secondCandidatePage.Candidates.Count == 2 && !secondCandidatePage.HasMore,
    "broad candidate inventory is safely pageable beyond one hundred records");
await Denied<InvalidOperationException>(async () => { await protectedKeys.CandidatesAsync(employeeId, token, rpId, rpOrigin, []); },
    "oversized picker fails without silently truncating candidates");
var assertionOperation = await protectedKeys.BeginAssertionAsync(employeeId, token, assertion);
var signed = await protectedKeys.CompleteAsync(employeeId, token, assertionOperation.Id,
    authenticator.Assert(assertionOperation.Approval, companyOrigin, employeeId, counter++));
var verified = await externalRp.MakeAssertionAsync(new MakeAssertionParams { OriginalOptions = originalAssertion,
    StoredPublicKey = registered.PublicKey, StoredSignatureCounter = 0,
    IsUserHandleOwnerOfCredentialIdCallback = (args, _) => Task.FromResult(args.UserHandle.SequenceEqual(user.Id)),
    AssertionResponse = new AuthenticatorAssertionRawResponse { Id = signed.CredentialId, RawId = Decode(signed.CredentialId),
        Type = PublicKeyCredentialType.PublicKey, ClientExtensionResults = new AuthenticationExtensionsClientOutputs(),
        Response = new AuthenticatorAssertionRawResponse.AssertionResponse { AuthenticatorData = Decode(signed.AuthenticatorData),
            ClientDataJson = assertionClient, Signature = Decode(signed.Signature!), UserHandle = Decode(signed.UserHandle!) } } });
Check(verified.SignCount == 0, "independent RP verifier accepts synthetic assertion");
var nativeProviderCredentialId = Encode(RandomNumberGenerator.GetBytes(32));
var nativeMetadataId = await protectedKeys.RegisterExternalCredentialAsync(employeeId, token, rpId, rpOrigin,
    "native-copy@example.test", nativeProviderCredentialId);
var transfers = new CredentialTransferService(db, clock);
var pendingCopy = await transfers.PrepareAsync(adminId, CredentialTransferKind.IndividualCopy,
    employeeId, otherId, [nativeMetadataId]);
Check(!await management.CanUseCredentialAsync(otherId, nativeMetadataId),
    "pending native copy does not grant destination access");
var observedCopy = await protectedKeys.ObserveExternalBindingAsync(otherId, otherToken,
    new ExternalCredentialObservation(rpId, rpOrigin, "native-copy@example.test", nativeProviderCredentialId,
        "synthetic-destination-cipher", "synthetic-organization", ["synthetic-collection"]));
var completedCopy = await transfers.GetAsync(adminId, pendingCopy.Id);
Check(observedCopy.ProviderUseReady && completedCopy.State == CredentialTransferState.Verified &&
    completedCopy.Items.Single().State == CredentialTransferItemState.Verified,
    "native destination observation completes the pending copy");
Check(await management.CanUseCredentialAsync(otherId, nativeMetadataId) &&
    await management.CanUseCredentialAsync(employeeId, nativeMetadataId) &&
    !await management.CanUseCredentialAsync(untrustedId, nativeMetadataId),
    "copy grants destination and preserves source while denying an unassigned employee");
Check((await protectedKeys.AuthorizeExternalUseAsync(otherId, otherToken, rpId, rpOrigin,
    "native-copy@example.test")).HasManagedMetadata,
    "destination native copy passes normal account authorization");
await policy.SetPermissionsAsync(adminId, employeeId, canRegister: false, canUse: true);
await Denied<UnauthorizedAccessException>(async () => { await protectedKeys.BeginRegistrationAsync(employeeId, token, registration); }, "explicit registration denial enforced");
await policy.SetPermissionsAsync(adminId, employeeId, canRegister: true, canUse: true);
var deniedUse = await protectedKeys.BeginAssertionAsync(employeeId, token, assertion);
await policy.SetPermissionsAsync(adminId, employeeId, canRegister: true, canUse: false);
Check(!await management.CanUseCredentialAsync(employeeId, created.Id), "explicit use denial overrides assignment");
await Denied<UnauthorizedAccessException>(async () => { await protectedKeys.CompleteAsync(employeeId, token, deniedUse.Id,
    authenticator.Assert(deniedUse.Approval, companyOrigin, employeeId, counter++)); }, "permission revocation cancels prepared signing");
await policy.SetPermissionsAsync(adminId, employeeId, canRegister: true, canUse: true);
var stale = await protectedKeys.BeginAssertionAsync(employeeId, token, assertion);
await management.SetAssignmentAsync(adminId, created.Id, employeeId, false);
await Denied<UnauthorizedAccessException>(async () => { await protectedKeys.CompleteAsync(employeeId, token, stale.Id,
    authenticator.Assert(stale.Approval, companyOrigin, employeeId, counter++)); }, "assignment revocation checked at signing boundary");
await management.SetAssignmentAsync(adminId, created.Id, employeeId, true);
var disabled = await protectedKeys.BeginAssertionAsync(employeeId, token, assertion);
await management.SetCredentialStateAsync(adminId, created.Id, Spre.Domain.CredentialState.Disabled);
await Denied<UnauthorizedAccessException>(async () => { await protectedKeys.CompleteAsync(employeeId, token, disabled.Id,
    authenticator.Assert(disabled.Approval, companyOrigin, employeeId, counter++)); }, "global disable checked at signing boundary");
await management.SetCredentialStateAsync(adminId, created.Id, Spre.Domain.CredentialState.Active);
var changed = await protectedKeys.BeginAssertionAsync(employeeId, token, assertion);
var stored = await db.ManagedOperations.SingleAsync(o => o.Id == changed.Id);
stored.AccountLabel = "Tampered approval label"; await db.SaveChangesAsync();
// Registration labels and assertion credential identity are immutable; a mismatched operation challenge also fails.
stored.DeviceOptionsJson = stale.Approval.PublicKey.GetRawText(); await db.SaveChangesAsync();
await Denied<UnauthorizedAccessException>(async () => { await protectedKeys.CompleteAsync(employeeId, token, changed.Id,
    authenticator.Assert(stale.Approval, companyOrigin, employeeId, counter++)); }, "approval challenge substitution rejected");
var expired = await protectedKeys.BeginAssertionAsync(employeeId, token, assertion);
clock.Now = clock.Now.AddMinutes(3);
await Denied<UnauthorizedAccessException>(async () => { await protectedKeys.CompleteAsync(employeeId, token, expired.Id,
    authenticator.Assert(expired.Approval, companyOrigin, employeeId, counter++)); }, "expired operation denied");
await deviceService.ChangeStateAsync(adminId, device.Id, 2);
await Denied<UnauthorizedAccessException>(async () => { await protectedKeys.BeginAssertionAsync(employeeId, token, assertion); }, "revoked authenticator denies managed signing");
Console.WriteLine($"SPRE managed credential checks passed ({assertions} assertions). Synthetic RP only; live providers unverified.");

void Check(bool condition, string name) { assertions++; if (!condition) throw new Exception($"Failed: {name}"); }
async Task Denied<T>(Func<Task> action, string name) where T : Exception
{
    try { await action(); }
    catch (T) { db.ChangeTracker.Clear(); assertions++; return; }
    throw new Exception($"Failed: {name}");
}
static byte[] ClientData(string type, byte[] challenge, string origin) => JsonSerializer.SerializeToUtf8Bytes(new { type, challenge = Encode(challenge), origin, crossOrigin = false });
static byte[] Decode(string value) => WebEncoders.Base64UrlDecode(value);
static string Encode(byte[] value) => WebEncoders.Base64UrlEncode(value);
sealed class TestClock : TimeProvider { public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow; public override DateTimeOffset GetUtcNow() => Now; }
