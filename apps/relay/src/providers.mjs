/**
 * Redirect-based identity providers (QQ Connect / WeChat Open Platform).
 *
 * Both are plain OAuth 2.0 authorization-code flows, so the relay only needs to
 * build the authorize URL, exchange the code server-side, and fetch a profile.
 * Tokens never leave the relay; the app only ever receives a relay JWT.
 *
 * @typedef {{
 *   id: 'qq'|'wechat',
 *   label: string,
 *   accent: string,
 *   kind: 'redirect',
 *   authorizeUrl: (state: string) => string,
 *   exchange: (code: string) => Promise<{accessToken: string, openId: string, unionId?: string}>,
 *   profile: (token: {accessToken: string, openId: string, unionId?: string}) => Promise<{id: string, name: string, email: string, avatar: string}>,
 * }} RedirectProvider
 */

const TIMEOUT_MS = 12_000;

async function fetchJson(fetchImpl, url, what) {
  const controller = new AbortController();
  const timer = setTimeout(() => controller.abort(), TIMEOUT_MS);
  try {
    const response = await fetchImpl(url, { signal: controller.signal, headers: { accept: 'application/json' } });
    const text = await response.text();
    if (!response.ok) throw new Error(`${what}: HTTP ${response.status}`);
    return parseLooseJson(text);
  } finally {
    clearTimeout(timer);
  }
}

/**
 * QQ's graph endpoints answer with JSONP unless `fmt=json`, and even then the
 * `/me` call sometimes keeps the `callback( ... );` wrapper.
 */
export function parseLooseJson(text) {
  const trimmed = String(text ?? '').trim();
  const start = trimmed.indexOf('{');
  const end = trimmed.lastIndexOf('}');
  if (start < 0 || end <= start) throw new Error('provider returned no JSON object');
  return JSON.parse(trimmed.slice(start, end + 1));
}

/**
 * @param {import('./config.mjs').RelayConfig} config
 * @param {typeof fetch} fetchImpl
 * @returns {RedirectProvider|null}
 */
export function createQQProvider(config, fetchImpl) {
  if (!config.qqAppId || !config.qqAppKey) return null;
  const base = config.qqGraphBase;
  const redirectUri = config.qqRedirectUri;

  return {
    id: 'qq',
    label: 'QQ',
    accent: '#12b7f5',
    kind: 'redirect',
    authorizeUrl(state) {
      const params = new URLSearchParams({
        response_type: 'code',
        client_id: config.qqAppId,
        redirect_uri: redirectUri,
        state,
        scope: 'get_user_info',
      });
      return `${base}/oauth2.0/authorize?${params.toString()}`;
    },
    async exchange(code) {
      const params = new URLSearchParams({
        grant_type: 'authorization_code',
        client_id: config.qqAppId,
        client_secret: config.qqAppKey,
        code,
        redirect_uri: redirectUri,
        fmt: 'json',
      });
      const token = await fetchJson(fetchImpl, `${base}/oauth2.0/token?${params.toString()}`, 'qq token');
      if (typeof token.access_token !== 'string') throw new Error('qq token: missing access_token');

      const meParams = new URLSearchParams({ access_token: token.access_token, fmt: 'json' });
      const me = await fetchJson(fetchImpl, `${base}/oauth2.0/me?${meParams.toString()}`, 'qq me');
      if (typeof me.openid !== 'string' || me.openid === '') throw new Error('qq me: missing openid');
      return { accessToken: token.access_token, openId: me.openid };
    },
    async profile(session) {
      const params = new URLSearchParams({
        access_token: session.accessToken,
        oauth_consumer_key: config.qqAppId,
        openid: session.openId,
      });
      const info = await fetchJson(fetchImpl, `${base}/user/get_user_info?${params.toString()}`, 'qq userinfo');
      const name = typeof info.nickname === 'string' && info.nickname.trim() ? info.nickname.trim() : `QQ ${session.openId.slice(0, 6)}`;
      const avatar = info.figureurl_qq_2 || info.figureurl_qq_1 || info.figureurl_2 || '';
      return { id: `qq_${session.openId}`, name, email: '', avatar };
    },
  };
}

/**
 * @param {import('./config.mjs').RelayConfig} config
 * @param {typeof fetch} fetchImpl
 * @returns {RedirectProvider|null}
 */
export function createWeChatProvider(config, fetchImpl) {
  if (!config.wechatAppId || !config.wechatAppSecret) return null;
  const apiBase = config.wechatApiBase;
  const redirectUri = config.wechatRedirectUri;

  return {
    id: 'wechat',
    label: '微信',
    accent: '#07c160',
    kind: 'redirect',
    authorizeUrl(state) {
      const params = new URLSearchParams({
        appid: config.wechatAppId,
        redirect_uri: redirectUri,
        response_type: 'code',
        scope: 'snsapi_login',
        state,
      });
      return `${config.wechatAuthorizeBase}/connect/qrconnect?${params.toString()}#wechat_redirect`;
    },
    async exchange(code) {
      const params = new URLSearchParams({
        appid: config.wechatAppId,
        secret: config.wechatAppSecret,
        code,
        grant_type: 'authorization_code',
      });
      const token = await fetchJson(fetchImpl, `${apiBase}/sns/oauth2/access_token?${params.toString()}`, 'wechat token');
      if (token.errcode) throw new Error(`wechat token: ${token.errcode} ${token.errmsg ?? ''}`.trim());
      if (typeof token.access_token !== 'string' || typeof token.openid !== 'string') {
        throw new Error('wechat token: missing access_token/openid');
      }
      return { accessToken: token.access_token, openId: token.openid, unionId: token.unionid };
    },
    async profile(session) {
      const params = new URLSearchParams({
        access_token: session.accessToken,
        openid: session.openId,
        lang: 'zh_CN',
      });
      const info = await fetchJson(fetchImpl, `${apiBase}/sns/userinfo?${params.toString()}`, 'wechat userinfo');
      if (info.errcode) throw new Error(`wechat userinfo: ${info.errcode} ${info.errmsg ?? ''}`.trim());
      const key = session.unionId || info.unionid || session.openId;
      const name = typeof info.nickname === 'string' && info.nickname.trim() ? info.nickname.trim() : `微信 ${String(key).slice(0, 6)}`;
      return { id: `wx_${key}`, name, email: '', avatar: info.headimgurl || '' };
    },
  };
}

/**
 * @param {import('./config.mjs').RelayConfig} config
 * @param {typeof fetch} [fetchImpl]
 * @returns {Map<string, RedirectProvider>}
 */
export function createRedirectProviders(config, fetchImpl = globalThis.fetch) {
  const map = new Map();
  for (const provider of [createQQProvider(config, fetchImpl), createWeChatProvider(config, fetchImpl)]) {
    if (provider) map.set(provider.id, provider);
  }
  return map;
}
