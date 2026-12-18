namespace eWatson.Passkeys;

/// <summary>
/// A passkey as the storage gives it back at sign-in.
/// </summary>
/// <param name="Id">Id of the passkey in the application.</param>
/// <param name="UserId">Id of the owner in the application.</param>
/// <param name="CredentialId">The id chosen by the device.</param>
/// <param name="PublicKey">The public key stored at registration (COSE format).</param>
/// <param name="SignCount">The signature counter last stored.</param>
public sealed record StoredPasskey(Guid Id, Guid UserId, byte[] CredentialId, byte[] PublicKey, uint SignCount);
