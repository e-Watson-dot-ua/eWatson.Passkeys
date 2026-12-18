using eWatson.Passkeys.AspNetCore.Resources;
using eWatson.Primitives.Guards;

namespace eWatson.Passkeys.AspNetCore;

/// <summary>
/// Settings of the access token issued after a sign-in and of the cookie that carries it.
/// </summary>
public sealed class PasskeyTokenOptions
{
    /// <summary>The shortest signing key accepted, in bytes: 256 bits for HMAC-SHA256.</summary>
    public const int MinimumKeyBytes = 32;

    /// <summary>The cookie name prefix the browser accepts only with Secure, Path=/ and no Domain.</summary>
    public const string HostPrefix = "__Host-";

    /// <summary>
    /// Gets or sets the key the token is signed with (HMAC-SHA256), at least
    /// <see cref="MinimumKeyBytes"/> bytes. Keep it secret: anyone who has it can issue tokens.
    /// </summary>
    /// <remarks>Changing it signs everyone out.</remarks>
    public byte[] SigningKey { get; set; } = [];

    /// <summary>Gets or sets who issues the token. The same server checks it.</summary>
    public string Issuer { get; set; } = string.Empty;

    /// <summary>Gets or sets whom the token is for.</summary>
    public string Audience { get; set; } = string.Empty;

    /// <summary>Gets or sets how long a token and its cookie work. No refresh: then sign in again.</summary>
    public TimeSpan Lifetime { get; set; } = TimeSpan.FromHours(12);

    /// <summary>
    /// Gets or sets the name of the cookie that carries the token. Starts with
    /// <see cref="HostPrefix"/>, so no subdomain can set it.
    /// </summary>
    public string CookieName { get; set; } = "__Host-passkeys-token";

    // The key itself never goes into a message: only the length it needs.
    internal void Validate()
    {
        Guard.Against.True(SigningKey is null || SigningKey.Length < MinimumKeyBytes,
            PasskeyTokenMessages.SigningKeyTooShort(MinimumKeyBytes * 8));
        Guard.Against.True(string.IsNullOrWhiteSpace(Issuer), PasskeyTokenMessages.IssuerMissing());
        Guard.Against.True(string.IsNullOrWhiteSpace(Audience), PasskeyTokenMessages.AudienceMissing());
        Guard.Against.True(Lifetime <= TimeSpan.Zero, PasskeyTokenMessages.LifetimeInvalid(Lifetime));
        Guard.Against.False(IsHostCookieName(CookieName), PasskeyTokenMessages.CookieNameInvalid(CookieName));
    }

    // Cookie name: a token (RFC 6265, RFC 9110): visible ASCII without separators.
    private static bool IsHostCookieName(string? value)
        => value is not null
        && value.Length > HostPrefix.Length
        && value.StartsWith(HostPrefix, StringComparison.Ordinal)
        && value.All(c => c is > ' ' and < '\u007f' && !"()<>@,;:\\\"/[]?={}".Contains(c));
}
