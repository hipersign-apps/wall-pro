// 26 Dec 2026: the Sign Pro live guide. Twelve hands-on lessons in four places (hotel lobby, restaurant, retail
// shop, corporate office): the real console below, a 3D room above it whose screens are Simulator virtual screens
// running the real Sign Pro player, and a lesson panel that points at the next button, checks on the server that
// each step was really done, and can do a step itself ("Show me"). Lessons only use the guide's own virtual
// screens, playlists and pictures; "Tidy up" removes all of them. A quiz after each lesson counts towards the
// certificate. English, Arabic (right to left) and Simplified Chinese.
import { TEXT } from './live-text.js';
import { LESSONS, VENUE_ORDER, VENUE_SCREENS } from './live-lessons.js';

const $ = s => document.querySelector(s);
const LANGS = ['en', 'ar', 'zh'];
const lang = (() => {
  let q = null, s = null; try { q = new URLSearchParams(location.search).get('lang'); } catch (e) { }
  try { s = localStorage.getItem('wp-lang'); } catch (e) { }
  const n = (navigator.language || '').slice(0, 2).toLowerCase();
  return [q, s, n].find(l => LANGS.includes(l)) || 'en';
})();
const T = TEXT[lang];
document.documentElement.lang = lang === 'zh' ? 'zh-CN' : lang; document.documentElement.dir = lang === 'ar' ? 'rtl' : 'ltr';
document.title = 'Hipersign Sign Pro · ' + T.title;
$('#tSub').textContent = T.title; $('#tVoice').textContent = T.voice; $('#tBack').textContent = T.back; $('#lang').value = lang;
$('#lang').onchange = e => { try { localStorage.setItem('wp-lang', e.target.value); } catch (er) { } const u = new URL(location.href); u.searchParams.set('lang', e.target.value); location.href = u.href; };
const esc = s => String(s ?? '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
const fill = (s, o) => s.replace(/\{(\w+)\}/g, (m, k) => o[k] ?? m);
const sleep = ms => new Promise(r => setTimeout(r, ms));
const REDUCED = matchMedia('(prefers-reduced-motion: reduce)').matches;
const store = { get(k) { try { return JSON.parse(localStorage.getItem(k) || 'null'); } catch (e) { return null; } }, set(k, v) { try { localStorage.setItem(k, JSON.stringify(v)); } catch (e) { } } };

async function api(method, url, body) {
  const isForm = body instanceof FormData;
  const r = await fetch(url, { method, credentials: 'same-origin', headers: isForm || body === undefined ? {} : { 'Content-Type': 'application/json' }, body: isForm ? body : body === undefined ? undefined : JSON.stringify(body) });
  const ct = r.headers.get('content-type') || ''; const d = ct.includes('json') ? await r.json() : null;
  if (!r.ok) { const e = new Error((d && d.error) || 'HTTP ' + r.status); e.status = r.status; throw e; }
  return d;
}

// ---------- voice (a female voice of the lesson's language; captions always) ----------
let voiceOn = store.get('hsLiveVoice') !== false;
const vbtn = $('#voice'); const vset = () => { vbtn.setAttribute('aria-pressed', voiceOn); vbtn.firstChild.textContent = voiceOn ? '🔊 ' : '🔇 '; }; vset();
vbtn.onclick = () => { voiceOn = !voiceOn; store.set('hsLiveVoice', voiceOn); vset(); if (!voiceOn) { window.speechSynthesis?.cancel(); voStop(); } };
// 29 Dec 2026: recorded voices (ElevenLabs, female, one per language) in voice/<lang>/<lesson>.<step>.mp3, listed in
// voice/index.json. A line without a recording is read by the browser's own voice, as before.
let VO = null, voA = null;
const voReady = fetch('voice/index.json').then(r => r.ok ? r.json() : {}).then(j => { VO = new Set((j[lang] || [])); }).catch(() => { VO = new Set(); });
function voStop() { if (voA) { voA.onended = null; voA.pause(); voA = null; } }
const voPlaying = () => !!voA && !voA.paused && !voA.ended;
window.__voPlaying = voPlaying;
const FEMALE = /female|woman|zira|aria|jenny|sonia|libby|samantha|victoria|karen|moira|tessa|fiona|serena|hoda|salma|zariyah|amira|laila|mariam|huihui|xiaoxiao|xiaoyi|yaoyao|ting-?ting|mei-?jia|lili|google (uk english female|us english)/i;
const MALE = /\bmale\b|david|mark|guy|ryan|george|daniel|alex|fred|naayf|hamed|kangkang|yunxi|yunyang/i;
function pickVoice() {
  const vs = (window.speechSynthesis && speechSynthesis.getVoices()) || []; const mine = vs.filter(v => v.lang.toLowerCase().startsWith(lang));
  return mine.find(v => FEMALE.test(v.name)) || mine.find(v => !MALE.test(v.name)) || mine[0] || null;
}
let capTimer = 0;
// a step called 'done' must not share its recording with the lesson's own 'done' line
function stepKey(L, s) { return L.id + '.' + (s.id === 'done' ? 'step-done' : s.id); }
function say(text, key) {
  if (key && VO === null) { voReady.then(() => say(text, key)); return; }   // the list of recordings is still loading
  const cap = $('#cap'); cap.textContent = text; cap.style.display = 'block'; clearTimeout(capTimer);
  capTimer = setTimeout(() => cap.style.display = 'none', Math.max(4000, text.length * 75));
  voStop(); window.speechSynthesis?.cancel();
  if (voiceOn && key && VO.has(key)) {
    const a = voA = new Audio(`voice/${lang}/${key}.mp3`); window.__voLog?.(key);
    a.onended = () => { if (voA === a) voA = null; };
    a.play().catch(() => { if (voA === a) voA = null; }); return;
  }
  if (!voiceOn || !window.speechSynthesis) return;
  speechSynthesis.cancel(); const u = new SpeechSynthesisUtterance(text); const v = pickVoice();
  if (v) u.voice = v; u.lang = { en: 'en-GB', ar: 'ar-SA', zh: 'zh-CN' }[lang]; u.rate = lang === 'zh' ? 0.95 : 1; u.pitch = 1.05;
  speechSynthesis.speak(u);
}

// ---------- what the guide made on the server (kept in this browser) ----------
const KEY = 'hsLiveGuide2';
const REG = Object.assign({ screens: {}, playlists: {}, media: {}, made: {} }, store.get(KEY) || {});
if (Array.isArray(REG.made)) REG.made = { playlist: REG.made };
const MADE = ['playlist', 'layout', 'kiosk', 'player', 'media', 'user', 'advertiser', 'campaign'];
for (const k of MADE) REG.made[k] = REG.made[k] || [];
const saveReg = () => store.set(KEY, REG);
const DONE = () => store.get('hsLiveDone') || {};
const sid = k => REG.screens[k]?.id;

function welcomePicture() {
  const c = document.createElement('canvas'); c.width = 1920; c.height = 1080; const g = c.getContext('2d');
  const bg = g.createLinearGradient(0, 0, 1920, 1080); bg.addColorStop(0, '#16203f'); bg.addColorStop(.55, '#24417a'); bg.addColorStop(1, '#1b8aa6'); g.fillStyle = bg; g.fillRect(0, 0, 1920, 1080);
  g.globalAlpha = .12; g.fillStyle = '#fff'; g.beginPath(); g.arc(1600, 200, 420, 0, 7); g.fill(); g.beginPath(); g.arc(260, 1000, 300, 0, 7); g.fill(); g.globalAlpha = 1;
  g.fillStyle = '#e9c77b'; g.fillRect(lang === 'ar' ? 1640 : 160, 300, 120, 8);
  g.direction = lang === 'ar' ? 'rtl' : 'ltr'; g.textAlign = lang === 'ar' ? 'right' : 'left'; const x = lang === 'ar' ? 1760 : 160;
  const f = 'Manrope, "Segoe UI", "Noto Sans Arabic", "Noto Sans SC", "Microsoft YaHei", sans-serif';
  g.fillStyle = '#e9c77b'; g.font = `600 44px ${f}`; g.fillText(T.pic.kick, x, 270);
  g.fillStyle = '#fff'; g.font = `800 120px ${f}`; g.fillText(T.pic.title1, x, 450); g.fillText(T.pic.title2, x, 590);
  g.fillStyle = 'rgba(255,255,255,.86)'; g.font = `500 48px ${f}`; g.fillText(T.pic.line1, x, 720); g.fillText(T.pic.line2, x, 790);
  return new Promise(r => c.toBlob(r, 'image/png'));
}
function advertPicture() {
  const c = document.createElement('canvas'); c.width = 1920; c.height = 1080; const g = c.getContext('2d');
  const bg = g.createLinearGradient(0, 0, 1920, 1080); bg.addColorStop(0, '#3b2314'); bg.addColorStop(1, '#a0522d'); g.fillStyle = bg; g.fillRect(0, 0, 1920, 1080);
  g.fillStyle = '#f5deb3'; g.beginPath(); g.arc(1480, 540, 300, 0, 7); g.fill(); g.fillStyle = '#3b2314'; g.beginPath(); g.arc(1480, 540, 230, 0, 7); g.fill();
  g.direction = lang === 'ar' ? 'rtl' : 'ltr'; g.textAlign = lang === 'ar' ? 'right' : 'left'; const x = lang === 'ar' ? 1000 : 140;
  const f = 'Manrope, "Segoe UI", "Noto Sans Arabic", "Noto Sans SC", "Microsoft YaHei", sans-serif';
  g.fillStyle = '#fff'; g.font = `800 120px ${f}`; g.fillText(T.advert[0], x, 470); g.fillStyle = '#f5deb3'; g.font = `600 64px ${f}`; g.fillText(T.advert[1], x, 590);
  return new Promise(r => c.toBlob(r, 'image/png'));
}
function newArrivals() {
  const c = document.createElement('canvas'); c.width = 1920; c.height = 1080; const g = c.getContext('2d');
  const bg = g.createLinearGradient(0, 0, 1920, 1080); bg.addColorStop(0, '#f7e8d8'); bg.addColorStop(1, '#d9a679'); g.fillStyle = bg; g.fillRect(0, 0, 1920, 1080);
  for (let i = 0; i < 5; i++) { g.fillStyle = ['#7c2d12', '#1e3a5f', '#166534', '#9a3412', '#374151'][i]; g.beginPath(); g.roundRect(1060 + i * 150, 260 + (i % 2) * 60, 120, 520, 40); g.fill(); }
  g.direction = lang === 'ar' ? 'rtl' : 'ltr'; g.textAlign = lang === 'ar' ? 'right' : 'left'; const x = lang === 'ar' ? 960 : 140;
  const f = 'Manrope, "Segoe UI", "Noto Sans Arabic", "Noto Sans SC", "Microsoft YaHei", sans-serif';
  g.fillStyle = '#3b1d0b'; g.font = `800 130px ${f}`; g.fillText(T.upload[0], x, 470); g.font = `500 56px ${f}`; g.fillText(T.upload[1], x, 580);
  return new Promise(r => c.toBlob(r, 'image/png'));
}
const plBody = (k, id) => k === 'officeAds'
  ? { id: id || '', name: T.pl.officeAds.name, items: [...plBody('officeWelcome').items, { kind: 'ads', title: 'Ad break', secs: 0, transition: 'fade' }] }
  : k === 'welcome'
  ? { id: id || '', name: T.pl.welcome.name, items: [{ kind: 'media', src: REG.media.welcome, secs: 20, transition: 'fade' }] }
  : { id: id || '', name: T.pl[k].name, items: T.pl[k].items.map(([title, text, bg, fg]) => ({ kind: 'text', title, text, bg, fg, secs: 12, transition: 'fade' })) };

// Everything a lesson needs, and always the same starting point however often it is done.
async function setUp(L) {
  const sim = await api('GET', '/api/sim');   // 401/403: not signed in as an administrator
  let D = await api('GET', '/api/ds');
  // Only this place's virtual screens are kept (the Simulator holds 12): the other places' go, with what reaches them.
  const here = VENUE_SCREENS[L.venue];
  for (const [k, r] of Object.entries(REG.screens)) if (!here.includes(k)) {
    for (const e of D.events.filter(e => e.players.includes(r.id))) await api('DELETE', '/api/ds/schedule/' + e.id).catch(() => { });
    for (const a of D.alerts.filter(a => a.players.includes(r.id))) await api('DELETE', '/api/ds/alerts/' + a.id).catch(() => { });
    await api('DELETE', '/api/sim/screens/' + r.id).catch(() => { }); delete REG.screens[k]; saveReg();
  }
  for (const k of L.screens.filter(k => k !== 'newtv')) {
    const r = REG.screens[k], ok = r && sim.screens.some(s => s.id === r.id);
    const byName = !ok && sim.screens.find(s => LANGS.some(l => s.name === '🧪 ' + TEXT[l].screens[k]));   // made in another browser or language
    if (byName) { REG.screens[k] = { id: byName.id, key: byName.key }; saveReg(); continue; }
    if (!ok) { const sc = await api('POST', '/api/sim/screens', { name: T.screens[k], orientation: ['totem', 'skiosk', 'okiosk'].includes(k) ? 'portrait' : 'landscape' }); REG.screens[k] = { id: sc.id, key: sc.key }; saveReg(); }
  }
  // A screen made in another language takes this language's name, so the lesson and the console say the same.
  for (const k of L.screens.filter(k => k !== 'newtv')) { const cur = sim.screens.find(s => s.id === sid(k)); if (cur && cur.name !== '🧪 ' + T.screens[k]) await api('PUT', '/api/ds/players/' + sid(k), { name: '🧪 ' + T.screens[k] }).catch(() => { }); }
  for (const k of L.playlists) {
    if (!(REG.playlists[k] && D.playlists.some(p => p.id === REG.playlists[k]))) { const n = D.playlists.find(p => LANGS.some(l => p.name === TEXT[l].pl[k].name)); if (n) { REG.playlists[k] = n.id; if (k === 'welcome') REG.media.welcome = n.items?.[0]?.src; else if (n.name !== T.pl[k].name) await api('PUT', '/api/ds/playlists', plBody(k, n.id)); saveReg(); } }
    if (k === 'welcome' && !(REG.media.welcome && D.media?.some?.(m => m.id === REG.media.welcome))) {
      const fd = new FormData(); fd.append('file', await welcomePicture(), 'guide-lobby-welcome.png'); REG.media.welcome = (await api('POST', '/api/media', fd)).id; saveReg();
    }
    const id = REG.playlists[k];
    if (!id || !D.playlists.some(p => p.id === id)) { REG.playlists[k] = (await api('PUT', '/api/ds/playlists', plBody(k))).id; saveReg(); }
    else if (L.setup.reset?.includes(k)) await api('PUT', '/api/ds/playlists', plBody(k, id));
  }
  if (L.setup.advert && !(REG.media.advert && (D.media || []).some(m => m.id === REG.media.advert))) {
    const fd = new FormData(); fd.append('file', await advertPicture(), 'guide-advert.png'); REG.media.advert = (await api('POST', '/api/media', fd)).id; saveReg();
  }
  if (L.setup.editor) await ensureEditor();
  if (L.setup.approval) {
    await restoreApproval(); const ch = await api('GET', '/api/ds/changes'); C.approvalBefore = ch.approval;
    // Requests the guide's editor left from an earlier try are turned down, so the lesson starts with none waiting.
    for (const x of ch.pending.filter(x => x.byId === REG.editor || LANGS.some(l => x.by === TEXT[l].editorName))) await api('POST', `/api/ds/changes/${x.id}/reject`, { note: 'live guide' }).catch(() => { });
  }
  D = await api('GET', '/api/ds');
  const mine = [...Object.values(REG.screens).map(s => s.id), ...REG.made.player], G = T.group;
  // What earlier tries left: Play now, schedule entries and alerts that reach only the guide's screens.
  const GUIDE_GROUPS = LANGS.flatMap(l => [TEXT[l].group, TEXT[l].officeGroup]);
  const onlyMine = x => (x.players.length || x.groups.length) && x.players.every(p => mine.includes(p)) && x.groups.every(g => GUIDE_GROUPS.includes(g));
  for (const e of D.events.filter(onlyMine)) await api('DELETE', '/api/ds/schedule/' + e.id).catch(() => { });
  for (const a of D.alerts.filter(onlyMine)) await api('DELETE', '/api/ds/alerts/' + a.id).catch(() => { });
  for (const k of L.screens.filter(k => k !== 'newtv')) {
    const d = L.setup.defaults[k]; const body = { default: d ? 'playlist:' + REG.playlists[d] : '', groups: L.setup.group?.includes(k) ? [G] : L.setup.group2?.includes(k) ? [T.officeGroup] : [], hours: [] };
    await api('PUT', '/api/ds/players/' + sid(k), body);
  }
  // What an earlier try of a lesson made goes, so the lesson starts clean (and nothing piles up).
  await removeMade();
  saveReg();
  return await api('GET', '/api/ds');
}
// The approvals lesson's editor: a guide account with a new password every time (kept only in this page), used to
// ask for a change as an editor would. Its sign-in never touches this browser's own (credentials are left out).
let EDITOR_PW = null;
async function ensureEditor() {
  const st = await api('GET', '/api/state'); EDITOR_PW = 'Gd-' + crypto.getRandomValues(new Uint32Array(3)).join('').slice(0, 14) + 'aZ9!';
  const ex = (st.users || []).find(u => u.username === 'guide.editor');
  const r = await api('POST', '/api/users', { id: ex?.id, name: T.editorName, username: 'guide.editor', password: EDITOR_PW, role: 'Editor', group: '', sources: null, layouts: null });
  REG.editor = ex?.id || r?.id || (await api('GET', '/api/state')).users.find(u => u.username === 'guide.editor')?.id; saveReg();
}
async function editorChange() {
  if (C.pendingFor('reception')) return;   // already asked ("Show me" after the automatic request)
  if (!(await api('GET', '/api/ds/changes')).approval) return go(L.steps.findIndex(x => x.id === 'on'));   // approval was switched off again: back to switching it on
  const lr = await fetch('/api/login', { method: 'POST', credentials: 'omit', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ username: 'guide.editor', password: EDITOR_PW }) });
  const lj = await lr.json().catch(() => ({})); if (!lj.token) throw new Error(lj.error || T.editorFail);
  const r = await fetch('/api/ds/players/' + sid('reception'), { method: 'PUT', credentials: 'omit', headers: { 'Content-Type': 'application/json', Authorization: 'Bearer ' + lj.token }, body: JSON.stringify({ default: 'playlist:' + REG.playlists.townhall }) });
  const j = await r.json().catch(() => ({})); C.lastChange = j.change || j.id || ''; setTimeout(() => { try { const w = frame.contentWindow; if (w.location.hash === '#signage/approvals') { w.location.hash = '#signage'; setTimeout(() => { w.location.hash = '#signage/approvals'; }, 400); } } catch (e) { } }, 900);   // the Approvals page shows the new request fetch('/api/logout', { method: 'POST', credentials: 'omit', headers: { Authorization: 'Bearer ' + lj.token } }).catch(() => { });
}
// Approval is a setting for the whole server: a lesson that switches it on puts it back as it was, also when the
// learner leaves half way.
async function restoreApproval() {
  if (REG.approvalWas === undefined) return;
  await api('PUT', '/api/ds/approval', { on: REG.approvalWas }).catch(() => { }); delete REG.approvalWas; saveReg();
}
addEventListener('pagehide', () => { if (REG.approvalWas !== undefined) fetch('/api/ds/approval', { method: 'PUT', keepalive: true, credentials: 'same-origin', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ on: REG.approvalWas }) }); });
async function removeMade() {
  const del = { playlist: id => '/api/ds/playlists/' + id, layout: id => '/api/ds/layouts/' + id, kiosk: id => '/api/ds/kiosks/' + id, player: id => '/api/ds/players/' + id, media: id => '/api/sources/' + id,
    user: id => '/api/users/' + id, advertiser: id => '/api/ds/ads/advertisers/' + id, campaign: id => '/api/ds/ads/campaigns/' + id };
  const D = await api('GET', '/api/ds').catch(() => null);
  for (const e of (D?.events || []).filter(e => e.players.some(p => REG.made.player.includes(p)))) await api('DELETE', '/api/ds/schedule/' + e.id).catch(() => { });
  for (const k of ['campaign', 'advertiser', 'user', 'player', 'kiosk', 'layout', 'playlist', 'media']) for (const id of REG.made[k].splice(0)) await api('DELETE', del[k](id)).catch(() => { });
  saveReg();
}
async function tidyUp() {
  const D = await api('GET', '/api/ds').catch(() => null); const mine = Object.values(REG.screens).map(s => s.id);
  mine.push(...REG.made.player);
  const touches = x => x.players.some(p => mine.includes(p)) || LANGS.flatMap(l => [TEXT[l].group, TEXT[l].officeGroup]).some(g => x.groups.includes(g));
  for (const e of (D?.events || []).filter(touches)) await api('DELETE', '/api/ds/schedule/' + e.id).catch(() => { });
  for (const a of (D?.alerts || []).filter(touches)) await api('DELETE', '/api/ds/alerts/' + a.id).catch(() => { });
  for (const s of Object.values(REG.screens)) await api('DELETE', '/api/sim/screens/' + s.id).catch(() => { });
  await removeMade(); await restoreApproval();
  if (REG.editor) { await api('DELETE', '/api/users/' + REG.editor).catch(() => { }); delete REG.editor; }
  for (const id of Object.values(REG.playlists)) await api('DELETE', '/api/ds/playlists/' + id).catch(() => { });
  for (const id of Object.values(REG.media)) await api('DELETE', '/api/sources/' + id).catch(() => { });
  for (const k of ['screens', 'playlists', 'media']) REG[k] = {}; saveReg();
}

