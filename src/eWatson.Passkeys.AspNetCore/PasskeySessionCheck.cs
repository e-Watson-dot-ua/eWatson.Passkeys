using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;

namespace eWatson.Passkeys.AspNetCore;

/// <summary>
/// Asks <see cref="IPasskeySessions"/> whether the session a token names is still open.
/// </summary>
internal sealed class PasskeySessionCheck(IServiceScopeFactory scopes)
{
    // Claims PasskeyTokenIssuer writes. Any other claim in a valid token was written by someone who
    // has the key: never trusted, removed before the application's claims are added.
    internal static readonly string[] OwnClaims =
    [
        JwtRegisteredClaimNames.Sub, PasskeyTokenClaims.Passkey, JwtRegisteredClaimNames.Jti,
        JwtRegisteredClaimNames.Iss, JwtRegisteredClaimNames.Aud, JwtRegisteredClaimNames.Iat,
        JwtRegisteredClaimNames.Nbf, JwtRegisteredClaimNames.Exp,
    ];

    // Null: not our token shape (an id missing or not a Guid), or the session is not open.
    // Own scope per check: see IPasskeySessions.
    public async Task<IReadOnlyList<Claim>?> FindActiveAsync(ClaimsPrincipal? user, CancellationToken ct)
    {
        var session = SessionOf(user);
        if (session is null)
        {
            return null;
        }

        await using var scope = scopes.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IPasskeySessions>().FindActiveAsync(session, ct);
    }

    private static PasskeySession? SessionOf(ClaimsPrincipal? user)
        => Guid.TryParse(user?.FindFirstValue(JwtRegisteredClaimNames.Jti), out var sessionId)
            && Guid.TryParse(user.FindFirstValue(JwtRegisteredClaimNames.Sub), out var userId)
            && Guid.TryParse(user.FindFirstValue(PasskeyTokenClaims.Passkey), out var passkeyId)
            ? new PasskeySession(sessionId, userId, passkeyId)
            : null;
}
