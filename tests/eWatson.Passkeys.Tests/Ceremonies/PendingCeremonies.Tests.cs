using eWatson.Passkeys.Ceremonies;
using Microsoft.Extensions.Logging;
using Shouldly;

namespace eWatson.Passkeys.Tests.Ceremonies;

public sealed class PendingCeremoniesTests
{
    private static readonly TimeSpan JustBefore = PendingCeremonies.Lifetime - TimeSpan.FromSeconds(1);

    private readonly ManualClock _clock = new();
    private readonly WarningCounter _logger = new();
    private readonly PendingCeremonies _ceremonies;

    public PendingCeremoniesTests() => _ceremonies = new PendingCeremonies(_clock, _logger);

    [Fact]
    public void TryTake_Added_ReturnsItOnce()
    {
        var pending = new object();
        var id = _ceremonies.Add(pending);

        _ceremonies.TryTake<object>(id, out var first).ShouldBeTrue();
        first.ShouldBeSameAs(pending);
        _ceremonies.TryTake<object>(id, out var second).ShouldBeFalse();
        second.ShouldBeNull();
    }

    [Fact]
    public void TryTake_UnknownId_ReturnsFalse()
        => _ceremonies.TryTake<object>(Guid.NewGuid(), out _).ShouldBeFalse();

    [Fact]
    public void TryTake_AnotherKind_ReturnsFalseAndUsesItUp()
    {
        var id = _ceremonies.Add("registration");

        _ceremonies.TryTake<Version>(id, out _).ShouldBeFalse();
        _ceremonies.TryTake<string>(id, out _).ShouldBeFalse();
    }

    [Fact]
    public void TryTake_JustBeforeExpiry_ReturnsIt()
    {
        var id = _ceremonies.Add(new object());

        _clock.Advance(JustBefore);

        _ceremonies.TryTake<object>(id, out _).ShouldBeTrue();
    }

    [Fact]
    public void TryTake_Expired_ReturnsFalse()
    {
        var id = _ceremonies.Add(new object());

        _clock.Advance(PendingCeremonies.Lifetime);

        _ceremonies.TryTake<object>(id, out _).ShouldBeFalse();
    }

    [Fact]
    public void TryTake_ManyAtOnce_OnlyOneSucceeds()
    {
        for (var round = 0; round < 200; round++)
        {
            var id = _ceremonies.Add(new object());
            var taken = 0;

            Parallel.For(0, 16, _ =>
            {
                if (_ceremonies.TryTake<object>(id, out var _))
                {
                    Interlocked.Increment(ref taken);
                }
            });

            taken.ShouldBe(1);
        }
    }

    [Fact]
    public void Add_WhenFull_DropsTheOldestOnly()
    {
        var ids = Fill();

        var added = _ceremonies.Add(new object());

        _ceremonies.TryTake<object>(ids[0], out _).ShouldBeFalse();
        _ceremonies.TryTake<object>(ids[1], out _).ShouldBeTrue();
        _ceremonies.TryTake<object>(added, out _).ShouldBeTrue();
    }

    [Fact]
    public void Add_WhenFull_WarnsOncePerMinute()
    {
        Fill();
        _logger.Warnings.ShouldBe(0);

        _ceremonies.Add(new object());
        _ceremonies.Add(new object());
        _logger.Warnings.ShouldBe(1);

        _clock.Advance(TimeSpan.FromMinutes(1));
        _ceremonies.Add(new object());
        _logger.Warnings.ShouldBe(2);
    }

    [Fact]
    public void Add_WhenFullOfExpired_FreesThemWithoutWarning()
    {
        Fill();
        _clock.Advance(PendingCeremonies.Lifetime);

        Fill();

        _logger.Warnings.ShouldBe(0);
    }

    private List<Guid> Fill()
        => [.. Enumerable.Range(0, PendingCeremonies.Capacity).Select(_ => _ceremonies.Add(new object()))];

    private sealed class ManualClock : TimeProvider
    {
        private long _ticks;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => _ticks;

        public void Advance(TimeSpan time) => _ticks += time.Ticks;
    }

    private sealed class WarningCounter : ILogger<PendingCeremonies>
    {
        public int Warnings { get; private set; }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Warning)
            {
                Warnings++;
            }
        }
    }
}
