import { createHash } from 'node:crypto';
import { EventEmitter } from 'node:events';

/** RFC 6455 handshake magic value. */
const WS_GUID = '258EAFA5-E914-47DA-95CA-C5AB0DC85B11';

/** WebSocket frame opcodes (RFC 6455 §5.2). */
const OPCODE = Object.freeze({
  continuation: 0x0,
  text: 0x1,
  binary: 0x2,
  close: 0x8,
  ping: 0x9,
  pong: 0xa,
});

/** Close codes used by the relay (4001 is the app-defined "replaced" code). */
export const CLOSE_CODE = Object.freeze({
  normal: 1000,
  goingAway: 1001,
  protocolError: 1002,
  invalidPayload: 1007,
  policyViolation: 1008,
  messageTooBig: 1009,
  internalError: 1011,
  replaced: 4001,
});

const DEFAULTS = Object.freeze({
  maxPayload: 1024 * 1024,
  maxBufferedBytes: 4 * 1024 * 1024,
  closeTimeoutMs: 5000,
});

const STATUS_TEXT = Object.freeze({ 400: 'Bad Request', 426: 'Upgrade Required' });
const utf8 = new TextDecoder('utf-8', { fatal: true });

/**
 * Compute the `Sec-WebSocket-Accept` response value for a client key.
 * @param {string} key base64 `Sec-WebSocket-Key`
 * @returns {string}
 */
export function computeAccept(key) {
  return createHash('sha1').update(key + WS_GUID).digest('base64');
}

/**
 * Encode one unmasked (server side) WebSocket frame.
 * @param {number} opcode
 * @param {Buffer|string} [payload]
 * @param {boolean} [fin]
 * @returns {Buffer}
 */
function encodeFrame(opcode, payload = Buffer.alloc(0), fin = true) {
  const data = Buffer.isBuffer(payload) ? payload : Buffer.from(String(payload), 'utf8');
  const length = data.length;
  const extended = length > 65535 ? 8 : length > 125 ? 2 : 0;
  const header = Buffer.allocUnsafe(2 + extended);
  header[0] = (fin ? 0x80 : 0x00) | (opcode & 0x0f);
  let offset = 2;
  if (length > 65535) {
    header[1] = 127;
    header.writeUInt32BE(0, 2);
    header.writeUInt32BE(length, 6);
    offset = 10;
  } else if (length > 125) {
    header[1] = 126;
    header.writeUInt16BE(length, 2);
    offset = 4;
  } else {
    header[1] = length;
  }
  return Buffer.concat([header, data], offset + length);
}

/**
 * @param {number} code
 * @param {string} [reason]
 * @returns {Buffer}
 */
function encodeClose(code, reason = '') {
  if (code === 1005 || code === 1006) return Buffer.alloc(0);
  const body = Buffer.allocUnsafe(2 + Buffer.byteLength(reason, 'utf8'));
  body.writeUInt16BE(code, 0);
  if (reason) body.write(reason, 2, 'utf8');
  return body;
}

/**
 * @param {number} code
 * @returns {boolean}
 */
function isValidCloseCode(code) {
  if (code >= 3000 && code <= 4999) return true;
  if (code >= 1000 && code <= 1015) return code !== 1004 && code !== 1005 && code !== 1006;
  return false;
}

/**
 * @param {import('node:net').Socket} socket
 * @param {number} status
 * @param {string} reason
 * @param {Record<string, string>} [headers]
 */
function rejectHandshake(socket, status, reason, headers = {}) {
  const body = JSON.stringify({ error: reason });
  const lines = [
    `HTTP/1.1 ${status} ${STATUS_TEXT[status] ?? 'Error'}`,
    'Connection: close',
    'Content-Type: application/json',
    `Content-Length: ${Buffer.byteLength(body)}`,
    ...Object.entries(headers).map(([name, value]) => `${name}: ${value}`),
  ];
  try {
    socket.write(`${lines.join('\r\n')}\r\n\r\n${body}`);
  } catch {
    /* socket already gone */
  }
  socket.end();
  const timer = setTimeout(() => socket.destroy(), 200);
  timer.unref?.();
}

/**
 * A single RFC 6455 server-side WebSocket connection.
 *
 * Emits:
 *  - `message` (text: string)
 *  - `binary` (Buffer)
 *  - `ping` / `pong` (Buffer payload)
 *  - `close` ({code, reason, wasClean})
 *  - `error` (protocol/socket error, only when a listener is attached)
 */
