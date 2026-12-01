import fs from 'node:fs';
import path from 'node:path';
import http from 'node:http';
import https from 'node:https';
import { pathToFileURL } from 'node:url';
import { loadConfig } from './config.mjs';
import { createLogger } from './log.mjs';
import { Store } from './store.mjs';
import { AuthService } from './auth.mjs';
import { Hub } from './hub.mjs';
import { clientIp, createApi } from './http.mjs';
import { acceptUpgrade } from './ws.mjs';

const WS_PATHS = new Set(['/ws', '/api/v1/ws']);

const HELP = `Exc\u03b1libur relay

Usage: node src/server.mjs [--tls] [--port N] [--host ADDR]

Environment: see .env.example and README.md.
  AUTH=both|ms|demo        enabled sign-in flows (default both)
  RELAY_SECRET=<secret>    HS256 key for relay session JWTs (required in prod)
  MS_CLIENT_ID=<id>        Microsoft Entra public client id
  TLS_CERT / TLS_KEY       PEM paths to terminate TLS directly
  DATA_DIR=<dir>           state.json + history/ location (default ./data)
`;

/**
 * @param {import('node:net').Socket} socket
 * @param {number} status
 * @param {string} code
 */
function rejectSocket(socket, status, code) {
  const body = JSON.stringify({ error: code });
  const reason = status === 404 ? 'Not Found' : 'Bad Request';
  try {
    socket.write(
      `HTTP/1.1 ${status} ${reason}\r\nConnection: close\r\nContent-Type: application/json\r\n` +
        `Content-Length: ${Buffer.byteLength(body)}\r\n\r\n${body}`,
    );
  } catch {
    /* socket already gone */
  }
  socket.end();
  const timer = setTimeout(() => socket.destroy(), 200);
  timer.unref?.();
}

/**
 * Build a relay instance (HTTP(S) server + store + auth + hub) without
 * listening. Tests call this with an explicit `config`.
 * @param {{config?: import('./config.mjs').RelayConfig, env?: Record<string, string|undefined>, overrides?: object, log?: import('./log.mjs').Logger}} [options]
 */
export function createRelay(options = {}) {
  const config = options.config ?? loadConfig(options.env ?? process.env, options.overrides ?? {});
  const log = options.log ?? createLogger({ level: config.logLevel });

  const store = new Store({ dataDir: config.dataDir, log, stateFlushMs: config.stateFlushMs });
  const auth = new AuthService({
    config,
    store,
    log,
    devicesOf: (accountId) => hub.listDevices(accountId),
  });
  const hub = new Hub({ config, store, auth, log });
  const handler = createApi({ config, store, hub, auth, log, startedAt: Date.now() });

  const server = config.tls
    ? https.createServer({ cert: config.tls.cert, key: config.tls.key }, handler)
    : http.createServer(handler);

  /** @type {Set<import('node:net').Socket>} upgraded sockets left open by a peer */
  const upgradedSockets = new Set();

  server.on('upgrade', (req, socket, head) => {
    socket.on('error', () => {
      /* never let an upgrade socket crash the process */
    });
    upgradedSockets.add(socket);
    socket.on('close', () => upgradedSockets.delete(socket));
    let url;
    try {
      url = new URL(req.url ?? '/ws', 'http://relay.invalid');
    } catch {
      rejectSocket(socket, 400, 'bad_request');
      return;
    }
    if (!WS_PATHS.has(url.pathname)) {
      rejectSocket(socket, 404, 'not_found');
      return;
    }
    const connection = acceptUpgrade(req, socket, head, {
      maxPayload: config.maxPayloadBytes,
      maxBufferedBytes: config.maxBufferedBytes,
    });
    if (!connection) return;
    hub.handleSocket(connection, url, clientIp(req, config));
  });

  server.on('clientError', (err, socket) => {
    if (socket.writable) socket.end('HTTP/1.1 400 Bad Request\r\nConnection: close\r\n\r\n');
  });

  return {
    config,
    log,
    store,
    auth,
    hub,
    server,

    /**
     * Load persisted state, start the hub timers and listen.
     * @param {number} [port]
     * @param {string} [host]
     * @returns {Promise<{port: number, host: string}>}
     */
    async start(port = config.port, host = config.host) {
      await store.load();
      await hub.start();
      await new Promise((resolve, reject) => {
        const onError = (err) => {
          server.off('listening', onListening);
          reject(err);
        };
        const onListening = () => {
          server.off('error', onError);
          resolve();
        };
        server.once('error', onError);
        server.once('listening', onListening);
        // --- 单实例锁：同一 DATA_DIR 只允许一个中继进程 ---
// 之前踩过的坑：两个中继用不同的 JWT 密钥各起一个，导致 agent 的 token 验签失败（401 bad_signature）。
{
  const lockFile = path.join(config.dataDir, 'relay.lock');
  try {
    if (fs.existsSync(lockFile)) {
      const prev = JSON.parse(fs.readFileSync(lockFile, 'utf8'));
      let alive = false;
      try { process.kill(prev.pid, 0); alive = true; } catch { alive = false; }
      if (alive) {
        log.info('another relay is running, exiting', { pid: prev.pid, port: prev.port });
        process.exit(0);
      }
    }
  } catch { }
  try {
    fs.mkdirSync(config.dataDir, { recursive: true });
    fs.writeFileSync(lockFile, JSON.stringify({ pid: process.pid, port, startedAt: Date.now() }));
    const cleanup = () => { try { fs.unlinkSync(lockFile); } catch { } };
    process.on('exit', cleanup);
    process.on('SIGINT', () => { cleanup(); process.exit(0); });
    process.on('SIGTERM', () => { cleanup(); process.exit(0); });
  } catch (e) { log.warn?.('lock write failed', { error: String(e) }); }
}

server.listen(port, host);
      });
      const address = server.address();
      const actualPort = address && typeof address === 'object' ? address.port : port;
      log.info('server.listen', {
        host,
        port: actualPort,
        tls: Boolean(config.tls),
        auth: config.providers.join(','),
        version: config.version,
      });
      return { port: actualPort, host };
    },

    /**
     * Graceful shutdown: close sockets with 1001, flush state and history.
     * @returns {Promise<void>}
     */
    async close() {
      await hub.stop();
      await store.close();
      // `server.close()` waits for upgraded sockets, but `closeAllConnections()`
      // does not destroy them - terminate any peer that outlived the hub.
      for (const socket of upgradedSockets) {
        try {
          socket.destroy();
        } catch {
          /* already gone */
        }
      }
      upgradedSockets.clear();
      await new Promise((resolve) => {
        if (!server.listening) {
          resolve();
          return;
        }
        let done = false;
        const finish = () => {
          if (done) return;
          done = true;
          resolve();
        };
        server.close(finish);
        server.closeAllConnections?.();
        const timer = setTimeout(finish, 1000);
        timer.unref?.();
      });
      log.info('server.closed', {});
    },
  };
}

