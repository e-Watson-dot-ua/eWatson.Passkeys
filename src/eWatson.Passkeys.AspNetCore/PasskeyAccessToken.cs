namespace eWatson.Passkeys.AspNetCore;

/// <summary>
/// A signed access token and when it expires.
/// </summary>
/// <param name="Value">The token itself. Secret: never log it.</param>
/// <param name="ExpiresAt">Expiry in whole seconds, exactly as in the token.</param>
public sealed record PasskeyAccessToken(string Value, DateTimeOffset ExpiresAt)
{
    /// <summary>Never shows the token, so one that reaches a log stays secret.</summary>
    public override string ToString() => $"PasskeyAccessToken(hidden, expires {ExpiresAt:O})";
}
