import { readFileSync } from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { randomBytes } from 'node:crypto';

const APP_ROOT = fileURLToPath(new URL('..', import.meta.url));

/**
 * @typedef {object} RetentionConfig
 * @property {number} liveSec forwarded live window advertised to clients
 * @property {number} historySec cached history depth (24 h)
 * @property {number} historyStepSec history ring resolution
 */

/**
 * @typedef {object} RelayConfig
 * @property {string} version
 * @property {number} port
 * @property {string} host
 * @property {string[]} providers enabled sign-in providers: ms | qq | wechat | demo
 * @property {string} publicBaseUrl externally reachable base URL (for OAuth redirects)
 * @property {string} sessionSecret HS256 key for relay session JWTs
 * @property {boolean} sessionSecretEphemeral true when RELAY_SECRET was missing
 * @property {number} sessionTtlSec
 * @property {string} demoPin
 * @property {string} msClientId
 * @property {string} qqAppId
 * @property {string} qqAppKey
 * @property {string} qqRedirectUri
 * @property {string} qqGraphBase
 * @property {string} wechatAppId
 * @property {string} wechatAppSecret
 * @property {string} wechatRedirectUri
 * @property {string} wechatApiBase
 * @property {string} wechatAuthorizeBase
 * @property {string} msAuthority no trailing slash
 * @property {string} msGraph no trailing slash
 * @property {string} msScope
 * @property {string[]} allowOrigins `['*']` or an explicit list
 * @property {string} logLevel
 * @property {string} dataDir absolute
 * @property {{cert: Buffer, key: Buffer}|null} tls
 * @property {boolean} trustProxy
 * @property {number} authRatePerMin
 * @property {number} frameLimitPerMin
 * @property {number} maxPayloadBytes
 * @property {number} maxBufferedBytes
 * @property {number} heartbeatMs
 * @property {number} deadMs
 * @property {number} authTimeoutMs
 * @property {number} pendingTimeoutMs
 * @property {number} defaultIntervalMs
 * @property {number} minIntervalMs
 * @property {number} maxIntervalMs
 * @property {number} stateFlushMs
 * @property {number} historyFlushMs
 * @property {RetentionConfig} retention
 * @property {number} alertRing
 * @property {number} pendingMax
 */

/** @returns {string} */
function readVersion() {
  try {
    const pkg = JSON.parse(readFileSync(new URL('../package.json', import.meta.url), 'utf8'));
    return typeof pkg.version === 'string' ? pkg.version : '0.0.0';
  } catch {
    return '0.0.0';
  }
}

/**
 * @param {string|undefined} value
 * @param {number} fallback
 * @param {{min?: number, max?: number}} [bounds]
 * @returns {number}
 */
function toInt(value, fallback, bounds = {}) {
  if (value === undefined || value === null || String(value).trim() === '') return fallback;
  const parsed = Number.parseInt(String(value).trim(), 10);
  if (!Number.isFinite(parsed)) return fallback;
  const min = bounds.min ?? Number.MIN_SAFE_INTEGER;
  const max = bounds.max ?? Number.MAX_SAFE_INTEGER;
  return Math.min(max, Math.max(min, parsed));
}

/**
 * @param {string|undefined} value
 * @param {boolean} fallback
 * @returns {boolean}
 */
function toBool(value, fallback) {
  if (value === undefined || value === null || String(value).trim() === '') return fallback;
  const norm = String(value).trim().toLowerCase();
  if (['1', 'true', 'yes', 'on'].includes(norm)) return true;
  if (['0', 'false', 'no', 'off'].includes(norm)) return false;
  return fallback;
}

/** @param {string} value */
function stripSlash(value) {
  return value.replace(/\/+$/, '');
}

/**
 * @param {Record<string, string|undefined>} env
 * @returns {{cert: Buffer, key: Buffer}|null}
 */
function resolveTls(env) {
  const certPath = (env.TLS_CERT ?? '').trim();
  const keyPath = (env.TLS_KEY ?? '').trim();
  if (!certPath && !keyPath) return null;
  if (!certPath || !keyPath) {
    throw new Error('TLS_CERT and TLS_KEY must be provided together');
  }
  try {
    return { cert: readFileSync(certPath), key: readFileSync(keyPath) };
  } catch (err) {
    throw new Error(`cannot read TLS material (TLS_CERT/TLS_KEY): ${err.message}`);
  }
}

/**
 * Parse relay configuration from an environment map. Unknown AUTH values and
 * half-configured TLS abort boot instead of failing later on a live socket.
 * @param {Record<string, string|undefined>} [env]
 * @param {Partial<RelayConfig>} [overrides] test/embedding overrides, applied last
 * @returns {RelayConfig}
 */
