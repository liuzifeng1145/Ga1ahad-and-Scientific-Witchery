/**
 * Directory entry point for the test suite.
 *
 * `node --test test/` resolves a directory argument through `index.js`, so this
 * module imports every suite (each registers its own `node:test` cases).
 * Plain `node --test` also discovers the `*.test.mjs` files directly; the guard
 * below avoids running everything twice when this file is loaded that way.
 */
const entry = process.argv[1] ?? '';
const loadedThroughDirectory = !/[\\/]index\.js$/i.test(entry);

if (loadedThroughDirectory) {
  await import('./api.test.mjs');
  await import('./auth.test.mjs');
  await import('./config.test.mjs');
  await import('./history.test.mjs');
  await import('./hub.test.mjs');
  await import('./local.test.mjs');
  await import('./log.test.mjs');
  await import('./providers.test.mjs');
  await import('./store.test.mjs');
  await import('./ws.test.mjs');
}
