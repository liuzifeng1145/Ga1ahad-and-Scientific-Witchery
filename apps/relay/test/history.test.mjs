import test from 'node:test';
import assert from 'node:assert/strict';
import { HistoryRing, SERIES_KEYS, minStepForWindow } from '../src/history.mjs';

const BASE = 1_699_999_980; // divisible by 5, 10 and 30

/** @param {number} offsetSec @param {Record<string, number|null>} values */
function sampleAt(offsetSec, values) {
  return { ts: BASE + offsetSec, values };
}

/**
 * @param {number} offsetSec
 * @param {{cpu?: number, gpu?: number, mem?: number, memTotal?: number, cpuTemp?: number, gpuTemp?: number, netDown?: number, netUp?: number}} [values]
 */
function tickAt(offsetSec, values = {}) {
  return {
    type: 'tick',
    ts: BASE + offsetSec,
    metrics: {
      cpu: { load: values.cpu ?? null, temp: values.cpuTemp ?? null },
      gpu: { load: values.gpu ?? null, temp: values.gpuTemp ?? null },
      memory: { used: values.mem ?? null, total: values.memTotal ?? null },
      network: { downBps: values.netDown ?? null, upBps: values.netUp ?? null },
    },
  };
}

test('appendTick derives the nine protocol series', () => {
  const ring = new HistoryRing();
  const appended = ring.appendTick(
    tickAt(0, {
      cpu: 12.4,
      gpu: 3,
      mem: 512,
      memTotal: 1024,
      cpuTemp: 57,
      gpuTemp: 45,
      netDown: 100,
      netUp: 20,
    }),
  );
  assert.equal(appended, true);
  assert.equal(ring.size, 1);
  assert.deepEqual(ring.samples[0], {
    t: BASE,
    cpu: 12.4,
    gpu: 3,
    mem: 512,
    memPct: 50,
    temp: 57,
    tempCpu: 57,
    tempGpu: 45,
    netDown: 100,
    netUp: 20,
  });
  assert.deepEqual(
    Object.keys(ring.samples[0]).filter((key) => key !== 't'),
    [...SERIES_KEYS],
  );
});

test('legacy temp is CPU temperature, not the hottest of CPU and GPU', () => {
  const ring = new HistoryRing();
  ring.appendTick(tickAt(0, { cpuTemp: 55, gpuTemp: 71 }));
  assert.equal(ring.samples[0].temp, 55);
  assert.equal(ring.samples[0].tempCpu, 55);
  assert.equal(ring.samples[0].tempGpu, 71);
});

test('GPU temperature is kept on its own when CPU temp is missing', () => {
  const ring = new HistoryRing();
  ring.appendTick(tickAt(0, { gpuTemp: 71 }));
  assert.equal(ring.samples[0].temp, null);
  assert.equal(ring.samples[0].tempCpu, null);
  assert.equal(ring.samples[0].tempGpu, 71);
});

test('memPct is derived from memory used/total and clamped', () => {
  const ring = new HistoryRing();
  ring.appendTick(tickAt(0, { mem: 512, memTotal: 1024 }));
  assert.equal(ring.samples[0].mem, 512, 'raw used bytes stay in mem');
  assert.equal(ring.samples[0].memPct, 50);

  ring.appendTick(tickAt(5, { mem: 2048, memTotal: 1024 }));
  assert.equal(ring.samples[1].memPct, 100, 'clamped to 100');

  ring.appendTick(tickAt(10, { mem: 512 }));
  assert.equal(ring.samples[2].mem, 512);
  assert.equal(ring.samples[2].memPct, null, 'without a memory total there is no percentage');
});

