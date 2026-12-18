using System.Runtime.CompilerServices;
using System.Text;
using eWatson.Passkeys.AspNetCore.Extensions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Shouldly;

namespace eWatson.Passkeys.AspNetCore.Tests;

public sealed class PasskeyScriptTests
{
    // The embedded copy is the file of the repository, line endings aside (git may change them).
    [Fact]
    public void Content_IsTheScriptOfTheRepository()
    {
        var embedded = Text(PasskeyScript.Content);

        embedded.ShouldBe(Text(File.ReadAllBytes(ScriptPath())));
        embedded.ShouldContain("export async function signIn(");
    }

    [Fact]
    public async Task Serve_TheScriptAsJavaScriptWithItsTag()
    {
        var http = Http();

        await PasskeyScript.ServeAsync(http);

        http.Response.StatusCode.ShouldBe(StatusCodes.Status200OK);
        http.Response.ContentType.ShouldBe("text/javascript; charset=utf-8");
        http.Response.ContentLength.ShouldBe(PasskeyScript.Content.Length);
        http.Response.Headers.ETag.ToString().ShouldBe(PasskeyScript.ETag.ToString());
        http.Response.Headers.CacheControl.ToString().ShouldBe("no-cache");
        http.Response.Headers.XContentTypeOptions.ToString().ShouldBe("nosniff");
        Body(http).ShouldBe(PasskeyScript.Content);
    }

    // The browser already has this version: 304, no body, the same tag.
    [Fact]
    public async Task Serve_SameTag_304WithoutBody()
    {
        var http = Http();
        http.Request.Headers.IfNoneMatch = PasskeyScript.ETag.ToString();

        await PasskeyScript.ServeAsync(http);

        http.Response.StatusCode.ShouldBe(StatusCodes.Status304NotModified);
        Body(http).ShouldBeEmpty();
        http.Response.Headers.ETag.ToString().ShouldBe(PasskeyScript.ETag.ToString());
    }

    // An older version in the browser: the new one in full.
    [Fact]
    public async Task Serve_OtherTag_200WithBody()
    {
        var http = Http();
        http.Request.Headers.IfNoneMatch = "\"older\"";

        await PasskeyScript.ServeAsync(http);

        http.Response.StatusCode.ShouldBe(StatusCodes.Status200OK);
        Body(http).ShouldBe(PasskeyScript.Content);
    }

    [Fact]
    public async Task Map_GetAtThePath_AnonymousAndNotRateLimited()
    {
        var builder = WebApplication.CreateSlimBuilder();
        await using var app = builder.Build();

        app.MapPasskeyScript("/passkeys.js");

        var endpoint = ((IEndpointRouteBuilder)app).DataSources.SelectMany(d => d.Endpoints)
            .OfType<RouteEndpoint>().ShouldHaveSingleItem();
        endpoint.RoutePattern.RawText.ShouldBe("/passkeys.js");
        endpoint.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods.ShouldBe(["GET"]);
        endpoint.Metadata.GetMetadata<IAllowAnonymous>().ShouldNotBeNull();
        endpoint.Metadata.GetMetadata<EnableRateLimitingAttribute>().ShouldBeNull();
    }

    private static DefaultHttpContext Http()
    {
        var http = new DefaultHttpContext();
        http.Response.Body = new MemoryStream();
        return http;
    }

    private static byte[] Body(HttpContext http) => ((MemoryStream)http.Response.Body).ToArray();

    private static string Text(byte[] content) => Encoding.UTF8.GetString(content).ReplaceLineEndings("\n");

    // tests/eWatson.Passkeys.AspNetCore.Tests/ → src/eWatson.Passkeys.AspNetCore/Scripts/passkeys.js
    private static string ScriptPath([CallerFilePath] string here = "") => Path.Combine(
        Path.GetDirectoryName(here)!, "..", "..", "src", "eWatson.Passkeys.AspNetCore", "Scripts", "passkeys.js");
}
