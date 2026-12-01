import { createHash, randomBytes } from 'node:crypto';
import net from 'node:net';
import { createLogger } from '../../src/log.mjs';

/** RFC 6455 magic GUID, duplicated here so tests do not trust `src/ws.mjs`. */
const GUID = '258EAFA5-E914-47DA-95CA-C5AB0DC85B11';

export const OP = Object.freeze({
  continuation: 0x0,
  text: 0x1,
  binary: 0x2,
  close: 0x8,
  ping: 0x9,
  pong: 0xa,
});

/** @param {Buffer} payload @returns {{code: number, reason: string}} */
function parseClosePayload(payload) {
  if (payload.length < 2) return { code: 1005, reason: '' };
  return { code: payload.readUInt16BE(0), reason: payload.subarray(2).toString('utf8') };
}

/** @param {number} code @param {string} [reason] @returns {Buffer} */
function closePayload(code, reason = '') {
  if (code === 1005 || code === 1006) return Buffer.alloc(0);
  const body = Buffer.alloc(2 + Buffer.byteLength(reason));
  body.writeUInt16BE(code, 0);
  if (reason) body.write(reason, 2);
  return body;
}

/**
 * Encode a client frame. Client frames must be masked; `mask: false` exists
 * only to exercise the server's protocol-error path.
 * @param {number} opcode
 * @param {Buffer|string} [payload]
 * @param {{fin?: boolean, mask?: boolean, maskKey?: Buffer}} [options]
 * @returns {Buffer}
 */
export function encodeClientFrame(opcode, payload = Buffer.alloc(0), options = {}) {
  const fin = options.fin !== false;
  const mask = options.mask !== false;
  const maskKey = options.maskKey ?? randomBytes(4);
  const data = Buffer.isBuffer(payload) ? payload : Buffer.from(String(payload), 'utf8');
  const length = data.length;
  const extended = length > 65535 ? 8 : length > 125 ? 2 : 0;
  const header = Buffer.alloc(2 + extended + (mask ? 4 : 0));
  header[0] = (fin ? 0x80 : 0x00) | (opcode & 0x0f);
  header[1] = (mask ? 0x80 : 0x00) | (length > 65535 ? 127 : length > 125 ? 126 : length);
  let offset = 2;
  if (length > 65535) {
    header.writeUInt32BE(Math.floor(length / 4294967296), 2);
    header.writeUInt32BE(length >>> 0, 6);
    offset = 10;
  } else if (length > 125) {
    header.writeUInt16BE(length, 2);
    offset = 4;
  }
  if (!mask) return Buffer.concat([header, data]);
  maskKey.copy(header, offset);
  const masked = Buffer.alloc(length);
  for (let i = 0; i < length; i += 1) masked[i] = data[i] ^ maskKey[i & 3];
  return Buffer.concat([header, masked]);
}

/**
 * Minimal RFC 6455 client built directly on `node:net` so tests can craft
 * masked/unmasked/fragmented frames and observe raw server behaviour.
 */
export class RawWs {
  /**
   * @param {net.Socket} socket
   * @param {{respondToPings?: boolean, statusLine?: string, handshakeHeaders?: Record<string,string>}} [options]
   */
  constructor(socket, options = {}) {
    this.socket = socket;
    this.respondToPings = options.respondToPings !== false;
    this.statusLine = options.statusLine ?? '';
    this.handshakeHeaders = options.handshakeHeaders ?? {};
    this.buffer = Buffer.alloc(0);
    this.history = [];
    this.inbox = [];
    this.waiters = [];
    this.closeSent = false;
    this.closed = false;
    this.maskedServerFrames = 0;
    this._fragment = null;

    socket.on('data', (chunk) => this._onData(chunk));
    socket.on('error', () => {});
    socket.on('close', () => {
      this.closed = true;
      this._push({ type: 'socket_close' });
    });
  }

