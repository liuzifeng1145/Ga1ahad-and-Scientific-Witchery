import test from 'node:test';
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import path from 'node:path';
import {
  api,
  claimDevice,
  loginDemo,
  makeDataDir,
  makeSnapshot,
  makeTick,
  openAgent,
  openViewer,
  removeDataDir,
  startRelay,
} from './lib/relay.mjs';
import { connectRaw } from './lib/ws-client.mjs';

/**
 * Start a relay, log in and claim a device; every resource is torn down when
 * the test finishes.
 * @param {import('node:test').TestContext} t
 * @param {{overrides?: Record<string, any>, name?: string}} [options]
 */
async function setup(t, options = {}) {
  const relay = await startRelay({ overrides: options.overrides ?? {} });
  t.after(() => relay.stop());
  const login = await loginDemo(relay, { name: options.name ?? 'Hub Owner' });
  const claimed = await claimDevice(relay, login.token, { name: 'X79 WORKSTATION' });
  return {
    relay,
    login,
    token: login.token,
    accountId: login.account.id,
    deviceId: claimed.deviceId,
    deviceToken: claimed.deviceToken,
  };
}

/**
 * Round-trip an app-level ping so every frame sent before it is processed.
 * @param {{ws: any}} peer
 */
async function flush(peer) {
  peer.ws.sendJson({ type: 'ping', ts: 1 });
  await peer.ws.nextJson((message) => message.type === 'pong');
}

/** @param {any} ws @param {string} type @param {number} [timeoutMs] */
function nextOfType(ws, type, timeoutMs = 3000) {
  return ws.nextJson((message) => message.type === type, timeoutMs);
}

test('an agent receives a relay hello after authenticating', async (t) => {
  const env = await setup(t);
  const agent = await openAgent(env.relay, { token: env.deviceToken, deviceId: env.deviceId });

  assert.equal(agent.hello.type, 'hello');
  assert.equal(agent.hello.v, 1);
  assert.equal(agent.hello.mode, 'relay');
  assert.equal(agent.hello.auth, 'account');
  assert.deepEqual(agent.hello.device, { id: env.deviceId, name: 'X79 WORKSTATION' });
  assert.equal(agent.hello.agentVersion, '1.0.0');
  assert.equal(agent.hello.platform, 'windows');
  assert.deepEqual(agent.hello.retention, { liveSec: 300, historySec: 86_400, historyStepSec: 5 });
  for (const capability of ['tick', 'history', 'processes', 'sensors', 'commands']) {
    assert.ok(agent.hello.capabilities.includes(capability), `missing capability ${capability}`);
  }
  agent.ws.destroy();
});

test('a missing or wrong token is rejected with unauthorized + close 1008', async (t) => {
  const env = await setup(t);

  const badToken = await connectRaw(env.relay.port, '/ws?role=agent');
  badToken.sendJson({ type: 'auth', role: 'agent', token: 'not-a-device-token', deviceId: env.deviceId });
  const error = await nextOfType(badToken, 'error');
  assert.equal(error.code, 'unauthorized');
  assert.equal((await badToken.waitClose()).code, 1008);

  const noAuthFrame = await connectRaw(env.relay.port, '/ws?role=agent');
  noAuthFrame.sendJson({ type: 'ping', ts: 1 });
  const authRequired = await nextOfType(noAuthFrame, 'error');
  assert.equal(authRequired.code, 'unauthorized');
  assert.equal((await noAuthFrame.waitClose()).code, 1008);

  const mismatch = await connectRaw(env.relay.port, '/ws?role=agent');
  mismatch.sendJson({ type: 'auth', role: 'agent', token: env.deviceToken, deviceId: 'dev_other' });
  assert.equal((await nextOfType(mismatch, 'error')).code, 'unauthorized');
  assert.equal((await mismatch.waitClose()).code, 1008);
});

