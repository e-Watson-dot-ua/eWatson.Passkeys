// Tests of register, signIn, signOut: a fake server (fetch) and a fake device (credentials).
//   node --test tests/eWatson.Passkeys.Scripts.Tests

import assert from 'node:assert/strict';
import { describe, test } from 'node:test';
import { PasskeyError, register, signIn, signOut } from '../../src/eWatson.Passkeys.AspNetCore/Scripts/passkeys.js';

const bytes = (...values) => new Uint8Array(values).buffer;

// Answers in order; records every request with its JSON body.
function fakeServer(...answers) {
  const requests = [];
  const fetch = async (url, init) => {
    requests.push({ url, init, body: init.body === undefined ? undefined : JSON.parse(init.body) });
    const answer = answers.shift();
    if (answer instanceof Error) {
      throw answer;
    }
    return answer;
  };
  return { fetch, requests };
}

const json = (status, value) =>
  new Response(JSON.stringify(value), { status, headers: { 'Content-Type': 'application/json' } });
const noContent = () => new Response(null, { status: 204 });
const problem = (status, code, title) => json(status, { status, code, title });

const signInStart = () => json(200, { ceremonyId: 'c-1', options: { challenge: 'BAUG' } });
const registrationStart = () => json(200, {
  ceremonyId: 'c-2',
  options: { challenge: 'BAUG', user: { id: 'AQID', name: 'user' } },
});

// A device: answers with a credential, or throws what it is given; records the options it got.
function fakeDevice(failure) {
  const asked = [];
  const credential = (response) => ({
    id: 'BwgJ',
    rawId: bytes(7, 8, 9),
    type: 'public-key',
    response,
    getClientExtensionResults: () => ({}),
  });
  const answer = async (options, response) => {
    asked.push(options);
    if (failure !== undefined) {
      if (failure === null) {
        return null;
      }
      throw failure;
    }
    return credential(response);
  };
  return {
    asked,
    get: (options) => answer(options, {
      authenticatorData: bytes(1), clientDataJSON: bytes(2), signature: bytes(3), userHandle: null,
    }),
    create: (options) => answer(options, { attestationObject: bytes(1), clientDataJSON: bytes(2) }),
  };
}

async function rejection(promise) {
  try {
    await promise;
  } catch (error) {
    return error;
  }
  assert.fail('expected a rejection');
}

describe('signIn', () => {
  test('options, the device, the answer: two POSTs under the prefix', async () => {
    const server = fakeServer(signInStart(), noContent());
    const device = fakeDevice();

    await signIn('/auth/passkeys', { fetch: server.fetch, credentials: device });

    assert.deepEqual(server.requests.map((r) => r.url), ['/auth/passkeys/sign-in/options', '/auth/passkeys/sign-in']);
    assert.equal(server.requests[0].body, undefined);
    assert.deepEqual([...new Uint8Array(device.asked[0].publicKey.challenge)], [4, 5, 6]);
    assert.equal(server.requests[1].body.ceremonyId, 'c-1');
    assert.equal(server.requests[1].body.response.rawId, 'BwgJ');
  });

  // The token cookie comes with the answer: requests carry the cookies of this site.
  test('POST with JSON and the cookies of this site', async () => {
    const server = fakeServer(signInStart(), noContent());

    await signIn('/auth/passkeys', { fetch: server.fetch, credentials: fakeDevice() });

    const answer = server.requests[1].init;
    assert.equal(answer.method, 'POST');
    assert.equal(answer.credentials, 'same-origin');
    assert.equal(answer.headers['Content-Type'], 'application/json');
  });

  test('a trailing slash of the prefix is dropped', async () => {
    const server = fakeServer(signInStart(), noContent());

    await signIn('/auth/passkeys/', { fetch: server.fetch, credentials: fakeDevice() });

    assert.equal(server.requests[0].url, '/auth/passkeys/sign-in/options');
  });

  test('rejected by the server: its code, status and title', async () => {
    const server = fakeServer(signInStart(), problem(400, 'passkeys.signin.invalid', 'Rejected'));

    const error = await rejection(signIn('/p', { fetch: server.fetch, credentials: fakeDevice() }));

    assert.ok(error instanceof PasskeyError);
    assert.equal(error.code, 'passkeys.signin.invalid');
    assert.equal(error.status, 400);
    assert.equal(error.title, 'Rejected');
    assert.equal(error.message, 'Rejected');
  });

  // A proxy's error page, say.
  test('an error that is no ProblemDetails: failed, with the status', async () => {
    const server = fakeServer(new Response('<html>Bad gateway</html>', { status: 502 }));

    const error = await rejection(signIn('/p', { fetch: server.fetch, credentials: fakeDevice() }));

    assert.equal(error.code, 'passkeys.failed');
    assert.equal(error.status, 502);
    assert.equal(error.title, '');
  });

  test('no connection: offline, status 0', async () => {
    const server = fakeServer(new TypeError('Failed to fetch'));

    const error = await rejection(signIn('/p', { fetch: server.fetch, credentials: fakeDevice() }));

    assert.equal(error.code, 'passkeys.offline');
    assert.equal(error.status, 0);
  });

  test('no passkeys in this browser: unsupported, the server is not asked', async () => {
    const server = fakeServer();

    const error = await rejection(signIn('/p', { fetch: server.fetch, credentials: null }));

    assert.equal(error.code, 'passkeys.unsupported');
    assert.equal(server.requests.length, 0);
  });

  for (const name of ['NotAllowedError', 'AbortError']) {
    test(`prompt closed (${name}): cancelled, no answer sent`, async () => {
      const server = fakeServer(signInStart());

      const error = await rejection(
        signIn('/p', { fetch: server.fetch, credentials: fakeDevice(new DOMException('closed', name)) }));

      assert.equal(error.code, 'passkeys.cancelled');
      assert.equal(error.cause.name, name);
      assert.equal(server.requests.length, 1);
    });
  }

  test('the device gives no answer: unsupported', async () => {
    const server = fakeServer(signInStart());

    const error = await rejection(signIn('/p', { fetch: server.fetch, credentials: fakeDevice(null) }));

    assert.equal(error.code, 'passkeys.unsupported');
  });

  test('another failure of the device: failed', async () => {
    const server = fakeServer(signInStart());

    const error = await rejection(
      signIn('/p', { fetch: server.fetch, credentials: fakeDevice(new DOMException('x', 'SecurityError')) }));

    assert.equal(error.code, 'passkeys.failed');
  });
});

