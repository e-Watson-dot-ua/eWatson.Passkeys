using System.Security.Claims;
using System.Text.Json;

namespace eWatson.Passkeys.AspNetCore;

/// <summary>
/// A request to register a passkey, as <see cref="IPasskeyAccounts.FindRegistrantAsync"/> gets it.
/// </summary>
/// <param name="User">The user of the request: signed in, or anonymous.</param>
/// <param name="Body">
/// The request body as sent, in the application's own shape (a one-time code, say). Undefined when
/// there is none.
/// </param>
public sealed record PasskeyRegistrant(ClaimsPrincipal User, JsonElement Body)
{
    /// <summary>Never shows the body: it may hold a one-time code, which must not reach a log.</summary>
    public override string ToString() => "PasskeyRegistrant(body hidden)";
}
