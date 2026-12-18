namespace eWatson.Passkeys.AspNetCore;

/// <summary>
/// A session opened by a sign-in: what an access token stands for.
/// </summary>
/// <param name="SessionId">Id of the session in the application; ending it ends the token.</param>
/// <param name="UserId">Id of the user who signed in.</param>
/// <param name="PasskeyId">Id of the passkey used to sign in.</param>
public sealed record PasskeySession(Guid SessionId, Guid UserId, Guid PasskeyId);
