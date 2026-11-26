using System.Buffers.Binary;
using System.Formats.Cbor;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Fido2NetLib;
using Fido2NetLib.Objects;
using Spre.Application;

// Generated solely for synthetic verifier tests. No external account or physical-presence claim.
internal sealed class SyntheticAuthenticator : IDisposable
{
    private readonly ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    private readonly byte[] credentialId = RandomNumberGenerator.GetBytes(32);
    public AuthenticatorAttestationRawResponse Register(DeviceOptions options, string origin, bool verified = true, bool backupEligible = false)
    {
        var parameters = key.ExportParameters(false);
        var cose = new CborWriter();
        cose.WriteStartMap(5);
        cose.WriteInt32(1); cose.WriteInt32(2);
        cose.WriteInt32(3); cose.WriteInt32(-7);
        cose.WriteInt32(-1); cose.WriteInt32(1);
        cose.WriteInt32(-2); cose.WriteByteString(parameters.Q.X!);
        cose.WriteInt32(-3); cose.WriteByteString(parameters.Q.Y!);
        cose.WriteEndMap();
        var data = AuthenticatorData(new Uri(origin).Host, (byte)(0x41 | (verified ? 4 : 0) | (backupEligible ? 8 : 0)), 0)
            .Concat(new byte[16]).Concat(new byte[] { 0, (byte)credentialId.Length }).Concat(credentialId).Concat(cose.Encode()).ToArray();
        var attestation = new CborWriter();
        attestation.WriteStartMap(3);
        attestation.WriteTextString("fmt"); attestation.WriteTextString("none");
        attestation.WriteTextString("attStmt"); attestation.WriteStartMap(0); attestation.WriteEndMap();
        attestation.WriteTextString("authData"); attestation.WriteByteString(data);
        attestation.WriteEndMap();
        return new AuthenticatorAttestationRawResponse { Id = Base64Url(credentialId), RawId = credentialId,
            Type = PublicKeyCredentialType.PublicKey, ClientExtensionResults = new AuthenticationExtensionsClientOutputs(),
            Response = new AuthenticatorAttestationRawResponse.AttestationResponse { AttestationObject = attestation.Encode(),
                ClientDataJson = ClientData(options, origin, "webauthn.create"), Transports = [AuthenticatorTransport.Internal] } };
    }
    public AuthenticatorAssertionRawResponse Assert(DeviceOptions options, string origin, Guid memberId, uint counter = 1, bool verified = true)
    {
        var data = AuthenticatorData(new Uri(origin).Host, (byte)(verified ? 5 : 1), counter);
        var clientData = ClientData(options, origin, "webauthn.get");
        return new AuthenticatorAssertionRawResponse { Id = Base64Url(credentialId), RawId = credentialId,
            Type = PublicKeyCredentialType.PublicKey, ClientExtensionResults = new AuthenticationExtensionsClientOutputs(),
            Response = new AuthenticatorAssertionRawResponse.AssertionResponse { AuthenticatorData = data, ClientDataJson = clientData,
                Signature = key.SignData(data.Concat(SHA256.HashData(clientData)).ToArray(), HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence),
                UserHandle = memberId.ToByteArray() } };
    }
    private static byte[] AuthenticatorData(string rpId, byte flags, uint counter)
    {
        var data = new byte[37]; SHA256.HashData(Encoding.UTF8.GetBytes(rpId)).CopyTo(data, 0); data[32] = flags;
        BinaryPrimitives.WriteUInt32BigEndian(data.AsSpan(33), counter); return data;
    }
    private static byte[] ClientData(DeviceOptions options, string origin, string type) => JsonSerializer.SerializeToUtf8Bytes(new {
        type, challenge = options.PublicKey.GetProperty("challenge").GetString(), origin, crossOrigin = false });
    private static string Base64Url(byte[] data) => Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    public void Dispose() => key.Dispose();
}