test('a viewer gets hello, the cached snapshot, the cached tick, then live ticks', async (t) => {
  const env = await setup(t);
  const agent = await openAgent(env.relay, { token: env.deviceToken, deviceId: env.deviceId });
  const snapshot = { ...makeSnapshot({ deviceId: env.deviceId }), device: { id: env.deviceId, name: 'X79 WORKSTATION' } };
  const firstTick = makeTick({ seq: 1, cpu: 11 });
  agent.ws.sendJson(snapshot);
  agent.ws.sendJson(firstTick);
  await flush(agent);

  const viewer = await openViewer(env.relay, { token: env.token, deviceId: env.deviceId });
  assert.equal(viewer.hello.mode, 'relay');
  assert.equal(viewer.hello.auth, 'account');
  assert.deepEqual(viewer.hello.device, { id: env.deviceId, name: 'X79 WORKSTATION' });

  const cachedSnapshot = await nextOfType(viewer.ws, 'snapshot');
  assert.deepEqual(cachedSnapshot, snapshot);
  const cachedTick = await nextOfType(viewer.ws, 'tick');
  assert.deepEqual(cachedTick, firstTick);

  agent.ws.sendJson(makeTick({ seq: 2, cpu: 21 }));
  const liveTick = await nextOfType(viewer.ws, 'tick');
  assert.equal(liveTick.seq, 2);
  assert.equal(liveTick.metrics.cpu.load, 21);

  const devices = await api(env.relay, 'GET', '/devices', { token: env.token });
  assert.equal(devices.body[0].online, true);
  assert.ok(devices.body[0].lastSeen > 0);
  assert.equal(devices.body[0].latestTick.seq, 2);

  const cached = await api(env.relay, 'GET', `/devices/${env.deviceId}`, { token: env.token });
  assert.equal(cached.body.snapshot.device.id, env.deviceId);
  assert.equal(cached.body.tick.seq, 2);
});

test('live ticks are throttled to subscribe.intervalMs and coalesced', async (t) => {
  const env = await setup(t);
  const agent = await openAgent(env.relay, { token: env.deviceToken, deviceId: env.deviceId });
  const viewer = await openViewer(env.relay, { token: env.token, deviceId: env.deviceId });
  viewer.ws.sendJson({ type: 'subscribe', topics: ['tick'], intervalMs: 200 });
  await flush(agent);

  agent.ws.sendJson(makeTick({ seq: 10, cpu: 10 }));
  const first = await nextOfType(viewer.ws, 'tick');
  assert.equal(first.seq, 10);

  for (let seq = 11; seq <= 15; seq += 1) agent.ws.sendJson(makeTick({ seq, cpu: seq }));
  await flush(agent);

  const coalesced = await nextOfType(viewer.ws, 'tick');
  assert.equal(coalesced.seq, 15, 'only the newest pending tick is delivered');
  const idle = await viewer.ws.idle(150, (frame) => frame.type === 'message' && frame.json?.type === 'tick');
  assert.equal(idle, true, 'no tick backlog is retained');
  const tickSeqs = viewer.ws.history
    .filter((frame) => frame.json?.type === 'tick')
    .map((frame) => frame.json.seq);
  assert.deepEqual(tickSeqs, [10, 15]);
});

