/** In-memory sliding-window rate limiter (no runtime dependencies). */
export class RateLimiter {
  /**
   * @param {{limit: number, windowMs: number, maxKeys?: number, now?: () => number}} options
   */
  constructor(options) {
    this.limit = Math.max(1, options.limit);
    this.windowMs = Math.max(1, options.windowMs);
    this.maxKeys = options.maxKeys ?? 10_000;
    this.now = options.now ?? (() => Date.now());
    /** @type {Map<string, number[]>} */
    this.hits = new Map();
  }

  /**
   * Record one hit for `key`.
   * @param {string} key
   * @returns {{ok: true, remaining: number}|{ok: false, retryAfterMs: number}}
   */
  take(key) {
    const nowMs = this.now();
    const cutoff = nowMs - this.windowMs;
    let hits = this.hits.get(key);
    if (!hits) {
      hits = [];
      this.hits.set(key, hits);
    }
    while (hits.length > 0 && hits[0] <= cutoff) hits.shift();
    if (hits.length >= this.limit) {
      const retryAfterMs = Math.max(1, hits[0] + this.windowMs - nowMs);
      return { ok: false, retryAfterMs };
    }
    hits.push(nowMs);
    if (this.hits.size > this.maxKeys) this._prune(cutoff);
    return { ok: true, remaining: this.limit - hits.length };
  }

  /** @param {string} key */
  reset(key) {
    this.hits.delete(key);
  }

  /** @param {number} [cutoff] */
  _prune(cutoff = this.now() - this.windowMs) {
    for (const [key, hits] of this.hits) {
      if (hits.length === 0 || hits[hits.length - 1] <= cutoff) this.hits.delete(key);
    }
  }
}
