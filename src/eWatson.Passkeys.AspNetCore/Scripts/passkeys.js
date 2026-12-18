// eWatson.Passkeys: the page's half of the passkey ceremonies, for the endpoints of
// MapPasskeyEndpoints. An ES module without dependencies; no build step.
//
//   import { signIn, PasskeyError } from '/passkeys.js';
//   await signIn('/auth/passkeys');   // the system prompt, then the token cookie
//
// register, signIn, signOut: resolve on success, otherwise reject with a PasskeyError whose code
// tells what happened (see PasskeyError). The page chooses its own text by the code; a server
// error also carries the server's title.
//
// The server sends options as JSON with binary fields in base64url (RFC 4648 section 5, no
// padding); navigator.credentials wants ArrayBuffers, and the device's answer goes back as JSON.
// Own conversion: newer browsers have parseCreationOptionsFromJSON / toJSON(), but not every
// version in use; one tested path for every browser.
// Binary fields: options challenge, user.id, excludeCredentials[].id, allowCredentials[].id;
// answers rawId and response fields. Everything else passes through unchanged: browsers ignore
// members they do not know.

/**
 * Decodes base64url text (padding optional) into bytes.
 * @param {string} text
 * @returns {ArrayBuffer}
 */
export function fromBase64Url(text) {
  const base64 = text.replace(/-/g, '+').replace(/_/g, '/');
  const binary = atob(base64.padEnd(base64.length + ((4 - (base64.length % 4)) % 4), '='));
  const bytes = new Uint8Array(binary.length);
  for (let i = 0; i < binary.length; i++) {
    bytes[i] = binary.charCodeAt(i);
  }
  return bytes.buffer;
}

/**
 * Encodes bytes as base64url text without padding.
 * @param {ArrayBuffer | ArrayBufferView} buffer
 * @returns {string}
 */
export function toBase64Url(buffer) {
  const bytes = ArrayBuffer.isView(buffer)
    ? new Uint8Array(buffer.buffer, buffer.byteOffset, buffer.byteLength)
    : new Uint8Array(buffer);
  let binary = '';
  for (const byte of bytes) {
    binary += String.fromCharCode(byte);
  }
  return btoa(binary).replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '');
}

/**
 * @param {{ id: string }} item a credential descriptor with its id in base64url
 */
function descriptor(item) {
  return { ...item, id: fromBase64Url(item.id) };
}

/**
 * Turns the server's registration options into options for navigator.credentials.create().
 * @param {any} json the `options` of the registration options response
 * @returns {PublicKeyCredentialCreationOptions}
 */
export function creationOptionsFromJson(json) {
  return {
    ...json,
    challenge: fromBase64Url(json.challenge),
    user: { ...json.user, id: fromBase64Url(json.user.id) },
    excludeCredentials: json.excludeCredentials?.map(descriptor),
  };
}

/**
 * Turns the server's sign-in options into options for navigator.credentials.get().
 * @param {any} json the `options` of the sign-in options response
 * @returns {PublicKeyCredentialRequestOptions}
 */
export function requestOptionsFromJson(json) {
  return {
    ...json,
    challenge: fromBase64Url(json.challenge),
    allowCredentials: json.allowCredentials?.map(descriptor),
  };
}

/**
 * Turns the device's answer to create() into JSON for the server. Transports: newer browsers only.
 * @param {PublicKeyCredential} credential
 */
export function registrationToJson(credential) {
  const response = /** @type {AuthenticatorAttestationResponse} */ (credential.response);
  return {
    id: credential.id,
    rawId: toBase64Url(credential.rawId),
    type: credential.type,
    response: {
      attestationObject: toBase64Url(response.attestationObject),
      clientDataJSON: toBase64Url(response.clientDataJSON),
      transports: response.getTransports?.(),
    },
    clientExtensionResults: credential.getClientExtensionResults(),
  };
}

/**
 * Turns the device's answer to get() into JSON for the server.
 * @param {PublicKeyCredential} credential
 */
export function signInToJson(credential) {
  const response = /** @type {AuthenticatorAssertionResponse} */ (credential.response);
  return {
    id: credential.id,
    rawId: toBase64Url(credential.rawId),
    type: credential.type,
    response: {
      authenticatorData: toBase64Url(response.authenticatorData),
      clientDataJSON: toBase64Url(response.clientDataJSON),
      signature: toBase64Url(response.signature),
      userHandle: response.userHandle ? toBase64Url(response.userHandle) : null,
    },
    clientExtensionResults: credential.getClientExtensionResults(),
  };
}

/**
 * A failed ceremony. `code`: the server's code (`passkeys.signin.invalid`, the application's own)
 * or one of the script's: `passkeys.unsupported` (no passkeys in this browser, or the device gave
 * no answer), `passkeys.cancelled` (the prompt was closed or timed out), `passkeys.exists` (this
 * device already holds a passkey of this user), `passkeys.offline` (no connection to the server),
 * `passkeys.failed` (any other failure of the device or the server).
 */
