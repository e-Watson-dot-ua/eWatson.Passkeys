namespace eWatson.Passkeys.Tests.Fixtures;

internal sealed class FakePasskeyStore : IPasskeyStore
{
    public List<StoredPasskey> Stored { get; } = [];

    public HashSet<Guid> Revoked { get; } = [];

    public StoredPasskey Add(Passkey passkey)
    {
        var stored = new StoredPasskey(
            Guid.NewGuid(), passkey.UserId, passkey.CredentialId, passkey.PublicKey, passkey.SignCount);
        Stored.Add(stored);
        return stored;
    }

    public Task<bool> ExistsAsync(byte[] credentialId, CancellationToken ct)
        => Task.FromResult(Stored.Any(p => p.CredentialId.AsSpan().SequenceEqual(credentialId)));

    public Task<StoredPasskey?> FindActiveAsync(byte[] credentialId, CancellationToken ct)
        => Task.FromResult(Stored.FirstOrDefault(
            p => p.CredentialId.AsSpan().SequenceEqual(credentialId) && !Revoked.Contains(p.Id)));
}
