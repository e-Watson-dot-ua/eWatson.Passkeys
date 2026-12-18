using eWatson.Passkeys.AspNetCore.Extensions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Net.Http.Headers;
using Shouldly;

namespace eWatson.Passkeys.AspNetCore.Tests;

public sealed class PasskeyTokenCookieTests
{
    private const string Name = "__Host-example-token";
    private static readonly DateTimeOffset ExpiresAt = new(2026, 12, 18, 22, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Append_WritesTokenWithAllAttributes()
    {
        var http = new DefaultHttpContext();

        Cookie().Append(http.Response, new PasskeyAccessToken("token-value", ExpiresAt));

        var cookie = SetCookie(http);
        cookie.Name.ToString().ShouldBe(Name);
        cookie.Value.ToString().ShouldBe("token-value");
        cookie.HttpOnly.ShouldBeTrue();
        cookie.Secure.ShouldBeTrue();
        cookie.SameSite.ShouldBe(Microsoft.Net.Http.Headers.SameSiteMode.Strict);
        cookie.Path.ToString().ShouldBe("/");
        cookie.Domain.HasValue.ShouldBeFalse();
        cookie.Expires.ShouldBe(ExpiresAt);
    }

    // Same name and attributes as written, expiry in the past: the browser removes it.
    [Fact]
    public void Delete_SameNameAndAttributesExpiredInThePast()
    {
        var http = new DefaultHttpContext();

        Cookie().Delete(http.Response);

        var cookie = SetCookie(http);
        cookie.Name.ToString().ShouldBe(Name);
        cookie.Value.ToString().ShouldBeEmpty();
        cookie.HttpOnly.ShouldBeTrue();
        cookie.Secure.ShouldBeTrue();
        cookie.SameSite.ShouldBe(Microsoft.Net.Http.Headers.SameSiteMode.Strict);
        cookie.Path.ToString().ShouldBe("/");
        cookie.Domain.HasValue.ShouldBeFalse();
        cookie.Expires!.Value.ShouldBeLessThan(DateTimeOffset.UtcNow);
    }

    [Fact]
    public void Read_CookieWithToken_ReturnsIt()
        => Cookie().Read(Request($"{Name}=token-value")).ShouldBe("token-value");

    [Theory]
    [InlineData(null)]
    [InlineData($"{Name}=")]
    [InlineData("__Host-other-token=token-value")]
    public void Read_NoCookieEmptyOrAnotherName_ReturnsNull(string? header)
        => Cookie().Read(Request(header)).ShouldBeNull();

    private static HttpRequest Request(string? cookieHeader)
    {
        var http = new DefaultHttpContext();
        if (cookieHeader is not null)
        {
            http.Request.Headers.Cookie = cookieHeader;
        }

        return http.Request;
    }

    private static SetCookieHeaderValue SetCookie(DefaultHttpContext http)
        => SetCookieHeaderValue.Parse(http.Response.Headers.SetCookie.ShouldHaveSingleItem());

    private static PasskeyTokenCookie Cookie()
    {
        var services = new ServiceCollection();
        services.AddPasskeyToken(o =>
        {
            o.SigningKey = [.. Enumerable.Range(1, 32).Select(i => (byte)i)];
            o.Issuer = "example";
            o.Audience = "example";
            o.CookieName = Name;
        });

        return services.BuildServiceProvider().GetRequiredService<PasskeyTokenCookie>();
    }
}
