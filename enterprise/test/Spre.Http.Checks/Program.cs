using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using OtpNet;
using Fido2NetLib;
using Fido2NetLib.Objects;
using Microsoft.AspNetCore.WebUtilities;
using Spre.Application;
using Spre.Domain;
using Spre.Persistence;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

var directory = Path.Combine(Path.GetTempPath(), $"spre-http-{Guid.NewGuid():N}");
Directory.CreateDirectory(directory);
var listener = new TcpListener(IPAddress.Loopback, 0);
listener.Start();
var port = ((IPEndPoint)listener.LocalEndpoint).Port;
listener.Stop();
var password = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
var container = args.Contains("--container");
var https = container || args.Contains("--https");
var containerName = $"spre-check-{Guid.NewGuid():N}";
// Keep synthetic PFX passwords portable across Windows certificate stores.
// Base64 can exceed the platform's accepted password length or include punctuation.
var certificatePassword = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
var protectionCertificatePassword = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
var certificatePath = Path.Combine(directory, "tls.pfx");
var certificatePasswordFile = Path.Combine(directory, "tls-password");
var protectionCertificatePath = Path.Combine(directory, "protection.pfx");
var protectionCertificatePasswordFile = Path.Combine(directory, "protection-password");
string fingerprint;
using (var rsa = RSA.Create(2048))
{
    var request = new CertificateRequest("CN=SPRE-Synthetic-Test", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
    var names = new SubjectAlternativeNameBuilder();
    names.AddIpAddress(IPAddress.Loopback);
    request.CertificateExtensions.Add(names.Build());
    using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddDays(1));
    await File.WriteAllBytesAsync(certificatePath, certificate.Export(X509ContentType.Pfx, certificatePassword));
    await File.WriteAllTextAsync(certificatePasswordFile, certificatePassword);
    fingerprint = certificate.GetCertHashString(HashAlgorithmName.SHA256);
}
using (var rsa = RSA.Create(2048))
{
    var request = new CertificateRequest("CN=SPRE-Synthetic-Protection", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
    using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddDays(1));
    await File.WriteAllBytesAsync(protectionCertificatePath, certificate.Export(X509ContentType.Pfx, protectionCertificatePassword));
    await File.WriteAllTextAsync(protectionCertificatePasswordFile, protectionCertificatePassword);
}
var framework = Path.GetFileName(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory));
var api = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, $"../../../../../src/Spre.Api/bin/Debug/{framework}/Spre.Api.dll"));
var runtimeHost = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(typeof(object).Assembly.Location)!, "../../../dotnet" + (OperatingSystem.IsWindows() ? ".exe" : "")));
using var process = new Process { StartInfo = new ProcessStartInfo(runtimeHost)
    { RedirectStandardError = true, RedirectStandardOutput = true, CreateNoWindow = true } };
