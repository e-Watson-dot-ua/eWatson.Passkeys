using System.Net;

namespace eWatson.Passkeys.AspNetCore;

/// <summary>
/// Where a sign-in request came from, for the application's session or failure log.
/// </summary>
/// <param name="Address">
/// The client address of the connection; behind a proxy, the forwarded one if the application sets it
/// up. Null when unknown.
/// </param>
/// <param name="UserAgent">The User-Agent header; null when not sent.</param>
public sealed record PasskeyClient(IPAddress? Address, string? UserAgent);
