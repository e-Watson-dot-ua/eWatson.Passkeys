namespace eWatson.Passkeys;

/// <summary>
/// Storage of passkeys. Implemented by the application and registered in its container.
/// </summary>
public interface IPasskeyStore
{
    /// <summary>
    /// Tells whether any passkey, also a revoked one, has this credential id.
    /// </summary>
    /// <remarks>
    /// Two registrations can run at once, so the storage also needs a unique index on the credential id.
    /// </remarks>
    Task<bool> ExistsAsync(byte[] credentialId, CancellationToken ct);
}
