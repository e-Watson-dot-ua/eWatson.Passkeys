namespace eWatson.Passkeys.Tests.Fixtures;

internal sealed class FakePasskeyStore : IPasskeyStore
{
    public List<Passkey> Stored { get; } = [];

    public Task<bool> ExistsAsync(byte[] credentialId, CancellationToken ct)
        => Task.FromResult(Stored.Any(p => p.CredentialId.AsSpan().SequenceEqual(credentialId)));
}