  /** @param {any} frame */
  _push(frame) {
    this.history.push(frame);
    const index = this.waiters.findIndex((waiter) => waiter.predicate(frame));
    if (index >= 0) {
      const [waiter] = this.waiters.splice(index, 1);
      clearTimeout(waiter.timer);
      waiter.resolve(frame);
      return;
    }
    this.inbox.push(frame);
  }

  /**
   * Wait for the next frame (optionally matching `predicate`).
   * @param {(frame: any) => boolean} [predicate]
   * @param {number} [timeoutMs]
   * @returns {Promise<any>}
   */
  next(predicate = () => true, timeoutMs = 3000) {
    const index = this.inbox.findIndex((frame) => predicate(frame));
    if (index >= 0) return Promise.resolve(this.inbox.splice(index, 1)[0]);
    return new Promise((resolve, reject) => {
      const waiter = { predicate, resolve, timer: null };
      waiter.timer = setTimeout(() => {
        const at = this.waiters.indexOf(waiter);
        if (at >= 0) this.waiters.splice(at, 1);
        reject(new Error(`timed out waiting for frame; saw ${JSON.stringify(this.history.map((f) => f.type))}`));
      }, timeoutMs);
      this.waiters.push(waiter);
    });
  }

  /**
   * Wait for a text frame whose JSON payload matches `predicate`.
   * @param {(message: any) => boolean} [predicate]
   * @param {number} [timeoutMs]
   * @returns {Promise<any>}
   */
  async nextJson(predicate = () => true, timeoutMs = 3000) {
    const frame = await this.next((f) => f.type === 'message' && f.json !== null && predicate(f.json), timeoutMs);
    return frame.json;
  }

  /**
   * Resolve if no frame arrives within `ms` (used for coalescing assertions).
   * @param {number} ms
   * @param {(frame: any) => boolean} [predicate]
   * @returns {Promise<boolean>}
   */
  async idle(ms, predicate = () => true) {
    if (this.inbox.some(predicate)) return false;
    try {
      await this.next(predicate, ms);
      return false;
    } catch {
      return true;
    }
  }

  /** @param {string} text */
  sendText(text) {
    this.socket.write(encodeClientFrame(OP.text, text));
  }

  /** @param {any} value */
  sendJson(value) {
    this.sendText(JSON.stringify(value));
  }

  /** @param {Buffer} buffer */
  sendBinary(buffer) {
    this.socket.write(encodeClientFrame(OP.binary, buffer));
  }

  /** @param {string|Buffer} [payload] */
  sendPing(payload = '') {
    this.socket.write(encodeClientFrame(OP.ping, payload));
  }

  /** @param {string|Buffer} [payload] */
  sendPong(payload = '') {
    this.socket.write(encodeClientFrame(OP.pong, payload));
  }

  /**
   * @param {number} [code]
   * @param {string} [reason]
   */
  sendClose(code = 1000, reason = '') {
    if (this.closeSent) return;
    this.closeSent = true;
    this.socket.write(encodeClientFrame(OP.close, closePayload(code, reason)));
  }

  /**
   * Send an arbitrary frame (fragmentation / protocol-error tests).
   * @param {number} opcode
   * @param {Buffer|string} [payload]
   * @param {{fin?: boolean, mask?: boolean}} [options]
   */
  sendFrame(opcode, payload = Buffer.alloc(0), options = {}) {
    this.socket.write(encodeClientFrame(opcode, payload, options));
  }

  /** @param {Buffer} buffer */
  sendRaw(buffer) {
    this.socket.write(buffer);
  }

  /** @param {number} [timeoutMs] @returns {Promise<{code: number, reason: string}>} */
  async waitClose(timeoutMs = 3000) {
    const frame = await this.next((f) => f.type === 'close', timeoutMs);
    return { code: frame.code, reason: frame.reason };
  }

  /** @param {number} [timeoutMs] @returns {Promise<void>} */
  async waitSocketClose(timeoutMs = 3000) {
    if (this.closed) return;
    await this.next((f) => f.type === 'socket_close', timeoutMs);
  }

