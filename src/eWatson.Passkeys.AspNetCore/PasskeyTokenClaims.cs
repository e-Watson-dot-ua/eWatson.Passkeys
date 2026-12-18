namespace eWatson.Passkeys.AspNetCore;

/// <summary>
/// Claims of the access token besides the registered ones: <c>sub</c> is the user, <c>jti</c> the session.
/// </summary>
public static class PasskeyTokenClaims
{
    /// <summary>The id of the passkey used to sign in.</summary>
    public const string Passkey = "passkey";
}