export class WsConnection extends EventEmitter {
  /**
   * @param {import('node:net').Socket} socket upgraded TCP socket
   * @param {{maxPayload?: number, maxBufferedBytes?: number, closeTimeoutMs?: number}} [options]
   */
  constructor(socket, options = {}) {
    super();
    this.socket = socket;
    this.maxPayload = options.maxPayload ?? DEFAULTS.maxPayload;
    this.maxBufferedBytes = options.maxBufferedBytes ?? DEFAULTS.maxBufferedBytes;
    this.closeTimeoutMs = options.closeTimeoutMs ?? DEFAULTS.closeTimeoutMs;

    /** @type {'open'|'closing'|'closed'} */
    this.readyState = 'open';
    /** Unix ms of the last inbound byte; used for the idle/heartbeat sweep. */
    this.lastActivity = Date.now();

    /** @type {Buffer} */
    this._buffer = Buffer.alloc(0);
    /** @type {Buffer[]} */
    this._fragments = [];
    this._fragmentBytes = 0;
    this._fragmentedOpcode = 0;
    this._closeSent = false;
    this._ended = false;
    this._closeEmitted = false;
    /** @type {NodeJS.Timeout|null} */
    this._closeTimer = null;

    socket.setNoDelay?.(true);
    socket.setTimeout?.(0);
    socket.on('data', (chunk) => this._ingest(chunk));
    socket.on('close', () => this._onSocketClose());
    socket.on('error', (err) => {
      if (this.listenerCount('error') > 0) this.emit('error', err);
    });
  }

  /** @returns {number} bytes queued in the kernel/libuv send buffer */
  get bufferedBytes() {
    return this.socket.writableLength ?? 0;
  }

  /** @returns {boolean} */
  get isOpen() {
    return this.readyState === 'open' && !this._closeSent;
  }

  /**
   * Send a text (string) or binary (Buffer) frame.
   * Returns `false` when the socket is closing or the write buffer is over the
   * backpressure budget; callers are expected to drop the consumer.
   * @param {string|Buffer} data
   * @returns {boolean}
   */
  send(data) {
    if (!this.isOpen || this._ended) return false;
    if (this.bufferedBytes > this.maxBufferedBytes) return false;
    const isText = typeof data === 'string';
    const payload = isText ? Buffer.from(data, 'utf8') : Buffer.from(data);
    this.socket.write(encodeFrame(isText ? OPCODE.text : OPCODE.binary, payload));
    return true;
  }

  /**
   * @param {unknown} value
   * @returns {boolean}
   */
  sendJson(value) {
    let json;
    try {
      json = JSON.stringify(value);
    } catch {
      return false;
    }
    return this.send(json);
  }

  /**
   * Send a protocol-level ping frame.
   * @param {string|Buffer} [payload]
   * @returns {boolean}
   */
  ping(payload = Buffer.alloc(0)) {
    return this._writeControl(OPCODE.ping, payload);
  }

  /**
   * Start the close handshake. The TCP socket is torn down once the peer
   * replies (or after `closeTimeoutMs`).
   * @param {number} [code]
   * @param {string} [reason]
   */
  close(code = CLOSE_CODE.normal, reason = '') {
    if (this._closeSent || this.readyState === 'closed') return;
    this._closeSent = true;
    this.readyState = 'closing';
    try {
      this.socket.write(encodeFrame(OPCODE.close, encodeClose(code, reason)));
    } catch {
      /* peer vanished */
    }
    this._armCloseTimer();
  }

  /** Destroy the TCP socket immediately (no close frame). */
  terminate() {
    this.readyState = 'closed';
    this._ended = true;
    this._destroy();
  }

  /**
   * @param {Buffer} chunk
   */
  _ingest(chunk) {
    if (this.readyState === 'closed' || this._ended) return;
    this.lastActivity = Date.now();
    this._buffer = this._buffer.length === 0 ? chunk : Buffer.concat([this._buffer, chunk]);
    while (!this._ended && this._buffer.length >= 2) {
      if (!this._parseFrame()) break;
    }
  }

  /**
   * Parse one frame from `_buffer`.
   * @returns {boolean} true when a frame was consumed and more data may follow
   */
  _parseFrame() {
    const buf = this._buffer;
    const b0 = buf[0];
    const b1 = buf[1];
    const fin = (b0 & 0x80) !== 0;
    const rsv = b0 & 0x70;
    const opcode = b0 & 0x0f;
    const masked = (b1 & 0x80) !== 0;
    let length = b1 & 0x7f;
    let offset = 2;

    if (rsv !== 0) return this._fail(CLOSE_CODE.protocolError, 'rsv_not_zero');

    if (length === 126) {
      if (buf.length < 4) return false;
      length = buf.readUInt16BE(2);
      offset = 4;
    } else if (length === 127) {
      if (buf.length < 10) return false;
      const high = buf.readUInt32BE(2);
      const low = buf.readUInt32BE(6);
      if (high !== 0 || low > this.maxPayload) return this._fail(CLOSE_CODE.messageTooBig, 'frame_too_large');
      length = low;
      offset = 10;
    }

    if (!masked) return this._fail(CLOSE_CODE.protocolError, 'client_frame_not_masked');
    if (buf.length < offset + 4) return false;
    const maskKey = buf.subarray(offset, offset + 4);
    offset += 4;

    if (length > this.maxPayload) return this._fail(CLOSE_CODE.messageTooBig, 'frame_too_large');
    if (buf.length < offset + length) return false;

    const payload = Buffer.allocUnsafe(length);
    buf.copy(payload, 0, offset, offset + length);
    for (let i = 0; i < length; i += 1) payload[i] ^= maskKey[i & 3];

    this._buffer = buf.subarray(offset + length);
    return this._dispatchFrame(fin, opcode, payload);
  }

