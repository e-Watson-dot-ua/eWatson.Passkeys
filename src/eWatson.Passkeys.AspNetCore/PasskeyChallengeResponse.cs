using System.Text.Json;

namespace eWatson.Passkeys.AspNetCore;

/// <summary>
/// The answer of the first step of a ceremony: what the browser passes to its passkey call.
/// </summary>
/// <param name="CeremonyId">Sent back with the device's answer in the second step.</param>
/// <param name="Options">
/// The options for <c>navigator.credentials.create()</c> or <c>get()</c>, as a JSON object.
/// </param>
public sealed record PasskeyChallengeResponse(Guid CeremonyId, JsonElement Options);
