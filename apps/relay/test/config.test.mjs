import test from 'node:test';
import assert from 'node:assert/strict';
import path from 'node:path';
import { loadConfig } from '../src/config.mjs';

test('config defaults match the documented deployment defaults', () => {
  const config = loadConfig({});
  assert.deepEqual(config.providers, ['local']);
  assert.equal(config.port, 8787);
  assert.equal(config.host, '0.0.0.0');
  assert.deepEqual(config.allowOrigins, ['*']);
  assert.deepEqual(config.retention, { liveSec: 300, historySec: 86_400, historyStepSec: 5 });
  assert.equal(config.alertRing, 100);
  assert.equal(config.pendingTimeoutMs, 15_000);
  assert.equal(config.heartbeatMs, 25_000);
  assert.equal(config.deadMs, 45_000);
  assert.equal(config.maxPayloadBytes, 1024 * 1024);
  assert.equal(config.sessionTtlSec, 30 * 24 * 60 * 60);
  assert.equal(config.tls, null);
  assert.deepEqual(config.allowOrigins, ['*']);
  assert.equal(config.msAuthority, 'https://login.microsoftonline.com/common/oauth2/v2.0');
  assert.equal(config.msGraph, 'https://graph.microsoft.com');
});

test('AUTH only accepts both, ms or demo', () => {
  assert.throws(() => loadConfig({ AUTH: 'magic' }), /AUTH contains an unknown provider/);
  assert.deepEqual(loadConfig({ AUTH: ' MS ' }).providers, ['ms']);
  assert.deepEqual(loadConfig({ AUTH: 'demo' }).providers, ['demo']);
});

test('a missing RELAY_SECRET produces an ephemeral key and flags it', () => {
  const ephemeral = loadConfig({});
  assert.equal(ephemeral.sessionSecretEphemeral, true);
  assert.match(ephemeral.sessionSecret, /^[0-9a-f]{64}$/);

  const configured = loadConfig({ RELAY_SECRET: 'a-fixed-secret' });
  assert.equal(configured.sessionSecretEphemeral, false);
  assert.equal(configured.sessionSecret, 'a-fixed-secret');
});

test('CORS origins are parsed from the comma separated env value', () => {
  assert.deepEqual(loadConfig({ ALLOW_ORIGIN: 'https://a.example' }).allowOrigins, ['https://a.example']);
  assert.deepEqual(loadConfig({ ALLOW_ORIGIN: 'https://a.example, https://b.example' }).allowOrigins, [
    'https://a.example',
    'https://b.example',
  ]);
  assert.deepEqual(loadConfig({ ALLOW_ORIGIN: '' }).allowOrigins, ['*']);
  assert.deepEqual(loadConfig({ ALLOW_ORIGIN: '*' }).allowOrigins, ['*']);
});

test('numeric and boolean env values are clamped and parsed', () => {
  assert.equal(loadConfig({ PORT: '0' }).port, 0);
  assert.equal(loadConfig({ PORT: 'nope' }).port, 8787);
  assert.equal(loadConfig({ PORT: '70000' }).port, 65535);
  assert.equal(loadConfig({ AUTH_RATE_PER_MIN: '0' }).authRatePerMin, 1);
  assert.equal(loadConfig({ WS_FRAME_LIMIT_PER_MIN: '5' }).frameLimitPerMin, 5);
  assert.equal(loadConfig({ TRUST_PROXY: 'yes' }).trustProxy, true);
  assert.equal(loadConfig({ TRUST_PROXY: '0' }).trustProxy, false);
});

test('DATA_DIR is resolved against the working directory', () => {
  const relative = loadConfig({ DATA_DIR: 'relay-data' });
  assert.equal(relative.dataDir, path.resolve(process.cwd(), 'relay-data'));
  const absolute = loadConfig({ DATA_DIR: 'D:\\relay-data' });
  assert.equal(absolute.dataDir, 'D:\\relay-data');
});

test('Microsoft endpoints lose a trailing slash and tests can override them', () => {
  const config = loadConfig({
    MS_AUTHORITY: 'http://127.0.0.1:9999/common/oauth2/v2.0/',
    MS_GRAPH: 'http://127.0.0.1:9999/',
    MS_CLIENT_ID: ' client ',
  });
  assert.equal(config.msAuthority, 'http://127.0.0.1:9999/common/oauth2/v2.0');
  assert.equal(config.msGraph, 'http://127.0.0.1:9999');
  assert.equal(config.msClientId, 'client');
});

test('TLS needs both files and fails fast when they cannot be read', () => {
  assert.throws(() => loadConfig({ TLS_CERT: 'cert.pem' }), /TLS_CERT and TLS_KEY must be provided together/);
  assert.throws(
    () => loadConfig({ TLS_CERT: 'missing-cert.pem', TLS_KEY: 'missing-key.pem' }),
    /cannot read TLS material/,
  );
});

test('overrides win over the environment for embedded/test use', () => {
  const config = loadConfig({ PORT: '1234' }, { port: 0, host: '127.0.0.1', pendingTimeoutMs: 50 });
  assert.equal(config.port, 0);
  assert.equal(config.host, '127.0.0.1');
  assert.equal(config.pendingTimeoutMs, 50);
});
