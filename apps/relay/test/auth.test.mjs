import test from 'node:test';
import assert from 'node:assert/strict';
import http from 'node:http';
import { createHash } from 'node:crypto';
import { hashToken, signSession, verifySession } from '../src/auth.mjs';
import { api, loginDemo, startRelay } from './lib/relay.mjs';

const SECRET = 'unit-test-secret-0123456789abcdef';

/** @param {import('node:http').ServerResponse} res @param {number} status @param {any} body */
function respond(res, status, body) {
  const payload = JSON.stringify(body);
  res.writeHead(status, { 'content-type': 'application/json', 'content-length': Buffer.byteLength(payload) });
  res.end(payload);
}

/**
 * Minimal Microsoft identity platform + Graph double.
 * @param {{pollsBeforeSuccess?: number, graphStatus?: number, expiresIn?: number, oid?: string}} [options]
 */
async function createMockMicrosoft(options = {}) {
  const state = {
    deviceCodeRequests: [],
    tokenRequests: [],
    graphAuthHeaders: [],
    tokenPolls: 0,
  };
  const pollsBeforeSuccess = options.pollsBeforeSuccess ?? 1;
  const server = http.createServer((req, res) => {
    const url = new URL(req.url, 'http://mock');
    const chunks = [];
    req.on('data', (chunk) => chunks.push(chunk));
    req.on('end', () => {
      const form = new URLSearchParams(Buffer.concat(chunks).toString('utf8'));
      if (url.pathname === '/common/oauth2/v2.0/devicecode') {
        state.deviceCodeRequests.push(Object.fromEntries(form));
        respond(res, 200, {
          device_code: 'device-code-123',
          user_code: 'ABCD-EFGH',
          verification_uri: 'https://microsoft.com/devicelogin',
          expires_in: options.expiresIn ?? 900,
          interval: 5,
          message: 'To sign in, use a web browser',
        });
        return;
      }
      if (url.pathname === '/common/oauth2/v2.0/token') {
        state.tokenRequests.push(Object.fromEntries(form));
        state.tokenPolls += 1;
        if (state.tokenPolls <= pollsBeforeSuccess) {
          respond(res, 400, { error: 'authorization_pending', error_description: 'pending' });
          return;
        }
        respond(res, 200, {
          token_type: 'Bearer',
          access_token: 'ms-access-token-value',
          refresh_token: 'ms-refresh-token-value',
          expires_in: 3600,
          scope: 'openid profile email User.Read',
        });
        return;
      }
      if (url.pathname === '/v1.0/me') {
        state.graphAuthHeaders.push(req.headers.authorization);
        if (options.graphStatus && options.graphStatus !== 200) {
          respond(res, options.graphStatus, { error: { code: 'internal' } });
          return;
        }
        respond(res, 200, {
          id: options.oid ?? 'graph-oid-1',
          displayName: 'Ada Lovelace',
          mail: 'ada@example.com',
          userPrincipalName: 'ada@corp.example.com',
        });
        return;
      }
      respond(res, 404, { error: 'not_found' });
    });
  });

  await new Promise((resolve) => server.listen(0, '127.0.0.1', resolve));
  const port = server.address().port;
  return {
    state,
    authority: `http://127.0.0.1:${port}/common/oauth2/v2.0`,
    graph: `http://127.0.0.1:${port}`,
    async close() {
      await new Promise((resolve) => {
        server.close(resolve);
        server.closeAllConnections?.();
      });
    },
  };
}

/** @param {string} token */
function decodeClaims(token) {
  return JSON.parse(Buffer.from(token.split('.')[1], 'base64url').toString('utf8'));
}

test('session JWTs are signed, verified and rejected when tampered with', () => {
  const now = Math.floor(Date.now() / 1000);
  const token = signSession(
    { sub: 'acc-1', name: 'Ada', email: 'ada@example.com', iat: now, exp: now + 60, jti: 'j1' },
    SECRET,
  );
  assert.equal(token.split('.').length, 3);
  const verified = verifySession(token, SECRET);
  assert.equal(verified.ok, true);
  assert.equal(verified.claims.sub, 'acc-1');
  assert.equal(verified.claims.jti, 'j1');

  const [header, payload, signature] = token.split('.');
  const forged = Buffer.from(
    JSON.stringify({ sub: 'acc-2', name: 'Mallory', iat: now, exp: now + 60 }),
  ).toString('base64url');
  assert.deepEqual(verifySession(`${header}.${forged}.${signature}`, SECRET), {
    ok: false,
    reason: 'bad_signature',
  });
  assert.equal(verifySession(token, 'another-secret-another-secret').ok, false);

  const expired = signSession({ sub: 'acc-1', iat: now - 10, exp: now - 5 }, SECRET);
  assert.deepEqual(verifySession(expired, SECRET), { ok: false, reason: 'expired' });

  const noneAlg = `${Buffer.from(JSON.stringify({ alg: 'none' })).toString('base64url')}.${payload}.`;
  assert.deepEqual(verifySession(noneAlg, SECRET), { ok: false, reason: 'unsupported_alg' });
  assert.deepEqual(verifySession('not-a-jwt', SECRET), { ok: false, reason: 'malformed_token' });
});

