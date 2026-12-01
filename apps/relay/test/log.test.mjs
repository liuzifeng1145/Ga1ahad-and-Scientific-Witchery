import test from 'node:test';
import assert from 'node:assert/strict';
import { createLogger, formatLine } from '../src/log.mjs';

const AT = new Date('2026-01-02T03:04:05.000Z');

test('log lines are single-line ts level event key=value records', () => {
  assert.equal(
    formatLine('info', 'server.listen', { port: 8787, tls: false, note: 'two words' }, AT),
    '2026-01-02T03:04:05.000Z info server.listen port=8787 tls=false note="two words"',
  );
  assert.equal(formatLine('debug', 'x.y', { skipped: undefined, nil: null }, AT), '2026-01-02T03:04:05.000Z debug x.y');
  assert.equal(formatLine('warn', 'obj', { data: { a: 1 } }, AT), '2026-01-02T03:04:05.000Z warn obj data={"a":1}');
});

test('values cannot inject an extra log line', () => {
  const line = formatLine('error', 'evil', { text: 'first\nsecond' }, AT);
  assert.equal(line.includes('\n'), false);
  assert.match(line, /text="first\\nsecond"/);
});

test('LOG_LEVEL filters lower levels', () => {
  const lines = [];
  const logger = createLogger({
    level: 'warn',
    stream: {
      write(chunk) {
        lines.push(String(chunk));
        return true;
      },
    },
    now: () => AT,
  });
  logger.debug('a', {});
  logger.info('b', {});
  logger.warn('c', {});
  logger.error('d', {});
  assert.equal(lines.length, 2);
  assert.match(lines[0], /^2026-01-02T03:04:05\.000Z warn c\n$/);
  assert.match(lines[1], /^2026-01-02T03:04:05\.000Z error d\n$/);
});

test('an unknown LOG_LEVEL falls back to info', () => {
  const lines = [];
  const logger = createLogger({
    level: 'verbose',
    stream: {
      write(chunk) {
        lines.push(String(chunk));
        return true;
      },
    },
    now: () => AT,
  });
  logger.debug('hidden', {});
  logger.info('shown', {});
  assert.equal(lines.length, 1);
  assert.match(lines[0], /info shown/);
});