export function loadConfig(env = process.env, overrides = {}) {
  const rawAuth = String(env.AUTH ?? 'local').trim().toLowerCase();
  const legacy = { both: ['ms', 'qq', 'wechat', 'demo'], all: ['ms', 'qq', 'wechat', 'demo'], ms: ['ms'], demo: ['demo'] };
  const requested = legacy[rawAuth] ?? rawAuth.split(',').map((entry) => entry.trim()).filter(Boolean);
  const providers = [...new Set(requested)];
  const allowedProviders = new Set(['local', 'ms', 'qq', 'wechat', 'demo']);
  for (const provider of providers) {
    if (!allowedProviders.has(provider)) {
      throw new Error(`AUTH contains an unknown provider "${provider}" (allowed: ms,qq,wechat,demo)`);
    }
  }
  if (providers.length === 0) providers.push('local');

  const rawSecret = (env.RELAY_SECRET ?? '').trim();
  const allowOrigin = (env.ALLOW_ORIGIN ?? '*').trim();
  const origins =
    allowOrigin === '' || allowOrigin === '*'
      ? ['*']
      : allowOrigin
          .split(',')
          .map((entry) => entry.trim())
          .filter(Boolean);

  const dataDirEnv = (env.DATA_DIR ?? '').trim();
  const dataDir = dataDirEnv ? path.resolve(process.cwd(), dataDirEnv) : path.join(APP_ROOT, 'data');

  /** @type {RelayConfig} */
  const config = {
    version: readVersion(),

    port: toInt(env.PORT, 8787, { min: 0, max: 65535 }),
    host: (env.HOST ?? '0.0.0.0').trim() || '0.0.0.0',

    providers,
    publicBaseUrl: stripSlash((env.PUBLIC_BASE_URL ?? '').trim()),

    sessionSecret: rawSecret || randomBytes(32).toString('hex'),
    sessionSecretEphemeral: rawSecret === '',
    sessionTtlSec: 30 * 24 * 60 * 60,
    demoPin: (env.DEMO_PIN ?? '1337').trim() || '1337',

    msClientId: (env.MS_CLIENT_ID ?? '').trim(),
    msAuthority: stripSlash((env.MS_AUTHORITY ?? 'https://login.microsoftonline.com/common/oauth2/v2.0').trim()),
    msGraph: stripSlash((env.MS_GRAPH ?? 'https://graph.microsoft.com').trim()),
    msScope: 'openid profile email User.Read offline_access',

    // Mi-Home style self-hosted account: created once on the relay, no third party.
    localAccountName: (env.LOCAL_ACCOUNT_NAME ?? '').trim(),

    qqAppId: (env.QQ_APP_ID ?? '').trim(),
    qqAppKey: (env.QQ_APP_KEY ?? '').trim(),
    qqGraphBase: stripSlash((env.QQ_GRAPH_BASE ?? 'https://graph.qq.com').trim()),
    qqRedirectUri: (env.QQ_REDIRECT_URI ?? '').trim(),

    wechatAppId: (env.WECHAT_APP_ID ?? '').trim(),
    wechatAppSecret: (env.WECHAT_APP_SECRET ?? '').trim(),
    wechatApiBase: stripSlash((env.WECHAT_API_BASE ?? 'https://api.weixin.qq.com').trim()),
    wechatAuthorizeBase: stripSlash((env.WECHAT_AUTHORIZE_BASE ?? 'https://open.weixin.qq.com').trim()),
    wechatRedirectUri: (env.WECHAT_REDIRECT_URI ?? '').trim(),

    allowOrigins: origins.length > 0 ? origins : ['*'],
    logLevel: String(env.LOG_LEVEL ?? 'info').trim().toLowerCase(),

    dataDir,
    tls: resolveTls(env),
    trustProxy: toBool(env.TRUST_PROXY, false),

    authRatePerMin: toInt(env.AUTH_RATE_PER_MIN, 30, { min: 1, max: 100000 }),
    frameLimitPerMin: toInt(env.WS_FRAME_LIMIT_PER_MIN, 200, { min: 1, max: 1000000 }),
    maxPayloadBytes: 1024 * 1024,
    maxBufferedBytes: 4 * 1024 * 1024,

    heartbeatMs: 25_000,
    deadMs: 45_000,
    authTimeoutMs: 10_000,
    pendingTimeoutMs: 15_000,

    defaultIntervalMs: 1000,
    minIntervalMs: 100,
    maxIntervalMs: 60_000,

    stateFlushMs: 30_000,
    historyFlushMs: 60_000,

    retention: { liveSec: 300, historySec: 86_400, historyStepSec: 5 },
    alertRing: 100,
    pendingMax: 500,
  };

  return { ...config, ...overrides };
}
