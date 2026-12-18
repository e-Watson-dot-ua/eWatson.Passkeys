using System.Net;
using eWatson.Passkeys.Registration;
using eWatson.Passkeys.SignIn;
using eWatson.Primitives.Results;
using Shouldly;

namespace eWatson.Passkeys.AspNetCore.Tests;

public sealed class PasskeyAccountsTests
{
    // An application without a failure log implements only the four required members.
    [Fact]
    public async Task OnSignInFailedAsync_NotImplemented_CompletesAndDoesNothing()
    {
        IPasskeyAccounts accounts = new WithoutFailureLog();
        var failure = new PasskeySignInFailure(
            PasskeyErrors.SignInInvalid, [1, 2, 3], new PasskeyClient(IPAddress.Loopback, "Test"));

        await accounts.OnSignInFailedAsync(failure, CancellationToken.None);
    }

    private sealed class WithoutFailureLog : IPasskeyAccounts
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
