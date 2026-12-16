import { randomBytes } from 'node:crypto';
import { HistoryRing } from './history.mjs';
import { CLOSE_CODE } from './ws.mjs';
import { hashToken } from './auth.mjs';
import { RateLimiter } from './ratelimit.mjs';

/** Capabilities advertised by the relay to viewers (PROTOCOL.md §3.1). */
const CAPABILITIES = Object.freeze(['tick', 'history', 'processes', 'sensors', 'commands']);

/** Pending request bucket separator (ids are only unique per viewer/device). */
const KEY_SEP = '\u0000';

/**
 * The relay hub: device registry, agent/viewer sockets, per-device caches,
 * history rings, alert replay, request routing and heartbeats.
 *
 * WebSocket frames are always the exact PROTOCOL.md objects - the relay never
 * rewrites a tick/snapshot/alert payload, it only caches and forwards them.
 */
export class Hub {
  /**
   * @param {{
   *   config: import('./config.mjs').RelayConfig,
   *   store: import('./store.mjs').Store,
   *   auth: import('./auth.mjs').AuthService,
   *   log: import('./log.mjs').Logger,
   *   now?: () => number,
   * }} options
   */
  constructor(options) {
    this.config = options.config;
    this.store = options.store;
    this.auth = options.auth;
    this.log = options.log;
    this.now = options.now ?? (() => Date.now());

    /** @type {Map<string, any>} deviceId -> runtime */
    this.devices = new Map();
    /** @type {Set<any>} every websocket peer (agent or viewer) */
    this.peers = new Set();
    /** @type {Map<string, any[]>} accountId -> alert ring (newest last) */
    this.alerts = new Map();
    /** @type {Map<string, {peer: any, id: string, timer: NodeJS.Timeout, kind: string}>} */
    this.pending = new Map();
    /** @type {Set<string>} deviceIds with unflushed history */
    this._historyDirty = new Set();
    /** @type {NodeJS.Timeout[]} */
    this._timers = [];
    this._seq = 0;
    this._stopped = false;
  }

  // --- lifecycle ------------------------------------------------------------

  /**
   * Load persisted history rings and start the heartbeat / history timers.
   * @returns {Promise<void>}
   */
  async start() {
    for (const record of this.store.allDevices()) {
      const runtime = this._ensureRuntime(record);
      const raw = await this.store.readHistory(record.deviceId);
      if (raw) {
        runtime.history = HistoryRing.fromJSON(raw, {
          stepSec: this.config.retention.historyStepSec,
          retentionSec: this.config.retention.historySec,
        });
      }
    }
    this._timers.push(
      this._interval(this.config.heartbeatMs, () => this._heartbeat()),
      this._interval(this.config.historyFlushMs, () => {
        this.flushHistory().catch((err) => this.log.error('hub.history_flush_failed', { error: err.message }));
      }),
    );
    this.log.info('hub.started', { devices: this.devices.size, alertAccounts: this.alerts.size });
  }

  /**
   * Graceful shutdown: close every socket with 1001 and flush history rings.
   * @returns {Promise<void>}
   */
  async stop() {
    if (this._stopped) return;
    this._stopped = true;
    for (const timer of this._timers) clearInterval(timer);
    this._timers = [];

    const peers = [...this.peers];
    for (const peer of peers) {
      this._clearPeerTimers(peer);
      try {
        peer.ws.close(CLOSE_CODE.goingAway, 'server_shutdown');
      } catch {
        /* already closed */
      }
    }
    if (peers.length > 0) await new Promise((resolve) => setTimeout(resolve, 100));
    for (const peer of peers) {
      try {
        peer.ws.terminate();
      } catch {
        /* already closed */
      }
    }
    this.peers.clear();
    await this.flushHistory();
    this.log.info('hub.stopped', { flushedDevices: this._historyDirty.size });
  }

  /**
   * @param {number} ms
   * @param {() => void} fn
   * @returns {NodeJS.Timeout}
   */
  _interval(ms, fn) {
    const timer = setInterval(fn, ms);
    timer.unref?.();
    return timer;
  }

  /** Persist every dirty history ring. @returns {Promise<void>} */
  async flushHistory() {
    const deviceIds = [...this._historyDirty];
    this._historyDirty.clear();
    for (const deviceId of deviceIds) {
      const runtime = this.devices.get(deviceId);
      if (!runtime) continue;
      try {
        await this.store.writeHistory(deviceId, runtime.history.serialize());
      } catch (err) {
        this._historyDirty.add(deviceId);
        this.log.error('hub.history_write_failed', { device: deviceId, error: err.message });
      }
    }
  }

