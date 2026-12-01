import fs from 'node:fs';
import path from 'node:path';
import { RateLimiter } from './ratelimit.mjs';
import { publicAccount } from './store.mjs';

/** Default JSON body cap for REST requests. */
const BODY_LIMIT = 64 * 1024;

/** An HTTP failure with a machine readable code (PROTOCOL.md error-code style). */
class HttpError extends Error {
  /**
   * @param {number} status HTTP status
   * @param {string} code machine readable code, e.g. `unauthorized`
   * @param {string} [message] human readable detail
   */
  constructor(status, code, message = code) {
    super(message);
    this.status = status;
    this.code = code;
  }
}

/**
 * Write a JSON response (no-op when the response already finished).
 * @param {import('node:http').ServerResponse} res
 * @param {number} status
 * @param {unknown} body
 */
/** Minimal dark "return to the app" page used as the OAuth redirect target. */
function authPage({ ok, title, detail, provider }) {
  const accent = ok ? '#30d158' : '#ff453a';
  const glyph = ok ? '✓' : '!';
  return `<!doctype html>
<html lang="zh-CN"><head><meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>Excαlibur · ${title}</title>
<style>
  html,body{height:100%;margin:0}
  body{background:#08090c;color:#f4f5f7;font:15px/1.5 -apple-system,"Segoe UI","Microsoft YaHei",sans-serif;
       display:flex;align-items:center;justify-content:center;padding:24px}
  .card{max-width:380px;width:100%;background:#15171e;border:1px solid rgba(255,255,255,.08);
        border-radius:22px;padding:28px 26px;text-align:center;
        box-shadow:0 24px 70px rgba(0,0,0,.55)}
  .mark{width:56px;height:56px;border-radius:16px;margin:0 auto 16px;display:grid;place-items:center;
        border:1px solid rgba(255,255,255,.12);
        background:linear-gradient(150deg,rgba(139,92,246,.22),rgba(34,211,238,.14));
        font:28px/1 Georgia,serif;color:#c4b5fd}
  .badge{display:inline-flex;align-items:center;gap:7px;font-size:12px;color:${accent};
         border:1px solid ${accent}44;background:${accent}14;padding:4px 10px;border-radius:999px;margin-bottom:10px}
  h1{font-size:19px;margin:8px 0 6px;letter-spacing:-.2px}
  p{margin:0;color:#9aa1af;font-size:13px}
  .hint{margin-top:18px;font-size:12px;color:#656c7a}
</style></head>
<body><div class="card">
  <div class="mark">α</div>
  <div class="badge">${glyph} ${provider}</div>
  <h1>${title}</h1>
  <p>${detail}</p>
  <div class="hint">可以回到 Excαlibur 了，这个页面会自动关闭。</div>
</div>
<script>
  setTimeout(() => { try { window.close(); } catch (e) {} }, 1200);
  try { location.href = 'excalibur://auth'; } catch (e) {}
</script>
</body></html>`;
}

function sendHtml(res, status, html) {
  const body = Buffer.from(html, 'utf8');
  res.writeHead(status, {
    'content-type': 'text/html; charset=utf-8',
    'content-length': String(body.length),
    'cache-control': 'no-store',
  });
  res.end(body);
}

function sendJson(res, status, body) {
  if (res.writableEnded) return;
  const payload = JSON.stringify(body);
  res.statusCode = status;
  res.setHeader('content-type', 'application/json; charset=utf-8');
  res.setHeader('content-length', Buffer.byteLength(payload));
  res.end(payload);
}

/**
 * Read and parse a JSON object body.
 * @param {import('node:http').IncomingMessage} req
 * @param {{limit?: number}} [options]
 * @returns {Promise<any|null>}
 */