test('ticks inside one 5 s bucket merge without losing earlier series', () => {
  const ring = new HistoryRing();
  ring.appendTick(tickAt(0, { cpu: 10, mem: 100, memTotal: 1000, cpuTemp: 50, gpuTemp: 60 }));
  ring.appendTick(tickAt(2, { cpu: 30, netDown: 500, gpuTemp: 65 }));
  assert.equal(ring.size, 1);
  assert.equal(ring.samples[0].t, BASE);
  assert.equal(ring.samples[0].cpu, 30, 'later value wins');
  assert.equal(ring.samples[0].mem, 100, 'missing series keeps the previous value');
  assert.equal(ring.samples[0].memPct, 10);
  assert.equal(ring.samples[0].temp, 50);
  assert.equal(ring.samples[0].tempCpu, 50, 'CPU temp keeps the earlier value');
  assert.equal(ring.samples[0].tempGpu, 65, 'GPU temp updates independently');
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
    ring.appendTick(
      tickAt(offset, {
        cpu: offset,
        gpu: offset * 2,
        mem: offset * 3,
        memTotal: 1000,
        cpuTemp: 40 + offset,
        gpuTemp: 60 + offset,
      }),
    );
  }

  const answer = ring.query({ seconds: 60, step: 30, nowSec: BASE + 60 });
  assert.equal(answer.step, 30);
  // from/to bound the requested window (Agent parity), not the first/last bucket.
  assert.equal(answer.from, BASE);
  assert.equal(answer.to, BASE + 60);
  assert.equal(answer.series.cpu.length, 2);
  assert.deepEqual(answer.series.cpu, [25, 55]);
  assert.deepEqual(answer.series.gpu, [50, 110]);
  assert.deepEqual(answer.series.mem, [75, 165]);
  assert.deepEqual(answer.series.memPct, [7.5, 16.5]);
  assert.deepEqual(answer.series.temp, [65, 95]);
  assert.deepEqual(answer.series.tempCpu, [65, 95]);
  assert.deepEqual(answer.series.tempGpu, [85, 115]);
  assert.deepEqual(answer.series.netDown, [null, null]);
  assert.deepEqual(Object.keys(answer.series), [...SERIES_KEYS]);
});

test('query clamps a too-small step to the ring resolution', () => {
  const ring = new HistoryRing();
  ring.appendTick(tickAt(0, { cpu: 10 }));
  const answer = ring.query({ seconds: 60, step: 1, nowSec: BASE + 5 });
  assert.equal(answer.step, 5);
});

test('query auto-coarsens 1 h / 6 h / 24 h like the Agent and honours coarser steps', () => {
  const ring = new HistoryRing();
  ring.appendTick(tickAt(0, { cpu: 10 }));
  const nowSec = BASE + 10;

  assert.equal(minStepForWindow(3600), 5);
  assert.equal(minStepForWindow(21_600), 20);
  assert.equal(minStepForWindow(86_400), 60);

  assert.equal(ring.query({ seconds: 3600, step: 5, nowSec }).step, 5);
  assert.equal(ring.query({ seconds: 3600, step: 2, nowSec }).step, 5, 'finer step raised to 5 s');
  assert.equal(ring.query({ seconds: 3600, step: 10, nowSec }).step, 10, 'coarser step kept');
  assert.equal(ring.query({ seconds: 3600, nowSec }).step, 5, 'omitted step defaults to 5 s');

  assert.equal(ring.query({ seconds: 21_600, step: 5, nowSec }).step, 20);
  assert.equal(ring.query({ seconds: 21_600, nowSec }).step, 20);
  assert.equal(ring.query({ seconds: 21_600, step: 30, nowSec }).step, 30);

  assert.equal(ring.query({ seconds: 86_400, step: 5, nowSec }).step, 60);
  assert.equal(ring.query({ seconds: 86_400, nowSec }).step, 60);
  assert.equal(ring.query({ seconds: 86_400, step: 120, nowSec }).step, 120);
  assert.equal(ring.query({ seconds: 86_400, step: 7200, nowSec }).step, 7200);

  assert.equal(
    ring.query({ seconds: 3600, step: 7200, nowSec }).step,
    3600,
    'a step coarser than the window is capped to the window',
  );
});