  // --- runtime helpers ------------------------------------------------------

  /**
   * @param {any} record device record from the store
   * @returns {any} runtime state
   */
  _ensureRuntime(record) {
    let runtime = this.devices.get(record.deviceId);
    if (!runtime) {
      runtime = {
        deviceId: record.deviceId,
        accountId: record.accountId,
        history: new HistoryRing({
          stepSec: this.config.retention.historyStepSec,
          retentionSec: this.config.retention.historySec,
        }),
        agent: null,
        agentVersion: null,
        platform: null,
        snapshot: null,
        tick: null,
        capabilities: null,
        viewers: new Set(),
      };
      this.devices.set(record.deviceId, runtime);
    }
    return runtime;
  }

  // --- HTTP-facing API ------------------------------------------------------

  /**
   * Claim a new device for an account (called by POST /devices/claim).
   * @param {string} accountId
   * @param {{name?: unknown, model?: unknown}} input
   * @returns {{deviceId: string, deviceToken: string}}
   */
  claimDevice(accountId, input) {
    const name =
      typeof input.name === 'string' && input.name.trim() ? input.name.trim().slice(0, 64) : 'My PC';
    const model = typeof input.model === 'string' ? input.model.trim().slice(0, 64) : '';
    const deviceId = this._newDeviceId();
    const deviceToken = randomBytes(32).toString('hex');
    const record = this.store.createDevice({
      deviceId,
      accountId,
      name,
      model,
      tokenSha256: hashToken(deviceToken),
    });
    this._ensureRuntime(record);
    this.log.info('device.claimed', { device: deviceId, account: accountId });
    return { deviceId, deviceToken };
  }

  /** @returns {string} a device id that is not in use */
  _newDeviceId() {
    for (let attempt = 0; attempt < 16; attempt += 1) {
      const candidate = `dev_${randomBytes(4).toString('hex')}`;
      if (!this.store.getDevice(candidate)) return candidate;
    }
    return `dev_${randomBytes(8).toString('hex')}`;
  }

  /**
   * @param {string} accountId
   * @returns {Array<{deviceId: string, name: string, online: boolean, lastSeen: number, latestTick: any}>}
   */
  listDevices(accountId) {
    return this.store.listDevices(accountId).map((record) => {
      const runtime = this.devices.get(record.deviceId);
      return {
        deviceId: record.deviceId,
        name: record.name,
        online: Boolean(runtime?.agent?.ws.isOpen),
        lastSeen: record.lastSeen ?? 0,
        latestTick: runtime?.tick ?? null,
      };
    });
  }

  /**
   * @param {string} accountId
   * @param {string} deviceId
   * @returns {any|null} cached snapshot + tick for one device
   */
  getDevice(accountId, deviceId) {
    const record = this.store.getDevice(deviceId);
    if (!record || record.accountId !== accountId) return null;
    const runtime = this.devices.get(deviceId);
    return {
      deviceId: record.deviceId,
      name: record.name,
      online: Boolean(runtime?.agent?.ws.isOpen),
      lastSeen: record.lastSeen ?? 0,
      snapshot: runtime?.snapshot ?? null,
      tick: runtime?.tick ?? null,
    };
  }

  /**
   * Unbind and forget a device, disconnecting its agent and viewers.
   * @param {string} accountId
   * @param {string} deviceId
   * @returns {Promise<{deviceId: string}|null>}
   */
  async unbindDevice(accountId, deviceId) {
    const record = this.store.getDevice(deviceId);
    if (!record || record.accountId !== accountId) return null;
    const runtime = this.devices.get(deviceId);
    if (runtime) {
      if (runtime.agent) {
        this._sendError(runtime.agent, 'unauthorized', 'device_unbound');
        this._closePeer(runtime.agent, CLOSE_CODE.policyViolation, 'device_unbound');
        runtime.agent = null;
      }
      for (const viewer of [...runtime.viewers]) {
        this._sendError(viewer, 'unauthorized', 'device_unbound');
        this._closePeer(viewer, CLOSE_CODE.policyViolation, 'device_unbound');
      }
      runtime.viewers.clear();
      this.devices.delete(deviceId);
      this._historyDirty.delete(deviceId);
    }
    this.store.deleteDevice(deviceId);
    await this.store.deleteHistory(deviceId);
    this.log.info('device.unbound', { device: deviceId, account: accountId });
    return { deviceId };
  }

