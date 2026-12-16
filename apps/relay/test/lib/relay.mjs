import { mkdtemp, rm } from 'node:fs/promises';
import os from 'node:os';
import path from 'node:path';
import { loadConfig } from '../../src/config.mjs';
import { createRelay } from '../../src/server.mjs';
import { captureLogger, connectRaw } from './ws-client.mjs';

export { captureLogger };

const TEST_SECRET = 'test-secret-0123456789abcdef0123456789abcdef';

/** @returns {Promise<string>} a fresh temp data dir */
export async function makeDataDir() {
  return mkdtemp(path.join(os.tmpdir(), 'gasw-relay-'));
}

/** @param {string} dir */
export async function removeDataDir(dir) {
  await rm(dir, { recursive: true, force: true });
}

/**
 * Start a relay on an ephemeral port with a temp data dir.
 * @param {{env?: Record<string,string>, overrides?: Record<string, any>, dataDir?: string}} [options]
 */
export async function startRelay(options = {}) {
  const dataDir = options.dataDir ?? (await makeDataDir());
  const logLevel = options.logLevel ?? 'error';
  const env = {
    DATA_DIR: dataDir,
    AUTH: 'demo',
    DEMO_PIN: '1337',
    RELAY_SECRET: TEST_SECRET,
    LOG_LEVEL: logLevel,
    ...(options.env ?? {}),
  };
  const config = loadConfig(env, { port: 0, host: '127.0.0.1', ...(options.overrides ?? {}) });
  const captured = captureLogger(logLevel);
  const relay = createRelay({ config, log: captured.logger });
  const address = await relay.start(0, '127.0.0.1');
  const ownsDataDir = options.dataDir === undefined;

  return {
    relay,
    config,
    dataDir,
    logs: captured.lines,
    port: address.port,
    base: `http://127.0.0.1:${address.port}`,
    /**
     * @param {{keepData?: boolean}} [stopOptions]
     */
    async stop(stopOptions = {}) {
      await relay.close();
      if (ownsDataDir && stopOptions.keepData !== true) await removeDataDir(dataDir);
    },
  };
}

/**
 * Call a relay REST endpoint. Paths are relative to the documented `/api/v1`.
 * @param {Awaited<ReturnType<typeof startRelay>>} handle
 * @param {string} method
 * @param {string} path
 * @param {{body?: any, token?: string, headers?: Record<string,string>, prefix?: string}} [options]
 * @returns {Promise<{status: number, headers: Headers, body: any, text: string}>}
 */
export async function api(handle, method, path, options = {}) {
  const prefix = options.prefix ?? '/api/v1';
  const headers = { ...(options.headers ?? {}) };
  if (options.body !== undefined) headers['content-type'] = 'application/json';
  if (options.token) headers.authorization = `Bearer ${options.token}`;
  const response = await fetch(`${handle.base}${prefix}${path}`, {
    method,
    headers,
    body: options.body === undefined ? undefined : JSON.stringify(options.body),
  });
  const text = await response.text();
  let body = null;
  try {
    body = text.length > 0 ? JSON.parse(text) : null;
  } catch {
    body = text;
  }
  return { status: response.status, headers: response.headers, body, text };
}

/**
 * @param {Awaited<ReturnType<typeof startRelay>>} handle
 * @param {{name?: string, pin?: string}} [options]
 */
export async function loginDemo(handle, options = {}) {
  const response = await api(handle, 'POST', '/auth/demo', {
    body: { name: options.name ?? 'Demo User', pin: options.pin ?? '1337' },
  });
  if (response.status !== 200) throw new Error(`demo login failed: ${response.status} ${response.text}`);
  return response.body;
}

/**
 * @param {Awaited<ReturnType<typeof startRelay>>} handle
 * @param {string} token
 * @param {{name?: string, model?: string}} [options]
 */
export async function claimDevice(handle, token, options = {}) {
  const response = await api(handle, 'POST', '/devices/claim', {
    token,
    body: { name: options.name ?? 'X79 WORKSTATION', model: options.model ?? 'custom' },
  });
  if (response.status !== 200) throw new Error(`claim failed: ${response.status} ${response.text}`);
  return response.body;
}

