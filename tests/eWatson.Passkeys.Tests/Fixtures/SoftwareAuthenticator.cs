using System.Buffers.Binary;
using System.Buffers.Text;
using System.Formats.Cbor;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace eWatson.Passkeys.Tests.Fixtures;

/// <summary>
/// Passkey device for tests: answers WebAuthn registration and sign-in as a browser would. Test only.
/// </summary>
public sealed class SoftwareAuthenticator : IDisposable
{
    // Key: ECDSA P-256 (COSE alg -7).
    // Registration: attestation "none", so no signature; flags UP + UV (unless UserVerified is off) + AT; counter 0.
    // Registration keeps user.id: discoverable credential returns it as userHandle at sign-in.
    // Sign-in: counter +1 each time; flags UP + UV (UV off: device skipped PIN, rejection tests).
    // Signature: DER over authData + SHA-256(clientData).
    // Synced: flags BE + BS (backup eligible, backed up), as iCloud or Google passkeys on phones.
    // Layout follows WebAuthn: authenticatorData, attestedCredentialData, COSE key, CBOR object.

    private const byte FlagUserPresent = 0x01;
    private const byte FlagUserVerified = 0x04;
    private const byte FlagsUserPresentVerified = FlagUserPresent | FlagUserVerified;
    private const byte FlagAttested = 0x40;
    private const byte FlagsBackupEligibleBackedUp = 0x08 | 0x10;

    private readonly ECDsa _key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    private byte[]? _userHandle;

    public byte[] CredentialId { get; } = RandomNumberGenerator.GetBytes(16);
    public uint SignCount { get; private set; }
    public bool UserVerified { get; set; } = true;
    public bool Synced { get; set; }
    public ECParameters PublicKey => _key.ExportParameters(includePrivateParameters: false);

    public string CreateRegistrationResponse(string optionsJson, string origin)
    {
        using var options = JsonDocument.Parse(optionsJson);
        var challenge = options.RootElement.GetProperty("challenge").GetString()!;
        var rpId = options.RootElement.GetProperty("rp").GetProperty("id").GetString()!;
        _userHandle = Base64Url.DecodeFromChars(
            options.RootElement.GetProperty("user").GetProperty("id").GetString()!);

        var clientData = ClientData("webauthn.create", challenge, origin);

        return JsonSerializer.Serialize(new
        {
            id = Base64Url.EncodeToString(CredentialId),
            rawId = Base64Url.EncodeToString(CredentialId),
            type = "public-key",
            response = new
            {
                attestationObject = Base64Url.EncodeToString(AttestationObject(rpId)),
                clientDataJSON = Base64Url.EncodeToString(clientData),
            },
            clientExtensionResults = new { },
        });
    }

    // Sign-in before registration: test bug, InvalidOperationException.
    public string CreateSignInResponse(string optionsJson, string origin)
    {
        var userHandle = _userHandle ?? throw new InvalidOperationException("Register the device first.");
        using var options = JsonDocument.Parse(optionsJson);
        var challenge = options.RootElement.GetProperty("challenge").GetString()!;
        var rpId = options.RootElement.GetProperty("rpId").GetString()!;

        SignCount++;
        var authenticatorData = SignInAuthenticatorData(rpId);
        var clientData = ClientData("webauthn.get", challenge, origin);
        var signature = _key.SignData(
            [.. authenticatorData, .. SHA256.HashData(clientData)],
            HashAlgorithmName.SHA256,
            DSASignatureFormat.Rfc3279DerSequence);

        return JsonSerializer.Serialize(new
        {
            id = Base64Url.EncodeToString(CredentialId),
            rawId = Base64Url.EncodeToString(CredentialId),
            type = "public-key",
            response = new
            {
                authenticatorData = Base64Url.EncodeToString(authenticatorData),
                clientDataJSON = Base64Url.EncodeToString(clientData),
                signature = Base64Url.EncodeToString(signature),
                userHandle = Base64Url.EncodeToString(userHandle),
            },
            clientExtensionResults = new { },
        });
    }

    public void Dispose() => _key.Dispose();

    private static byte[] ClientData(string type, string challenge, string origin) =>
        Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { type, challenge, origin, crossOrigin = false }));

    // CBOR map, keys in CTAP2 canonical order: fmt, attStmt, authData.
    private byte[] AttestationObject(string rpId)
    {
        var writer = new CborWriter(CborConformanceMode.Lax);
        writer.WriteStartMap(3);
        writer.WriteTextString("fmt");
        writer.WriteTextString("none");
        writer.WriteTextString("attStmt");
        writer.WriteStartMap(0);
        writer.WriteEndMap();
        writer.WriteTextString("authData");
        writer.WriteByteString(AuthenticatorData(rpId));
        writer.WriteEndMap();
        return writer.Encode();
    }

    // rpIdHash 32, flags 1, counter 4, aaguid 16, credential id length 2, credential id, COSE key.
    private byte[] AuthenticatorData(string rpId)
    {
        var data = new List<byte>();
        data.AddRange(SHA256.HashData(Encoding.UTF8.GetBytes(rpId)));
        data.Add((byte)(UserFlags | FlagAttested));
        data.AddRange(new byte[4]);
        data.AddRange(new byte[16]);

        var length = new byte[2];
        BinaryPrimitives.WriteUInt16BigEndian(length, (ushort)CredentialId.Length);
        data.AddRange(length);
        data.AddRange(CredentialId);
        data.AddRange(CosePublicKey());
        return [.. data];
    }

    private byte UserFlags => (byte)((UserVerified ? FlagsUserPresentVerified : FlagUserPresent) | BackupFlags);

    private byte BackupFlags => Synced ? FlagsBackupEligibleBackedUp : (byte)0;

    // rpIdHash 32, flags 1, counter 4 big-endian. No attested credential data at sign-in.
    private byte[] SignInAuthenticatorData(string rpId)
    {
        var counter = new byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(counter, SignCount);
        return [.. SHA256.HashData(Encoding.UTF8.GetBytes(rpId)), UserFlags, .. counter];
    }

    // COSE_Key EC2: kty 2, alg -7 (ES256), crv 1 (P-256), x, y. Keys in canonical order.
    private byte[] CosePublicKey()
    {
        var point = PublicKey.Q;
        var writer = new CborWriter(CborConformanceMode.Lax);
        writer.WriteStartMap(5);
        writer.WriteInt32(1);
        writer.WriteInt32(2);
        writer.WriteInt32(3);
        writer.WriteInt32(-7);
        writer.WriteInt32(-1);
        writer.WriteInt32(1);
        writer.WriteInt32(-2);
        writer.WriteByteString(point.X!);
        writer.WriteInt32(-3);
        writer.WriteByteString(point.Y!);
        writer.WriteEndMap();
        return writer.Encode();
    }
}