  /** @returns {number} */
  devicesOnline() {
    let online = 0;
    for (const runtime of this.devices.values()) {
      if (runtime.agent?.ws.isOpen) online += 1;
    }
    return online;
  }

  // --- websocket entry point ------------------------------------------------

  /**
   * Attach a freshly upgraded WebSocket to the hub. The connection stays
   * unauthenticated until its first `auth` frame (10 s budget).
   * @param {import('./ws.mjs').WsConnection} ws
   * @param {URL} url upgrade request URL (`?role=agent|viewer`, `?deviceId=`)
   * @param {string} [ip]
   */
  handleSocket(ws, url, ip = '') {
    /** @type {any} */
    const peer = {
      id: `c${(this._seq += 1)}`,
      ws,
      ip,
      role: url.searchParams.get('role'),
      queryDeviceId: url.searchParams.get('deviceId') ?? '',
      authed: false,
      deviceId: null,
      accountId: null,
      agentVersion: null,
      platform: null,
      topics: new Set(['tick', 'alert']),
      intervalMs: this.config.defaultIntervalMs,
      pendingTick: null,
      tickTimer: null,
      lastTickAt: 0,
      limiter: new RateLimiter({ limit: this.config.frameLimitPerMin, windowMs: 60_000 }),
      authTimer: null,
      closing: false,
      closed: false,
    };
    peer.authTimer = setTimeout(() => {
      if (!peer.authed && !peer.closed) this._reject(peer, 'unauthorized', 'auth_timeout');
    }, this.config.authTimeoutMs);
    peer.authTimer.unref?.();

    this.peers.add(peer);
    ws.on('message', (text) => {
      try {
        this._onMessage(peer, text);
      } catch (err) {
        this.log.error('hub.frame_failed', { peer: peer.id, error: err.message });
        this._sendError(peer, 'internal', 'frame handling failed');
      }
    });
    ws.on('close', () => this._onPeerClose(peer));
    ws.on('error', (err) => this.log.debug('ws.error', { peer: peer.id, error: err.message }));
    this.log.debug('ws.open', { peer: peer.id, role: peer.role ?? '-', ip });
  }

  /**
   * @param {any} peer
   * @param {string} text
   */
  _onMessage(peer, text) {
    const limit = peer.limiter.take(peer.id);
    if (!limit.ok) {
      this.log.warn('ws.rate_limited', { peer: peer.id, role: peer.role ?? '-' });
      this._sendError(peer, 'rate_limited', 'frame budget exceeded');
      this._closePeer(peer, CLOSE_CODE.policyViolation, 'rate_limited');
      return;
    }

    let msg;
    try {
      msg = JSON.parse(text);
    } catch {
      this._sendError(peer, 'bad_request', 'invalid json');
      return;
    }
    if (!msg || typeof msg !== 'object' || typeof msg.type !== 'string') {
      this._sendError(peer, 'bad_request', 'missing type');
      return;
    }

    if (!peer.authed) {
      this._handleAuth(peer, msg);
      return;
    }
    this._dispatch(peer, msg);
  }

  /**
   * @param {any} peer
   * @param {any} msg
   */
  _handleAuth(peer, msg) {
    if (msg.type !== 'auth') {
      this._reject(peer, 'unauthorized', 'auth_required');
      return;
    }
    const frameRole = typeof msg.role === 'string' ? msg.role : '';
    if (peer.role && frameRole && frameRole !== peer.role) {
      this._reject(peer, 'unauthorized', 'role_mismatch');
      return;
    }
    const role = frameRole || peer.role;
    if (role !== 'agent' && role !== 'viewer') {
      this._sendError(peer, 'bad_request', 'invalid_role');
      this._closePeer(peer, CLOSE_CODE.policyViolation, 'invalid_role');
      return;
    }
    const token = typeof msg.token === 'string' ? msg.token.trim() : '';
    if (!token) {
      this._reject(peer, 'unauthorized', 'missing_token');
      return;
    }
    if (role === 'agent') this._authAgent(peer, msg, token);
    else this._authViewer(peer, msg, token);
  }