// ---------- the 3D room ----------
let scene3d = null, sceneVenue = null, pairing = false;
async function showVenue(v) {
  if (sceneVenue === v && scene3d) return; sceneVenue = v;
  scene3d?.dispose?.(); scene3d = null;
  $('#sceneTag').textContent = fill(T.sceneTag, { venue: T.venues[v] });
  scene3d = await import('./live-scene.js').then(m => m.room($('#scene'), { venue: v, reduced: REDUCED, T })).catch(e => { console.error(e); return null; });
  bindScreens();
}
function bindScreens() {
  if (!scene3d || !sceneVenue) return;
  // The new TV asks the server for a pairing code only while its lesson runs: the server gives one address 5 codes at
  // a time (for 30 minutes), and real screens being added from this PC's network must still get theirs.
  for (const k of VENUE_SCREENS[sceneVenue]) scene3d.screen(k, k === 'newtv' ? (pairing ? '/signage?mem=1' : null) : REG.screens[k] ? '/signage?simkey=' + encodeURIComponent(REG.screens[k].key) : null);
}

// ---------- the console and the spotlight ----------
const frame = $('#console'), spot = $('#spot'), bub = $('#bub'), ptr = $('#ptr'), con = $('#con');
const doc = () => { try { return frame.contentDocument; } catch (e) { return null; } };
const vis = el => !!el && el.isConnected && el.getClientRects().length > 0 && getComputedStyle(el).visibility !== 'hidden';
const OTHER = { '.pnG': '.pnP', '.pnP': '.pnG', '.alPl': '.alG', '.alG': '.alPl', '.evP': '.evG', '.evG': '.evP' };
const C = {   // what lessons see
  q: sel => { const d = doc(); try { return d ? d.querySelector(sel) : null; } catch (e) { return null; } },
  qa: sel => { const d = doc(); try { return d ? [...d.querySelectorAll(sel)] : []; } catch (e) { return []; } },
  vis, hash: () => { try { return frame.contentWindow.location.hash || '#'; } catch (e) { return ''; } },
  sid, pl: k => REG.playlists[k], group: () => T.group, otherBox: b => OTHER[b] || b,
  D: null, plans: {}, plan: k => C.plans[k], start: null, T,
  made: k => C._made[k] || null, L: lang, X: {}, approvalBefore: null, lastChange: '',
  group2: () => T.officeGroup, advert: () => REG.media.advert,
  editorChange: () => editorChange(),
  pendingFor: k => (C.X.changes?.pending || []).find(p => (p.path || '').includes(sid(k))) || null,
  tv: k => { try { return scene3d?.frame?.(k)?.contentDocument || null; } catch (e) { return null; } },
  pairCode: () => (C.tv('newtv')?.getElementById('pcode')?.textContent || '').replace(/\s+/g, ' ').trim(),
  async picture() { const b = await newArrivals(); return new File([b], 'guide-new-arrivals.png', { type: 'image/png' }); },
  upload(input, file) { if (!input) return; const w = frame.contentWindow, dt = new w.DataTransfer(); dt.items.add(new w.File([file], file.name, { type: file.type })); input.files = dt.files; input.dispatchEvent(new w.Event('change', { bubbles: true })); },
  set(el, v) { if (!el) return; const w = frame.contentWindow; const proto = el.tagName === 'SELECT' ? w.HTMLSelectElement.prototype : el.tagName === 'TEXTAREA' ? w.HTMLTextAreaElement.prototype : w.HTMLInputElement.prototype; Object.getOwnPropertyDescriptor(proto, 'value').set.call(el, v); el.dispatchEvent(new w.Event('input', { bubbles: true })); el.dispatchEvent(new w.Event('change', { bubbles: true })); },
  click(el) { el?.click(); },
};
function place(el, text) {
  if (!vis(el)) { spot.style.display = bub.style.display = 'none'; return; }
  let r = el.getBoundingClientRect(); const pad = 6;
  if (r.bottom < 0 || r.top > frame.clientHeight || r.left < 0 || r.right > frame.clientWidth) { el.scrollIntoView({ block: 'center', inline: 'center' }); r = el.getBoundingClientRect(); }   // 31 Dec 2026: also sideways (a layout tab past the edge of the tab row was not pointed at)
  Object.assign(spot.style, { display: 'block', left: r.left - pad + 'px', top: r.top - pad + 'px', width: r.width + pad * 2 + 'px', height: r.height + pad * 2 + 'px' });
  spot.classList.toggle('pulse', !REDUCED);
  if (text) {
    bub.textContent = text; bub.style.display = 'block'; const bw = bub.offsetWidth, bh = bub.offsetHeight;
    let top = r.bottom + 14; if (top + bh > con.clientHeight - 8) top = r.top - bh - 14;
    const left = Math.min(Math.max(8, r.left + r.width / 2 - bw / 2), con.clientWidth - bw - 8);
    Object.assign(bub.style, { left: left + 'px', top: Math.max(8, top) + 'px' });
  } else bub.style.display = 'none';
}
async function pointAndDo(el, act) {
  if (el) {
    { const q = el.getBoundingClientRect(); if (q.bottom < 0 || q.top > frame.clientHeight || q.left < 0 || q.right > frame.clientWidth) el.scrollIntoView({ block: 'center', inline: 'center' }); }
    const r = el.getBoundingClientRect(); ptr.style.display = 'block';
    if (!ptr.style.left) Object.assign(ptr.style, { left: con.clientWidth / 2 + 'px', top: con.clientHeight - 40 + 'px' });
    await sleep(30); Object.assign(ptr.style, { left: r.left + Math.min(r.width / 2, 40) + 'px', top: r.top + r.height / 2 + 'px' });
    await sleep(REDUCED ? 100 : 1000);
  }
  try { await act(); } catch (e) { console.error(e); }
  await sleep(400); ptr.style.display = 'none';
}

