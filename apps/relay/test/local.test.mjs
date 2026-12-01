import { test } from 'node:test';
import assert from 'node:assert/strict';
import { startRelay } from './lib/relay.mjs';

const post = (url, body, token) =>
  fetch(url, {
    method: 'POST',
    headers: {
      'content-type': 'application/json',
      ...(token ? { authorization: `Bearer ${token}` } : {}),
    },
    body: JSON.stringify(body ?? {}),
  });

test('local account: status -> setup -> login -> pair -> /me', async () => {
  const relay = await startRelay({ env: { AUTH: 'local' } });
  try {
    const status = await (await fetch(`${relay.base}/api/v1/auth/local/status`)).json();
    assert.deepEqual(status, { enabled: true, initialized: false, name: '' });

    const providers = await (await fetch(`${relay.base}/api/v1/providers`)).json();
    const local = providers.providers.find((p) => p.id === 'local');
    assert.equal(local.kind, 'local');
    assert.equal(local.initialized, false);

    const weak = await post(`${relay.base}/api/v1/auth/local/setup`, { name: 'Mili', passphrase: '123' });
    assert.equal(weak.status, 400);

    const setup = await post(`${relay.base}/api/v1/auth/local/setup`, {
      name: 'Mili',
      passphrase: 'ilan-2024',
    });
    assert.equal(setup.status, 200);
    const owner = await setup.json();
    assert.equal(owner.status, 'ok');
    assert.equal(owner.account.name, 'Mili');
    assert.match(owner.token, /^[\w-]+\.[\w-]+\.[\w-]+$/);
    assert.match(owner.pairCode.code, /^\d{6}$/);

    const again = await post(`${relay.base}/api/v1/auth/local/setup`, {
      name: 'Other',
      passphrase: 'whatever1',
    });
    assert.equal(again.status, 409);

    const bad = await post(`${relay.base}/api/v1/auth/local/login`, { name: 'Mili', passphrase: 'nope' });
    assert.equal(bad.status, 401);

    const login = await post(`${relay.base}/api/v1/auth/local/login`, { name: 'mili', passphrase: 'ilan-2024' });
    assert.equal(login.status, 200);
    const session = await login.json();
    assert.equal(session.account.id, owner.account.id);

    // the agent mints a fresh pairing code for a phone
    const minted = await post(`${relay.base}/api/v1/pair/code`, {}, session.token);
    assert.equal(minted.status, 200);
    const { code } = await minted.json();
    assert.match(code, /^\d{6}$/);

    const wrong = await post(`${relay.base}/api/v1/auth/local/pair`, { code: '000000' });
    assert.equal(wrong.status, 400);

    const paired = await post(`${relay.base}/api/v1/auth/local/pair`, { code });
    assert.equal(paired.status, 200);
    const phone = await paired.json();
    assert.equal(phone.account.id, owner.account.id);

    const reused = await post(`${relay.base}/api/v1/auth/local/pair`, { code });
    assert.equal(reused.status, 400);

    const me = await fetch(`${relay.base}/api/v1/me`, { headers: { authorization: `Bearer ${phone.token}` } });
    assert.equal(me.status, 200);
    assert.equal((await me.json()).account.name, 'Mili');
  } finally {
    await relay.stop();
  }
});

test('local account survives a relay restart (hash persisted)', async () => {
  const first = await startRelay({ env: { AUTH: 'local' } });
  let dataDir = first.dataDir;
  try {
    const setup = await post(`${first.base}/api/v1/auth/local/setup`, { name: 'Owner', passphrase: 'long-enough' });
    assert.equal(setup.status, 200);
  } finally {
    await first.stop({ keepData: true });
  }

  const second = await startRelay({ env: { AUTH: 'local' }, dataDir });
  try {
    const status = await (await fetch(`${second.base}/api/v1/auth/local/status`)).json();
    assert.equal(status.initialized, true);
    const login = await post(`${second.base}/api/v1/auth/local/login`, { name: 'Owner', passphrase: 'long-enough' });
    assert.equal(login.status, 200);
  } finally {
    await second.stop();
  }
});