test('history is answered from the relay ring without disturbing the agent', async (t) => {
  const env = await setup(t);
  const agent = await openAgent(env.relay, { token: env.deviceToken, deviceId: env.deviceId });
  const viewer = await openViewer(env.relay, { token: env.token, deviceId: env.deviceId });

  const nowSec = Date.now() / 1000;
  agent.ws.sendJson(makeTick({ seq: 1, ts: nowSec - 90, cpu: 10, gpu: 1, mem: 1000, memTotal: 100000, temp: 40, gpuTemp: 30, down: 100, up: 10 }));
  agent.ws.sendJson(makeTick({ seq: 2, ts: nowSec - 60, cpu: 20, gpu: 2, mem: 2000, memTotal: 100000, temp: 41, gpuTemp: 80, down: 200, up: 20 }));
  agent.ws.sendJson(makeTick({ seq: 3, ts: nowSec - 30, cpu: 30, gpu: 3, mem: 3000, memTotal: 100000, temp: 42, gpuTemp: 30, down: 300, up: 30 }));
  agent.ws.sendJson(makeTick({ seq: 4, ts: nowSec, cpu: 40, gpu: 4, mem: 4000, memTotal: 100000, temp: 43, gpuTemp: 40, down: 400, up: 40 }));
  await flush(agent);

  viewer.ws.sendJson({ type: 'request', id: 'h1', what: 'history', seconds: 300, step: 5 });
  const history = await nextOfType(viewer.ws, 'history');
  assert.equal(history.reply, 'h1');
  assert.equal(history.step, 5);
  assert.equal(typeof history.from, 'number');
  assert.equal(typeof history.to, 'number');
  assert.equal(history.to - history.from, 300, 'from/to span the requested 5 min window');
  assert.equal(history.series.cpu.length, 4);
  assert.deepEqual(history.series.cpu, [10, 20, 30, 40]);
  assert.deepEqual(history.series.mem, [1000, 2000, 3000, 4000]);
  assert.deepEqual(history.series.memPct, [1, 2, 3, 4]);
  // Tick 2 runs the GPU hotter (80 °C) than the CPU (41 °C): the legacy temp key
  // must stay CPU temperature, with tempGpu tracked separately.
  assert.deepEqual(history.series.temp, [40, 41, 42, 43]);
  assert.deepEqual(history.series.tempCpu, [40, 41, 42, 43]);
  assert.deepEqual(history.series.tempGpu, [30, 80, 30, 40]);
  assert.deepEqual(history.series.netDown, [100, 200, 300, 400]);
  assert.deepEqual(Object.keys(history.series), [
    'cpu',
    'gpu',
    'mem',
    'memPct',
    'temp',
    'tempCpu',
    'tempGpu',
    'netDown',
    'netUp',
  ]);

  // Windows/steps follow the Agent: 1 h -> 5 s, 6 h -> 20 s, 24 h -> 60 s; coarser steps kept.
  viewer.ws.sendJson({ type: 'request', id: 'h6', what: 'history', seconds: 21_600 });
  const sixHours = await nextOfType(viewer.ws, 'history');
  assert.equal(sixHours.reply, 'h6');
  assert.equal(sixHours.step, 20, '6 h window auto-coarsens to 20 s');
  assert.equal(sixHours.to - sixHours.from, 21_600, 'from/to span the requested 6 h window');

  viewer.ws.sendJson({ type: 'request', id: 'h24', what: 'history', seconds: 86_400, step: 5 });
  const day = await nextOfType(viewer.ws, 'history');
  assert.equal(day.step, 60, '24 h window auto-coarsens to 60 s');
  assert.equal(day.to - day.from, 86_400, 'from/to span the requested 24 h window');
  assert.ok(day.series.tempGpu.length > 0);
  assert.equal('externalDevices' in day.series, false, 'hotplug state is not historical');

  viewer.ws.sendJson({ type: 'request', id: 'h24w', what: 'history', seconds: 86_400, step: 120 });
  const dayWide = await nextOfType(viewer.ws, 'history');
  assert.equal(dayWide.step, 120, 'coarser requested step is honoured');
  assert.equal(dayWide.to - dayWide.from, 86_400);

  const forwarded = await agent.ws.idle(150, (frame) => frame.type === 'message' && frame.json?.type === 'request');
  assert.equal(forwarded, true, 'history never reaches the agent');

  viewer.ws.sendJson({ type: 'request', id: 'h2', what: 'history', seconds: 'soon' });
  const badRequest = await nextOfType(viewer.ws, 'error');
  assert.equal(badRequest.code, 'bad_request');
  assert.equal(badRequest.reply, 'h2');

  viewer.ws.sendJson({ type: 'request', id: 'h3', what: 'history', seconds: 300, step: 'soon' });
  const badStep = await nextOfType(viewer.ws, 'error');
  assert.equal(badStep.code, 'bad_request');
  assert.equal(badStep.reply, 'h3');
});

test('tick forwarding keeps metrics.externalDevices and history leaves it out', async (t) => {
  const env = await setup(t);
  const agent = await openAgent(env.relay, { token: env.deviceToken, deviceId: env.deviceId });
  const viewer = await openViewer(env.relay, { token: env.token, deviceId: env.deviceId });
  const externalDevices = [
    { kind: 'gamepad', name: 'Xbox Wireless Controller', detail: 'Bluetooth LE', id: 'gamepad:bt:D5D721CE4F60' },
    { kind: 'storage', name: 'SanDisk', detail: 'D: · 64 GB', id: 'storage:D:' },
  ];
  const tick = makeTick({ seq: 7, cpu: 21 });
  tick.metrics.externalDevices = externalDevices;

  agent.ws.sendJson(tick);
  const live = await nextOfType(viewer.ws, 'tick');
  assert.equal(live.seq, 7);
  assert.deepEqual(live.metrics.externalDevices, externalDevices);
  assert.deepEqual(live.metrics, tick.metrics, 'the relay forwards tick metrics untouched');

  const devices = await api(env.relay, 'GET', '/devices', { token: env.token });
  assert.deepEqual(devices.body[0].latestTick.metrics.externalDevices, externalDevices);
  const one = await api(env.relay, 'GET', `/devices/${env.deviceId}`, { token: env.token });
  assert.deepEqual(one.body.tick.metrics.externalDevices, externalDevices);

  viewer.ws.sendJson({ type: 'request', id: 'h-now', what: 'history', seconds: 300, step: 5 });
  const history = await nextOfType(viewer.ws, 'history');
  assert.equal(history.series.externalDevices, undefined, 'the hotplug list is current state only');
});

