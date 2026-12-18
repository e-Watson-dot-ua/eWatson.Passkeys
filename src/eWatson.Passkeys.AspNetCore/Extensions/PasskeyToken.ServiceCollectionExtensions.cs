using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace eWatson.Passkeys.AspNetCore.Extensions;

/// <summary>
/// Extension methods for registering the passkey access token in an <see cref="IServiceCollection"/>.
/// </summary>
public static class PasskeyTokenServiceCollectionExtensions
{
    /// <summary>
    /// Registers the token settings, <see cref="PasskeyTokenIssuer"/> and <see cref="PasskeyTokenCookie"/>.
    /// Wrong settings fail here, at start-up.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">Sets the signing key, issuer, audience, lifetime and cookie name.</param>
    /// <returns>The same <see cref="IServiceCollection"/> instance for chaining.</returns>
    /// <exception cref="eWatson.Primitives.Guards.Exceptions.GuardException">
    /// Thrown when a setting is missing or not valid.
    /// </exception>
    public static IServiceCollection AddPasskeyToken(
        this IServiceCollection services,
        Action<PasskeyTokenOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        var options = new PasskeyTokenOptions();
        configure(options);
        options.Validate();

        services.AddSingleton(options);
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<PasskeyTokenIssuer>();
        services.AddSingleton<PasskeyTokenCookie>();
        return services;
    }
}
