using eWatson.Primitives.Results;

namespace eWatson.Passkeys.SignIn;

/// <summary>
/// Signs in with a passkey in two steps: options for the browser, then the check of its answer.
/// Nobody types a name: the device offers its own passkeys for this server.
/// </summary>
public interface IPasskeySignIn
{
    /// <summary>
    /// Starts a sign-in.
    /// </summary>
    PasskeyChallenge Begin();

    /// <summary>
    /// Verifies the answer of the browser. The ceremony is used up, also when the answer is rejected.
    /// </summary>
    /// <param name="ceremonyId">The id from <see cref="PasskeyChallenge.CeremonyId"/>.</param>
    /// <param name="responseJson">The answer of <c>navigator.credentials.get()</c> as JSON.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Who signed in, or <see cref="PasskeyErrors.SignInExpired"/> or <see cref="PasskeyErrors.SignInInvalid"/>.
    /// Nothing is stored: the application stores the counter and opens its session.
    /// </returns>
    Task<Result<VerifiedSignIn>> CompleteAsync(Guid ceremonyId, string responseJson, CancellationToken ct = default);

    /// <summary>
    /// Reads the credential id an answer presents, without verifying anything, for example to record whose
    /// passkey a failed sign-in showed. Never proof of who sent it.
    /// </summary>
    /// <returns>Null when the answer names no readable credential id.</returns>
    byte[]? ReadCredentialId(string responseJson);
}
