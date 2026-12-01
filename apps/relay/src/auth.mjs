import { createHash, createHmac, randomBytes, timingSafeEqual } from 'node:crypto';
import { publicAccount } from './store.mjs';
import { createRedirectProviders } from './providers.mjs';
import { scryptSync } from 'node:crypto';

/** scrypt hash + salt for the relay-local passphrase (no third party involved). */
function hashPassphrase(passphrase, salt = randomBytes(16).toString('hex')) {
  const hash = scryptSync(String(passphrase), salt, 32).toString('hex');
  return { salt, hash };
}

function passphraseMatches(passphrase, account) {
  if (!account?.secretSalt || !account?.secretHash) return false;
  try {
    const candidate = scryptSync(String(passphrase), account.secretSalt, 32);
    const expected = Buffer.from(account.secretHash, 'hex');
    return candidate.length === expected.length && timingSafeEqual(candidate, expected);
  } catch {
    return false;
  }
}

const GRAPH_TIMEOUT_MS = 15_000;
const MS_TOKEN_TIMEOUT_MS = 15_000;

/**
 * @param {string|Buffer} value
 * @returns {string}
 */
function b64url(value) {
  return Buffer.from(value).toString('base64url');
}

/**
 * sha256 hex of a bearer secret, used as the stored form of device tokens.
 * @param {string} token
 * @returns {string}
 */
export function hashToken(token) {
  return createHash('sha256').update(String(token)).digest('hex');
}

/**
 * Mint a relay session JWT (HS256). Claims: sub, name, email, iat, exp, jti.
 * @param {Record<string, unknown>} claims
 * @param {string} secret
 * @returns {string}
 */
export function signSession(claims, secret) {
  const header = b64url(JSON.stringify({ alg: 'HS256', typ: 'JWT' }));
  const payload = b64url(JSON.stringify(claims));
  const signature = createHmac('sha256', secret).update(`${header}.${payload}`).digest('base64url');
  return `${header}.${payload}.${signature}`;
}

/**
 * Verify a relay session JWT.
 * @param {string} token
 * @param {string} secret
 * @param {number} [nowSec]
 * @returns {{ok: true, claims: any}|{ok: false, reason: string}}
 */
export function verifySession(token, secret, nowSec = Date.now() / 1000) {
  if (typeof token !== 'string' || token.length === 0) return { ok: false, reason: 'missing_token' };
  const parts = token.split('.');
  if (parts.length !== 3) return { ok: false, reason: 'malformed_token' };

  let header;
  try {
    header = JSON.parse(Buffer.from(parts[0], 'base64url').toString('utf8'));
  } catch {
    return { ok: false, reason: 'malformed_header' };
  }
  if (!header || header.alg !== 'HS256') return { ok: false, reason: 'unsupported_alg' };

  const expected = createHmac('sha256', secret).update(`${parts[0]}.${parts[1]}`).digest();
  let provided;
  try {
    provided = Buffer.from(parts[2], 'base64url');
  } catch {
    return { ok: false, reason: 'malformed_signature' };
  }
  if (provided.length !== expected.length || !timingSafeEqual(provided, expected)) {
    return { ok: false, reason: 'bad_signature' };
  }

  let claims;
  try {
    claims = JSON.parse(Buffer.from(parts[1], 'base64url').toString('utf8'));
  } catch {
    return { ok: false, reason: 'malformed_payload' };
  }
  if (!claims || typeof claims !== 'object') return { ok: false, reason: 'malformed_payload' };
  if (typeof claims.sub !== 'string' || claims.sub.length === 0) return { ok: false, reason: 'missing_sub' };
  if (typeof claims.exp !== 'number' || claims.exp <= nowSec) return { ok: false, reason: 'expired' };
  return { ok: true, claims };
}

/**
 * Accounts service: Microsoft device-code flow (public client), local demo
 * accounts, and relay session tokens. Microsoft access tokens are only ever
 * used to call Graph `/me`; phones always receive a relay JWT.
 */
