using System.Text.Json;
using System.Text.Json.Nodes;
using eWatson.Passkeys.Extensions;
using eWatson.Passkeys.Registration;
using eWatson.Passkeys.Tests.Fixtures;
using eWatson.Primitives.Guards.Exceptions;
using eWatson.Primitives.Results;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace eWatson.Passkeys.Tests.Registration;

public sealed class PasskeyRegistrationTests : IDisposable
{
    private const string Origin = "http://localhost:4200";

    private static readonly PasskeyRegistrationRequest Request = new(Guid.NewGuid(), "Петренко Іван");

    private readonly FakePasskeyStore _store = new();
    private readonly SoftwareAuthenticator _device = new();
    private readonly ServiceProvider _provider;
    private readonly IServiceScope _scope;
    private readonly IPasskeyRegistration _registration;

    public PasskeyRegistrationTests()
    {
        _provider = new ServiceCollection()
            .AddLogging()
            .AddSingleton<IPasskeyStore>(_store)
            .AddPasskeys(o =>
            {
                o.ServerDomain = "localhost";
                o.ServerName = "Example";
                o.Origins.Add(Origin);
            })
            .BuildServiceProvider();
        _scope = _provider.CreateScope();
        _registration = _scope.ServiceProvider.GetRequiredService<IPasskeyRegistration>();
    }

    public void Dispose()
    {
        _scope.Dispose();
        _provider.Dispose();
        _device.Dispose();
    }

    [Fact]
    public void Begin_OptionsNameServerAndUserAndRequireVerification()
    {
        var root = Options(_registration.Begin(Request));

        root.GetProperty("rp").GetProperty("id").GetString().ShouldBe("localhost");
        root.GetProperty("rp").GetProperty("name").GetString().ShouldBe("Example");
        root.GetProperty("user").GetProperty("name").GetString().ShouldBe("Петренко Іван");
        root.GetProperty("user").GetProperty("displayName").GetString().ShouldBe("Петренко Іван");
        root.GetProperty("authenticatorSelection").GetProperty("userVerification").GetString().ShouldBe("required");
        root.GetProperty("authenticatorSelection").GetProperty("residentKey").GetString().ShouldBe("required");
    }

    [Fact]
    public void Begin_OwnServerName_IsUsedForThisRegistrationOnly()
    {
        var own = Options(_registration.Begin(Request with { ServerName = "Приклад" }));
        var next = Options(_registration.Begin(Request));

        own.GetProperty("rp").GetProperty("name").GetString().ShouldBe("Приклад");
        own.GetProperty("rp").GetProperty("id").GetString().ShouldBe("localhost");
        next.GetProperty("rp").GetProperty("name").GetString().ShouldBe("Example");
    }

    [Fact]
    public void Begin_Twice_GivesDifferentIdsAndChallenges()
    {
        var first = _registration.Begin(Request);
        var second = _registration.Begin(Request);

        first.CeremonyId.ShouldNotBe(second.CeremonyId);
        Options(first).GetProperty("challenge").GetString()
            .ShouldNotBe(Options(second).GetProperty("challenge").GetString());
    }