  /**
   * @param {boolean} fin
   * @param {number} opcode
   * @param {Buffer} payload
   * @returns {boolean}
   */
  _dispatchFrame(fin, opcode, payload) {
    // After we have sent a close frame only the peer's close reply matters
    // (RFC 6455 §7.1.3: stop processing data).
    if (this._closeSent && opcode !== OPCODE.close) return true;
    if (opcode >= 0x8) return this._handleControl(fin, opcode, payload);
    return this._handleData(fin, opcode, payload);
  }

  /**
   * @param {boolean} fin
   * @param {number} opcode
   * @param {Buffer} payload
   * @returns {boolean}
   */
  _handleControl(fin, opcode, payload) {
    if (!fin) return this._fail(CLOSE_CODE.protocolError, 'fragmented_control_frame');
    if (payload.length > 125) return this._fail(CLOSE_CODE.protocolError, 'control_frame_too_long');
    switch (opcode) {
      case OPCODE.ping:
        this._writeControl(OPCODE.pong, payload);
        if (this.listenerCount('ping') > 0) this.emit('ping', payload);
        return true;
      case OPCODE.pong:
        if (this.listenerCount('pong') > 0) this.emit('pong', payload);
        return true;
      case OPCODE.close:
        return this._receiveClose(payload);
      default:
        return this._fail(CLOSE_CODE.protocolError, 'unknown_control_opcode');
    }
  }

  /**
   * @param {boolean} fin
   * @param {number} opcode
   * @param {Buffer} payload
   * @returns {boolean}
   */
  _handleData(fin, opcode, payload) {
    if (opcode === OPCODE.continuation) {
      if (this._fragmentedOpcode === 0) return this._fail(CLOSE_CODE.protocolError, 'unexpected_continuation');
    } else if (opcode !== OPCODE.text && opcode !== OPCODE.binary) {
      return this._fail(CLOSE_CODE.protocolError, 'unknown_opcode');
    } else if (this._fragmentedOpcode !== 0) {
      return this._fail(CLOSE_CODE.protocolError, 'expected_continuation');
    }
    if (opcode !== OPCODE.continuation) this._fragmentedOpcode = opcode;

    this._fragmentBytes += payload.length;
    if (this._fragmentBytes > this.maxPayload) return this._fail(CLOSE_CODE.messageTooBig, 'message_too_large');
    this._fragments.push(payload);
    if (!fin) return true;

    const message =
      this._fragments.length === 1 ? this._fragments[0] : Buffer.concat(this._fragments, this._fragmentBytes);
    const messageOpcode = this._fragmentedOpcode;
    this._fragments = [];
    this._fragmentBytes = 0;
    this._fragmentedOpcode = 0;

    if (messageOpcode === OPCODE.text) {
      let text;
      try {
        text = utf8.decode(message);
      } catch {
        return this._fail(CLOSE_CODE.invalidPayload, 'invalid_utf8');
      }
      if (this.listenerCount('message') > 0) this.emit('message', text);
    } else if (this.listenerCount('binary') > 0) {
      this.emit('binary', message);
    }
    return true;
  }

  /**
   * @param {Buffer} payload
   * @returns {boolean}
   */
  _receiveClose(payload) {
    let code = 1005;
    let reason = '';
    if (payload.length === 1) return this._fail(CLOSE_CODE.protocolError, 'bad_close_payload');
    if (payload.length >= 2) {
      code = payload.readUInt16BE(0);
      if (!isValidCloseCode(code)) return this._fail(CLOSE_CODE.protocolError, 'bad_close_code');
      try {
        reason = utf8.decode(payload.subarray(2));
      } catch {
        return this._fail(CLOSE_CODE.invalidPayload, 'bad_close_reason');
      }
    }
    this._ended = true;
    if (!this._closeSent) {
      this._closeSent = true;
      this.readyState = 'closing';
      try {
        this.socket.write(encodeFrame(OPCODE.close, encodeClose(code, reason)));
      } catch {
        /* peer vanished */
      }
      this._armCloseTimer();
    }
    this._emitClose(code, reason, true);
    try {
      this.socket.end();
    } catch {
      /* already closed */
    }
    return false;
  }

