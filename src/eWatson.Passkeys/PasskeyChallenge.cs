namespace eWatson.Passkeys;

/// <summary>
/// The first step of a ceremony: what the browser gets from the server.
/// </summary>
/// <param name="CeremonyId">Comes back with the answer in the second step. Valid once, for 5 minutes.</param>
/// <param name="OptionsJson">WebAuthn options for the browser, passed on as they are.</param>
public sealed record PasskeyChallenge(Guid CeremonyId, string OptionsJson);