function readJsonBody(req, options = {}) {
  const limit = options.limit ?? BODY_LIMIT;
  return new Promise((resolve, reject) => {
    /** @type {Buffer[]} */
    const chunks = [];
    let size = 0;
    let settled = false;
    req.on('data', (chunk) => {
      if (settled) return;
      size += chunk.length;
      if (size > limit) {
        settled = true;
        reject(new HttpError(413, 'payload_too_large', 'request body too large'));
        return;
      }
      chunks.push(chunk);
    });
    req.on('end', () => {
      if (settled) return;
      settled = true;
      if (chunks.length === 0) {
        resolve(null);
        return;
      }
      const text = Buffer.concat(chunks).toString('utf8').trim();
      if (!text) {
        resolve(null);
        return;
      }
      try {
        const parsed = JSON.parse(text);
        if (!parsed || typeof parsed !== 'object' || Array.isArray(parsed)) {
          throw new Error('body must be a JSON object');
        }
        resolve(parsed);
      } catch {
        reject(new HttpError(400, 'bad_request', 'invalid JSON body'));
      }
    });
    req.on('error', (err) => {
      if (settled) return;
      settled = true;
      reject(err);
    });
  });
}

/**
 * Client IP, honouring `X-Forwarded-For` only when TRUST_PROXY is enabled.
 * @param {import('node:http').IncomingMessage} req
 * @param {{trustProxy?: boolean}} config
 * @returns {string}
 */
export function clientIp(req, config) {
  if (config.trustProxy) {
    const forwarded = req.headers['x-forwarded-for'];
    const value = Array.isArray(forwarded) ? forwarded[0] : forwarded;
    if (typeof value === 'string' && value.length > 0) {
      const first = value.split(',')[0].trim();
      if (first) return first;
    }
  }
  const address = req.socket?.remoteAddress ?? 'unknown';
  return address.startsWith('::ffff:') ? address.slice(7) : address;
}

/**
 * Strip the documented `/api/v1` base prefix and the trailing slash. The bare
 * paths (`/health`) stay accepted so a plain `curl http://host/health` works.
 * @param {string} pathname
 * @returns {string}
 */
function normalizePath(pathname) {
  let path = pathname;
  if (path.length > 1 && path.endsWith('/')) path = path.slice(0, -1);
  if (path === '/api/v1' || path === '/api/v1/') return '/';
  if (path.startsWith('/api/v1/')) return path.slice('/api/v1'.length);
  return path;
}

/**
 * CORS handling for the web console. `ALLOW_ORIGIN=*` answers `*`, otherwise
 * only configured origins are echoed.
 * @param {string[]} allowOrigins
 */
function createCors(allowOrigins) {
  const wildcard = allowOrigins.includes('*');
  return {
    /**
     * @param {import('node:http').IncomingMessage} req
     * @param {import('node:http').ServerResponse} res
     */
    decorate(req, res) {
      const origin = req.headers.origin;
      if (typeof origin !== 'string' || origin.length === 0) return;
      if (wildcard) {
        res.setHeader('access-control-allow-origin', '*');
        return;
      }
      if (allowOrigins.includes(origin)) {
        res.setHeader('access-control-allow-origin', origin);
        res.setHeader('vary', 'Origin');
      }
    },
    /**
     * @param {import('node:http').IncomingMessage} req
     * @param {import('node:http').ServerResponse} res
     */
    preflight(req, res) {
      res.setHeader('access-control-allow-methods', 'GET, POST, DELETE, OPTIONS');
      res.setHeader('access-control-allow-headers', 'authorization, content-type');
      res.setHeader('access-control-max-age', '600');
      res.statusCode = 204;
      res.end();
    },
  };
}

/**
 * @typedef {object} Route
 * @property {string} method
 * @property {string} pattern
 * @property {string[]} segments
 * @property {boolean} auth
 * @property {(ctx: any) => any} handler
 */

/**
 * @param {Route} route
 * @param {string} pathname
 * @returns {Record<string, string>|null} params, or null when no match
 */
function matchPath(route, pathname) {
  const parts = pathname.split('/').filter(Boolean);
  if (parts.length !== route.segments.length) return null;
  /** @type {Record<string, string>} */
  const params = {};
  for (let i = 0; i < parts.length; i += 1) {
    const segment = route.segments[i];
    if (segment.startsWith(':')) {
      try {
        params[segment.slice(1)] = decodeURIComponent(parts[i]);
      } catch {
        return null;
      }
    } else if (segment !== parts[i]) {
      return null;
    }
  }
  return params;
}