  /**
   * @param {number} opcode
   * @param {string|Buffer} [payload]
   * @returns {boolean}
   */
  _writeControl(opcode, payload) {
    if (!this.isOpen) return false;
    if (this.bufferedBytes > this.maxBufferedBytes) return false;
    const data = Buffer.isBuffer(payload) ? payload : Buffer.from(String(payload ?? ''), 'utf8');
    this.socket.write(encodeFrame(opcode, data.subarray(0, 125)));
    return true;
  }

  /**
   * Fail the connection: send a close frame, emit the error/close events and
   * half-close the socket.
   * @param {number} code
   * @param {string} reason
   * @returns {false}
   */
  _fail(code, reason) {
    if (this._ended || this.readyState === 'closed') return false;
    this._ended = true;
    if (!this._closeSent) {
      this._closeSent = true;
      this.readyState = 'closing';
      try {
        this.socket.write(encodeFrame(OPCODE.close, encodeClose(code, reason)));
      } catch {
        /* peer vanished */
      }
    }
    const error = Object.assign(new Error(reason), { code });
    if (this.listenerCount('error') > 0) this.emit('error', error);
    this._emitClose(code, reason, false);
    try {
      this.socket.end();
    } catch {
      /* already closed */
    }
    this._armCloseTimer(1000);
    return false;
  }

  /** @param {number} [ms] */
  _armCloseTimer(ms = this.closeTimeoutMs) {
    if (this._closeTimer) return;
    this._closeTimer = setTimeout(() => this._destroy(), ms);
    this._closeTimer.unref?.();
  }

  _destroy() {
    if (this._closeTimer) {
      clearTimeout(this._closeTimer);
      this._closeTimer = null;
    }
    try {
      this.socket.destroy();
    } catch {
      /* already destroyed */
    }
  }

  _onSocketClose() {
    this.readyState = 'closed';
    this._ended = true;
    this._emitClose(1006, 'socket_closed', false);
  }

  /**
   * @param {number} code
   * @param {string} reason
   * @param {boolean} wasClean
   */
  _emitClose(code, reason, wasClean) {
    if (this._closeEmitted) return;
    this._closeEmitted = true;
    this.readyState = 'closed';
    this._buffer = Buffer.alloc(0);
    this._fragments = [];
    this._fragmentBytes = 0;
    if (this._closeTimer) {
      clearTimeout(this._closeTimer);
      this._closeTimer = null;
    }
    this.emit('close', { code, reason, wasClean });
  }
}

/**
 * Complete an HTTP Upgrade request and wrap the socket in a WsConnection.
 * Writes a 400/426 response and destroys the socket when the handshake is
 * invalid; never negotiates extensions or subprotocols.
 * @param {import('node:http').IncomingMessage} req
 * @param {import('node:net').Socket} socket
 * @param {Buffer} head bytes already read past the HTTP headers
 * @param {{maxPayload?: number, maxBufferedBytes?: number}} [options]
 * @returns {WsConnection|null}
 */
export function acceptUpgrade(req, socket, head, options = {}) {
  socket.on('error', () => {
    /* pre-handshake socket errors must not crash the process */
  });

  const upgradeHeader = String(req.headers.upgrade ?? '').toLowerCase();
  const connectionHeader = String(req.headers.connection ?? '').toLowerCase();
  const key = req.headers['sec-websocket-key'];
  const version = String(req.headers['sec-websocket-version'] ?? '');
  const tokens = connectionHeader.split(',').map((token) => token.trim());

  if (upgradeHeader !== 'websocket' || !tokens.includes('upgrade') || typeof key !== 'string') {
    rejectHandshake(socket, 400, 'bad_handshake');
    return null;
  }
  if (version !== '13') {
    rejectHandshake(socket, 426, 'unsupported_websocket_version', { 'Sec-WebSocket-Version': '13' });
    return null;
  }

  let rawKey;
  try {
    rawKey = Buffer.from(key, 'base64');
  } catch {
    rawKey = null;
  }
  if (!rawKey || rawKey.length !== 16) {
    rejectHandshake(socket, 400, 'bad_sec_websocket_key');
    return null;
  }

  const response = [
    'HTTP/1.1 101 Switching Protocols',
    'Upgrade: websocket',
    'Connection: Upgrade',
    `Sec-WebSocket-Accept: ${computeAccept(key)}`,
  ].join('\r\n');
  socket.write(`${response}\r\n\r\n`);

  const conn = new WsConnection(socket, options);
  if (head && head.length > 0) conn._ingest(head);
  return conn;
}
