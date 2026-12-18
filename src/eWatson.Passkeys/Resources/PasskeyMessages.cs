using System.Globalization;

namespace eWatson.Passkeys.Resources;

/// <summary>
/// Contains messages of the passkey package.
/// </summary>
internal static class PasskeyMessages
{
    private static readonly System.Resources.ResourceManager Rm = new(typeof(PasskeyMessages));

    public static string ServerDomainInvalid(string? value)
        => Format("ServerDomainInvalid", value);

    public static string ServerNameMissing()
        => Rm.GetString("ServerNameMissing", CultureInfo.InvariantCulture)!;

    public static string OriginsMissing()
        => Rm.GetString("OriginsMissing", CultureInfo.InvariantCulture)!;

    public static string OriginInvalid(string? value)
        => Format("OriginInvalid", value);

    public static string OriginOutsideDomain(string origin, string domain)
        => Format("OriginOutsideDomain", origin, domain);

    public static string RegistrationExpired()
        => Rm.GetString("RegistrationExpired", CultureInfo.InvariantCulture)!;

    public static string RegistrationInvalid()
        => Rm.GetString("RegistrationInvalid", CultureInfo.InvariantCulture)!;

    public static string SignInExpired()
        => Rm.GetString("SignInExpired", CultureInfo.InvariantCulture)!;

    public static string SignInInvalid()
        => Rm.GetString("SignInInvalid", CultureInfo.InvariantCulture)!;

    private static string Format(string key, params object?[] args)
        => string.Format(CultureInfo.InvariantCulture,
            Rm.GetString(key, CultureInfo.InvariantCulture)!, args);
}