describe('register', () => {
  test('the body to the options, the device, the answer', async () => {
    const server = fakeServer(registrationStart(), noContent());
    const device = fakeDevice();

    await register('/auth/passkeys', { code: 'K7MX-Q2PD-4RHW' }, { fetch: server.fetch, credentials: device });

    assert.deepEqual(server.requests.map((r) => r.url), [
      '/auth/passkeys/registration/options',
      '/auth/passkeys/registration',
    ]);
    assert.deepEqual(server.requests[0].body, { code: 'K7MX-Q2PD-4RHW' });
    assert.deepEqual([...new Uint8Array(device.asked[0].publicKey.user.id)], [1, 2, 3]);
    assert.equal(server.requests[1].body.ceremonyId, 'c-2');
    assert.equal(server.requests[1].body.response.response.attestationObject, 'AQ');
  });

  // A signed-in user adding a passkey: no body at all.
  test('without a body: options asked with none', async () => {
    const server = fakeServer(registrationStart(), noContent());

    await register('/p', undefined, { fetch: server.fetch, credentials: fakeDevice() });

    assert.equal(server.requests[0].init.body, undefined);
    assert.equal(server.requests[0].init.headers['Content-Type'], undefined);
  });

  test('a passkey of this user already on the device: exists', async () => {
    const server = fakeServer(registrationStart());

    const error = await rejection(register('/p', {}, {
      fetch: server.fetch,
      credentials: fakeDevice(new DOMException('exists', 'InvalidStateError')),
    }));

    assert.equal(error.code, 'passkeys.exists');
  });

  test('a code the application rejects: its code, the device not asked', async () => {
    const server = fakeServer(problem(400, 'app.code.invalid', 'Invalid code'));
    const device = fakeDevice();

    const error = await rejection(register('/p', { code: 'x' }, { fetch: server.fetch, credentials: device }));

    assert.equal(error.code, 'app.code.invalid');
    assert.equal(device.asked.length, 0);
  });
});

describe('signOut', () => {
  test('one POST without a body', async () => {
    const server = fakeServer(noContent());

    await signOut('/auth/passkeys', { fetch: server.fetch });

    assert.equal(server.requests.length, 1);
    assert.equal(server.requests[0].url, '/auth/passkeys/sign-out');
    assert.equal(server.requests[0].init.body, undefined);
  });

  // Signing out needs the server only, not passkey support.
  test('works without passkeys in this browser', async () => {
    const server = fakeServer(noContent());

    await signOut('/p', { fetch: server.fetch, credentials: null });

    assert.equal(server.requests.length, 1);
  });

  test('not signed in: the server code and status 401', async () => {
    const server = fakeServer(problem(401, 'Authorization.Unauthorized', 'Sign in'));

    const error = await rejection(signOut('/p', { fetch: server.fetch }));

    assert.equal(error.status, 401);
    assert.equal(error.code, 'Authorization.Unauthorized');
  });
});
