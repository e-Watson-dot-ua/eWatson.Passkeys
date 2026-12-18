using System.Security.Cryptography;
using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;

namespace eWatson.Passkeys.AspNetCore;

/// <summary>
/// The browser script (<c>Scripts/passkeys.js</c>), embedded in the package and served by
/// <c>MapPasskeyScript</c>.
/// </summary>
internal static class PasskeyScript
{
    // Content: read once from the assembly, the same for the whole process.
    // ETag: SHA-256 of the content, so a new package version is a new tag.
    // Cache-Control no-cache: the browser keeps it but asks every time; a matching If-None-Match
    // gets 304 without the body. A new version is used at once, never a stale one.
    // nosniff: the browser runs it only as the JavaScript it is declared to be.

    public const string ResourceName = "eWatson.Passkeys.AspNetCore.passkeys.js";
    public const string ContentType = "text/javascript; charset=utf-8";

    private static readonly Lazy<(byte[] Content, EntityTagHeaderValue ETag)> _script = new(Load);

    public static byte[] Content => _script.Value.Content;

    public static EntityTagHeaderValue ETag => _script.Value.ETag;

    public static async Task ServeAsync(HttpContext http)
    {
        ArgumentNullException.ThrowIfNull(http);

        var (content, etag) = _script.Value;
        var response = http.Response;
        var headers = response.GetTypedHeaders();
        headers.ETag = etag;
        headers.CacheControl = new CacheControlHeaderValue { NoCache = true };
        response.Headers.XContentTypeOptions = "nosniff";

        if (Matches(http.Request, etag))
        {
            response.StatusCode = StatusCodes.Status304NotModified;
            return;
        }

        response.ContentType = ContentType;
        response.ContentLength = content.Length;
        await response.Body.WriteAsync(content, http.RequestAborted);
    }

    private static bool Matches(HttpRequest request, EntityTagHeaderValue etag) =>
        request.GetTypedHeaders().IfNoneMatch is { Count: > 0 } tags
        && tags.Any(tag => tag.Equals(EntityTagHeaderValue.Any) || tag.Compare(etag, useStrongComparison: false));

    private static (byte[], EntityTagHeaderValue) Load()
    {
        using var stream = typeof(PasskeyScript).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Resource '{ResourceName}' is missing from the assembly.");
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        var content = copy.ToArray();

        var hash = Convert.ToHexStringLower(SHA256.HashData(content));
        return (content, new EntityTagHeaderValue($"\"{hash}\""));
    }
}