export class AuthService {
  /**
   * @param {{
   *   config: import('./config.mjs').RelayConfig,
   *   store: import('./store.mjs').Store,
   *   log: import('./log.mjs').Logger,
   *   devicesOf?: (accountId: string) => any[],
   *   fetchImpl?: typeof fetch,
   * }} options
   */
  constructor(options) {
    this.config = options.config;
    this.store = options.store;
    this.log = options.log;
    this.devicesOf = options.devicesOf ?? (() => []);
    this.fetch = options.fetchImpl ?? globalThis.fetch;
    /** @type {Map<string, {createdAt: number, expiresAt: number}>} */
    this.deviceCodes = new Map();
    /** @type {Map<string, {provider: string, createdAt: number, expiresAt: number, status: 'pending'|'ok'|'error', value?: any, message?: string}>} */
    this.redirectSessions = new Map();
    /** @type {Map<string, {accountId: string, expiresAt: number, attempts: number}>} */
    this.pairCodes = new Map();

    // OAuth redirect URIs default to <publicBaseUrl>/api/v1/auth/callback?provider=...
    const base = this.config.publicBaseUrl || '';
    if (base) {
      if (!this.config.qqRedirectUri) this.config.qqRedirectUri = `${base}/api/v1/auth/callback?provider=qq`;
      if (!this.config.wechatRedirectUri) this.config.wechatRedirectUri = `${base}/api/v1/auth/callback?provider=wechat`;
    }
    this.redirectProviders = createRedirectProviders(this.config, this.fetch);
  }

  /**
   * Providers this relay can actually offer right now. The apps render buttons
   * from this list, so a half-configured provider never shows up.
   * @returns {Array<{id: string, label: string, kind: 'device-code'|'redirect', accent?: string, ready: boolean, reason?: string}>}
   */
  listProviders() {
    const out = [];
    if (this.localEnabled) {
      const owner = this.findLocalAccount();
      out.push({
        id: 'local',
        label: '本地账户',
        kind: 'local',
        accent: '#8b5cf6',
        ready: true,
        initialized: Boolean(owner),
        name: owner?.name ?? this.config.localAccountName ?? '',
      });
    }
    if (this.msEnabled) {
      out.push({
        id: 'ms',
        label: 'Microsoft',
        kind: 'device-code',
        accent: '#0078d4',
        ready: Boolean(this.config.msClientId),
        reason: this.config.msClientId ? undefined : 'MS_CLIENT_ID is not set',
      });
    }
    for (const provider of this.redirectProviders.values()) {
      if (!this.config.providers.includes(provider.id)) continue;
      out.push({ id: provider.id, label: provider.label, kind: 'redirect', accent: provider.accent, ready: true });
    }
    if (this.demoEnabled) {
      out.push({ id: 'demo', label: '演示账户', kind: 'demo', accent: '#8b5cf6', ready: true });
    }
    return out;
  }

  /**
   * Start a redirect-based sign-in (QQ / WeChat). Returns the URL the app opens
   * in a browser and the opaque state it polls afterwards.
   * @param {string} providerId
   * @returns {{ok: true, value: {state: string, url: string, expiresIn: number, provider: string}}|{ok: false, status: number, code: string, message: string}}
   */
  startRedirect(providerId) {
    const provider = this.redirectProviders.get(providerId);
    if (!provider || !this.config.providers.includes(providerId)) {
      return { ok: false, status: 400, code: 'unknown_provider', message: `provider "${providerId}" is not enabled` };
    }
    if (!this.config.publicBaseUrl && !this.config.qqRedirectUri) {
      return { ok: false, status: 503, code: 'auth_not_configured', message: 'PUBLIC_BASE_URL is not set' };
    }
    const state = randomBytes(24).toString('hex');
    const now = Date.now() / 1000;
    this._pruneRedirectSessions();
    this.redirectSessions.set(state, {
      provider: providerId,
      createdAt: now,
      expiresAt: now + 600,
      status: 'pending',
    });
    this.log.info('auth.redirect_started', { provider: providerId });
    return { ok: true, value: { state, url: provider.authorizeUrl(state), expiresIn: 600, provider: providerId } };
  }

