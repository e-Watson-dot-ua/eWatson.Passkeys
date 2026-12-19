using System.Globalization;

namespace eWatson.Passkeys.Resources;

/// <summary>
/// Contains the texts of <see cref="PasskeyErrors"/>: what the user reads, in English and Ukrainian.
/// </summary>
/// <remarks>
/// Read in the current UI culture on every call: the application sets it per request (for
/// example with request localization). Ukrainian for <c>uk</c> and <c>uk-UA</c>, English for any
/// other. The messages of settings stay in <see cref="PasskeyMessages"/>: a developer reads those.
/// </remarks>
internal static class PasskeyErrorMessages
{
    private static readonly System.Resources.ResourceManager Rm = new(typeof(PasskeyErrorMessages));

    public static string RegistrationExpired => Get(nameof(RegistrationExpired));

    public static string RegistrationInvalid => Get(nameof(RegistrationInvalid));

    public static string SignInExpired => Get(nameof(SignInExpired));

    public static string SignInInvalid => Get(nameof(SignInInvalid));

    // The user's language, on purpose: not the invariant culture of the settings messages.
    private static string Get(string key) => Rm.GetString(key, CultureInfo.CurrentUICulture)!;
}
