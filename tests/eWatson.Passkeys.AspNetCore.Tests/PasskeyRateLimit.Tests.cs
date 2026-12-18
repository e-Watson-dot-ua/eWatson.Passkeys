using System.Net;
using eWatson.Passkeys.AspNetCore.Extensions;
using eWatson.Primitives.Guards.Exceptions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace eWatson.Passkeys.AspNetCore.Tests;

public sealed class PasskeyRateLimitTests
{
    private static readonly IPAddress First = IPAddress.Parse("10.0.0.1");
    private static readonly IPAddress Second = IPAddress.Parse("10.0.0.2");

    // Through the real middleware: 10 at once pass, the 11th gets 429.
    [Fact]
    public async Task Middleware_ElevenRequestsFromOneAddress_TheLastGets429()
    {
        await using var provider = Services();
        var app = Pipeline(provider);

        var statuses = new List<int>();
        for (var i = 0; i < 11; i++)
        {
            statuses.Add(await Send(app, provider, First));
        }

        statuses.Take(10).ShouldAllBe(status => status == StatusCodes.Status200OK);
        statuses[10].ShouldBe(StatusCodes.Status429TooManyRequests);
    }

    // A flood from one machine does not lock out the others.
    [Fact]
    public async Task Middleware_AnotherAddress_HasItsOwnBucket()
    {
        await using var provider = Services(o => o.TokenLimit = 1);
        var app = Pipeline(provider);

        await Send(app, provider, First);
        (await Send(app, provider, First)).ShouldBe(StatusCodes.Status429TooManyRequests);

        (await Send(app, provider, Second)).ShouldBe(StatusCodes.Status200OK);
    }

    // In-memory test servers only: Kestrel always sets an address.
    [Fact]
    public async Task Middleware_NoAddress_NotLimited()
    {
        await using var provider = Services(o => o.TokenLimit = 1);
        var app = Pipeline(provider);

        for (var i = 0; i < 3; i++)
        {
            (await Send(app, provider, address: null)).ShouldBe(StatusCodes.Status200OK);
        }
    }

    [Fact]
    public void Partition_SameAddress_SameKey()
    {
        var policy = new PasskeyRateLimitPolicy(new PasskeyRateLimitOptions());

        policy.GetPartition(Http(First)).PartitionKey.ShouldBe("10.0.0.1");
        policy.GetPartition(Http(Second)).PartitionKey.ShouldBe("10.0.0.2");
    }

    [Fact]
    public void Defaults_TenAtOnceThenOneEverySixSeconds()
    {
        var options = new PasskeyRateLimitOptions();

        options.TokenLimit.ShouldBe(10);
        options.TokensPerPeriod.ShouldBe(1);
        options.ReplenishmentPeriod.ShouldBe(TimeSpan.FromSeconds(6));
    }

    [Theory]
    [InlineData(0, 1, 6, "TokenLimit")]
    [InlineData(10, 0, 6, "TokensPerPeriod")]
    [InlineData(10, 1, 0, "ReplenishmentPeriod")]
    [InlineData(10, 1, -1, "ReplenishmentPeriod")]
    public void AddPasskeyRateLimit_InvalidSetting_Throws(int limit, int perPeriod, int seconds, string expected)
        => Should.Throw<GuardException>(() => new ServiceCollection().AddPasskeyRateLimit(o =>
        {
            o.TokenLimit = limit;
            o.TokensPerPeriod = perPeriod;
            o.ReplenishmentPeriod = TimeSpan.FromSeconds(seconds);
        })).Message.ShouldContain(expected);

    private static async Task<int> Send(RequestDelegate app, IServiceProvider provider, IPAddress? address)
    {
        await using var scope = provider.CreateAsyncScope();
        var http = Http(address);
        http.RequestServices = scope.ServiceProvider;
        http.SetEndpoint(new Endpoint(
            _ => Task.CompletedTask,
            new EndpointMetadataCollection(new EnableRateLimitingAttribute(PasskeyRateLimit.Policy)),
            "passkeys"));

        await app(http);
        return http.Response.StatusCode;
    }

    private static DefaultHttpContext Http(IPAddress? address)
        => new() { Connection = { RemoteIpAddress = address } };

    private static RequestDelegate Pipeline(IServiceProvider provider)
    {
        var app = new ApplicationBuilder(provider);
        app.UseRateLimiter();
        app.Run(http =>
        {
            http.Response.StatusCode = StatusCodes.Status200OK;
            return Task.CompletedTask;
        });
        return app.Build();
    }

    private static ServiceProvider Services(Action<PasskeyRateLimitOptions>? configure = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddPasskeyRateLimit(configure);
        return services.BuildServiceProvider();
    }
}
