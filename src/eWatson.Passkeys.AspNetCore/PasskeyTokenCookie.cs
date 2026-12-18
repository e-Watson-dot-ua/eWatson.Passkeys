using Microsoft.AspNetCore.Http;

namespace eWatson.Passkeys.AspNetCore;

/// <summary>
/// The cookie that carries the access token: written after a sign-in, removed at sign-out, read by
/// the authentication. Its name: <see cref="PasskeyTokenOptions.CookieName"/>.
/// </summary>
public sealed class PasskeyTokenCookie
{
    // __Host- name (checked at start-up): the browser takes it only with Secure, Path=/ and no Domain,
    // so no subdomain can set it.
    // HttpOnly: page scripts never see the token, an injected script cannot steal it.
    // SameSite=Strict: not sent with requests other sites start (CSRF).
    // Secure on http://localhost: browsers count localhost as secure, development works.
    // Expires: with the token; the browser drops the cookie once the token is useless anyway.
    // Delete: the same name and attributes, otherwise the browser keeps the cookie.

    private readonly string _name;

    /// <summary>
    /// Initializes a new instance of the <see cref="PasskeyTokenCookie"/> class.
    /// </summary>
    /// <param name="options">The token settings, checked at start-up.</param>
    public PasskeyTokenCookie(PasskeyTokenOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _name = options.CookieName;
    }

    /// <summary>
    /// Writes the token into the response as the cookie, expiring with the token.
    /// </summary>
    /// <param name="response">The response of the sign-in request.</param>
    /// <param name="token">The token just issued.</param>
    public void Append(HttpResponse response, PasskeyAccessToken token)
    {
        ArgumentNullException.ThrowIfNull(response);
        ArgumentNullException.ThrowIfNull(token);

        response.Cookies.Append(_name, token.Value, Options(token.ExpiresAt));
    }

    /// <summary>
    /// Tells the browser to remove the cookie.
    /// </summary>
    /// <param name="response">The response of the sign-out request.</param>
    public void Delete(HttpResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);

        response.Cookies.Delete(_name, Options(expires: null));
    }

    /// <summary>
    /// Reads the token from the request's cookie.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <returns>
    /// The token as sent, not checked; <see langword="null"/> without the cookie or with an empty one.
    /// </returns>
    public string? Read(HttpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var value = request.Cookies[_name];
        return string.IsNullOrEmpty(value) ? null : value;
    }

    private static CookieOptions Options(DateTimeOffset? expires) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = "/",
        Expires = expires,
        IsEssential = true,
    };
}
