import test from 'node:test';
import assert from 'node:assert/strict';
import { HistoryRing, SERIES_KEYS } from '../src/history.mjs';

const BASE = 1_699_999_980; // divisible by 5 and 30

/** @param {number} offsetSec @param {Record<string, number|null>} values */
function sampleAt(offsetSec, values) {
  return { ts: BASE + offsetSec, values };
}

/** @param {Partial<Record<string, number|null>>} [values] */
function tickAt(offsetSec, values = {}) {
  return {
    type: 'tick',
    ts: BASE + offsetSec,
    metrics: {
      cpu: { load: values.cpu ?? null, temp: values.cpuTemp ?? null },
      gpu: { load: values.gpu ?? null, temp: values.gpuTemp ?? null },
      memory: { used: values.mem ?? null },
      network: { downBps: values.netDown ?? null, upBps: values.netUp ?? null },
    },
  };
}

test('appendTick derives the six protocol series', () => {
  const ring = new HistoryRing();
  const appended = ring.appendTick(tickAt(0, { cpu: 12.4, gpu: 3, mem: 1024, cpuTemp: 57, netDown: 100, netUp: 20 }));
  assert.equal(appended, true);
  assert.equal(ring.size, 1);
  assert.deepEqual(ring.samples[0], {
    t: BASE,
    cpu: 12.4,
    gpu: 3,
    mem: 1024,
    temp: 57,
    netDown: 100,
    netUp: 20,
  });
});

test('temp is the hottest of CPU and GPU', () => {
  const ring = new HistoryRing();
  ring.appendTick(tickAt(0, { cpuTemp: 55, gpuTemp: 71 }));
  assert.equal(ring.samples[0].temp, 71);
});

test('ticks inside one 5 s bucket merge without losing earlier series', () => {
  const ring = new HistoryRing();
  ring.appendTick(tickAt(0, { cpu: 10, mem: 100 }));
  ring.appendTick(tickAt(2, { cpu: 30, netDown: 500 }));
  assert.equal(ring.size, 1);
  assert.equal(ring.samples[0].t, BASE);
  assert.equal(ring.samples[0].cpu, 30, 'later value wins');
  assert.equal(ring.samples[0].mem, 100, 'missing series keeps the previous value');
  assert.equal(ring.samples[0].netDown, 500);
});

test('a tick without metrics does not create a sample', () => {
  const ring = new HistoryRing();
  assert.equal(ring.appendTick({ type: 'tick', ts: BASE }), false);
  assert.equal(ring.size, 0);
});

test('out-of-order ticks are dropped', () => {
  const ring = new HistoryRing();
  ring.appendTick(tickAt(10, { cpu: 10 }));
  assert.equal(ring.appendTick(tickAt(0, { cpu: 99 })), false);
  assert.equal(ring.size, 1);
  assert.equal(ring.samples[0].cpu, 10);
});

test('trim keeps only the retention window', () => {
  const ring = new HistoryRing({ retentionSec: 60 });
  for (let offset = 0; offset <= 100; offset += 5) ring.appendTick(tickAt(offset, { cpu: offset }));
  ring.trim(BASE + 100);
  assert.equal(ring.firstTs, BASE + 40);
  assert.equal(ring.lastTs, BASE + 100);
  assert.equal(ring.size, 13);
});

test('query resamples to the requested step with aligned arrays', () => {
  const ring = new HistoryRing();
  for (let offset = 0; offset <= 55; offset += 5) {
    ring.appendTick(tickAt(offset, { cpu: offset, gpu: offset * 2, mem: offset * 3 }));
  }

  const answer = ring.query({ seconds: 60, step: 30, nowSec: BASE + 60 });
  assert.equal(answer.step, 30);
  assert.equal(answer.from, BASE);
  assert.equal(answer.to, BASE + 30);
  assert.equal(answer.series.cpu.length, 2);
  assert.deepEqual(answer.series.cpu, [25, 55]);
  assert.deepEqual(answer.series.gpu, [50, 110]);
  assert.deepEqual(answer.series.mem, [75, 165]);
  assert.deepEqual(Object.keys(answer.series), [...SERIES_KEYS]);
});

test('query clamps a too-small step to the ring resolution', () => {
  const ring = new HistoryRing();
  ring.appendTick(tickAt(0, { cpu: 10 }));
  const answer = ring.query({ seconds: 60, step: 1, nowSec: BASE + 5 });
  assert.equal(answer.step, 5);
});

test('query on an empty ring returns empty series with a time window', () => {
  const ring = new HistoryRing();
  const answer = ring.query({ seconds: 300, step: 5, nowSec: BASE + 1000 });
  assert.equal(answer.from, BASE + 700);
  assert.equal(answer.to, BASE + 1000);
  for (const key of SERIES_KEYS) assert.deepEqual(answer.series[key], []);
});

test('serialize/fromJSON round trips the ring', () => {
  const ring = new HistoryRing();
  for (let offset = 0; offset <= 20; offset += 5) {
    ring.appendTick(tickAt(offset, { cpu: offset, gpu: offset + 1, mem: offset + 2, cpuTemp: 50, netDown: 1, netUp: 2 }));
  }
  const restored = HistoryRing.fromJSON(JSON.parse(JSON.stringify(ring.serialize())));
  assert.equal(restored.size, ring.size);
  assert.deepEqual(restored.samples, ring.samples);
});

test('fromJSON skips malformed rows', () => {
  const restored = HistoryRing.fromJSON({
    v: 1,
    stepSec: 5,
    retentionSec: 86_400,
    samples: [
      [BASE, 1, 2, 3, 4, 5, 6],
      ['nope', 1],
      [null, 1, 2],
      [BASE + 5, 7, null, null, 9, null, null],
    ],
  });
  assert.equal(restored.size, 2);
  assert.equal(restored.samples[1].cpu, 7);
  assert.equal(restored.samples[1].gpu, null);
});