  /**
   * Provider callback: exchange the code, upsert the account and publish the
   * session so the waiting app can pick up its relay token.
   * @param {string} providerId
   * @param {{code?: string, state?: string, error?: string, errorDescription?: string}} params
   * @returns {Promise<{ok: true, value: {account: any, avatar: string}}|{ok: false, status: number, code: string, message: string}>}
   */
  async completeRedirect(providerId, params) {
    const provider = this.redirectProviders.get(providerId);
    const state = typeof params.state === 'string' ? params.state : '';
    const session = this.redirectSessions.get(state);
    if (!provider || !session || session.provider !== providerId) {
      return { ok: false, status: 400, code: 'invalid_state', message: 'unknown or expired sign-in state' };
    }
    if (session.expiresAt <= Date.now() / 1000) {
      this.redirectSessions.delete(state);
      return { ok: false, status: 400, code: 'expired_token', message: 'sign-in state expired' };
    }
    if (params.error) {
      session.status = 'error';
      session.message = params.errorDescription || params.error;
      this.log.warn('auth.redirect_denied', { provider: providerId, error: params.error });
      return { ok: false, status: 403, code: 'authorization_declined', message: session.message };
    }
    if (typeof params.code !== 'string' || params.code === '') {
      return { ok: false, status: 400, code: 'bad_request', message: 'missing code' };
    }

    try {
      const exchanged = await provider.exchange(params.code);
      const profile = await provider.profile(exchanged);
      const account = this.store.upsertAccount({
        id: profile.id,
        name: profile.name,
        email: profile.email,
        provider: providerId,
        avatar: profile.avatar,
      });
      session.status = 'ok';
      session.value = this._sessionValue(account);
      this.log.info('auth.login_ok', { provider: providerId, account: account.id });
      return { ok: true, value: { account: publicAccount(account), avatar: profile.avatar } };
    } catch (err) {
      session.status = 'error';
      session.message = err.message;
      this.log.warn('auth.redirect_failed', { provider: providerId, error: err.message });
      return { ok: false, status: 502, code: 'provider_unavailable', message: err.message };
    }
  }

  /**
   * Poll a redirect sign-in started with startRedirect.
   * @param {string} state
   * @returns {{ok: true, value: {status: 'pending'|'ok'|'error', token?: string, account?: any, devices?: any[], message?: string}}|{ok: false, status: number, code: string, message: string}}
   */
  pollRedirect(state) {
    const session = this.redirectSessions.get(state);
    if (!session) return { ok: false, status: 400, code: 'invalid_state', message: 'unknown sign-in state' };
    if (session.expiresAt <= Date.now() / 1000 && session.status === 'pending') {
      this.redirectSessions.delete(state);
      return { ok: false, status: 400, code: 'expired_token', message: 'sign-in state expired' };
    }
    if (session.status === 'pending') return { ok: true, value: { status: 'pending' } };
    if (session.status === 'error') {
      return { ok: true, value: { status: 'error', message: session.message ?? 'sign-in failed' } };
    }
    this.redirectSessions.delete(state);
    return { ok: true, value: { status: 'ok', ...session.value } };
  }

  _sessionValue(account) {
    return {
      token: this.issueToken(account),
      account: publicAccount(account),
      devices: this.devicesOf(account.id),
    };
  }

  _pruneRedirectSessions() {
    const now = Date.now() / 1000;
    for (const [state, session] of this.redirectSessions) {
      if (session.expiresAt + 60 < now) this.redirectSessions.delete(state);
    }
  }

  /** @returns {boolean} Microsoft sign-in enabled */
  get msEnabled() {
    return this.config.providers.includes('ms');
  }

  /** @returns {boolean} self-hosted local account enabled (Mi-Home style, no third party) */
  get localEnabled() {
    return this.config.providers.includes('local');
  }

  /** @returns {boolean} demo sign-in enabled */
  get demoEnabled() {
    return this.config.providers.includes('demo');
  }

  /**
   * Issue a 30 day relay session token for an account record.
   * @param {{id: string, name: string, email: string}} account
   * @returns {string}
   */
  issueToken(account) {
    const iat = Math.floor(Date.now() / 1000);
    return signSession(
      {
        sub: account.id,
        name: account.name,
        email: account.email,
        iat,
        exp: iat + this.config.sessionTtlSec,
        jti: randomBytes(12).toString('hex'),
      },
      this.config.sessionSecret,
    );
  }

  /**
   * Resolve a relay JWT to its account.
   * @param {string} token
   * @returns {{ok: true, account: any, claims: any}|{ok: false, reason: string}}
   */
  authenticate(token) {
    const result = verifySession(token, this.config.sessionSecret);
    if (!result.ok) return result;
    const account = this.store.getAccount(result.claims.sub);
    if (!account) return { ok: false, reason: 'unknown_account' };
    return { ok: true, account, claims: result.claims };
  }