  /**
   * @param {any} peer
   * @param {any} msg
   * @param {string} token raw device token (never logged/stored)
   */
  _authAgent(peer, msg, token) {
    const record = this.store.findDeviceByTokenHash(hashToken(token));
    if (!record) {
      this._reject(peer, 'unauthorized', 'invalid_device_token');
      return;
    }
    if (typeof msg.deviceId === 'string' && msg.deviceId && msg.deviceId !== record.deviceId) {
      this._reject(peer, 'unauthorized', 'device_mismatch');
      return;
    }

    const runtime = this._ensureRuntime(record);
    peer.authed = true;
    peer.role = 'agent';
    peer.deviceId = record.deviceId;
    peer.accountId = record.accountId;
    peer.agentVersion = typeof msg.agentVersion === 'string' ? msg.agentVersion.slice(0, 32) : '0.0.0';
    peer.platform = typeof msg.platform === 'string' ? msg.platform.slice(0, 32) : 'windows';
    this._clearAuthTimer(peer);

    runtime.agentVersion = peer.agentVersion;
    runtime.platform = peer.platform;
    const previous = runtime.agent;
    runtime.agent = peer;
    this.store.touchDevice(record.deviceId, this.now() / 1000);

    this._send(peer, this._hello(peer, record));
    this.log.info('device.agent_online', { device: record.deviceId, version: peer.agentVersion });

    if (previous && previous !== peer) {
      this._sendError(previous, 'replaced', 'another agent connected');
      this._closePeer(previous, CLOSE_CODE.replaced, 'replaced');
      this.log.info('device.agent_replaced', { device: record.deviceId });
    }
  }

  /**
   * @param {any} peer
   * @param {any} msg
   * @param {string} token relay session JWT
   */
  _authViewer(peer, msg, token) {
    const result = this.auth.authenticate(token);
    if (!result.ok) {
      this._reject(peer, 'unauthorized', result.reason);
      return;
    }
    const account = result.account;

    let deviceId = typeof msg.deviceId === 'string' && msg.deviceId ? msg.deviceId : peer.queryDeviceId;
    if (!deviceId) {
      const owned = this.store.listDevices(account.id);
      if (owned.length === 1) deviceId = owned[0].deviceId;
      else {
        this._sendError(peer, 'bad_request', 'device_required');
        this._closePeer(peer, CLOSE_CODE.policyViolation, 'device_required');
        return;
      }
    }

    const record = this.store.getDevice(deviceId);
    if (!record || record.accountId !== account.id) {
      this._reject(peer, 'unauthorized', 'device_not_found');
      return;
    }

    const runtime = this._ensureRuntime(record);
    peer.authed = true;
    peer.role = 'viewer';
    peer.deviceId = record.deviceId;
    peer.accountId = account.id;
    this._clearAuthTimer(peer);
    runtime.viewers.add(peer);

    this._send(peer, this._hello(peer, record));
    if (runtime.snapshot) this._send(peer, runtime.snapshot);
    if (runtime.tick) this._send(peer, runtime.tick);
    this.replayAlerts(peer);
    this.log.info('device.viewer_online', {
      device: record.deviceId,
      account: account.id,
      viewers: runtime.viewers.size,
    });
  }

  /**
   * Build the relay `hello` frame for an authenticated peer.
   * @param {any} peer
   * @param {any} record
   * @returns {any}
   */
  _hello(peer, record) {
    return {
      type: 'hello',
      v: 1,
      agentVersion: peer.role === 'agent' ? peer.agentVersion : (this.devices.get(record.deviceId)?.agentVersion ?? '0.0.0'),
      platform: peer.role === 'agent' ? peer.platform : (this.devices.get(record.deviceId)?.platform ?? 'windows'),
      mode: 'relay',
      auth: 'account',
      device: { id: record.deviceId, name: record.name },
      capabilities: [...CAPABILITIES],
      retention: { ...this.config.retention },
    };
  }

  /** Replay the account alert ring to a freshly connected viewer. @param {any} peer */
  replayAlerts(peer) {
    if (!peer.topics.has('alert')) return;
    const ring = this.alerts.get(peer.accountId);
    if (!ring || ring.length === 0) return;
    for (const alert of ring) this._send(peer, alert);
    this.log.debug('viewer.alerts_replayed', { device: peer.deviceId, count: ring.length });
  }

  // --- frame dispatch -------------------------------------------------------