process.StartInfo.ArgumentList.Add(api);
process.StartInfo.Environment["SPRE_DEV_DB_PATH"] = Path.Combine(directory, "http.db");
process.StartInfo.Environment["SPRE_DEV_ADMIN_PASSWORD"] = password;
process.StartInfo.Environment["SPRE_REQUIRE_MFA"] = "true";
// This suite exercises the legacy TOTP compatibility path. HTTPS staging defaults
// to password plus Windows Hello; the explicit override keeps the synthetic API
// regression deterministic without enabling TOTP for employees.
process.StartInfo.Environment["SPRE_LOGIN_METHOD"] = "totp";
process.StartInfo.Environment["SPRE_ALLOW_LEGACY_TOTP_TEST"] = "true";
process.StartInfo.Environment["SPRE_ACCESS_MODE"] = https ? "staging" : "loopback";
if (https)
{
    var bootstrapFile = Path.Combine(directory, "bootstrap-password");
    await File.WriteAllTextAsync(bootstrapFile, password);
    process.StartInfo.Environment["SPRE_BOOTSTRAP_PASSWORD_FILE"] = bootstrapFile;
    process.StartInfo.Environment["SPRE_DATABASE_PATH"] = Path.Combine(directory, "http.db");
    process.StartInfo.Environment["SPRE_PUBLIC_ORIGIN"] = $"https://127.0.0.1:{port}";
    process.StartInfo.Environment["SPRE_BIND_ADDRESS"] = "127.0.0.1";
    process.StartInfo.Environment["SPRE_TLS_CERT_PATH"] = certificatePath;
    process.StartInfo.Environment["SPRE_TLS_CERT_PASSWORD_FILE"] = certificatePasswordFile;
    process.StartInfo.Environment["SPRE_PROTECTION_CERT_PATH"] = protectionCertificatePath;
    process.StartInfo.Environment["SPRE_PROTECTION_CERT_PASSWORD_FILE"] = protectionCertificatePasswordFile;
    process.StartInfo.Environment["SPRE_ENABLE_MANAGED_CREDENTIALS"] = "true";
}
process.StartInfo.Environment["SPRE_PORT"] = port.ToString();
process.StartInfo.Environment["SPRE_KEY_RING_PATH"] = Path.Combine(directory, "keys");
// Use the synthetic certificate for the test key ring on Windows where DPAPI
// is unavailable to a non-interactive child process.
process.StartInfo.Environment["SPRE_PROTECTION_CERT_PATH"] = protectionCertificatePath;
process.StartInfo.Environment["SPRE_PROTECTION_CERT_PASSWORD_FILE"] = protectionCertificatePasswordFile;
process.StartInfo.Environment["Logging__LogLevel__Default"] = "Information";
if (container)
{
    var secrets = Path.Combine(directory, "secrets");
    Directory.CreateDirectory(secrets);
    File.Copy(certificatePath, Path.Combine(secrets, "tls.pfx"));
    File.Copy(certificatePasswordFile, Path.Combine(secrets, "tls-password"));
    File.Copy(protectionCertificatePath, Path.Combine(secrets, "protection.pfx"));
    File.Copy(protectionCertificatePasswordFile, Path.Combine(secrets, "protection-password"));
    await File.WriteAllTextAsync(Path.Combine(secrets, "bootstrap-password"), password);
    process.StartInfo = new ProcessStartInfo("docker")
        { RedirectStandardError = true, RedirectStandardOutput = true, CreateNoWindow = true };
    foreach (var argument in new[] { "run", "--rm", "--name", containerName,
        "--read-only", "--cap-drop=ALL", "--security-opt=no-new-privileges:true",
        "--tmpfs", "/tmp:rw,size=64m,mode=1777", "--publish", $"127.0.0.1:{port}:8443",
        "--mount", $"type=bind,source={secrets},target=/run/secrets,readonly",
        "--env", $"SPRE_PUBLIC_ORIGIN=https://127.0.0.1:{port}",
        "--env", "SPRE_LOGIN_METHOD=totp",
        "--env", "SPRE_ALLOW_LEGACY_TOTP_TEST=true",
        "--env", "SPRE_ENABLE_MANAGED_CREDENTIALS=true",
        "--env", "SPRE_TLS_CERT_PATH=/run/secrets/tls.pfx", "--env", "SPRE_TLS_CERT_PASSWORD_FILE=/run/secrets/tls-password",
        "--env", "SPRE_PROTECTION_CERT_PATH=/run/secrets/protection.pfx", "--env", "SPRE_PROTECTION_CERT_PASSWORD_FILE=/run/secrets/protection-password",
        "--env", "SPRE_BOOTSTRAP_PASSWORD_FILE=/run/secrets/bootstrap-password",
        "--env", "Logging__LogLevel__Default=Information", "--volume", "/data", "--volume", "/keys", "spre-local:completion-test" })
        process.StartInfo.ArgumentList.Add(argument);
}
using var handler = new HttpClientHandler();
using var readinessHandler = new HttpClientHandler();
// These checks target the synthetic loopback listener. Never route them
// through a machine proxy: a proxy can make a healthy local HTTPS endpoint
// appear unavailable and can also expose synthetic test traffic externally.
handler.UseProxy = false;
readinessHandler.UseProxy = false;
Func<HttpRequestMessage, X509Certificate2?, X509Chain?, SslPolicyErrors, bool> validateCertificate = (_, certificate, _, errors) =>
{
    return certificate is not null && certificate.GetCertHashString(HashAlgorithmName.SHA256) == fingerprint &&
        (errors & SslPolicyErrors.RemoteCertificateNameMismatch) == 0;
};
if (https)
{
    handler.ServerCertificateCustomValidationCallback = validateCertificate;
    readinessHandler.ServerCertificateCustomValidationCallback = validateCertificate;
}
using var client = new HttpClient(handler) { BaseAddress = new Uri($"{(https ? "https" : "http")}://127.0.0.1:{port}"), Timeout = TimeSpan.FromSeconds(5) };
using var readinessClient = new HttpClient(readinessHandler) { BaseAddress = client.BaseAddress, Timeout = TimeSpan.FromMilliseconds(750) };
var checks = 0;
process.Start();
var stdout = process.StandardOutput.ReadToEndAsync();
var stderr = process.StandardError.ReadToEndAsync();
var failed = false;
const string privateSearchMarker = "synthetic-private-search-marker";
try
{
    var ready = false;
    // HTTPS startup applies the complete migration chain before binding is usable;
    // allow a cold Windows SDK/container start up to 30 seconds without changing
    // the request timeout used by the actual checks.
    for (var attempt = 0; attempt < (container ? 600 : https ? 300 : 100); attempt++)
    {
        if (process.HasExited) throw new Exception("API startup failed. No account material logged by test.");
        try
        {
            using var health = await readinessClient.GetAsync("/health");
            ready = health.IsSuccessStatusCode;
            if (!ready && attempt == (container ? 599 : https ? 299 : 99))
                Console.Error.WriteLine($"Readiness returned {(int)health.StatusCode}.");
        }
        catch (HttpRequestException)
        { }
        catch (OperationCanceledException) { }
        if (ready) break;
        await Task.Delay(100);
    }
    Check(ready, "API ready");
    if (container)
    {
        using var probe = new Process { StartInfo = new ProcessStartInfo("docker")
            { RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true } };
        foreach (var argument in new[] { "exec", containerName, "dotnet", "Spre.Api.dll", "--health-check" }) probe.StartInfo.ArgumentList.Add(argument);
        probe.Start();
        await Task.WhenAll(probe.StandardOutput.ReadToEndAsync(), probe.StandardError.ReadToEndAsync(), probe.WaitForExitAsync());
        Check(probe.ExitCode == 0, "container-local TLS health probe");
    }
    if (https)
    {
        using var wrongHost = new HttpRequestMessage(HttpMethod.Get, "/health");
        wrongHost.Headers.Host = "other.test";
        try
        {
            using var denied = await client.SendAsync(wrongHost);
            Check(denied.StatusCode == HttpStatusCode.BadRequest, "unexpected host rejected by application");
        }
        catch (HttpRequestException) { Check(true, "unexpected host rejected by TLS name validation"); }
    }
    var challenge = await Post("/api/v1/login", new { username = "ceo", password });
    Check(challenge.GetProperty("status").GetString() == "mfa_enrollment" && !challenge.TryGetProperty("accessToken", out _),
        "password grants enrollment only");
    var ticket = challenge.GetProperty("ticket").GetString()!;
    client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", ticket);
    using (var denied = await client.GetAsync("/api/v1/employees")) Check(denied.StatusCode == HttpStatusCode.Unauthorized, "ticket cannot access protected API");
    client.DefaultRequestHeaders.Authorization = null;
    var setup = await Post("/api/v1/mfa/enrollment", new { ticket });
    using (var denied = await client.PostAsJsonAsync("/api/v1/mfa/complete", new { ticket, code = "invalid" }))
        Check(denied.StatusCode == HttpStatusCode.Unauthorized, "invalid MFA denied");
    var code = new Totp(Base32Encoding.ToBytes(setup.GetProperty("secret").GetString()!)).ComputeTotp();
    var session = await Post("/api/v1/mfa/complete", new { ticket, code });
    Check(session.GetProperty("recoveryCodes").GetArrayLength() == 10, "recovery codes returned once");
    var adminToken = session.GetProperty("accessToken").GetString()!;
    using (var denied = await client.PostAsJsonAsync("/api/v1/mfa/complete", new { ticket, code }))
        Check(denied.StatusCode == HttpStatusCode.Unauthorized, "completed ticket cannot replay");
    var next = await Post("/api/v1/login", new { username = "ceo", password });
    Check(next.GetProperty("status").GetString() == "mfa_required", "enrolled account requires MFA");
    var recovered = await Post("/api/v1/mfa/complete", new { ticket = next.GetProperty("ticket").GetString(),
        code = session.GetProperty("recoveryCodes")[0].GetString() });
    Check(recovered.GetProperty("recoveryCodes").GetArrayLength() == 0, "recovery sign-in does not reveal codes again");
    client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
    using (var search = await client.GetAsync($"/api/v1/credentials?search={privateSearchMarker}&limit=1"))
        Check(search.IsSuccessStatusCode, "bounded account search available");
    using (var auditExport = await client.GetAsync("/api/v1/audit/export?limit=100"))
    {
        var csv = await auditExport.Content.ReadAsStringAsync();
        Check(auditExport.IsSuccessStatusCode && auditExport.Content.Headers.ContentType?.MediaType == "text/csv" &&
            csv.StartsWith("id,actorId,targetId,action,result,occurredAtUtc\r\n", StringComparison.Ordinal),
            "administrator audit CSV export available");
    }
    using (var invalidAuditFilter = await client.GetAsync("/api/v1/audit?action=%01"))
        Check(invalidAuditFilter.StatusCode == HttpStatusCode.BadRequest, "invalid audit filter denied safely");
    if (https) await VerifyManagedFlow();
    var employeePassword = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
    var employeeNewPassword = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
    var employee = await Post("/api/v1/employees", new { username = "synthetic-employee", temporaryPassword = employeePassword });
    using (var changed = await client.PostAsJsonAsync("/api/v1/first-password-change", new {
        username = "synthetic-employee", temporaryPassword = employeePassword, newPassword = employeeNewPassword }))
        Check(changed.StatusCode == HttpStatusCode.NoContent, "employee first password change works with MFA policy");
    var employeeChallenge = await Post("/api/v1/login", new { username = "synthetic-employee", password = employeeNewPassword });
    var employeeTicket = employeeChallenge.GetProperty("ticket").GetString();
    var employeeSetup = await Post("/api/v1/mfa/enrollment", new { ticket = employeeTicket });
    var employeeSession = await Post("/api/v1/mfa/complete", new { ticket = employeeTicket,
        code = new Totp(Base32Encoding.ToBytes(employeeSetup.GetProperty("secret").GetString()!)).ComputeTotp() });
    client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", employeeSession.GetProperty("accessToken").GetString());
    using (var denied = await client.GetAsync("/api/v1/employees")) Check(denied.StatusCode == HttpStatusCode.Forbidden, "MFA employee cannot administer");
    client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
    using (var suspended = await client.PatchAsJsonAsync($"/api/v1/employees/{employee.GetProperty("id").GetString()}/state",
        new { state = "Suspended", currentPassword = password })) Check(suspended.IsSuccessStatusCode, "admin suspends MFA employee");
    client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", employeeSession.GetProperty("accessToken").GetString());
    using (var denied = await client.GetAsync("/api/v1/me")) Check(denied.StatusCode == HttpStatusCode.Unauthorized, "suspension revokes MFA session");
}
catch (Exception error)
{
    failed = true;
    Console.Error.WriteLine(error.Message);
}
finally
{
    if (container)
    {
        using var stop = new Process { StartInfo = new ProcessStartInfo("docker")
            { RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true } };
        foreach (var argument in new[] { "stop", "--time", "5", containerName }) stop.StartInfo.ArgumentList.Add(argument);
        stop.Start();
        await Task.WhenAll(stop.StandardOutput.ReadToEndAsync(), stop.StandardError.ReadToEndAsync(), stop.WaitForExitAsync());
    }
    if (!process.HasExited) process.Kill(entireProcessTree: true);
    await process.WaitForExitAsync();
    await Task.WhenAll(stdout, stderr);
    if ((stdout.Result + stderr.Result).Contains(privateSearchMarker, StringComparison.Ordinal) ||
        (stdout.Result + stderr.Result).Contains(password, StringComparison.Ordinal) ||
        (stdout.Result + stderr.Result).Contains(certificatePassword, StringComparison.Ordinal) ||
        (stdout.Result + stderr.Result).Contains(protectionCertificatePassword, StringComparison.Ordinal))
    {
        Console.Error.WriteLine("Server diagnostics exposed synthetic private input."); failed = true;
    }
    if (failed)
    {
        var diagnosticText = (stdout.Result + "\n" + stderr.Result)
            .Replace(password, "<redacted>", StringComparison.Ordinal)
            .Replace(certificatePassword, "<redacted>", StringComparison.Ordinal)
            .Replace(protectionCertificatePassword, "<redacted>", StringComparison.Ordinal)
            .Replace(privateSearchMarker, "<redacted>", StringComparison.Ordinal);
        var diagnostics = diagnosticText.Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Where(line => line.Contains("Exception", StringComparison.OrdinalIgnoreCase) || line.TrimStart().StartsWith("at ", StringComparison.Ordinal))
            .Take(20);
        Console.Error.WriteLine("Server diagnostics:\n" + string.Join(Environment.NewLine, diagnostics));
        var types = System.Text.RegularExpressions.Regex.Matches(stdout.Result + stderr.Result, @"\b(?:[A-Za-z0-9_]+\.)*[A-Za-z0-9_]+Exception\b")
            .Select(match => match.Value).Distinct().Take(10);
        Console.Error.WriteLine("Server exception types: " + string.Join(", ", types));
    }
    for (var retry = 0; retry < 30; retry++)
    {
        try { Directory.Delete(directory, recursive: true); break; }
        catch (IOException) when (retry < 29) { await Task.Delay(100); }
        catch (IOException) { Console.Error.WriteLine("Synthetic HTTP test cleanup remained locked."); failed = true; }
    }
}
if (!failed) Console.WriteLine($"SPRE {(container ? "Linux container HTTPS" : https ? "HTTPS staging" : "HTTP")} MFA checks passed ({checks} assertions).");
return failed ? 1 : 0;
async Task<JsonElement> Post(string url, object body)
{
    using var response = await client.PostAsJsonAsync(url, body);
    if (!response.IsSuccessStatusCode)
    {
        var bodyText = await response.Content.ReadAsStringAsync();
        throw new Exception($"HTTP check failed at {url}: {(int)response.StatusCode} {bodyText[..Math.Min(bodyText.Length, 200)]}");
    }
    using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
    return json.RootElement.Clone();
}
void Check(bool condition, string name) { checks++; if (!condition) throw new Exception($"Failed: {name}"); }