  /**
   * Start the OAuth 2.0 device code flow.
   * @returns {Promise<{ok: true, value: {deviceCode: string, userCode: string, verificationUri: string, interval: number, expiresIn: number, clientId: string}}|{ok: false, status: number, code: string, message: string}>}
   */
  async startDeviceCode() {
    if (!this.msEnabled) {
      return { ok: false, status: 403, code: 'auth_mode_disabled', message: 'Microsoft sign-in is disabled' };
    }
    if (!this.config.msClientId) {
      return { ok: false, status: 503, code: 'auth_not_configured', message: 'MS_CLIENT_ID is not set' };
    }

    let response;
    try {
      response = await this._postForm(`${this.config.msAuthority}/devicecode`, {
        client_id: this.config.msClientId,
        scope: this.config.msScope,
      });
    } catch (err) {
      this.log.warn('auth.ms_unreachable', { step: 'devicecode', error: err.message });
      return { ok: false, status: 502, code: 'ms_unavailable', message: 'Microsoft authority is unreachable' };
    }

    const body = response.json ?? {};
    if (response.status !== 200 || typeof body.device_code !== 'string') {
      this.log.warn('auth.device_code_failed', { status: response.status });
      return {
        ok: false,
        status: 502,
        code: 'ms_unavailable',
        message: `device code request failed (${response.status})`,
      };
    }

    const expiresIn = Number.isFinite(body.expires_in) ? body.expires_in : 900;
    const interval = Number.isFinite(body.interval) ? body.interval : 5;
    const nowSec = Date.now() / 1000;
    this._pruneDeviceCodes();
    this.deviceCodes.set(body.device_code, { createdAt: nowSec, expiresAt: nowSec + expiresIn });

    this.log.info('auth.device_code_issued', { expiresIn, interval });
    return {
      ok: true,
      value: {
        deviceCode: body.device_code,
        userCode: body.user_code,
        verificationUri: body.verification_uri ?? body.verification_url ?? '',
        interval,
        expiresIn,
        clientId: this.config.msClientId,
      },
    };
  }

  /**
   * Poll one device code. Returns `pending` until the user finishes sign-in,
   * then mints the relay session token.
   * @param {string} deviceCode
   * @returns {Promise<
   *   {ok: true, value: {status: 'pending'}}|
   *   {ok: true, value: {status: 'ok', token: string, account: {id: string, name: string, email: string}, devices: any[]}}|
   *   {ok: false, status: number, code: string, message: string}>}
   */
  async pollDeviceCode(deviceCode) {
    if (!this.msEnabled) {
      return { ok: false, status: 403, code: 'auth_mode_disabled', message: 'Microsoft sign-in is disabled' };
    }
    if (!this.config.msClientId) {
      return { ok: false, status: 503, code: 'auth_not_configured', message: 'MS_CLIENT_ID is not set' };
    }

    const session = typeof deviceCode === 'string' ? this.deviceCodes.get(deviceCode) : null;
    if (!session) {
      return { ok: false, status: 400, code: 'invalid_device_code', message: 'unknown device code' };
    }
    if (session.expiresAt <= Date.now() / 1000) {
      this.deviceCodes.delete(deviceCode);
      return { ok: false, status: 400, code: 'expired_token', message: 'device code expired' };
    }

    let response;
    try {
      response = await this._postForm(`${this.config.msAuthority}/token`, {
        grant_type: 'urn:ietf:params:oauth:grant-type:device_code',
        client_id: this.config.msClientId,
        device_code: deviceCode,
      });
    } catch (err) {
      this.log.warn('auth.ms_unreachable', { step: 'token', error: err.message });
      return { ok: false, status: 502, code: 'ms_unavailable', message: 'Microsoft authority is unreachable' };
    }

    const body = response.json ?? {};
    if (response.status === 200 && typeof body.access_token === 'string') {
      let profile;
      try {
        profile = await this._graphMe(body.access_token);
      } catch (err) {
        this.log.warn('auth.graph_failed', { error: err.message });
        return { ok: false, status: 502, code: 'graph_unavailable', message: 'Microsoft Graph /me failed' };
      }

      const account = this.store.upsertAccount({
        id: profile.id,
        name: profile.name,
        email: profile.email,
        provider: 'ms',
      });
      this.deviceCodes.delete(deviceCode);
      this.log.info('auth.login_ok', { provider: 'ms', account: account.id });

      return { ok: true, value: { status: 'ok', ...this._sessionValue(account) } };
    }

    const error = typeof body.error === 'string' ? body.error : '';
    if (error === 'authorization_pending' || error === 'slow_down') {
      return { ok: true, value: { status: 'pending' } };
    }
    if (error === 'expired_token' || error === 'code_expired') {
      this.deviceCodes.delete(deviceCode);
      return { ok: false, status: 400, code: 'expired_token', message: 'device code expired' };
    }
    if (error === 'authorization_declined' || error === 'access_denied') {
      this.deviceCodes.delete(deviceCode);
      return { ok: false, status: 403, code: 'authorization_declined', message: 'sign-in was declined' };
    }
    this.log.warn('auth.token_failed', { status: response.status, error });
    return { ok: false, status: 502, code: 'ms_unavailable', message: `token request failed (${response.status})` };
  }

