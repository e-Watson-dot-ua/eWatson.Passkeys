using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;

namespace eWatson.Passkeys.AspNetCore;

/// <summary>
/// A token bucket per client address for passkey requests (<see cref="PasskeyRateLimit.Policy"/>).
/// </summary>
internal sealed class PasskeyRateLimitPolicy(PasskeyRateLimitOptions options) : IRateLimiterPolicy<string>
{
    // Purpose: load and the failure log, not guessing: passkeys and long one-time codes cannot be
    // guessed.
    // Per address (behind a proxy: the forwarded client address, if the application sets it up): a
    // flood from one machine does not lock out the others. No common limit, no lockout per account:
    // both would let anyone lock out real users.
    // No queue: the excess gets 429 at once. No address: in-memory test servers only (Kestrel
    // always sets one), not limited.
    // 429 set here, not in the application's RateLimiterOptions: its other policies keep their status.

    public Func<OnRejectedContext, CancellationToken, ValueTask>? OnRejected { get; } = (context, _) =>
    {
        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        return ValueTask.CompletedTask;
    };

    public RateLimitPartition<string> GetPartition(HttpContext httpContext)
        => httpContext.Connection.RemoteIpAddress is { } address
            ? RateLimitPartition.GetTokenBucketLimiter(address.ToString(), _ => Bucket())
            : RateLimitPartition.GetNoLimiter(string.Empty);

    private TokenBucketRateLimiterOptions Bucket() => new()
    {
        TokenLimit = options.TokenLimit,
        TokensPerPeriod = options.TokensPerPeriod,
        ReplenishmentPeriod = options.ReplenishmentPeriod,
        QueueLimit = 0,
        AutoReplenishment = true,
    };
}