export class PasskeyError extends Error {
  /**
   * @param {string} code
   * @param {{ status?: number, title?: string, cause?: unknown }} [details]
   */
  constructor(code, { status = 0, title = '', cause } = {}) {
    super(title || code, { cause });
    this.name = 'PasskeyError';
    /** Stable code: decide by it, never by the text. */
    this.code = code;
    /** HTTP status of the server's answer; 0 when the server did not answer. */
    this.status = status;
    /** The server's text for the user (ProblemDetails title); empty for the script's own codes. */
    this.title = title;
  }
}

/**
 * @typedef {object} PasskeyEnvironment Stand-ins, for tests; the browser's own by default.
 * @property {typeof fetch} [fetch]
 * @property {CredentialsContainer | null} [credentials] null: no passkeys in this browser.
 */

/**
 * Registers a passkey: options for the user the server finds by `body`, the system prompt, the
 * answer stored. Does not sign in.
 * @param {string} prefix the prefix given to MapPasskeyEndpoints, such as `/auth/passkeys`
 * @param {unknown} [body] what the server's application expects, such as `{ code }`; none for a
 *   signed-in user adding a passkey
 * @param {PasskeyEnvironment} [environment]
 * @returns {Promise<void>}
 */
export async function register(prefix, body, environment = {}) {
  const { send, credentials } = context(environment);
  const start = await send(`${base(prefix)}/registration/options`, body);
  const credential = await ask(() => credentials.create({ publicKey: creationOptionsFromJson(start.options) }));
  await send(`${base(prefix)}/registration`, {
    ceremonyId: start.ceremonyId,
    response: registrationToJson(credential),
  });
}

/**
 * Signs in: the device offers its own passkeys, the server sets the token cookie.
 * @param {string} prefix the prefix given to MapPasskeyEndpoints
 * @param {PasskeyEnvironment} [environment]
 * @returns {Promise<void>}
 */
export async function signIn(prefix, environment = {}) {
  const { send, credentials } = context(environment);
  const start = await send(`${base(prefix)}/sign-in/options`);
  const credential = await ask(() => credentials.get({ publicKey: requestOptionsFromJson(start.options) }));
  await send(`${base(prefix)}/sign-in`, {
    ceremonyId: start.ceremonyId,
    response: signInToJson(credential),
  });
}

/**
 * Signs out: the server ends the session and removes the cookie. Needs no passkey support.
 * @param {string} prefix the prefix given to MapPasskeyEndpoints
 * @param {PasskeyEnvironment} [environment]
 * @returns {Promise<void>}
 */
export async function signOut(prefix, environment = {}) {
  await sender(environment.fetch ?? globalThis.fetch)(`${base(prefix)}/sign-out`);
}

// Passkeys missing (old browser, page not secure): fails before asking the server anything.
function context(environment) {
  const credentials = 'credentials' in environment ? environment.credentials : browserCredentials();
  if (!credentials) {
    throw new PasskeyError('passkeys.unsupported');
  }
  return { send: sender(environment.fetch ?? globalThis.fetch), credentials };
}

function browserCredentials() {
  return globalThis.PublicKeyCredential && globalThis.navigator?.credentials
    ? globalThis.navigator.credentials
    : null;
}

const base = (prefix) => prefix.replace(/\/+$/, '');

// POST, JSON both ways, cookies of this site. 204: nothing to read.
// No answer at all (network): offline. An error: its ProblemDetails code and title; an answer that
// is no ProblemDetails (a proxy's page, say): failed, with the status.
function sender(fetchFunction) {
  return async (url, body) => {
    let response;
    try {
      response = await fetchFunction(url, {
        method: 'POST',
        credentials: 'same-origin',
        headers: body === undefined ? {} : { 'Content-Type': 'application/json' },
        body: body === undefined ? undefined : JSON.stringify(body),
      });
    } catch (cause) {
      throw new PasskeyError('passkeys.offline', { cause });
    }

    if (response.ok) {
      return response.status === 204 ? undefined : response.json();
    }

    const problem = await response.json().catch(() => null);
    const code = typeof problem?.code === 'string' ? problem.code : 'passkeys.failed';
    const title = typeof problem?.title === 'string' ? problem.title : '';
    throw new PasskeyError(code, { status: response.status, title });
  };
}

// The system prompt. Closed or timed out: NotAllowedError / AbortError. A passkey of this user
// already on this device (registration, excludeCredentials): InvalidStateError.
async function ask(prompt) {
  let credential;
  try {
    credential = await prompt();
  } catch (cause) {
    const name = typeof cause?.name === 'string' ? cause.name : '';
    const code = name === 'NotAllowedError' || name === 'AbortError'
      ? 'passkeys.cancelled'
      : name === 'InvalidStateError' ? 'passkeys.exists' : 'passkeys.failed';
    throw new PasskeyError(code, { cause });
  }

  if (!credential) {
    throw new PasskeyError('passkeys.unsupported');
  }
  return credential;
}