  /** @returns {any|null} the single relay-local account, if it was created already */
  findLocalAccount() {
    for (const id of Object.keys(this.store.state.accounts)) {
      const account = this.store.state.accounts[id];
      if (account.provider === 'local') return account;
    }
    return null;
  }

  /** @returns {{initialized: boolean, name: string}} */
  localStatus() {
    const owner = this.findLocalAccount();
    return { initialized: Boolean(owner), name: owner?.name ?? this.config.localAccountName ?? '' };
  }

  /**
   * Create the relay-local owner account. Only allowed once: this is the
   * "米家式" first-run setup, no registration anywhere.
   * @param {unknown} name
   * @param {unknown} passphrase
   */
  async localSetup(name, passphrase) {
    if (!this.localEnabled) return { ok: false, status: 403, code: 'auth_mode_disabled', message: 'local sign-in is disabled' };
    if (this.findLocalAccount()) {
      return { ok: false, status: 409, code: 'already_initialized', message: 'local account already exists' };
    }
    const cleanName = typeof name === 'string' ? name.trim().slice(0, 64) : '';
    const secret = typeof passphrase === 'string' ? passphrase : '';
    if (!cleanName) return { ok: false, status: 400, code: 'bad_request', message: 'name is required' };
    if (secret.length < 6) return { ok: false, status: 400, code: 'weak_passphrase', message: 'passphrase must be at least 6 characters' };

    const { salt, hash } = hashPassphrase(secret);
    const account = this.store.upsertAccount({
      id: `local_${randomBytes(6).toString('hex')}`,
      name: cleanName,
      email: '',
      provider: 'local',
    });
    account.secretSalt = salt;
    account.secretHash = hash;
    this.store.markDirty?.();
    try { await this.store.flush?.(); } catch { }
    this.log.info('auth.local_setup', { account: account.id });
    return { ok: true, value: { status: 'ok', ...this._sessionValue(account), pairCode: this.createPairCode(account.id).value } };
  }

  /**
   * Sign in with the relay-local account name + passphrase.
   * @param {unknown} name
   * @param {unknown} passphrase
   */
  localLogin(name, passphrase) {
    if (!this.localEnabled) return { ok: false, status: 403, code: 'auth_mode_disabled', message: 'local sign-in is disabled' };
    const owner = this.findLocalAccount();
    if (!owner) return { ok: false, status: 409, code: 'not_initialized', message: 'local account not created yet' };
    const cleanName = typeof name === 'string' ? name.trim() : '';
    if (cleanName && cleanName.toLowerCase() !== String(owner.name).toLowerCase()) {
      return { ok: false, status: 401, code: 'bad_credentials', message: 'wrong account name or passphrase' };
    }
    if (!passphraseMatches(passphrase, owner)) {
      this.log.warn('auth.local_denied', {});
      return { ok: false, status: 401, code: 'bad_credentials', message: 'wrong account name or passphrase' };
    }
    this.log.info('auth.login_ok', { provider: 'local', account: owner.id });
    return { ok: true, value: { status: 'ok', ...this._sessionValue(owner), pairCode: this.createPairCode(owner.id).value } };
  }

