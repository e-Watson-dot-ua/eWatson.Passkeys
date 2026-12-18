using System.Security.Claims;
using eWatson.Passkeys.AspNetCore.Extensions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Shouldly;

namespace eWatson.Passkeys.AspNetCore.Tests;

public sealed class PasskeyAuthenticationTests
{
    private const string CookieName = "__Host-example-token";
    private static readonly byte[] Key = [.. Enumerable.Range(1, 32).Select(i => (byte)i)];
    private static readonly PasskeySession Session = new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

    [Fact]
    public async Task Authenticate_OpenSession_UserWithTheApplicationsClaims()
    {
        var sessions = new FakeSessions([new Claim(ClaimTypes.Role, "admin")]);
        using var provider = Services(sessions);

        var result = await Authenticate(provider, cookie: Issue(provider));

        result.Succeeded.ShouldBeTrue();
        var user = result.Principal!;
        user.FindFirstValue(JwtRegisteredClaimNames.Sub).ShouldBe(Session.UserId.ToString());
        user.Identity!.Name.ShouldBe(Session.UserId.ToString());
        user.IsInRole("admin").ShouldBeTrue();
    }

    [Fact]
    public async Task Authenticate_AsksForTheSessionTheTokenNames()
    {
        var sessions = new FakeSessions([]);
        using var provider = Services(sessions);

        await Authenticate(provider, cookie: Issue(provider));

        sessions.Asked.ShouldBe([Session]);
    }

    [Fact]
    public async Task Authenticate_ClosedSession_Fails()
    {
        using var provider = Services(new FakeSessions(claims: null));

        var result = await Authenticate(provider, cookie: Issue(provider));

        result.Succeeded.ShouldBeFalse();
        result.Failure.ShouldNotBeNull();
    }

    // One way in: the cookie. A token in the header is not even looked at.
    [Fact]
    public async Task Authenticate_TokenInAuthorizationHeaderOnly_NoResult()
    {
        var sessions = new FakeSessions([]);
        using var provider = Services(sessions);

        var result = await Authenticate(provider, cookie: null, header: $"Bearer {Issue(provider)}");

        result.None.ShouldBeTrue();
        sessions.Asked.ShouldBeEmpty();
    }

    [Fact]
    public async Task Authenticate_TokenOfAnotherKey_FailsWithoutAskingTheApplication()
    {
        var sessions = new FakeSessions([]);
        using var provider = Services(sessions);
        var options = Options(o => o.SigningKey = [.. Key.Select(b => (byte)(b + 1))]);

        var result = await Authenticate(provider, cookie: Issue(options, TimeProvider.System));

        result.Succeeded.ShouldBeFalse();
        sessions.Asked.ShouldBeEmpty();
    }

    [Fact]
    public async Task Authenticate_TokenOfAnotherIssuer_Fails()
    {
        using var provider = Services(new FakeSessions([]));

        var result = await Authenticate(provider, cookie: Issue(Options(o => o.Issuer = "other"), TimeProvider.System));

        result.Succeeded.ShouldBeFalse();
    }

    // Issued 13 hours ago with a 12-hour lifetime; no clock skew allowed.
    [Fact]
    public async Task Authenticate_ExpiredToken_Fails()
    {
        using var provider = Services(new FakeSessions([]));
        var past = new FixedClock(DateTimeOffset.UtcNow.AddHours(-13));

        var result = await Authenticate(provider, cookie: Issue(Options(), past));

        result.Succeeded.ShouldBeFalse();
    }

    // Signed with the real key (leaked): role and name in the token never reach the user.
    [Fact]
    public async Task Authenticate_ClaimsTheIssuerNeverWrites_AreRemoved()
    {
        using var provider = Services(new FakeSessions([new Claim(ClaimTypes.Role, "user")]));
        var now = DateTime.UtcNow;
        var forged = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = "example",
            Audience = "example",
            IssuedAt = now,
            NotBefore = now,
            Expires = now.AddHours(1),
            Claims = new Dictionary<string, object>
            {
                [JwtRegisteredClaimNames.Sub] = Session.UserId.ToString(),
                [PasskeyTokenClaims.Passkey] = Session.PasskeyId.ToString(),
                [JwtRegisteredClaimNames.Jti] = Session.SessionId.ToString(),
                [ClaimTypes.Role] = "admin",
                ["role"] = "admin",
                ["name"] = "Someone",
            },
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(Key), SecurityAlgorithms.HmacSha256),
        });

        var result = await Authenticate(provider, cookie: forged);

        result.Succeeded.ShouldBeTrue();
        var user = result.Principal!;
        user.IsInRole("admin").ShouldBeFalse();
        user.IsInRole("user").ShouldBeTrue();
        user.HasClaim(c => c.Type is "role" or "name").ShouldBeFalse();
    }

    [Fact]
    public void AddPasskeyAuthentication_WithoutToken_Throws()
        => Should.Throw<InvalidOperationException>(() => new ServiceCollection().AddPasskeyAuthentication())
            .Message.ShouldContain("AddPasskeyToken");

    private static async Task<AuthenticateResult> Authenticate(
        IServiceProvider provider, string? cookie, string? header = null)
    {
        await using var scope = provider.CreateAsyncScope();
        var http = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        if (cookie is not null)
        {
            http.Request.Headers.Cookie = $"{CookieName}={cookie}";
        }

        if (header is not null)
        {
            http.Request.Headers.Authorization = header;
        }

        return await http.AuthenticateAsync();
    }

    private static string Issue(IServiceProvider provider)
        => provider.GetRequiredService<PasskeyTokenIssuer>().Issue(Session).Value;

    private static string Issue(PasskeyTokenOptions options, TimeProvider clock)
        => new PasskeyTokenIssuer(options, clock).Issue(Session).Value;

    private static PasskeyTokenOptions Options(Action<PasskeyTokenOptions>? change = null)
    {
        var options = new PasskeyTokenOptions();
        Configure(options);
        change?.Invoke(options);
        return options;
    }

    private static void Configure(PasskeyTokenOptions o)
    {
        o.SigningKey = Key;
        o.Issuer = "example";
        o.Audience = "example";
        o.CookieName = CookieName;
    }

    private static ServiceProvider Services(FakeSessions sessions)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddPasskeyToken(Configure);
        services.AddPasskeyAuthentication();
        services.AddScoped<IPasskeySessions>(_ => sessions);
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
    }

    // Claims null: no open session. Records which sessions were asked for.
    private sealed class FakeSessions(IReadOnlyList<Claim>? claims) : IPasskeySessions
    {
        public List<PasskeySession> Asked { get; } = [];

        public Task<IReadOnlyList<Claim>?> FindActiveAsync(PasskeySession session, CancellationToken cancellationToken)
        {
            Asked.Add(session);
            return Task.FromResult(claims);
        }
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
