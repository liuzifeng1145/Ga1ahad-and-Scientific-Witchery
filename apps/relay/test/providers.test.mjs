import { test } from 'node:test';
import assert from 'node:assert/strict';
import http from 'node:http';
import { startRelay } from './lib/relay.mjs';

/**
 * Mock QQ Connect + WeChat Open Platform. Both speak plain OAuth 2.0, so a tiny
 * server is enough to prove the relay side of the flow end to end.
 */
async function startMockIdp() {
  const state = { qqCode: null, wxCode: null, denied: false };
  const server = http.createServer((req, res) => {
    const url = new URL(req.url ?? '/', 'http://mock.invalid');
    const send = (body, type = 'application/json') => {
      res.writeHead(200, { 'content-type': type });
      res.end(typeof body === 'string' ? body : JSON.stringify(body));
    };

    if (url.pathname === '/oauth2.0/token') {
      assert.equal(url.searchParams.get('grant_type'), 'authorization_code');
      assert.equal(url.searchParams.get('client_id'), 'qq-app-id');
      assert.equal(url.searchParams.get('client_secret'), 'qq-app-key');
      if (url.searchParams.get('code') !== 'qq-code') return send({ error: 'invalid_grant' });
      state.qqCode = 'qq-code';
      return send({ access_token: 'qq-access-token', expires_in: 7776000, refresh_token: 'r' });
    }
    if (url.pathname === '/oauth2.0/me') {
      assert.equal(url.searchParams.get('access_token'), 'qq-access-token');
      // QQ keeps the JSONP wrapper even with fmt=json
      return send('callback( {"client_id":"qq-app-id","openid":"QQ-OPENID-1"} );', 'text/javascript');
    }
    if (url.pathname === '/user/get_user_info') {
      assert.equal(url.searchParams.get('oauth_consumer_key'), 'qq-app-id');
      assert.equal(url.searchParams.get('openid'), 'QQ-OPENID-1');
      return send({ ret: 0, msg: '', nickname: 'Mili 听众', figureurl_qq_2: 'https://cdn.example/qq.png' });
    }
    if (url.pathname === '/sns/oauth2/access_token') {
      if (url.searchParams.get('code') !== 'wx-code') return send({ errcode: 40029, errmsg: 'invalid code' });
      assert.equal(url.searchParams.get('secret'), 'wx-secret');
      state.wxCode = 'wx-code';
      return send({ access_token: 'wx-access-token', openid: 'WX-OPENID', unionid: 'WX-UNION', expires_in: 7200 });
    }
    if (url.pathname === '/sns/userinfo') {
      assert.equal(url.searchParams.get('access_token'), 'wx-access-token');
      return send({ openid: 'WX-OPENID', nickname: '微信用户', headimgurl: 'https://cdn.example/wx.png', unionid: 'WX-UNION' });
    }
    if (url.pathname === '/deny') {
      state.denied = true;
      return send({ ok: true });
    }
    res.writeHead(404);
    res.end('nope');
  });

  await new Promise((resolve) => server.listen(0, '127.0.0.1', resolve));
  const port = server.address().port;
  const base = `http://127.0.0.1:${port}`;
  return { base, state, close: () => new Promise((resolve) => server.close(resolve)) };
}

async function relayWithProviders() {
  const idp = await startMockIdp();
  const relay = await startRelay({
    env: {
      AUTH: 'qq,wechat',
      PUBLIC_BASE_URL: 'http://relay.test',
      QQ_APP_ID: 'qq-app-id',
      QQ_APP_KEY: 'qq-app-key',
      QQ_GRAPH_BASE: idp.base,
      WECHAT_APP_ID: 'wx-app-id',
      WECHAT_APP_SECRET: 'wx-secret',
      WECHAT_API_BASE: idp.base,
    },
  });
  return { idp, relay };
}

const post = (url, body) =>
  fetch(url, { method: 'POST', headers: { 'content-type': 'application/json' }, body: JSON.stringify(body) });

