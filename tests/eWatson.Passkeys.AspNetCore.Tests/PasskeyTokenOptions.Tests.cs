using eWatson.Passkeys.AspNetCore.Extensions;
using eWatson.Primitives.Guards.Exceptions;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace eWatson.Passkeys.AspNetCore.Tests;

public sealed class PasskeyTokenOptionsTests
{
    private static readonly byte[] Key = [.. Enumerable.Range(1, PasskeyTokenOptions.MinimumKeyBytes).Select(i => (byte)i)];

    [Fact]
    public void AddPasskeyToken_ValidSettings_RegistersThem()
    {
        var options = Register(o =>
        {
            o.CookieName = "__Host-example-token";
            o.Lifetime = TimeSpan.FromHours(8);
        });

        options.SigningKey.ShouldBe(Key);
        options.Issuer.ShouldBe("example");
        options.Audience.ShouldBe("example");
        options.Lifetime.ShouldBe(TimeSpan.FromHours(8));
        options.CookieName.ShouldBe("__Host-example-token");
    }

    [Fact]
    public void AddPasskeyToken_Defaults_TwelveHoursAndHostCookie()
    {
        var options = Register(_ => { });

        options.Lifetime.ShouldBe(TimeSpan.FromHours(12));
        options.CookieName.ShouldBe("__Host-passkeys-token");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(31)]
    public void AddPasskeyToken_ShortKey_Throws(int length)
        => ShouldFail("at least 256 bits", o => o.SigningKey = Key[..length]);

    // A key that reaches a log is a leak: the message names the length only.
    [Fact]
    public void AddPasskeyToken_ShortKey_MessageDoesNotShowTheKey()
    {
        var key = Key[..31];

        var message = Should.Throw<GuardException>(() => Register(o => o.SigningKey = key)).Message;

        message.ShouldNotContain(Convert.ToBase64String(key));
        message.ShouldNotContain(Convert.ToHexString(key), Case.Insensitive);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public void AddPasskeyToken_NoIssuer_Throws(string? issuer)
        => ShouldFail("Issuer", o => o.Issuer = issuer!);

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public void AddPasskeyToken_NoAudience_Throws(string? audience)
        => ShouldFail("Audience", o => o.Audience = audience!);

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void AddPasskeyToken_LifetimeNotPositive_Throws(int minutes)
        => ShouldFail("Lifetime", o => o.Lifetime = TimeSpan.FromMinutes(minutes));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("passkeys-token")]
    [InlineData("__Secure-passkeys-token")]
    [InlineData("__host-passkeys-token")]
    [InlineData("__Host-")]
    [InlineData("__Host-passkeys token")]
    [InlineData("__Host-passkeys;token")]
    [InlineData("__Host-passkeys=token")]
    [InlineData("__Host-ключ")]
    public void AddPasskeyToken_CookieNameNotHostToken_Throws(string? name)
        => ShouldFail("CookieName", o => o.CookieName = name!);

    private static void ShouldFail(string expected, Action<PasskeyTokenOptions> change)
        => Should.Throw<GuardException>(() => Register(change)).Message.ShouldContain(expected);

    // Valid settings first, then the change under test.
    private static PasskeyTokenOptions Register(Action<PasskeyTokenOptions> change)
    {
        var services = new ServiceCollection();
        services.AddPasskeyToken(o =>
        {
            o.SigningKey = Key;
            o.Issuer = "example";
            o.Audience = "example";
            change(o);
        });

        using var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<PasskeyTokenOptions>();
    }
}