test('hashToken is a stable sha256 hex digest', () => {
  assert.equal(hashToken('abc'), createHash('sha256').update('abc').digest('hex'));
  assert.match(hashToken('abc'), /^[0-9a-f]{64}$/);
  assert.notEqual(hashToken('abc'), hashToken('abd'));
});

test('demo login issues a relay JWT and is stable per name', async (t) => {
  const relay = await startRelay();
  t.after(() => relay.stop());

  const first = await loginDemo(relay, { name: 'Demo Rig' });
  assert.equal(first.status, 'ok');
  assert.equal(typeof first.token, 'string');
  const claims = decodeClaims(first.token);
  assert.equal(claims.sub, first.account.id);
  assert.equal(claims.name, 'Demo Rig');
  assert.equal(claims.exp - claims.iat, 30 * 24 * 60 * 60);
  assert.match(claims.jti, /^[0-9a-f]{24}$/);

  const second = await loginDemo(relay, { name: 'Demo Rig' });
  assert.equal(second.account.id, first.account.id);

  const other = await loginDemo(relay, { name: 'Another Rig' });
  assert.notEqual(other.account.id, first.account.id);

  const me = await api(relay, 'GET', '/me', { token: first.token });
  assert.equal(me.status, 200);
  assert.equal(me.body.account.id, first.account.id);
  assert.deepEqual(me.body.devices, []);

  const anonymous = await api(relay, 'GET', '/me');
  assert.equal(anonymous.status, 401);
  assert.equal(anonymous.body.error, 'unauthorized');

  const badToken = await api(relay, 'GET', '/me', { token: `${first.token}x` });
  assert.equal(badToken.status, 401);
});

test('demo login rejects a wrong PIN and a missing name', async (t) => {
  const relay = await startRelay();
  t.after(() => relay.stop());

  const wrongPin = await api(relay, 'POST', '/auth/demo', { body: { name: 'Demo Rig', pin: '0000' } });
  assert.equal(wrongPin.status, 401);
  assert.equal(wrongPin.body.error, 'bad_pin');

  const numericPin = await api(relay, 'POST', '/auth/demo', { body: { name: 'Demo Rig', pin: 1337 } });
  assert.equal(numericPin.status, 200);

  const noName = await api(relay, 'POST', '/auth/demo', { body: { pin: '1337' } });
  assert.equal(noName.status, 400);
  assert.equal(noName.body.error, 'bad_request');
});

test('AUTH=demo disables the Microsoft endpoints', async (t) => {
  const relay = await startRelay({ env: { AUTH: 'demo' } });
  t.after(() => relay.stop());
  const response = await api(relay, 'POST', '/auth/device-code');
  assert.equal(response.status, 403);
  assert.equal(response.body.error, 'auth_mode_disabled');
});

test('AUTH=ms disables demo login and needs MS_CLIENT_ID', async (t) => {
  const relay = await startRelay({ env: { AUTH: 'ms', MS_CLIENT_ID: '' } });
  t.after(() => relay.stop());

  const demo = await api(relay, 'POST', '/auth/demo', { body: { name: 'x', pin: '1337' } });
  assert.equal(demo.status, 403);
  assert.equal(demo.body.error, 'auth_mode_disabled');

  const deviceCode = await api(relay, 'POST', '/auth/device-code');
  assert.equal(deviceCode.status, 503);
  assert.equal(deviceCode.body.error, 'auth_not_configured');
});

