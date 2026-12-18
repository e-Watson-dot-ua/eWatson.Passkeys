using System.Net;
using System.Security.Claims;
using System.Text.Json;
using eWatson.Passkeys.AspNetCore;
using eWatson.Passkeys.Registration;
using eWatson.Passkeys.RegistrationCodes;
using eWatson.Passkeys.SignIn;
using eWatson.Primitives.Results;
using Microsoft.IdentityModel.JsonWebTokens;

namespace eWatson.Passkeys.Sample;

/// <summary>
/// The sample's side of the ready endpoints, over <see cref="InMemoryStorage"/>. Who registers: the
/// signed-in user, adding a passkey, or whoever sends a valid one-time code as <c>{ "code": "…" }</c>.
/// </summary>
/// <remarks>
/// The texts are inline to keep the sample short; an application keeps them with its other texts.
/// </remarks>
public sealed partial class SampleAccounts(InMemoryStorage storage, ILogger<SampleAccounts> logger)
    : IPasskeyAccounts
{
    /// <summary>No valid code: wrong, used or expired; or none sent by someone not signed in.</summary>
    public static ResultError CodeInvalid { get; } = new(
        ErrorKind.Validation, "sample.code.invalid", "The code is wrong, used or expired.");

    /// <summary>The code was used meanwhile, or this passkey is already registered.</summary>
    public static ResultError NotStored { get; } = new(
        ErrorKind.Conflict, "sample.registration.conflict", "The passkey was not stored: start again.");

    public Task<Result<PasskeyRegistrationRequest>> FindRegistrantAsync(
        PasskeyRegistrant registrant, CancellationToken ct)
    {
        // Signed in: the user adds a passkey, no code needed.
        if (Guid.TryParse(registrant.User.FindFirstValue(JwtRegisteredClaimNames.Sub), out var userId)
            && storage.FindUser(userId) is { } signedIn)
        {
            return Task.FromResult(Result.Success(new PasskeyRegistrationRequest(signedIn.Id, signedIn.Name)));
        }

        // Otherwise a code; its id comes back in VerifiedRegistration.Reference, to use it up.
        var registrationRequest = CodeOf(registrant.Body) is { } typed
            && storage.FindValidCode(RegistrationCode.HashOf(typed)) is { } code
            && storage.FindUser(code.UserId) is { } user
                ? Result.Success(new PasskeyRegistrationRequest(user.Id, user.Name) { Reference = code.Id })
                : Result.Failure<PasskeyRegistrationRequest>(CodeInvalid);
        return Task.FromResult(registrationRequest);
    }

    public Task<Result> StoreAsync(VerifiedRegistration registration, CancellationToken ct) =>
        Task.FromResult(storage.StorePasskey(registration.Passkey, registration.Reference)
            ? Result.Success()
            : Result.Failure(NotStored));

    // The counter first: an answer used twice opens no session.
    public Task<Result<PasskeySession>> OpenSessionAsync(
        VerifiedSignIn signIn, PasskeyClient client, CancellationToken ct) =>
        Task.FromResult(storage.FindUser(signIn.UserId) is not null
            && storage.UpdateSignCount(signIn.PasskeyId, signIn.SignCount)
                ? Result.Success(storage.OpenSession(signIn.UserId, signIn.PasskeyId))
                : Result.Failure<PasskeySession>(PasskeyErrors.SignInInvalid));

    public Task<Result> EndSessionAsync(PasskeySession session, CancellationToken ct)
    {
        storage.EndSession(session.SessionId);
        return Task.FromResult(Result.Success());
    }

    public Task OnSignInFailedAsync(PasskeySignInFailure failure, CancellationToken ct)
    {
        LogRejected(logger, failure.Error.Code, failure.Client.Address);
        return Task.CompletedTask;
    }

    // The body as the page sends it: { "code": "K7MX-Q2PD-4RHW" }. Anything else: no code.
    private static string? CodeOf(JsonElement body) =>
        body.ValueKind == JsonValueKind.Object
        && body.TryGetProperty("code", out var code)
        && code.ValueKind == JsonValueKind.String
            ? code.GetString()
            : null;

    [LoggerMessage(Level = LogLevel.Warning, Message = "Passkey sign-in rejected: {Code}, from {Address}.")]
    private static partial void LogRejected(ILogger logger, string code, IPAddress? address);
}