  /**
   * @param {any} peer
   * @param {any} msg
   */
  _dispatch(peer, msg) {
    switch (msg.type) {
      case 'ping':
        return this._send(peer, {
          type: 'pong',
          ...(msg.ts !== undefined ? { ts: msg.ts } : {}),
          serverTs: this.now() / 1000,
        });
      case 'subscribe':
        return this._onSubscribe(peer, msg);
      case 'request':
        return this._onRequest(peer, msg);
      case 'command':
        return this._onCommand(peer, msg);
      case 'capabilities':
      case 'invoke': {
        if (peer.role === 'agent') return this._onAgentReply(peer, msg);
        if (peer.role !== 'viewer') {
          return this._sendError(peer, 'unsupported', `${msg.type} is viewer-only`);
        }
        const id = this._messageId(peer, msg);
        if (msg.type === 'capabilities') {
          const runtime = this.devices.get(peer.deviceId);
          if (runtime?.capabilities) {
            // The capability registry is a core, always-available feature: serve the
            // cached copy immediately and refresh it in the background.
            this._send(peer, { ...runtime.capabilities, reply: id });
            const agent = runtime.agent;
            if (agent && agent.ws.isOpen) {
              try {
                agent.ws.send(JSON.stringify({ ...msg, id }));
              } catch {
                /* refresh is best-effort */
              }
            }
            return;
          }
        }
        this._forwardToAgent(peer, msg, id, msg.type);
        return;
      }
      case 'auth':
        return this._sendError(peer, 'bad_request', 'already_authenticated');
      case 'tick':
        if (peer.role !== 'agent') return this._sendError(peer, 'unsupported', 'tick is agent-only');
        return this._onAgentTick(peer, msg);
      case 'snapshot':
        if (peer.role !== 'agent') return this._sendError(peer, 'unsupported', 'snapshot is agent-only');
        return this._onAgentSnapshot(peer, msg);
      case 'alert':
        if (peer.role !== 'agent') return this._sendError(peer, 'unsupported', 'alert is agent-only');
        return this._onAgentAlert(peer, msg);
      case 'ack':
      case 'history':
      case 'error':
        if (peer.role !== 'agent') {
          return this._sendError(peer, 'unsupported', `${msg.type} is agent-only`);
        }
        return this._onAgentReply(peer, msg);
      default:
        return this._sendError(peer, 'unsupported', `unknown type ${String(msg.type).slice(0, 32)}`);
    }
  }

  /**
   * @param {any} peer
   * @param {any} msg
   */
  _onSubscribe(peer, msg) {
    if (peer.role !== 'viewer') {
      this._sendError(peer, 'unsupported', 'subscribe is viewer-only');
      return;
    }
    if (Array.isArray(msg.topics)) {
      const topics = msg.topics.filter((topic) => topic === 'tick' || topic === 'alert');
      peer.topics = new Set(topics);
    }
    if (msg.intervalMs !== undefined) {
      const value = Number(msg.intervalMs);
      if (!Number.isFinite(value)) {
        this._sendError(peer, 'bad_request', 'intervalMs must be a number');
        return;
      }
      peer.intervalMs = Math.min(
        this.config.maxIntervalMs,
        Math.max(this.config.minIntervalMs, Math.round(value)),
      );
    }
    if (!peer.topics.has('tick')) this._clearTickTimer(peer);
    this.log.debug('viewer.subscribe', {
      peer: peer.id,
      intervalMs: peer.intervalMs,
      topics: [...peer.topics].join('+') || '-',
    });
  }

  /**
   * @param {any} peer
   * @param {any} msg
   */
  _onRequest(peer, msg) {
    if (peer.role !== 'viewer') {
      this._sendError(peer, 'unsupported', 'request is viewer-only');
      return;
    }
    const id = this._messageId(peer, msg);
    const what = typeof msg.what === 'string' ? msg.what : '';
    if (what === 'history') {
      this._answerHistory(peer, msg, id);
      return;
    }
    if (what === 'snapshot' || what === 'processes') {
      this._forwardToAgent(peer, msg, id, what);
      return;
    }
    this._sendError(peer, 'bad_request', 'unknown what', id);
  }

