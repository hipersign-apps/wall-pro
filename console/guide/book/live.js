// 27 Dec 2026: the Book Pro live guide. Hands-on lessons in three places (at the doors, the office manager's desk, the IT
// office): below, the real door panel page or the real console; above, a 3D corridor with three meeting rooms whose door
// panels are the real door page (/door) of the guide's own virtual panels, so they show exactly what Book Pro sends; and a
// lesson panel that points at the next button, checks on the server that each step was really done, and can do a step
// itself ("Show me"). The lessons use only the guide's own rooms ("🧪 Guide · …") and virtual panels; "Tidy up" removes
// them and what the lessons made. A quiz after each lesson counts towards the certificate. English, Arabic (right to left)
// and Simplified Chinese. The same engine as the Meet Pro live guide (../meet/live.js).
import { TEXT } from './live-text.js';
import { LESSONS, ROOM_ORDER, GROOMS } from './live-lessons.js';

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
document.title = 'Hipersign Book Pro · ' + T.title;
$('#tSub').textContent = T.title; $('#tVoice').textContent = T.voice; $('#tBack').textContent = T.back; $('#lang').value = lang;
$('#lang').onchange = e => { try { localStorage.setItem('wp-lang', e.target.value); } catch (er) { } const u = new URL(location.href); u.searchParams.set('lang', e.target.value); location.href = u.href; };
const esc = s => String(s ?? '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
const fill = (s, o) => s.replace(/\{(\w+)\}/g, (m, k) => o[k] ?? m);
const sleep = ms => new Promise(r => setTimeout(r, ms));
const REDUCED = matchMedia('(prefers-reduced-motion: reduce)').matches;
const store = { get(k) { try { return JSON.parse(localStorage.getItem(k) || 'null'); } catch (e) { return null; } }, set(k, v) { try { localStorage.setItem(k, JSON.stringify(v)); } catch (e) { } } };

async function api(method, url, body, opt = {}) {
  const r = await fetch(url, { method, credentials: opt.anon ? 'omit' : 'same-origin', headers: body === undefined ? {} : { 'Content-Type': 'application/json' }, body: body === undefined ? undefined : JSON.stringify(body) });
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
const KEY = 'hsBookLive1';
const REG = Object.assign({ spaces: {}, panels: {}, made: {} }, store.get(KEY) || {});
const MADE = ['room', 'panel', 'user'];
for (const k of MADE) REG.made[k] = REG.made[k] || [];
const saveReg = () => store.set(KEY, REG);
const DONE = () => store.get('hsBookLiveDone') || {};
const guideWords = k => Object.values(TEXT).map(t => t[k]);
const roomName = k => '🧪 ' + T.groom[k];
const isGuideRoom = s => /^🧪 /.test(s.name || '') && Object.values(TEXT).some(t => Object.values(t.groom).some(n => s.name === '🧪 ' + n));
const lists = () => ({ room: C.SP?.spaces || [], panel: (C.SP?.spaces || []).flatMap(s => s.panels || []), user: C.S?.users || [] });
const DEL = { room: id => api('DELETE', '/api/spaces/' + id), panel: id => api('DELETE', '/api/panels/' + id), user: id => api('DELETE', '/api/users/' + id) };
const R5 = t => t - t % 300000;
const iso = t => new Date(t).toISOString();

// The guide's three rooms and their virtual door panels (made again if they were removed).
async function ensureRooms() {
  let SP = await api('GET', '/api/spaces');
  const EQ = { board: ['screen', 'video', 'whiteboard'], huddle: ['screen', 'phone'], training: ['projector', 'whiteboard', 'accessible'] };
  for (const k of GROOMS) {
    let id = REG.spaces[k]; if (id && !SP.spaces.some(s => s.id === id)) id = null;
    if (!id) { const names = Object.values(TEXT).map(t => '🧪 ' + t.groom[k]); id = SP.spaces.find(s => names.includes(s.name))?.id || null; }
    if (!id) id = (await api('POST', '/api/spaces', { name: roomName(k), site: T.site, floor: T.floor[k], capacity: { board: 12, huddle: 4, training: 20 }[k], equipment: EQ[k], source: 'local', showTitles: true, allowBook: true, checkInMin: k === 'training' ? 10 : 0 })).id;
    const cur = SP.spaces.find(s => s.id === id); if (cur && cur.name !== roomName(k)) { try { await api('PUT', '/api/spaces/' + id, { name: roomName(k) }); } catch (e) { } }   // in this lesson's language
    REG.spaces[k] = id;
  }
  saveReg();
  // The virtual panels (the Simulator's, with their keys): the one already on the room, or a new one.
  const sim = (await api('GET', '/api/sim')).panels || [];
  for (const k of GROOMS) {
    const p = REG.panels[k], have = sim.filter(x => x.space === REG.spaces[k]);
    if (p && have.some(x => x.id === p.id)) continue;
    if (have.length) { REG.panels[k] = { id: have[0].id, key: have[0].key, name: have[0].name }; for (const x of have.slice(1)) { try { await api('DELETE', '/api/sim/panels/' + x.id); } catch (e) { } } continue; }
    const r = await api('POST', '/api/sim/doorpanel', { space: REG.spaces[k] }); REG.panels[k] = { id: r.id, key: r.key, name: r.name };
  }
  saveReg();
  return api('GET', '/api/spaces');
}
const spaceOf = (SP, k) => (SP?.spaces || []).find(s => s.id === REG.spaces[k]);
async function freeRoom(SP, k) {   // every meeting from now on in the guide's room goes
  const s = spaceOf(SP, k); if (!s) return;
  for (const m of [...(s.today || []), s.now, s.next].filter(Boolean)) if (m.id && +new Date(m.end) > Date.now()) { try { await api('DELETE', `/api/spaces/${s.id}/bookings/${encodeURIComponent(m.id)}`); } catch (e) { } }
}
async function bookIn(k, from, mins, title) { const st = R5(Date.now() + from * 60000); return api('POST', `/api/spaces/${REG.spaces[k]}/bookings`, { start: iso(st), end: iso(st + mins * 60000), title }); }
async function removeMade(kinds) {
  for (const k of kinds) { for (const id of REG.made[k]) { try { await DEL[k](id); } catch (e) { } } REG.made[k] = []; }
  saveReg();
}
async function setPanel(k, display) { const p = REG.panels[k]; if (p) await api('PUT', '/api/panels/' + p.id, { name: p.name, space: REG.spaces[k], display, splitSide: 'start', splitPct: 50 }); }
async function signage(fn) { const r = await api('GET', '/api/booking/signage'); const items = fn(r.items || []); if (items) await api('PUT', '/api/booking/signage', { items }); }
const isGuideSlide = i => guideWords('slideTitle').includes(i.title);

async function setUp(L) {
  await api('GET', '/api/sim');   // an administrator, signed in
  await removeMade(MADE.filter(k => (L.makes || []).includes(k)));
  let SP = await ensureRooms(); const st = L.setup;
  // The boardroom always has its meetings today: one now, one later.
  { const b = spaceOf(SP, 'board'); if (b && !b.now) { try { await bookIn('board', -15, 60, T.mtg1); } catch (e) { } } if (b && !(b.today || []).some(m => +new Date(m.start) > Date.now() + 3600e3)) { try { await bookIn('board', 90, 45, T.mtg2); } catch (e) { } } }
  if (st.free) await freeRoom(SP, st.free);
  if (st.busy) { await freeRoom(SP, st.busy); await bookIn(st.busy, 0, 30, T.mtgNow); }
  if (st.soon) { await freeRoom(SP, st.soon); await api('PUT', '/api/spaces/' + REG.spaces[st.soon], { checkInMin: 10 }); await bookIn(st.soon, 7, 30, T.mtgSoon); }
  if (st.checkInOff) await api('PUT', '/api/spaces/' + REG.spaces[st.checkInOff], { checkInMin: 0 });
  if (st.display) await setPanel('training', st.display);
  if (st.splitOn) await setPanel('training', 'split');
  if (st.slide) await signage(its => its.some(isGuideSlide) ? null : [...its, { id: '', kind: 'text', title: T.slideTitle, text: T.slideText, secs: 10 }]);
  if (st.noSlide) await signage(its => its.some(isGuideSlide) ? its.filter(i => !isGuideSlide(i)) : null);
  C.code = '';
  if (st.pairCode) { const r = await api('POST', '/panel/pair', undefined, { anon: true }); C.code = r.code; }
  SP = await api('GET', '/api/spaces'); C.SP = SP;
  const s0 = st.busy && spaceOf(SP, st.busy); C.startEnd = s0?.now ? +new Date(s0.now.end) : 0;
  [C.S, C.PN] = await Promise.all([api('GET', '/api/state').catch(() => null), api('GET', '/api/panels').catch(() => [])]);
}
async function tidyUp() {
  try { await removeMade(MADE); } catch (e) { }
  try { await signage(its => its.some(isGuideSlide) ? its.filter(i => !isGuideSlide(i)) : null); } catch (e) { }
  try {   // the guide's rooms (in any language): their panels and bookings go with them
    const SP = await api('GET', '/api/spaces');
    for (const s of SP.spaces || []) if (Object.values(REG.spaces).includes(s.id) || isGuideRoom(s)) { try { await api('DELETE', '/api/spaces/' + s.id); } catch (e) { } }
  } catch (e) { }
  try { await api('DELETE', '/api/sim'); } catch (e) { }   // the virtual door panels
  REG.spaces = {}; REG.panels = {}; saveReg();
}

// ---------- the 3D corridor ----------
let scene3d = null, sceneRoom = null;
async function showRoom(r, force) {
  if (sceneRoom === r && scene3d && !force) return; sceneRoom = r;
  scene3d?.dispose?.(); scene3d = null;
  $('#sceneTag').textContent = fill(T.sceneTag, { room: T.rooms[r] });
  const doors = GROOMS.map(k => ({ k, name: T.groom[k], src: REG.panels[k] ? '/door?lang=' + lang + '&simkey=' + encodeURIComponent(REG.panels[k].key) : '' }));
  scene3d = await import('./live-scene.js').then(m => m.room($('#scene'), { room: r, doors, reduced: REDUCED, T })).catch(e => { console.error(e); return null; });
}

// ---------- the console (or the door page) and the spotlight ----------
const frame = $('#console'), spot = $('#spot'), bub = $('#bub'), ptr = $('#ptr'), con = $('#con');
const doc = () => { try { return frame.contentDocument; } catch (e) { return null; } };
const vis = el => !!el && el.isConnected && el.getClientRects().length > 0 && getComputedStyle(el).visibility !== 'hidden';
const C = {   // what lessons see
  q: sel => { const d = doc(); try { return d && sel ? d.querySelector(sel) : null; } catch (e) { return null; } },
  qa: sel => { const d = doc(); try { return d ? [...d.querySelectorAll(sel)] : []; } catch (e) { return []; } },
  vis, hash: () => { try { return frame.contentWindow.location.hash || '#'; } catch (e) { return ''; } },
  S: null, SP: null, PN: [], DS: [], DOOR: null, start: {}, T, L: lang, code: '',
  sp: k => spaceOf(C.SP, k), gid: k => REG.spaces[k], gname: k => spaceOf(C.SP, k)?.name || roomName(k), pid: k => REG.panels[k]?.id, pname: k => REG.panels[k]?.name || '',
  get startEnd() { return this._se; }, set startEnd(v) { this._se = v; this.start.end = v; },
  get endSure() { try { return frame.contentWindow.eval('tr("endSure")'); } catch (e) { return ''; } },
  lane: k => C.q(`.rbdlane[data-space="${REG.spaces[k]}"]`),
  newRoom: () => { const used = new Set((C.SP?.spaces || []).map(s => s.name)); let n = T.newRoom; for (let i = 2; used.has(n); i++) n = T.newRoom + ' ' + i; return n; },
  freeLogin: () => { const used = new Set((C.S?.users || []).map(u => u.username)); let n = T.userLogin; for (let i = 2; used.has(n); i++) n = T.userLogin + i; return n; },
  set(el, v) { if (!el) return; const w = frame.contentWindow; const proto = el.tagName === 'SELECT' ? w.HTMLSelectElement.prototype : el.tagName === 'TEXTAREA' ? w.HTMLTextAreaElement.prototype : w.HTMLInputElement.prototype; Object.getOwnPropertyDescriptor(proto, 'value').set.call(el, v); el.dispatchEvent(new w.Event('input', { bubbles: true })); el.dispatchEvent(new w.Event('change', { bubbles: true })); },
  // Drag across free time in the day view, as the mouse would: from an hour from now, for half an hour.
  dragBook(lane) {
    // Where "now" is on the time line (the red line) and how many hours it shows: from an hour from now, for half an hour.
    const w = frame.contentWindow, n = Math.max(1, C.qa('.rbdhours span').length), now = parseFloat(C.q('.rbdnow')?.style.left || '10') / 100;
    const r = lane.getBoundingClientRect(), fa = Math.min(0.9, now + 1 / n), fb = Math.min(0.97, fa + 0.5 / n), y = r.top + r.height / 2, at = f => r.left + f * r.width;
    const ev = (type, x, el) => (el || w).dispatchEvent(new w.PointerEvent(type, { bubbles: true, cancelable: true, clientX: x, clientY: y, pointerType: 'mouse', button: 0, buttons: type === 'pointerup' ? 0 : 1, isPrimary: true }));
    ev('pointerdown', at(fa), lane); ev('pointermove', at(fa) + 12); ev('pointermove', (at(fa) + at(fb)) / 2); ev('pointermove', at(fb)); ev('pointerup', at(fb));
  },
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
const ICON = { door: '🚪', desk: '🗂️', admin: '🗄️' };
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
  wireCert(); store.set('hsBookLiveRoom', v);
}
function intro(l) {
  L = l; LT = T.lessons[l.id]; step = -1; view = 'intro'; roomBar(l.room); showRoom(l.room);
  $('#lesson').innerHTML = `<button class="back2" id="toList" type="button">← ${esc(T.all)}</button><div class="kick">${esc(fill(T.lessonN, { n: lessonNo(l) }))} · ${esc(T.rooms[l.room])}</div><h1>${esc(LT.title)}</h1>
    <div class="say">${esc(LT.intro)}</div><div class="acts"><button class="b1" id="go" type="button">${esc(T.start)}</button></div><p class="note">${esc(T.safe)}</p>`;
  $('#toList').onclick = () => listRoom(l.room);
  $('#go').onclick = begin; say(LT.intro);
}
const stepText = s => { const t = LT.steps[s.id] || T.common[s.id] || { short: s.id, say: '', bubble: '' }; return { short: t.short, say: fill(t.say || '', { code: C.code.replace(/(\d{3})(\d{3})/, '$1 $2') }), bubble: t.bubble }; };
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
    if (i === q.right && !quizOk) { quizOk = true; const p = DONE(); p[L.id] = true; store.set('hsBookLiveDone', p); roomBar(L.room); setTimeout(() => { const box = $('#lesson .cert'); if (box) { box.outerHTML = certBox(); wireCert(); } }, 300); }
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
  C.start = { end: C.startEnd }; for (const [k, v] of Object.entries(lists())) C.start[k] = new Set(v.map(x => x.id));
  await showRoom(L.room, true); scene3d?.view(L.setup.door || 'wide');
  try { localStorage.setItem('wp.product', 'booking'); localStorage.setItem('wp.look', localStorage.getItem('wp.look') || 'calm'); } catch (e) { }   // the console opens on Book Pro
  const src = L.setup.door ? '/door?lang=' + lang + '&simkey=' + encodeURIComponent(REG.panels[L.setup.door].key) : '/?lang=' + lang + '#' + (L.setup.page || 'booking');
  await new Promise(r => { frame.onload = r; frame.src = src; setTimeout(r, 8000); });
  if (L.setup.door) await sleep(1500);   // the door page reads its room
  busy = false; view = 'lesson'; go(0);
}
function gate(e) {
  const signIn = e.status === 401 || e.status === 403;
  $('#gT').textContent = signIn ? T.gate.title : T.gate.errTitle; $('#gP').textContent = signIn ? T.gate.text : e.message;
  $('#gA').textContent = T.gate.btn; $('#gA').href = '/'; $('#gate').style.display = 'grid';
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
    $('#cpaper').innerHTML = `<div class="paper"><img src="/brand/hipersign-logo.svg" alt="Hipersign" style="width:220px"><div class="ct">${esc(T.certTitle)}</div><div class="cn">${esc(name)}</div><div class="cl">${esc(fill(T.certLine, { n: LESSONS.length }))}</div><div class="cc">${esc(T.certCourse)}</div><div class="cs">${esc(T.certSkills)}</div><div class="cd">${esc(T.certDate)}: ${esc(d)}</div><div class="cb">HIPERSIGN</div></div><div class="acts"><button class="b1" id="cpr" type="button">🖨 ${esc(T.certPrint)}</button></div>`;
    $('#cpr').onclick = () => window.print();
  };
}

