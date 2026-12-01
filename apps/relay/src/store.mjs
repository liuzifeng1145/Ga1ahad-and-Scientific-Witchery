import { promises as fsp } from 'node:fs';
import path from 'node:path';

const STATE_VERSION = 1;

/**
 * Public projection of an account record (PROTOCOL.md `account` shape).
 * @param {{id: string, name: string, email: string}} record
 * @returns {{id: string, name: string, email: string}}
 */
export function publicAccount(record) {
  return { id: record.id, name: record.name, email: record.email };
}

/**
 * Durable relay storage:
 *  - `data/state.json` accounts + devices (+ sha256 token hashes), written
 *    atomically (tmp + fsync + rename) on change and every `stateFlushMs`;
 *  - `data/history/<deviceId>.json` history rings, written by the hub on its
 *    60 s debounce.
 *
 * The store never holds sockets; runtime state lives in the hub.
 */
export class Store {
  /**
   * @param {{dataDir: string, log: import('./log.mjs').Logger, stateFlushMs?: number}} options
   */
  constructor(options) {
    this.dataDir = options.dataDir;
    this.log = options.log;
    this.stateFlushMs = options.stateFlushMs ?? 30_000;
    /** @type {{v: number, accounts: Record<string, any>, devices: Record<string, any>}} */
    this.state = { v: STATE_VERSION, accounts: {}, devices: {} };
    this._dirty = false;
    this._debounce = null;
    this._periodic = null;
    this._chain = Promise.resolve();
    this._closed = false;
  }

  /** @returns {string} */
  get stateFile() {
    return path.join(this.dataDir, 'state.json');
  }

  /**
   * Attach remote-access credentials (9-digit code + scrypt pin) to a device.
   * @param {string} deviceId
   * @param {{code: string, salt: string, hash: string}} creds
   */
  setRemoteCredentials(deviceId, creds) {
    const device = this.state.devices[deviceId];
    if (!device) return false;
    device.remote = { code: creds.code, salt: creds.salt, hash: creds.hash, updatedAt: Math.floor(Date.now() / 1000) };
    this.markDirty();
    return true;
  }

  /** @param {string} code */
  findDeviceByRemoteCode(code) {
    for (const deviceId of Object.keys(this.state.devices)) {
      const device = this.state.devices[deviceId];
      if (device.remote && device.remote.code === code) return device;
    }
    return null;
  }

  /**
   * @param {string} deviceId
   * @returns {string}
   */
  historyFile(deviceId) {
    const safe = String(deviceId).replace(/[^A-Za-z0-9_-]/g, '_');
    return path.join(this.dataDir, 'history', `${safe}.json`);
  }

  /**
   * Load persisted state from disk, tolerating a missing file and backing up a
   * corrupt one so a bad write can never silently destroy accounts.
   * @returns {Promise<void>}
   */
  async load() {
    await fsp.mkdir(path.join(this.dataDir, 'history'), { recursive: true });
    let raw = null;
    try {
      raw = await fsp.readFile(this.stateFile, 'utf8');
    } catch (err) {
      if (err.code !== 'ENOENT') this.log.warn('store.state_unreadable', { error: err.code });
    }
    if (raw) {
      try {
        const parsed = JSON.parse(raw);
        if (!parsed || typeof parsed !== 'object' || parsed.v !== STATE_VERSION) {
          throw new Error(`unsupported state version ${parsed?.v}`);
        }
        this.state = {
          v: STATE_VERSION,
          accounts: parsed.accounts && typeof parsed.accounts === 'object' ? parsed.accounts : {},
          devices: parsed.devices && typeof parsed.devices === 'object' ? parsed.devices : {},
        };
      } catch (err) {
        const backup = `${this.stateFile}.corrupt-${Date.now()}`;
        this.log.error('store.state_corrupt', { error: err.message, backup });
        try {
          await fsp.rename(this.stateFile, backup);
        } catch {
          /* nothing to back up */
        }
        this.state = { v: STATE_VERSION, accounts: {}, devices: {} };
      }
    }
    this._startTimers();
    this.log.info('store.loaded', { accounts: this.accountCount(), devices: this.deviceCount() });
  }

  _startTimers() {
    if (this._periodic) return;
    this._periodic = setInterval(() => {
      this.flush().catch(() => {});
    }, this.stateFlushMs);
    this._periodic.unref?.();
  }

  /** Mark in-memory state dirty; coalesced into one disk write. */
  markDirty() {
    this._dirty = true;
    if (this._debounce || this._closed) return;
    this._debounce = setTimeout(() => {
      this._debounce = null;
      this.flush().catch(() => {});
    }, 250);
    this._debounce.unref?.();
  }

  /**
   * Persist state now (serialised with any in-flight write).
   * @returns {Promise<void>}
   */
  flush() {
    this._chain = this._chain.then(() => this._flushOnce()).catch((err) => {
      this.log.error('store.flush_failed', { error: err.message });
    });
    return this._chain;
  }

  async _flushOnce() {
    if (!this._dirty) return;
    this._dirty = false;
    const payload = `${JSON.stringify(
      { v: STATE_VERSION, accounts: this.state.accounts, devices: this.state.devices },
      null,
      2,
    )}\n`;
    try {
      await this._writeAtomic(this.stateFile, payload);
    } catch (err) {
      this._dirty = true;
      throw err;
    }
  }

