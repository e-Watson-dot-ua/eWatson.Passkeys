// Tests of the browser script, run with Node's own runner, no npm package:
//   node --test tests/eWatson.Passkeys.Scripts.Tests
// Node has atob, btoa and ArrayBuffer as browsers do; devices are plain objects.

import assert from 'node:assert/strict';
import { describe, test } from 'node:test';
import {
  creationOptionsFromJson,
  fromBase64Url,
  registrationToJson,
  requestOptionsFromJson,
  signInToJson,
  toBase64Url,
} from '../../src/eWatson.Passkeys.AspNetCore/Scripts/passkeys.js';

const bytes = (...values) => new Uint8Array(values).buffer;
const list = (buffer) => [...new Uint8Array(buffer)];

describe('base64url', () => {
  // 0xfb 0xff: "+/8" in base64, "-_8" in base64url; one byte short of a group: no padding.
  test('toBase64Url uses - and _ and no padding', () => {
    assert.equal(toBase64Url(bytes(0xfb, 0xff)), '-_8');
  });

  test('fromBase64Url reads text without padding', () => {
    assert.deepEqual(list(fromBase64Url('-_8')), [0xfb, 0xff]);
  });

  test('fromBase64Url reads text with padding too', () => {
    assert.deepEqual(list(fromBase64Url('-_8=')), [0xfb, 0xff]);
  });

  test('every byte value survives the round trip', () => {
    const all = bytes(...Array.from({ length: 256 }, (_, i) => i));

    assert.deepEqual(list(fromBase64Url(toBase64Url(all))), list(all));
  });

  test('empty bytes are empty text', () => {
    assert.equal(toBase64Url(bytes()), '');
    assert.deepEqual(list(fromBase64Url('')), []);
  });

  // A view on part of a larger buffer: only its own bytes.
  test('toBase64Url of a view encodes only the view', () => {
    const view = new Uint8Array([1, 0xfb, 0xff, 2]).subarray(1, 3);

    assert.equal(toBase64Url(view), '-_8');
  });
});

describe('options from the server', () => {
  test('creation options: binary fields decoded, the rest unchanged', () => {
    const options = creationOptionsFromJson({
      rp: { id: 'example.com', name: 'Example' },
      user: { id: 'AQID', name: 'user', displayName: 'User' },
      challenge: 'BAUG',
      pubKeyCredParams: [{ type: 'public-key', alg: -7 }],
      excludeCredentials: [{ type: 'public-key', id: 'BwgJ', transports: ['internal'] }],
      authenticatorSelection: { residentKey: 'required' },
      hints: ['client-device'],
    });

    assert.deepEqual(list(options.challenge), [4, 5, 6]);
    assert.deepEqual(list(options.user.id), [1, 2, 3]);
    assert.equal(options.user.name, 'user');
    assert.deepEqual(list(options.excludeCredentials[0].id), [7, 8, 9]);
    assert.deepEqual(options.excludeCredentials[0].transports, ['internal']);
    assert.deepEqual(options.rp, { id: 'example.com', name: 'Example' });
    assert.deepEqual(options.authenticatorSelection, { residentKey: 'required' });
    assert.deepEqual(options.hints, ['client-device']);
  });

  test('creation options without excludeCredentials stay without', () => {
    const options = creationOptionsFromJson({ user: { id: 'AQID' }, challenge: 'BAUG' });

    assert.equal(options.excludeCredentials, undefined);
  });

  test('request options: challenge and allowCredentials decoded', () => {
    const options = requestOptionsFromJson({
      challenge: 'BAUG',
      rpId: 'example.com',
      allowCredentials: [{ type: 'public-key', id: 'BwgJ' }],
      userVerification: 'required',
    });

    assert.deepEqual(list(options.challenge), [4, 5, 6]);
    assert.deepEqual(list(options.allowCredentials[0].id), [7, 8, 9]);
    assert.equal(options.rpId, 'example.com');
    assert.equal(options.userVerification, 'required');
  });

  // Passkeys: the device offers its own, the server names none.
  test('request options without allowCredentials stay without', () => {
    assert.equal(requestOptionsFromJson({ challenge: 'BAUG' }).allowCredentials, undefined);
  });

  // The server's object is not changed: the same options may be read twice.
  test('the server options are not changed', () => {
    const json = { challenge: 'BAUG', allowCredentials: [{ type: 'public-key', id: 'BwgJ' }] };

    requestOptionsFromJson(json);

    assert.equal(json.challenge, 'BAUG');
    assert.equal(json.allowCredentials[0].id, 'BwgJ');
  });
});

describe('answers of the device', () => {
  const extensions = { credProps: { rk: true } };

  test('registration: binary fields encoded, transports and extensions kept', () => {
    const json = registrationToJson({
      id: 'BwgJ',
      rawId: bytes(7, 8, 9),
      type: 'public-key',
      response: {
        attestationObject: bytes(1, 2, 3),
        clientDataJSON: bytes(4, 5, 6),
        getTransports: () => ['internal', 'hybrid'],
      },
      getClientExtensionResults: () => extensions,
    });

    assert.deepEqual(json, {
      id: 'BwgJ',
      rawId: 'BwgJ',
      type: 'public-key',
      response: { attestationObject: 'AQID', clientDataJSON: 'BAUG', transports: ['internal', 'hybrid'] },
      clientExtensionResults: extensions,
    });
  });

  // Older browsers have no getTransports.
  test('registration without getTransports: no transports', () => {
    const json = registrationToJson({
      id: 'BwgJ',
      rawId: bytes(7, 8, 9),
      type: 'public-key',
      response: { attestationObject: bytes(1), clientDataJSON: bytes(2) },
      getClientExtensionResults: () => ({}),
    });

    assert.equal(json.response.transports, undefined);
  });

  test('sign-in: binary fields encoded', () => {
    const json = signInToJson({
      id: 'BwgJ',
      rawId: bytes(7, 8, 9),
      type: 'public-key',
      response: {
        authenticatorData: bytes(1, 2, 3),
        clientDataJSON: bytes(4, 5, 6),
        signature: bytes(10, 11, 12),
        userHandle: bytes(13, 14, 15),
      },
      getClientExtensionResults: () => ({}),
    });

    assert.deepEqual(json, {
      id: 'BwgJ',
      rawId: 'BwgJ',
      type: 'public-key',
      response: { authenticatorData: 'AQID', clientDataJSON: 'BAUG', signature: 'CgsM', userHandle: 'DQ4P' },
      clientExtensionResults: {},
    });
  });

  test('sign-in without userHandle: null', () => {
    const json = signInToJson({
      id: 'x',
      rawId: bytes(1),
      type: 'public-key',
      response: { authenticatorData: bytes(1), clientDataJSON: bytes(2), signature: bytes(3), userHandle: null },
      getClientExtensionResults: () => ({}),
    });

    assert.equal(json.response.userHandle, null);
  });
});