// ---------- the panel ----------
let L = null, LT = null, step = -1, busy = false, stepAt = 0, quizOk = false, view = 'list';
const lessonNo = l => LESSONS.indexOf(l) + 1;
function venueBar(active) {
  $('#venues').innerHTML = VENUE_ORDER.map(v => { const ls = LESSONS.filter(l => l.venue === v), n = ls.filter(l => DONE()[l.id]).length;
    return `<button type="button" class="venue${v === active ? ' on' : ''}" data-v="${v}">${{ lobby: '🏨', restaurant: '🍽️', retail: '🛍️', office: '🏢', admin: '🗄️' }[v]} ${esc(T.venues[v])} <small>${n}/${ls.length}</small></button>`; }).join('');
  $('#venues').querySelectorAll('button').forEach(b => b.onclick = () => { if (busy) return; stopLesson(); listVenue(b.dataset.v); });
}
function certBox() {
  const n = Object.keys(DONE()).filter(k => LESSONS.some(l => l.id === k)).length, of = LESSONS.length;
  return `<div class="cert">🎓 ${esc(fill(T.cert, { n, of }))}<div class="bar"><i style="width:${Math.round(n / of * 100)}%"></i></div>${n >= of ? `<button class="b1" id="certGo" type="button" style="margin-top:10px">${esc(T.certGet)}</button>` : ''}</div>`;
}
function wireCert() { const b = $('#certGo'); if (b) b.onclick = certificate; }
function listVenue(v) {
  view = 'list'; L = null; step = -1; pairing = false; bindScreens(); venueBar(v); showVenue(v);
  const ls = LESSONS.filter(l => l.venue === v);
  $('#lesson').innerHTML = `<div class="kick">${esc(T.venues[v])}</div><h1>${esc(T.pick)}</h1>
    <div class="lessons">${ls.map(l => { const t = T.lessons[l.id]; return `<button type="button" class="lcard${DONE()[l.id] ? ' ok' : ''}" data-l="${l.id}"><span class="ln">${DONE()[l.id] ? '✓' : lessonNo(l)}</span><span><b>${esc(t.title)}</b><small>${esc(fill(T.lessonN, { n: lessonNo(l) }))} · ${esc(fill(T.minutes, { m: t.min }))}</small></span></button>`; }).join('')}</div>
    <p class="note">${esc(T.safe)}</p>${certBox()}<div class="acts"><button class="b2" id="tidy" type="button">🧹 ${esc(T.tidy)}</button></div><p class="note" id="tidyMsg"></p>`;
  $('#lesson').querySelectorAll('.lcard').forEach(b => b.onclick = () => intro(LESSONS.find(l => l.id === b.dataset.l)));
  $('#tidy').onclick = async () => { $('#tidy').disabled = true; busy = true; await tidyUp(); busy = false; bindScreens(); $('#tidyMsg').textContent = T.tidied; };
  wireCert(); store.set('hsLiveVenue', v);
}
function intro(l) {
  L = l; LT = T.lessons[l.id]; step = -1; view = 'intro'; if (pairing) { pairing = false; bindScreens(); } venueBar(l.venue); showVenue(l.venue);
  $('#lesson').innerHTML = `<button class="back2" id="toList" type="button">← ${esc(T.all)}</button><div class="kick">${esc(fill(T.lessonN, { n: lessonNo(l) }))} · ${esc(T.venues[l.venue])}</div><h1>${esc(LT.title)}</h1>
    <div class="say">${esc(LT.intro)}</div><div class="acts"><button class="b1" id="go" type="button">${esc(T.start)}</button></div><p class="note">${esc(T.safe)}</p>`;
  $('#toList').onclick = () => listVenue(l.venue);
  $('#go').onclick = begin; say(LT.intro, L.id + '.intro');
}
const stepText = s => LT.steps[s.id] || T.common[s.id] || T.common.confirm;
function drawStep() {
  const s = L.steps[step], st = stepText(s);
  $('#lesson').innerHTML = `<button class="back2" id="toList" type="button">← ${esc(T.all)}</button><div class="kick">${esc(fill(T.lessonN, { n: lessonNo(L) }))} · ${esc(T.venues[L.venue])}</div><h1>${esc(LT.title)}</h1>
    <ol class="steps">${L.steps.map((x, i) => `<li class="${i < step ? 'done' : i === step ? 'now' : ''}"><span class="n">${i < step ? '✓' : i + 1}</span><span>${esc(stepText(x).short)}</span></li>`).join('')}</ol>
    <div class="say" id="sayBox">${esc(st.say)}</div>
    <div class="acts">${s.show ? `<button class="b1" id="show" type="button">▶ ${esc(T.showMe)}</button><button class="b2" id="try" type="button">✋ ${esc(T.letMe)}</button>` : ''}${s.manual ? `<button class="b1" id="manual" type="button">${esc(T.gotIt)} →</button>` : ''}<button class="b2" id="rep" type="button">🔁 ${esc(T.repeat)}</button></div>`;
  $('#toList').onclick = () => { stopLesson(); listVenue(L.venue); };
  $('#rep').onclick = () => say(st.say, stepKey(L, s));
  if ($('#show')) $('#show').onclick = async () => { const el = s.target?.(C); if (busy) return; if (s.target && !el) return say(T.tryTip); busy = true; await pointAndDo(el, () => s.show(C, el)); busy = false; };
  if (s.view && !s.target) scene3d?.view(s.view);
  if ($('#try')) $('#try').onclick = () => say(T.tryTip);
  if ($('#manual')) $('#manual').onclick = () => go(step + 1);
}
function finish() {
  view = 'done'; if (L.setup.approval) restoreApproval(); spot.style.display = bub.style.display = 'none'; scene3d?.view(L.final || 'wide');
  const q = LT.quiz, idx = LESSONS.indexOf(L), nextL = LESSONS[idx + 1];
  $('#lesson').innerHTML = `<button class="back2" id="toList" type="button">← ${esc(T.all)}</button><div class="kick">${esc(fill(T.lessonN, { n: lessonNo(L) }))} · ${esc(T.venues[L.venue])}</div><h1>${esc(T.wellDone)}</h1><div class="say">${esc(LT.done)}</div>
    <div class="quiz" id="quiz"><b>${esc(q.q)}</b>${q.a.map((a, i) => `<button type="button" data-i="${i}">${esc(a)}</button>`).join('')}</div><div id="qr" class="note"></div>
    ${certBox()}<div class="acts"><button class="b2" id="again" type="button">↺ ${esc(T.again)}</button>${nextL ? `<button class="b1" id="nextL" type="button">${esc(T.next)} →</button>` : ''}</div>`;
  $('#toList').onclick = () => listVenue(L.venue);
  $('#quiz').querySelectorAll('button').forEach(b => b.onclick = () => {
    const i = +b.dataset.i; b.classList.add(i === q.right ? 'right' : 'wrong'); $('#qr').textContent = i === q.right ? q.yes : q.no;
    if (i === q.right && !quizOk) { quizOk = true; const p = DONE(); p[L.id] = true; store.set('hsLiveDone', p); venueBar(L.venue); setTimeout(() => { const box = $('#lesson .cert'); if (box) { box.outerHTML = certBox(); wireCert(); } }, 300); }
  });
  $('#again').onclick = () => intro(L);
  if (nextL) $('#nextL').onclick = () => intro(nextL);
  wireCert(); say(LT.done, L.id + '.done');
}
function go(i) {
  step = i; stepAt = Date.now(); needLost = 0;
  if (step >= L.steps.length) return finish();
  drawStep(); const s = L.steps[step]; say(stepText(s).say, stepKey(L, s));
  if (s.view) scene3d?.view(s.view);
  if (s.auto) { const me = step; setTimeout(async () => { if (step !== me) return; busy = true; try { await s.auto(C); } catch (e) { const b = $('#sayBox'); if (b) b.textContent = e.message; } busy = false; }, 2500); }
  if (s.id === 'on' && L.setup.approval && REG.approvalWas === undefined) { REG.approvalWas = C.approvalBefore; saveReg(); }
}
function stopLesson() { if (L?.setup?.approval) restoreApproval(); step = -1; spot.style.display = bub.style.display = 'none'; window.speechSynthesis?.cancel(); voStop(); }
async function begin() {
  $('#go').disabled = true; busy = true; quizOk = false;
  try { C.D = await setUp(L); } catch (e) { busy = false; $('#go').disabled = false; return gate(e); }
  C.start = { playlist: new Set(C.D.playlists.map(p => p.id)), layout: new Set((C.D.layouts || []).map(p => p.id)), kiosk: new Set((C.D.kiosks || []).map(p => p.id)), player: new Set(C.D.players.map(p => p.id)), media: new Set((C.D.media || []).map(p => p.id)) };
  C.X = await pollExtra(L); C.lastChange = '';
  const ex = { user: (C.X.state?.users || []), advertiser: (C.X.ads?.advertisers || []), campaign: (C.X.ads?.campaigns || []) };
  for (const k of Object.keys(ex)) C.start[k] = new Set(ex[k].map(x => x.id));
  C._made = {}; C.plans = {};
  pairing = L.screens.includes('newtv'); bindScreens(); scene3d?.view('wide');
  await new Promise(r => { frame.onload = r; frame.src = '/?lang=' + lang + '#signage'; setTimeout(r, 8000); });
  busy = false; view = 'lesson'; go(0);
}
function gate(e) {
  const signIn = e.status === 401 || e.status === 403;
  $('#gT').textContent = signIn ? T.gate.title : T.gate.errTitle; $('#gP').textContent = signIn ? T.gate.text : e.message;
  $('#gA').textContent = T.gate.btn; $('#gA').href = '/'; $('#gate').style.display = 'grid';
}

