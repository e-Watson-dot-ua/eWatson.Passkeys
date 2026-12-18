using System.Security.Claims;
using System.Text;
using System.Text.Json;
using eWatson.Passkeys.Registration;
using eWatson.Passkeys.SignIn;
using eWatson.Primitives.Results;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Shouldly;

namespace eWatson.Passkeys.AspNetCore.Tests;

public sealed class PasskeyRegistrationEndpointsTests
{
    // Ceremony: fake, the endpoint only passes things on; the real one is tested in the core package.

    private static readonly Guid CeremonyId = Guid.NewGuid();
    private static readonly PasskeyRegistrationRequest Registrant = new(Guid.NewGuid(), "Example user");
    private static readonly VerifiedRegistration Verified = new(
        new Passkey { UserId = Registrant.UserId, CredentialId = [1, 2, 3], PublicKey = [4, 5, 6], SignCount = 0 },
        null);

    [Fact]
    public async Task Begin_ApplicationFindsTheRegistrant_OptionsOfTheCeremony()
    {
        var registration = new FakeRegistration();

        var result = await Begin(Http("""{ "code": "K7MX-Q2PD-4RHW" }"""), new FakeAccounts(), registration);

        var ok = result.Result.ShouldBeOfType<Ok<PasskeyChallengeResponse>>();
        ok.Value!.CeremonyId.ShouldBe(CeremonyId);
        ok.Value.Options.GetProperty("challenge").GetString().ShouldBe("abc");
        registration.Begun.ShouldBe([Registrant]);
    }

