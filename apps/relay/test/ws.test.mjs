import test from 'node:test';
import assert from 'node:assert/strict';
import http from 'node:http';
import { EventEmitter } from 'node:events';
import { WsConnection, acceptUpgrade, computeAccept } from '../src/ws.mjs';
import { OP, connectRaw, encodeClientFrame, rawHttpExchange } from './lib/ws-client.mjs';

/**
 * Local WebSocket echo server used by the protocol-level tests.
 * @param {{maxPayload?: number, maxBufferedBytes?: number}} [options]
 */
async function startEchoServer(options = {}) {
  /** @type {any[]} */
  const events = [];
  /** @type {Set<import('node:net').Socket>} */
  const sockets = new Set();
  const server = http.createServer((req, res) => {
    res.writeHead(426, { 'content-type': 'application/json' });
    res.end(JSON.stringify({ error: 'upgrade_required' }));
  });
  server.on('connection', (socket) => {
    sockets.add(socket);
    socket.on('close', () => sockets.delete(socket));
  });
  server.on('upgrade', (req, socket, head) => {
    const conn = acceptUpgrade(req, socket, head, options);
    if (!conn) return;
    conn.on('message', (text) => {
      events.push({ kind: 'message', text });
      conn.send(text);
    });
    conn.on('binary', (buffer) => {
      events.push({ kind: 'binary', bytes: buffer.length });
      conn.send(buffer);
    });
    conn.on('ping', (payload) => events.push({ kind: 'ping', payload: payload.toString() }));
    conn.on('pong', (payload) => events.push({ kind: 'pong', payload: payload.toString() }));
    conn.on('close', (info) => events.push({ kind: 'close', code: info.code, reason: info.reason }));
    conn.on('error', () => {});
  });

  await new Promise((resolve) => server.listen(0, '127.0.0.1', resolve));
  const port = server.address().port;
  return {
    port,
    events,
    async close() {
      // Node's http server does not track upgraded sockets for close(), so
      // destroy them explicitly before waiting for the listener to shut down.
      for (const socket of sockets) socket.destroy();
      await new Promise((resolve) => server.close(resolve));
    },
  };
}

const delay = (ms) => new Promise((resolve) => setTimeout(resolve, ms));

test('computeAccept matches the RFC 6455 example', () => {
  assert.equal(computeAccept('dGhlIHNhbXBsZSBub25jZQ=='), 's3pPLMBiTxaQ9kYGzzhZRbK+xOo=');
});

test('handshake completes with 101 and an unmasked text round trip', async (t) => {
  const echo = await startEchoServer();
  t.after(() => echo.close());

  const ws = await connectRaw(echo.port, '/ws');
  assert.match(ws.statusLine, /^HTTP\/1\.1 101/);
  assert.equal(ws.handshakeHeaders.upgrade.toLowerCase(), 'websocket');
  assert.equal(ws.maskedServerFrames, 0);

  ws.sendText('héllo 🚀');
  const echoed = await ws.next((frame) => frame.type === 'message');
  assert.equal(echoed.data, 'héllo 🚀');
  assert.equal(ws.maskedServerFrames, 0, 'server frames must never be masked');
  ws.destroy();
});

test('binary frames round trip', async (t) => {
  const echo = await startEchoServer();
  t.after(() => echo.close());
  const ws = await connectRaw(echo.port, '/ws');
  ws.sendBinary(Buffer.from([0, 1, 2, 255]));
  const binary = await ws.next((frame) => frame.type === 'binary');
  assert.deepEqual([...binary.data], [0, 1, 2, 255]);
  ws.destroy();
});

test('ping gets a pong with the same payload', async (t) => {
  const echo = await startEchoServer();
  t.after(() => echo.close());
  const ws = await connectRaw(echo.port, '/ws');
  ws.sendPing('abc');
  const pong = await ws.next((frame) => frame.type === 'pong');
  assert.equal(pong.data.toString(), 'abc');
  ws.destroy();
});

test('close handshake exchanges 1000 and closes the TCP socket', async (t) => {
  const echo = await startEchoServer();
  t.after(() => echo.close());
  const ws = await connectRaw(echo.port, '/ws');

  ws.sendClose(1000, 'bye');
  const close = await ws.waitClose();
  assert.equal(close.code, 1000);
  await ws.waitSocketClose();

  const serverClose = echo.events.find((event) => event.kind === 'close');
  assert.equal(serverClose.code, 1000);
  assert.equal(serverClose.reason, 'bye');
});

test('fragmented message with an interleaved ping is reassembled', async (t) => {
  const echo = await startEchoServer();
  t.after(() => echo.close());
  const ws = await connectRaw(echo.port, '/ws');

  ws.sendFrame(OP.text, 'Hel', { fin: false });
  ws.sendPing('mid');
  ws.sendFrame(OP.continuation, 'lo', { fin: true });

  const pong = await ws.next((frame) => frame.type === 'pong');
  assert.equal(pong.data.toString(), 'mid');
  const message = await ws.next((frame) => frame.type === 'message');
  assert.equal(message.data, 'Hello');
  ws.destroy();
});