/**
 * @param {string[]} argv
 * @returns {{tls: boolean, port: number|null, host: string|null, help: boolean}}
 */
function parseArgs(argv) {
  const args = { tls: false, port: null, host: null, help: false };
  for (let i = 0; i < argv.length; i += 1) {
    const arg = argv[i];
    if (arg === '--tls') args.tls = true;
    else if (arg === '--help' || arg === '-h') args.help = true;
    else if (arg === '--port' || arg.startsWith('--port=')) {
      const value = arg === '--port' ? argv[(i += 1)] : arg.slice('--port='.length);
      args.port = Number.parseInt(value ?? '', 10);
      if (!Number.isInteger(args.port) || args.port < 0 || args.port > 65535) {
        throw new Error('--port expects an integer between 0 and 65535');
      }
    } else if (arg === '--host' || arg.startsWith('--host=')) {
      const value = arg === '--host' ? argv[(i += 1)] : arg.slice('--host='.length);
      if (!value) throw new Error('--host expects an address');
      args.host = value;
    } else throw new Error(`unknown argument: ${arg}`);
  }
  return args;
}

/** CLI entry point. */
async function main() {
  let args;
  try {
    args = parseArgs(process.argv.slice(2));
  } catch (err) {
    process.stderr.write(`relay: ${err.message}\n`);
    process.exit(1);
  }
  if (args.help) {
    process.stdout.write(HELP);
    return;
  }

  let config;
  try {
    config = loadConfig(process.env);
  } catch (err) {
    process.stderr.write(`relay: ${err.message}\n`);
    process.exit(1);
  }
  if (args.tls && !config.tls) {
    process.stderr.write('relay: --tls requires TLS_CERT and TLS_KEY\n');
    process.exit(1);
  }

  const log = createLogger({ level: config.logLevel });
  if (config.sessionSecretEphemeral) {
    log.warn('server.ephemeral_secret', { hint: 'set RELAY_SECRET so sessions survive restarts' });
  }
  if (config.providers.includes('ms') && !config.msClientId) {
    log.warn('server.ms_client_missing', { hint: 'set MS_CLIENT_ID or AUTH=demo' });
  }
  if (config.tls) log.info('server.tls', { cert: 'loaded', key: 'loaded' });

  const relay = createRelay({ config, log });
  try {
    await relay.start(args.port ?? config.port, args.host ?? config.host);
  } catch (err) {
    log.error('server.listen_failed', { error: err.message });
    process.exit(1);
  }

  let closing = false;
  /** @param {string} signal */
  const shutdown = (signal) => {
    if (closing) return;
    closing = true;
    log.info('server.shutdown', { signal });
    const force = setTimeout(() => {
      log.warn('server.shutdown_forced', {});
      process.exit(1);
    }, 10_000);
    force.unref?.();
    relay.close().then(
      () => process.exit(0),
      (err) => {
        log.error('server.shutdown_failed', { error: err.message });
        process.exit(1);
      },
    );
  };
  process.on('SIGINT', () => shutdown('SIGINT'));
  process.on('SIGTERM', () => shutdown('SIGTERM'));
  process.on('unhandledRejection', (reason) => log.error('process.unhandled_rejection', { error: String(reason) }));
  process.on('uncaughtException', (err) => {
    log.error('process.uncaught_exception', { error: err.message });
    process.exit(1);
  });
}

const entryUrl = process.argv[1] ? pathToFileURL(process.argv[1]).href.toLowerCase() : '';
if (entryUrl && entryUrl === import.meta.url.toLowerCase()) {
  await main();
}
