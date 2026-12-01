/**
 * Structured single-line logger: `<iso-ts> <level> <event> k=v k=v`.
 * Values are never JSON-quoted unless they contain whitespace or quotes, so
 * lines stay greppable while remaining machine-parseable.
 */

const LEVELS = Object.freeze({ debug: 10, info: 20, warn: 30, error: 40 });

/** @typedef {'debug'|'info'|'warn'|'error'} LogLevel */

/**
 * Render one log line.
 * @param {string} level
 * @param {string} event
 * @param {Record<string, unknown>} fields
 * @param {Date} at
 * @returns {string}
 */
export function formatLine(level, event, fields, at) {
  const parts = [at.toISOString(), level, event];
  for (const [key, value] of Object.entries(fields ?? {})) {
    if (value === undefined || value === null) continue;
    parts.push(`${key}=${formatValue(value)}`);
  }
  return parts.join(' ');
}

/**
 * @param {unknown} value
 * @returns {string}
 */
function formatValue(value) {
  if (typeof value === 'number') return Number.isFinite(value) ? String(value) : 'null';
  if (typeof value === 'boolean') return value ? 'true' : 'false';
  if (typeof value === 'string') {
    return /^[A-Za-z0-9_@.:/+-]+$/.test(value) ? value : JSON.stringify(value);
  }
  try {
    return JSON.stringify(value) ?? String(value);
  } catch {
    return String(value);
  }
}

/**
 * Create a logger writing to a stream (stdout by default).
 * @param {{level?: LogLevel|string, stream?: NodeJS.WritableStream, now?: () => Date}} [options]
 */
export function createLogger(options = {}) {
  const stream = options.stream ?? process.stdout;
  const now = options.now ?? (() => new Date());
  const level = String(options.level ?? 'info').toLowerCase();
  const threshold = LEVELS[level] ?? LEVELS.info;

  /** @param {string} lvl @param {string} event @param {Record<string, unknown>} [fields] */
  const write = (lvl, event, fields) => {
    if (LEVELS[lvl] < threshold) return;
    stream.write(`${formatLine(lvl, event, fields, now())}\n`);
  };

  return {
    level,
    /** @param {string} event @param {Record<string, unknown>} [fields] */
    debug: (event, fields) => write('debug', event, fields),
    /** @param {string} event @param {Record<string, unknown>} [fields] */
    info: (event, fields) => write('info', event, fields),
    /** @param {string} event @param {Record<string, unknown>} [fields] */
    warn: (event, fields) => write('warn', event, fields),
    /** @param {string} event @param {Record<string, unknown>} [fields] */
    error: (event, fields) => write('error', event, fields),
  };
}

/** @typedef {ReturnType<typeof createLogger>} Logger */