test('requests and commands are forwarded to the agent and replies routed back', async (t) => {
  const env = await setup(t);
  const agent = await openAgent(env.relay, { token: env.deviceToken, deviceId: env.deviceId });
  const viewer = await openViewer(env.relay, { token: env.token, deviceId: env.deviceId });

  viewer.ws.sendJson({ type: 'request', id: 'r1', what: 'processes' });
  const forwarded = await nextOfType(agent.ws, 'request');
  assert.deepEqual(forwarded, { type: 'request', id: 'r1', what: 'processes' });
  agent.ws.sendJson({ type: 'ack', reply: 'r1' });
  const ack = await nextOfType(viewer.ws, 'ack');
  assert.equal(ack.reply, 'r1');

  viewer.ws.sendJson({ type: 'command', id: 'c1', action: 'rename', value: 'Studio' });
  const command = await nextOfType(agent.ws, 'command');
  assert.equal(command.id, 'c1');
  assert.equal(command.action, 'rename');
  assert.equal(command.value, 'Studio');
  agent.ws.sendJson({ type: 'ack', reply: 'c1' });
  assert.equal((await nextOfType(viewer.ws, 'ack')).reply, 'c1');

  viewer.ws.sendJson({ type: 'request', id: 'r2', what: 'snapshot' });
  assert.equal((await nextOfType(agent.ws, 'request')).id, 'r2');
  const snapshot = makeSnapshot({ deviceId: env.deviceId });
  agent.ws.sendJson({ ...snapshot, reply: 'r2' });
  const routed = await nextOfType(viewer.ws, 'snapshot');
  assert.equal(routed.reply, 'r2');
  assert.equal(routed.device.id, env.deviceId);

  await flush(agent);
  const lateViewer = await openViewer(env.relay, { token: env.token, deviceId: env.deviceId });
  const replayed = await nextOfType(lateViewer.ws, 'snapshot');
  assert.equal(replayed.reply, undefined, 'the cache never keeps a request reply id');
  assert.equal(replayed.device.id, env.deviceId);
});

test('a request without an agent reply fails with error{code:"timeout"}', async (t) => {
  const env = await setup(t, { overrides: { pendingTimeoutMs: 200 } });
  const agent = await openAgent(env.relay, { token: env.deviceToken, deviceId: env.deviceId });
  const viewer = await openViewer(env.relay, { token: env.token, deviceId: env.deviceId });

  viewer.ws.sendJson({ type: 'request', id: 'r9', what: 'processes' });
  assert.equal((await nextOfType(agent.ws, 'request')).id, 'r9');
  const timeout = await nextOfType(viewer.ws, 'error', 2000);
  assert.equal(timeout.code, 'timeout');
  assert.equal(timeout.reply, 'r9');
});

test('a second agent replaces the first with error{code:"replaced"} and close 4001', async (t) => {
  const env = await setup(t);
  const first = await openAgent(env.relay, { token: env.deviceToken, deviceId: env.deviceId });
  const viewer = await openViewer(env.relay, { token: env.token, deviceId: env.deviceId });

  const second = await openAgent(env.relay, { token: env.deviceToken, deviceId: env.deviceId });
  const replaced = await nextOfType(first.ws, 'error');
  assert.equal(replaced.code, 'replaced');
  assert.equal((await first.ws.waitClose()).code, 4001);

  second.ws.sendJson(makeTick({ seq: 7, cpu: 77 }));
  const live = await nextOfType(viewer.ws, 'tick');
  assert.equal(live.seq, 7);

  const devices = await api(env.relay, 'GET', '/devices', { token: env.token });
  assert.equal(devices.body[0].online, true);
});

