# eWatson.Passkeys

Passkey (WebAuthn) sign-in for .NET: registration of passkeys and sign-in with them. Built on
[Fido2](https://github.com/passwordless-lib/fido2-net-lib) (MIT). Errors are `Result` and `ResultError` of
[eWatson.Primitives](https://github.com/e-Watson-dot-ua/eWatson).

## What's Included

- **eWatson.Passkeys** - the ceremonies, without ASP.NET Core: `AddPasskeys`, `IPasskeyRegistration`,
  `IPasskeySignIn`, one-time registration codes (`RegistrationCode`); the application implements the storage
  of passkeys (`IPasskeyStore`).
- **eWatson.Passkeys.AspNetCore** - for ASP.NET Core: the access token and its cookie (`AddPasskeyToken`),
  authentication by the cookie with a check of the open session on every request
  (`AddPasskeyAuthentication`; the application implements `IPasskeySessions`), a rate limit for passkey
  requests (`AddPasskeyRateLimit`), ready endpoints for registration, sign-in and sign-out
  (`MapPasskeyEndpoints`; the application implements `IPasskeyAccounts`), and a browser script for those
  endpoints, served from the package (`MapPasskeyScript`).

All packages of this repository share one version.

The packages target `net10.0` only.

## What the Library Does and Does Not Do

The library runs the two steps of each ceremony and verifies the answer of the device: challenge, domain,
origin, flags, signature, counter, owner. It stores nothing. The application keeps its users, stores the
passkeys, stores the counter after a sign-in and opens its own session: in its own transaction, with its own
audit. `eWatson.Passkeys.AspNetCore` issues the token for that session and asks the application, on every
request, whether it is still open; the sessions themselves stay with the application.

- A passkey is bound to one domain. A library shares code, not the sign-in: each application has its own
  registration.
- Pending ceremonies (between the two steps) are kept in memory: one server; a restart means the user starts
  again. Each lives 5 minutes, is handed out once, and at most 10,000 are kept (the oldest gives way).
- Synced passkeys (iCloud, Google) are allowed: phones have no other kind. No attestation and no metadata
  service: nothing is downloaded, it works on a closed network.

## Building

```bash
# Windows
.\build-package.ps1

# Linux/Mac
./build-package.sh
```

The packages are in `./nupkgs`. `eWatson.Primitives` is taken from `packages/` (see `nuget.config`): the
build works offline and needs no other repository.

## Sample

[`samples/eWatson.Passkeys.Sample`](samples/eWatson.Passkeys.Sample/README.md): a small application that signs
in with passkeys only, on the ready endpoints and the browser script, with everything in memory. Run it with
`dotnet run --project samples/eWatson.Passkeys.Sample --launch-profile http`.

## Usage

### Registration

```csharp
services.AddScoped<IPasskeyStore, MyPasskeyStore>();
services.AddPasskeys(o =>
{
    o.ServerDomain = "example.com";             // lowercase, no scheme or port; "localhost" in development
    o.ServerName = "Example";                   // the browser may show it while registering
    o.Origins.Add("https://example.com");       // exactly as the browser sends it
});
```

Wrong settings fail in `AddPasskeys`, at start-up (`GuardException`), not at the first sign-in.

### Storage

```csharp
public sealed class MyPasskeyStore(MyDb db) : IPasskeyStore
{
    // Any passkey, also a revoked one: a credential id is never registered twice.
    public Task<bool> ExistsAsync(byte[] credentialId, CancellationToken ct) =>
        db.Passkeys.AnyAsync(p => p.CredentialId == credentialId, ct);

    // Revoked: null, the sign-in is rejected as for an unknown passkey.
    public async Task<StoredPasskey?> FindActiveAsync(byte[] credentialId, CancellationToken ct) =>
        await db.Passkeys.FirstOrDefaultAsync(p => p.CredentialId == credentialId && p.RevokedAt == null, ct)
            is { } p
            ? new StoredPasskey(p.Id, p.UserId, p.CredentialId, p.PublicKey, p.SignCount)
            : null;
}
```

Keep a unique index on the credential id: two registrations can run at once.

### Registering a Passkey

```csharp
// Step 1: the application has decided that this user may register.
PasskeyChallenge challenge = registration.Begin(new PasskeyRegistrationRequest(user.Id, user.Name));
// Send challenge.OptionsJson to navigator.credentials.create(); keep challenge.CeremonyId.

// Step 2: the answer of the browser, as JSON.
Result<VerifiedRegistration> result = await registration.CompleteAsync(ceremonyId, responseJson, ct);
if (result.IsSuccess)
{
    // Store result.Value.Passkey.
}
```

`PasskeyRegistrationRequest.ServerName` sets the server name of one registration, for example in the user's
language. `Reference` is an id of your own (such as a one-time code) that comes back in
`VerifiedRegistration.Reference`.

### One-Time Registration Codes

A code lets a user register a passkey without signing in: the first administrator, or after a lost passkey.
The library makes, shows, reads and hashes codes; how long a code is valid, where it is stored and which
codes still work, the application decides.

```csharp
// Issue: show the code once, store only its hash.
RegistrationCode code = RegistrationCode.Generate();
await db.AddCodeAsync(user.Id, code.Hash, expiresAt: now.AddHours(24), ct);
return code.Display;                            // "K7MX-Q2PD-4RHW"

// Use: find the stored code by the hash of what was typed.
var stored = await db.FindValidCodeAsync(RegistrationCode.HashOf(typed), now, ct);
if (stored is not null)
{
    PasskeyChallenge challenge = registration.Begin(
        new PasskeyRegistrationRequest(stored.UserId, userName) { Reference = stored.Id });
    // After CompleteAsync: mark the code with VerifiedRegistration.Reference used, in the same transaction
    // that stores the passkey; if it was used meanwhile, store nothing.
}
```

- 12 characters without look-alikes (no `0 O 1 I L U`), about 59 bits from a cryptographic generator.
- Typed back, case, spaces and dashes do not matter, and Cyrillic look-alikes (`К`, `М`, `Х` and others)
  count as Latin.
- `Hash` is SHA-256 of the code. It never changes between versions, so codes already issued keep working.
- `ToString()` never shows the code.

### Signing In

```csharp
// Step 1: nobody types a name, the device offers its own passkeys.
PasskeyChallenge challenge = signIn.Begin();
// Send challenge.OptionsJson to navigator.credentials.get(); keep challenge.CeremonyId.

// Step 2.
Result<VerifiedSignIn> result = await signIn.CompleteAsync(ceremonyId, responseJson, ct);
if (result.IsSuccess)
{
    var (userId, passkeyId, signCount) = result.Value;
    // signCount 0: the device keeps no counter (synced passkeys), nothing to store.
    // Otherwise store it only if it is above the stored one, in one statement; if it is not,
    // the same answer was used twice at once: reject the sign-in.
    // Then open your session for userId.
}
```

`signIn.ReadCredentialId(responseJson)` reads which passkey an answer presents, without verifying it: for
example to record whose passkey a failed sign-in showed. It is never proof of who sent it.

### Errors

Expected failures are `ResultError`s with `ErrorKind.Validation` and a stable code. Choose the text for the
user by the code; the reason of a rejection is only in the log.

The message of an error is a text for the user, in English or Ukrainian: in the current UI culture at the
moment the error is read (`CultureInfo.CurrentUICulture`), Ukrainian for `uk` and `uk-UA`, English for any
other. The library does not choose the language; set it per request, for example with
`app.UseRequestLocalization(...)`. The messages of wrong settings (`GuardException`, at start-up) are for the
developer and always English.

| Code | Meaning |
| --- | --- |
| `passkeys.registration.expired` | The registration is unknown, already answered or older than 5 minutes: start again. |
| `passkeys.registration.invalid` | The answer of the device was rejected. |
| `passkeys.signin.expired` | The sign-in is unknown, already answered or older than 5 minutes: start again. |
| `passkeys.signin.invalid` | The answer was rejected, or its passkey is unknown or revoked. |

## ASP.NET Core

`eWatson.Passkeys.AspNetCore` turns a verified sign-in into an access token in a cookie and authenticates
every request by it.

### Registration

```csharp
builder.Services.AddPasskeyToken(o =>
{
    o.SigningKey = Convert.FromBase64String(builder.Configuration["Token:SigningKey"]!); // secret, >= 256 bits
    o.Issuer = "my-app";
    o.Audience = "my-app";
    o.Lifetime = TimeSpan.FromHours(12);          // the default; no refresh, then sign in again
    o.CookieName = "__Host-my-app-token";          // must start with __Host-
});
builder.Services.AddPasskeyAuthentication();     // JwtBearer, the default scheme
builder.Services.AddScoped<IPasskeySessions, MySessions>();
builder.Services.AddPasskeyRateLimit();           // 10 at once, then 1 every 6 seconds, per address

app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
```

### Sessions

The application keeps its sessions. Every request asks whether the token's session is still open, in a
scope of its own, so a database connection goes back to the pool at once:

```csharp
public sealed class MySessions(MyDb db) : IPasskeySessions
{
    public async Task<IReadOnlyList<Claim>?> FindActiveAsync(PasskeySession session, CancellationToken ct)
    {
        // Open: not signed out, passkey not revoked, the user still exists.
        var role = await db.FindRoleOfOpenSessionAsync(session.SessionId, session.UserId, ct);
        return role is null ? null : [new Claim(ClaimTypes.Role, role)];
    }
}
```

`null` means not open: the request is not authenticated (401). The claims returned are added to the user;
the token itself carries only `sub` (user), `passkey` and `jti` (session). Any other claim in a token was
written by someone who has the key, and is removed.

### Signing In and Out

```csharp
// After signIn.CompleteAsync succeeded and the application opened its session:
PasskeyAccessToken token = issuer.Issue(new PasskeySession(sessionId, userId, passkeyId));
cookie.Append(httpContext.Response, token);   // PasskeyTokenIssuer and PasskeyTokenCookie from DI

// Sign-out: close the session in the application, then
cookie.Delete(httpContext.Response);
```

The token is read only from the cookie, never from the `Authorization` header. The cookie is HttpOnly,
Secure and SameSite=Strict; browsers count `http://localhost` as secure, so development works.

### Rate Limit and Long Requests

Put the policy on the passkey endpoints; the limit is per client address, so a flood from one machine does
not lock out the others. Behind a proxy, set up forwarded headers so the address is the client's.

```csharp
app.MapPost("/auth/passkeys/sign-in", SignIn).RequireRateLimiting(PasskeyRateLimit.Policy);
```

A request that stays open long, such as an event stream, was authenticated only at its start. Ask again
from time to time with `PasskeySessionCheck` (from DI):

```csharp
if (!await sessionCheck.IsStillOpenAsync(httpContext.User, ct))
{
    // The token expired or the session was closed: end the stream.
}
```

### Ready Endpoints

Instead of writing the endpoints above yourself, map the ready ones. They need everything from
[Registration](#registration-1) above, `AddPasskeys` and one more class of the application:

```csharp
builder.Services.AddScoped<IPasskeyAccounts, MyAccounts>();

app.MapPasskeyEndpoints("/auth/passkeys");        // after UseAuthentication, UseAuthorization
```

| `POST` under the prefix | Who | Body | Success |
| --- | --- | --- | --- |
| `registration/options` | anyone | the application's own, may be empty | 200 `{ ceremonyId, options }` |
| `registration` | anyone | `{ ceremonyId, response }` | 204 |
| `sign-in/options` | anyone | none | 200 `{ ceremonyId, options }` |
| `sign-in` | anyone | `{ ceremonyId, response }` | 204 and the token cookie |
| `sign-out` | signed in | none | 204, the cookie removed |

`options` goes to `navigator.credentials.create()` or `get()`; `response` is what that call gave, as JSON.
All five are rate limited (`PasskeyRateLimit.Policy`). `MapPasskeyEndpoints` returns the group, for more
conventions of the application.

The application decides and stores; the library opens no transaction, each call is one operation of the
application:

```csharp
public sealed class MyAccounts(MyDb db) : IPasskeyAccounts
{
    // Who registers: a one-time code in the body, or the signed-in user adding a passkey.
    public async Task<Result<PasskeyRegistrationRequest>> FindRegistrantAsync(
        PasskeyRegistrant registrant, CancellationToken ct) => ...;

    public async Task<Result> StoreAsync(VerifiedRegistration registration, CancellationToken ct) => ...;

    // Store the counter, open the session; the endpoint then issues the token.
    public async Task<Result<PasskeySession>> OpenSessionAsync(
        VerifiedSignIn signIn, PasskeyClient client, CancellationToken ct) => ...;

    public async Task<Result> EndSessionAsync(PasskeySession session, CancellationToken ct) => ...;

    // Optional: does nothing unless implemented.
    public async Task OnSignInFailedAsync(PasskeySignInFailure failure, CancellationToken ct) => ...;
}
```

`PasskeyRegistrant.Body` is the request body as sent (`Undefined` when empty or not JSON); keep a one-time
code out of logs. `OnSignInFailedAsync` is called when the ceremony or the application rejects a sign-in,
with the credential id the answer showed (not verified) and the client's address and User-Agent.

Failures are ProblemDetails with the error's text as `title` (in the request's language, see [Errors](#errors))
and its code as `code`: the codes in [Errors](#errors) with 400, and the application's own with the status
of their kind (`Validation` 400, `Unauthorized` 401, `Forbidden` 403, `NotFound` 404, `Conflict` 409,
`Internal` 500).

### Browser Script

The page's half of the ready endpoints: an ES module without dependencies and without a build step, served
from the package itself, so nothing is loaded from elsewhere.

```csharp
app.MapPasskeyScript("/passkeys.js");             // GET, open to anyone, not rate limited
```

```html
<button id="sign-in">Sign in with a passkey</button>
<script type="module">
  import { register, signIn, signOut, PasskeyError } from '/passkeys.js';

  const texts = {
    'passkeys.unsupported': 'This browser cannot use passkeys.',
    'passkeys.offline': 'No connection to the server.',
  };

  document.getElementById('sign-in').onclick = async () => {
    try {
      await signIn('/auth/passkeys');           // the prefix of MapPasskeyEndpoints
      location.href = '/';                      // the token cookie is set
    } catch (error) {
      if (!(error instanceof PasskeyError)) throw error;
      if (error.code !== 'passkeys.cancelled') {
        alert(texts[error.code] ?? (error.title || 'Sign-in failed.'));
      }
    }
  };

  // Registration with a one-time code; the body goes to FindRegistrantAsync as it is:
  //   await register('/auth/passkeys', { code });
  // A signed-in user adding a passkey sends no body: await register('/auth/passkeys');
  // await signOut('/auth/passkeys');
</script>
```

| Function | Does |
| --- | --- |
| `register(prefix, body?)` | Options for the user the application finds by `body`, the system prompt, the passkey stored. Does not sign in. |
| `signIn(prefix)` | The device offers its own passkeys; the server sets the token cookie. |
| `signOut(prefix)` | The server ends the session and removes the cookie. Needs no passkey support. |

Each resolves on success and otherwise rejects with a `PasskeyError`: `code` (stable, choose the text by it),
`status` (HTTP status, 0 when the server did not answer) and `title` (the server's text, empty for the
script's own codes). Its codes are the server's (see [Errors](#errors) and the application's own) and these:

| Code | Meaning |
| --- | --- |
| `passkeys.unsupported` | No passkeys in this browser (old, or the page is not secure), or the device gave no answer. Checked before the server is asked. |
| `passkeys.cancelled` | The user closed the prompt, or it timed out. Usually nothing to show. |
| `passkeys.exists` | Registration: this device already holds a passkey of this user. |
| `passkeys.offline` | No connection to the server. |
| `passkeys.failed` | Any other failure of the device, or an answer of the server that is no ProblemDetails (a proxy's page). |

The script also exports its conversions between the server's JSON (binary fields in base64url) and what
`navigator.credentials` takes and gives: `creationOptionsFromJson`, `requestOptionsFromJson`,
`registrationToJson`, `signInToJson`, `fromBase64Url`, `toBase64Url`. They are for a page that runs the
ceremony itself; with the functions above it never needs them.

The script is cached with an ETag and `Cache-Control: no-cache`: the browser asks every time and gets 304 until
the package changes, so a new version is used at once.

#### TypeScript

The types of the script are in
[`src/eWatson.Passkeys.AspNetCore/Scripts/passkeys.d.ts`](src/eWatson.Passkeys.AspNetCore/Scripts/passkeys.d.ts),
not in the package: copy the file beside the page's code, and copy it again when you take a new version. It
needs the DOM library of TypeScript (`"lib": ["dom", …]`) for the WebAuthn JSON types. The script stays on the
server and is loaded at run time, typed by the copied file:

```ts
type PasskeyScript = typeof import('./passkeys');

// The path given to MapPasskeyScript. A string variable, so the bundler leaves the import to the browser.
const scriptUrl: string = '/passkeys.js';

export async function signInWithPasskey(): Promise<void> {
  const { signIn, PasskeyError } = (await import(scriptUrl)) as PasskeyScript;
  try {
    await signIn('/auth/passkeys');
  } catch (error) {
    if (error instanceof PasskeyError && error.code === 'passkeys.cancelled') return;
    throw error;
  }
}
```

`PasskeyError.code` suggests the script's own codes (`PasskeyScriptCode`) and takes any other string: the
server's codes, the application's included. A test of the repository checks that the types and the script
declare the same exports.

## Versioning

[Semantic Versioning 2.0](https://semver.org). All packages of this repository share one version
(`Directory.Build.props`).

- **Until 1.0.0: previews** `1.0.0-preview.N`. The API may still change; a breaking change only raises N and
  is described in `CHANGELOG.md`.
- **Every build another project gets has its own number.** Never rebuild a version with other content:
  NuGet caches a package by its version, and the other project would silently keep the old content.
- **1.0.0 is released when** (author 2026-12-18):
  - the core and `eWatson.Passkeys.AspNetCore` are done (token and cookie, session check, rate limit,
    endpoints, browser script; one-time registration codes are done);
  - Tertia signs in through the library only, with no sign-in code of its own;
  - Tertia has used it for several weeks without a change of the API;
  - this README describes everything the packages contain.
- **From 1.0.0**, a breaking change needs a new major version.
- **A release:** one commit `chore: Release X.Y.Z` (the version in `Directory.Build.props`, the date in
  `CHANGELOG.md`), the tag `vX.Y.Z` on it, `build-package.ps1`, then the packages are copied to the projects
  that use them.

## Licence

MIT, see [LICENSE](LICENSE).
