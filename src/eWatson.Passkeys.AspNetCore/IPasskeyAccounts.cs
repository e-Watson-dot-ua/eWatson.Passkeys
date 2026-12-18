using eWatson.Passkeys.Registration;
using eWatson.Passkeys.SignIn;
using eWatson.Primitives.Results;

namespace eWatson.Passkeys.AspNetCore;

/// <summary>
/// The application's side of the ready passkey endpoints: who may register, where passkeys and
/// sessions are stored. Implemented by the application; register it scoped.
/// </summary>
/// <remarks>
/// The library opens no transaction: each call is one operation of the application. An error
/// returned here reaches the browser as ProblemDetails with its code, the status by its kind.
/// </remarks>
public interface IPasskeyAccounts
{
    /// <summary>
    /// Decides who registers a passkey, before the registration starts.
    /// </summary>
    /// <param name="registrant">The request: who is signed in, and the body as sent.</param>
    /// <param name="ct">The request's cancellation token.</param>
    /// <returns>
    /// The user to register, or an error, for example a one-time code that is not valid.
    /// </returns>
    Task<Result<PasskeyRegistrationRequest>> FindRegistrantAsync(PasskeyRegistrant registrant, CancellationToken ct);

    /// <summary>
    /// Stores a passkey the library has verified.
    /// </summary>
    /// <param name="registration">The passkey and the application's reference given at the start.</param>
    /// <param name="ct">The request's cancellation token.</param>
    /// <returns>Success, or an error, for example a one-time code used meanwhile.</returns>
    Task<Result> StoreAsync(VerifiedRegistration registration, CancellationToken ct);

    /// <summary>
    /// Stores the passkey's counter and opens a session after a verified sign-in. The endpoint then
    /// issues the token for the session.
    /// </summary>
    /// <param name="signIn">Who signed in, with which passkey, and its new counter.</param>
    /// <param name="client">Where the request came from.</param>
    /// <param name="ct">The request's cancellation token.</param>
    /// <returns>The session opened, or an error, for example a user who may no longer sign in.</returns>
    Task<Result<PasskeySession>> OpenSessionAsync(VerifiedSignIn signIn, PasskeyClient client, CancellationToken ct);

    /// <summary>
    /// Ends the session of the signed-in user. The endpoint then removes the cookie.
    /// </summary>
    /// <param name="session">The session the token names.</param>
    /// <param name="ct">The request's cancellation token.</param>
    /// <returns>Success, or an error.</returns>
    Task<Result> EndSessionAsync(PasskeySession session, CancellationToken ct);

    /// <summary>
    /// Records a rejected sign-in, if the application keeps such a log. Does nothing by default.
    /// </summary>
    /// <param name="failure">The error, the credential id the answer showed, where it came from.</param>
    /// <param name="ct">The request's cancellation token.</param>
    /// <returns>A task that completes when the failure is recorded.</returns>
    Task OnSignInFailedAsync(PasskeySignInFailure failure, CancellationToken ct) => Task.CompletedTask;
}
