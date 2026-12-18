using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace eWatson.Passkeys.AspNetCore.Extensions;

/// <summary>
/// Extension methods for registering the passkey rate limit in an <see cref="IServiceCollection"/>.
/// </summary>
public static class PasskeyRateLimitServiceCollectionExtensions
{
    /// <summary>
    /// Registers the rate limit policy <see cref="PasskeyRateLimit.Policy"/>: a token bucket per client
    /// address, 429 when it is empty. Wrong settings fail here, at start-up.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">Changes the defaults (10 requests at once, then 1 every 6 seconds).</param>
    /// <returns>The same <see cref="IServiceCollection"/> instance for chaining.</returns>
    /// <exception cref="eWatson.Primitives.Guards.Exceptions.GuardException">
    /// Thrown when a setting is not valid.
    /// </exception>
    public static IServiceCollection AddPasskeyRateLimit(
        this IServiceCollection services,
        Action<PasskeyRateLimitOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        var options = new PasskeyRateLimitOptions();
        configure?.Invoke(options);
        options.Validate();

        services.AddSingleton(options);
        services.AddRateLimiter(limiter =>
            limiter.AddPolicy<string, PasskeyRateLimitPolicy>(PasskeyRateLimit.Policy));
        return services;
    }
}