test('alerts broadcast to account viewers and replay the last 100 (ring cap honoured)', async (t) => {
  const env = await setup(t, { overrides: { alertRing: 3 } });
  const agent = await openAgent(env.relay, { token: env.deviceToken, deviceId: env.deviceId });
  const viewer = await openViewer(env.relay, { token: env.token, deviceId: env.deviceId });

  for (let level = 1; level <= 5; level += 1) {
    agent.ws.sendJson({ type: 'alert', level: 'warn', key: 'cpu.temp', title: `Alert ${level}`, body: `${level}` });
  }
  const live = await nextOfType(viewer.ws, 'alert');
  assert.equal(live.title, 'Alert 1');

  await flush(agent);
  const late = await openViewer(env.relay, { token: env.token, deviceId: env.deviceId });
  const replayed = [];
  for (let i = 0; i < 3; i += 1) replayed.push(await nextOfType(late.ws, 'alert'));
  assert.deepEqual(
    replayed.map((alert) => alert.title),
    ['Alert 3', 'Alert 4', 'Alert 5'],
  );
  const noMore = await late.ws.idle(100, (frame) => frame.type === 'message' && frame.json?.type === 'alert');
  assert.equal(noMore, true);
});

test('a viewer cannot watch another account\'s device', async (t) => {
  const env = await setup(t);
  const stranger = await loginDemo(env.relay, { name: 'Stranger' });
  const strangerDevice = await claimDevice(env.relay, stranger.token, { name: 'Other Rig' });

  const hijack = await connectRaw(env.relay.port, '/ws?role=viewer');
  hijack.sendJson({ type: 'auth', role: 'viewer', token: env.token, deviceId: strangerDevice.deviceId });
  assert.equal((await nextOfType(hijack, 'error')).code, 'unauthorized');
  assert.equal((await hijack.waitClose()).code, 1008);

  const badJwt = await connectRaw(env.relay.port, '/ws?role=viewer');
  badJwt.sendJson({ type: 'auth', role: 'viewer', token: 'not-a-jwt', deviceId: env.deviceId });
  assert.equal((await nextOfType(badJwt, 'error')).code, 'unauthorized');
  assert.equal((await badJwt.waitClose()).code, 1008);

  const viewer = await openViewer(env.relay, {
    token: env.token,
    query: `&deviceId=${encodeURIComponent(env.deviceId)}`,
  });
  assert.equal(viewer.hello.device.id, env.deviceId);
});

test('the per-connection frame budget closes abusive sockets', async (t) => {
  const env = await setup(t, { overrides: { frameLimitPerMin: 4 } });
  const viewer = await openViewer(env.relay, { token: env.token, deviceId: env.deviceId });

  viewer.ws.sendJson({ type: 'subscribe', topics: ['tick'], intervalMs: 500 });
  for (let i = 0; i < 4; i += 1) viewer.ws.sendJson({ type: 'ping', ts: i });
  const limited = await nextOfType(viewer.ws, 'error', 2000);
  assert.equal(limited.code, 'rate_limited');
  assert.equal((await viewer.ws.waitClose()).code, 1008);
});

test('a silent peer is dropped by the heartbeat', async (t) => {
  const env = await setup(t, { overrides: { heartbeatMs: 40, deadMs: 120 } });
  const viewer = await openViewer(env.relay, {
    token: env.token,
    deviceId: env.deviceId,
    respondToPings: false,
  });
  assert.equal(viewer.hello.type, 'hello');
  await viewer.ws.next((frame) => frame.type === 'socket_close', 3000);
  const devices = await api(env.relay, 'GET', '/devices', { token: env.token });
  assert.equal(devices.body[0].online, false);
});

