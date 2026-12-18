# eWatson.Passkeys Sample

> Українською: [README.ua.md](README.ua.md)

A small ASP.NET Core application that signs in with passkeys and nothing else, built on the ready parts of
`eWatson.Passkeys.AspNetCore`: the endpoints (`MapPasskeyEndpoints`), the browser script
(`MapPasskeyScript`), the token cookie, the session check and the rate limit. Everything is kept in memory: a
restart forgets all users, passkeys and sessions.

## Running It

You need the .NET 10 SDK and a browser with passkeys (any current one). From the root of the repository:

```bash
dotnet run --project samples/eWatson.Passkeys.Sample --launch-profile http
```

The console shows a one-time code for the first user:

```
Registration code for "First user", valid for one hour: K7MX-Q2PD-4RHW
```

Open <http://localhost:5265>, then:

1. **Register:** type the code, press *Register*, and confirm on the device (fingerprint, face, PIN, phone).
   The code is now used.
2. **Sign in:** press *Sign in with a passkey* and choose the passkey: the page shows *Signed in as First
   user*.
3. **Add another passkey:** signed in, no code is needed; for example a phone or a security key.
4. **Sign out.**

`http://localhost` counts as a secure page in browsers, so passkeys and the `__Host-` cookie work without
HTTPS. The profile `https` (<https://localhost:7223>) works too, with the development certificate
(`dotnet dev-certs https --trust`).

After a restart the device still holds its passkey for `localhost`, but the server has forgotten it: signing
in with it answers *This passkey is not known here*. Register again with the new code; remove the old passkey
in the device's settings if you like.

## Files

| File | What it shows |
| --- | --- |
| `Program.cs` | The whole wiring: `AddPasskeys`, `AddPasskeyToken`, `AddPasskeyAuthentication`, `AddPasskeyRateLimit`, the endpoints under `/auth/passkeys`, the script at `/passkeys.js`, `GET /me`, the first user and their code. |
| `InMemoryStorage.cs` | Users, passkeys, sessions and codes under one lock; the library's `IPasskeyStore` and `IPasskeySessions`. Each method is one operation, as a transaction would be in a database. |
| `SampleAccounts.cs` | `IPasskeyAccounts`: who registers (the signed-in user, or a valid code in `{ "code": "…" }`), storing a passkey and using up its code together, the counter before the session, a log line for a rejected sign-in. |
| `wwwroot/index.html` | The page: `register`, `signIn`, `signOut` from `/passkeys.js`, and a text for each error code. |

## Before Using It in an Application

The sample keeps things short where an application cannot:

- **Signing key:** a new random key at every start. An application keeps one secret key (at least 256 bits)
  in its configuration, the same across restarts and servers.
- **Storage:** a database, with a unique index on the credential id. A pending ceremony is kept in memory by
  the library: one server (see the main README).
- **Codes:** shown on the console. An application gives a code to its user once, another way, and never
  writes it to a log; it stores only the hash.
- **Domain and origins:** `localhost` and the two addresses of `Properties/launchSettings.json`. An
  application sets its own domain and the exact origins its pages are served from.
- **Texts:** inline in `SampleAccounts.cs` and `index.html`. An application keeps them with its other texts,
  in its users' languages.
- **Revoking a passkey, removing a user, an audit log:** not in the sample; the application decides.
