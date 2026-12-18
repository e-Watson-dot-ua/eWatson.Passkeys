using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace eWatson.Passkeys.AspNetCore;

/// <summary>
/// Issues the access token after a verified sign-in: HMAC-SHA256 with the key of
/// <see cref="PasskeyTokenOptions"/>.
/// </summary>
/// <remarks>
/// The token names the user, the passkey and the session, nothing more: roles and names are read per
/// request, so a change applies at once.
/// </remarks>
public sealed class PasskeyTokenIssuer
{
    private readonly PasskeyTokenOptions _options;
    private readonly TimeProvider _clock;
    private readonly SigningCredentials _credentials;
    private readonly JsonWebTokenHandler _handler = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="PasskeyTokenIssuer"/> class.
    /// </summary>
    /// <param name="options">The token settings, checked at start-up.</param>
    /// <param name="clock">The clock the token times come from.</param>
    public PasskeyTokenIssuer(PasskeyTokenOptions options, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(clock);

        _options = options;
        _clock = clock;
        _credentials = new SigningCredentials(
            new SymmetricSecurityKey(options.SigningKey), SecurityAlgorithms.HmacSha256);
    }

    /// <summary>
    /// Issues a token for the session, valid for <see cref="PasskeyTokenOptions.Lifetime"/>.
    /// </summary>
    /// <param name="session">The session the sign-in opened.</param>
    /// <returns>The signed token and its expiry.</returns>
    public PasskeyAccessToken Issue(PasskeySession session)
    {
        ArgumentNullException.ThrowIfNull(session);

        // Whole seconds, as the token keeps them: ExpiresAt equals the token's exp exactly.
        var now = DateTimeOffset.FromUnixTimeSeconds(_clock.GetUtcNow().ToUnixTimeSeconds());
        var expiresAt = now + _options.Lifetime;

        var token = _handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = _options.Issuer,
            Audience = _options.Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            Claims = new Dictionary<string, object>
            {
                [JwtRegisteredClaimNames.Sub] = session.UserId.ToString(),
                [PasskeyTokenClaims.Passkey] = session.PasskeyId.ToString(),
                [JwtRegisteredClaimNames.Jti] = session.SessionId.ToString(),
            },
            SigningCredentials = _credentials,
        });

        return new PasskeyAccessToken(token, expiresAt);
    }
}