  /**
   * @param {any} peer
   * @param {any} msg
   */
  _onCommand(peer, msg) {
    if (peer.role !== 'viewer') {
      this._sendError(peer, 'unsupported', 'command is viewer-only');
      return;
    }
    const id = this._messageId(peer, msg);
    if (typeof msg.action !== 'string' || msg.action.length === 0) {
      this._sendError(peer, 'bad_request', 'action is required', id);
      return;
    }
    this._forwardToAgent(peer, msg, id, `command:${msg.action.slice(0, 24)}`);
  }

  /**
   * Answer a history request from the relay ring (never disturbs the agent).
   * @param {any} peer
   * @param {any} msg
   * @param {string} id
   */
  _answerHistory(peer, msg, id) {
    const runtime = this.devices.get(peer.deviceId);
    if (!runtime) {
      this._sendError(peer, 'internal', 'device_not_found', id);
      return;
    }
    let seconds = 3600;
    if (msg.seconds !== undefined) {
      const value = Number(msg.seconds);
      if (!Number.isFinite(value) || value <= 0) {
        this._sendError(peer, 'bad_request', 'seconds must be a positive number', id);
        return;
      }
      seconds = Math.min(this.config.retention.historySec, Math.max(1, Math.round(value)));
    }
    let step = this.config.retention.historyStepSec;
    if (msg.step !== undefined) {
      const value = Number(msg.step);
      if (!Number.isFinite(value) || value <= 0) {
        this._sendError(peer, 'bad_request', 'step must be a positive number', id);
        return;
      }
      // The ring coarsens 1 h / 6 h / 24 h windows to 5 s / 20 s / 60 s and caps
      // the step to the window (Agent BuildHistory parity); bound the raw request here.
      step = Math.max(
        this.config.retention.historyStepSec,
        Math.min(this.config.retention.historySec, Math.round(value)),
      );
    }

    const answer = runtime.history.query({ seconds, step, nowSec: this.now() / 1000 });
    this._send(peer, {
      type: 'history',
      reply: id,
      step: answer.step,
      from: answer.from,
      to: answer.to,
      series: answer.series,
    });
  }

  /**
   * Forward a viewer request/command to the device agent, tracking it for the
   * reply (15 s budget -> `error{code:"timeout"}`).
   * @param {any} peer
   * @param {any} msg
   * @param {string} id
   * @param {string} kind
   */
  _forwardToAgent(peer, msg, id, kind) {
    const runtime = this.devices.get(peer.deviceId);
    const agent = runtime?.agent;
    if (!agent || !agent.ws.isOpen) {
      this._sendError(peer, 'internal', 'agent_offline', id);
      return;
    }
    if (this.pending.size >= this.config.pendingMax) {
      this._sendError(peer, 'rate_limited', 'too many pending requests', id);
      return;
    }
    const key = `${peer.deviceId}${KEY_SEP}${id}`;
    if (this.pending.has(key)) {
      this._sendError(peer, 'bad_request', 'duplicate request id', id);
      return;
    }

    const timer = setTimeout(() => {
      if (!this.pending.delete(key)) return;
      this._sendError(peer, 'timeout', 'agent did not reply', id);
      this.log.warn('hub.request_timeout', { device: peer.deviceId, reply: id, kind });
    }, this.config.pendingTimeoutMs);
    timer.unref?.();
    this.pending.set(key, { peer, id, timer, kind });

    const forwarded = JSON.stringify({ ...msg, id });
    if (!agent.ws.send(forwarded)) {
      clearTimeout(timer);
      this.pending.delete(key);
      this._sendError(peer, 'internal', 'agent_unreachable', id);
      return;
    }
    this.log.debug('hub.forwarded', { device: peer.deviceId, reply: id, kind });
  }

  /**
   * Agent `tick`: cache, feed the history ring, fan out throttled per viewer.
   * @param {any} peer
   * @param {any} msg
   */
  _onAgentTick(peer, msg) {
    const runtime = this.devices.get(peer.deviceId);
    if (!runtime || runtime.agent !== peer) return;
    runtime.tick = msg;
    runtime.history.appendTick(msg);
    this._historyDirty.add(peer.deviceId);
    this.store.touchDevice(peer.deviceId, this.now() / 1000);
    if (runtime.viewers.size === 0) return;
    const json = JSON.stringify(msg);
    for (const viewer of runtime.viewers) this._queueTick(viewer, json);
  }

