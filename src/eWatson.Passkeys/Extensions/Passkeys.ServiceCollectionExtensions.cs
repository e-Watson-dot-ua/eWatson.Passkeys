using eWatson.Passkeys.Ceremonies;
using eWatson.Passkeys.Registration;
using eWatson.Passkeys.SignIn;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace eWatson.Passkeys.Extensions;

/// <summary>
/// Extension methods for registering passkeys in an <see cref="IServiceCollection"/>.
/// </summary>
public static class PasskeysServiceCollectionExtensions
{
    /// <summary>
    /// Registers passkey ceremonies. Wrong settings fail here, at start-up.
    /// The application registers its own <see cref="IPasskeyStore"/>.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">Sets the server domain, its name and the allowed origins.</param>
    /// <returns>The same <see cref="IServiceCollection"/> instance for chaining.</returns>
    /// <exception cref="eWatson.Primitives.Guards.Exceptions.GuardException">
    /// Thrown when a setting is missing or not valid.
    /// </exception>
    public static IServiceCollection AddPasskeys(
        this IServiceCollection services,
        Action<PasskeyOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        var options = new PasskeyOptions();
        configure(options);
        options.Validate();

        services.AddSingleton(options);
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<PendingCeremonies>();
        services.AddSingleton<PasskeyServer>();
        services.AddScoped<IPasskeyRegistration, PasskeyRegistration>();
        services.AddScoped<IPasskeySignIn, PasskeySignIn>();
        return services;
    }
}
