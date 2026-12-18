using eWatson.Passkeys.AspNetCore.Extensions;
using eWatson.Passkeys.Extensions;
using eWatson.Passkeys.Registration;
using eWatson.Passkeys.SignIn;
using eWatson.Primitives.Results;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace eWatson.Passkeys.AspNetCore.Tests;

public sealed class PasskeyEndpointsTests
{
    // Endpoints built by ASP.NET Core itself: every parameter must bind (body, service, request).
    // The handlers' behaviour: their own tests.

    private static readonly string[] Anonymous =
    [
        "/auth/passkeys/registration/options",
        "/auth/passkeys/registration",
        "/auth/passkeys/sign-in/options",
        "/auth/passkeys/sign-in",
    ];

    [Fact]
    public async Task Map_FivePostEndpointsUnderThePrefix()
    {
        await using var app = App();

        var endpoints = Endpoints(app);

        endpoints.Select(e => e.RoutePattern.RawText).ShouldBe([.. Anonymous, "/auth/passkeys/sign-out"], ignoreOrder: true);
        endpoints.ShouldAllBe(e => e.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods.Single() == "POST");
    }

    [Fact]
    public async Task Map_RegistrationAndSignIn_Anonymous()
    {
        await using var app = App();

        var endpoints = Endpoints(app).Where(e => Anonymous.Contains(e.RoutePattern.RawText)).ToList();

        endpoints.Count.ShouldBe(4);
        endpoints.ShouldAllBe(e => e.Metadata.GetMetadata<IAllowAnonymous>() != null);
    }

    [Fact]
    public async Task Map_SignOut_SignedInOnly()
    {
        await using var app = App();

        var signOut = Endpoints(app).Single(e => e.RoutePattern.RawText == "/auth/passkeys/sign-out");

        signOut.Metadata.GetMetadata<IAllowAnonymous>().ShouldBeNull();
        signOut.Metadata.GetOrderedMetadata<IAuthorizeData>().ShouldNotBeEmpty();
    }

    [Fact]
    public async Task Map_All_RateLimited()
    {
        await using var app = App();

        Endpoints(app).ShouldAllBe(e =>
            e.Metadata.GetMetadata<EnableRateLimitingAttribute>()!.PolicyName == PasskeyRateLimit.Policy);
    }

    // Two of the answers come as JSON bodies; the registration options read their body themselves.
    [Fact]
    public async Task Map_Answers_TakeTheAnswerRequestAsJson()
    {
        await using var app = App();

        var answers = Endpoints(app)
            .Where(e => e.RoutePattern.RawText is "/auth/passkeys/registration" or "/auth/passkeys/sign-in");

        answers.ShouldAllBe(e => e.Metadata.GetMetadata<IAcceptsMetadata>()!.RequestType == typeof(PasskeyAnswerRequest));
    }

    private static WebApplication App()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Services.AddPasskeys(o =>
        {
            o.ServerDomain = "example.com";
            o.ServerName = "Example";
            o.Origins.Add("https://example.com");
        });
        builder.Services.AddPasskeyToken(o =>
        {
            o.SigningKey = [.. Enumerable.Range(1, 32).Select(i => (byte)i)];
            o.Issuer = "example";
            o.Audience = "example";
        });
        builder.Services.AddScoped<IPasskeyAccounts, NoAccounts>();
        var app = builder.Build();
        app.MapPasskeyEndpoints("/auth/passkeys");
        return app;
    }

    private static List<RouteEndpoint> Endpoints(WebApplication app) =>
        [.. ((IEndpointRouteBuilder)app).DataSources.SelectMany(d => d.Endpoints).OfType<RouteEndpoint>()];

    private sealed class NoAccounts : IPasskeyAccounts
    {
        public Task<Result<PasskeyRegistrationRequest>> FindRegistrantAsync(
            PasskeyRegistrant registrant, CancellationToken ct) => throw new NotSupportedException();

        public Task<Result> StoreAsync(VerifiedRegistration registration, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<Result<PasskeySession>> OpenSessionAsync(
            VerifiedSignIn signIn, PasskeyClient client, CancellationToken ct) => throw new NotSupportedException();

        public Task<Result> EndSessionAsync(PasskeySession session, CancellationToken ct) =>
            throw new NotSupportedException();
    }
}
