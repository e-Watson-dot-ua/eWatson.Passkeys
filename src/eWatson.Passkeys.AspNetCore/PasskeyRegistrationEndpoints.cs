using System.Text.Json;
using eWatson.Passkeys.Registration;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace eWatson.Passkeys.AspNetCore;

/// <summary>
/// Passkey registration in two requests: options for the browser, then its answer. Mapped by
/// <c>MapPasskeyEndpoints</c>.
/// </summary>
internal static class PasskeyRegistrationEndpoints
{
    // Begin: the application decides who registers (FindRegistrantAsync) from the user and the body
    // in its own shape: a one-time code, or nothing for a signed-in user adding a passkey.
    // Body: read here, not bound: an empty one is normal. Empty or not JSON: Undefined, the
    // application rejects it if it needs one. Never an exception from outside data.
    // Complete: answer verified (library), passkey stored (application), 204.
    // Rejected by either: the error as ProblemDetails.

    public static async Task<Results<Ok<PasskeyChallengeResponse>, ProblemHttpResult>> BeginAsync(
        HttpContext http,
        IPasskeyAccounts accounts,
        IPasskeyRegistration registration,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(http);
        ArgumentNullException.ThrowIfNull(accounts);
        ArgumentNullException.ThrowIfNull(registration);

        var body = await ReadBodyAsync(http.Request, ct);
        var registrant = await accounts.FindRegistrantAsync(new PasskeyRegistrant(http.User, body), ct);
        if (registrant.IsFailure)
        {
            return PasskeyProblem.From(PasskeyProblem.ErrorOf(registrant.ErrorDetails));
        }

        var challenge = registration.Begin(registrant.Value);
        return TypedResults.Ok(new PasskeyChallengeResponse(
            challenge.CeremonyId, PasskeyJson.Parse(challenge.OptionsJson)));
    }

    public static async Task<Results<NoContent, ProblemHttpResult>> CompleteAsync(
        PasskeyAnswerRequest request,
        IPasskeyRegistration registration,
        IPasskeyAccounts accounts,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(registration);
        ArgumentNullException.ThrowIfNull(accounts);

        var verified = await registration.CompleteAsync(request.CeremonyId, PasskeyJson.Raw(request.Response), ct);
        if (verified.IsFailure)
        {
            return PasskeyProblem.From(PasskeyProblem.ErrorOf(verified.ErrorDetails));
        }

        var stored = await accounts.StoreAsync(verified.Value, ct);
        return stored.IsFailure
            ? PasskeyProblem.From(PasskeyProblem.ErrorOf(stored.ErrorDetails))
            : TypedResults.NoContent();
    }

    private static async Task<JsonElement> ReadBodyAsync(HttpRequest request, CancellationToken ct)
    {
        try
        {
            using var document = await JsonDocument.ParseAsync(request.Body, cancellationToken: ct);
            return document.RootElement.Clone();
        }
        catch (JsonException)
        {
            return default;
        }
    }
}
