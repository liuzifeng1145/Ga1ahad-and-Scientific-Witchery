import test from 'node:test';
import assert from 'node:assert/strict';
import { createHash } from 'node:crypto';
import { readFile } from 'node:fs/promises';
import path from 'node:path';
import { api, claimDevice, loginDemo, makeDataDir, removeDataDir, startRelay } from './lib/relay.mjs';

test('health is served at /api/v1/health and the bare alias', async (t) => {
  const relay = await startRelay();
  t.after(() => relay.stop());

  const prefixed = await api(relay, 'GET', '/health');
  assert.equal(prefixed.status, 200);
  assert.equal(prefixed.body.ok, true);
  assert.equal(prefixed.body.version, relay.config.version);
  assert.equal(typeof prefixed.body.uptimeSec, 'number');
  assert.equal(prefixed.body.devicesOnline, 0);
  assert.equal(prefixed.body.accounts, 0);

  const bare = await api(relay, 'GET', '/health', { prefix: '' });
  assert.equal(bare.status, 200);
  assert.equal(bare.body.ok, true);
});

test('the root endpoint advertises the relay', async (t) => {
  const relay = await startRelay();
  t.after(() => relay.stop());
  const response = await api(relay, 'GET', '/');
  assert.equal(response.status, 200);
  assert.equal(response.body.name, 'excalibur-relay');
  assert.equal(response.body.protocol, 1);
});

test('unknown routes, wrong methods and bad bodies produce JSON errors', async (t) => {
  const relay = await startRelay();
  t.after(() => relay.stop());

  const missing = await api(relay, 'GET', '/nope');
  assert.equal(missing.status, 404);
  assert.equal(missing.body.error, 'not_found');

  const wrongMethod = await api(relay, 'PUT', '/health');
  assert.equal(wrongMethod.status, 405);
  assert.equal(wrongMethod.body.error, 'method_not_allowed');

  const invalidJson = await fetch(`${relay.base}/api/v1/auth/demo`, {
    method: 'POST',
    headers: { 'content-type': 'application/json' },
    body: '{not json',
  });
  assert.equal(invalidJson.status, 400);
  assert.equal((await invalidJson.json()).error, 'bad_request');

  const tooLarge = await api(relay, 'POST', '/auth/demo', {
    body: { name: 'x'.repeat(70 * 1024), pin: '1337' },
  });
  assert.equal(tooLarge.status, 413);
  assert.equal(tooLarge.body.error, 'payload_too_large');

  const upgradeRequired = await api(relay, 'GET', '/ws');
  assert.equal(upgradeRequired.status, 426);
  assert.equal(upgradeRequired.body.error, 'upgrade_required');
});

test('CORS defaults to wildcard and answers preflight', async (t) => {
  const relay = await startRelay();
  t.after(() => relay.stop());

  const get = await fetch(`${relay.base}/api/v1/health`, { headers: { origin: 'https://console.example' } });
  assert.equal(get.headers.get('access-control-allow-origin'), '*');

  const preflight = await fetch(`${relay.base}/api/v1/devices`, {
    method: 'OPTIONS',
    headers: {
      origin: 'https://console.example',
      'access-control-request-method': 'GET',
      'access-control-request-headers': 'authorization',
    },
  });
  assert.equal(preflight.status, 204);
  assert.equal(preflight.headers.get('access-control-allow-origin'), '*');
  assert.match(preflight.headers.get('access-control-allow-methods'), /DELETE/);
  assert.match(preflight.headers.get('access-control-allow-headers'), /authorization/);
});

test('CORS echoes only configured origins', async (t) => {
  const relay = await startRelay({ env: { ALLOW_ORIGIN: 'https://console.example, https://alt.example' } });
  t.after(() => relay.stop());

  const allowed = await fetch(`${relay.base}/api/v1/health`, { headers: { origin: 'https://console.example' } });
  assert.equal(allowed.headers.get('access-control-allow-origin'), 'https://console.example');
  assert.equal(allowed.headers.get('vary'), 'Origin');

  const denied = await fetch(`${relay.base}/api/v1/health`, { headers: { origin: 'https://evil.example' } });
  assert.equal(denied.headers.get('access-control-allow-origin'), null);
});

