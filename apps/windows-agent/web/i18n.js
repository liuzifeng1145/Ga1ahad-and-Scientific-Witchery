/**
 * Excαlibur web console i18n.
 *
 * Strategy: translate after render. The console builds its HTML with template strings, so
 * instead of refactoring every one of them we walk the DOM (and re-walk on mutations) and
 * swap exact-match Chinese labels for the selected language. Interpolated values such as
 * "21 小时 12 分钟" are handled by a few regex rules.
 *
 * The chosen language is stored in localStorage and mirrored into the agent config through
 * /api/settings so the phone and the PC stay on the same wording.
 */
(() => {
  'use strict';

  const LANGS = [
    { tag: 'zh-CN', label: '简体中文' },
    { tag: 'zh-TW', label: '繁體中文（台灣）' },
    { tag: 'zh-HK', label: '繁體中文（香港）' },
    { tag: 'en', label: 'English' },
    { tag: 'ja', label: '日本語' },
  ];

  const DICT = {
    en: {
      概览: 'Overview', 传感器: 'Sensors', 进程: 'Processes', 历史: 'History', 设置: 'Settings',
      数据源: 'Data sources', 设备: 'Device', 关于: 'About', 版本: 'Version', 协议: 'Protocol',
      主题: 'Theme', 深色: 'Dark', 浅色: 'Light', 跟随系统: 'System',
      温度单位: 'Temperature unit', 告警阈值: 'Alert thresholds', 采样间隔: 'Sample interval',
      采样与启动: 'Sampling & startup', 开机自动启动: 'Start with Windows',
      精确值: 'Exact value', 应用: 'Apply', 保存: 'Save', 取消: 'Cancel', 确认: 'Confirm',
      刷新: 'Refresh', 复制: 'Copy', 重命名: 'Rename', 编辑: 'Edit', 删除: 'Delete',
      配对码: 'Pairing code', 生成配对码: 'New code', 远程访问: 'Remote access',
      设备ID: 'Device ID', 访问密码: 'Password', 中继地址: 'Relay address',
      保存中继地址: 'Save relay address', 修改中继地址: 'Change relay address',
      设置中继地址: 'Set relay address', 创建本地账户: 'Create local account',
      登录本地账户: 'Sign in', 创建并登录: 'Create & sign in', 断开绑定: 'Unlink',
      云端中继账号: 'Cloud relay · Account', 或使用第三方账号: 'Or use a third-party account',
      最近游戏: 'Recent games', 游戏帧率: 'Game FPS', 功耗: 'Power', 网络: 'Network',
      风扇: 'Fans', 存储: 'Storage', 内存: 'Memory', 下行: 'Down', 上行: 'Up', 累计: 'Total',
      实时: 'Live', 未运行: 'Not running', 在线: 'Online', 未连接: 'Offline',
      连接中: 'Connecting', 等待授权: 'Waiting for approval', 异常: 'Error',
      当前数据来自: 'Data source', 设备名称: 'Device name', 语言: 'Language',
      排错: 'Troubleshooting', 加载中: 'Loading', 没有数据: 'No data',
    },
    'zh-TW': {
      概览: '概覽', 传感器: '感測器', 进程: '處理程序', 历史: '歷史', 设置: '設定',
      数据源: '資料來源', 设备: '裝置', 关于: '關於', 版本: '版本', 协议: '協定',
      主题: '主題', 深色: '深色', 浅色: '淺色', 跟随系统: '跟隨系統',
      温度单位: '溫度單位', 告警阈值: '警示閾值', 采样间隔: '取樣間隔',
      采样与启动: '取樣與啟動', 开机自动启动: '開機時自動啟動',
      精确值: '精確值', 应用: '套用', 保存: '儲存', 取消: '取消', 确认: '確認',
      刷新: '重新整理', 复制: '複製', 重命名: '重新命名', 编辑: '編輯', 删除: '刪除',
      配对码: '配對碼', 生成配对码: '產生配對碼', 远程访问: '遠端存取',
      设备ID: '裝置 ID', 访问密码: '存取密碼', 中继地址: '中繼位址',
      保存中继地址: '儲存中繼位址', 修改中继地址: '修改中繼位址',
      设置中继地址: '設定中繼位址', 创建本地账户: '建立本機帳戶',
      登录本地账户: '登入本機帳戶', 创建并登录: '建立並登入', 断开绑定: '中斷綁定',
      云端中继账号: '雲端中繼 · 帳戶', 最近游戏: '最近遊戲', 游戏帧率: '遊戲 FPS',
      功耗: '功耗', 网络: '網路', 风扇: '風扇', 存储: '儲存', 内存: '記憶體',
      下行: '下載', 上行: '上傳', 累计: '累計', 实时: '即時', 未运行: '未執行',
      在线: '線上', 未连接: '未連線', 连接中: '連線中', 等待授权: '等待授權', 异常: '異常',
      当前数据来自: '目前資料來源', 设备名称: '裝置名稱', 语言: '語言',
    },
    'zh-HK': {
      概览: '概覽', 传感器: '感測器', 进程: '處理程序', 历史: '歷史', 设置: '設定',
      数据源: '資料來源', 设备: '裝置', 关于: '關於', 版本: '版本', 协议: '協定',
      主题: '主題', 深色: '深色', 浅色: '淺色', 跟随系统: '跟隨系統',
      温度单位: '溫度單位', 告警阈值: '警示閾值', 采样间隔: '取樣間隔',
      采样与启动: '取樣與啟動', 开机自动启动: '開機時自動啟動',
      精确值: '精確值', 应用: '套用', 保存: '儲存', 取消: '取消', 确认: '確認',
      刷新: '重新整理', 复制: '複製', 重命名: '重新命名', 编辑: '編輯', 删除: '刪除',
      配对码: '配對碼', 生成配对码: '產生配對碼', 远程访问: '遠端存取',
      设备ID: '裝置 ID', 访问密码: '存取密碼', 中继地址: '中繼位址',
      保存中继地址: '儲存中繼位址', 修改中继地址: '修改中繼位址',
      设置中继地址: '設定中繼位址', 创建本地账户: '建立本機帳戶',
      登录本地账户: '登入本機帳戶', 创建并登录: '建立並登入', 断开绑定: '中斷綁定',
      云端中继账号: '雲端中繼 · 帳戶', 最近游戏: '最近遊戲', 游戏帧率: '遊戲 FPS',
      功耗: '功耗', 网络: '網絡', 风扇: '風扇', 存储: '儲存', 内存: '記憶體',
      下行: '下載', 上行: '上傳', 累计: '累計', 实时: '即時', 未运行: '未執行',
      在线: '線上', 未连接: '未連線', 连接中: '連線中', 等待授权: '等待授權', 异常: '異常',
      当前数据来自: '目前資料來源', 设备名称: '裝置名稱', 语言: '語言',
    },
    ja: {
      概览: '概要', 传感器: '計測', 进程: '稼働', 历史: '履歴', 设置: '設定',
      数据源: 'データ元', 设备: '端末', 关于: 'このアプリについて', 版本: 'バージョン',
      协议: '通信規格', 主题: 'テーマ', 深色: '暗い', 浅色: '明るい', 跟随系统: '端末に合わせる',
      温度单位: '温度の単位', 告警阈值: '警告のしきい値', 采样间隔: '計測間隔',
      采样与启动: '計測と起動', 开机自动启动: '起動時に自動で開始', 精确值: '直接入力',
      应用: '適用', 保存: '保存', 取消: 'やめる', 确认: '決定', 刷新: '更新',
      复制: 'コピー', 重命名: '名前を変更', 编辑: '変更', 删除: '削除',
      配对码: '連携コード', 生成配对码: 'コードを発行', 远程访问: '遠隔アクセス',
      设备ID: '端末 ID', 访问密码: 'パスワード', 中继地址: '中継先アドレス',
      保存中继地址: '中継先を保存', 修改中继地址: '中継先を変更',
      设置中继地址: '中継先を設定', 创建本地账户: 'この端末のアカウントを作成',
      登录本地账户: 'ログイン', 创建并登录: '作成してログイン', 断开绑定: '連携を解除',
      云端中继账号: '中継 · アカウント', 最近游戏: '最近のゲーム', 游戏帧率: 'ゲーム FPS',
      功耗: '消費電力', 网络: '通信', 风扇: '冷却', 存储: '保存領域', 内存: 'メモリ',
      下行: '受信', 上行: '送信', 累计: '累計', 实时: '取得中', 未运行: '未実行',
      在线: '接続中', 未连接: '未接続', 连接中: '接続中', 等待授权: '承認待ち', 异常: 'エラー',
      当前数据来自: '現在のデータ元', 设备名称: '端末の名前', 语言: '言語',
    },
  };

  // 第二批：卡片内部的动态文案（截图里残留的那些）
  Object.assign(DICT.en, {
    实时遥测: 'Live telemetry', 处理器: 'CPU', 显卡: 'GPU', 负载: 'load', 温度: 'Temp',
    电压: 'Voltage', 热点: 'Hotspot', 显存: 'VRAM', 今日局数: 'Sessions today',
    平均帧: 'Avg FPS', 最高帧: 'Peak FPS', 电源: 'PSU', 内存占用: 'RAM used',
    CPU负载: 'CPU load', GPU负载: 'GPU load', CPU温度: 'CPU temp', 已断开: 'Disconnected',
    开机: 'Startup', 连接断开重试: 'Disconnected · retry', 配置: 'Configure',
    实时: 'Live', 未运行: 'Not running', 总览: 'Overview', 面板: 'Dashboard',
  });
  Object.assign(DICT['zh-TW'], {
    实时遥测: '即時監測', 处理器: '處理器', 显卡: '顯示卡', 负载: '負載', 温度: '溫度',
    电压: '電壓', 热点: '熱點', 显存: '顯存', 今日局数: '今日局數', 平均帧: '平均幀',
    最高帧: '最高幀', 电源: '電源', 内存占用: '記憶體使用', CPU负载: 'CPU 負載',
    GPU负载: 'GPU 負載', CPU温度: 'CPU 溫度', 已断开: '已中斷', 开机: '開機',
    配置: '設定', 总览: '總覽', 面板: '面板', 数据源: '資料來源',
  });
  Object.assign(DICT['zh-HK'], {
    实时遥测: '即時監測', 处理器: '處理器', 显卡: '顯示卡', 负载: '負載', 温度: '溫度',
    电压: '電壓', 热点: '熱點', 显存: '顯存', 今日局数: '今日局數', 平均帧: '平均幀',
    最高帧: '最高幀', 电源: '電源', 内存占用: '記憶體使用', CPU负载: 'CPU 負載',
    GPU负载: 'GPU 負載', CPU温度: 'CPU 溫度', 已断开: '已中斷', 开机: '開機',
    配置: '設定', 总览: '總覽', 面板: '面板',
  });
  Object.assign(DICT.ja, {
    实时遥测: 'リアルタイム計測', 处理器: 'CPU', 显卡: 'GPU', 负载: '使用率', 温度: '温度',
    电压: '電圧', 热点: 'ホットスポット', 显存: 'ビデオメモリ', 今日局数: '本日の回数',
    平均帧: '平均 FPS', 最高帧: '最高 FPS', 电源: '電源', 内存占用: 'メモリ使用',
    CPU负载: 'CPU 使用率', GPU负载: 'GPU 使用率', CPU温度: 'CPU 温度', 已断开: '切断',
    开机: '起動', 配置: '設定', 总览: '概要', 面板: 'パネル',
  });

  const PATTERNS = {
    en: [
      [/^(\d+)\s*小时\s*(\d+)\s*分钟$/, (m) => `Up ${m[1]}h ${m[2]}m`],
      [/^(\d+)\s*小时$/, (m) => `Up ${m[1]}h`],
      [/^(\d+)\s*分钟$/, (m) => `${m[1]} min`],
    ],
    'zh-TW': [[/^(\d+)\s*小时\s*(\d+)\s*分钟$/, (m) => `已執行 ${m[1]} 小時 ${m[2]} 分鐘`]],
    'zh-HK': [[/^(\d+)\s*小时\s*(\d+)\s*分钟$/, (m) => `已執行 ${m[1]} 小時 ${m[2]} 分鐘`]],
    ja: [[/^(\d+)\s*小时\s*(\d+)\s*分钟$/, (m) => `稼働 ${m[1]} 時間 ${m[2]} 分`]],
  };

  let lang = localStorage.getItem('exa-lang') || null;
  let serverLang = null;
  const supported = ['zh-CN', 'zh-TW', 'zh-HK', 'en', 'ja'];
  const SKIP = new Set(['SCRIPT', 'STYLE', 'TEXTAREA']);

  function translateText(raw) {
    if (!raw) return null;
    const text = raw.trim();
    if (!text || !/[\u4e00-\u9fff]/.test(text)) return null;
    const dict = DICT[lang];
    if (!dict) return null;
    if (dict[text]) return raw.replace(text, dict[text]);
    for (const [re, fn] of PATTERNS[lang] || []) {
      const m = text.match(re);
      if (m) return raw.replace(text, fn(m));
    }
    return null;
  }

  function localize(root) {
    if (lang === 'zh-CN' || !DICT[lang]) return;
    const walker = document.createTreeWalker(root, NodeFilter.SHOW_TEXT, null);
    const nodes = [];
    while (walker.nextNode()) nodes.push(walker.currentNode);
    for (const node of nodes) {
      if (SKIP.has(node.parentNode?.nodeName)) continue;
      if (node.__exa_i18n) continue;
      const next = translateText(node.nodeValue);
      if (next !== null) { node.nodeValue = next; node.__exa_i18n = true; }
    }
    root.querySelectorAll?.('[placeholder],[title],[aria-label]').forEach((el) => {
      for (const attr of ['placeholder', 'title', 'aria-label']) {
        const val = el.getAttribute(attr);
        const next = val ? translateText(val) : null;
        if (next) el.setAttribute(attr, next.trim());
      }
    });
  }

  function buildSwitcher() {
    const box = document.createElement('div');
    box.id = 'exaLangBox';
    box.style.cssText =
      'position:fixed;left:14px;bottom:14px;z-index:60;display:flex;gap:6px;align-items:center;' +
      'padding:6px 8px;border-radius:12px;background:rgba(20,22,28,.82);border:1px solid rgba(255,255,255,.12);' +
      'backdrop-filter:blur(10px);font:12px/1 system-ui,sans-serif;color:#cfd3dc';
    const sel = document.createElement('select');
    sel.id = 'exaLangSelect';
    sel.style.cssText = 'background:transparent;border:0;color:inherit;font:inherit;outline:none';
    LANGS.forEach(({ tag, label }) => {
      const opt = document.createElement('option');
      opt.value = tag; opt.textContent = label; opt.style.color = '#111';
      if (tag === lang) opt.selected = true;
      sel.appendChild(opt);
    });
    sel.addEventListener('change', () => {
      lang = sel.value;
      localStorage.setItem('exa-lang', lang);
      document.__exa_lang = lang;
      fetch('/api/settings', {
        method: 'POST',
        headers: { 'content-type': 'application/json' },
        body: JSON.stringify({ lang }),
      }).catch(() => {});
      location.reload();
    });
    box.appendChild(sel);
    document.body.appendChild(box);
  }

  async function resolveLang() {
    if (lang) return lang;
    try {
      const st = await (await fetch('/api/settings')).json();
        const map = { zh: 'zh-CN', en: 'en', ja: 'ja', 'zh-CN': 'zh-CN', 'zh-TW': 'zh-TW', 'zh-HK': 'zh-HK' };
        const resolved = map[st.lang] || st.lang;
        if (supported.includes(resolved)) serverLang = resolved;
    } catch { }
    lang = serverLang || 'zh-CN';
    return lang;
  }

  async function start() {
    await resolveLang();
    if (lang !== 'zh-CN') localize(document.body);
    const observer = new MutationObserver(() => localize(document.body));
    observer.observe(document.body, { childList: true, subtree: true });
  }

  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', start);
  else start();
})();
