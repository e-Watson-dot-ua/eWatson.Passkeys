using System.Globalization;
using System.Security.Claims;
using eWatson.Passkeys.AspNetCore.Extensions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Shouldly;

namespace eWatson.Passkeys.AspNetCore.Tests;

public sealed class PasskeySessionCheckTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 10, 0, 0, TimeSpan.Zero);
    private static readonly PasskeySession Session = new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

    [Fact]
    public async Task IsStillOpen_TokenWorksAndSessionOpen_True()
    {
        var sessions = new FakeSessions(open: true);

        var open = await Check(sessions).IsStillOpenAsync(User(expiresAt: Now.AddMinutes(1)), CancellationToken.None);

        open.ShouldBeTrue();
        sessions.Asked.ShouldBe([Session]);
    }

    // Signed out (or passkey revoked) while the stream was open.
    [Fact]
    public async Task IsStillOpen_SessionClosedSinceTheStart_False()
    {
        var open = await Check(new FakeSessions(open: false))
            .IsStillOpenAsync(User(expiresAt: Now.AddMinutes(1)), CancellationToken.None);

        open.ShouldBeFalse();
    }

    // exp is the first second the token no longer works.
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task IsStillOpen_TokenExpired_FalseWithoutAskingTheApplication(int seconds)
    {
        var sessions = new FakeSessions(open: true);

        var open = await Check(sessions).IsStillOpenAsync(User(expiresAt: Now.AddSeconds(seconds)), CancellationToken.None);

        open.ShouldBeFalse();
        sessions.Asked.ShouldBeEmpty();
    }

    [Fact]
    public async Task IsStillOpen_NoExpiry_False()
    {
        var open = await Check(new FakeSessions(open: true)).IsStillOpenAsync(User(expiresAt: null), CancellationToken.None);

        open.ShouldBeFalse();
    }

    [Theory]
    [InlineData(JwtRegisteredClaimNames.Sub)]
    [InlineData(JwtRegisteredClaimNames.Jti)]
    [InlineData(PasskeyTokenClaims.Passkey)]
    public async Task IsStillOpen_IdMissing_FalseWithoutAskingTheApplication(string missing)
    {
        var sessions = new FakeSessions(open: true);
        var user = User(expiresAt: Now.AddMinutes(1), without: missing);

        var open = await Check(sessions).IsStillOpenAsync(user, CancellationToken.None);

        open.ShouldBeFalse();
        sessions.Asked.ShouldBeEmpty();
    }

    // The user as the authentication leaves it: the token's claims.
    private static ClaimsPrincipal User(DateTimeOffset? expiresAt, string? without = null)
    {
        List<Claim> claims =
        [
            new(JwtRegisteredClaimNames.Sub, Session.UserId.ToString()),
            new(PasskeyTokenClaims.Passkey, Session.PasskeyId.ToString()),
            new(JwtRegisteredClaimNames.Jti, Session.SessionId.ToString()),
        ];
        if (expiresAt is { } exp)
        {
            claims.Add(new(JwtRegisteredClaimNames.Exp,
                exp.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture)));
        }

        return new ClaimsPrincipal(new ClaimsIdentity(claims.Where(c => c.Type != without), "test"));
    }

    private static PasskeySessionCheck Check(FakeSessions sessions)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(new FixedClock(Now));
        services.AddPasskeyToken(o =>
        {
            o.SigningKey = [.. Enumerable.Range(1, 32).Select(i => (byte)i)];
            o.Issuer = "example";
            o.Audience = "example";
        });
        services.AddPasskeyAuthentication();
        services.AddScoped<IPasskeySessions>(_ => sessions);
        return services.BuildServiceProvider().GetRequiredService<PasskeySessionCheck>();
    }

    private sealed class FakeSessions(bool open) : IPasskeySessions
    {
        public List<PasskeySession> Asked { get; } = [];

        public Task<IReadOnlyList<Claim>?> FindActiveAsync(PasskeySession session, CancellationToken cancellationToken)
        {
            Asked.Add(session);
            return Task.FromResult<IReadOnlyList<Claim>?>(open ? [] : null);
        }
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
