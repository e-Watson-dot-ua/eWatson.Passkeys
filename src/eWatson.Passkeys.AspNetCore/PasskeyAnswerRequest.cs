using System.Text.Json;

namespace eWatson.Passkeys.AspNetCore;

/// <summary>
/// The second step of a ceremony: the device's answer to the options of the first step.
/// </summary>
/// <param name="CeremonyId">The id from <see cref="PasskeyChallengeResponse.CeremonyId"/>.</param>
/// <param name="Response">
/// The answer of <c>navigator.credentials.create()</c> or <c>get()</c> as JSON. Missing: rejected as
/// not valid.
/// </param>
public sealed record PasskeyAnswerRequest(Guid CeremonyId, JsonElement Response)
{
    /// <summary>Never shows the answer: passkey data must not reach a log.</summary>
    public override string ToString() => $"PasskeyAnswerRequest({CeremonyId}, response hidden)";
}
