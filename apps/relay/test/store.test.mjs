import test from 'node:test';
import assert from 'node:assert/strict';
import { readdir, readFile, writeFile } from 'node:fs/promises';
import path from 'node:path';
import { Store } from '../src/store.mjs';
import { captureLogger, makeDataDir, removeDataDir } from './lib/relay.mjs';

/**
 * @param {(store: Store, dataDir: string) => Promise<void>} fn
 */
async function withStore(fn) {
  const dataDir = await makeDataDir();
  const { logger } = captureLogger('error');
  const store = new Store({ dataDir, log: logger, stateFlushMs: 20 });
  try {
    await store.load();
    await fn(store, dataDir);
  } finally {
    await store.close();
    await removeDataDir(dataDir);
  }
}

test('an empty data dir loads with no accounts or devices', async () => {
  await withStore(async (store, dataDir) => {
    assert.equal(store.accountCount(), 0);
    assert.equal(store.deviceCount(), 0);
    const entries = await readdir(dataDir);
    assert.ok(entries.includes('history'), 'history directory is created on load');
  });
});

test('accounts and devices survive a reload, including the token hash', async () => {
  const dataDir = await makeDataDir();
  const { logger } = captureLogger('error');

  const first = new Store({ dataDir, log: logger });
  await first.load();
  const account = first.upsertAccount({ id: 'ms-oid-1', name: 'Ada', email: 'ada@example.com', provider: 'ms' });
  assert.equal(account.id, 'ms-oid-1');
  first.createDevice({
    deviceId: 'dev_aaa111',
    accountId: 'ms-oid-1',
    name: 'X79 WORKSTATION',
    model: 'custom',
    tokenSha256: 'f'.repeat(64),
  });
  first.touchDevice('dev_aaa111', 1_700_000_000);
  await first.flush();
  assert.deepEqual(first.listDevices('ms-oid-1').map((device) => device.deviceId), ['dev_aaa111']);
  await first.close();

  const second = new Store({ dataDir, log: logger });
  await second.load();
  const reloaded = second.getAccount('ms-oid-1');
  assert.equal(reloaded.name, 'Ada');
  assert.equal(reloaded.email, 'ada@example.com');
  const device = second.getDevice('dev_aaa111');
  assert.equal(device.name, 'X79 WORKSTATION');
  assert.equal(device.tokenSha256, 'f'.repeat(64));
  assert.equal(device.lastSeen, 1_700_000_000);
  assert.equal(second.findDeviceByTokenHash('f'.repeat(64)).deviceId, 'dev_aaa111');
  assert.equal(second.findDeviceByTokenHash('0'.repeat(64)), null);
  await second.close();
  await removeDataDir(dataDir);
});

test('state.json is written atomically and contains no temp files', async () => {
  await withStore(async (store, dataDir) => {
    store.upsertAccount({ id: 'acc-1', name: 'One', email: 'one@example.com', provider: 'demo' });
    await store.flush();
    const entries = await readdir(dataDir);
    assert.deepEqual(entries.filter((entry) => entry.endsWith('.tmp')), []);
    const raw = await readFile(path.join(dataDir, 'state.json'), 'utf8');
    const parsed = JSON.parse(raw);
    assert.equal(parsed.v, 1);
    assert.equal(parsed.accounts['acc-1'].name, 'One');
  });
});

test('a corrupt state file is backed up instead of overwriting accounts', async () => {
  const dataDir = await makeDataDir();
  const { logger } = captureLogger('error');
  await writeFile(path.join(dataDir, 'state.json'), '{ this is not json', 'utf8');
  const store = new Store({ dataDir, log: logger });
  await store.load();
  assert.equal(store.accountCount(), 0);
  const entries = await readdir(dataDir);
  assert.ok(
    entries.some((entry) => entry.startsWith('state.json.corrupt-')),
    `expected a backup file, saw ${entries.join(', ')}`,
  );
  await store.close();
  await removeDataDir(dataDir);
});

test('repeated lastSeen touches do not force a write every tick', async () => {
  await withStore(async (store, dataDir) => {
    store.createDevice({
      deviceId: 'dev_bbb222',
      accountId: 'acc-2',
      name: 'Rig',
      model: '',
      tokenSha256: 'a'.repeat(64),
    });
    store.touchDevice('dev_bbb222', 1_000);
    await store.flush();
    const file = path.join(dataDir, 'state.json');
    const afterFirst = await readFile(file, 'utf8');
    assert.equal(JSON.parse(afterFirst).devices['dev_bbb222'].lastSeen, 1_000);

    store.touchDevice('dev_bbb222', 1_005);
    await store.flush();
    const afterSecond = await readFile(file, 'utf8');
    assert.equal(JSON.parse(afterSecond).devices['dev_bbb222'].lastSeen, 1_000, 'sub-30 s touch is memory only');
    assert.equal(store.getDevice('dev_bbb222').lastSeen, 1_005, 'memory still tracks every tick');

    store.touchDevice('dev_bbb222', 1_040);
    await store.flush();
    const afterThird = await readFile(file, 'utf8');
    assert.equal(JSON.parse(afterThird).devices['dev_bbb222'].lastSeen, 1_040);
  });
});

test('renaming and deleting devices persists', async () => {
  await withStore(async (store) => {
    store.createDevice({
      deviceId: 'dev_ccc333',
      accountId: 'acc-3',
      name: 'Old name',
      model: '',
      tokenSha256: 'b'.repeat(64),
    });
    assert.equal(store.renameDevice('dev_ccc333', 'New name'), true);
    assert.equal(store.renameDevice('dev_ccc333', 'New name'), false);
    await store.flush();
    assert.equal(store.getDevice('dev_ccc333').name, 'New name');
    assert.equal(store.deleteDevice('dev_ccc333'), true);
    assert.equal(store.deleteDevice('dev_ccc333'), false);
    await store.flush();
    assert.equal(store.getDevice('dev_ccc333'), null);
  });
});

test('history rings are written, read and deleted per device', async () => {
  await withStore(async (store, dataDir) => {
    const payload = { v: 1, stepSec: 5, retentionSec: 86_400, samples: [[1_700_000_000, 1, 2, 3, 4, 5, 6]] };
    await store.writeHistory('dev_ddd444', payload);
    assert.deepEqual(await store.readHistory('dev_ddd444'), payload);
    const file = path.join(dataDir, 'history', 'dev_ddd444.json');
    assert.deepEqual(JSON.parse(await readFile(file, 'utf8')), payload);
    await store.deleteHistory('dev_ddd444');
    assert.equal(await store.readHistory('dev_ddd444'), null);
    await store.deleteHistory('dev_ddd444');
  });
});

test('device ids are sanitised before they become file names', async () => {
  await withStore(async (store, dataDir) => {
    const file = store.historyFile('../../evil');
    assert.equal(path.dirname(file), path.join(dataDir, 'history'));
    assert.equal(path.basename(file), '______evil.json');
  });
});