test('query respects a coarser ring resolution', () => {
  const ring = new HistoryRing({ stepSec: 10 });
  ring.appendTick(tickAt(0, { cpu: 10 }));
  const nowSec = BASE + 10;
  assert.equal(ring.query({ seconds: 3600, step: 5, nowSec }).step, 10);
  assert.equal(ring.query({ seconds: 21_600, step: 5, nowSec }).step, 20);
  assert.equal(ring.query({ seconds: 86_400, step: 5, nowSec }).step, 60);
  assert.equal(ring.query({ seconds: 21_600, step: 25, nowSec }).step, 30);
});

test('query clamps requests longer than the retention window', () => {
  const ring = new HistoryRing();
  const nowSec = BASE + 100_000;
  const answer = ring.query({ seconds: 999_999, step: 60, nowSec });
  assert.equal(answer.step, 60);
  assert.equal(answer.from, Math.floor(nowSec) - 86_400);
  assert.equal(answer.to, Math.floor(nowSec));

  const fallback = ring.query({ seconds: 0, nowSec });
  assert.equal(fallback.step, 5, 'non-positive seconds falls back to the 1 h window');
  assert.equal(fallback.from, Math.floor(nowSec) - 3600);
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
    ring.appendTick(
      tickAt(offset, {
        cpu: offset,
        gpu: offset + 1,
        mem: 100 + offset,
        memTotal: 1000,
        cpuTemp: 50,
        gpuTemp: 60,
        netDown: 1,
        netUp: 2,
      }),
    );
  }
  const raw = JSON.parse(JSON.stringify(ring.serialize()));
  assert.equal(raw.v, 2);
  assert.equal(raw.samples[0].length, 10);
  assert.deepEqual(raw.samples[0].slice(0, 7), [BASE, 0, 1, 100, 50, 1, 2], 'v1 columns keep their positions');
  assert.deepEqual(raw.samples[0].slice(7), [10, 50, 60], 'new columns: memPct, tempCpu, tempGpu');
  const restored = HistoryRing.fromJSON(raw);
  assert.equal(restored.size, ring.size);
  assert.deepEqual(restored.samples, ring.samples);
});

test('fromJSON skips malformed rows and restores legacy v1 rows', () => {
  const restored = HistoryRing.fromJSON({
    v: 1,
    stepSec: 5,
    retentionSec: 86_400,
    samples: [
      [BASE, 1, 2, 3, 4, 5, 6],
      ['nope', 1],
      [null, 1, 2],
      [BASE + 5, 7, null, null, 9, null, null],
      [BASE + 10, 11, 12, 13, 14, 15, 16, 17, 18, 19],
    ],
  });
  assert.equal(restored.size, 3);
  assert.deepEqual(restored.samples[0], {
    t: BASE,
    cpu: 1,
    gpu: 2,
    mem: 3,
    memPct: null,
    temp: 4,
    tempCpu: null,
    tempGpu: null,
    netDown: 5,
    netUp: 6,
  });
  assert.equal(restored.samples[1].cpu, 7);
  assert.equal(restored.samples[1].gpu, null);
  assert.equal(restored.samples[1].tempCpu, null, 'legacy max temp is not relabelled as CPU temp');
  assert.equal(restored.samples[2].memPct, 17);
  assert.equal(restored.samples[2].tempCpu, 18);
  assert.equal(restored.samples[2].tempGpu, 19);

  // Legacy rows stay queryable: the old temp value is kept, the CPU/GPU-only
  // series remain empty until new-format samples arrive.
  const answer = restored.query({ seconds: 300, step: 5, nowSec: BASE + 15 });
  assert.deepEqual(answer.series.temp, [4, 9, 14]);
  assert.deepEqual(answer.series.tempCpu, [null, null, 18]);
  assert.deepEqual(answer.series.tempGpu, [null, null, 19]);
  assert.deepEqual(answer.series.memPct, [null, null, 17]);
});
