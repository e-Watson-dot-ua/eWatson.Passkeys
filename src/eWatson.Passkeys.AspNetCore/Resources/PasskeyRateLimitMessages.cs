using System.Globalization;

namespace eWatson.Passkeys.AspNetCore.Resources;

/// <summary>
/// Contains messages of the rate limit settings.
/// </summary>
internal static class PasskeyRateLimitMessages
{
    private static readonly System.Resources.ResourceManager Rm = new(typeof(PasskeyRateLimitMessages));

    public static string TokenLimitInvalid(int value)
        => Format("TokenLimitInvalid", value);

    public static string TokensPerPeriodInvalid(int value)
        => Format("TokensPerPeriodInvalid", value);

    public static string ReplenishmentPeriodInvalid(TimeSpan value)
        => Format("ReplenishmentPeriodInvalid", value);

    private static string Format(string key, params object?[] args)
        => string.Format(CultureInfo.InvariantCulture,
            Rm.GetString(key, CultureInfo.InvariantCulture)!, args);
}
