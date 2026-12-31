// Wall Pro 1.4: languages. The console and the public pages are written in English; this file swaps the English text
// for the chosen language as screens are drawn (text, placeholders, tooltips) and turns the layout right-to-left for
// Arabic. Text with no translation yet stays in English. Dictionaries: /i18n/<lang>.json
//   { "exact": { "English": "translation" }, "patterns": { "Window {n} on {x}": "... {1} ... {2}" } }
// In a pattern key {n} stands for a number and {x} for any text (a name); in the translation {1}, {2}… are those values
// in the order they appear in the English. A value that is itself in "exact" is translated too.
(function () {
  const LANGS = { en: { name: 'English', dir: 'ltr' }, ar: { name: 'العربية', dir: 'rtl' }, zh: { name: '简体中文', dir: 'ltr' } };   // 19 Dec 2026: Chinese (Simplified)
  // 24 Dec 2026, the screen player: data-nodir keeps the page's direction (the customer's layouts stay as designed) and
  // data-cache keeps the language and its dictionary on the box, so a screen that starts with no network keeps its words.
  const ME = document.currentScript, NODIR = !!(ME && ME.hasAttribute('data-nodir')), CACHE = !!(ME && ME.hasAttribute('data-cache')), BROWSER = !!(ME && ME.hasAttribute('data-browserlang'));   // the cloud portal: the browser's language

  const lsGet = k => { try { return localStorage.getItem(k); } catch (e) { return null; } }, lsSet = (k, v) => { try { localStorage.setItem(k, v); } catch (e) { } };
  const I = window.I18N = { lang: 'en', langs: LANGS, ready: null, missing: new Set(), t: s => s };
  const pick = () => {
    try { const q = new URLSearchParams(location.search).get('lang'); if (q && LANGS[q]) return q; } catch (e) { }
    try { const s = localStorage.getItem('wp-lang'); if (s && LANGS[s]) return s; } catch (e) { }
    if (BROWSER) { const n = (navigator.language || '').toLowerCase(); if (n.startsWith('ar')) return 'ar'; if (n.startsWith('zh')) return 'zh'; return 'en'; }
    return null;
  };
  let exact = new Map(), pats = [];
  const esc = s => s.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
  function compile(dict) {
    exact = new Map(Object.entries(dict.exact || {}));
    pats = Object.entries(dict.patterns || {}).map(([k, v]) => {
      const parts = k.split(/(\{n\}|\{x\})/), re = parts.map(p => p === '{n}' ? '([-+]?\\d+(?:[.,:]\\d+)*)' : p === '{x}' ? '(.+?)' : esc(p)).join('');
      return { re: new RegExp('^' + re + '$'), out: v, lit: parts.filter(p => p && p[0] !== '{').join('').length };
    }).sort((a, b) => b.lit - a.lit);   // the most specific pattern first
  }
  // 1.4 white-label: a partner's product and company names replace Hipersign's (app names only when the package renames
  // them, since the apps themselves still carry Hipersign's name).
  let BR = null;
  function brandify(s) {
    if (!BR || !s || !/Hipersign|Wall Pro|HIPERSIGN/.test(s)) return s;
    const keep = [];
    s = s.replace(/Hipersign (Share|Room Connect|Room Camera|Operator)/g, (m, app) => { const k = { 'Share': 'share', 'Room Connect': 'roomConnect', 'Room Camera': 'roomCamera', 'Operator': 'operator' }[app]; keep.push(BR.apps?.[k] || m); return '\u0001' + (keep.length - 1) + '\u0002'; });
    s = s.replace(/Hipersign Wall Pro|Wall Pro/g, BR.product).replace(/HIPERSIGN/g, (BR.company || BR.product).toUpperCase()).replace(/Hipersign/g, BR.company || BR.product);
    return s.replace(/\u0001(\d+)\u0002/g, (_, i) => keep[+i]);
  }
  function tr(s) {
    if (I.lang === 'en' || !s) return brandify(s);
    const lead = s.match(/^\s*/)[0], tail = s.match(/\s*$/)[0], core = s.trim();
    if (!core || !/[A-Za-z]/.test(core)) return s;
    let r = exact.get(core);
    if (r == null) for (const p of pats) { const m = core.match(p.re); if (m) { r = p.out.replace(/\{(\d)\}/g, (_, i) => { const v = m[+i] ?? ''; return exact.get(v) ?? v; }); break; } }
    if (r == null) { I.missing.add(core); return brandify(s); }
    return brandify(lead + r + tail);
  }
  I.t = tr;
  const SKIP = 'script,style,code,.k,[data-noi18n],textarea,.win,#vw';
  const ATTRS = ['placeholder', 'title', 'aria-label'];
  const done = new WeakMap();   // text node -> the text it was given, so a node is only translated when the app changes it
  function textNode(n) {
    const v = n.nodeValue; if (done.get(n) === v) return;
    const p = n.parentElement; if (!p || p.closest(SKIP)) return;
    const t = tr(v); if (t !== v) n.nodeValue = t; done.set(n, n.nodeValue);
  }
  function attrs(e) {
    if (e.closest(SKIP) && !(e.tagName === 'TEXTAREA' && !(e.parentElement && e.parentElement.closest(SKIP)))) return;   // 24 Dec 2026: a text box's hint is translated (not what is typed in it)
    for (const a of ATTRS) {
      const v = e.getAttribute(a), k = 'i18n' + a.replace('-', '');   // (a data-* name may not contain "-l")
      if (v && e.dataset[k] !== v) { const t = tr(v); if (t !== v) e.setAttribute(a, t); e.dataset[k] = e.getAttribute(a); }
    }
    if (e.tagName === 'INPUT' && (e.type === 'button' || e.type === 'submit') && e.value) { const t = tr(e.value); if (t !== e.value) e.value = t; }
  }
  function walk(root) {
    if (root.nodeType === 3) return textNode(root);
    if (root.nodeType !== 1) return;
    if (root.matches && !root.closest(SKIP)) attrs(root);
    const w = document.createTreeWalker(root, NodeFilter.SHOW_TEXT | NodeFilter.SHOW_ELEMENT);
    let n; while ((n = w.nextNode())) { if (n.nodeType === 3) textNode(n); else if (ATTRS.some(a => n.hasAttribute(a)) || n.tagName === 'INPUT') attrs(n); }
  }
  I.apply = root => { if (I.lang !== 'en' || BR) walk(root || document.body); };
  let obs = null;
  function watch() {
    if (obs || (I.lang === 'en' && !BR)) return;
    obs = new MutationObserver(ms => {
      for (const m of ms) try {
        if (m.type === 'childList') m.addedNodes.forEach(walk);
        else if (m.type === 'characterData') textNode(m.target);
        else if (m.type === 'attributes') attrs(m.target);
      } catch (e) { }
    });
    obs.observe(document.documentElement, { childList: true, subtree: true, characterData: true, attributes: true, attributeFilter: ATTRS });
  }
  function dirs() {
    const d = (LANGS[I.lang] || LANGS.en).dir;
    document.documentElement.lang = I.lang; if (!NODIR) document.documentElement.dir = d;
  }
  I.set = async lang => {
    try { if (LANGS[lang]) localStorage.setItem('wp-lang', lang); else localStorage.removeItem('wp-lang'); } catch (e) { }
    // 31 Dec 2026: a ?lang= in the address (the live guides open the console so) won over the new choice, so the page
    // came back in the old language; the address now carries the new one.
    try { const u = new URL(location.href); if (u.searchParams.has('lang')) { if (LANGS[lang]) u.searchParams.set('lang', lang); else u.searchParams.delete('lang'); location.replace(u.toString()); return; } } catch (e) { }
    location.reload();
  };
  function brandLook() {
    if (!BR) return;
    I.brand = BR;
    document.title = brandify(document.title);
    if (BR.accent) { const st = document.createElement('style'); st.textContent = `:root{--acc:${BR.accent}!important;--accent:${BR.accent}!important;--acc2:${BR.accent}!important}.brand i{background:${BR.accent}!important}`; document.head.appendChild(st); }
    document.querySelectorAll('.la-mark').forEach(m => { if (BR.logo) m.src = BR.logo; else m.remove(); });
    if (BR.logo) document.querySelectorAll('.brand').forEach(b => {
      const old = b.querySelector('svg, i, img.fulllogo'); const img = document.createElement('img');
      img.src = BR.logo; img.alt = ''; img.className = 'brandlogo'; img.style.cssText = 'height:1.6em;width:auto;max-width:6em;object-fit:contain;flex:none';
      if (old) old.replaceWith(img); else b.prepend(img);
    });
  }
  I.ready = (async () => {
    // This browser's choice, else the server's default language (System → Language), else English.
    const [lang, br] = await Promise.all([
      pick() || fetch('/api/language', { cache: 'no-cache' }).then(r => r.json()).then(j => { const l = LANGS[j.lang] ? j.lang : 'en'; if (CACHE) lsSet('wp-i18n-lang', l); return l; })
        .catch(() => (CACHE && LANGS[lsGet('wp-i18n-lang')]) ? lsGet('wp-i18n-lang') : 'en'),
      fetch('/api/brand', { cache: 'no-cache' }).then(r => r.json()).catch(() => ({}))]);
    I.lang = lang; BR = br && br.active ? br : null;
    const go = () => { brandLook(); walk(document.body); watch(); };
    if (I.lang === 'en') { if (BR) { if (document.body) go(); else document.addEventListener('DOMContentLoaded', go); } return; }
    try {
      let dict = null;
      try { const r = await fetch('/i18n/' + I.lang + '.json', { cache: 'no-cache' }); if (!r.ok) throw new Error(); dict = await r.json(); if (CACHE) lsSet('wp-i18n-' + I.lang, JSON.stringify(dict)); }
      catch (e) { const c = CACHE && lsGet('wp-i18n-' + I.lang); if (!c) throw e; dict = JSON.parse(c); }
      compile(dict);
    }
    catch (e) { I.lang = 'en'; if (BR) { if (document.body) go(); else document.addEventListener('DOMContentLoaded', go); } return; }
    dirs(); dates();
    if (document.body) go(); else document.addEventListener('DOMContentLoaded', go);
  })();
  // 24 Dec 2026: dates and times in the chosen language too ("Thursday, 24 December" → Arabic or Chinese): a date
  // written with the browser's default language ([] or undefined) uses this one instead. An explicit language stays.
  function dates() {
    const loc = { ar: 'ar-u-nu-latn', zh: 'zh-CN' }[I.lang]; if (!loc) return; I.locale = loc;
    const D = Date.prototype, N = Number.prototype;
    for (const f of ['toLocaleDateString', 'toLocaleTimeString', 'toLocaleString']) {
      const o = D[f]; D[f] = function (l, opt) { return o.call(this, (l == null || (Array.isArray(l) && !l.length)) ? loc : l, opt); };
    }
    try { const o = Intl.DateTimeFormat; Intl.DateTimeFormat = function (l, opt) { return new o((l == null || (Array.isArray(l) && !l.length)) ? loc : l, opt); }; Intl.DateTimeFormat.prototype = o.prototype; Intl.DateTimeFormat.supportedLocalesOf = o.supportedLocalesOf; } catch (e) { }
  }
  // The wall's own screens follow the server's default language: reload when it changes.
  if (/room-(welcome|receiver)\.html$/.test(location.pathname) && !pick())
    setInterval(() => fetch('/api/language', { cache: 'no-cache' }).then(r => r.json()).then(j => { if ((LANGS[j.lang] ? j.lang : 'en') !== I.lang) location.reload(); }).catch(() => { }), 60000);
  // Shows what is still in English on this screen (for whoever adds translations): I18N.report()
  I.report = () => { const l = [...I.missing].sort(); console.log(l.length + ' untranslated:\n' + l.join('\n')); return l; };
})();
