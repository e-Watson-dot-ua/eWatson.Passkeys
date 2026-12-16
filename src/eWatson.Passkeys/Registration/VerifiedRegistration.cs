namespace eWatson.Passkeys.Registration;

/// <summary>
/// A registration that passed all checks. Nothing is stored yet: the application does it.
/// </summary>
/// <param name="Passkey">The passkey to store.</param>
/// <param name="Reference">The id given in <see cref="PasskeyRegistrationRequest.Reference"/>.</param>
public sealed record VerifiedRegistration(Passkey Passkey, Guid? Reference);