async Task VerifyManagedFlow()
{
    var companyOrigin = client.BaseAddress!.GetLeftPart(UriPartial.Authority);
    using var physical = new SyntheticAuthenticator();
    var options = As<DeviceOptions>(await Post("/api/v1/devices/registration/options", new { name = "Synthetic HTTP authenticator", currentPassword = password }));
    var device = await Post("/api/v1/devices/registration/complete", new { ceremonyId = options.CeremonyId, credential = physical.Register(options, companyOrigin) });
    var deviceId = device.GetProperty("id").GetGuid();
    Check(device.GetProperty("state").GetInt32() == 0, "HTTP enrollment requires approval");
    using (var approved = await client.PatchAsJsonAsync($"/api/v1/devices/{deviceId}/state", new { state = 1, currentPassword = password }))
        Check(approved.IsSuccessStatusCode, "HTTP administrator approves authenticator");
    var binding = As<DeviceOptions>(await Post($"/api/v1/devices/{deviceId}/binding/options", new { }));
    var me = await client.GetFromJsonAsync<JsonElement>("/api/v1/me");
    var memberId = me.GetProperty("id").GetGuid();
    using (var bound = await client.PostAsJsonAsync("/api/v1/devices/binding/complete", new { ceremonyId = binding.CeremonyId, credential = physical.Assert(binding, companyOrigin, memberId) }))
        Check(bound.IsSuccessStatusCode, "HTTP session bound after WebAuthn verification");
    var currentSessions = await client.GetFromJsonAsync<JsonElement>("/api/v1/me/sessions");
    Check(currentSessions.EnumerateArray().Any(s => s.GetProperty("isCurrent").GetBoolean() && s.GetProperty("deviceId").GetGuid() == deviceId), "bound device exposed to extension connection check");
    var managedStatus = await client.GetFromJsonAsync<JsonElement>("/api/v1/managed/status");
    var credentialMode = managedStatus.GetProperty("credentialMode").GetString();
    Check(credentialMode == "external" || credentialMode == "central", "managed mode status is explicit");
    if (credentialMode == "external")
    {
        using (var rule = await client.PostAsJsonAsync("/api/v1/managed/rules", new { relyingPartyId = "accounts.example.test",
            origin = "https://accounts.example.test", enabled = true, companyAccountsAcknowledged = true, currentPassword = password }))
            Check(rule.IsSuccessStatusCode, "HTTP external RP rule configured");
        using (var registered = await client.PostAsJsonAsync("/api/v1/managed/external-credentials", new {
            relyingPartyId = "accounts.example.test", origin = "https://accounts.example.test", accountLabel = "synthetic@example.test" }))
            Check(registered.IsSuccessStatusCode, "HTTP external metadata registration accepted");
        using (var used = await client.PostAsJsonAsync("/api/v1/managed/external-use", new {
            relyingPartyId = "accounts.example.test", origin = "https://accounts.example.test", accountHint = "synthetic@example.test" }))
            Check(used.IsSuccessStatusCode, "HTTP external metadata authorization accepted");
        return;
    }
    using (var rule = await client.PostAsJsonAsync("/api/v1/managed/rules", new { relyingPartyId = "accounts.example.test",
        origin = "https://accounts.example.test", enabled = true, companyAccountsAcknowledged = true, currentPassword = password }))
        Check(rule.IsSuccessStatusCode, "HTTP RP rule configured");
    var external = new Fido2(new Fido2Configuration { RPID = "accounts.example.test", RPName = "Synthetic external service",
        Origins = new HashSet<string> { "https://accounts.example.test" } });
    var user = new Fido2User { Id = RandomNumberGenerator.GetBytes(32), Name = "synthetic@example.test", DisplayName = "Synthetic external account" };
    var original = external.RequestNewCredential(new RequestNewCredentialParams { User = user,
        AuthenticatorSelection = new AuthenticatorSelection { UserVerification = UserVerificationRequirement.Required }, AttestationPreference = AttestationConveyancePreference.None });
    var clientData = JsonSerializer.SerializeToUtf8Bytes(new { type = "webauthn.create", challenge = WebEncoders.Base64UrlEncode(original.Challenge),
        origin = "https://accounts.example.test", crossOrigin = false });
    var operation = As<ManagedOperationView>(await Post("/api/v1/managed/registration/options", new {
        relyingPartyId = "accounts.example.test", clientDataJson = WebEncoders.Base64UrlEncode(clientData), userHandle = WebEncoders.Base64UrlEncode(user.Id), userName = user.Name, algorithms = new[] { -7 },
        requireResidentKey = true, requireUserVerification = true }));
    var createdJson = await Post($"/api/v1/managed/operations/{operation.Id}/complete", new { proof = physical.Assert(operation.Approval, companyOrigin, memberId, counter: 2) });
    var created = As<ManagedCredentialResult>(createdJson);
    Check(!createdJson.TryGetProperty("privateKey", out _), "central HTTP response has no private key");
    var registration = await external.MakeNewCredentialAsync(new MakeNewCredentialParams {
        OriginalOptions = original, IsCredentialIdUniqueToUserCallback = (_, _) => Task.FromResult(true),
        AttestationResponse = new AuthenticatorAttestationRawResponse { Id = created.CredentialId, RawId = WebEncoders.Base64UrlDecode(created.CredentialId),
            Type = PublicKeyCredentialType.PublicKey, ClientExtensionResults = new AuthenticationExtensionsClientOutputs(),
            Response = new AuthenticatorAttestationRawResponse.AttestationResponse { AttestationObject = WebEncoders.Base64UrlDecode(created.AttestationObject!), ClientDataJson = clientData, Transports = [] } } });
    Check(registration.PublicKey.Length > 0, "central HTTP registration accepted by synthetic RP verifier");
    Check((WebEncoders.Base64UrlDecode(created.AuthenticatorData)[32] & 0x04) == 0x04,
        "central HTTP registration preserves user-verification requirement");
    var pendingCredentials = await client.GetFromJsonAsync<JsonElement>("/api/v1/credentials");
    Check(pendingCredentials.EnumerateArray().Any(item => item.GetProperty("id").GetGuid() == created.Id &&
        item.GetProperty("state").GetInt32() == (int)CredentialState.Pending),
        "HTTP registration remains pending until provider acceptance is confirmed");
    using (var activated = await client.PatchAsJsonAsync($"/api/v1/credentials/{created.Id}/state",
        new { state = "Active", currentPassword = password }))
        Check(activated.IsSuccessStatusCode, "HTTP administrator can activate a provider-verified credential");
    var assertionOptions = external.GetAssertionOptions(new GetAssertionOptionsParams { AllowedCredentials = [new PublicKeyCredentialDescriptor(registration.Id)], UserVerification = UserVerificationRequirement.Required });
    var assertionData = JsonSerializer.SerializeToUtf8Bytes(new { type = "webauthn.get", challenge = WebEncoders.Base64UrlEncode(assertionOptions.Challenge), origin = "https://accounts.example.test", crossOrigin = false });
    var assertionRequest = new { credentialId = created.Id, relyingPartyId = "accounts.example.test", clientDataJson = WebEncoders.Base64UrlEncode(assertionData), allowCredentialIds = new[] { created.CredentialId }, requireUserVerification = true };
    var assertionOperation = As<ManagedOperationView>(await Post("/api/v1/managed/assertion/options", assertionRequest));
    var signed = As<ManagedCredentialResult>(await Post($"/api/v1/managed/operations/{assertionOperation.Id}/complete", new { proof = physical.Assert(assertionOperation.Approval, companyOrigin, memberId, counter: 3) }));
    var verified = await external.MakeAssertionAsync(new MakeAssertionParams { OriginalOptions = assertionOptions, StoredPublicKey = registration.PublicKey,
        StoredSignatureCounter = 0, IsUserHandleOwnerOfCredentialIdCallback = (args, _) => Task.FromResult(args.UserHandle.SequenceEqual(user.Id)),
        AssertionResponse = new AuthenticatorAssertionRawResponse { Id = signed.CredentialId, RawId = WebEncoders.Base64UrlDecode(signed.CredentialId),
            Type = PublicKeyCredentialType.PublicKey, ClientExtensionResults = new AuthenticationExtensionsClientOutputs(),
            Response = new AuthenticatorAssertionRawResponse.AssertionResponse { AuthenticatorData = WebEncoders.Base64UrlDecode(signed.AuthenticatorData), Signature = WebEncoders.Base64UrlDecode(signed.Signature!),
                ClientDataJson = assertionData, UserHandle = WebEncoders.Base64UrlDecode(signed.UserHandle!) } } });
    Check(verified.SignCount == 0, "central HTTP assertion accepted by synthetic RP verifier");
    var blocked = As<ManagedOperationView>(await Post("/api/v1/managed/assertion/options", assertionRequest));
    using (var disabled = await client.PatchAsJsonAsync($"/api/v1/credentials/{created.Id}/state", new { state = "Disabled", currentPassword = password }))
        Check(disabled.IsSuccessStatusCode, "HTTP global key disable accepted");
    using (var denied = await client.PostAsJsonAsync($"/api/v1/managed/operations/{blocked.Id}/complete", new { proof = physical.Assert(blocked.Approval, companyOrigin, memberId, counter: 4) }))
        Check(denied.StatusCode == HttpStatusCode.Forbidden, "HTTP disable blocks already-prepared signing");
    if (container) await VerifyContainerRecovery(memberId);
}