test('unbinding a device disconnects its agent and viewers', async (t) => {
  const env = await setup(t);
  const agent = await openAgent(env.relay, { token: env.deviceToken, deviceId: env.deviceId });
  const viewer = await openViewer(env.relay, { token: env.token, deviceId: env.deviceId });

  const removed = await api(env.relay, 'DELETE', `/devices/${env.deviceId}`, { token: env.token });
  assert.equal(removed.status, 200);

  const agentError = await nextOfType(agent.ws, 'error');
  assert.equal(agentError.code, 'unauthorized');
  assert.equal((await agent.ws.waitClose()).code, 1008);
  const viewerError = await nextOfType(viewer.ws, 'error');
  assert.equal(viewerError.code, 'unauthorized');
  assert.equal((await viewer.ws.waitClose()).code, 1008);

  const gone = await api(env.relay, 'GET', `/devices/${env.deviceId}`, { token: env.token });
  assert.equal(gone.status, 404);
});

test('app-level ping/pong and unknown message types behave per protocol', async (t) => {
  const env = await setup(t);
  const viewer = await openViewer(env.relay, { token: env.token, deviceId: env.deviceId });

  viewer.ws.sendJson({ type: 'ping', ts: 42.5 });
  const pong = await nextOfType(viewer.ws, 'pong');
  assert.equal(pong.ts, 42.5);
  assert.equal(typeof pong.serverTs, 'number');
  assert.ok(pong.serverTs > 1_600_000_000);

  viewer.ws.sendJson({ type: 'warp', speed: 9 });
  const unsupported = await nextOfType(viewer.ws, 'error');
  assert.equal(unsupported.code, 'unsupported');

  viewer.ws.sendJson({ type: 'subscribe', intervalMs: 'fast' });
  const badInterval = await nextOfType(viewer.ws, 'error');
  assert.equal(badInterval.code, 'bad_request');
});

test('history rings are flushed on shutdown and restored on restart', async (t) => {
  const dataDir = await makeDataDir();
  const first = await startRelay({ dataDir });
  /** @type {Awaited<ReturnType<typeof startRelay>>|null} */
  let second = null;
  t.after(async () => {
    await first.stop().catch(() => {});
    if (second) await second.stop().catch(() => {});
    await removeDataDir(dataDir);
  });

  const login = await loginDemo(first, { name: 'History Owner' });
  const claimed = await claimDevice(first, login.token, { name: 'X79 WORKSTATION' });
  const agent = await openAgent(first, { token: claimed.deviceToken, deviceId: claimed.deviceId });
  const nowSec = Date.now() / 1000;
  agent.ws.sendJson(makeTick({ seq: 1, ts: nowSec - 60, cpu: 11, gpuTemp: 71 }));
  agent.ws.sendJson(makeTick({ seq: 2, ts: nowSec - 30, cpu: 22, gpuTemp: 71 }));
  await flush(agent);

  const historyFile = path.join(dataDir, 'history', `${claimed.deviceId}.json`);
  const beforeShutdown = await readFile(historyFile, 'utf8').catch(() => null);
  assert.equal(beforeShutdown, null, 'nothing is written before the 60 s debounce or shutdown');

  await first.stop({ keepData: true });
  const persisted = JSON.parse(await readFile(historyFile, 'utf8'));
  assert.equal(persisted.v, 2);
  assert.equal(persisted.stepSec, 5);
  assert.equal(persisted.samples.length, 2);
  assert.equal(persisted.samples[0].length, 10, 'v2 rows carry memPct/tempCpu/tempGpu after the v1 columns');

  second = await startRelay({ dataDir });
  const viewer = await openViewer(second, { token: login.token, deviceId: claimed.deviceId });
  viewer.ws.sendJson({ type: 'request', id: 'h1', what: 'history', seconds: 300, step: 5 });
  const history = await nextOfType(viewer.ws, 'history');
  assert.deepEqual(history.series.cpu, [11, 22]);
  // CPU temp is 57 °C, GPU temp is 71 °C: the legacy key stays CPU-only across a restart.
  assert.deepEqual(history.series.temp, [57, 57]);
  assert.deepEqual(history.series.tempCpu, [57, 57]);
  assert.deepEqual(history.series.tempGpu, [71, 71]);
  assert.ok(
    history.series.memPct.every((value) => typeof value === 'number' && value > 0 && value < 100),
    'memPct survives the round trip as a percentage',
  );
});

test('graceful shutdown sends close 1001 to peers', async (t) => {
  const env = await setup(t);
  const agent = await openAgent(env.relay, { token: env.deviceToken, deviceId: env.deviceId });
  const closing = agent.ws.waitClose(3000);
  await env.relay.stop();
  const close = await closing;
  assert.equal(close.code, 1001);
});
