using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Logging;

namespace eWatson.Passkeys.Ceremonies;

/// <summary>
/// Registrations and sign-ins between their two steps: what the server offered, until the browser
/// answers. Kept in the memory of one server; a restart means the user starts again.
/// </summary>
internal sealed partial class PendingCeremonies(TimeProvider clock, ILogger<PendingCeremonies> logger)
{
    /// <summary>The most ceremonies kept at once.</summary>
    public const int Capacity = 10_000;

    /// <summary>The time the user has to answer.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);

    private static readonly TimeSpan WarningInterval = TimeSpan.FromMinutes(1);

    // All live equally long, so the list, in order of adding, is also in order of expiry.
    private readonly Lock _lock = new();
    private readonly LinkedList<Entry> _byAge = [];
    private readonly Dictionary<Guid, LinkedListNode<Entry>> _byId = [];
    private long? _warnedAt;

    /// <summary>
    /// Keeps a ceremony and returns the id to take it back with.
    /// </summary>
    /// <remarks>
    /// When full, the oldest one gives way: under a flood of requests a user who answers quickly
    /// can still finish.
    /// </remarks>
    public Guid Add(object pending)
    {
        ArgumentNullException.ThrowIfNull(pending);

        var entry = new Entry(Guid.NewGuid(), pending, clock.GetTimestamp());
        bool warn = false;

        lock (_lock)
        {
            while (_byAge.First is { } oldest && IsExpired(oldest.Value))
            {
                Remove(oldest);
            }

            if (_byId.Count >= Capacity)
            {
                Remove(_byAge.First!);
                warn = IsWarningDue();
            }

            _byId.Add(entry.Id, _byAge.AddLast(entry));
        }

        if (warn)
        {
            LogFull(logger, Capacity);
        }

        return entry.Id;
    }

    /// <summary>
    /// Takes a ceremony out. Only the first call gets it, also when several run at once.
    /// </summary>
    /// <returns>False when the id is unknown, taken before, expired or of another kind of ceremony.</returns>
    public bool TryTake<T>(Guid id, [NotNullWhen(true)] out T? pending)
        where T : class
    {
        pending = null;

        lock (_lock)
        {
            if (!_byId.TryGetValue(id, out var node))
            {
                return false;
            }

            Remove(node);

            if (!IsExpired(node.Value))
            {
                pending = node.Value.Pending as T;
            }
        }

        return pending is not null;
    }

    private bool IsExpired(Entry entry) => clock.GetElapsedTime(entry.AddedAt) >= Lifetime;

    private void Remove(LinkedListNode<Entry> node)
    {
        _byAge.Remove(node);
        _byId.Remove(node.Value.Id);
    }

    // At most one warning per interval: a flood of requests must not flood the log too.
    private bool IsWarningDue()
    {
        if (_warnedAt is { } last && clock.GetElapsedTime(last) < WarningInterval)
        {
            return false;
        }

        _warnedAt = clock.GetTimestamp();
        return true;
    }

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "Too many pending passkey ceremonies ({Capacity}): the oldest are dropped.")]
    private static partial void LogFull(ILogger logger, int capacity);

    private sealed record Entry(Guid Id, object Pending, long AddedAt);
}
