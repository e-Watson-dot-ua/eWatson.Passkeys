namespace eWatson.Passkeys;

/// <summary>
/// A registered passkey as the application stores it. The private key never leaves the device.
/// </summary>
public sealed class Passkey
{
    /// <summary>
    /// Gets the id of the owner in the application.
    /// </summary>
    public required Guid UserId { get; init; }

    /// <summary>
    /// Gets the id chosen by the device, up to 1023 bytes. Unique among all passkeys.
    /// </summary>
    public required byte[] CredentialId { get; init; }

    /// <summary>
    /// Gets the public key (COSE format), used to verify sign-ins.
    /// </summary>
    public required byte[] PublicKey { get; init; }

    /// <summary>
    /// Gets the signature counter last seen. Synced passkeys usually keep it at zero.
    /// </summary>
    public required uint SignCount { get; init; }

    /// <summary>
    /// Gets a value indicating whether the passkey can be synced to other devices (iCloud, Google).
    /// </summary>
    public bool IsBackupEligible { get; init; }

    /// <summary>
    /// Gets a value indicating whether the passkey was already synced when registered.
    /// </summary>
    public bool IsBackedUp { get; init; }
}
