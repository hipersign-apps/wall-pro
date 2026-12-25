// Hipersign Queue Pro (25 Dec 2026): what every page shares. Times are minutes since 1970 (UTC); names are [English, Arabic, Chinese].
const $ = s => document.querySelector(s), h = x => String(x ?? '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
const LI = { en: 0, ar: 1, zh: 2 }, LN = { en: 'English', ar: 'العربية', zh: '简体中文' }, BIN = 30, BINS = 48;
let G = 'en', cur = 'en';
const ls = { get(k) { try { return localStorage.getItem(k); } catch { return null; } }, set(k, v) { try { v == null ? localStorage.removeItem(k) : localStorage.setItem(k, v); } catch { } } };
const n3 = a => a ? (a[LI[cur]] || a[0] || '') : '';
const missing = window.qMissing = new Set();
function t(s, v) { let r = cur === 'en' ? s : I18N[s]?.[LI[cur] - 1]; if (r == null) { missing.add(s); r = s; } return v ? r.replace(/\{(\w+)\}/g, (_, k) => v[k] ?? '') : r; }
// The server's own sentences: the exact words, or a pattern with a name or number in it.
function te(m) { if (cur === 'en' || !m) return m; if (I18N[m]) return I18N[m][LI[cur] - 1]; for (const k in I18N) if (k.includes('{') && ERRS.has(k)) { const ks = [...k.matchAll(/\{(\w+)\}/g)].map(x => x[1]), re = new RegExp('^' + k.split(/\{\w+\}/).map(p => p.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')).join('(.+?)') + '$'), x = m.match(re); if (x) return t(k, Object.fromEntries(ks.map((n, i) => [n, x[i + 1]]))); } missing.add(m); return m; }
const inL = (l, f) => { const o = cur; cur = l; try { return f(); } finally { cur = o; } };
const dirOf = l => l === 'ar' ? 'rtl' : 'ltr';
let OFF = 0, SKEW = 0;                                           // the branch's hours from UTC; this device's clock against the server's
const now = () => Date.now() / 60000 + SKEW, clockAt = n => { SKEW = n - Date.now() / 60000; };
const lm = m => ((Math.floor(m + OFF) % 1440) + 1440) % 1440;
const mhm = m => String(Math.floor(m / 60)).padStart(2, '0') + ':' + String(m % 60).padStart(2, '0'), hm = m => mhm(lm(m));
const dayStr = m => new Date((m + OFF) * 60000).toISOString().slice(0, 10), addDay = (d, n) => new Date(Date.parse(d) + n * 864e5).toISOString().slice(0, 10);
const niceDay = (d, o = { weekday: 'short', day: 'numeric', month: 'short' }) => new Intl.DateTimeFormat({ en: 'en-GB', ar: 'ar-u-nu-latn', zh: 'zh-CN' }[cur], { ...o, timeZone: 'UTC' }).format(new Date(d));
const mn = x => x == null ? '–' : x < 1 ? t('under 1 min') : x >= 120 ? t('{n} h', { n: (x / 60).toFixed(1).replace('.0', '') }) : t('{n} min', { n: Math.round(x) });
const ab = e => e == null ? t('no open counter') : e < 1 ? t('under 1 min') : t('about {n}', { n: mn(e) });
const IC = { over: 'M4 13h6V4H4zM14 20h6V4h-6zM4 20h6v-3H4z', kiosk: 'M7 3h10v12H7zM12 15v4M8 21h8M10 7h4M10 10h4', phone: 'M8 3h8v18H8zM11 18h2', tv: 'M3 5h18v11H3zM8 20h8', count: 'M4 20v-6h16v6M8 14V8h8v6M12 4v4', desk: 'M3 18h18M5 18a7 7 0 0114 0M12 11V8M10 8h4', cal: 'M4 6h16v14H4zM4 10h16M8 3v4M16 3v4', flow: 'M5 6h5v5H5zM14 13h5v5h-5zM10 8.500h6V13', rule: 'M4 7h10M18 7h2M4 17h2M10 17h10M16 5v4M8 15v4', plan: 'M4 19V5M4 19h16M7 15l4-5 3 3 5-7', rep: 'M5 20V10M12 20V4M19 20v-7', site: 'M12 21s7-6 7-11a7 7 0 10-14 0c0 5 7 11 7 11zM12 12a2 2 0 100-4 2 2 0 000 4z', gear: 'M12 15a3 3 0 100-6 3 3 0 000 6zM12 3v3M12 18v3M3 12h3M18 12h3M5.600 5.600l2.100 2.100M16.300 16.300l2.100 2.100M5.600 18.400l2.100-2.100M16.300 7.700l2.100-2.100', help: 'M12 21a9 9 0 100-18 9 9 0 000 18zM9.500 9.500a2.500 2.500 0 113.700 2.200c-.8.4-1.200.9-1.200 1.800M12 16.500v.1', bell: 'M6 16V11a6 6 0 0112 0v5l2 2H4zM10 21h4', full: 'M4 9V4h5M20 9V4h-5M4 15v5h5M20 15v5h-5', star: 'M12 3l2.800 5.800 6.200.9-4.500 4.400 1 6.300L12 17.400 6.500 20.400l1-6.300L3 9.700l6.200-.9z', vol: 'M4 10v4h4l5 4V6l-5 4zM17 9a4 4 0 010 6', next: 'M5 12h14M13 6l6 6-6 6', x: 'M6 6l12 12M18 6L6 18', up: 'M12 19V5M6 11l6-6 6 6', plus: 'M12 5v14M5 12h14', spark: 'M12 3l2 6 6 2-6 2-2 6-2-6-6-2 6-2z', print: 'M7 9V4h10v5M7 17H4v-7h16v7h-3M7 14h10v6H7z' };
const ic = (k, c = '') => `<svg class="i ${c}" viewBox="0 0 24 24" aria-hidden="true"><path d="${IC[k]}"/></svg>`;
const b = (a, l, c = '', i = '', x = '') => `<button type="button" class="b ${c}" data-a="${h(a)}" ${x}>${i ? ic(i) : ''}${l}</button>`;
const sw = (a, on, l, x = '') => `<button type="button" class="sw ${on ? 'on' : ''}" role="switch" aria-checked="${!!on}" aria-label="${h(l)}" data-a="${a}" ${x}></button>`;
const pl = (x, c = '') => `<span class="pl ${c}">${x}</span>`;
const opt = (v, l, s) => `<option value="${h(v)}" ${String(v) === String(s) ? 'selected' : ''}>${h(l)}</option>`;
const toast = x => { const e = $('#toast'); e.textContent = x; e.classList.add('on'); clearTimeout(toast.t); toast.t = setTimeout(() => e.classList.remove('on'), 3200); };
const dlg = x => { const d = $('#dlg'); d.innerHTML = x; if (!d.open) d.showModal(); }, shut = () => $('#dlg').open && $('#dlg').close();
function qr(x) { const q = qrcode(0, 'M'); q.addData(x); q.make(); return q.createSvgTag({ cellSize: 3, margin: 0, scalable: true }); }
async function api(m, p, body, head) {
  const r = await fetch(p, { method: m, headers: { ...(body !== undefined ? { 'Content-Type': 'application/json' } : {}), ...(head || {}) }, body: body !== undefined ? JSON.stringify(body) : undefined, cache: 'no-store' });
  let j = null; try { j = await r.json(); } catch { } if (!r.ok) throw Object.assign(new Error(j?.error || 'HTTP ' + r.status), { status: r.status, body: j }); return j;
}
// Priority classes, how somebody joined, how they are served.
const pointOf = (B, id) => { const c = B.cn.find(x => x.id === id); return !c ? '' : c.label ? n3(c.label) : n3(B.pt) + ' ' + c.no; };
// The branch's own colour, made dark enough for white letters.
function brand(B) { const r = document.documentElement.style; if (!B?.color) { r.removeProperty('--brand'); r.removeProperty('--brand2'); return; } let c = [1, 3, 5].map(i => parseInt(B.color.slice(i, i + 2), 16)); const lum = a => { const [x, y, z] = a.map(v => (v /= 255) <= .04045 ? v / 12.92 : ((v + .055) / 1.055) ** 2.4); return .2126 * x + .7152 * y + .0722 * z; }; while (1.05 / (lum(c) + .05) < 5) c = c.map(v => v * .92); r.setProperty('--brand', `rgb(${c.map(v => Math.round(v * .72))})`); r.setProperty('--brand2', `rgb(${c.map(Math.round)})`); }
const logo = B => B.logo ? `<img class="logo" src="${h(B.logo)}" alt="">` : '';
let ac = null;
function sound() { try { ac ??= new (window.AudioContext || webkitAudioContext)(); if (ac.state === 'suspended') ac.resume(); return ac.state === 'running'; } catch { return false; } }
function chime() { try { if (!sound()) return; [[660, 0], [880, .22]].forEach(([f, d]) => { const o = ac.createOscillator(), g = ac.createGain(); o.frequency.value = f; o.connect(g).connect(ac.destination); g.gain.setValueAtTime(.0001, ac.currentTime + d); g.gain.exponentialRampToValueAtTime(.25, ac.currentTime + d + .03); g.gain.exponentialRampToValueAtTime(.0001, ac.currentTime + d + .6); o.start(ac.currentTime + d); o.stop(ac.currentTime + d + .7); }); } catch { } }
function speak(B, c) {
  chime(); const sy = window.speechSynthesis; if (!sy) return; const vs = sy.getVoices();
  for (const l of B.voice) { const v = vs.find(x => x.lang.toLowerCase().startsWith(l)); if (!v && l !== 'en') continue; const u = new SpeechSynthesisUtterance(inL(l, () => t('Ticket {n}, please go to {c}.', { n: [...c.no].join(' '), c: pointOf(B, c.c) }))); u.lang = { en: 'en-GB', ar: 'ar-SA', zh: 'zh-CN' }[l]; if (v) u.voice = v; u.rate = .92; sy.speak(u); }
}
// Finds the service from plain words.
const STOP = ['and', 'the', 'في', 'من'];
function match(svc, q) { q = q.toLowerCase(); let best = null, m = 0; for (const s of svc) { let k = 0; for (const w of (s.n.join(' ') + ' ' + (s.kw || '')).toLowerCase().split(/\s+/)) if (w.length > 1 && !STOP.includes(w) && (q.includes(w) || (w.length > 4 && q.includes(w.slice(0, 4))))) k += w.length; if (k > m) { m = k; best = s; } } return best; }
// Parts of a page made with L() refresh by themselves; the rest is drawn again only after an action.
let LV = {}; const L = (id, f) => { const l = cur; LV[id] = () => inL(l, f); return `<div data-l="${id}">${f()}</div>`; };
let down = false; addEventListener('pointerdown', () => down = true, true); addEventListener('pointerup', () => setTimeout(() => down = false, 60), true); addEventListener('pointercancel', () => down = false, true);
function live() {
  if (down) return;
  document.querySelectorAll('[data-l]').forEach(e => { const f = LV[e.dataset.l]; if (!f || e.contains(document.activeElement) && /INPUT|SELECT|TEXTAREA/.test(document.activeElement.tagName)) return; const x = f(); if (e._x !== x) { const a = document.activeElement?.dataset?.a, k = a && e.contains(document.activeElement); e.innerHTML = e._x = x; if (k) e.querySelector(`[data-a="${CSS.escape(a)}"]`)?.focus(); } });
}
const X = {}, FM = {}, CG = {}, INP = {};                               // presses, forms, changed fields, typing
document.addEventListener('click', e => { const x = e.target.closest('[data-a]'); if (!x || x.disabled) return; if (x.tagName === 'SUMMARY') return; cur = G; const [a, ...r] = x.dataset.a.split(':'); X[a]?.(...r); });
document.addEventListener('submit', e => { e.preventDefault(); cur = G; const [a, ...r] = (e.target.dataset.f || '').split(':'); FM[a]?.(...r); });
document.addEventListener('change', e => { const d = e.target.dataset.c; if (!d) return; cur = G; const [a, ...k] = d.split(':'); CG[a]?.(e.target.value, ...k); });
document.addEventListener('input', e => { const d = e.target.dataset.i; if (!d) return; cur = G; const [a, ...k] = d.split(':'); INP[a]?.(e.target.value, ...k); });
X.shut = shut;
