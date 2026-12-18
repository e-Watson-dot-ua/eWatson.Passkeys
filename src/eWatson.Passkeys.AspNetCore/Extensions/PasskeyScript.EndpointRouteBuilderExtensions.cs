using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace eWatson.Passkeys.AspNetCore.Extensions;

/// <summary>
/// Extension methods for serving the passkey browser script from an <see cref="IEndpointRouteBuilder"/>.
/// </summary>
public static class PasskeyScriptEndpointRouteBuilderExtensions
{
    /// <summary>
    /// Serves the browser script, an ES module for the endpoints of <c>MapPasskeyEndpoints</c>, at
    /// <paramref name="path"/> with <c>GET</c>: <c>import { signIn } from '/passkeys.js'</c>.
    /// </summary>
    /// <remarks>
    /// Open to anyone, like any static file, and not rate limited. The script comes from the package
    /// itself: nothing is loaded from elsewhere. Cached with an ETag: the browser asks again every
    /// time and gets 304 until the package changes.
    /// </remarks>
    /// <param name="endpoints">The endpoint route builder.</param>
    /// <param name="path">Where the page imports it from, such as <c>/passkeys.js</c>.</param>
    /// <returns>The endpoint, for more conventions the application wants on it.</returns>
    public static IEndpointConventionBuilder MapPasskeyScript(this IEndpointRouteBuilder endpoints, string path)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        return endpoints.MapGet(path, PasskeyScript.ServeAsync).AllowAnonymous();
    }
}