  /**
   * Persistent remote-access credentials for one device (like remote-desktop software):
   * a stable 9-digit device code plus a user-visible access pin.
   * @param {{id: string}} account
   * @param {string} deviceId
   * @param {string|undefined} pinOverride
   */
  async issueRemoteCredentials(account, deviceId, pinOverride) {
    const device = this.store.state.devices[deviceId];
    if (!device) return { ok: false, status: 404, code: 'device_not_found', message: 'device not registered' };
    if (device.accountId !== account.id) return { ok: false, status: 403, code: 'forbidden', message: 'not your device' };

    let code = device.remote?.code;
    if (!code) {
      do { code = String(100000000 + Number.parseInt(randomBytes(4).toString('hex'), 16) % 900000000); }
      while (this.store.findDeviceByRemoteCode(code));
    }
    const pin = typeof pinOverride === 'string' && pinOverride.trim().length >= 6
      ? pinOverride.trim().slice(0, 16)
      : String(100000 + (Number.parseInt(randomBytes(3).toString('hex'), 16) % 900000));
    const { salt, hash } = hashPassphrase(pin);
    this.store.setRemoteCredentials(deviceId, { code, salt, hash });
    await this.store.flush?.();
    this.log.info('auth.remote_credentials', { device: deviceId });
    return { ok: true, value: { deviceCode: code, accessPin: pin, deviceId, deviceName: device.name } };
  }

  /**
   * Phone side: exchange (deviceCode, accessPin) for a viewer session bound to that device.
   * @param {unknown} deviceCode
   * @param {unknown} accessPin
   */
  joinRemote(deviceCode, accessPin) {
    const code = typeof deviceCode === 'string' ? deviceCode.replace(/\D/g, '') : '';
    const pin = typeof accessPin === 'string' ? accessPin.trim() : '';
    if (!code || !pin) return { ok: false, status: 400, code: 'bad_request', message: 'device code and pin required' };
    const device = this.store.findDeviceByRemoteCode(code);
    if (!device) return { ok: false, status: 404, code: 'device_not_found', message: '设备 ID 或密码不正确' };
    const owner = this.store.getAccount(device.accountId);
    if (!owner) return { ok: false, status: 404, code: 'device_not_found', message: '设备 ID 或密码不正确' };
    if (!passphraseMatches(pin, { secretSalt: device.remote.salt, secretHash: device.remote.hash })) {
      this.log.warn('auth.remote_denied', { device: device.deviceId });
      return { ok: false, status: 401, code: 'bad_credentials', message: '设备 ID 或密码不正确' };
    }
    this.log.info('auth.remote_join', { device: device.deviceId });
    return {
      ok: true,
      value: {
        status: 'ok',
        ...this._sessionValue(owner),
        device: { id: device.deviceId, name: device.name, online: Boolean(device.online) },
      },
    };
  }

  /**
   * Short-lived 6-digit pairing code for a phone that should join this account
   * (the Mi-Home style "add device" flow). Only the account owner can mint it.
   * @param {string} accountId
   */
  createPairCode(accountId) {
    const now = Date.now() / 1000;
    for (const [code, entry] of this.pairCodes) {
      if (entry.expiresAt < now) this.pairCodes.delete(code);
    }
    let code = '';
    do {
      code = String(100000 + (Number.parseInt(randomBytes(3).toString('hex'), 16) % 900000));
    } while (this.pairCodes.has(code));
    this.pairCodes.set(code, { accountId, expiresAt: now + 300, attempts: 0 });
    return { ok: true, value: { code, expiresIn: 300 } };
  }

  /**
   * Redeem a pairing code for a relay session token.
   * @param {unknown} code
   */
  redeemPairCode(code) {
    const clean = typeof code === 'string' ? code.replace(/\D/g, '').slice(0, 6) : '';
    const entry = this.pairCodes.get(clean);
    if (!entry) return { ok: false, status: 400, code: 'invalid_code', message: '配对码无效或已过期' };
    if (entry.expiresAt <= Date.now() / 1000) {
      this.pairCodes.delete(clean);
      return { ok: false, status: 400, code: 'expired_code', message: '配对码已过期' };
    }
    entry.attempts += 1;
    if (entry.attempts > 5) {
      this.pairCodes.delete(clean);
      return { ok: false, status: 429, code: 'too_many_attempts', message: '尝试次数过多，请重新生成配对码' };
    }
    const account = this.store.getAccount(entry.accountId);
    if (!account) return { ok: false, status: 400, code: 'invalid_code', message: '配对码无效或已过期' };
    this.pairCodes.delete(clean);
    this.log.info('auth.pair_redeemed', { account: account.id });
    return { ok: true, value: { status: 'ok', ...this._sessionValue(account) } };
  }

