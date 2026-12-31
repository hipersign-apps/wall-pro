// 27 Dec 2026: the Meet Pro live guide. Hands-on lessons in three places (the boardroom, a small meeting room, the IT
// office): the real console below, a 3D meeting room above it whose screens are the Simulator's virtual wall (the room
// screens' engine, simulator.html?view=wall), and a lesson panel that points at the next button, checks on the server
// that each step was really done, and can do a step itself ("Show me"). Lessons use the guide's own layouts (folder
// "Guide") and the Simulator's demo camera, laptop and PCs; what a lesson changes in the room's settings is put back
// by "Tidy up", which also removes what the lessons made. A quiz after each lesson counts towards the certificate.
// English, Arabic (right to left) and Simplified Chinese. The same engine as the Wall Pro live guide (../wall/live.js).
import { TEXT } from './live-text.js';
import { LESSONS, LAYOUTS, ROOM_ORDER } from './live-lessons.js';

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
document.title = 'Hipersign Meet Pro · ' + T.title;
$('#tSub').textContent = T.title; $('#tVoice').textContent = T.voice; $('#tBack').textContent = T.back; $('#lang').value = lang;
$('#lang').onchange = e => { try { localStorage.setItem('wp-lang', e.target.value); } catch (er) { } const u = new URL(location.href); u.searchParams.set('lang', e.target.value); location.href = u.href; };
const esc = s => String(s ?? '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
const fill = (s, o) => s.replace(/\{(\w+)\}/g, (m, k) => o[k] ?? m);
const sleep = ms => new Promise(r => setTimeout(r, ms));
const REDUCED = matchMedia('(prefers-reduced-motion: reduce)').matches;
const store = { get(k) { try { return JSON.parse(localStorage.getItem(k) || 'null'); } catch (e) { return null; } }, set(k, v) { try { localStorage.setItem(k, JSON.stringify(v)); } catch (e) { } } };

async function api(method, url, body) {
  const r = await fetch(url, { method, credentials: 'same-origin', headers: body === undefined ? {} : { 'Content-Type': 'application/json' }, body: body === undefined ? undefined : JSON.stringify(body) });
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

// ---------- what the guide made on the server (kept in this browser) ----------
const KEY = 'hsMeetLive1';
const REG = Object.assign({ layouts: {}, made: {} }, store.get(KEY) || {});
const MADE = ['layout', 'schedule', 'user'];
for (const k of MADE) REG.made[k] = REG.made[k] || [];
const saveReg = () => store.set(KEY, REG);
const DONE = () => store.get('hsMeetLiveDone') || {};
const GUIDE_FOLDER = 'Guide';
const lists = S => ({ layout: S?.layouts || [], schedule: S?.schedules || [], user: S?.users || [] });
const DEL = { layout: id => api('DELETE', '/api/layouts/' + id), source: id => api('DELETE', '/api/sources/' + id), schedule: id => api('DELETE', '/api/schedules/' + id), alarm: id => api('DELETE', '/api/alarms/' + id), user: id => api('DELETE', '/api/users/' + id) };

// The guide's layouts, made (or put back as they were) from LAYOUTS, with the Simulator's demo sources.
async function ensureLayouts(S) {
  const W = S.wall, ww = W.cols * W.dw, wh = W.rows * W.dh;
  for (const [k, wins] of Object.entries(LAYOUTS)) {
    const name = T.lay[k], body = { name, desc: T.layDesc, wins: wins.map(([src, x, y, w, h], i) => ({ id: 'g' + k + i, src, x: Math.round(x * ww), y: Math.round(y * wh), w: Math.round(w * ww), h: Math.round(h * wh), z: i + 1, cap: true })) };
    let id = REG.layouts[k]; if (id && !S.layouts.some(l => l.id === id)) id = null;
    if (!id) { const names = Object.values(TEXT).map(t => t.lay[k]); const same = S.layouts.find(l => names.includes(l.name) && l.folder === GUIDE_FOLDER); id = same?.id || null; }
    if (id) await api('PUT', '/api/layouts/' + id, body);
    else { const r = await api('POST', '/api/layouts', body); id = r.id; await api('POST', '/api/folders', { kind: 'layout', folder: GUIDE_FOLDER, ids: [id] }); }
    REG.layouts[k] = id;
  }
  saveReg();
}
async function removeMade(kinds) {
  for (const k of kinds) { for (const id of REG.made[k]) { try { await DEL[k](id); } catch (e) { } } REG.made[k] = []; }
  saveReg();
}
async function setUp(L) {
  const sim = await api('GET', '/api/sim');
  if (sim.realEngine && !store.get('hsMeetLiveReal')) { const e = new Error(T.gate.realText); e.real = true; throw e; }
  if ((sim.sources || []).filter(s => s.id.startsWith('sim-')).length < 8) await api('POST', '/api/sim/sources');
  let S = await api('GET', '/api/state');
  // What was on the wall before the guide: put back by "Tidy up".
  const cur = S.layouts.find(l => l.id === S.onWall);
  if (cur && !isGuideLayout(cur) && cur.folder !== SIM_FOLDER) { REG.before = cur.id; saveReg(); }
  await removeMade(MADE.filter(k => (L.makes || []).includes(k)));
  await ensureLayouts(S);
  if (L.setup.clearMsg || L.setup.recall) { try { await api('DELETE', '/api/message?wall=main'); } catch (e) { } }
  if (L.setup.tourOff || L.setup.recall) { try { if (S.settings?.tourOn) await api('PUT', '/api/tour', { on: false }); } catch (e) { } }
  if (L.setup.clearAlarms) for (const a of S.alarms || []) { try { await api('POST', `/api/alarms/active/${a.id}/clear`); } catch (e) { } }
  if (L.setup.recall) await api('POST', '/api/recall', { id: REG.layouts[L.setup.recall] });
  // The meeting room: keep what the lessons change, to put it back with "Tidy up".
  let R = await api('GET', '/api/room');
  // People sharing in the real room now: ask first (lessons in the boardroom start and end meetings).
  if (L.room === 'board' && ((R.presenters || []).length || (R.waiting || []).length) && !sessionStorage.getItem('hsMeetLiveBusy')) { const e = new Error(T.gate.busyText); e.real = true; e.busy = true; throw e; }
  if (!REG.room) { REG.room = { message: R.message, approve: !!R.approve, camera: R.camera || '', layout: R.layout || 'auto' }; saveReg(); }
  if (L.setup.meeting === 'none' && R.meetingSince) await api('POST', '/api/room/end');
  if (L.setup.meeting === 'run' && !R.meetingSince) await api('POST', '/api/room/start');
  if (L.setup.layout && R.layout !== L.setup.layout) await api('PUT', '/api/room', { layout: L.setup.layout });
  if (L.setup.camera && !R.camera) await api('PUT', '/api/room', { camera: 'sim-cam1' });
  if (L.setup.cameraOff && R.cameraOn) await api('POST', '/api/room/camera', { on: false });
  if (L.setup.approve === false && R.approve) await api('PUT', '/api/room', { approve: false });
  if (L.setup.noGuideButton) await dropGuideButton(R);
  if (L.setup.noGuideSlide) await dropGuideSlide(R);
  C.R = await api('GET', '/api/room');
  return api('GET', '/api/state');
}
const guideWords = k => Object.values(TEXT).map(t => t[k]);
async function dropGuideButton(R) { const bs = (R.buttons || []).filter(b => !guideWords('btnName').includes(b.label)); if (bs.length !== (R.buttons || []).length) await api('PUT', '/api/room/buttons', { buttons: bs }); }
async function dropGuideSlide(R) { const its = R.signage?.items || [], keep = its.filter(i => !guideWords('slideTitle').includes(i.title)); if (keep.length !== its.length) await api('PUT', '/api/room/signage', { items: keep }); }
const SIM_FOLDER = '🧪 Simulator';
const isGuideLayout = l => l.folder === GUIDE_FOLDER && (Object.values(REG.layouts).includes(l.id) || Object.values(TEXT).some(t => l.desc === t.layDesc || Object.values(t.lay).includes(l.name)));
async function tidyUp() {
  // A layout on the wall cannot be deleted: first put back what was there before the guide (or another layout of the site's own).
  try {
    const S = await api('GET', '/api/state'), on = S.layouts.find(l => l.id === S.onWall);
    if (on && (isGuideLayout(on) || on.folder === SIM_FOLDER || REG.made.layout.includes(on.id))) {
      const own = l => !isGuideLayout(l) && l.folder !== SIM_FOLDER && !REG.made.layout.includes(l.id);
      const back = S.layouts.find(l => l.id === REG.before && own(l)) || S.layouts.find(own);
      if (back) await api('POST', '/api/recall', { id: back.id });
    }
  } catch (e) { }
  try { await removeMade(MADE); } catch (e) { }
  for (const id of Object.values(REG.layouts)) { try { await api('DELETE', '/api/layouts/' + id); } catch (e) { } }
  REG.layouts = {}; delete REG.before; saveReg();
  // Guide layouts made in another language (or another browser) are known by their names and note in any language.
  try {
    const S = await api('GET', '/api/state');
    for (const l of S.layouts || []) if (isGuideLayout(l)) { try { await api('DELETE', '/api/layouts/' + l.id); } catch (e) { } }
  } catch (e) { }
  try {   // the meeting room as it was before the lessons
    const R = await api('GET', '/api/room');
    await dropGuideButton(R); await dropGuideSlide(R);
    if (REG.room) { await api('PUT', '/api/room', { message: REG.room.message, approve: REG.room.approve, camera: REG.room.camera, layout: REG.room.layout }); if (R.cameraOn && !REG.room.camera) await api('POST', '/api/room/camera', { on: false }); }
    delete REG.room; saveReg();
  } catch (e) { }
  try { await api('DELETE', '/api/sim'); } catch (e) { }
}

// ---------- the 3D room ----------
let scene3d = null, sceneRoom = null, wallKey = '';
async function showRoom(r) {
  let S = C.S; if (!S) { try { S = await api('GET', '/api/state'); } catch (e) { S = { wall: { cols: 2, rows: 2, dw: 1920, dh: 1080 } }; } }
  const wk = `${S.wall.cols}x${S.wall.rows}x${S.wall.dw}x${S.wall.dh}`;
  if (sceneRoom === r && scene3d && wk === wallKey) return; sceneRoom = r; wallKey = wk;
  scene3d?.dispose?.(); scene3d = null;
  $('#sceneTag').textContent = fill(T.sceneTag, { room: T.rooms[r] });
  scene3d = await import('./live-scene.js').then(m => m.room($('#scene'), { room: r, wall: S.wall, src: '/simulator.html?view=wall&lang=' + lang, reduced: REDUCED, T })).catch(e => { console.error(e); return null; });
}

// ---------- the console and the spotlight ----------
const frame = $('#console'), spot = $('#spot'), bub = $('#bub'), ptr = $('#ptr'), con = $('#con');
const doc = () => { try { return frame.contentDocument; } catch (e) { return null; } };
const vis = el => !!el && el.isConnected && el.getClientRects().length > 0 && getComputedStyle(el).visibility !== 'hidden';
const C = {   // what lessons see
  q: sel => { const d = doc(); try { return d ? d.querySelector(sel) : null; } catch (e) { return null; } },
  qa: sel => { const d = doc(); try { return d ? [...d.querySelectorAll(sel)] : []; } catch (e) { return []; } },
  vis, hash: () => { try { return frame.contentWindow.location.hash || '#'; } catch (e) { return ''; } },
  S: null, start: {}, T, L: lang,
  lay: k => REG.layouts[k], list: k => lists(C.S)[k],
  freeLogin: () => { const used = new Set((C.S?.users || []).map(u => u.username)); let n = T.userLogin; for (let i = 2; used.has(n); i++) n = T.userLogin + i; return n; },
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
const ICON = { board: '🏢', huddle: '🛋️', admin: '🗄️' };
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
  $('#tidy').onclick = async () => { $('#tidy').disabled = true; busy = true; await tidyUp(); busy = false; $('#tidyMsg').textContent = T.tidied; };
  wireCert(); store.set('hsMeetLiveRoom', v);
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
  if ($('#show')) $('#show').onclick = async () => { const el = s.target?.(C); if (busy) return; if (s.target && !el) return say(T.tryTip); busy = true; await pointAndDo(el, () => { const now = s.target?.(C); s.show(C, now && now.isConnected ? now : el); }); busy = false; };   // the element again: the console may have drawn it anew meanwhile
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
    if (i === q.right && !quizOk) { quizOk = true; const p = DONE(); p[L.id] = true; store.set('hsMeetLiveDone', p); roomBar(L.room); setTimeout(() => { const box = $('#lesson .cert'); if (box) { box.outerHTML = certBox(); wireCert(); } }, 300); }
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
  try { C.S = await setUp(L); } catch (e) { busy = false; $('#go').disabled = false; return gate(e); }
  C.start = {}; for (const [k, v] of Object.entries(lists(C.S))) C.start[k] = new Set(v.map(x => x.id)); C.start.code = C.R?.code;
  await showRoom(L.room); scene3d?.view('wide');
  try { localStorage.setItem('wp.product', 'rooms'); localStorage.setItem('wp.look', localStorage.getItem('wp.look') || 'calm'); } catch (e) { }   // the console opens on Meet Pro
  await new Promise(r => { frame.onload = r; frame.src = '/?lang=' + lang + '#' + (L.setup.page || 'room'); setTimeout(r, 8000); });
  busy = false; view = 'lesson'; go(0);
}
function gate(e) {
  const signIn = e.status === 401 || e.status === 403;
  $('#gT').textContent = e.busy ? T.gate.busyTitle : e.real ? T.gate.realTitle : signIn ? T.gate.title : T.gate.errTitle; $('#gP').textContent = e.busy ? T.gate.busyText : e.real ? T.gate.realText : signIn ? T.gate.text : e.message;
  $('#gA').textContent = T.gate.btn; $('#gA').href = '/'; $('#gate').style.display = 'grid';
  const g2 = $('#gB'); g2.hidden = !e.real; g2.textContent = T.gate.realGo;
  g2.onclick = () => { if (e.busy) sessionStorage.setItem('hsMeetLiveBusy', '1'); else store.set('hsMeetLiveReal', true); $('#gate').style.display = 'none'; };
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
    $('#cpaper').innerHTML = `<div class="paper"><img src="/brand/hipersign-logo.svg" alt="Hipersign" style="width:220px"><div class="ct">${esc(T.certTitle)}</div><div class="cn">${esc(name)}</div><div class="cl">${esc(fill(T.certLine, { n: LESSONS.length }))}</div><div class="cc">${esc(T.certCourse)}</div><div class="cs">${esc(T.certSkills)}</div><div class="cd">${esc(T.certDate)}: ${esc(d)}</div><div class="cb">HIPERSIGN</div></div><div class="acts"><button class="b1" id="cpr" type="button">🖨 ${esc(T.certPrint)}</button></div>`;
    $('#cpr').onclick = () => window.print();
  };
}

// ---------- the loop: where the next button is, and whether the step is done ----------
let polling = false, lastPoll = 0, needLost = 0;
async function poll() {
  if (polling || !L) return; polling = true;
  try {
    [C.S, C.R] = await Promise.all([api('GET', '/api/state'), api('GET', '/api/room').catch(() => C.R)]);
    // What the learner made in this lesson (a layout, a source, a schedule, an alarm rule, a user): noted, so the next
    // try and "Tidy up" remove it.
    const ls = lists(C.S), mine = new Set(Object.values(REG.layouts));
    for (const k of MADE.filter(k => (L.makes || []).includes(k))) for (const x of ls[k]) if (!C.start[k].has(x.id) && !REG.made[k].includes(x.id) && !mine.has(x.id)) { REG.made[k].push(x.id); saveReg(); }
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
  if (s.optional && !vis(s.target?.(C)) && Date.now() - stepAt > 2000) return go(step + 1);
  if (s.target) place(s.target(C), stepText(s).bubble); else spot.style.display = bub.style.display = 'none';
}, 400);
addEventListener('resize', () => scene3d?.resize());

// Who is here: a signed-in administrator can start; anyone else is asked to sign in first.
api('GET', '/api/sim').then(() => { }, e => { if (e.status === 401 || e.status === 403) gate(e); });
const startL = new URLSearchParams(location.search).get('lesson');
if (startL && LESSONS.some(l => l.id === startL)) intro(LESSONS.find(l => l.id === startL)); else listRoom(ROOM_ORDER.includes(store.get('hsMeetLiveRoom')) ? store.get('hsMeetLiveRoom') : 'board');
window.LIVE = { C, LESSONS, REG, go: i => go(i), get step() { return step; }, get view() { return view; } };
window.LIVE_READY = true;
