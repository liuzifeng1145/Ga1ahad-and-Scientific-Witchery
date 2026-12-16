/** Series carried by the relay history ring (same keys/order as the Agent history). */
export const SERIES_KEYS = Object.freeze([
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

/**
 * Minimum sampling step (seconds) for a history window, mirroring the Agent's
 * `BuildHistory`: 1 h → 5 s, 6 h → 20 s, 24 h → 60 s.
 * @param {number} seconds
 * @returns {number}
 */
export function minStepForWindow(seconds) {
  if (seconds <= 3600) return 5;
  if (seconds <= 21_600) return 20;
  return 60;
}

/** @param {unknown} value @returns {number|null} */
function num(value) {
  return typeof value === 'number' && Number.isFinite(value) ? value : null;
}

/**
 * First index whose sample timestamp is >= `ts` (samples are time-ascending).
 * @param {{t: number}[]} samples
 * @param {number} ts
 * @returns {number}
 */
function lowerBound(samples, ts) {
  let low = 0;
  let high = samples.length;
  while (low < high) {
    const mid = (low + high) >>> 1;
    if (samples[mid].t < ts) low = mid + 1;
    else high = mid;
  }
  return low;
}

/**
 * Fixed-resolution rolling history built from live ticks.
 *
 * Samples are bucketed at `stepSec`; a later tick inside the same bucket
 * overwrites only the series it actually carries, so a provider that reports
 * temperatures at 1 Hz and power at 2 Hz produces one merged bucket.
 *
 * `temp` is the legacy key and carries the CPU temperature (matching the Agent
 * history); `tempCpu`/`tempGpu` keep the two readings separate. `mem` stays in
 * raw bytes and `memPct` is the memory occupancy percentage.
 *
 * @typedef {{t: number, cpu: number|null, gpu: number|null, mem: number|null,
 *   memPct: number|null, temp: number|null, tempCpu: number|null, tempGpu: number|null,
 *   netDown: number|null, netUp: number|null}} HistorySample
 */
export class HistoryRing {
  /**
   * @param {{stepSec?: number, retentionSec?: number, series?: readonly string[]}} [options]
   */
  constructor(options = {}) {
    this.stepSec = options.stepSec ?? 5;
    this.retentionSec = options.retentionSec ?? 86_400;
    this.series = options.series ?? SERIES_KEYS;
    /** @type {HistorySample[]} */
    this.samples = [];
  }

  /** @returns {number} sample count */
  get size() {
    return this.samples.length;
  }

  /** @returns {number|null} timestamp of the oldest sample (unix seconds) */
  get firstTs() {
    return this.samples.length > 0 ? this.samples[0].t : null;
  }

  /** @returns {number|null} timestamp of the newest sample (unix seconds) */
  get lastTs() {
    return this.samples.length > 0 ? this.samples[this.samples.length - 1].t : null;
  }

  /**
   * Append one derived sample. Out-of-order and all-null samples are dropped.
   * @param {{ts: number, values: Record<string, number|null>}} sample
   * @returns {boolean} whether the ring changed
   */
  append(sample) {
    const ts = num(sample.ts);
    if (ts === null) return false;
    const values = sample.values ?? {};
    const hasValue = this.series.some((key) => num(values[key]) !== null);
    if (!hasValue) return false;

    const bucket = Math.floor(ts / this.stepSec) * this.stepSec;
    const last = this.samples[this.samples.length - 1];
    if (last && bucket === last.t) {
      for (const key of this.series) {
        const value = num(values[key]);
        if (value !== null) last[key] = value;
      }
    } else if (!last || bucket > last.t) {
      /** @type {HistorySample} */
      const entry = {
        t: bucket,
        cpu: null,
        gpu: null,
        mem: null,
        memPct: null,
        temp: null,
        tempCpu: null,
        tempGpu: null,
        netDown: null,
        netUp: null,
      };
      for (const key of this.series) entry[key] = num(values[key]);
      this.samples.push(entry);
    } else {
      return false;
    }
    this.trim(ts);
    return true;
  }

  /**
   * Derive and append a sample from a protocol `tick` frame.
   * `mem` is the used byte count (PROTOCOL.md §7: byte sizes are bytes),
   * `memPct` = memory.used / memory.total × 100, `temp` is the CPU temperature
   * (legacy key) and `tempCpu` / `tempGpu` stay independent.
   * @param {any} tick
   * @returns {boolean}
   */
  appendTick(tick) {
    if (!tick || typeof tick !== 'object') return false;
    const metrics = tick.metrics ?? {};
    const memUsed = num(metrics.memory?.used);
    const memTotal = num(metrics.memory?.total);
    const cpuTemp = num(metrics.cpu?.temp);
    const values = {
      cpu: num(metrics.cpu?.load),
      gpu: num(metrics.gpu?.load),
      mem: memUsed,
      memPct:
        memUsed !== null && memTotal !== null && memTotal > 0
          ? Math.max(0, Math.min(100, (memUsed * 100) / memTotal))
          : null,
      temp: cpuTemp,
      tempCpu: cpuTemp,
      tempGpu: num(metrics.gpu?.temp),
      netDown: num(metrics.network?.downBps),
      netUp: num(metrics.network?.upBps),
    };
    const ts = num(tick.ts) ?? Date.now() / 1000;
    return this.append({ ts, values });
  }

  /**
   * Drop samples older than `retentionSec` relative to `nowSec`.
   * @param {number} nowSec
   */
  trim(nowSec) {
    const cutoff = nowSec - this.retentionSec;
    const drop = lowerBound(this.samples, cutoff);
    if (drop > 0) this.samples.splice(0, drop);
  }

  /**
   * Resample the ring for a `request{what:"history"}` answer.
   * Each returned bucket holds the last sample seen in that bucket.
   *
   * Windows and steps follow the Agent `BuildHistory` policy: 1 h → 5 s,
   * 6 h → 20 s, 24 h → 60 s minimum; a coarser requested step is honoured and
   * the step is capped to the window. The ring resolution is the hard floor
   * (a 5 s ring never returns finer than 5 s buckets). `from`/`to` bound the
   * requested window, matching the Agent response.
   * @param {{seconds?: number, step?: number, nowSec?: number}} query
   * @returns {{step: number, from: number, to: number, series: Record<string, (number|null)[]>}}
   */
  query(query) {
    const nowSec = query.nowSec ?? Date.now() / 1000;
    const rawSeconds = num(query.seconds);
    // Agent parity: missing / non-positive seconds fall back to the 1 h window;
    // requests longer than the ring retention are clamped to the retention.
    const seconds = Math.min(
      this.retentionSec,
      rawSeconds === null || rawSeconds <= 0 ? 3600 : Math.round(rawSeconds),
    );
    const minStep = minStepForWindow(seconds);
    const requestedRaw = num(query.step);
    const requestedStep = requestedRaw === null || requestedRaw <= 0 ? minStep : Math.round(requestedRaw);
    // Round to the ring resolution; never go below the ring step or the window floor.
    const floorStep = Math.max(this.stepSec, Math.ceil(minStep / this.stepSec) * this.stepSec);
    const rounded = Math.round(requestedStep / this.stepSec) * this.stepSec;
    const step = Math.max(floorStep, Math.min(seconds, rounded));

    const to = Math.floor(nowSec);
    const from = Math.max(to - seconds, Math.floor(nowSec - this.retentionSec));

    /** @type {Map<number, HistorySample>} */
    const buckets = new Map();
    for (let i = lowerBound(this.samples, from); i < this.samples.length; i += 1) {
      const sample = this.samples[i];
      if (sample.t > to) break;
      buckets.set(Math.floor(sample.t / step) * step, sample);
    }

    const keys = [...buckets.keys()].sort((a, b) => a - b);
    /** @type {Record<string, (number|null)[]>} */
    const series = {};
    for (const key of this.series) {
      series[key] = keys.map((bucket) => {
        const value = buckets.get(bucket)[key];
        return value === null || value === undefined ? null : value;
      });
    }

    // Like the Agent, `from`/`to` bound the requested window (buckets are aligned
    // to `step` inside it) rather than the first/last populated bucket.
    return { step, from, to, series };
  }

  /**
   * Compact JSON-safe form persisted under `data/history/<deviceId>.json`.
   * The first seven columns keep the v1 order; the new series are appended as
   * columns 7..9 so older readers and older files stay compatible.
   * @returns {{v: number, stepSec: number, retentionSec: number, samples: number[][]}}
   */
  serialize() {
    return {
      v: 2,
      stepSec: this.stepSec,
      retentionSec: this.retentionSec,
      samples: this.samples.map((sample) => [
        sample.t,
        sample.cpu,
        sample.gpu,
        sample.mem,
        sample.temp,
        sample.netDown,
        sample.netUp,
        sample.memPct ?? null,
        sample.tempCpu ?? null,
        sample.tempGpu ?? null,
      ]),
    };
  }

  /**
   * Restore a persisted ring; malformed rows are skipped rather than throwing.
   * v1 rows (7 columns) are still accepted: their legacy `temp` was max(CPU, GPU),
   * so `tempCpu` / `tempGpu` / `memPct` stay null instead of inventing values.
   * @param {unknown} value
   * @param {{stepSec?: number, retentionSec?: number}} [options]
   * @returns {HistoryRing}
   */
  static fromJSON(value, options = {}) {
    const ring = new HistoryRing({
      stepSec: options.stepSec ?? (Number.isFinite(value?.stepSec) ? value.stepSec : 5),
      retentionSec: options.retentionSec ?? (Number.isFinite(value?.retentionSec) ? value.retentionSec : 86_400),
    });
    const rows = Array.isArray(value?.samples) ? value.samples : [];
    for (const row of rows) {
      if (!Array.isArray(row) || row.length < 1) continue;
      const t = num(row[0]);
      if (t === null) continue;
      /** @type {HistorySample} */
      const sample = {
        t,
        cpu: num(row[1]),
        gpu: num(row[2]),
        mem: num(row[3]),
        memPct: num(row[7]),
        temp: num(row[4]),
        tempCpu: num(row[8]),
        tempGpu: num(row[9]),
        netDown: num(row[5]),
        netUp: num(row[6]),
      };
      ring.samples.push(sample);
    }
    ring.samples.sort((a, b) => a.t - b.t);
    return ring;
  }
}
