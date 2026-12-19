using eWatson.Passkeys.Resources;
using eWatson.Primitives.Results;

namespace eWatson.Passkeys;

/// <summary>
/// Expected failures of passkey ceremonies. The codes are stable: choose the text for the user by them.
/// </summary>
/// <remarks>
/// The message is the user's text, in the current UI culture when the error is read: Ukrainian for
/// <c>uk</c>, English for any other. So each read makes a new error; equal errors still compare equal.
/// </remarks>
public static class PasskeyErrors
{
    /// <summary>
    /// The registration is unknown, already answered or older than 5 minutes: the user starts again.
    /// </summary>
    public static ResultError RegistrationExpired => new(
        ErrorKind.Validation, "passkeys.registration.expired", PasskeyErrorMessages.RegistrationExpired);

    /// <summary>
    /// The answer of the device was rejected. One error for every reason; the reason is in the log.
    /// </summary>
    public static ResultError RegistrationInvalid => new(
        ErrorKind.Validation, "passkeys.registration.invalid", PasskeyErrorMessages.RegistrationInvalid);

    /// <summary>
    /// The sign-in is unknown, already answered or older than 5 minutes: the user starts again.
    /// </summary>
    public static ResultError SignInExpired => new(
        ErrorKind.Validation, "passkeys.signin.expired", PasskeyErrorMessages.SignInExpired);

    /// <summary>
    /// The answer of the device was rejected, or its passkey is unknown or revoked. One error for every
    /// reason; the reason is in the log.
    /// </summary>
    public static ResultError SignInInvalid => new(
        ErrorKind.Validation, "passkeys.signin.invalid", PasskeyErrorMessages.SignInInvalid);
}