  /**
   * Coalescing tick throttle: at most one pending tick per viewer, delivered no
   * faster than the viewer's `subscribe.intervalMs`.
   * @param {any} viewer
   * @param {string} json
   */
  _queueTick(viewer, json) {
    if (!viewer.topics.has('tick')) return;
    viewer.pendingTick = json;
    if (viewer.tickTimer) return;
    const dueIn = Math.max(0, viewer.lastTickAt + viewer.intervalMs - this.now());
    viewer.tickTimer = setTimeout(() => {
      viewer.tickTimer = null;
      const frame = viewer.pendingTick;
      viewer.pendingTick = null;
      if (!frame) return;
      viewer.lastTickAt = this.now();
      this._sendJson(viewer, frame);
    }, dueIn);
    viewer.tickTimer.unref?.();
  }

  /**
   * @param {any} peer
   * @param {any} msg
   */
  _onAgentSnapshot(peer, msg) {
    const runtime = this.devices.get(peer.deviceId);
    if (!runtime || runtime.agent !== peer) return;
    const cached = this._cacheSnapshot(peer.deviceId, msg);
    if (!cached) return;
    const replyId = typeof msg.reply === 'string' ? msg.reply : '';
    if (replyId) {
      const entry = this._takePending(peer.deviceId, replyId);
      if (entry) this._send(entry.peer, { ...cached, reply: replyId });
      return;
    }
    for (const viewer of runtime.viewers) this._send(viewer, cached);
  }

  /**
   * Cache a snapshot (without any transient `reply`) and sync the device name.
   * @param {string} deviceId
   * @param {any} msg
   * @returns {any|null}
   */
  _cacheSnapshot(deviceId, msg) {
    const runtime = this.devices.get(deviceId);
    if (!runtime) return null;
    const { reply: _reply, ...cacheable } = msg;
    runtime.snapshot = cacheable;
    const device = cacheable.device;
    if (device && typeof device.name === 'string' && device.name.trim()) {
      if (this.store.renameDevice(deviceId, device.name.trim().slice(0, 64))) {
        this.log.info('device.renamed', { device: deviceId });
      }
    }
    if (device && typeof device.platform === 'string') runtime.platform = device.platform;
    return cacheable;
  }

  /**
   * @param {any} peer
   * @param {any} msg
   */
  _onAgentAlert(peer, msg) {
    const accountId = peer.accountId;
    if (!accountId) return;
    const runtime = this.devices.get(peer.deviceId);
    if (!runtime || runtime.agent !== peer) return;
    const { reply: _reply, ...alert } = msg;
    let ring = this.alerts.get(accountId);
    if (!ring) {
      ring = [];
      this.alerts.set(accountId, ring);
    }
    ring.push(alert);
    while (ring.length > this.config.alertRing) ring.shift();

    for (const other of this.peers) {
      if (other.role !== 'viewer' || other.accountId !== accountId) continue;
      if (!other.topics.has('alert')) continue;
      this._send(other, alert);
    }
    this.log.debug('alert.broadcast', { device: peer.deviceId, level: alert.level, key: alert.key });
  }

  /**
   * Route an agent reply (`ack`/`error`/`history`) back to the requesting viewer.
   * @param {any} peer
   * @param {any} msg
   */
  _onAgentReply(peer, msg) {
    if (msg.type === 'capabilities') {
      const runtime = this.devices.get(peer.deviceId);
      if (runtime) {
        const { reply: _reply, ...cacheable } = msg;
        runtime.capabilities = cacheable;
      }
    }
    const replyId = typeof msg.reply === 'string' ? msg.reply : '';
    if (!replyId) {
      this.log.debug('agent.reply_without_id', { device: peer.deviceId, type: msg.type });
      return;
    }
    const entry = this._takePending(peer.deviceId, replyId);
    if (!entry) {
      this.log.debug('agent.reply_orphan', { device: peer.deviceId, reply: replyId, type: msg.type });
      return;
    }
    this._send(entry.peer, msg);
  }

  /**
   * @param {string} deviceId
   * @param {string} id
   * @returns {any|null}
   */
  _takePending(deviceId, id) {
    const key = `${deviceId}${KEY_SEP}${id}`;
    const entry = this.pending.get(key);
    if (!entry) return null;
    clearTimeout(entry.timer);
    this.pending.delete(key);
    return entry;
  }

  /**
   * @param {any} peer
   * @param {any} msg
   * @returns {string}
   */
  _messageId(peer, msg) {
    if (typeof msg.id === 'string' && msg.id.length > 0 && msg.id.length <= 128) return msg.id;
    return `${peer.id}-req${(this._seq += 1)}`;
  }

