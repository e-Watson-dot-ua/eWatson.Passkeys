using eWatson.Passkeys.AspNetCore.Resources;
using eWatson.Primitives.Guards;

namespace eWatson.Passkeys.AspNetCore;

/// <summary>
/// Settings of the rate limit for passkey requests: a token bucket per client address.
/// The defaults allow 10 requests at once, then 10 a minute.
/// </summary>
public sealed class PasskeyRateLimitOptions
{
    /// <summary>Gets or sets how many requests one address may make at once. Default 10.</summary>
    public int TokenLimit { get; set; } = 10;

    /// <summary>
    /// Gets or sets how many requests come back every <see cref="ReplenishmentPeriod"/>. Default 1.
    /// </summary>
    public int TokensPerPeriod { get; set; } = 1;

    /// <summary>Gets or sets how often requests come back. Default 6 seconds.</summary>
    public TimeSpan ReplenishmentPeriod { get; set; } = TimeSpan.FromSeconds(6);

    internal void Validate()
    {
        Guard.Against.True(TokenLimit < 1, PasskeyRateLimitMessages.TokenLimitInvalid(TokenLimit));
        Guard.Against.True(TokensPerPeriod < 1, PasskeyRateLimitMessages.TokensPerPeriodInvalid(TokensPerPeriod));
        Guard.Against.True(ReplenishmentPeriod <= TimeSpan.Zero,
            PasskeyRateLimitMessages.ReplenishmentPeriodInvalid(ReplenishmentPeriod));
    }
}