    [Fact]
    public void Begin_NoUser_Throws()
    {
        Should.Throw<GuardException>(() => _registration.Begin(Request with { UserId = Guid.Empty }));
        Should.Throw<GuardException>(() => _registration.Begin(Request with { UserName = " " }));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CompleteAsync_ValidAnswer_ReturnsPasskeyToStore(bool synced)
    {
        _device.Synced = synced;
        var reference = Guid.NewGuid();

        var result = await Register(Request with { Reference = reference });

        result.IsSuccess.ShouldBeTrue();
        result.Value.Reference.ShouldBe(reference);
        var passkey = result.Value.Passkey;
        passkey.UserId.ShouldBe(Request.UserId);
        passkey.CredentialId.ShouldBe(_device.CredentialId);
        passkey.PublicKey.ShouldNotBeEmpty();
        passkey.SignCount.ShouldBe(0u);
        passkey.IsBackupEligible.ShouldBe(synced);
        passkey.IsBackedUp.ShouldBe(synced);
    }

    [Fact]
    public async Task CompleteAsync_ForeignOrigin_IsRejected()
        => ShouldFail(await Register(Request, "http://evil.example"), PasskeyErrors.RegistrationInvalid);

    [Fact]
    public async Task CompleteAsync_AnswerToAnotherChallenge_IsRejected()
    {
        var answer = _device.CreateRegistrationResponse(_registration.Begin(Request).OptionsJson, Origin);

        var result = await _registration.CompleteAsync(_registration.Begin(Request).CeremonyId, answer);

        ShouldFail(result, PasskeyErrors.RegistrationInvalid);
    }

    [Fact]
    public async Task CompleteAsync_NoUserVerification_IsRejected()
    {
        _device.UserVerified = false;

        ShouldFail(await Register(Request), PasskeyErrors.RegistrationInvalid);
    }

    [Fact]
    public async Task CompleteAsync_CredentialIdAlreadyStored_IsRejected()
    {
        _store.Stored.Add((await Register(Request)).Value.Passkey);

        ShouldFail(await Register(Request with { UserId = Guid.NewGuid() }), PasskeyErrors.RegistrationInvalid);
    }

    [Fact]
    public async Task CompleteAsync_UnknownCeremony_IsExpired()
        => ShouldFail(await _registration.CompleteAsync(Guid.NewGuid(), "{}"), PasskeyErrors.RegistrationExpired);

    [Fact]
    public async Task CompleteAsync_SameAnswerTwice_SecondIsExpired()
    {
        var challenge = _registration.Begin(Request);
        var answer = _device.CreateRegistrationResponse(challenge.OptionsJson, Origin);

        (await _registration.CompleteAsync(challenge.CeremonyId, answer)).IsSuccess.ShouldBeTrue();

        ShouldFail(await _registration.CompleteAsync(challenge.CeremonyId, answer), PasskeyErrors.RegistrationExpired);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{}")]
    public async Task CompleteAsync_BrokenAnswer_IsRejectedAndUsedUp(string answer)
    {
        var id = _registration.Begin(Request).CeremonyId;

        ShouldFail(await _registration.CompleteAsync(id, answer), PasskeyErrors.RegistrationInvalid);
        ShouldFail(await _registration.CompleteAsync(id, answer), PasskeyErrors.RegistrationExpired);
    }

    // The right structure, rubbish inside: comes from outside, so it must not become an exception.
    [Theory]
    [InlineData("rawId", null)]
    [InlineData("rawId", "!!!")]
    [InlineData("type", "other")]
    [InlineData("response", null)]
    [InlineData("response.attestationObject", null)]
    [InlineData("response.attestationObject", "")]
    [InlineData("response.attestationObject", "AQID")]
    [InlineData("response.attestationObject", "oWNmbXQ")]
    [InlineData("response.attestationObject", "o2NmbXRkbm9uZWdhdHRTdG10oGhhdXRoRGF0YUEB")]
    [InlineData("response.clientDataJSON", null)]
    [InlineData("response.clientDataJSON", "")]
    [InlineData("response.clientDataJSON", "AQID")]
    [InlineData("response.clientDataJSON", "bnVsbA")]
    [InlineData("response.clientDataJSON", "e30")]
    public async Task CompleteAsync_SpoiltField_IsRejected(string path, string? value)
    {
        var challenge = _registration.Begin(Request);
        var answer = JsonNode.Parse(_device.CreateRegistrationResponse(challenge.OptionsJson, Origin))!;
        var keys = path.Split('.');
        var parent = keys.Length == 1 ? answer : answer[keys[0]]!;
        parent[keys[^1]] = value;

        var result = await _registration.CompleteAsync(challenge.CeremonyId, answer.ToJsonString());

        ShouldFail(result, PasskeyErrors.RegistrationInvalid);
    }

    private async Task<Result<VerifiedRegistration>> Register(
        PasskeyRegistrationRequest request, string origin = Origin)
    {
        var challenge = _registration.Begin(request);
        var answer = _device.CreateRegistrationResponse(challenge.OptionsJson, origin);
        return await _registration.CompleteAsync(challenge.CeremonyId, answer);
    }

    private static void ShouldFail(Result<VerifiedRegistration> result, ResultError expected)
    {
        result.IsFailure.ShouldBeTrue();
        result.ErrorDetails.ShouldBe(expected);
    }

    private static JsonElement Options(PasskeyChallenge challenge)
    {
        using var json = JsonDocument.Parse(challenge.OptionsJson);
        return json.RootElement.Clone();
    }
}