  /** @param {Buffer} chunk */
  _onData(chunk) {
    this.buffer = this.buffer.length === 0 ? chunk : Buffer.concat([this.buffer, chunk]);
    while (this.buffer.length >= 2) {
      const buf = this.buffer;
      const fin = (buf[0] & 0x80) !== 0;
      const opcode = buf[0] & 0x0f;
      const masked = (buf[1] & 0x80) !== 0;
      let length = buf[1] & 0x7f;
      let offset = 2;
      if (length === 126) {
        if (buf.length < 4) return;
        length = buf.readUInt16BE(2);
        offset = 4;
      } else if (length === 127) {
        if (buf.length < 10) return;
        length = Number(buf.readBigUInt64BE(2));
        offset = 10;
      }
      let maskKey = null;
      if (masked) {
        if (buf.length < offset + 4) return;
        maskKey = buf.subarray(offset, offset + 4);
        offset += 4;
      }
      if (buf.length < offset + length) return;
      let payload = Buffer.from(buf.subarray(offset, offset + length));
      if (maskKey) {
        this.maskedServerFrames += 1;
        for (let i = 0; i < payload.length; i += 1) payload[i] ^= maskKey[i & 3];
      }
      this.buffer = buf.subarray(offset + length);
      this._handleFrame(fin, opcode, payload);
    }
  }

  /**
   * @param {boolean} fin
   * @param {number} opcode
   * @param {Buffer} payload
   */
  _handleFrame(fin, opcode, payload) {
    if (opcode === OP.text || opcode === OP.binary) {
      if (!fin) {
        this._fragment = { opcode, chunks: [payload] };
        return;
      }
      this._deliverMessage(opcode, payload);
      return;
    }
    if (opcode === OP.continuation) {
      if (!this._fragment) throw new Error('unexpected continuation from server');
      this._fragment.chunks.push(payload);
      if (!fin) return;
      const data = Buffer.concat(this._fragment.chunks);
      const op = this._fragment.opcode;
      this._fragment = null;
      this._deliverMessage(op, data);
      return;
    }
    if (opcode === OP.close) {
      const { code, reason } = parseClosePayload(payload);
      this._push({ type: 'close', code, reason });
      if (!this.closeSent) {
        this.closeSent = true;
        try {
          this.socket.write(encodeClientFrame(OP.close, closePayload(code === 1005 ? 1000 : code, '')));
        } catch {
          /* socket gone */
        }
      }
      return;
    }
    if (opcode === OP.ping) {
      this._push({ type: 'ping', data: payload });
      if (this.respondToPings && !this.closeSent) this.sendPong(payload);
      return;
    }
    if (opcode === OP.pong) {
      this._push({ type: 'pong', data: payload });
      return;
    }
    this._push({ type: 'unknown', opcode, data: payload });
  }

  /**
   * @param {number} opcode
   * @param {Buffer} data
   */
  _deliverMessage(opcode, data) {
    if (opcode === OP.text) {
      const text = data.toString('utf8');
      let json = null;
      try {
        json = JSON.parse(text);
      } catch {
        json = null;
      }
      this._push({ type: 'message', data: text, json });
    } else {
      this._push({ type: 'binary', data });
    }
  }

  /** @param {number} [code] @param {string} [reason] */
  close(code = 1000, reason = '') {
    this.sendClose(code, reason);
    setTimeout(() => this.socket.destroy(), 50).unref?.();
  }

  destroy() {
    this.closed = true;
    this.socket.destroy();
  }
}

/**
 * Open a raw WebSocket to `port` + `path`, asserting a valid RFC 6455
 * handshake (101 + correct Sec-WebSocket-Accept) before resolving.
 * @param {number} port
 * @param {string} path
 * @param {{host?: string, respondToPings?: boolean, headers?: Record<string,string>}} [options]
 * @returns {Promise<RawWs>}
 */
