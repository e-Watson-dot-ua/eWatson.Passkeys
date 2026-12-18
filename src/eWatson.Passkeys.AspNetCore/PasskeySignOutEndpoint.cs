using System.Security.Claims;
using eWatson.Primitives.Results;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace eWatson.Passkeys.AspNetCore;

/// <summary>
/// Sign-out: ends the session of the token and removes its cookie. Signed-in users only; mapped by
/// <c>MapPasskeyEndpoints</c>.
/// </summary>
internal static class PasskeySignOutEndpoint
{
    // Session: from the token's claims, which the authentication has checked (still open).
    // No session in the user: not signed in with a passkey token, 401; the cookie stays.
    // Ended (application): cookie removed, 204. The same token gets 401 from then on.
    // Error from the application: ProblemDetails; the cookie stays, the session still works.

    public static async Task<Results<NoContent, ProblemHttpResult>> SignOutAsync(
        ClaimsPrincipal user,
        HttpResponse response,
        IPasskeyAccounts accounts,
        PasskeyTokenCookie cookie,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(response);
        ArgumentNullException.ThrowIfNull(accounts);
        ArgumentNullException.ThrowIfNull(cookie);

        var session = PasskeySessionCheck.SessionOf(user);
        if (session is null)
        {
            return PasskeyProblem.From(ResultError.Unauthorized());
        }

        var ended = await accounts.EndSessionAsync(session, ct);
        if (ended.IsFailure)
        {
            return PasskeyProblem.From(ended.ErrorDetails ?? ResultError.Internal());
        }

        cookie.Delete(response);
        return TypedResults.NoContent();
    }
}
