using eWatson.Primitives.Results;

namespace eWatson.Passkeys.Registration;

/// <summary>
/// Registers a passkey in two steps: options for the browser, then the check of its answer.
/// </summary>
public interface IPasskeyRegistration
{
    /// <summary>
    /// Starts a registration. The application has already decided that this user may register.
    /// </summary>
    PasskeyChallenge Begin(PasskeyRegistrationRequest request);

    /// <summary>
    /// Verifies the answer of the browser. The ceremony is used up, also when the answer is rejected.
    /// </summary>
    /// <param name="ceremonyId">The id from <see cref="PasskeyChallenge.CeremonyId"/>.</param>
    /// <param name="responseJson">The answer of <c>navigator.credentials.create()</c> as JSON.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The passkey to store, or <see cref="PasskeyErrors.RegistrationExpired"/> or
    /// <see cref="PasskeyErrors.RegistrationInvalid"/>.
    /// </returns>
    Task<Result<VerifiedRegistration>> CompleteAsync(
        Guid ceremonyId, string responseJson, CancellationToken ct = default);
}