async Task VerifyContainerRecovery(Guid administratorId)
{
    var secrets = Path.Combine(directory, "secrets");
    await File.WriteAllTextAsync(Path.Combine(secrets, "backup-passphrase"), Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
    await File.WriteAllTextAsync(Path.Combine(secrets, "recovery-password"), Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
    await File.WriteAllTextAsync(Path.Combine(secrets, "manifest.json"), JsonSerializer.Serialize(new {
        databasePath = "/data/spre.db", keyRingPath = "/keys", protectionCertificatePath = "/run/secrets/protection.pfx",
        protectionCertificatePasswordFile = "/run/secrets/protection-password", publicOrigin = client.BaseAddress!.GetLeftPart(UriPartial.Authority) }));
    var command = new[] { "exec", "--env", "SPRE_BACKUP_PASSPHRASE_FILE=/run/secrets/backup-passphrase", containerName, "dotnet", "/backup/Spre.Backup.dll" };
    Check(await Docker([.. command, "bundle-backup", "/run/secrets/manifest.json", "/data/synthetic.sprebundle"]) == 0,
        "Linux full custody bundle backup");
    Check(await Docker([.. command, "bundle-restore", "/data/synthetic.sprebundle", "/data/isolated-restore", administratorId.ToString(), "/run/secrets/recovery-password"]) == 0,
        "Linux full custody bundle restoration");
    var recovered = Path.Combine(directory, "recovered");
    Check(await Docker(["cp", $"{containerName}:/data/isolated-restore", recovered]) == 0, "synthetic recovered assets copied for independent verification");
    using var db = new EnterpriseDbContext(new DbContextOptionsBuilder<EnterpriseDbContext>().UseSqlite(
        new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder { DataSource = Path.Combine(recovered, "database.db"), Pooling = false }.ToString()).Options);
    Check(!await db.Sessions.AnyAsync() && !await db.Devices.AnyAsync(d => d.State != 2) &&
        (await db.Members.SingleAsync(m => m.Id == administratorId)).MustChangePassword && await db.ProtectedPasskeys.CountAsync() == 1,
        "Linux restore invalidates access and preserves organization key");
    using var certificate = X509CertificateLoader.LoadPkcs12FromFile(Path.Combine(recovered, "protection.pfx"), protectionCertificatePassword);
    var provider = DataProtectionProvider.Create(new DirectoryInfo(Path.Combine(recovered, "keys")), settings =>
        settings.SetApplicationName("SPR Enterprise").ProtectKeysWithCertificate(certificate).DisableAutomaticKeyGeneration());
    try
    {
        var row = await db.ProtectedPasskeys.SingleAsync();
        var keyBytes = provider.CreateProtector("SPR.Passkey.v1", row.OrganizationId.ToString("N"), row.Id.ToString("N"))
            .Unprotect(Convert.FromBase64String(row.ProtectedPrivateKey));
        using var signer = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        try
        {
            try { signer.ImportECPrivateKey(keyBytes, out _); }
            catch (CryptographicException) { signer.ImportPkcs8PrivateKey(keyBytes, out _); }
        }
        finally { CryptographicOperations.ZeroMemory(keyBytes); }
        using var verifier = ECDsa.Create(); verifier.ImportSubjectPublicKeyInfo(row.PublicKey, out _);
        var challenge = RandomNumberGenerator.GetBytes(32);
        Check(verifier.VerifyData(challenge, signer.SignData(challenge, HashAlgorithmName.SHA256), HashAlgorithmName.SHA256),
            "Linux backup key can be recovered and verified on Windows");
    }
    finally { if (provider is IDisposable disposable) disposable.Dispose(); }
}
async Task<int> Docker(string[] arguments)
{
    using var command = new Process { StartInfo = new ProcessStartInfo("docker")
        { RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true } };
    foreach (var argument in arguments) command.StartInfo.ArgumentList.Add(argument);
    command.Start();
    await Task.WhenAll(command.StandardOutput.ReadToEndAsync(), command.StandardError.ReadToEndAsync(), command.WaitForExitAsync());
    return command.ExitCode;
}
static T As<T>(JsonElement json) => JsonSerializer.Deserialize<T>(json.GetRawText(), new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
