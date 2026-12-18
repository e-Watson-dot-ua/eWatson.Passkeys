using System.Net;
using System.Text.Json;
using eWatson.Passkeys.Registration;
using eWatson.Passkeys.SignIn;
using eWatson.Primitives.Results;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Shouldly;

namespace eWatson.Passkeys.AspNetCore.Tests;

public sealed class PasskeySignInEndpointsTests
{
    // Ceremony: fake, the endpoint only passes things on; the real one is tested in the core package.

    private const string CookieName = "__Host-example-token";
    private static readonly Guid CeremonyId = Guid.NewGuid();
    private static readonly VerifiedSignIn Verified = new(Guid.NewGuid(), Guid.NewGuid(), 7);
    private static readonly PasskeySession Session = new(Guid.NewGuid(), Verified.UserId, Verified.PasskeyId);
    private static readonly byte[] CredentialId = [1, 2, 3];

    [Fact]
    public void Begin_GivesTheCeremonyIdAndTheOptionsAsAnObject()
    {
        var result = PasskeySignInEndpoints.Begin(new FakeSignIn());

        result.Value!.CeremonyId.ShouldBe(CeremonyId);
        result.Value.Options.ValueKind.ShouldBe(JsonValueKind.Object);
        result.Value.Options.GetProperty("challenge").GetString().ShouldBe("abc");
    }

    [Fact]
    public async Task Complete_Verified_OpensTheSessionAndSetsTheCookie()
    {
        var accounts = new FakeAccounts();
        var http = Http(userAgent: "Test browser");

        var result = await Complete(new FakeSignIn(), accounts, http);

        result.Result.ShouldBeOfType<NoContent>();
        accounts.Opened.ShouldBe([(Verified, new PasskeyClient(IPAddress.Loopback, "Test browser"))]);
        accounts.Failures.ShouldBeEmpty();
        SetCookie(http).ShouldStartWith($"{CookieName}=");
    }

    // The ceremony gets the answer as sent.
    [Fact]
    public async Task Complete_PassesTheCeremonyIdAndTheAnswer()
    {
        var signIn = new FakeSignIn();

        await Complete(signIn, new FakeAccounts(), Http(), Answer("""{ "id": "x" }"""));

        signIn.Completed.ShouldBe([(CeremonyId, """{ "id": "x" }""")]);
    }

    // Missing answer: empty text, which the ceremony rejects as not valid.
    [Fact]
    public async Task Complete_NoAnswer_PassesEmptyText()
    {
        var signIn = new FakeSignIn();

        await Complete(signIn, new FakeAccounts(), Http(), new PasskeyAnswerRequest(CeremonyId, default));

        signIn.Completed.ShouldBe([(CeremonyId, string.Empty)]);
    }

    [Fact]
    public async Task Complete_CeremonyRejects_ProblemFailureRecordedNoSessionNoCookie()
    {
        var accounts = new FakeAccounts();
        var http = Http(userAgent: "Test browser");

        var result = await Complete(new FakeSignIn(PasskeyErrors.SignInInvalid), accounts, http);

        var problem = result.Result.ShouldBeOfType<ProblemHttpResult>();
        problem.StatusCode.ShouldBe(StatusCodes.Status400BadRequest);
        problem.ProblemDetails.Extensions[PasskeyProblem.CodeKey].ShouldBe("passkeys.signin.invalid");
        var failure = accounts.Failures.ShouldHaveSingleItem();
        failure.Error.ShouldBe(PasskeyErrors.SignInInvalid);
        failure.CredentialId.ShouldBe(CredentialId);
        failure.Client.ShouldBe(new PasskeyClient(IPAddress.Loopback, "Test browser"));
        accounts.Opened.ShouldBeEmpty();
        SetCookie(http).ShouldBeEmpty();
    }

