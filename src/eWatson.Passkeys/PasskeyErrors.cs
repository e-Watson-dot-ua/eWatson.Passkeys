using eWatson.Passkeys.Resources;
using eWatson.Primitives.Results;

namespace eWatson.Passkeys;

/// <summary>
/// Expected failures of passkey ceremonies. The codes are stable: choose the text for the user by them.
/// </summary>
public static class PasskeyErrors
{
    /// <summary>
    /// The registration is unknown, already answered or older than 5 minutes: the user starts again.
    /// </summary>
    public static ResultError RegistrationExpired { get; } = new(
        ErrorKind.Validation, "passkeys.registration.expired", PasskeyMessages.RegistrationExpired());

    /// <summary>
    /// The answer of the device was rejected. One error for every reason; the reason is in the log.
    /// </summary>
    public static ResultError RegistrationInvalid { get; } = new(
        ErrorKind.Validation, "passkeys.registration.invalid", PasskeyMessages.RegistrationInvalid());

    /// <summary>
    /// The sign-in is unknown, already answered or older than 5 minutes: the user starts again.
    /// </summary>
    public static ResultError SignInExpired { get; } = new(
        ErrorKind.Validation, "passkeys.signin.expired", PasskeyMessages.SignInExpired());

    /// <summary>
    /// The answer of the device was rejected, or its passkey is unknown or revoked. One error for every
    /// reason; the reason is in the log.
    /// </summary>
    public static ResultError SignInInvalid { get; } = new(
        ErrorKind.Validation, "passkeys.signin.invalid", PasskeyMessages.SignInInvalid());
}
