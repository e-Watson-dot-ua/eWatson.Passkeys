# Changelog

All packages of this repository share one version.

## 1.0.0-preview.6 (2026-12-19)

### Added

- The messages of `PasskeyErrors` in English and Ukrainian: read in the current UI culture each time an
  error is read, Ukrainian for `uk` and `uk-UA`, English for any other. The application sets the culture per
  request (request localization); the ProblemDetails `title` of the ready endpoints follows it. The package
  `eWatson.Passkeys` now carries `uk/eWatson.Passkeys.resources.dll`. Codes and English texts are unchanged.
- `Scripts/passkeys.d.ts`: TypeScript types of the browser script, in the repository (not in the package), for
  an application to copy; a test keeps them equal to the script's exports and codes.
- `samples/eWatson.Passkeys.Sample`: an application that signs in with passkeys only, on the ready endpoints
  and the browser script, everything in memory; instructions in English and Ukrainian. Not packed.

### Changed

- `PasskeyErrors` returns a new error on every read (it carries the text of the current culture); errors
  still compare equal by value.
- `build-package` runs the .NET tests too, and packs only the projects under `src/`.

## 1.0.0-preview.5 (2026-12-18)

### Added

- The browser script in `eWatson.Passkeys.AspNetCore`, for the endpoints of `MapPasskeyEndpoints`: a plain ES
  module without dependencies or a build step, embedded in the package. `eWatson.Passkeys` is unchanged.
- `MapPasskeyScript(path)`: serves the script with `GET`, open to anyone and not rate limited; ETag (SHA-256
  of the content), `Cache-Control: no-cache` and `nosniff`, 304 for a matching `If-None-Match`.
- The script exports `register(prefix, body)`, `signIn(prefix)` and `signOut(prefix)`, which reject with a
  `PasskeyError` (`code`, `status`, `title`): the server's code, or `passkeys.unsupported`,
  `passkeys.cancelled`, `passkeys.exists`, `passkeys.offline`, `passkeys.failed`. Also its conversions between
  the server's JSON (base64url) and `navigator.credentials`.
- `build-package` runs the script's tests (`node --test`) before packing: Node is needed to build.

## 1.0.0-preview.4 (2026-12-18)

### Added

- `MapPasskeyEndpoints(prefix)` in `eWatson.Passkeys.AspNetCore`: ready `POST` endpoints
  `registration/options`, `registration`, `sign-in/options`, `sign-in` (anonymous) and `sign-out` (signed in
  only), all with the rate limit policy `passkeys`. Sign-in sets the token cookie, sign-out removes it.
  `eWatson.Passkeys` is unchanged.
- `IPasskeyAccounts`, implemented by the application: `FindRegistrantAsync` (who registers, from the user and
  the body in the application's own shape), `StoreAsync`, `OpenSessionAsync`, `EndSessionAsync` and the
  optional `OnSignInFailedAsync`. The library opens no transaction.
- `PasskeyRegistrant`, `PasskeyClient`, `PasskeySignInFailure`; the wire records `PasskeyChallengeResponse`
  and `PasskeyAnswerRequest`. `PasskeyRegistrant` and `PasskeyAnswerRequest` hide the body and the answer in
  `ToString`.
- Failures of the endpoints are ProblemDetails with the error's text as `title` and its code as `code`; the
  status by the error's kind.

## 1.0.0-preview.3 (2026-12-18)

### Added

- The package `eWatson.Passkeys.AspNetCore`, for ASP.NET Core. `eWatson.Passkeys` is unchanged.
- `AddPasskeyToken` with `PasskeyTokenOptions`: signing key (at least 256 bits), issuer, audience, lifetime
  (12 hours by default) and the cookie name, which must start with `__Host-`; checked at start-up, a message
  never shows the key.
- `PasskeyTokenIssuer`: the access token (HMAC-SHA256) for a `PasskeySession`, with `sub` (user), `passkey`
  and `jti` (session) only; times in whole seconds. `PasskeyAccessToken` hides the token in `ToString`.
- `PasskeyTokenCookie`: writes the token as an HttpOnly, Secure, SameSite=Strict cookie expiring with it,
  removes it with the same attributes, reads it back.
- `AddPasskeyAuthentication`: JwtBearer as the default scheme, the token from the cookie only, no clock
  skew. Every request asks the application's `IPasskeySessions` whether the session is still open and adds
  the claims it gives, such as the role; claims the issuer never writes are removed from the token first.
- `PasskeySessionCheck.IsStillOpenAsync`: checks a long request (an event stream) again.
- `AddPasskeyRateLimit` with `PasskeyRateLimitOptions`: the policy `passkeys`, a token bucket per client
  address (10 at once, then 1 every 6 seconds by default); the policy itself answers 429.

### Dependencies

- `eWatson.Passkeys.AspNetCore` takes `Microsoft.AspNetCore.Authentication.JwtBearer` 10.0.15 (MIT) and
  `Microsoft.Bcl.Cryptography` 10.0.16 (MIT) directly: JwtBearer brings 10.0.2, which has CVE-2026-128145.

## 1.0.0-preview.2 (2026-12-18)

### Added

- `RegistrationCode` (`eWatson.Passkeys.RegistrationCodes`): one-time registration codes. `Generate`,
  `Display` (`K7MX-Q2PD-4RHW`), `Hash` (SHA-256) and `HashOf` for a code as typed: case, spaces, dashes and
  Cyrillic look-alikes do not matter. The same codes and hashes as Tertia's, so codes Tertia has issued keep
  working. Validity and storage stay with the application.

## 1.0.0-preview.1 (2026-12-18)

The first version in a repository of its own. The code was started in the eWatson repository; its history
came along.

### Added

- `AddPasskeys` with `PasskeyOptions`: server domain, server name and origins, checked at start-up.
- `IPasskeyRegistration`: registration of passkeys in two steps; `PasskeyRegistrationRequest` with a server
  name and a reference of the application's own for one registration.
- `IPasskeySignIn`: sign-in in two steps without typing a name; `ReadCredentialId` to read which passkey an
  answer presents.
- `IPasskeyStore`, implemented by the application: `ExistsAsync`, `FindActiveAsync` (`StoredPasskey`).
- `PasskeyErrors` with stable codes: `passkeys.registration.expired`, `passkeys.registration.invalid`,
  `passkeys.signin.expired`, `passkeys.signin.invalid`.
- Pending ceremonies in memory: 5 minutes, handed out once, at most 10,000 (the oldest gives way).
- A sign-in answer without user handle is rejected: WebAuthn requires it when the device chooses the passkey.

Depends on `eWatson.Primitives` 2.0.0 and Fido2 4.3.3.
