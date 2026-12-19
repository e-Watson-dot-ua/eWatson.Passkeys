# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## What This Repo Is

**eWatson.Passkeys** is passkey (WebAuthn) sign-in for .NET 10, on Fido2. Every project under `src/` is a NuGet package of its own; all share the version in `Directory.Build.props`. Tests live under `tests/`; a sample application (not packed) under `samples/`. It started in the eWatson repository and depends on its `eWatson.Primitives` package.

## Commands

```bash
# Build & test
dotnet build eWatson.Passkeys.slnx
dotnet test eWatson.Passkeys.slnx
node --test tests/eWatson.Passkeys.Scripts.Tests   # the browser script: Node, no npm package

# Run the sample application (in memory; http://localhost:5265)
dotnet run --project samples/eWatson.Passkeys.Sample --launch-profile http

# Run a single test by name (filter)
dotnet test --filter "FullyQualifiedName~PasskeySignInTests"

# Build & pack NuGet (outputs to ./nupkgs); runs the browser script and .NET tests first
.\build-package.ps1                          # Release, with symbols
.\build-package.ps1 -Version 1.0.0-preview.2 # specific version
```

## Architecture

```
eWatson.Passkeys              ← the ceremonies, without ASP.NET Core: AddPasskeys(), PasskeyOptions,
                                IPasskeyRegistration, IPasskeySignIn, IPasskeyStore (implemented by the application),
                                RegistrationCode (one-time codes: make, show, read typed, hash; no validity, no storage),
                                PasskeyErrors; pending ceremonies in memory (Ceremonies/, internal)
eWatson.Passkeys.AspNetCore   ← for ASP.NET Core: AddPasskeyToken (PasskeyTokenOptions, PasskeyTokenIssuer, PasskeyTokenCookie),
                                AddPasskeyAuthentication (JwtBearer from the cookie; IPasskeySessions implemented by the
                                application; PasskeySessionCheck), AddPasskeyRateLimit (policy "passkeys").
                                MapPasskeyEndpoints (ready endpoints; IPasskeyAccounts implemented by the application;
                                errors as ProblemDetails with "code"). MapPasskeyScript (the browser script
                                Scripts/passkeys.js: plain ES module, no build, embedded resource; its TypeScript
                                types in Scripts/passkeys.d.ts, not packed, kept equal by a test; tests in
                                tests/eWatson.Passkeys.Scripts.Tests with node --test)
```

- The library verifies; the application stores. Nothing here writes a passkey, a counter or a session.
- `eWatson.Primitives` comes as a package from `packages/` (`nuget.config` maps `eWatson.*` there), never as a project reference: the build works offline and needs no other repository. New version: copy the `.nupkg` in, remove the old one, raise `Directory.Packages.props`.
- No downloads at runtime (no metadata service): it must work on a closed network.

### File naming conventions

- Extension classes use dot notation: `Passkeys.ServiceCollectionExtensions.cs`
- Test classes use dot notation: `PasskeySignIn.Tests.cs`
- Generic types use braces: `Result{T}.cs`

### Key design decisions

**Result pattern** — expected failures return `Result<T>` with a `ResultError` from `PasskeyErrors`: `ErrorKind.Validation` and a stable code (`passkeys.<ceremony>.<reason>`). Applications choose their texts by the code, so a code never changes. One error per kind of rejection; the reason goes to the log only, never to the caller, and never any passkey data.

**Guard clauses** — wrong settings and programmer errors throw (`Guard.Against.*` → `GuardException`, `ArgumentNullException`). Settings are checked in `AddPasskeys`, at start-up.

**Anything from outside** (the browser's answer) must not become an exception: broken JSON or spoilt fields are a rejection.

**String resources** — all messages are kept in resources, never inline. Messages for the developer (settings, guards) are English, read in the invariant culture: `Resources/PasskeyMessages.cs` with `PasskeyMessages.resx` (and the AspNetCore `*Messages`). Texts the user reads (the `PasskeyErrors` messages) are in `Resources/PasskeyErrorMessages.cs` with `PasskeyErrorMessages.resx` (English) and `PasskeyErrorMessages.uk.resx`, read in `CurrentUICulture`: every new text needs both.

**Usings** — alias directives (`using X = A.B.X;`) form their own group after the other `using` lines, separated by a blank line.

## Testing

Tests use **xUnit** and **Shouldly**. `Fixtures/SoftwareAuthenticator` answers registration and sign-in as a device would, so whole ceremonies run without a browser; `Fixtures/FakePasskeyStore` keeps passkeys in a list. Test class naming mirrors the subject: `PasskeyRegistrationTests`, `PasskeySignInTests`.

## Versioning

Semantic Versioning 2.0, one version for all packages; the rules and the conditions for 1.0.0 are in `README.md` (Versioning). In short: `1.0.0-preview.N` until then, a new N for every build another project gets (never rebuild a version with other content), a breaking change described in `CHANGELOG.md`. A release is one commit `chore: Release X.Y.Z` with the tag `vX.Y.Z`.
