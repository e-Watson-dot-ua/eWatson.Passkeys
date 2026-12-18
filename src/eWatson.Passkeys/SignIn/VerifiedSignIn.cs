namespace eWatson.Passkeys.SignIn;

/// <summary>
/// A sign-in that passed all checks.
/// </summary>
/// <param name="UserId">The owner of the passkey: the user who signed in.</param>
/// <param name="PasskeyId">The <see cref="StoredPasskey.Id"/> of the passkey used.</param>
/// <param name="SignCount">
/// The new signature counter. Zero: the device keeps none (synced passkeys), nothing to store. Otherwise the
/// application stores it only if it is above the stored one, in one statement: when it is not, the same answer
/// was used twice at once, and the sign-in is rejected.
/// </param>
public sealed record VerifiedSignIn(Guid UserId, Guid PasskeyId, uint SignCount);