// ---------- the certificate ----------
function certificate() {
  const box = document.createElement('div'); box.className = 'certwin';
  box.innerHTML = `<div class="certform"><label>${esc(T.certName)}<input id="cn" maxlength="60" value="${esc(store.get('hsLiveName') || '')}"></label><div class="acts"><button class="b1" id="cmk" type="button">${esc(T.certMake)}</button><button class="b2" id="ccl" type="button">${esc(T.certClose)}</button></div></div><div id="cpaper"></div>`;
  document.body.appendChild(box);
  $('#ccl').onclick = () => box.remove();
  $('#cmk').onclick = () => {
    const name = $('#cn').value.trim(); if (!name) return $('#cn').focus(); store.set('hsLiveName', name);
    const d = new Date().toLocaleDateString(lang === 'zh' ? 'zh-CN' : lang === 'ar' ? 'ar' : 'en-GB', { year: 'numeric', month: 'long', day: 'numeric' });
    $('#cpaper').innerHTML = `<div class="paper"><img src="img/mark.png" alt=""><div class="ct">${esc(T.certTitle)}</div><div class="cn">${esc(name)}</div><div class="cl">${esc(T.certLine)}</div><div class="cc">${esc(T.certCourse)}</div><div class="cs">${esc(T.certSkills)}</div><div class="cd">${esc(T.certDate)}: ${esc(d)}</div><div class="cb">Hipersign</div></div><div class="acts"><button class="b1" id="cpr" type="button">🖨 ${esc(T.certPrint)}</button></div>`;
    $('#cpr').onclick = () => window.print();
  };
}