test('GET /providers lists only configured providers', async () => {
  const { relay, idp } = await relayWithProviders();
  try {
    const res = await fetch(`${relay.base}/api/v1/providers`);
    assert.equal(res.status, 200);
    const body = await res.json();
    const ids = body.providers.map((p) => p.id).sort();
    assert.deepEqual(ids, ['qq', 'wechat']);
    assert.equal(body.providers.find((p) => p.id === 'qq').kind, 'redirect');
    assert.equal(body.providers.find((p) => p.id === 'qq').ready, true);
  } finally {
    await relay.stop();
    await idp.close();
  }
});

test('QQ sign-in: start -> callback -> session -> token -> /me', async () => {
  const { relay, idp } = await relayWithProviders();
  try {
    const start = await (await post(`${relay.base}/api/v1/auth/start`, { provider: 'qq' })).json();
    assert.match(start.url, /graph\.qq\.com|oauth2\.0\/authorize/);
    assert.match(start.url, /client_id=qq-app-id/);
    assert.match(start.url, /state=[0-9a-f]{48}/);
    assert.match(start.url, /redirect_uri=http%3A%2F%2Frelay\.test%2Fapi%2Fv1%2Fauth%2Fcallback%3Fprovider%3Dqq/);

    const pending = await (await post(`${relay.base}/api/v1/auth/session`, { state: start.state })).json();
    assert.equal(pending.status, 'pending');

    const callback = await fetch(
      `${relay.base}/api/v1/auth/callback?provider=qq&code=qq-code&state=${start.state}`,
    );
    assert.equal(callback.status, 200);
    const html = await callback.text();
    assert.match(html, /登录成功/);
    assert.match(html, /Mili 听众/);

    const session = await (await post(`${relay.base}/api/v1/auth/session`, { state: start.state })).json();
    assert.equal(session.status, 'ok');
    assert.equal(session.account.name, 'Mili 听众');
    assert.equal(session.account.id, 'qq_QQ-OPENID-1');
    assert.ok(session.token);

    const me = await fetch(`${relay.base}/api/v1/me`, { headers: { authorization: `Bearer ${session.token}` } });
    assert.equal(me.status, 200);
    assert.equal((await me.json()).account.id, 'qq_QQ-OPENID-1');

    // the state is single use
    const replay = await post(`${relay.base}/api/v1/auth/session`, { state: start.state });
    assert.equal(replay.status, 400);
  } finally {
    await relay.stop();
    await idp.close();
  }
});

test('WeChat sign-in uses unionid as the account key', async () => {
  const { relay, idp } = await relayWithProviders();
  try {
    const start = await (await post(`${relay.base}/api/v1/auth/start`, { provider: 'wechat' })).json();
    assert.match(start.url, /qrconnect/);
    assert.match(start.url, /scope=snsapi_login/);

    const callback = await fetch(
      `${relay.base}/api/v1/auth/callback?provider=wechat&code=wx-code&state=${start.state}`,
    );
    assert.equal(callback.status, 200);

    const session = await (await post(`${relay.base}/api/v1/auth/session`, { state: start.state })).json();
    assert.equal(session.status, 'ok');
    assert.equal(session.account.id, 'wx_WX-UNION');
    assert.equal(session.account.name, '微信用户');
  } finally {
    await relay.stop();
    await idp.close();
  }
});

test('denied authorization and unknown providers fail cleanly', async () => {
  const { relay, idp } = await relayWithProviders();
  try {
    const start = await (await post(`${relay.base}/api/v1/auth/start`, { provider: 'qq' })).json();
    const denied = await (await post(`${relay.base}/api/v1/auth/session`, { state: start.state })).json();
    assert.equal(denied.status, 'pending');

    const callback = await fetch(
      `${relay.base}/api/v1/auth/callback?provider=qq&error=access_denied&error_description=user%20cancelled&state=${start.state}`,
    );
    assert.equal(callback.status, 400);
    assert.match(await callback.text(), /登录未完成/);

    const session = await (await post(`${relay.base}/api/v1/auth/session`, { state: start.state })).json();
    assert.equal(session.status, 'error');
    assert.match(session.message, /user cancelled/);

    const unknown = await post(`${relay.base}/api/v1/auth/start`, { provider: 'weibo' });
    assert.equal(unknown.status, 400);
    assert.equal((await unknown.json()).error, 'unknown_provider');
  } finally {
    await relay.stop();
    await idp.close();
  }
});
