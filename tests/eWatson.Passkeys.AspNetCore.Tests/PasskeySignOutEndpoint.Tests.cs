using System.Security.Claims;
using eWatson.Passkeys.Registration;
using eWatson.Passkeys.SignIn;
using eWatson.Primitives.Results;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.IdentityModel.JsonWebTokens;
using Shouldly;

namespace eWatson.Passkeys.AspNetCore.Tests;

public sealed class PasskeySignOutEndpointTests
{
    private const string CookieName = "__Host-example-token";
    private static readonly PasskeySession Session = new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

    [Fact]
    public async Task SignOut_SignedIn_EndsTheTokensSessionAndRemovesTheCookie()
    {
        var accounts = new FakeAccounts();
        var http = new DefaultHttpContext();

        var result = await SignOut(User(Session), http, accounts);

        result.Result.ShouldBeOfType<NoContent>();
        accounts.Ended.ShouldBe([Session]);
        var setCookie = http.Response.Headers.SetCookie.ToString();
        setCookie.ShouldStartWith($"{CookieName}=;");
        setCookie.ShouldContain("expires=Thu, 01 Jan 1970", Case.Insensitive);
    }

    // Not a passkey token (no session id): nothing to end.
    [Fact]
    public async Task SignOut_NoSessionInTheUser_401AndNothingEnded()
    {
        var accounts = new FakeAccounts();
        var http = new DefaultHttpContext();

        var result = await SignOut(new ClaimsPrincipal(new ClaimsIdentity()), http, accounts);

        result.Result.ShouldBeOfType<ProblemHttpResult>().StatusCode.ShouldBe(StatusCodes.Status401Unauthorized);
        accounts.Ended.ShouldBeEmpty();
        http.Response.Headers.SetCookie.ToString().ShouldBeEmpty();
    }

    // Not ended: the cookie stays, it still works.
    [Fact]
    public async Task SignOut_ApplicationFails_ItsProblemAndTheCookieStays()
    {
        var error = new ResultError(ErrorKind.Conflict, "app.session.busy", "Busy");
        var http = new DefaultHttpContext();

        var result = await SignOut(User(Session), http, new FakeAccounts(error));

        var problem = result.Result.ShouldBeOfType<ProblemHttpResult>();
        problem.StatusCode.ShouldBe(StatusCodes.Status409Conflict);
        problem.ProblemDetails.Extensions[PasskeyProblem.CodeKey].ShouldBe("app.session.busy");
        http.Response.Headers.SetCookie.ToString().ShouldBeEmpty();
    }

    private static Task<Results<NoContent, ProblemHttpResult>> SignOut(
        ClaimsPrincipal user, HttpContext http, FakeAccounts accounts)
    {
        var options = new PasskeyTokenOptions
        {
            SigningKey = [.. Enumerable.Range(1, 32).Select(i => (byte)i)],
            Issuer = "example",
            Audience = "example",
            CookieName = CookieName,
        };
        return PasskeySignOutEndpoint.SignOutAsync(
            user, http.Response, accounts, new PasskeyTokenCookie(options), CancellationToken.None);
    }

    // As the authentication leaves it: the claims the issuer writes.
    private static ClaimsPrincipal User(PasskeySession session) => new(new ClaimsIdentity(
        [
            new Claim(JwtRegisteredClaimNames.Sub, session.UserId.ToString()),
            new Claim(PasskeyTokenClaims.Passkey, session.PasskeyId.ToString()),
            new Claim(JwtRegisteredClaimNames.Jti, session.SessionId.ToString()),
        ],
        authenticationType: "test"));

    private sealed class FakeAccounts(ResultError? error = null) : IPasskeyAccounts
    {
        public List<PasskeySession> Ended { get; } = [];

        public Task<Result> EndSessionAsync(PasskeySession session, CancellationToken ct)
        {
            if (error is not null)
            {
                return Task.FromResult(Result.Failure(error));
            }

            Ended.Add(session);
            return Task.FromResult(Result.Success());
        }

        public Task<Result<PasskeyRegistrationRequest>> FindRegistrantAsync(
            PasskeyRegistrant registrant, CancellationToken ct) => throw new NotSupportedException();

        public Task<Result> StoreAsync(VerifiedRegistration registration, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<Result<PasskeySession>> OpenSessionAsync(
            VerifiedSignIn signIn, PasskeyClient client, CancellationToken ct) => throw new NotSupportedException();
    }
}
