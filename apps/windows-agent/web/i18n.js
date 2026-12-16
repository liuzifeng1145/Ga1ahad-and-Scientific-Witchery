/**
 * GASW web console i18n engine (0.5).
 *
 * Strategy: translate after render. The console builds its HTML with template strings, so
 * instead of refactoring every one of them we walk the DOM (and re-walk on mutations) and
 * swap Chinese UI text for the selected language. Interpolated values such as
 * "21 小时 12 分钟" or "225 GiB / 237 GiB · 已用 95%" are handled by the ordered rules in
 * locales.js; user/system data (device names, app names, drive labels, interface names,
 * OS strings, ...) is left untouched.
 *
 * The dictionary and dynamic rules live in locales.js (loaded before this file), so the
 * rough PC scan in tools/audit-l10n.mjs is not inflated by translation tables while the
 * zh-CN source text stays in index.html / app.js.
 *
 * The chosen language is stored in localStorage and mirrored into the agent config through
 * /api/settings so the phone and the PC stay on the same wording.
 */
(() => {
  'use strict';

  const LOCALE_DATA = window.GASW_LOCALES || { messages: {}, rules: [] };
  const DICT = LOCALE_DATA.messages || {};
  const RULES = LOCALE_DATA.rules || [];

  const LANGS = [
    { tag: 'zh-CN', label: '简体中文' },
    { tag: 'zh-TW', label: '繁體中文（台灣）' },
    { tag: 'zh-HK', label: '繁體中文（香港）' },
    { tag: 'en', label: 'English' },
    { tag: 'ja', label: '日本語' },
  ];
  const supported = ['zh-CN', 'zh-TW', 'zh-HK', 'en', 'ja'];
  const SKIP = new Set(['SCRIPT', 'STYLE', 'TEXTAREA']);
  const ATTRS = ['placeholder', 'title', 'aria-label', 'alt'];

  function normalizeLang(value) {
    if (!value) return null;
    const map = { zh: 'zh-CN', 'zh-cn': 'zh-CN', 'zh-tw': 'zh-TW', 'zh-hk': 'zh-HK', en: 'en', ja: 'ja' };
    const resolved = map[value] || value;
    return supported.includes(resolved) ? resolved : null;
  }

  let lang = normalizeLang(localStorage.getItem('gasw-lang'));
  let serverLang = null;

  /**
   * Translate a text fragment. Returns null when there is nothing to translate
   * (no CJK, zh-CN, or an unknown locale) so callers can leave the node alone.
   * Rules run in order after an exact dictionary hit; rule callbacks may call
   * `translate` recursively for nested fragments (provider names, error tails).
   */
  function translateText(raw, depth = 0) {
    if (!raw || depth > 2) return null;
    const text = raw.trim();
    if (!text || !/[\u4e00-\u9fff]/.test(text)) return null;
    const dict = DICT[lang];
    if (!dict) return null;
    if (Object.prototype.hasOwnProperty.call(dict, text)) return raw.replace(text, dict[text]);
    let out = raw;
    for (const rule of RULES) {
      const template = rule[lang];
      if (template == null || !rule.re.test(out)) continue;
      out = out.replace(rule.re, (...m) => {
        if (typeof template === 'function') return template(m, (fragment) => translateText(fragment, depth + 1));
        return template.replace(/\{(\d+)\}/g, (_, i) => m[Number(i)] ?? '');
      });
    }
    return out !== raw ? out : null;
  }

  function localize(root) {
    if (lang === 'zh-CN' || !DICT[lang]) return;
    const walker = document.createTreeWalker(root, NodeFilter.SHOW_TEXT, null);
    const nodes = [];
    while (walker.nextNode()) nodes.push(walker.currentNode);
    for (const node of nodes) {
      if (SKIP.has(node.parentNode?.nodeName)) continue;
      // Remember the value we wrote. If app code later reuses this text node for
      // another string (e.g. the connection pill cycles 连接中 -> 实时 -> 已断开),
      // the value no longer matches and it is translated again.
      if (node.__gaswI18n === node.nodeValue) continue;
      const next = translateText(node.nodeValue);
      if (next !== null && next !== node.nodeValue) {
        node.nodeValue = next;
        node.__gaswI18n = next;
      }
    }
    root.querySelectorAll?.('[placeholder],[title],[aria-label],[alt]').forEach((el) => {
      for (const attr of ATTRS) {
        const val = el.getAttribute(attr);
        if (!val) continue;
        const next = translateText(val);
        if (next !== null && next !== val) el.setAttribute(attr, next.trim());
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
      localStorage.setItem('gasw-lang', lang);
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
      const resolved = normalizeLang(st.lang);
      if (resolved) serverLang = resolved;
    } catch { }
    lang = serverLang || 'zh-CN';
    // Remember the server-resolved default only when the user has not chosen yet;
    // an explicit choice in localStorage is never overwritten.
    try { localStorage.setItem('gasw-lang', lang); } catch { }
    return lang;
  }

  function applyDocumentLanguage() {
    if (!supported.includes(lang)) return;
    document.documentElement.lang = lang;
    const title = translateText(document.title);
    if (title !== null && title !== document.title) document.title = title;
  }

  /**
   * Native alert()/confirm() dialogs are not part of the DOM, so translate their
   * message here. The message is the same Chinese source text used in app.js and goes
   * through the shared dictionary/rules (e.g. the Afterburner preset confirmation).
   */
  function installDialogBridge() {
    const nativeAlert = window.alert;
    const nativeConfirm = window.confirm;
    if (typeof nativeAlert === 'function' && !nativeAlert.__gaswI18n) {
      const wrapped = function (message) {
        const next = translateText(String(message == null ? '' : message));
        return nativeAlert.call(window, next !== null ? next : message);
      };
      wrapped.__gaswI18n = true;
      window.alert = wrapped;
    }
    if (typeof nativeConfirm === 'function' && !nativeConfirm.__gaswI18n) {
      const wrapped = function (message) {
        const next = translateText(String(message == null ? '' : message));
        return nativeConfirm.call(window, next !== null ? next : message);
      };
      wrapped.__gaswI18n = true;
      window.confirm = wrapped;
    }
  }

  async function start() {
    await resolveLang();
    applyDocumentLanguage();
    if (lang !== 'zh-CN') localize(document.body);
    const observer = new MutationObserver(() => localize(document.body));
    // characterData too: app code updates some text nodes in place (textContent on a
    // Text node / nodeValue), which only emits a characterData mutation.
    observer.observe(document.body, { childList: true, subtree: true, characterData: true });
  }

  // Debug hook used by the localization verification harness; read-only.
  window.__gaswI18n = {
    get lang() { return lang; },
    translate: (text) => translateText(String(text == null ? '' : text)),
  };

  installDialogBridge();
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', start);
  else start();
})();
