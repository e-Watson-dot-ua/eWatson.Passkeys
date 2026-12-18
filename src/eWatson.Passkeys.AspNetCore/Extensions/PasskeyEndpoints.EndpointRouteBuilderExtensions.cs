using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace eWatson.Passkeys.AspNetCore.Extensions;

/// <summary>
/// Extension methods for mapping the ready passkey endpoints in an <see cref="IEndpointRouteBuilder"/>.
/// </summary>
public static class PasskeyEndpointsEndpointRouteBuilderExtensions
{
    /// <summary>
    /// Maps registration, sign-in and sign-out under <paramref name="prefix"/>, all
    /// <c>POST</c>:
    /// <c>registration/options</c>, <c>registration</c>, <c>sign-in/options</c>, <c>sign-in</c>
    /// (anonymous) and <c>sign-out</c> (signed-in users only). All rate limited
    /// (<see cref="PasskeyRateLimit.Policy"/>).
    /// </summary>
    /// <remarks>
    /// Needs <c>AddPasskeys</c>, <c>AddPasskeyToken</c>, <c>AddPasskeyAuthentication</c>,
    /// <c>AddPasskeyRateLimit</c> and the application's <see cref="IPasskeyAccounts"/>; the middleware
    /// <c>UseAuthentication</c>, <c>UseAuthorization</c> and <c>UseRateLimiter</c>. Errors are
    /// ProblemDetails with a stable <c>code</c>.
    /// </remarks>
    /// <param name="endpoints">The endpoint route builder.</param>
    /// <param name="prefix">The path the endpoints share, such as <c>/auth/passkeys</c>.</param>
    /// <returns>The group, for more conventions the application wants on all of them.</returns>
    public static RouteGroupBuilder MapPasskeyEndpoints(this IEndpointRouteBuilder endpoints, string prefix)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        ArgumentNullException.ThrowIfNull(prefix);

        var group = endpoints.MapGroup(prefix).RequireRateLimiting(PasskeyRateLimit.Policy);
        group.MapPost("/registration/options", PasskeyRegistrationEndpoints.BeginAsync).AllowAnonymous();
        group.MapPost("/registration", PasskeyRegistrationEndpoints.CompleteAsync).AllowAnonymous();
        group.MapPost("/sign-in/options", PasskeySignInEndpoints.Begin).AllowAnonymous();
        group.MapPost("/sign-in", PasskeySignInEndpoints.CompleteAsync).AllowAnonymous();
        group.MapPost("/sign-out", PasskeySignOutEndpoint.SignOutAsync).RequireAuthorization();
        return group;
    }
}
