using System.Text.Json;
using eWatson.Passkeys.SignIn;
using eWatson.Primitives.Results;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace eWatson.Passkeys.AspNetCore;

/// <summary>
/// Sign-in in two requests: options for the browser, then its answer. Mapped by
/// <c>MapPasskeyEndpoints</c>.
/// </summary>
internal static class PasskeySignInEndpoints
{
    // Begin: 200, ceremony id + options. Nobody types a name: the device offers its own passkeys.
    // Complete: answer verified (library), then session opened (application), then token + cookie, 204.
    // Rejected by either: the failure goes to the application's log (OnSignInFailedAsync), then the
    // error as ProblemDetails. No cookie.
    // Credential id: read from the answer without verifying, only to tell whose passkey was shown.

    public static Ok<PasskeyChallengeResponse> Begin(IPasskeySignIn signIn)
    {
        ArgumentNullException.ThrowIfNull(signIn);

        var challenge = signIn.Begin();
        return TypedResults.Ok(new PasskeyChallengeResponse(challenge.CeremonyId, AsJson(challenge.OptionsJson)));
    }

    public static async Task<Results<NoContent, ProblemHttpResult>> CompleteAsync(
        PasskeyAnswerRequest request,
        HttpContext http,
        IPasskeySignIn signIn,
        IPasskeyAccounts accounts,
        PasskeyTokenIssuer issuer,
        PasskeyTokenCookie cookie,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(http);
        ArgumentNullException.ThrowIfNull(signIn);
        ArgumentNullException.ThrowIfNull(accounts);
        ArgumentNullException.ThrowIfNull(issuer);
        ArgumentNullException.ThrowIfNull(cookie);

        var responseJson = RawJson(request.Response);
        var client = ClientOf(http);

        var verified = await signIn.CompleteAsync(request.CeremonyId, responseJson, ct);
        if (verified.IsFailure)
        {
            return await RejectAsync(ErrorOf(verified.ErrorDetails), responseJson, client, signIn, accounts, ct);
        }

        var session = await accounts.OpenSessionAsync(verified.Value, client, ct);
        if (session.IsFailure)
        {
            return await RejectAsync(ErrorOf(session.ErrorDetails), responseJson, client, signIn, accounts, ct);
        }

        cookie.Append(http.Response, issuer.Issue(session.Value));
        return TypedResults.NoContent();
    }

    private static async Task<ProblemHttpResult> RejectAsync(
        ResultError error,
        string responseJson,
        PasskeyClient client,
        IPasskeySignIn signIn,
        IPasskeyAccounts accounts,
        CancellationToken ct)
    {
        var failure = new PasskeySignInFailure(error, signIn.ReadCredentialId(responseJson), client);
        await accounts.OnSignInFailedAsync(failure, ct);
        return PasskeyProblem.From(error);
    }

    // A failure always carries its error; one without would be a bug of the application.
    private static ResultError ErrorOf(ResultError? error) => error ?? ResultError.Internal();

    // User-Agent not sent: null, not an empty text.
    private static PasskeyClient ClientOf(HttpContext http)
    {
        var userAgent = http.Request.Headers.UserAgent.ToString();
        return new PasskeyClient(http.Connection.RemoteIpAddress, userAgent.Length == 0 ? null : userAgent);
    }

    // Answer missing: empty text, rejected by the ceremony as not valid.
    private static string RawJson(JsonElement response) =>
        response.ValueKind == JsonValueKind.Undefined ? string.Empty : response.GetRawText();

    // Options already JSON: sent as an object, the browser need not parse a string again.
    private static JsonElement AsJson(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }
}
