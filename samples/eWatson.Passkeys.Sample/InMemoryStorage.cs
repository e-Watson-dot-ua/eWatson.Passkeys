using System.Security.Claims;
using eWatson.Passkeys.AspNetCore;

namespace eWatson.Passkeys.Sample;

/// <summary>
/// Users, passkeys, sessions and one-time registration codes, kept in memory: a restart forgets
/// everything. One lock over all of it, so each method is one operation, as a transaction would be
/// in a database. Registered as a singleton, and as the library's store and sessions.
/// </summary>
public sealed class InMemoryStorage(TimeProvider time) : IPasskeyStore, IPasskeySessions
{
    private readonly Lock _lock = new();
    private readonly Dictionary<Guid, SampleUser> _users = [];
    private readonly List<StoredPasskey> _passkeys = [];
    private readonly Dictionary<Guid, PasskeySession> _sessions = [];

    // By the hex of the code's hash: only the hash is kept, never the code.
    private readonly Dictionary<string, SampleCode> _codes = [];

    public SampleUser AddUser(string name)
    {
        var user = new SampleUser(Guid.NewGuid(), name);
        lock (_lock)
        {
            _users.Add(user.Id, user);
        }

        return user;
    }

    public SampleUser? FindUser(Guid userId)
    {
        lock (_lock)
        {
            return _users.GetValueOrDefault(userId);
        }
    }

    public void AddCode(Guid userId, byte[] hash, DateTimeOffset expiresAt)
    {
        lock (_lock)
        {
            _codes.Add(Convert.ToHexString(hash), new SampleCode(Guid.NewGuid(), userId, expiresAt));
        }
    }

    /// <summary>A code that is neither used nor expired, found by the hash of what was typed.</summary>
    public SampleCode? FindValidCode(byte[] hash)
    {
        lock (_lock)
        {
            return _codes.GetValueOrDefault(Convert.ToHexString(hash)) is { } code && IsValid(code)
                ? code
                : null;
        }
    }

    /// <summary>
    /// Stores a verified passkey and, when it was registered with a code, uses the code up: both or
    /// neither. False when the code was used or expired meanwhile, or the credential id is taken.
    /// </summary>
    public bool StorePasskey(Passkey passkey, Guid? codeId)
    {
        lock (_lock)
        {
            var (key, code) = _codes.FirstOrDefault(pair => pair.Value.Id == codeId);
            if ((codeId is not null && (code is null || !IsValid(code))) || Find(passkey.CredentialId) is not null)
            {
                return false;
            }

            if (code is not null)
            {
                _codes[key] = code with { IsUsed = true };
            }

            _passkeys.Add(new StoredPasskey(
                Guid.NewGuid(), passkey.UserId, passkey.CredentialId, passkey.PublicKey, passkey.SignCount));
            return true;
        }
    }

    /// <summary>
    /// Stores the counter of a sign-in. Zero: the device keeps none, nothing to store. Otherwise it
    /// must be above the stored one; false when it is not (the same answer used twice).
    /// </summary>
    public bool UpdateSignCount(Guid passkeyId, uint signCount)
    {
        if (signCount == 0)
        {
            return true;
        }

        lock (_lock)
        {
            var index = _passkeys.FindIndex(p => p.Id == passkeyId);
            if (index < 0 || signCount <= _passkeys[index].SignCount)
            {
                return false;
            }

            _passkeys[index] = _passkeys[index] with { SignCount = signCount };
            return true;
        }
    }

    public PasskeySession OpenSession(Guid userId, Guid passkeyId)
    {
        var session = new PasskeySession(Guid.NewGuid(), userId, passkeyId);
        lock (_lock)
        {
            _sessions.Add(session.SessionId, session);
        }

        return session;
    }

    public void EndSession(Guid sessionId)
    {
        lock (_lock)
        {
            _sessions.Remove(sessionId);
        }
    }

    public Task<bool> ExistsAsync(byte[] credentialId, CancellationToken ct)
    {
        lock (_lock)
        {
            return Task.FromResult(Find(credentialId) is not null);
        }
    }

    // The sample revokes nothing: every stored passkey may sign in.
    public Task<StoredPasskey?> FindActiveAsync(byte[] credentialId, CancellationToken ct)
    {
        lock (_lock)
        {
            return Task.FromResult(Find(credentialId));
        }
    }

    // Open: not signed out, and the same user and passkey as the token names. Adds the user's name.
    public Task<IReadOnlyList<Claim>?> FindActiveAsync(PasskeySession session, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            IReadOnlyList<Claim>? claims =
                _sessions.GetValueOrDefault(session.SessionId) == session
                && _users.TryGetValue(session.UserId, out var user)
                    ? [new Claim(ClaimTypes.Name, user.Name)]
                    : null;
            return Task.FromResult(claims);
        }
    }

    private StoredPasskey? Find(byte[] credentialId) =>
        _passkeys.Find(p => p.CredentialId.AsSpan().SequenceEqual(credentialId));

    private bool IsValid(SampleCode code) => !code.IsUsed && time.GetUtcNow() < code.ExpiresAt;
}
