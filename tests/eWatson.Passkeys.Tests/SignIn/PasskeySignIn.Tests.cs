using System.Text.Json;
using System.Text.Json.Nodes;
using eWatson.Passkeys.Extensions;
using eWatson.Passkeys.Registration;
using eWatson.Passkeys.SignIn;
using eWatson.Passkeys.Tests.Fixtures;
using eWatson.Primitives.Results;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace eWatson.Passkeys.Tests.SignIn;

public sealed class PasskeySignInTests : IDisposable
{
    private const string Origin = "http://localhost:4200";

    private readonly Guid _userId = Guid.NewGuid();
    private readonly FakePasskeyStore _store = new();
    private readonly SoftwareAuthenticator _device = new();
    private readonly ServiceProvider _provider;
    private readonly IServiceScope _scope;
    private readonly IPasskeySignIn _signIn;

    public PasskeySignInTests()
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
        _signIn = _scope.ServiceProvider.GetRequiredService<IPasskeySignIn>();
    }

    public void Dispose()
    {
        _scope.Dispose();
        _provider.Dispose();
        _device.Dispose();
    }

    [Fact]
    public void Begin_OptionsNameServerAndRequireVerificationWithoutAllowedList()
    {
        var root = Options(_signIn.Begin());

        root.GetProperty("rpId").GetString().ShouldBe("localhost");
        root.GetProperty("userVerification").GetString().ShouldBe("required");
        if (root.TryGetProperty("allowCredentials", out var allowed))
        {
            allowed.GetArrayLength().ShouldBe(0);
        }
    }

    [Fact]
    public void Begin_Twice_GivesDifferentIdsAndChallenges()
    {
        var first = _signIn.Begin();
        var second = _signIn.Begin();

        first.CeremonyId.ShouldNotBe(second.CeremonyId);
        Options(first).GetProperty("challenge").GetString()
            .ShouldNotBe(Options(second).GetProperty("challenge").GetString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CompleteAsync_ValidAnswer_ReturnsOwnerPasskeyAndCounter(bool synced)
    {
        _device.Synced = synced;
        var passkey = await Register();

        var result = await SignIn();

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(new VerifiedSignIn(_userId, passkey.Id, 1));
    }

    [Fact]
    public async Task CompleteAsync_CounterNotAboveStored_IsRejected()
    {
        var passkey = await Register();
        _store.Stored[0] = passkey with { SignCount = 5 };

        ShouldFail(await SignIn(), PasskeyErrors.SignInInvalid);
    }

    [Fact]
    public async Task CompleteAsync_UnknownPasskey_IsRejected()
    {
        await Register();
        _store.Stored.Clear();

        ShouldFail(await SignIn(), PasskeyErrors.SignInInvalid);
    }

    [Fact]
    public async Task CompleteAsync_RevokedPasskey_IsRejected()
    {
        _store.Revoked.Add((await Register()).Id);

        ShouldFail(await SignIn(), PasskeyErrors.SignInInvalid);
    }

    [Fact]
    public async Task CompleteAsync_PasskeyStoredForAnotherUser_IsRejected()
    {
        var passkey = await Register();
        _store.Stored[0] = passkey with { UserId = Guid.NewGuid() };

        ShouldFail(await SignIn(), PasskeyErrors.SignInInvalid);
    }

    [Fact]
    public async Task CompleteAsync_ForeignOrigin_IsRejected()
    {
        await Register();

        ShouldFail(await SignIn("http://evil.example"), PasskeyErrors.SignInInvalid);
    }

    [Fact]
    public async Task CompleteAsync_NoUserVerification_IsRejected()
    {
        await Register();
        _device.UserVerified = false;

        ShouldFail(await SignIn(), PasskeyErrors.SignInInvalid);
    }

    [Fact]
    public async Task CompleteAsync_AnswerToAnotherChallenge_IsRejected()
    {
        await Register();
        var answer = _device.CreateSignInResponse(_signIn.Begin().OptionsJson, Origin);

        ShouldFail(await _signIn.CompleteAsync(_signIn.Begin().CeremonyId, answer), PasskeyErrors.SignInInvalid);
    }

    [Fact]
    public async Task CompleteAsync_RegistrationCeremony_IsExpired()
    {
        var registration = _scope.ServiceProvider.GetRequiredService<IPasskeyRegistration>();
        var id = registration.Begin(new PasskeyRegistrationRequest(_userId, "Петренко Іван")).CeremonyId;

        ShouldFail(await _signIn.CompleteAsync(id, "{}"), PasskeyErrors.SignInExpired);
    }

    [Fact]
    public async Task CompleteAsync_UnknownCeremony_IsExpired()
        => ShouldFail(await _signIn.CompleteAsync(Guid.NewGuid(), "{}"), PasskeyErrors.SignInExpired);

    [Fact]
    public async Task CompleteAsync_SameAnswerTwice_SecondIsExpired()
    {
        await Register();
        var challenge = _signIn.Begin();
        var answer = _device.CreateSignInResponse(challenge.OptionsJson, Origin);

        (await _signIn.CompleteAsync(challenge.CeremonyId, answer)).IsSuccess.ShouldBeTrue();

        ShouldFail(await _signIn.CompleteAsync(challenge.CeremonyId, answer), PasskeyErrors.SignInExpired);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{}")]
    public async Task CompleteAsync_BrokenAnswer_IsRejectedAndUsedUp(string answer)
    {
        var id = _signIn.Begin().CeremonyId;

        ShouldFail(await _signIn.CompleteAsync(id, answer), PasskeyErrors.SignInInvalid);
        ShouldFail(await _signIn.CompleteAsync(id, answer), PasskeyErrors.SignInExpired);
    }

    // The right structure, rubbish inside: comes from outside, so it must not become an exception.
    [Theory]
    [InlineData("rawId", null)]
    [InlineData("rawId", "!!!")]
    [InlineData("type", "other")]
    [InlineData("response", null)]
    [InlineData("response.authenticatorData", null)]
    [InlineData("response.authenticatorData", "")]
    [InlineData("response.authenticatorData", "AQID")]
    [InlineData("response.clientDataJSON", null)]
    [InlineData("response.clientDataJSON", "")]
    [InlineData("response.clientDataJSON", "bnVsbA")]
    [InlineData("response.clientDataJSON", "e30")]
    [InlineData("response.signature", null)]
    [InlineData("response.signature", "")]
    [InlineData("response.signature", "AQID")]
    [InlineData("response.userHandle", null)]
    [InlineData("response.userHandle", "")]
    [InlineData("response.userHandle", "AQID")]
    public async Task CompleteAsync_SpoiltField_IsRejected(string path, string? value)
    {
        await Register();
        var challenge = _signIn.Begin();
        var answer = JsonNode.Parse(_device.CreateSignInResponse(challenge.OptionsJson, Origin))!;
        var keys = path.Split('.');
        var parent = keys.Length == 1 ? answer : answer[keys[0]]!;
        parent[keys[^1]] = value;

        var result = await _signIn.CompleteAsync(challenge.CeremonyId, answer.ToJsonString());

        ShouldFail(result, PasskeyErrors.SignInInvalid);
    }

    [Fact]
    public async Task ReadCredentialId_AnswerOfDevice_ReturnsItsCredentialId()
    {
        await Register();

        _signIn.ReadCredentialId(_device.CreateSignInResponse(_signIn.Begin().OptionsJson, Origin))
            .ShouldBe(_device.CredentialId);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{"rawId":null}""")]
    [InlineData("""{"rawId":1}""")]
    [InlineData("""{"rawId":""}""")]
    [InlineData("""{"rawId":"!!!"}""")]
    public void ReadCredentialId_NoReadableId_ReturnsNull(string answer)
        => _signIn.ReadCredentialId(answer).ShouldBeNull();

    private async Task<StoredPasskey> Register()
    {
        var registration = _scope.ServiceProvider.GetRequiredService<IPasskeyRegistration>();
        var challenge = registration.Begin(new PasskeyRegistrationRequest(_userId, "Петренко Іван"));
        var answer = _device.CreateRegistrationResponse(challenge.OptionsJson, Origin);
        var result = await registration.CompleteAsync(challenge.CeremonyId, answer);
        return _store.Add(result.Value.Passkey);
    }

    private async Task<Result<VerifiedSignIn>> SignIn(string origin = Origin)
    {
        var challenge = _signIn.Begin();
        var answer = _device.CreateSignInResponse(challenge.OptionsJson, origin);
        return await _signIn.CompleteAsync(challenge.CeremonyId, answer);
    }

    private static void ShouldFail(Result<VerifiedSignIn> result, ResultError expected)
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
