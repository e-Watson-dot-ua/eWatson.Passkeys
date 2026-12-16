using Fido2NetLib;

namespace eWatson.Passkeys.Ceremonies;

/// <summary>
/// Fido2 with the settings of this server. Not registered as <see cref="IFido2"/>: the application
/// may have its own.
/// </summary>
internal sealed class PasskeyServer(PasskeyOptions options)
{
    // Synced passkeys (iCloud, Google) are allowed: phones have no other kind.
    // No metadata service: nothing is downloaded, works on a closed network.
    public Fido2 Fido2 { get; } = new(new Fido2Configuration
    {
        RPID = options.ServerDomain,
        RPName = options.ServerName,
        Origins = options.Origins.ToHashSet(StringComparer.Ordinal),
        BackupEligibleCredentialPolicy = Fido2Configuration.CredentialBackupPolicy.Allowed,
        BackedUpCredentialPolicy = Fido2Configuration.CredentialBackupPolicy.Allowed,
    });
}
