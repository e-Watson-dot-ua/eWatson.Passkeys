// The types (passkeys.d.ts) declare exactly what the script exports: a function or class added
// to one and not the other fails here. Read as text: no TypeScript needed.

import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import { test } from 'node:test';
import * as script from '../../src/eWatson.Passkeys.AspNetCore/Scripts/passkeys.js';

const typesUrl = new URL('../../src/eWatson.Passkeys.AspNetCore/Scripts/passkeys.d.ts', import.meta.url);

test('the types declare every export of the script, and nothing else', async () => {
  const types = await readFile(typesUrl, 'utf8');
  const declared = [...types.matchAll(/^export (?:function|class) (\w+)/gm)].map((m) => m[1]).sort();

  assert.deepEqual(declared, Object.keys(script).sort());
});

test('the types list the codes the script gives itself', async () => {
  const [types, source] = await Promise.all([
    readFile(typesUrl, 'utf8'),
    readFile(new URL('../../src/eWatson.Passkeys.AspNetCore/Scripts/passkeys.js', import.meta.url), 'utf8'),
  ]);
  const codes = (text) => [...new Set(text.match(/'passkeys\.[a-z]+'/g))].sort();

  assert.deepEqual(codes(types), codes(source));
});
