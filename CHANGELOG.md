# Changelog

All packages of this repository share one version.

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
