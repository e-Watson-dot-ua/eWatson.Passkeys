using Fido2NetLib;

namespace eWatson.Passkeys.Ceremonies;

/// <summary>
/// A registration between its two steps: what was offered, to whom.
/// </summary>
internal sealed record PendingRegistration(CredentialCreateOptions Options, Guid UserId, Guid? Reference);
