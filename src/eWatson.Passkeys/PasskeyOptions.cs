using System.Text;
using eWatson.Passkeys.Resources;
using eWatson.Primitives.Guards;

namespace eWatson.Passkeys;

/// <summary>
/// Settings of the server that passkeys are registered for.
/// </summary>
public sealed class PasskeyOptions
{
    /// <summary>
    /// Gets or sets the domain passkeys are bound to, without scheme and port:
    /// <c>example.com</c>, or <c>localhost</c> in development.
    /// </summary>
    /// <remarks>Changing it makes all registered passkeys unusable.</remarks>
    public string ServerDomain { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the name the browser may show while a passkey is registered.
    /// One registration can have its own: <see cref="Registration.PasskeyRegistrationRequest.ServerName"/>.
    /// </summary>
    public string ServerName { get; set; } = string.Empty;

    /// <summary>
    /// Gets the addresses the browser may call from, exactly as the browser sends them:
    /// <c>https://example.com</c>, <c>http://localhost:4200</c>.
    /// </summary>
    /// <remarks>
    /// The host is <see cref="ServerDomain"/> or its subdomain. Plain http only for localhost.
    /// </remarks>
    public IList<string> Origins { get; } = [];

    internal void Validate()
    {
        Guard.Against.False(IsDomain(ServerDomain), PasskeyMessages.ServerDomainInvalid(ServerDomain));
        Guard.Against.True(string.IsNullOrWhiteSpace(ServerName), PasskeyMessages.ServerNameMissing());
        Guard.Against.True(Origins.Count == 0, PasskeyMessages.OriginsMissing());

        foreach (var origin in Origins)
        {
            Guard.Against.False(IsOrigin(origin, out var host), PasskeyMessages.OriginInvalid(origin));
            Guard.Against.False(BelongsTo(host, ServerDomain),
                PasskeyMessages.OriginOutsideDomain(origin, ServerDomain));
        }
    }

    // Lowercase ASCII, as browsers send it (an international name: its xn-- form).
    // An IP address is not a domain for WebAuthn.
    private static bool IsDomain(string? value)
        => value is not null
        && Ascii.IsValid(value)
        && !value.Any(char.IsAsciiLetterUpper)
        && Uri.CheckHostName(value) == UriHostNameType.Dns;

    // Browsers send scheme, host and a port other than the default one; nothing after it.
    // Any other spelling would never match, so it is an error here, not at the first sign-in.
    private static bool IsOrigin(string? value, out string host)
    {
        host = string.Empty;
        if (value is null
            || !Ascii.IsValid(value)
            || !Uri.TryCreate(value, UriKind.Absolute, out var uri)
            || uri.GetLeftPart(UriPartial.Authority) != value)
        {
            return false;
        }

        host = uri.Host;
        return uri.Scheme == Uri.UriSchemeHttps
            || (uri.Scheme == Uri.UriSchemeHttp && BelongsTo(host, "localhost"));
    }

    private static bool BelongsTo(string host, string domain)
        => host == domain || host.EndsWith("." + domain, StringComparison.Ordinal);
}