  /**
   * Write via `<file>.<pid>.<rand>.tmp` + fsync + rename so a crash mid-write
   * leaves the previous file intact.
   * @param {string} file
   * @param {string} data
   * @returns {Promise<void>}
   */
  async _writeAtomic(file, data) {
    await fsp.mkdir(path.dirname(file), { recursive: true });
    const tmp = `${file}.${process.pid}.${Date.now().toString(36)}.${Math.random().toString(16).slice(2, 8)}.tmp`;
    try {
      const handle = await fsp.open(tmp, 'w');
      try {
        await handle.writeFile(data, 'utf8');
        await handle.sync();
      } finally {
        await handle.close();
      }
      await fsp.rename(tmp, file);
    } catch (err) {
      await fsp.unlink(tmp).catch(() => {});
      throw err;
    }
  }

  // --- accounts -------------------------------------------------------------

  /** @param {string} id @returns {any|null} */
  getAccount(id) {
    return this.state.accounts[id] ?? null;
  }

  /** @returns {number} */
  accountCount() {
    return Object.keys(this.state.accounts).length;
  }

  /**
   * Create or refresh an account, keyed by provider subject (Graph `id`/oid).
   * @param {{id: string, name?: string, email?: string, provider: 'ms'|'demo'}} record
   * @returns {any}
   */
  upsertAccount(record) {
    const nowSec = Math.floor(Date.now() / 1000);
    const existing = this.state.accounts[record.id];
    if (existing) {
      if (record.name) existing.name = record.name;
      if (record.email) existing.email = record.email;
      existing.provider = record.provider;
      existing.lastLoginAt = nowSec;
      this.markDirty();
      return existing;
    }
    const account = {
      id: record.id,
      name: record.name || record.id,
      email: record.email || '',
      provider: record.provider,
      createdAt: nowSec,
      lastLoginAt: nowSec,
    };
    this.state.accounts[record.id] = account;
    this.markDirty();
    return account;
  }

  // --- devices --------------------------------------------------------------

  /** @param {string} id @returns {any|null} */
  getDevice(id) {
    return this.state.devices[id] ?? null;
  }

  /** @returns {number} */
  deviceCount() {
    return Object.keys(this.state.devices).length;
  }

  /** @returns {any[]} every device, regardless of owner */
  allDevices() {
    return Object.values(this.state.devices);
  }

  /**
   * @param {string} accountId
   * @returns {any[]}
   */
  listDevices(accountId) {
    return Object.values(this.state.devices)
      .filter((device) => device.accountId === accountId)
      .sort((a, b) => (a.createdAt ?? 0) - (b.createdAt ?? 0));
  }

  /**
   * @param {{deviceId: string, accountId: string, name: string, model: string, tokenSha256: string}} record
   * @returns {any}
   */
  createDevice(record) {
    const nowSec = Math.floor(Date.now() / 1000);
    const device = {
      deviceId: record.deviceId,
      accountId: record.accountId,
      name: record.name,
      model: record.model ?? '',
      tokenSha256: record.tokenSha256,
      createdAt: nowSec,
      lastSeen: 0,
    };
    this.state.devices[record.deviceId] = device;
    this.markDirty();
    return device;
  }

  /**
   * @param {string} deviceId
   * @returns {boolean} whether a device was removed
   */
  deleteDevice(deviceId) {
    if (!this.state.devices[deviceId]) return false;
    delete this.state.devices[deviceId];
    this.markDirty();
    return true;
  }

  /**
   * @param {string} deviceId
   * @param {string} name
   * @returns {boolean} whether the name changed
   */
  renameDevice(deviceId, name) {
    const device = this.state.devices[deviceId];
    if (!device || !name || device.name === name) return false;
    device.name = name;
    this.markDirty();
    return true;
  }

  /**
   * Update `lastSeen` in memory on every tick; only force a disk write every
   * 30 s of activity so a 1 Hz agent does not rewrite state.json.
   * @param {string} deviceId
   * @param {number} tsSec unix seconds
   */
  touchDevice(deviceId, tsSec) {
    const device = this.state.devices[deviceId];
    if (!device) return;
    const previous = device.lastSeen ?? 0;
    if (tsSec > previous) device.lastSeen = tsSec;
    if (tsSec - previous >= 30) this.markDirty();
  }

  /**
   * @param {string} tokenSha256
   * @returns {any|null}
   */
  findDeviceByTokenHash(tokenSha256) {
    for (const device of Object.values(this.state.devices)) {
      if (device.tokenSha256 === tokenSha256) return device;
    }
    return null;
  }

  // --- history --------------------------------------------------------------

  /**
   * @param {string} deviceId
   * @param {unknown} payload
   * @returns {Promise<void>}
   */
  async writeHistory(deviceId, payload) {
    await this._writeAtomic(this.historyFile(deviceId), `${JSON.stringify(payload)}\n`);
  }

  /**
   * @param {string} deviceId
   * @returns {Promise<any|null>}
   */
  async readHistory(deviceId) {
    try {
      return JSON.parse(await fsp.readFile(this.historyFile(deviceId), 'utf8'));
    } catch (err) {
      if (err.code !== 'ENOENT') this.log.warn('store.history_unreadable', { device: deviceId, error: err.code });
      return null;
    }
  }

  /**
   * @param {string} deviceId
   * @returns {Promise<void>}
   */
  async deleteHistory(deviceId) {
    try {
      await fsp.unlink(this.historyFile(deviceId));
    } catch (err) {
      if (err.code !== 'ENOENT') this.log.warn('store.history_delete_failed', { device: deviceId, error: err.code });
    }
  }

  // --- lifecycle ------------------------------------------------------------

  /** Clear timers and flush any pending state. @returns {Promise<void>} */
  async close() {
    this._closed = true;
    if (this._debounce) {
      clearTimeout(this._debounce);
      this._debounce = null;
    }
    if (this._periodic) {
      clearInterval(this._periodic);
      this._periodic = null;
    }
    await this.flush();
  }
}