export async function connectRaw(port, path, options = {}) {
  const host = options.host ?? '127.0.0.1';
  const key = randomBytes(16).toString('base64');
  const expectedAccept = createHash('sha1').update(key + GUID).digest('base64');

  const socket = await new Promise((resolve, reject) => {
    const connection = net.connect({ port, host });
    connection.once('connect', () => resolve(connection));
    connection.once('error', reject);
  });

  const lines = [
    `GET ${path} HTTP/1.1`,
    `Host: ${host}:${port}`,
    'Upgrade: websocket',
    'Connection: Upgrade',
    `Sec-WebSocket-Key: ${key}`,
    'Sec-WebSocket-Version: 13',
    ...Object.entries(options.headers ?? {}).map(([name, value]) => `${name}: ${value}`),
  ];
  socket.write(`${lines.join('\r\n')}\r\n\r\n`);

  return new Promise((resolve, reject) => {
    let buffer = Buffer.alloc(0);
    const timer = setTimeout(() => {
      socket.destroy();
      reject(new Error('handshake timed out'));
    }, 3000);
    timer.unref?.();

    const onData = (chunk) => {
      buffer = Buffer.concat([buffer, chunk]);
      const index = buffer.indexOf('\r\n\r\n');
      if (index < 0) return;
      clearTimeout(timer);
      socket.off('data', onData);
      const head = buffer.subarray(0, index).toString('latin1');
      const rest = buffer.subarray(index + 4);
      const [statusLine, ...headerLines] = head.split('\r\n');
      /** @type {Record<string, string>} */
      const headers = {};
      for (const line of headerLines) {
        const colon = line.indexOf(':');
        if (colon > 0) headers[line.slice(0, colon).trim().toLowerCase()] = line.slice(colon + 1).trim();
      }
      if (!/^HTTP\/1\.1 101/.test(statusLine)) {
        socket.destroy();
        reject(new Error(`handshake failed: ${statusLine}`));
        return;
      }
      if (headers['sec-websocket-accept'] !== expectedAccept) {
        socket.destroy();
        reject(new Error(`bad Sec-WebSocket-Accept: ${headers['sec-websocket-accept']} != ${expectedAccept}`));
        return;
      }
      const client = new RawWs(socket, {
        respondToPings: options.respondToPings,
        statusLine,
        handshakeHeaders: headers,
      });
      if (rest.length > 0) client._onData(rest);
      resolve(client);
    };
    socket.on('data', onData);
    socket.on('error', reject);
  });
}

/**
 * Pull the status line + headers from a raw HTTP request without a WebSocket
 * upgrade (handshake rejection tests).
 * @param {number} port
 * @param {string} requestText
 * @returns {Promise<{statusLine: string, headers: Record<string,string>, body: string}>}
 */
export async function rawHttpExchange(port, requestText) {
  const socket = await new Promise((resolve, reject) => {
    const connection = net.connect({ port, host: '127.0.0.1' });
    connection.once('connect', () => resolve(connection));
    connection.once('error', reject);
  });
  socket.write(requestText);
  return new Promise((resolve, reject) => {
    let buffer = Buffer.alloc(0);
    const timer = setTimeout(() => {
      socket.destroy();
      reject(new Error('raw http timed out'));
    }, 3000);
    timer.unref?.();
    socket.on('data', (chunk) => {
      buffer = Buffer.concat([buffer, chunk]);
      const index = buffer.indexOf('\r\n\r\n');
      if (index < 0) return;
      clearTimeout(timer);
      const head = buffer.subarray(0, index).toString('latin1');
      const body = buffer.subarray(index + 4).toString('utf8');
      const [statusLine, ...headerLines] = head.split('\r\n');
      /** @type {Record<string, string>} */
      const headers = {};
      for (const line of headerLines) {
        const colon = line.indexOf(':');
        if (colon > 0) headers[line.slice(0, colon).trim().toLowerCase()] = line.slice(colon + 1).trim();
      }
      socket.destroy();
      resolve({ statusLine, headers, body });
    });
    socket.on('error', reject);
  });
}

/** @param {string} [level] */
export function captureLogger(level = 'error') {
  const lines = [];
  const stream = {
    write(chunk) {
      lines.push(String(chunk).trimEnd());
      return true;
    },
  };
  return { logger: createLogger({ level, stream }), lines };
}