test('Microsoft device code flow mints a relay JWT keyed by the Graph id', async (t) => {
  const microsoft = await createMockMicrosoft({ pollsBeforeSuccess: 1 });
  t.after(() => microsoft.close());
  const relay = await startRelay({
    logLevel: 'debug',
    env: {
      AUTH: 'ms',
      MS_CLIENT_ID: 'public-client-id',
      MS_AUTHORITY: microsoft.authority,
      MS_GRAPH: microsoft.graph,
    },
  });
  t.after(() => relay.stop());

  const started = await api(relay, 'POST', '/auth/device-code');
  assert.equal(started.status, 200);
  assert.deepEqual(started.body, {
    deviceCode: 'device-code-123',
    userCode: 'ABCD-EFGH',
    verificationUri: 'https://microsoft.com/devicelogin',
    interval: 5,
    expiresIn: 900,
    clientId: 'public-client-id',
  });

  const sent = microsoft.state.deviceCodeRequests[0];
  assert.equal(sent.client_id, 'public-client-id');
  assert.match(sent.scope, /openid profile email User\.Read offline_access/);

  const pending = await api(relay, 'POST', '/auth/poll', { body: { deviceCode: 'device-code-123' } });
  assert.equal(pending.status, 200);
  assert.deepEqual(pending.body, { status: 'pending' });

  const success = await api(relay, 'POST', '/auth/poll', { body: { deviceCode: 'device-code-123' } });
  assert.equal(success.status, 200);
  assert.equal(success.body.status, 'ok');
  assert.equal(success.body.account.id, 'graph-oid-1');
  assert.equal(success.body.account.name, 'Ada Lovelace');
  assert.equal(success.body.account.email, 'ada@example.com');
  assert.deepEqual(success.body.devices, []);

  const claims = decodeClaims(success.body.token);
  assert.equal(claims.sub, 'graph-oid-1');
  assert.equal(claims.email, 'ada@example.com');

  const claimsFromGraph = microsoft.state.tokenRequests[1];
  assert.equal(claimsFromGraph.grant_type, 'urn:ietf:params:oauth:grant-type:device_code');
  assert.equal(claimsFromGraph.client_id, 'public-client-id');
  assert.deepEqual(microsoft.state.graphAuthHeaders, ['Bearer ms-access-token-value']);

  assert.equal(success.body.token.includes('ms-access-token-value'), false);
  assert.equal(
    relay.logs.some((line) => line.includes('ms-access-token-value') || line.includes(success.body.token)),
    false,
    'neither the Microsoft access token nor the relay JWT is ever logged',
  );

  const me = await api(relay, 'GET', '/me', { token: success.body.token });
  assert.equal(me.status, 200);
  assert.equal(me.body.account.id, 'graph-oid-1');

  const health = await api(relay, 'GET', '/health');
  assert.equal(health.body.accounts, 1);
});

test('a second Microsoft sign-in reuses the same account and lists its devices', async (t) => {
  const microsoft = await createMockMicrosoft({ pollsBeforeSuccess: 0 });
  t.after(() => microsoft.close());
  const relay = await startRelay({
    env: {
      AUTH: 'both',
      MS_CLIENT_ID: 'public-client-id',
      MS_AUTHORITY: microsoft.authority,
      MS_GRAPH: microsoft.graph,
    },
  });
  t.after(() => relay.stop());

  await api(relay, 'POST', '/auth/device-code');
  const first = await api(relay, 'POST', '/auth/poll', { body: { deviceCode: 'device-code-123' } });
  assert.equal(first.body.status, 'ok');

  const claimed = await api(relay, 'POST', '/devices/claim', {
    token: first.body.token,
    body: { name: 'X79', model: 'custom' },
  });
  assert.equal(claimed.status, 200);

  await api(relay, 'POST', '/auth/device-code');
  const second = await api(relay, 'POST', '/auth/poll', { body: { deviceCode: 'device-code-123' } });
  assert.equal(second.body.status, 'ok');
  assert.equal(second.body.account.id, first.body.account.id);
  assert.equal(second.body.devices.length, 1);
  assert.equal(second.body.devices[0].deviceId, claimed.body.deviceId);

  const health = await api(relay, 'GET', '/health');
  assert.equal(health.body.accounts, 1);
});

test('unknown and expired device codes are rejected', async (t) => {
  const microsoft = await createMockMicrosoft({ expiresIn: 0 });
  t.after(() => microsoft.close());
  const relay = await startRelay({
    env: {
      AUTH: 'ms',
      MS_CLIENT_ID: 'public-client-id',
      MS_AUTHORITY: microsoft.authority,
      MS_GRAPH: microsoft.graph,
    },
  });
  t.after(() => relay.stop());

  const unknown = await api(relay, 'POST', '/auth/poll', { body: { deviceCode: 'nope' } });
  assert.equal(unknown.status, 400);
  assert.equal(unknown.body.error, 'invalid_device_code');

  await api(relay, 'POST', '/auth/device-code');
  const expired = await api(relay, 'POST', '/auth/poll', { body: { deviceCode: 'device-code-123' } });
  assert.equal(expired.status, 400);
  assert.equal(expired.body.error, 'expired_token');
});

test('a failing Graph /me surfaces as graph_unavailable', async (t) => {
  const microsoft = await createMockMicrosoft({ pollsBeforeSuccess: 0, graphStatus: 500 });
  t.after(() => microsoft.close());
  const relay = await startRelay({
    env: {
      AUTH: 'ms',
      MS_CLIENT_ID: 'public-client-id',
      MS_AUTHORITY: microsoft.authority,
      MS_GRAPH: microsoft.graph,
    },
  });
  t.after(() => relay.stop());

  await api(relay, 'POST', '/auth/device-code');
  const response = await api(relay, 'POST', '/auth/poll', { body: { deviceCode: 'device-code-123' } });
  assert.equal(response.status, 502);
  assert.equal(response.body.error, 'graph_unavailable');
});
