using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

// Isolated research proof. No network endpoint, database, or real credential is involved.
using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
var rpId = "example.test";
var origin = "https://example.test";
var challenge = RandomNumberGenerator.GetBytes(32);
var clientDataJson = JsonSerializer.SerializeToUtf8Bytes(new
{
    type = "webauthn.get",
    challenge = Base64Url(challenge),
    origin,
    crossOrigin = false
});
var clientDataHash = SHA256.HashData(clientDataJson);
var assertion = MakeSyntheticAssertion(key, rpId, origin, challenge, clientDataJson,
    confirmedPresence: true, confirmedVerification: true);
Check(VerifySyntheticAssertion(key, rpId, origin, challenge, assertion), "valid synthetic assertion");
Check(!VerifySyntheticAssertion(key, "other.test", origin, challenge, assertion), "wrong RP denied");
Check(!VerifySyntheticAssertion(key, rpId, "https://other.test", challenge, assertion), "wrong origin denied");
Check(!VerifySyntheticAssertion(key, rpId, origin, RandomNumberGenerator.GetBytes(32), assertion),
    "wrong challenge denied");
var tampered = assertion with { Signature = assertion.Signature.ToArray() };
tampered.Signature[0] ^= 1;
Check(!VerifySyntheticAssertion(key, rpId, origin, challenge, tampered), "tampered signature denied");
try
{
    MakeSyntheticAssertion(key, rpId, origin, challenge, clientDataJson,
        confirmedPresence: false, confirmedVerification: true);
    throw new Exception("Missing presence accepted.");
}
catch (InvalidOperationException) { }
try
{
    MakeSyntheticAssertion(key, rpId, origin, challenge, clientDataJson,
        confirmedPresence: true, confirmedVerification: false);
    throw new Exception("Missing verification accepted.");
}
catch (InvalidOperationException) { }
Check(clientDataHash.Length == 32, "client data SHA-256 length");
Console.WriteLine("Synthetic WebAuthn assertion proof passed (8 checks). No provider compatibility or trusted presence was established.");

static SyntheticAssertion MakeSyntheticAssertion(ECDsa key, string rpId, string expectedOrigin,
    byte[] expectedChallenge, byte[] clientDataJson, bool confirmedPresence, bool confirmedVerification)
{
    if (!confirmedPresence || !confirmedVerification) throw new InvalidOperationException("Confirmation required.");
    if (!TryReadClientData(clientDataJson, expectedOrigin, expectedChallenge))
        throw new InvalidOperationException("Client data mismatch.");
    var authData = new byte[37];
    SHA256.HashData(Encoding.UTF8.GetBytes(rpId)).CopyTo(authData, 0);
    authData[32] = 0x05; // UP and UV, only for this synthetic confirmed test.
    var clientHash = SHA256.HashData(clientDataJson);
    var signed = authData.Concat(clientHash).ToArray();
    var signature = key.SignData(signed, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);
    return new SyntheticAssertion(authData, clientDataJson, signature);
}

static bool VerifySyntheticAssertion(ECDsa key, string rpId, string expectedOrigin,
    byte[] expectedChallenge, SyntheticAssertion assertion)
{
    if (assertion.AuthenticatorData.Length != 37 || (assertion.AuthenticatorData[32] & 0x05) != 0x05 ||
        !assertion.AuthenticatorData.AsSpan(0, 32).SequenceEqual(SHA256.HashData(Encoding.UTF8.GetBytes(rpId))) ||
        !TryReadClientData(assertion.ClientDataJson, expectedOrigin, expectedChallenge)) return false;
    var signed = assertion.AuthenticatorData.Concat(SHA256.HashData(assertion.ClientDataJson)).ToArray();
    return key.VerifyData(signed, assertion.Signature, HashAlgorithmName.SHA256,
        DSASignatureFormat.Rfc3279DerSequence);
}

static bool TryReadClientData(byte[] json, string expectedOrigin, byte[] expectedChallenge)
{
    try
    {
        using var parsed = JsonDocument.Parse(json);
        var root = parsed.RootElement;
        return root.GetProperty("type").GetString() == "webauthn.get" &&
            root.GetProperty("origin").GetString() == expectedOrigin &&
            root.GetProperty("challenge").GetString() == Base64Url(expectedChallenge) &&
            root.GetProperty("crossOrigin").ValueKind == JsonValueKind.False;
    }
    catch (Exception error) when (error is JsonException or KeyNotFoundException or InvalidOperationException)
    {
        return false;
    }
}

static string Base64Url(byte[] data) => Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');
static void Check(bool condition, string name)
{
    if (!condition) throw new Exception($"Failed: {name}");
}

internal sealed record SyntheticAssertion(byte[] AuthenticatorData, byte[] ClientDataJson, byte[] Signature);
