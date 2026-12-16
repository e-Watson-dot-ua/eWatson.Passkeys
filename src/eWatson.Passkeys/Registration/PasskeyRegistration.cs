using System.Text.Json;
using eWatson.Passkeys.Ceremonies;
using eWatson.Primitives.Guards;
using eWatson.Primitives.Results;
using Fido2NetLib;
using Fido2NetLib.Objects;
using Microsoft.Extensions.Logging;

namespace eWatson.Passkeys.Registration;

/// <summary>
/// <see cref="IPasskeyRegistration"/> on Fido2.
/// </summary>
internal sealed partial class PasskeyRegistration(
    PasskeyServer server,
    PendingCeremonies ceremonies,
    IPasskeyStore store,
    ILogger<PasskeyRegistration> logger) : IPasskeyRegistration
{
    /// <inheritdoc />
    public PasskeyChallenge Begin(PasskeyRegistrationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        Guard.Against.EmptyGuid(request.UserId);
        Guard.Against.NullOrWhiteSpace(request.UserName);

        // Resident key: later the user signs in without typing a name.
        // User verification: the device asks for a PIN or biometrics.
        // No attestation: the make of the device is not checked.
        var options = server.Fido2.RequestNewCredential(new RequestNewCredentialParams
        {
            User = new Fido2User
            {
                Id = request.UserId.ToByteArray(),
                Name = request.UserName,
                DisplayName = request.UserName,
            },
            ExcludeCredentials = [],
            AuthenticatorSelection = new AuthenticatorSelection
            {
                ResidentKey = ResidentKeyRequirement.Required,
                UserVerification = UserVerificationRequirement.Required,
            },
            AttestationPreference = AttestationConveyancePreference.None,
        });

        if (!string.IsNullOrWhiteSpace(request.ServerName))
        {
            options.Rp = new PublicKeyCredentialRpEntity(options.Rp.Id, request.ServerName, options.Rp.Icon);
        }

        var id = ceremonies.Add(new PendingRegistration(options, request.UserId, request.Reference));
        return new PasskeyChallenge(id, options.ToJson());
    }

    /// <inheritdoc />
    public async Task<Result<VerifiedRegistration>> CompleteAsync(
        Guid ceremonyId, string responseJson, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(responseJson);

        if (!ceremonies.TryTake<PendingRegistration>(ceremonyId, out var pending))
        {
            return PasskeyErrors.RegistrationExpired;
        }

        try
        {
            var response = JsonSerializer.Deserialize<AuthenticatorAttestationRawResponse>(responseJson)
                ?? throw new JsonException("The answer is empty.");

            // Fido2 checks the challenge, the domain, the origin, the flags and the format.
            var credential = await server.Fido2.MakeNewCredentialAsync(new MakeNewCredentialParams
            {
                AttestationResponse = response,
                OriginalOptions = pending.Options,
                IsCredentialIdUniqueToUserCallback = async (args, token) =>
                    !await store.ExistsAsync(args.CredentialId, token).ConfigureAwait(false),
            }, ct).ConfigureAwait(false);

            return new VerifiedRegistration(
                new Passkey
                {
                    UserId = pending.UserId,
                    CredentialId = credential.Id,
                    PublicKey = credential.PublicKey,
                    SignCount = credential.SignCount,
                    IsBackupEligible = credential.IsBackupEligible,
                    IsBackedUp = credential.IsBackedUp,
                },
                pending.Reference);
        }
        catch (Exception ex) when (ex is Fido2VerificationException or JsonException)
        {
            LogRejected(logger, ex, pending.UserId);
            return PasskeyErrors.RegistrationInvalid;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Passkey registration rejected for user {UserId}.")]
    private static partial void LogRejected(ILogger logger, Exception exception, Guid userId);
}
