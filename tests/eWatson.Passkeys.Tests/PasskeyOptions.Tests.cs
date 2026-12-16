using eWatson.Passkeys.Extensions;
using eWatson.Passkeys.Tests.Fixtures;
using eWatson.Primitives.Guards.Exceptions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace eWatson.Passkeys.Tests;

public sealed class PasskeyOptionsTests
{
    [Fact]
    public void AddPasskeys_ValidSettings_RegistersThem()
    {
        var options = Register("example.com", "Example", "https://example.com", "https://app.example.com:8443");

        options.ServerDomain.ShouldBe("example.com");
        options.ServerName.ShouldBe("Example");
        options.Origins.ShouldBe(["https://example.com", "https://app.example.com:8443"]);
    }

    [Fact]
    public void AddPasskeys_SettingsFromConfiguration_AreRead()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Passkeys:ServerDomain"] = "localhost",
            ["Passkeys:ServerName"] = "Example",
            ["Passkeys:Origins:0"] = "http://localhost:4200",
            ["Passkeys:Origins:1"] = "http://localhost:5000",
        }).Build();
        var services = new ServiceCollection();

        services.AddPasskeys(o => configuration.GetSection("Passkeys").Bind(o));

        using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<PasskeyOptions>();
        options.ServerDomain.ShouldBe("localhost");
        options.Origins.ShouldBe(["http://localhost:4200", "http://localhost:5000"]);
    }

    [Fact]
    public void AddPasskeys_WithLogging_AllServicesCanBeCreated()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IPasskeyStore, FakePasskeyStore>();
        services.AddPasskeys(o =>
        {
            o.ServerDomain = "example.com";
            o.ServerName = "Example";
            o.Origins.Add("https://example.com");
        });

        Should.NotThrow(() => services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true,
        }).Dispose());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("https://example.com")]
    [InlineData("example.com:8443")]
    [InlineData("Example.com")]
    [InlineData("приклад.укр")]
    [InlineData("192.168.0.1")]
    public void AddPasskeys_InvalidDomain_Throws(string? domain)
        => ShouldFail("ServerDomain", domain!, "Example", "https://example.com");

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public void AddPasskeys_NoServerName_Throws(string? name)
        => ShouldFail("ServerName", "example.com", name!, "https://example.com");

    [Fact]
    public void AddPasskeys_NoOrigins_Throws()
        => ShouldFail("Origins", "example.com", "Example");

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("example.com")]
    [InlineData("https://example.com/")]
    [InlineData("https://example.com/app")]
    [InlineData("https://example.com:443")]
    [InlineData("https://Example.com")]
    [InlineData("http://example.com")]
    [InlineData("ftp://example.com")]
    public void AddPasskeys_OriginNotAsBrowserSendsIt_Throws(string? origin)
        => ShouldFail("is not valid", "example.com", "Example", origin!);

    [Theory]
    [InlineData("https://other.com")]
    [InlineData("https://badexample.com")]
    [InlineData("https://example.com.other.com")]
    public void AddPasskeys_OriginOfAnotherDomain_Throws(string origin)
        => ShouldFail("does not belong", "example.com", "Example", "https://example.com", origin);

    private static void ShouldFail(string expected, string domain, string name, params string[] origins)
        => Should.Throw<GuardException>(() => Register(domain, name, origins)).Message.ShouldContain(expected);

    private static PasskeyOptions Register(string domain, string name, params string[] origins)
    {
        var services = new ServiceCollection();
        services.AddPasskeys(o =>
        {
            o.ServerDomain = domain;
            o.ServerName = name;
            foreach (var origin in origins)
            {
                o.Origins.Add(origin);
            }
        });

        using var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<PasskeyOptions>();
    }
}
