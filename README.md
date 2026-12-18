# eWatson.Passkeys

Passkey (WebAuthn) sign-in for .NET: registration of passkeys and sign-in with them. Built on
[Fido2](https://github.com/passwordless-lib/fido2-net-lib) (MIT). Errors are `Result` and `ResultError` of
[eWatson.Primitives](https://github.com/e-Watson-dot-ua/eWatson).

## What's Included

- **eWatson.Passkeys** - the ceremonies, without ASP.NET Core: `AddPasskeys`, `IPasskeyRegistration`,
  `IPasskeySignIn`, one-time registration codes (`RegistrationCode`); the application implements the storage
  of passkeys (`IPasskeyStore`).

Planned, in development: `eWatson.Passkeys.AspNetCore` (token and cookie, session check, rate limit, ready
endpoints, browser script). All packages of this repository share one version.

The package targets `net10.0` only.

## What the Library Does and Does Not Do

The library runs the two steps of each ceremony and verifies the answer of the device: challenge, domain,
origin, flags, signature, counter, owner. It stores nothing. The application keeps its users, stores the
passkeys, stores the counter after a sign-in and opens its own session: in its own transaction, with its own
audit.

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

| Code | Meaning |
| --- | --- |
| `passkeys.registration.expired` | The registration is unknown, already answered or older than 5 minutes: start again. |
| `passkeys.registration.invalid` | The answer of the device was rejected. |
| `passkeys.signin.expired` | The sign-in is unknown, already answered or older than 5 minutes: start again. |
| `passkeys.signin.invalid` | The answer was rejected, or its passkey is unknown or revoked. |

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