  /**
   * Local demo sign-in: no Microsoft round trip, PIN must match DEMO_PIN.
   * @param {unknown} name
   * @param {unknown} pin
   * @returns {{ok: true, value: {status: 'ok', token: string, account: {id: string, name: string, email: string}, devices: any[]}}|{ok: false, status: number, code: string, message: string}}
   */
  demoLogin(name, pin) {
    if (!this.demoEnabled) {
      return { ok: false, status: 403, code: 'auth_mode_disabled', message: 'demo sign-in is disabled' };
    }
    const cleanName = typeof name === 'string' ? name.trim().slice(0, 64) : '';
    if (!cleanName) {
      return { ok: false, status: 400, code: 'bad_request', message: 'name is required' };
    }
    if (!this._pinMatches(pin)) {
      this.log.warn('auth.demo_denied', {});
      return { ok: false, status: 401, code: 'bad_pin', message: 'invalid PIN' };
    }

    const digest = hashi(cleanName.toLowerCase());
    const slug =
      cleanName
        .toLowerCase()
        .replace(/[^a-z0-9]+/g, '-')
        .replace(/^-+|-+$/g, '')
        .slice(0, 24) || 'user';
    const account = this.store.upsertAccount({
      id: `demo_${digest}`,
      name: cleanName,
      email: `${slug}@demo.local`,
      provider: 'demo',
    });
    this.log.info('auth.login_ok', { provider: 'demo', account: account.id });

    return { ok: true, value: { status: 'ok', ...this._sessionValue(account) } };
  }

  /**
   * Call Graph `/me` with the Microsoft access token; the Graph object id (oid)
   * becomes the account primary key.
   * @param {string} accessToken
   * @returns {Promise<{id: string, name: string, email: string}>}
   */
  async _graphMe(accessToken) {
    const response = await this.fetch(`${this.config.msGraph}/v1.0/me`, {
      headers: { authorization: `Bearer ${accessToken}`, accept: 'application/json' },
      signal: AbortSignal.timeout(GRAPH_TIMEOUT_MS),
    });
    if (!response.ok) throw new Error(`graph /me returned ${response.status}`);
    const profile = await response.json();
    if (!profile || typeof profile.id !== 'string' || profile.id.length === 0) {
      throw new Error('graph /me did not return an object id');
    }
    return {
      id: profile.id,
      name: profile.displayName || profile.userPrincipalName || profile.mail || profile.id,
      email: profile.mail || profile.userPrincipalName || '',
    };
  }

  /**
   * @param {string} url
   * @param {Record<string, string>} params
   * @returns {Promise<{status: number, json: any}>}
   */
  async _postForm(url, params) {
    const response = await this.fetch(url, {
      method: 'POST',
      headers: {
        'content-type': 'application/x-www-form-urlencoded',
        accept: 'application/json',
      },
      body: new URLSearchParams(params).toString(),
      signal: AbortSignal.timeout(MS_TOKEN_TIMEOUT_MS),
    });
    let json = {};
    try {
      json = await response.json();
    } catch {
      /* non-JSON error page */
    }
    return { status: response.status, json };
  }

  /**
   * Constant-time PIN comparison (compares sha256 digests so length leaks too).
   * @param {unknown} pin
   * @returns {boolean}
   */
  _pinMatches(pin) {
    const candidate = typeof pin === 'string' || typeof pin === 'number' ? String(pin) : '';
    const expected = createHash('sha256').update(this.config.demoPin).digest();
    const actual = createHash('sha256').update(candidate).digest();
    return timingSafeEqual(expected, actual);
  }

  _pruneDeviceCodes() {
    const nowSec = Date.now() / 1000;
    for (const [code, session] of this.deviceCodes) {
      if (session.expiresAt <= nowSec) this.deviceCodes.delete(code);
    }
    while (this.deviceCodes.size > 1000) {
      const oldest = this.deviceCodes.keys().next().value;
      this.deviceCodes.delete(oldest);
    }
  }
}

/**
 * Short stable hex digest used for demo account ids.
 * @param {string} value
 * @returns {string}
 */
function hashi(value) {
  return createHash('sha256').update(value).digest('hex').slice(0, 12);
}
