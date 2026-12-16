namespace eWatson.Passkeys.Registration;

/// <summary>
/// Who registers a passkey.
/// </summary>
/// <param name="UserId">Id of the user in the application. Kept on the device, returned at sign-in.</param>
/// <param name="UserName">Name the device shows when the user chooses a passkey.</param>
public sealed record PasskeyRegistrationRequest(Guid UserId, string UserName)
{
    /// <summary>
    /// Gets the server name for this registration, for example in the user's language.
    /// Not set: <see cref="PasskeyOptions.ServerName"/>.
    /// </summary>
    public string? ServerName { get; init; }

    /// <summary>
    /// Gets an id of the application's own, such as that of a one-time registration code.
    /// Kept on the server and returned in <see cref="VerifiedRegistration.Reference"/>.
    /// </summary>
    public Guid? Reference { get; init; }
}
