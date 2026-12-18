namespace eWatson.Passkeys.AspNetCore;

/// <summary>
/// The rate limit policy for passkey registration and sign-in requests.
/// </summary>
/// <remarks>
/// Register it with <c>AddPasskeyRateLimit</c>, turn the middleware on with <c>UseRateLimiter</c> and
/// put it on endpoints with <c>RequireRateLimiting(PasskeyRateLimit.Policy)</c>.
/// </remarks>
public static class PasskeyRateLimit
{
    /// <summary>The name of the policy.</summary>
    public const string Policy = "passkeys";
}
