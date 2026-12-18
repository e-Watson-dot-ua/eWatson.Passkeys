using Fido2NetLib;

namespace eWatson.Passkeys.Ceremonies;

/// <summary>
/// A sign-in between its two steps: what was offered.
/// </summary>
internal sealed record PendingSignIn(AssertionOptions Options);
