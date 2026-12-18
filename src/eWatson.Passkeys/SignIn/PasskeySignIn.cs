using System.Buffers.Text;
using System.Text.Json;
using eWatson.Passkeys.Ceremonies;
using eWatson.Primitives.Results;
using Fido2NetLib;
using Fido2NetLib.Objects;
using Microsoft.Extensions.Logging;

namespace eWatson.Passkeys.SignIn;

/// <summary>
/// <see cref="IPasskeySignIn"/> on Fido2.
/// </summary>
internal sealed partial class PasskeySignIn(
    PasskeyServer server,
    PendingCeremonies ceremonies,
    IPasskeyStore store,
    ILogger<PasskeySignIn> logger) : IPasskeySignIn
{
    /// <inheritdoc />
    public PasskeyChallenge Begin()
    {
        // No allowed list: the device offers its own passkeys. It verifies the user (PIN, biometrics).
        var options = server.Fido2.GetAssertionOptions(new GetAssertionOptionsParams
        {
            AllowedCredentials = [],
            UserVerification = UserVerificationRequirement.Required,
        });

        var id = ceremonies.Add(new PendingSignIn(options));
        return new PasskeyChallenge(id, options.ToJson());
    }

    /// <inheritdoc />
    public async Task<Result<VerifiedSignIn>> CompleteAsync(
        Guid ceremonyId, string responseJson, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(responseJson);

        if (!ceremonies.TryTake<PendingSignIn>(ceremonyId, out var pending))
        {
            return PasskeyErrors.SignInExpired;
        }

        try
        {
            var response = JsonSerializer.Deserialize<AuthenticatorAssertionRawResponse>(responseJson)
                ?? throw new JsonException("The answer is empty.");
            if (response.RawId is not { Length: > 0 })
            {
                throw new JsonException("The answer has no rawId.");
            }

            // The device chose the passkey, so WebAuthn requires the user handle. Without it Fido2 would
            // skip the owner check below.
            if (response.Response?.UserHandle is not { Length: > 0 })
            {
                throw new JsonException("The answer has no userHandle.");
            }

            // Unknown or revoked: the same answer as a bad signature, nothing to probe.
            var passkey = await store.FindActiveAsync(response.RawId, ct).ConfigureAwait(false);
            if (passkey is null)
            {
                LogUnknown(logger);
                return PasskeyErrors.SignInInvalid;
            }

            // Fido2 checks the challenge, the domain, the origin, the flags, the signature and that the
            // counter went up. The user handle must be the owner's id, as written at registration.
            var assertion = await server.Fido2.MakeAssertionAsync(new MakeAssertionParams
            {
                AssertionResponse = response,
                OriginalOptions = pending.Options,
                StoredPublicKey = passkey.PublicKey,
                StoredSignatureCounter = passkey.SignCount,
                IsUserHandleOwnerOfCredentialIdCallback = (args, _) => Task.FromResult(
                    args.UserHandle.AsSpan().SequenceEqual(passkey.UserId.ToByteArray())
                    && args.CredentialId.AsSpan().SequenceEqual(passkey.CredentialId)),
            }, ct).ConfigureAwait(false);

            return new VerifiedSignIn(passkey.UserId, passkey.Id, assertion.SignCount);
        }
        catch (Exception ex) when (ex is Fido2VerificationException or JsonException)
        {
            LogRejected(logger, ex);
            return PasskeyErrors.SignInInvalid;
        }
    }

    /// <inheritdoc />
    public byte[]? ReadCredentialId(string responseJson)
    {
        ArgumentNullException.ThrowIfNull(responseJson);

        // rawId only: an answer broken elsewhere still names the passkey shown.
        try
        {
            using var json = JsonDocument.Parse(responseJson);
            return json.RootElement.ValueKind == JsonValueKind.Object
                && json.RootElement.TryGetProperty("rawId", out var rawId)
                && rawId.ValueKind == JsonValueKind.String
                && Base64Url.DecodeFromChars(rawId.GetString()) is { Length: > 0 } id
                ? id
                : null;
        }
        catch (Exception ex) when (ex is JsonException or FormatException)
        {
            return null;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Passkey sign-in rejected: the passkey is unknown or revoked.")]
    private static partial void LogUnknown(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Passkey sign-in rejected.")]
    private static partial void LogRejected(ILogger logger, Exception exception);
}