test('two frames in one TCP segment are both processed', async (t) => {
  const echo = await startEchoServer();
  t.after(() => echo.close());
  const ws = await connectRaw(echo.port, '/ws');

  ws.sendRaw(
    Buffer.concat([encodeClientFrame(OP.text, 'first'), encodeClientFrame(OP.text, 'second')]),
  );
  assert.equal((await ws.next((frame) => frame.type === 'message' && frame.data === 'first')).data, 'first');
  assert.equal((await ws.next((frame) => frame.type === 'message' && frame.data === 'second')).data, 'second');
  ws.destroy();
});

test('a frame split across TCP writes is reassembled', async (t) => {
  const echo = await startEchoServer();
  t.after(() => echo.close());
  const ws = await connectRaw(echo.port, '/ws');

  const frame = encodeClientFrame(OP.text, 'split-payload');
  ws.sendRaw(frame.subarray(0, 3));
  await delay(20);
  ws.sendRaw(frame.subarray(3));
  const message = await ws.next((frame) => frame.type === 'message');
  assert.equal(message.data, 'split-payload');
  ws.destroy();
});

test('unmasked client frame fails the connection with 1002', async (t) => {
  const echo = await startEchoServer();
  t.after(() => echo.close());
  const ws = await connectRaw(echo.port, '/ws');
  ws.sendFrame(OP.text, 'nope', { mask: false });
  const close = await ws.waitClose();
  assert.equal(close.code, 1002);
});

test('invalid UTF-8 in a text frame fails the connection with 1007', async (t) => {
  const echo = await startEchoServer();
  t.after(() => echo.close());
  const ws = await connectRaw(echo.port, '/ws');
  ws.sendFrame(OP.text, Buffer.from([0xff, 0xfe, 0xfd]));
  const close = await ws.waitClose();
  assert.equal(close.code, 1007);
});

test('a message over the 1 MiB default cap is rejected with 1009', async (t) => {
  const echo = await startEchoServer({ maxPayload: 1024 });
  t.after(() => echo.close());
  const ws = await connectRaw(echo.port, '/ws');
  ws.sendFrame(OP.text, 'a'.repeat(2048));
  const close = await ws.waitClose();
  assert.equal(close.code, 1009);
});

test('fragmented message over the cap is rejected with 1009', async (t) => {
  const echo = await startEchoServer({ maxPayload: 1024 });
  t.after(() => echo.close());
  const ws = await connectRaw(echo.port, '/ws');
  ws.sendFrame(OP.text, 'a'.repeat(700), { fin: false });
  ws.sendFrame(OP.continuation, 'b'.repeat(700), { fin: true });
  const close = await ws.waitClose();
  assert.equal(close.code, 1009);
});

test('handshake without Sec-WebSocket-Key is rejected with 400', async (t) => {
  const echo = await startEchoServer();
  t.after(() => echo.close());
  const response = await rawHttpExchange(
    echo.port,
    'GET /ws HTTP/1.1\r\nHost: localhost\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Version: 13\r\n\r\n',
  );
  assert.match(response.statusLine, /400/);
  assert.match(response.body, /bad_handshake/);
});

test('unsupported WebSocket version is rejected with 426', async (t) => {
  const echo = await startEchoServer();
  t.after(() => echo.close());
  const response = await rawHttpExchange(
    echo.port,
    'GET /ws HTTP/1.1\r\nHost: localhost\r\nUpgrade: websocket\r\nConnection: Upgrade\r\n' +
      'Sec-WebSocket-Key: dGhlIHNhbXBsZSBub25jZQ==\r\nSec-WebSocket-Version: 8\r\n\r\n',
  );
  assert.match(response.statusLine, /426/);
  assert.equal(response.headers['sec-websocket-version'], '13');
});

test('no extension is negotiated even when the client offers permessage-deflate', async (t) => {
  const echo = await startEchoServer();
  t.after(() => echo.close());
  const ws = await connectRaw(echo.port, '/ws', {
    headers: { 'Sec-WebSocket-Extensions': 'permessage-deflate; client_max_window_bits' },
  });
  assert.equal(ws.handshakeHeaders['sec-websocket-extensions'], undefined);
  ws.sendText('plain');
  const message = await ws.next((frame) => frame.type === 'message');
  assert.equal(message.data, 'plain');
  ws.destroy();
});

test('send() reports backpressure instead of buffering unbounded data', () => {
  class FakeSocket extends EventEmitter {
    constructor() {
      super();
      this.writableLength = 0;
      this.written = 0;
    }
    setNoDelay() {}
    setTimeout() {}
    write() {
      this.written += 1;
      return true;
    }
    end() {
      this.emit('close');
    }
    destroy() {
      this.emit('close');
    }
  }

  const socket = new FakeSocket();
  const conn = new WsConnection(socket, { maxBufferedBytes: 1024 });
  assert.equal(conn.bufferedBytes, 0);
  assert.equal(conn.send('ok'), true);
  socket.writableLength = 4096;
  assert.equal(conn.bufferedBytes, 4096);
  assert.equal(conn.send('too much'), false);
  assert.equal(conn.sendJson({ type: 'tick' }), false);
  assert.equal(socket.written, 1);
  conn.terminate();
});
