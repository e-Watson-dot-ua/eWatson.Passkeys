// eWatson.Passkeys: types of passkeys.js for a page written in TypeScript. The same as the
// script's JSDoc; a test checks that both declare the same exports. Copy this file beside the
// page's code; the script itself is loaded from the server at run time, typed by this file:
//
//   type PasskeyScript = typeof import('./passkeys');
//   const scriptUrl: string = '/passkeys.js';     // the path given to MapPasskeyScript
//   const { signIn, PasskeyError } = (await import(scriptUrl)) as PasskeyScript;
//
// Needs the DOM library of TypeScript (lib "dom"), for the WebAuthn JSON types.

/** Decodes base64url text (padding optional) into bytes. */
export function fromBase64Url(text: string): ArrayBuffer;

/** Encodes bytes as base64url text without padding. */
export function toBase64Url(buffer: ArrayBuffer | ArrayBufferView): string;

/** Turns the server's registration options into options for navigator.credentials.create(). */
export function creationOptionsFromJson(
  json: PublicKeyCredentialCreationOptionsJSON,
): PublicKeyCredentialCreationOptions;

/** Turns the server's sign-in options into options for navigator.credentials.get(). */
export function requestOptionsFromJson(
  json: PublicKeyCredentialRequestOptionsJSON,
): PublicKeyCredentialRequestOptions;

/** Turns the device's answer to create() into JSON for the server. */
export function registrationToJson(credential: PublicKeyCredential): RegistrationResponseJSON;

/** Turns the device's answer to get() into JSON for the server. */
export function signInToJson(credential: PublicKeyCredential): AuthenticationResponseJSON;

/** The codes the script itself gives; any other code is the server's. */
export type PasskeyScriptCode =
  | 'passkeys.unsupported'
  | 'passkeys.cancelled'
  | 'passkeys.exists'
  | 'passkeys.offline'
  | 'passkeys.failed';

/**
 * A failed ceremony. `code`: the server's code (`passkeys.signin.invalid`, the application's own)
 * or one of the script's (PasskeyScriptCode).
 */
export class PasskeyError extends Error {
  constructor(code: string, details?: { status?: number; title?: string; cause?: unknown });

  readonly name: 'PasskeyError';

  /** Stable code: decide by it, never by the text. */
  readonly code: PasskeyScriptCode | (string & {});

  /** HTTP status of the server's answer; 0 when the server did not answer. */
  readonly status: number;

  /** The server's text for the user (ProblemDetails title); empty for the script's own codes. */
  readonly title: string;
}

/** Stand-ins, for tests; the browser's own by default. */
export interface PasskeyEnvironment {
  fetch?: typeof fetch;
  /** null: no passkeys in this browser. */
  credentials?: CredentialsContainer | null;
}

/**
 * Registers a passkey: options for the user the server finds by `body`, the system prompt, the
 * answer stored. Does not sign in.
 * @param prefix the prefix given to MapPasskeyEndpoints, such as `/auth/passkeys`
 * @param body what the server's application expects, such as `{ code }`; none for a signed-in
 *   user adding a passkey
 */
export function register(prefix: string, body?: unknown, environment?: PasskeyEnvironment): Promise<void>;

/** Signs in: the device offers its own passkeys, the server sets the token cookie. */
export function signIn(prefix: string, environment?: PasskeyEnvironment): Promise<void>;

/** Signs out: the server ends the session and removes the cookie. Needs no passkey support. */
export function signOut(prefix: string, environment?: PasskeyEnvironment): Promise<void>;
