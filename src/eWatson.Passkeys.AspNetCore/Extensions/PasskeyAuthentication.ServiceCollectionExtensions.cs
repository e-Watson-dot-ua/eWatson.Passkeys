using System.Security.Claims;
using eWatson.Passkeys.AspNetCore.Resources;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace eWatson.Passkeys.AspNetCore.Extensions;

/// <summary>
/// Extension methods for authenticating requests with the passkey access token.
/// </summary>
public static class PasskeyAuthenticationServiceCollectionExtensions
{
    /// <summary>
    /// Authenticates requests by the access token in the cookie (JwtBearer, the default scheme). Every
    /// request also asks <see cref="IPasskeySessions"/> whether the token's session is still open.
    /// </summary>
    /// <remarks>
    /// Call <c>AddPasskeyToken</c> first. The application registers <see cref="IPasskeySessions"/>.
    /// The token is read only from the cookie, never from the <c>Authorization</c> header.
    /// </remarks>
    /// <param name="services">The service collection.</param>
    /// <returns>The same <see cref="IServiceCollection"/> instance for chaining.</returns>
    /// <exception cref="InvalidOperationException">Thrown when <c>AddPasskeyToken</c> was not called.</exception>
    public static IServiceCollection AddPasskeyAuthentication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        if (!services.Any(d => d.ServiceType == typeof(PasskeyTokenOptions)))
        {
            throw new InvalidOperationException(PasskeyTokenMessages.TokenNotRegistered());
        }

        services.TryAddSingleton<PasskeySessionCheck>();
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<PasskeyTokenOptions, PasskeyTokenCookie>(Configure);
        return services;
    }

    // Checked: signature (HS256 only), issuer, audience, lifetime. ClockSkew 0: the same server
    // issues and checks, one clock; the default would add 5 minutes.
    // MapInboundClaims off: "sub" stays "sub". RoleClaimType: what RequireRole reads.
    // No cookie: NoResult at once, otherwise JwtBearer would read the Authorization header.
    private static void Configure(JwtBearerOptions jwt, PasskeyTokenOptions token, PasskeyTokenCookie cookie)
    {
        jwt.MapInboundClaims = false;
        jwt.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = token.Issuer,
            ValidAudience = token.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(token.SigningKey),
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            ClockSkew = TimeSpan.Zero,
            NameClaimType = JwtRegisteredClaimNames.Sub,
            RoleClaimType = ClaimTypes.Role,
        };
        jwt.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var value = cookie.Read(context.Request);
                if (value is null)
                {
                    context.NoResult();
                }
                else
                {
                    context.Token = value;
                }

                return Task.CompletedTask;
            },
            OnTokenValidated = CheckSessionOpen,
        };
    }

    // After the signature: the session must still be open. Not open: Fail, 401 as for a bad token.
    // Claims the issuer never writes are removed first, then the application's are added.
    private static async Task CheckSessionOpen(TokenValidatedContext context)
    {
        var check = context.HttpContext.RequestServices.GetRequiredService<PasskeySessionCheck>();
        var claims = await check.FindActiveAsync(context.Principal, context.HttpContext.RequestAborted);

        if (claims is null || context.Principal?.Identity is not ClaimsIdentity identity)
        {
            context.Fail(PasskeyTokenMessages.SessionNotOpen());
            return;
        }

        foreach (var foreign in identity.Claims.Where(c => !PasskeySessionCheck.OwnClaims.Contains(c.Type)).ToList())
        {
            identity.RemoveClaim(foreign);
        }

        identity.AddClaims(claims);
    }
}