  // --- heartbeat ------------------------------------------------------------

  /** Ping every socket; drop anything idle beyond `deadMs`. */
  _heartbeat() {
    const nowMs = this.now();
    for (const peer of [...this.peers]) {
      const last = peer.ws.lastActivity ?? nowMs;
      if (nowMs - last > this.config.deadMs) {
        this.log.warn('ws.dead', { peer: peer.id, role: peer.role ?? '-', idleMs: nowMs - last });
        peer.ws.terminate();
        continue;
      }
      peer.ws.ping();
    }
  }

  // --- peer plumbing --------------------------------------------------------

  /**
   * @param {any} peer
   * @param {any} message
   * @returns {boolean}
   */
  _send(peer, message) {
    let json;
    try {
      json = JSON.stringify(message);
    } catch {
      return false;
    }
    return this._sendJson(peer, json);
  }

  /**
   * @param {any} peer
   * @param {string} json
   * @returns {boolean}
   */
  _sendJson(peer, json) {
    if (peer.closed) return false;
    if (peer.ws.send(json)) return true;
    if (!peer.closing) {
      this.log.warn('ws.backpressure', { peer: peer.id, role: peer.role ?? '-', buffered: peer.ws.bufferedBytes });
      this._closePeer(peer, CLOSE_CODE.internalError, 'backpressure');
    }
    return false;
  }

  /**
   * @param {any} peer
   * @param {string} code
   * @param {string} message
   * @param {string} [reply]
   */
  _sendError(peer, code, message, reply) {
    const frame = { type: 'error', code, message };
    if (reply) frame.reply = reply;
    this._send(peer, frame);
  }

  /**
   * Reject an unauthenticated peer: `error{code:"unauthorized"}` then close 1008.
   * @param {any} peer
   * @param {string} code
   * @param {string} reason
   */
  _reject(peer, code, reason) {
    this.log.warn('ws.auth_failed', { peer: peer.id, ip: peer.ip, reason });
    this._sendError(peer, code, reason);
    this._closePeer(peer, CLOSE_CODE.policyViolation, code);
  }

  /**
   * @param {any} peer
   * @param {number} code
   * @param {string} reason
   */
  _closePeer(peer, code, reason) {
    if (peer.closing || peer.closed) return;
    peer.closing = true;
    this._clearPeerTimers(peer);
    try {
      peer.ws.close(code, reason);
    } catch {
      /* already closed */
    }
  }

  /** @param {any} peer */
  _clearAuthTimer(peer) {
    if (peer.authTimer) {
      clearTimeout(peer.authTimer);
      peer.authTimer = null;
    }
  }

  /** @param {any} peer */
  _clearTickTimer(peer) {
    if (peer.tickTimer) {
      clearTimeout(peer.tickTimer);
      peer.tickTimer = null;
    }
    peer.pendingTick = null;
  }

  /** @param {any} peer */
  _clearPeerTimers(peer) {
    this._clearAuthTimer(peer);
    this._clearTickTimer(peer);
  }

  /** @param {any} peer */
  _onPeerClose(peer) {
    if (peer.closed) return;
    peer.closed = true;
    this._clearPeerTimers(peer);
    this.peers.delete(peer);

    for (const [key, entry] of this.pending) {
      if (entry.peer !== peer) continue;
      clearTimeout(entry.timer);
      this.pending.delete(key);
    }

    if (peer.role === 'agent' && peer.deviceId) {
      const runtime = this.devices.get(peer.deviceId);
      if (runtime && runtime.agent === peer) {
        runtime.agent = null;
        for (const [key, entry] of this.pending) {
          if (!key.startsWith(`${peer.deviceId}${KEY_SEP}`)) continue;
          clearTimeout(entry.timer);
          this.pending.delete(key);
          this._sendError(entry.peer, 'internal', 'agent_offline', entry.id);
        }
        this.log.info('device.agent_offline', { device: peer.deviceId });
      }
    } else if (peer.role === 'viewer' && peer.deviceId) {
      const runtime = this.devices.get(peer.deviceId);
      runtime?.viewers.delete(peer);
      this.log.info('device.viewer_offline', { device: peer.deviceId, viewers: runtime?.viewers.size ?? 0 });
    }
  }
}
