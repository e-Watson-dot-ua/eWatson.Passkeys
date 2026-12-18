using System.Globalization;

namespace eWatson.Passkeys.AspNetCore.Resources;

/// <summary>
/// Contains messages of the token settings.
/// </summary>
internal static class PasskeyTokenMessages
{
    private static readonly System.Resources.ResourceManager Rm = new(typeof(PasskeyTokenMessages));

    public static string SigningKeyTooShort(int minimumBits)
        => Format("SigningKeyTooShort", minimumBits);

    public static string IssuerMissing()
        => Rm.GetString("IssuerMissing", CultureInfo.InvariantCulture)!;

    public static string AudienceMissing()
        => Rm.GetString("AudienceMissing", CultureInfo.InvariantCulture)!;

    public static string LifetimeInvalid(TimeSpan value)
        => Format("LifetimeInvalid", value);

    public static string CookieNameInvalid(string? value)
        => Format("CookieNameInvalid", value);

    public static string TokenNotRegistered()
        => Rm.GetString("TokenNotRegistered", CultureInfo.InvariantCulture)!;

    public static string SessionNotOpen()
        => Rm.GetString("SessionNotOpen", CultureInfo.InvariantCulture)!;

    private static string Format(string key, params object?[] args)
        => string.Format(CultureInfo.InvariantCulture,
            Rm.GetString(key, CultureInfo.InvariantCulture)!, args);
}
