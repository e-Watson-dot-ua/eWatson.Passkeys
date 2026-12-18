using eWatson.Passkeys.AspNetCore.Extensions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Shouldly;

namespace eWatson.Passkeys.AspNetCore.Tests;

public sealed class PasskeyTokenIssuerTests
{
    private static readonly byte[] Key = [.. Enumerable.Range(1, 32).Select(i => (byte)i)];

    // Milliseconds on the clock: the token keeps whole seconds only.
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 10, 0, 0, 750, TimeSpan.Zero);

    private static readonly PasskeySession Session = new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

    [Fact]
    public void Issue_NamesUserPasskeyAndSession()
    {
        var token = new JsonWebToken(Issuer().Issue(Session).Value);

        token.Subject.ShouldBe(Session.UserId.ToString());
        token.GetClaim(PasskeyTokenClaims.Passkey).Value.ShouldBe(Session.PasskeyId.ToString());
        token.Id.ShouldBe(Session.SessionId.ToString());
        token.Alg.ShouldBe(SecurityAlgorithms.HmacSha256);
    }

    // No role, no name: the application reads them per request.
    [Fact]
    public void Issue_CarriesNoOtherClaims()
    {
        var token = new JsonWebToken(Issuer().Issue(Session).Value);

        token.Claims.Select(c => c.Type).Order()
            .ShouldBe(["aud", "exp", "iat", "iss", "jti", "nbf", "passkey", "sub"]);
    }

    [Fact]
    public void Issue_TimesInWholeSecondsAndExpiryMatchesTheToken()
    {
        var issued = Issuer(o => o.Lifetime = TimeSpan.FromHours(8)).Issue(Session);
        var token = new JsonWebToken(issued.Value);

        var second = DateTimeOffset.FromUnixTimeSeconds(Now.ToUnixTimeSeconds());
        token.IssuedAt.ShouldBe(second.UtcDateTime);
        token.ValidFrom.ShouldBe(second.UtcDateTime);
        token.ValidTo.ShouldBe(second.AddHours(8).UtcDateTime);
        issued.ExpiresAt.ShouldBe(second.AddHours(8));
    }

    [Fact]
    public async Task Issue_TokenPassesCheckWithTheSameKeyIssuerAndAudience()
    {
        var token = Issuer(o =>
        {
            o.Issuer = "issuer.example";
            o.Audience = "audience.example";
        }).Issue(Session).Value;

        var result = await Validate(token, Key, "issuer.example", "audience.example");

        result.IsValid.ShouldBeTrue();
    }

    [Fact]
    public async Task Issue_TokenFailsCheckWithAnotherKey()
    {
        var token = Issuer().Issue(Session).Value;
        byte[] other = [.. Key.Select(b => (byte)(b + 1))];

        var result = await Validate(token, other, "example", "example");

        result.IsValid.ShouldBeFalse();
        result.Exception.ShouldBeOfType<SecurityTokenSignatureKeyNotFoundException>();
    }

    [Fact]
    public void AccessToken_ToStringHidesTheToken()
    {
        var issued = Issuer().Issue(Session);

        issued.ToString().ShouldNotContain(issued.Value);
    }

    // The clock as the test sets it; lifetime checked against it.
    private static Task<TokenValidationResult> Validate(string token, byte[] key, string issuer, string audience)
        => new JsonWebTokenHandler().ValidateTokenAsync(token, new TokenValidationParameters
        {
            ValidIssuer = issuer,
            ValidAudience = audience,
            IssuerSigningKey = new SymmetricSecurityKey(key),
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            LifetimeValidator = (notBefore, expires, _, _) => notBefore <= Now.UtcDateTime && Now.UtcDateTime < expires,
        });

    private static PasskeyTokenIssuer Issuer(Action<PasskeyTokenOptions>? change = null)
    {
        var services = new ServiceCollection();
        services.AddSingleton<TimeProvider>(new FixedClock(Now));
        services.AddPasskeyToken(o =>
        {
            o.SigningKey = Key;
            o.Issuer = "example";
            o.Audience = "example";
            change?.Invoke(o);
        });

        // The issuer is a singleton: it outlives this provider only in the test.
        return services.BuildServiceProvider().GetRequiredService<PasskeyTokenIssuer>();
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
