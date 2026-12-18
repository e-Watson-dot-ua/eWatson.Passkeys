using eWatson.Primitives.Results;

namespace eWatson.Passkeys.AspNetCore;

/// <summary>
/// A rejected sign-in, as <see cref="IPasskeyAccounts.OnSignInFailedAsync"/> gets it.
/// </summary>
/// <param name="Error">Why it was rejected: one of <see cref="PasskeyErrors"/> or the application's own.</param>
/// <param name="CredentialId">
/// The credential id the answer showed, read without verifying: whose passkey it names, never proof of
/// who sent it. Null when the answer names none.
/// </param>
/// <param name="Client">Where the request came from.</param>
public sealed record PasskeySignInFailure(ResultError Error, byte[]? CredentialId, PasskeyClient Client);