test('devices can be claimed, listed, read and unbound', async (t) => {
  const relay = await startRelay();
  t.after(() => relay.stop());
  const login = await loginDemo(relay);
  assert.equal(login.status, 'ok');

  const unauthorized = await api(relay, 'POST', '/devices/claim', { body: { name: 'Nope' } });
  assert.equal(unauthorized.status, 401);

  const claimed = await claimDevice(relay, login.token, { name: 'X79 WORKSTATION' });
  assert.match(claimed.deviceId, /^dev_[0-9a-f]{8}$/);
  assert.match(claimed.deviceToken, /^[0-9a-f]{64}$/);

  const list = await api(relay, 'GET', '/devices', { token: login.token });
  assert.equal(list.status, 200);
  assert.equal(list.body.length, 1);
  assert.equal(list.body[0].deviceId, claimed.deviceId);
  assert.equal(list.body[0].name, 'X79 WORKSTATION');
  assert.equal(list.body[0].online, false);
  assert.equal(list.body[0].lastSeen, 0);
  assert.equal(list.body[0].latestTick, null);

  const one = await api(relay, 'GET', `/devices/${claimed.deviceId}`, { token: login.token });
  assert.equal(one.status, 200);
  assert.equal(one.body.deviceId, claimed.deviceId);
  assert.equal(one.body.snapshot, null);
  assert.equal(one.body.tick, null);

  const me = await api(relay, 'GET', '/me', { token: login.token });
  assert.equal(me.body.devices.length, 1);

  const removed = await api(relay, 'DELETE', `/devices/${claimed.deviceId}`, { token: login.token });
  assert.equal(removed.status, 200);
  assert.deepEqual(removed.body, { ok: true, deviceId: claimed.deviceId });

  const gone = await api(relay, 'GET', `/devices/${claimed.deviceId}`, { token: login.token });
  assert.equal(gone.status, 404);

  const removedAgain = await api(relay, 'DELETE', `/devices/${claimed.deviceId}`, { token: login.token });
  assert.equal(removedAgain.status, 404);
});

test('a claim without a name falls back to a default', async (t) => {
  const relay = await startRelay();
  t.after(() => relay.stop());
  const login = await loginDemo(relay);
  const claimed = await api(relay, 'POST', '/devices/claim', { token: login.token, body: { name: '   ' } });
  assert.equal(claimed.status, 200);
  const list = await api(relay, 'GET', '/devices', { token: login.token });
  assert.equal(list.body[0].name, 'My PC');
});

test('devices are isolated per account', async (t) => {
  const relay = await startRelay();
  t.after(() => relay.stop());
  const alice = await loginDemo(relay, { name: 'Alice' });
  const bob = await loginDemo(relay, { name: 'Bob' });
  const claimed = await claimDevice(relay, alice.token, { name: 'Alice Rig' });

  const bobList = await api(relay, 'GET', '/devices', { token: bob.token });
  assert.deepEqual(bobList.body, []);

  const bobGet = await api(relay, 'GET', `/devices/${claimed.deviceId}`, { token: bob.token });
  assert.equal(bobGet.status, 404);

  const bobDelete = await api(relay, 'DELETE', `/devices/${claimed.deviceId}`, { token: bob.token });
  assert.equal(bobDelete.status, 404);

  const health = await api(relay, 'GET', '/health');
  assert.equal(health.body.accounts, 2);
});

test('/auth/* is rate limited per client IP', async (t) => {
  const relay = await startRelay({ env: { AUTH_RATE_PER_MIN: '3' } });
  t.after(() => relay.stop());

  for (let attempt = 0; attempt < 3; attempt += 1) {
    const response = await api(relay, 'POST', '/auth/demo', { body: { name: 'Demo', pin: '1337' } });
    assert.equal(response.status, 200);
  }
  const limited = await api(relay, 'POST', '/auth/demo', { body: { name: 'Demo', pin: '1337' } });
  assert.equal(limited.status, 429);
  assert.equal(limited.body.error, 'rate_limited');
  assert.ok(Number(limited.headers.get('retry-after')) >= 1);
});

test('state survives a restart and the raw device token is never stored', async (t) => {
  const dataDir = await makeDataDir();
  const first = await startRelay({ dataDir });
  /** @type {Awaited<ReturnType<typeof startRelay>>|null} */
  let second = null;
  t.after(async () => {
    await first.stop().catch(() => {});
    if (second) await second.stop().catch(() => {});
    await removeDataDir(dataDir);
  });

  const login = await loginDemo(first, { name: 'Persisted' });
  const claimed = await claimDevice(first, login.token, { name: 'Persistent Rig' });

  // The store writes on a 250 ms debounce; flush through the public store API.
  await first.relay.store.flush();

  const stateFile = path.join(dataDir, 'state.json');
  const raw = await readFile(stateFile, 'utf8');
  assert.equal(raw.includes(claimed.deviceToken), false, 'only the sha256 of the device token is stored');
  const parsed = JSON.parse(raw);
  const record = parsed.devices[claimed.deviceId];
  assert.equal(record.name, 'Persistent Rig');
  assert.equal(record.accountId, login.account.id);
  assert.equal(record.tokenSha256, createHash('sha256').update(claimed.deviceToken).digest('hex'));
  await first.stop({ keepData: true });

  second = await startRelay({ dataDir });
  const relogin = await loginDemo(second, { name: 'Persisted' });
  assert.equal(relogin.account.id, login.account.id);
  const devices = await api(second, 'GET', '/devices', { token: relogin.token });
  assert.equal(devices.body.length, 1);
  assert.equal(devices.body[0].deviceId, claimed.deviceId);
  assert.equal(devices.body[0].name, 'Persistent Rig');

  const sessions = await api(second, 'GET', '/me', { token: login.token });
  assert.equal(sessions.status, 200, 'an existing session JWT keeps working after a restart');
});