// ---------- the loop: where the next button is, and whether the step is done ----------
let polling = false, lastPoll = 0, needLost = 0;
async function poll() {
  if (polling || !L) return; polling = true;
  try {
    const [S, SP, PN, DS] = await Promise.all([api('GET', '/api/state').catch(() => C.S), api('GET', '/api/spaces').catch(() => C.SP), api('GET', '/api/panels').catch(() => C.PN), api('GET', '/api/booking/signage').catch(() => ({ items: C.DS }))]);
    C.S = S; C.SP = SP; C.PN = PN; C.DS = DS?.items || [];
    if (L.setup.door && REG.panels[L.setup.door]) {   // the room as its door panel sees it (check-ins are only there)
      try { const r = await fetch('/api/door', { credentials: 'omit', cache: 'no-store', headers: { 'X-Panel-Key': REG.panels[L.setup.door].key } }); if (r.ok) C.DOOR = (await r.json()).booking || null; } catch (e) { }
    }
    // What the learner made in this lesson (a room, a paired panel, a user): noted, so the next try and "Tidy up" remove it.
    const ls = lists(), sim = new Set((C.PN || []).filter(p => /^🧪 /.test(p.name || '')).map(p => p.id));
    for (const k of MADE.filter(k => (L.makes || []).includes(k))) for (const x of ls[k]) if (!C.start[k]?.has(x.id) && !REG.made[k].includes(x.id) && !sim.has(x.id) && !Object.values(REG.spaces).includes(x.id)) { REG.made[k].push(x.id); saveReg(); }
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

// Who is here: a signed-in administrator can start; anyone else is asked to sign in first.
api('GET', '/api/sim').then(() => { }, e => { if (e.status === 401 || e.status === 403) gate(e); });
const startL = new URLSearchParams(location.search).get('lesson');
if (startL && LESSONS.some(l => l.id === startL)) intro(LESSONS.find(l => l.id === startL)); else listRoom(ROOM_ORDER.includes(store.get('hsBookLiveRoom')) ? store.get('hsBookLiveRoom') : 'door');
window.LIVE = { C, LESSONS, REG, go: i => go(i), get step() { return step; }, get view() { return view; } };
window.LIVE_READY = true;