/**
 * @param {{method: string, pattern: string, auth?: boolean, handler: (ctx: any) => any}[]} definitions
 * @returns {Route[]}
 */
function buildRoutes(definitions) {
  return definitions.map((definition) => ({
    method: definition.method,
    pattern: definition.pattern,
    segments: definition.pattern.split('/').filter(Boolean),
    auth: definition.auth === true,
    handler: definition.handler,
  }));
}

/**
 * The relay REST API (PROTOCOL.md §6). Routes are dual-mounted: the documented
 * `/api/v1/<path>` prefix and the bare `/<path>` alias.
 * @param {{
 *   config: import('./config.mjs').RelayConfig,
 *   store: import('./store.mjs').Store,
 *   hub: import('./hub.mjs').Hub,
 *   auth: import('./auth.mjs').AuthService,
 *   log: import('./log.mjs').Logger,
 *   startedAt?: number,
 * }} options
 * @returns {(req: import('node:http').IncomingMessage, res: import('node:http').ServerResponse) => Promise<void>}
 */
export function createApi(options) {
  const { config, store, hub, auth, log } = options;
  const startedAt = options.startedAt ?? Date.now();
  const cors = createCors(config.allowOrigins);
  const authLimiter = new RateLimiter({ limit: config.authRatePerMin, windowMs: 60_000 });

  /**
   * @param {import('node:http').IncomingMessage} req
   * @returns {any}
   */
  const requireAccount = (req) => {
    const header = req.headers.authorization;
    if (typeof header !== 'string' || !header.toLowerCase().startsWith('bearer ')) {
      throw new HttpError(401, 'unauthorized', 'missing bearer token');
    }
    const token = header.slice(7).trim();
    const result = auth.authenticate(token);
    if (!result.ok) throw new HttpError(401, 'unauthorized', result.reason);
    return result.account;
  };

  const routes = buildRoutes([
    {
      method: 'GET',
      pattern: '/',
      handler: () => ({
        body: {
          name: 'excalibur-relay',
          version: config.version,
          protocol: 1,
          mode: config.tls ? 'https' : 'http',
          endpoints: ['/health', '/providers', '/auth/local/status', '/auth/local/setup', '/auth/local/login', '/auth/local/pair', '/pair/code', '/auth/device-code', '/auth/poll', '/auth/start', '/auth/session', '/auth/callback', '/auth/demo', '/me', '/devices'],
        },
      }),
    },
    {
      method: 'GET',
      pattern: '/version.json',
      handler: async () => {
        const file = path.join(config.dataDir, 'version.json');
        try {
          const raw = await fs.promises.readFile(file, 'utf8');
          return { body: JSON.parse(raw) };
        } catch {
          return { status: 404, body: { error: 'no_version_file' } };
        }
      },
    },
    {
      method: 'GET',
      pattern: '/health',
      handler: () => ({
        body: {
          ok: true,
          version: config.version,
          uptimeSec: Math.floor((Date.now() - startedAt) / 1000),
          devicesOnline: hub.devicesOnline(),
          accounts: store.accountCount(),
        },
      }),
    },
    {
      method: 'POST',
      pattern: '/auth/device-code',
      handler: async () => {
        const result = await auth.startDeviceCode();
        if (!result.ok) throw new HttpError(result.status, result.code, result.message);
        return { body: result.value };
      },
    },
    {
      method: 'GET',
      pattern: '/providers',
      handler: () => ({ body: { providers: auth.listProviders() } }),
    },
    {
      method: 'GET',
      pattern: '/auth/local/status',
      handler: () => {
        const status = auth.localStatus();
        return { body: { enabled: auth.localEnabled, ...status } };
      },
    },
    {
      method: 'POST',
      pattern: '/auth/local/setup',
      handler: async ({ body }) => {
        const result = await auth.localSetup(body?.name, body?.passphrase);
        if (!result.ok) throw new HttpError(result.status, result.code, result.message);
        return { body: result.value };
      },
    },
    {
      method: 'POST',
      pattern: '/auth/local/login',
      handler: ({ body }) => {
        const result = auth.localLogin(body?.name, body?.passphrase);
        if (!result.ok) throw new HttpError(result.status, result.code, result.message);
        return { body: result.value };
      },
    },
    {
      method: 'POST',
      pattern: '/auth/local/pair',
      handler: ({ body }) => {
        const result = auth.redeemPairCode(body?.code);
        if (!result.ok) throw new HttpError(result.status, result.code, result.message);
        return { body: result.value };
      },
    },
    {
      method: 'POST',
      pattern: '/pair/code',
      auth: true,
      handler: ({ account }) => {
        const result = auth.createPairCode(account.id);
        return { body: result.value };
      },
    },
    {
      method: 'POST',
      pattern: '/auth/start',
      handler: ({ body }) => {
        const provider = body?.provider;
        if (typeof provider !== 'string' || provider.length === 0) {
          throw new HttpError(400, 'bad_request', 'provider is required');
        }
        const result = auth.startRedirect(provider.toLowerCase());
        if (!result.ok) throw new HttpError(result.status, result.code, result.message);
        return { body: result.value };
      },
    },
    {
      method: 'POST',
      pattern: '/auth/session',
      handler: ({ body }) => {
        const state = body?.state;
        if (typeof state !== 'string' || state.length === 0) {
          throw new HttpError(400, 'bad_request', 'state is required');
        }
        const result = auth.pollRedirect(state);
        if (!result.ok) throw new HttpError(result.status, result.code, result.message);
        return { body: result.value };
      },
    },
    {
      method: 'GET',
      pattern: '/auth/callback',
      handler: async ({ req, res, url }) => {
        const provider = (url.searchParams.get('provider') ?? '').toLowerCase();
        const params = {
          code: url.searchParams.get('code') ?? undefined,
          state: url.searchParams.get('state') ?? undefined,
          error: url.searchParams.get('error') ?? undefined,
          errorDescription: url.searchParams.get('error_description') ?? undefined,
        };
        const known = auth.listProviders().some((entry) => entry.id === provider && entry.kind === 'redirect');
        const result = known
          ? await auth.completeRedirect(provider, params)
          : { ok: false, status: 400, code: 'unknown_provider', message: `unknown provider "${provider}"` };
        const label = provider === 'qq' ? 'QQ' : provider === 'wechat' ? '微信' : provider || '账号';
        const html = result.ok
          ? authPage({ ok: true, provider: label, title: '登录成功', detail: `已用 ${result.value.account.name} 登录，回到 Excαlibur 即可看到设备。` })
          : authPage({ ok: false, provider: label, title: '登录未完成', detail: result.message || '授权被取消或已过期，请重试。' });
        sendHtml(res, result.ok ? 200 : 400, html);
        void req;
      },
    },
    {
      method: 'POST',
      pattern: '/auth/poll',
      handler: async ({ body }) => {
        const deviceCode = body?.deviceCode;
        if (typeof deviceCode !== 'string' || deviceCode.length === 0) {
          throw new HttpError(400, 'bad_request', 'deviceCode is required');
        }
        const result = await auth.pollDeviceCode(deviceCode);
        if (!result.ok) throw new HttpError(result.status, result.code, result.message);
        return { body: result.value };
      },
    },
    {
      method: 'POST',
      pattern: '/auth/demo',
      handler: ({ body }) => {
        const result = auth.demoLogin(body?.name, body?.pin);
        if (!result.ok) throw new HttpError(result.status, result.code, result.message);
        return { body: result.value };
      },
    },
    {
      method: 'GET',
      pattern: '/me',
      auth: true,
      handler: ({ account }) => ({
        body: { account: publicAccount(account), devices: hub.listDevices(account.id) },
      }),
    },
    {
      method: 'POST',
      pattern: '/devices/claim',
      auth: true,
      handler: ({ body, account }) => ({ body: hub.claimDevice(account.id, { name: body?.name, model: body?.model }) }),
    },
    {
      method: 'POST',
      pattern: '/remote/credentials',
      auth: true,
      handler: async ({ body, account, device }) => {
        let id = device?.deviceId ?? body?.deviceId;
        if (!id) {
          const mine = hub.listDevices(account.id) || [];
          id = mine[0]?.deviceId;
        }
        if (!id) throw new HttpError(400, 'bad_request', '还没有绑定设备，请先登录一次让电脑完成绑定');
        const result = await auth.issueRemoteCredentials(account, id, body?.pin);
        if (!result.ok) throw new HttpError(result.status, result.code, result.message);
        return { body: result.value };
      },
    },
    {
      method: 'POST',
      pattern: '/remote/join',
      handler: ({ body }) => {
        const result = auth.joinRemote(body?.deviceCode, body?.pin);
        if (!result.ok) throw new HttpError(result.status, result.code, result.message);
        return { body: result.value };
      },
    },
    {
      method: 'GET',
      pattern: '/devices',
      auth: true,
      handler: ({ account }) => ({ body: hub.listDevices(account.id) }),
    },
    {
      method: 'GET',
      pattern: '/devices/:id',
      auth: true,
      handler: ({ params, account }) => {
        const device = hub.getDevice(account.id, params.id);
        if (!device) throw new HttpError(404, 'not_found', 'device not found');
        return { body: device };
      },
    },
    {
      method: 'DELETE',
      pattern: '/devices/:id',
      auth: true,
      handler: async ({ params, account }) => {
        const removed = await hub.unbindDevice(account.id, params.id);
        if (!removed) throw new HttpError(404, 'not_found', 'device not found');
        return { body: { ok: true, deviceId: removed.deviceId } };
      },
    },
    {
      method: 'GET',
      pattern: '/ws',
      handler: () => {
        throw new HttpError(426, 'upgrade_required', 'WebSocket upgrade required');
      },
    },
  ]);

  /**
   * @param {import('node:http').IncomingMessage} req
   * @param {import('node:http').ServerResponse} res
   * @returns {Promise<void>}
   */
  return async function handle(req, res) {
    const started = Date.now();
    const url = new URL(req.url ?? '/', 'http://relay.invalid');
    const pathname = normalizePath(url.pathname);
    let status = 200;

    res.setHeader('x-content-type-options', 'nosniff');
    res.setHeader('cache-control', 'no-store');
    cors.decorate(req, res);

    try {
      if (req.method === 'OPTIONS') {
        cors.preflight(req, res);
        status = 204;
        return;
      }

      const pathMatches = routes
        .map((candidate) => ({ candidate, params: matchPath(candidate, pathname) }))
        .filter((entry) => entry.params !== null);
      const route = pathMatches.find((entry) => entry.candidate.method === req.method);
      if (!route) {
        if (pathMatches.length === 0) throw new HttpError(404, 'not_found', `no route for ${pathname}`);
        throw new HttpError(405, 'method_not_allowed', `${req.method} not allowed for ${pathname}`);
      }

      if (pathname.startsWith('/auth/')) {
        const limit = authLimiter.take(clientIp(req, config));
        if (!limit.ok) {
          res.setHeader('retry-after', String(Math.ceil(limit.retryAfterMs / 1000)));
          throw new HttpError(429, 'rate_limited', 'too many auth requests');
        }
      }

      const account = route.candidate.auth ? requireAccount(req) : null;
      const body = req.method === 'POST' ? await readJsonBody(req) : null;
      const result = await route.candidate.handler({
        req,
        res,
        url,
        params: route.params ?? {},
        body,
        account,
      });
      if (res.writableEnded) return;
      status = result?.status ?? 200;
      sendJson(res, status, result?.body ?? { ok: true });
    } catch (err) {
      if (err instanceof HttpError) {
        status = err.status;
        sendJson(res, err.status, { error: err.code, message: err.message });
      } else {
        status = 500;
        log.error('http.unhandled', { method: req.method, path: pathname, error: err?.message });
        sendJson(res, 500, { error: 'internal', message: 'internal error' });
      }
    } finally {
      log.debug('http.request', {
        method: req.method,
        path: pathname,
        status,
        ms: Date.now() - started,
      });
    }
  };
}