/**
 * Open an agent WebSocket and complete the `auth` handshake.
 * @param {Awaited<ReturnType<typeof startRelay>>} handle
 * @param {{token: string, deviceId: string, agentVersion?: string, platform?: string, respondToPings?: boolean, query?: string}} options
 */
export async function openAgent(handle, options) {
  const ws = await connectRaw(handle.port, `/ws?role=agent${options.query ?? ''}`, {
    respondToPings: options.respondToPings,
  });
  ws.sendJson({
    type: 'auth',
    role: 'agent',
    token: options.token,
    deviceId: options.deviceId,
    agentVersion: options.agentVersion ?? '1.0.0',
    platform: options.platform ?? 'windows',
  });
  const hello = await ws.nextJson((message) => message.type === 'hello');
  return { ws, hello };
}

/**
 * Open a viewer WebSocket and complete the `auth` handshake.
 * @param {Awaited<ReturnType<typeof startRelay>>} handle
 * @param {{token: string, deviceId?: string, query?: string, respondToPings?: boolean}} options
 */
export async function openViewer(handle, options) {
  const ws = await connectRaw(handle.port, `/ws?role=viewer${options.query ?? ''}`, {
    respondToPings: options.respondToPings,
  });
  ws.sendJson({
    type: 'auth',
    role: 'viewer',
    token: options.token,
    ...(options.deviceId ? { deviceId: options.deviceId } : {}),
  });
  const hello = await ws.nextJson((message) => message.type === 'hello');
  return { ws, hello };
}

/**
 * Build a protocol-shaped tick.
 * @param {{seq?: number, ts?: number, cpu?: number, gpu?: number, mem?: number, memTotal?: number, temp?: number, gpuTemp?: number, down?: number, up?: number}} [options]
 */
export function makeTick(options = {}) {
  const ts = options.ts ?? Date.now() / 1000;
  return {
    type: 'tick',
    seq: options.seq ?? 1,
    ts,
    uptimeSec: 27349,
    metrics: {
      cpu: { load: options.cpu ?? 12.4, temp: options.temp ?? 57, clock: 3086, power: 95.2, voltage: 1.048 },
      gpu: {
        load: options.gpu ?? 3,
        temp: options.gpuTemp ?? 41,
        hotspot: 48,
        memUsed: 1234567890,
        memTotal: 8589934592,
        power: 22.4,
      },
      memory: { used: options.mem ?? 12884901888, total: options.memTotal ?? 34282795008, cached: 2147483648 },
      network: { downBps: options.down ?? 234000, upBps: options.up ?? 12000 },
    },
    sensors: { 'TCC-1-1': 56 },
    hist: { step: 2, cpu: [8.1, 9.4], gpu: [1, 2.2] },
  };
}

/**
 * Build a protocol-shaped snapshot.
 * @param {{deviceId?: string, name?: string, platform?: string}} [options]
 */
export function makeSnapshot(options = {}) {
  return {
    type: 'snapshot',
    device: {
      id: options.deviceId ?? 'dev_test',
      name: options.name ?? 'X79 WORKSTATION',
      host: 'DESKTOP-X79',
      platform: options.platform ?? 'windows',
      os: 'Windows 11 Pro for Workstations',
      osBuild: '10.0.29648',
      agentVersion: '1.0.0',
      cpuModel: 'Intel(R) Xeon(R) CPU E5-2696 v2 @ 2.50GHz',
      cpuCores: 12,
      cpuThreads: 24,
      memTotal: 34282795008,
      tags: ['workstation'],
    },
    sources: { primary: 'aida64', confidence: 0.98, items: [] },
    sensors: [{ id: 'TCC-1-1', name: 'CPU Core #1', sensor: 'CPU', type: 'temperature', unit: '°C' }],
    thresholds: [{ key: 'cpu.temp', warn: 85, crit: 95 }],
  };
}
