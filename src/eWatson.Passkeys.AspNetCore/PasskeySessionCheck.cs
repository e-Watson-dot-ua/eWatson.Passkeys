using System.Globalization;
using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;

namespace eWatson.Passkeys.AspNetCore;

/// <summary>
/// Asks <see cref="IPasskeySessions"/> whether the session a token names is still open. The
/// authentication does it on every request; a long request (an event stream) asks again with
/// <see cref="IsStillOpenAsync"/>.
/// </summary>
public sealed class PasskeySessionCheck
{
    // Claims PasskeyTokenIssuer writes. Any other claim in a valid token was written by someone who
    // has the key: never trusted, removed before the application's claims are added.
    internal static readonly string[] OwnClaims =
    [
        JwtRegisteredClaimNames.Sub, PasskeyTokenClaims.Passkey, JwtRegisteredClaimNames.Jti,
        JwtRegisteredClaimNames.Iss, JwtRegisteredClaimNames.Aud, JwtRegisteredClaimNames.Iat,
        JwtRegisteredClaimNames.Nbf, JwtRegisteredClaimNames.Exp,
    ];

    private readonly IServiceScopeFactory _scopes;
    private readonly TimeProvider _clock;

    /// <summary>
    /// Initializes a new instance of the <see cref="PasskeySessionCheck"/> class.
    /// </summary>
    /// <param name="scopes">Gives each check a scope of its own.</param>
    /// <param name="clock">The clock the token's expiry is compared with.</param>
    public PasskeySessionCheck(IServiceScopeFactory scopes, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(scopes);
        ArgumentNullException.ThrowIfNull(clock);

        _scopes = scopes;
        _clock = clock;
    }

    /// <summary>
    /// Checks again, later than the request's start, that the user's token has not expired and its
    /// session is still open. For a request that stays open long, such as an event stream.
    /// </summary>
    /// <param name="user">The user the authentication made from the token.</param>
    /// <param name="cancellationToken">The request's cancellation token.</param>
    /// <returns><see langword="true"/> while the token works and the session is open.</returns>
    public async Task<bool> IsStillOpenAsync(ClaimsPrincipal user, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);

        // The authentication checked the lifetime only at the start: checked again, before the session.
        return long.TryParse(user.FindFirstValue(JwtRegisteredClaimNames.Exp), NumberStyles.None,
                CultureInfo.InvariantCulture, out var expiresAt)
            && _clock.GetUtcNow().ToUnixTimeSeconds() < expiresAt
            && await FindActiveAsync(user, cancellationToken) is not null;
    }

    // Null: not our token shape (an id missing or not a Guid), or the session is not open.
    // Own scope per check: see IPasskeySessions.
    internal async Task<IReadOnlyList<Claim>?> FindActiveAsync(ClaimsPrincipal? user, CancellationToken ct)
    {
        var session = SessionOf(user);
        if (session is null)
        {
            return null;
        }

        await using var scope = _scopes.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IPasskeySessions>().FindActiveAsync(session, ct);
    }

    // The session the token names; null when not our token shape. Also used by the sign-out.
    internal static PasskeySession? SessionOf(ClaimsPrincipal? user)
        => Guid.TryParse(user?.FindFirstValue(JwtRegisteredClaimNames.Jti), out var sessionId)
            && Guid.TryParse(user.FindFirstValue(JwtRegisteredClaimNames.Sub), out var userId)
            && Guid.TryParse(user.FindFirstValue(PasskeyTokenClaims.Passkey), out var passkeyId)
            ? new PasskeySession(sessionId, userId, passkeyId)
            : null;
}
