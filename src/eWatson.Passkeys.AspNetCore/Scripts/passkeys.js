// eWatson.Passkeys: the page's half of the passkey ceremonies, for the endpoints of
// MapPasskeyEndpoints. An ES module without dependencies; no build step.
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