// ---------- the loop: where the next button is, and whether the step is done ----------
let polling = false, lastPoll = 0, needLost = 0;
async function pollExtra(l) {
  const X = {}, urls = { state: '/api/state', changes: '/api/ds/changes', ads: '/api/ds/ads' };
  await Promise.all((l.poll || []).map(async k => { X[k] = await api('GET', urls[k]).catch(() => C.X?.[k]); }));
  return X;
}
async function poll() {
  if (polling || !L) return; polling = true;
  try {
    C.D = await api('GET', '/api/ds');
    // What the learner made in this lesson (a playlist, layout, kiosk, an added screen, uploaded pictures): noted, so
    // the next try and "Tidy up" remove it.
    Object.assign(C.X, await pollExtra(L));
    const lists = { playlist: C.D.playlists, layout: C.D.layouts || [], kiosk: C.D.kiosks || [], player: C.D.players, media: C.D.media || [], user: C.X.state?.users || [], advertiser: C.X.ads?.advertisers || [], campaign: C.X.ads?.campaigns || [] };
    for (const k of MADE.filter(k => (L.makes || []).includes(k))) for (const x of lists[k]) if (!C.start[k].has(x.id) && !REG.made[k].includes(x.id) && !Object.values(REG.playlists).includes(x.id) && !Object.values(REG.media).includes(x.id) && !Object.values(REG.screens).some(s => s.id === x.id) && x.id !== REG.editor) { REG.made[k].push(x.id); saveReg(); if (!C._made[k]) C._made[k] = x.id; }
    await Promise.all(L.screens.filter(k => k !== 'newtv').map(async k => { C.plans[k] = await api('GET', `/api/ds/players/${sid(k)}/plan`).catch(() => C.plans[k]); }));
  } catch (e) { } finally { polling = false; lastPoll = Date.now(); }
}
setInterval(() => {
  if (view !== 'lesson' || !L || step < 0 || step >= L.steps.length || busy) return;
  const s = L.steps[step];
  if (Date.now() - lastPoll > 1200) poll();
  if (s.done(C)) { needLost = 0; return go(step + 1); }
  // The window was closed: back to the step that opens it. Not at once: after a press, the server may need a moment
  // to say the step is done (the window closes first).
  if (s.need && !s.need(C) && step > 0) {
    if (!needLost) needLost = Date.now();
    if (Date.now() - needLost > 3500) { needLost = 0; let j = step - 1; while (j > 0 && L.steps[j].need && !L.steps[j].need(C)) j--; return go(j); }
    return;
  }
  needLost = 0;
  if (s.wait && Date.now() - stepAt > s.wait && !voPlaying()) return go(step + 1);   // and the voice has finished
  if (s.optional && !vis(s.target?.(C)) && Date.now() - stepAt > 2000) return go(step + 1);   // not on this server (a card it does not have)
  if (s.target) place(s.target(C), stepText(s).bubble + (s.tip ? ' · ' + s.tip(C) : ''));   // 30 Dec 2026: the times to set, on the screen's clock else spot.style.display = bub.style.display = 'none';
}, 400);
addEventListener('resize', () => scene3d?.resize());

// Who is here: a signed-in administrator can start; anyone else is asked to sign in first.
api('GET', '/api/sim').then(() => { }, e => { if (e.status === 401 || e.status === 403) gate(e); });
const startL = new URLSearchParams(location.search).get('lesson');
if (startL && LESSONS.some(l => l.id === startL)) intro(LESSONS.find(l => l.id === startL)); else listVenue(VENUE_ORDER.includes(store.get('hsLiveVenue')) ? store.get('hsLiveVenue') : 'lobby');
window.LIVE = { C, LESSONS, REG, go: i => go(i), get step() { return step; }, get view() { return view; } };
window.LIVE_READY = true;
