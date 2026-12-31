// 28 Dec 2026: the Net Pro live guide. Hands-on lessons in three places (the IT desk, daily jobs, the settings): below,
// Net Pro's real pages (/); above, a 3D IT room whose big wall screen is Net Pro's real wall screen page (/wall/{token}),
// so it shows exactly what the network does. A lesson panel points at the next button, checks that each step was really
// done (in the page, or on the server), and can do a step itself ("Show me"). The lessons only look, or work on the
// guide's own things (a device and a block on documentation addresses, a report, planned work for tomorrow night) and
// remove them again; "Tidy up" removes anything left. A quiz after each lesson counts towards the certificate. English,
// Arabic (right to left) and Simplified Chinese. It runs inside Net Pro (its Help page); the same engine as the Queue Pro
// live guide.
import { TEXT } from './live-text.js';
import { LESSONS, ROOM_ORDER, GUIDE_IP, GUIDE_BLOCK, gdev, gblock, gmaint } from './live-lessons.js';

const $ = s => document.querySelector(s);
const LANGS = ['en', 'ar', 'zh'];
const lang = (() => {
  let q = null, s = null; try { q = new URLSearchParams(location.search).get('lang'); } catch (e) { }
  try { s = localStorage.getItem('np.lang'); } catch (e) { }
  const n = (navigator.language || '').slice(0, 2).toLowerCase();
  return [q, s, n].find(l => LANGS.includes(l)) || 'en';
})();
const T = TEXT[lang];
document.documentElement.lang = lang === 'zh' ? 'zh-CN' : lang; document.documentElement.dir = lang === 'ar' ? 'rtl' : 'ltr';
document.title = 'Hipersign Net Pro · ' + T.title;
$('#tSub').textContent = T.title; $('#tVoice').textContent = T.voice; $('#tBack').textContent = T.back; $('#lang').value = lang;
$('#lang').onchange = e => { try { localStorage.setItem('np.lang', e.target.value); } catch (er) { } const u = new URL(location.href); u.searchParams.set('lang', e.target.value); location.href = u.href; };
const esc = s => String(s ?? '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
const fill = (s, o) => s.replace(/\{(\w+)\}/g, (m, k) => o[k] ?? m);
const sleep = ms => new Promise(r => setTimeout(r, ms));
const REDUCED = matchMedia('(prefers-reduced-motion: reduce)').matches;
const store = { get(k) { try { return JSON.parse(localStorage.getItem(k) || 'null'); } catch (e) { return null; } }, set(k, v) { try { localStorage.setItem(k, JSON.stringify(v)); } catch (e) { } } };

async function api(method, url, body, opt = {}) {
  const h = { 'X-NetPro': '1', 'X-Lang': lang }; if (body !== undefined) h['Content-Type'] = 'application/json';   // Net Pro accepts a change only with its own header
  const r = await fetch(url, { method, credentials: 'same-origin', headers: h, body: body === undefined ? undefined : JSON.stringify(body) });
  const ct = r.headers.get('content-type') || ''; const d = ct.includes('json') ? await r.json() : null;
  if (!r.ok) { const e = new Error((d && d.error) || 'HTTP ' + r.status); e.status = r.status; throw e; }
  return d;
}

// ---------- voice (a female voice of the lesson's language; captions always) ----------
let voiceOn = store.get('hsLiveVoice') !== false;
const vbtn = $('#voice'); const vset = () => { vbtn.setAttribute('aria-pressed', voiceOn); vbtn.firstChild.textContent = voiceOn ? '🔊 ' : '🔇 '; }; vset();
vbtn.onclick = () => { voiceOn = !voiceOn; store.set('hsLiveVoice', voiceOn); vset(); if (!voiceOn) window.speechSynthesis?.cancel(); };
const FEMALE = /female|woman|zira|aria|jenny|sonia|libby|samantha|victoria|karen|moira|tessa|fiona|serena|hoda|salma|zariyah|amira|laila|mariam|huihui|xiaoxiao|xiaoyi|yaoyao|ting-?ting|mei-?jia|lili|google (uk english female|us english)/i;
const MALE = /\bmale\b|david|mark|guy|ryan|george|daniel|alex|fred|naayf|hamed|kangkang|yunxi|yunyang/i;
function pickVoice() {
  const vs = (window.speechSynthesis && speechSynthesis.getVoices()) || []; const mine = vs.filter(v => v.lang.toLowerCase().startsWith(lang));
  return mine.find(v => FEMALE.test(v.name)) || mine.find(v => !MALE.test(v.name)) || mine[0] || null;
}
let capTimer = 0;
function say(text) {
  const cap = $('#cap'); cap.textContent = text; cap.style.display = 'block'; clearTimeout(capTimer);
  capTimer = setTimeout(() => cap.style.display = 'none', Math.max(4000, text.length * 75));
  if (!voiceOn || !window.speechSynthesis) return;
  speechSynthesis.cancel(); const u = new SpeechSynthesisUtterance(text); const v = pickVoice();
  if (v) u.voice = v; u.lang = { en: 'en-GB', ar: 'ar-SA', zh: 'zh-CN' }[lang]; u.rate = lang === 'zh' ? 0.95 : 1; u.pitch = 1.05;
  speechSynthesis.speak(u);
}

// ---------- the guide's own things on Net Pro, and what the lessons check on the server ----------
const KEY = 'hsNetLive1';
const DONE = () => store.get('hsNetLiveDone') || {};
const LI = { en: 0, ar: 1, zh: 2 }[lang];
let WALL = '';   // the wall screen's link (administrators only)
async function load(what) {
  if (what === 'dev') C.D = await api('GET', '/api/devices');
  if (what === 'blk') C.B = await api('GET', '/api/blocks');
  if (what === 'rep') C.R = await api('GET', '/api/reports');
  if (what === 'set') { try { C.S = await api('GET', '/api/settings'); WALL = C.S?.settings?.wall || ''; } catch (e) { C.S = null; } }
}
const guideMaintNames = () => Object.values(TEXT).map(t => t.maint);
async function clean(what) {   // removes what a lesson (in any language) left behind
  if (!what || what === 'device') { await load('dev'); for (const d of (C.D || []).filter(d => d.ip === GUIDE_IP)) await api('DELETE', '/api/devices/' + d.id).catch(() => { }); }
  if (!what || what === 'block') { await load('blk'); for (const b of (C.B?.blocks || []).filter(b => b.ip === GUIDE_BLOCK && (b.status === 'active' || b.status === 'refused' || b.status === 'suggested'))) await api('POST', `/api/blocks/${b.id}/release`, {}).catch(() => { }); }
  if (!what || what === 'maint') { await load('set'); for (const m of (C.S?.maint || []).filter(m => guideMaintNames().includes(m.name))) await api('DELETE', '/api/maint/' + m.id).catch(() => { }); }
  if (!what) { await load('rep'); const mine = store.get('hsNetLiveReps') || []; for (const r of (C.R || []).filter(r => mine.includes(r.id))) await api('DELETE', '/api/reports/' + r.id).catch(() => { }); store.set('hsNetLiveReps', []); }
}
async function setUp(L) {
  C.me = await api('GET', '/api/me');   // signed in
  if (L.room === 'admin' && C.me.role !== 'admin') { const e = new Error(T.gate.adminText); e.status = 403; throw e; }
  if (L.room === 'jobs' && C.me.role === 'viewer') { const e = new Error(T.gate.operatorText); e.status = 403; throw e; }
  if (L.setup.clean) await clean(L.setup.clean);
  await Promise.all(['dev', 'blk', 'rep'].map(load)); if (C.me.role === 'admin') await load('set');
  C.start = { reps: new Set((C.R || []).map(r => r.id)), blockSeen: false, repSeen: false, maintSeen: false };
}
async function tidyUp() { try { await clean(); } catch (e) { } }

// ---------- the 3D IT room ----------
let scene3d = null, sceneRoom = null;
async function showRoom(r, force) {
  if (sceneRoom === r && scene3d && !force) return; sceneRoom = r;
  scene3d?.dispose?.(); scene3d = null;
  $('#sceneTag').textContent = fill(T.sceneTag, { room: T.rooms[r] });
  if (!WALL) { try { await load('set'); } catch (e) { } }
  scene3d = await import('./live-scene.js').then(m => m.room($('#scene'), { room: r, wall: WALL ? '/wall/' + encodeURIComponent(WALL) : '', reduced: REDUCED, T })).catch(e => { console.error(e); return null; });
}

// ---------- Net Pro's page and the spotlight ----------
const frame = $('#console'), spot = $('#spot'), bub = $('#bub'), ptr = $('#ptr'), con = $('#con');
const doc = () => { try { return frame.contentDocument; } catch (e) { return null; } };
const vis = el => !!el && el.isConnected && el.getClientRects().length > 0 && getComputedStyle(el).visibility !== 'hidden';
const C = {   // what lessons see
  q: sel => { const d = doc(); try { return d && sel ? d.querySelector(sel) : null; } catch (e) { return null; } },
  qa: sel => { const d = doc(); try { return d ? [...d.querySelectorAll(sel)] : []; } catch (e) { return []; } },
  vis, hash: () => { try { return frame.contentWindow.location.hash || '#'; } catch (e) { return ''; } },
  S: null, D: null, B: null, R: null, me: null, start: {}, T, TX: TEXT, L: lang, LI,
  newRep: () => ((C.R || []).find(r => !C.start.reps?.has(r.id)) || {}).id || '',
  night: h => { const d = new Date(Date.now() + 864e5), p = n => String(n).padStart(2, '0'); return `${d.getFullYear()}-${p(d.getMonth() + 1)}-${p(d.getDate())}T${p(h)}:00`; },   // tomorrow at h o'clock, for planned work that mutes nothing today
  set(el, v) { if (!el) return; const w = frame.contentWindow; try { el.focus({ preventScroll: true }); } catch (e) {} const proto = el.tagName === 'SELECT' ? w.HTMLSelectElement.prototype : el.tagName === 'TEXTAREA' ? w.HTMLTextAreaElement.prototype : w.HTMLInputElement.prototype; Object.getOwnPropertyDescriptor(proto, 'value').set.call(el, v); el.dispatchEvent(new w.Event('input', { bubbles: true })); el.dispatchEvent(new w.Event('change', { bubbles: true })); },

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
const ICON = { desk: '🖥️', jobs: '🧰', admin: '⚙️' };
function roomBar(active) {
  $('#venues').innerHTML = ROOM_ORDER.map(v => { const ls = LESSONS.filter(l => l.room === v), n = ls.filter(l => DONE()[l.id]).length;
    return `<button type="button" class="venue${v === active ? ' on' : ''}" data-v="${v}">${ICON[v]} ${esc(T.rooms[v])} <small>${n}/${ls.length}</small></button>`; }).join('');
  $('#venues').querySelectorAll('button').forEach(b => b.onclick = () => { if (busy) return; stopLesson(); listRoom(b.dataset.v); });
}
function certBox() {
  const n = Object.keys(DONE()).filter(k => LESSONS.some(l => l.id === k)).length, of = LESSONS.length;
  return `<div class="cert">🎓 ${esc(fill(T.cert, { n, of }))}<div class="bar"><i style="width:${Math.round(n / of * 100)}%"></i></div>${n >= of ? `<button class="b1" id="certGo" type="button" style="margin-top:10px">${esc(T.certGet)}</button>` : ''}</div>`;
}
function wireCert() { const b = $('#certGo'); if (b) b.onclick = certificate; }
function listRoom(v) {
  view = 'list'; L = null; step = -1; roomBar(v); showRoom(v);
  const ls = LESSONS.filter(l => l.room === v);
  $('#lesson').innerHTML = `<div class="kick">${esc(T.rooms[v])}</div><h1>${esc(T.pick)}</h1>
    <div class="lessons">${ls.map(l => { const t = T.lessons[l.id]; return `<button type="button" class="lcard${DONE()[l.id] ? ' ok' : ''}" data-l="${l.id}"><span class="ln">${DONE()[l.id] ? '✓' : lessonNo(l)}</span><span><b>${esc(t.title)}</b><small>${esc(fill(T.lessonN, { n: lessonNo(l) }))} · ${esc(fill(T.minutes, { m: t.min }))}</small></span></button>`; }).join('')}</div>
    <p class="note">${esc(T.safe)}</p>${certBox()}<div class="acts"><button class="b2" id="tidy" type="button">🧹 ${esc(T.tidy)}</button></div><p class="note" id="tidyMsg"></p>`;
  $('#lesson').querySelectorAll('.lcard').forEach(b => b.onclick = () => intro(LESSONS.find(l => l.id === b.dataset.l)));
  $('#tidy').onclick = async () => { $('#tidy').disabled = true; busy = true; await tidyUp(); busy = false; $('#tidyMsg').textContent = T.tidied; showRoom(v, true); };
  wireCert(); store.set('hsNetLiveRoom', v);
}
function intro(l) {
  L = l; LT = T.lessons[l.id]; step = -1; view = 'intro'; roomBar(l.room); showRoom(l.room);
  $('#lesson').innerHTML = `<button class="back2" id="toList" type="button">← ${esc(T.all)}</button><div class="kick">${esc(fill(T.lessonN, { n: lessonNo(l) }))} · ${esc(T.rooms[l.room])}</div><h1>${esc(LT.title)}</h1>
    <div class="say">${esc(LT.intro)}</div><div class="acts"><button class="b1" id="go" type="button">${esc(T.start)}</button></div><p class="note">${esc(T.safe)}</p>`;
  $('#toList').onclick = () => listRoom(l.room);
  $('#go').onclick = begin; say(LT.intro);
}
const stepText = s => LT.steps[s.id] || T.common[s.id] || { short: s.id, say: '', bubble: '' };
function drawStep() {
  const s = L.steps[step], st = stepText(s);
  $('#lesson').innerHTML = `<button class="back2" id="toList" type="button">← ${esc(T.all)}</button><div class="kick">${esc(fill(T.lessonN, { n: lessonNo(L) }))} · ${esc(T.rooms[L.room])}</div><h1>${esc(LT.title)}</h1>
    <ol class="steps">${L.steps.map((x, i) => `<li class="${i < step ? 'done' : i === step ? 'now' : ''}"><span class="n">${i < step ? '✓' : i + 1}</span><span>${esc(stepText(x).short)}</span></li>`).join('')}</ol>
    <div class="say" id="sayBox">${esc(st.say)}</div>
    <div class="acts">${s.show ? `<button class="b1" id="show" type="button">▶ ${esc(T.showMe)}</button><button class="b2" id="try" type="button">✋ ${esc(T.letMe)}</button>` : ''}${s.manual ? `<button class="b1" id="manual" type="button">${esc(T.gotIt)} →</button>` : ''}<button class="b2" id="rep" type="button">🔁 ${esc(T.repeat)}</button></div>`;
  $('#toList').onclick = () => { stopLesson(); listRoom(L.room); };
  $('#rep').onclick = () => say(st.say);
  if ($('#show')) $('#show').onclick = async () => { const el = s.target?.(C); if (busy) return; if (s.target && !el) return say(T.tryTip); busy = true; await pointAndDo(el, () => { const now = s.target?.(C); s.show(C, now && now.isConnected ? now : el); }); busy = false; };   // the element again: the page may have drawn it anew meanwhile
  if ($('#try')) $('#try').onclick = () => say(T.tryTip);
  if ($('#manual')) $('#manual').onclick = () => go(step + 1);
}
function finish() {
  view = 'done'; spot.style.display = bub.style.display = 'none'; scene3d?.view(L.final || 'wide');
  const q = LT.quiz, idx = LESSONS.indexOf(L), nextL = LESSONS[idx + 1];
  $('#lesson').innerHTML = `<button class="back2" id="toList" type="button">← ${esc(T.all)}</button><div class="kick">${esc(fill(T.lessonN, { n: lessonNo(L) }))} · ${esc(T.rooms[L.room])}</div><h1>${esc(T.wellDone)}</h1><div class="say">${esc(LT.done)}</div>
    <div class="quiz" id="quiz"><b>${esc(q.q)}</b>${q.a.map((a, i) => `<button type="button" data-i="${i}">${esc(a)}</button>`).join('')}</div><div id="qr" class="note"></div>
    ${certBox()}<div class="acts"><button class="b2" id="again" type="button">↺ ${esc(T.again)}</button>${nextL ? `<button class="b1" id="nextL" type="button">${esc(T.next)} →</button>` : ''}</div>`;
  $('#toList').onclick = () => listRoom(L.room);
  $('#quiz').querySelectorAll('button').forEach(b => b.onclick = () => {
    const i = +b.dataset.i; b.classList.add(i === q.right ? 'right' : 'wrong'); $('#qr').textContent = i === q.right ? q.yes : q.no;
    if (i === q.right && !quizOk) { quizOk = true; const p = DONE(); p[L.id] = true; store.set('hsNetLiveDone', p); roomBar(L.room); setTimeout(() => { const box = $('#lesson .cert'); if (box) { box.outerHTML = certBox(); wireCert(); } }, 300); }
  });
  $('#again').onclick = () => intro(L);
  if (nextL) $('#nextL').onclick = () => intro(nextL);
  wireCert(); say(LT.done);
}
function go(i) {
  step = i; stepAt = Date.now(); needLost = 0;
  if (step >= L.steps.length) return finish();
  drawStep(); const s = L.steps[step]; say(stepText(s).say);
  if (s.view) scene3d?.view(s.view);
}
function stopLesson() { step = -1; spot.style.display = bub.style.display = 'none'; window.speechSynthesis?.cancel(); }
async function begin() {
  $('#go').disabled = true; busy = true; quizOk = false;
  try { await setUp(L); } catch (e) { busy = false; $('#go').disabled = false; return gate(e); }
  await showRoom(L.room, true); scene3d?.view('wide');
  try { localStorage.setItem('np.lang', lang); } catch (e) { }   // Net Pro's pages in the lesson's language
  await new Promise(r => { frame.onload = r; frame.src = '/?guide=1#' + (L.setup.hash || 'overview'); setTimeout(r, 8000); });
  await sleep(1500);
  busy = false; view = 'lesson'; go(0);
}
function gate(e, notHere) {
  const signIn = e && (e.status === 401 || (e.status === 403 && !e.message.includes(' ')));
  $('#gT').textContent = notHere ? T.gate.hereTitle : signIn ? T.gate.title : T.gate.errTitle;
  $('#gP').textContent = notHere ? T.gate.hereText : signIn ? T.gate.text : e.message;
  $('#gA').textContent = notHere ? T.gate.guide : T.gate.btn; $('#gA').href = notHere ? '../?p=net' : '/'; $('#gate').style.display = 'grid';
  const g2 = $('#gB'); g2.hidden = true;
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
    $('#cpaper').innerHTML = `<div class="paper"><img src="../brand/hipersign-logo.svg" alt="Hipersign" style="width:220px"><div class="ct">${esc(T.certTitle)}</div><div class="cn">${esc(name)}</div><div class="cl">${esc(fill(T.certLine, { n: LESSONS.length }))}</div><div class="cc">${esc(T.certCourse)}</div><div class="cs">${esc(T.certSkills)}</div><div class="cd">${esc(T.certDate)}: ${esc(d)}</div><div class="cb">HIPERSIGN</div></div><div class="acts"><button class="b1" id="cpr" type="button">🖨 ${esc(T.certPrint)}</button></div>`;
    $('#cpr').onclick = () => window.print();
  };
}

// ---------- the loop: where the next button is, and whether the step is done ----------
let polling = false, lastPoll = 0, needLost = 0;
async function poll() {
  if (polling || !L) return; polling = true;
  try {
    const want = { device: ['dev'], block: ['blk'], report: ['rep'], maint: ['set'] }[L.id] || [];
    await Promise.all(want.map(load));
    if (gblock(C)) C.start.blockSeen = true;
    if (C.newRep()) { C.start.repSeen = true; const mine = store.get('hsNetLiveReps') || []; if (!mine.includes(C.newRep())) store.set('hsNetLiveReps', [...mine, C.newRep()]); }
    if (gmaint(C)) C.start.maintSeen = true;
  } catch (e) { } finally { polling = false; lastPoll = Date.now(); }
}
setInterval(() => {
  if (view !== 'lesson' || !L || step < 0 || step >= L.steps.length || busy) return;
  const s = L.steps[step];
  if (Date.now() - lastPoll > 1200) poll();
  if (s.done(C)) { needLost = 0; return go(step + 1); }
  // The window was closed: back to the step that opens it, after a moment (the server may need it to say the step is done).
  if (s.need && !s.need(C) && step > 0) {
    if (!needLost) needLost = Date.now();
    if (Date.now() - needLost > 3500) { needLost = 0; let j = step - 1; while (j > 0 && L.steps[j].need && !L.steps[j].need(C)) j--; return go(j); }
    return;
  }
  needLost = 0;
  if (s.wait && Date.now() - stepAt > s.wait) return go(step + 1);
  if (s.optional && s.target && !vis(s.target(C)) && Date.now() - stepAt > 2000) return go(step + 1);
  if (s.target) place(s.target(C), stepText(s).bubble); else spot.style.display = bub.style.display = 'none';
}, 400);
addEventListener('resize', () => scene3d?.resize());

// Where are we: the live guide runs inside Net Pro. Elsewhere (the guide on another Hipersign server) it says where to find it.
const startL = new URLSearchParams(location.search).get('lesson');
api('GET', '/api/hello').then(h => {
  if (!h || !('setup' in h)) throw new Error('not Net Pro');
  api('GET', '/api/me').catch(e => { if (e.status === 401 || e.status === 403) gate(e); });
  if (startL && LESSONS.some(l => l.id === startL)) intro(LESSONS.find(l => l.id === startL)); else listRoom(ROOM_ORDER.includes(store.get('hsNetLiveRoom')) ? store.get('hsNetLiveRoom') : 'desk');
}).catch(() => gate(null, true));
window.LIVE = { C, LESSONS, go: i => go(i), get step() { return step; }, get view() { return view; } };
window.LIVE_READY = true;