    // The application may refuse a verified sign-in (a blocked user, say): its error, its status.
    [Fact]
    public async Task Complete_ApplicationRejects_ItsProblemFailureRecordedNoCookie()
    {
        var blocked = new ResultError(ErrorKind.Forbidden, "app.user.blocked", "Blocked");
        var accounts = new FakeAccounts(blocked);
        var http = Http();

        var result = await Complete(new FakeSignIn(), accounts, http);

        var problem = result.Result.ShouldBeOfType<ProblemHttpResult>();
        problem.StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
        problem.ProblemDetails.Extensions[PasskeyProblem.CodeKey].ShouldBe("app.user.blocked");
        accounts.Failures.ShouldHaveSingleItem().Error.ShouldBe(blocked);
        SetCookie(http).ShouldBeEmpty();
    }

    [Fact]
    public async Task Complete_NoUserAgent_ClientWithoutIt()
    {
        var accounts = new FakeAccounts();

        await Complete(new FakeSignIn(), accounts, Http(userAgent: null));

        accounts.Opened.ShouldHaveSingleItem().Client.UserAgent.ShouldBeNull();
    }

    [Fact]
    public void AnswerRequest_ToString_AnswerHidden()
    {
        Answer("""{ "secret": "passkey data" }""").ToString().ShouldNotContain("passkey data");
    }

    private static Task<Results<NoContent, ProblemHttpResult>> Complete(
        FakeSignIn signIn, FakeAccounts accounts, HttpContext http, PasskeyAnswerRequest? request = null)
    {
        var options = new PasskeyTokenOptions
        {
            SigningKey = [.. Enumerable.Range(1, 32).Select(i => (byte)i)],
            Issuer = "example",
            Audience = "example",
            CookieName = CookieName,
        };
        return PasskeySignInEndpoints.CompleteAsync(
            request ?? Answer("{}"),
            http,
            signIn,
            accounts,
            new PasskeyTokenIssuer(options, TimeProvider.System),
            new PasskeyTokenCookie(options),
            CancellationToken.None);
    }

    private static PasskeyAnswerRequest Answer(string json)
    {
        using var document = JsonDocument.Parse(json);
        return new PasskeyAnswerRequest(CeremonyId, document.RootElement.Clone());
    }

    private static DefaultHttpContext Http(string? userAgent = null)
    {
        var http = new DefaultHttpContext();
        http.Connection.RemoteIpAddress = IPAddress.Loopback;
        if (userAgent is not null)
        {
            http.Request.Headers.UserAgent = userAgent;
        }

        return http;
    }

    private static string SetCookie(HttpContext http) => http.Response.Headers.SetCookie.ToString();

    private sealed class FakeSignIn(ResultError? error = null) : IPasskeySignIn
    {
        public List<(Guid CeremonyId, string ResponseJson)> Completed { get; } = [];

        public PasskeyChallenge Begin() => new(CeremonyId, """{ "challenge": "abc" }""");

        public Task<Result<VerifiedSignIn>> CompleteAsync(
            Guid ceremonyId, string responseJson, CancellationToken ct = default)
        {
            Completed.Add((ceremonyId, responseJson));
            return Task.FromResult(error is null ? Result.Success(Verified) : Result.Failure<VerifiedSignIn>(error));
        }

        public byte[]? ReadCredentialId(string responseJson) => CredentialId;
    }

    private sealed class FakeAccounts(ResultError? openError = null) : IPasskeyAccounts
    {
        public List<(VerifiedSignIn SignIn, PasskeyClient Client)> Opened { get; } = [];

        public List<PasskeySignInFailure> Failures { get; } = [];

        public Task<Result<PasskeySession>> OpenSessionAsync(
            VerifiedSignIn signIn, PasskeyClient client, CancellationToken ct)
        {
            if (openError is not null)
            {
                return Task.FromResult(Result.Failure<PasskeySession>(openError));
            }

            Opened.Add((signIn, client));
            return Task.FromResult(Result.Success(Session));
        }

        public Task OnSignInFailedAsync(PasskeySignInFailure failure, CancellationToken ct)
        {
            Failures.Add(failure);
            return Task.CompletedTask;
        }

        public Task<Result<PasskeyRegistrationRequest>> FindRegistrantAsync(
            PasskeyRegistrant registrant, CancellationToken ct) => throw new NotSupportedException();

        public Task<Result> StoreAsync(VerifiedRegistration registration, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<Result> EndSessionAsync(PasskeySession session, CancellationToken ct) =>
            throw new NotSupportedException();
    }
}