    // The application gets the user and the body in its own shape.
    [Fact]
    public async Task Begin_GivesTheApplicationTheUserAndTheBody()
    {
        var accounts = new FakeAccounts();
        var http = Http("""{ "code": "K7MX-Q2PD-4RHW" }""");
        http.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "someone")], "test"));

        await Begin(http, accounts, new FakeRegistration());

        var asked = accounts.Asked.ShouldHaveSingleItem();
        asked.User.ShouldBeSameAs(http.User);
        asked.Body.GetProperty("code").GetString().ShouldBe("K7MX-Q2PD-4RHW");
    }

    // A signed-in user adding a passkey sends nothing; text that is not JSON is no exception either.
    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    public async Task Begin_EmptyOrBrokenBody_Undefined(string body)
    {
        var accounts = new FakeAccounts();

        await Begin(Http(body), accounts, new FakeRegistration());

        accounts.Asked.ShouldHaveSingleItem().Body.ValueKind.ShouldBe(JsonValueKind.Undefined);
    }

    [Fact]
    public async Task Begin_ApplicationRejects_ItsProblemAndNoCeremony()
    {
        var invalid = new ResultError(ErrorKind.Validation, "app.code.invalid", "Invalid code");
        var registration = new FakeRegistration();

        var result = await Begin(Http("{}"), new FakeAccounts(registrantError: invalid), registration);

        var problem = result.Result.ShouldBeOfType<ProblemHttpResult>();
        problem.StatusCode.ShouldBe(StatusCodes.Status400BadRequest);
        problem.ProblemDetails.Extensions[PasskeyProblem.CodeKey].ShouldBe("app.code.invalid");
        registration.Begun.ShouldBeEmpty();
    }

    [Fact]
    public async Task Complete_Verified_StoresThePasskey()
    {
        var registration = new FakeRegistration();
        var accounts = new FakeAccounts();

        var result = await Complete(Answer("""{ "id": "x" }"""), registration, accounts);

        result.Result.ShouldBeOfType<NoContent>();
        registration.Completed.ShouldBe([(CeremonyId, """{ "id": "x" }""")]);
        accounts.Stored.ShouldBe([Verified]);
    }

    [Fact]
    public async Task Complete_CeremonyRejects_ProblemAndNothingStored()
    {
        var accounts = new FakeAccounts();

        var result = await Complete(Answer("{}"), new FakeRegistration(PasskeyErrors.RegistrationInvalid), accounts);

        var problem = result.Result.ShouldBeOfType<ProblemHttpResult>();
        problem.ProblemDetails.Extensions[PasskeyProblem.CodeKey].ShouldBe("passkeys.registration.invalid");
        accounts.Stored.ShouldBeEmpty();
    }

    // A one-time code used meanwhile, say: the application's error, its status.
    [Fact]
    public async Task Complete_ApplicationRejects_ItsProblem()
    {
        var used = new ResultError(ErrorKind.Conflict, "app.code.used", "Used");

        var result = await Complete(Answer("{}"), new FakeRegistration(), new FakeAccounts(storeError: used));

        var problem = result.Result.ShouldBeOfType<ProblemHttpResult>();
        problem.StatusCode.ShouldBe(StatusCodes.Status409Conflict);
        problem.ProblemDetails.Extensions[PasskeyProblem.CodeKey].ShouldBe("app.code.used");
    }

    [Fact]
    public async Task Complete_NoAnswer_PassesEmptyText()
    {
        var registration = new FakeRegistration();

        await Complete(new PasskeyAnswerRequest(CeremonyId, default), registration, new FakeAccounts());

        registration.Completed.ShouldBe([(CeremonyId, string.Empty)]);
    }

    private static Task<Results<Ok<PasskeyChallengeResponse>, ProblemHttpResult>> Begin(
        HttpContext http, FakeAccounts accounts, FakeRegistration registration) =>
        PasskeyRegistrationEndpoints.BeginAsync(http, accounts, registration, CancellationToken.None);

    private static Task<Results<NoContent, ProblemHttpResult>> Complete(
        PasskeyAnswerRequest request, FakeRegistration registration, FakeAccounts accounts) =>
        PasskeyRegistrationEndpoints.CompleteAsync(request, registration, accounts, CancellationToken.None);

    private static DefaultHttpContext Http(string body)
    {
        var http = new DefaultHttpContext();
        http.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(body));
        return http;
    }

    private static PasskeyAnswerRequest Answer(string json)
    {
        using var document = JsonDocument.Parse(json);
        return new PasskeyAnswerRequest(CeremonyId, document.RootElement.Clone());
    }

    private sealed class FakeRegistration(ResultError? error = null) : IPasskeyRegistration
    {
        public List<PasskeyRegistrationRequest> Begun { get; } = [];

        public List<(Guid CeremonyId, string ResponseJson)> Completed { get; } = [];

        public PasskeyChallenge Begin(PasskeyRegistrationRequest request)
        {
            Begun.Add(request);
            return new PasskeyChallenge(CeremonyId, """{ "challenge": "abc" }""");
        }

        public Task<Result<VerifiedRegistration>> CompleteAsync(
            Guid ceremonyId, string responseJson, CancellationToken ct = default)
        {
            Completed.Add((ceremonyId, responseJson));
            return Task.FromResult(
                error is null ? Result.Success(Verified) : Result.Failure<VerifiedRegistration>(error));
        }
    }

    private sealed class FakeAccounts(ResultError? registrantError = null, ResultError? storeError = null)
        : IPasskeyAccounts
    {
        public List<PasskeyRegistrant> Asked { get; } = [];

        public List<VerifiedRegistration> Stored { get; } = [];

        public Task<Result<PasskeyRegistrationRequest>> FindRegistrantAsync(
            PasskeyRegistrant registrant, CancellationToken ct)
        {
            Asked.Add(registrant);
            return Task.FromResult(registrantError is null
                ? Result.Success(Registrant)
                : Result.Failure<PasskeyRegistrationRequest>(registrantError));
        }

        public Task<Result> StoreAsync(VerifiedRegistration registration, CancellationToken ct)
        {
            if (storeError is not null)
            {
                return Task.FromResult(Result.Failure(storeError));
            }

            Stored.Add(registration);
            return Task.FromResult(Result.Success());
        }

        public Task<Result<PasskeySession>> OpenSessionAsync(
            VerifiedSignIn signIn, PasskeyClient client, CancellationToken ct) => throw new NotSupportedException();

        public Task<Result> EndSessionAsync(PasskeySession session, CancellationToken ct) =>
            throw new NotSupportedException();
    }
}
