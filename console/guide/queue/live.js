// 28 Dec 2026: the Queue Pro live guide. Hands-on lessons in three places (a counter, the reception, the manager's office):
// below, Queue Pro's real page (/queue/); above, a 3D waiting room whose ticket kiosk, waiting-room TV and counter display
// are the real screens (/queue/kiosk, /queue/tv, /queue/display) of the guide's own practice branch, so they show exactly
// what Queue Pro does: the number called, the alert, the moving line. A lesson panel points at the next button, checks on
// the server that each step was really done, and can do a step itself ("Show me"). The lessons use only the guide's own
// practice branch ("🧪 Guide · …", paused); "Tidy up" removes it and its screens. A quiz after each lesson counts towards
// the certificate. English, Arabic (right to left) and Simplified Chinese. The same engine as the Book Pro live guide.
import { TEXT } from './live-text.js';
import { LESSONS, ROOM_ORDER } from './live-lessons.js';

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
document.title = 'Hipersign Queue Pro · ' + T.title;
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

// ---------- the guide's practice branch and its screens (kept in this browser) ----------
const KEY = 'hsQueueLive1';
const REG = Object.assign({ branch: '', dev: {} }, store.get(KEY) || {});
const saveReg = () => store.set(KEY, REG);
const DONE = () => store.get('hsQueueLiveDone') || {};
const LI = { en: 0, ar: 1, zh: 2 }[lang];
const branchName = () => '🧪 ' + T.branch;
const isGuideBranch = b => (b.n || []).some(n => Object.values(TEXT).some(t => n === '🧪 ' + t.branch));
const doA = (a, o = {}) => api('POST', `/api/queue/b/${REG.branch}/do`, { a, ...o });
const live = () => api('GET', `/api/queue/b/${REG.branch}/live?since=0`);
async function ensureBranch() {
  const Q = await api('GET', '/api/queue');
  let b = (Q.branches || []).find(x => x.id === REG.branch) || (Q.branches || []).find(isGuideBranch);
  if (!b) b = await api('POST', '/api/queue/branches', { kind: 'hospital', name: branchName(), demo: true });
  REG.branch = b.id; saveReg();
  await doA('speed', { n: 0 });   // paused: the lessons move the queue, not the clock
  // the screens: a ticket kiosk, a waiting-room TV and counter 1's display, in the lesson's language
  const devs = (await api('GET', '/api/queue/devices')) || [];
  for (const [typ, extra] of [['kiosk', {}], ['tv', {}], ['display', { counter: 0 }]]) {
    const d = REG.dev[typ], have = d && devs.find(x => x.id === d.id && x.branch === REG.branch);
    if (!have) for (const o of devs.filter(x => x.branch === REG.branch && x.type === typ && Object.values(TEXT).some(tx => tx.dev[typ] === x.name))) await api('DELETE', '/api/queue/devices/' + o.id);   // a stray copy from an earlier visit: its key is not known here
    if (have) { if (have.lang !== lang) await api('PUT', '/api/queue/devices/' + d.id, { lang }); continue; }
    const p = await api('POST', '/queue/pair', {}, { anon: true });
    const x = await api('POST', '/api/queue/devices', { type: typ, branch: REG.branch, code: p.code, name: T.dev[typ], lang, ...extra });
    const k = await api('GET', '/queue/pair/' + p.id, undefined, { anon: true });
    REG.dev[typ] = { id: x.id, key: k.key };
  }
  saveReg();
}
const order0 = Q => (Q.tk || []).filter(t => t.st === 'wait' && (Q.cn[0].sk || []).includes(t.s));
async function counterTo(state) {
  let Q = await live(); const c = Q.cn[0];
  if (!c.open) await doA('open', { c: 0, on: true });
  await doA('sit', { c: 0 });   // the guide takes counter 1 over from the practice staff
  Q = await live(); let k = Q.cn[0].cur != null && Q.tk.find(t => t.id === Q.cn[0].cur);
  if (k && state === 'free') { if (k.st === 'called') await doA('start', { c: 0 }); await doA('finish', { c: 0 }); }
  Q = await live();
  if (order0(Q).length < 3) for (let i = 0; i < 3; i++) await doA('join', { s: Q.cn[0].sk[0], name: T.names[i] });
  if (state === 'called' || state === 'serving') {
    Q = await live(); k = Q.cn[0].cur != null && Q.tk.find(t => t.id === Q.cn[0].cur);
    if (k && k.st === 'serving' && state === 'called') { await doA('finish', { c: 0 }); k = null; }
    if (!k) await doA('next', { c: 0 });
    if (state === 'serving') { Q = await live(); k = Q.tk.find(t => t.id === Q.cn[0].cur); if (k && k.st === 'called') await doA('start', { c: 0 }); }
  }
}
async function setUp(L) {
  await api('GET', '/api/sim');   // an administrator, signed in
  await ensureBranch(); const st = L.setup;
  if (st.counter) await counterTo(st.counter);
  if (st.closed) { const Q = await live(); if (!Q.cn.some(c => !c.del && !c.open)) { const i = Q.cn.map((c, j) => [c, j]).filter(([c]) => !c.del).pop()[1]; await doA('open', { c: i, on: false }); } }
  if (st.noTicker) await doA('set', { set: { ticker: ['', '', ''] } });
  if (st.noAlert) await doA('alert', { text: '' });
  if (st.vip) await doA('rules', { rules: { vip: st.vip } });
  C.Q = await live();
  const k = C.Q.cn[0].cur != null && C.Q.tk.find(t => t.id === C.Q.cn[0].cur);
  C.start = { tk: new Set(C.Q.tk.map(t => t.id)), access: new Set(C.Q.tk.filter(t => t.cls === 'access').map(t => t.id)), cur: k ? k.id : null, curS: k ? k.s : null, rec: k ? k.rec : 0, occ: C.Q.occ,
    closed: C.Q.cn.findIndex(c => !c.del && !c.open) };
  try { C.S = await api('GET', '/api/state'); } catch (e) { }
}
async function tidyUp() {
  try { for (const d of Object.values(REG.dev)) { try { await api('DELETE', '/api/queue/devices/' + d.id); } catch (e) { } } } catch (e) { }
  try {   // the guide's practice branch (in any language), and any screens still on it
    const Q = await api('GET', '/api/queue'); const devs = (await api('GET', '/api/queue/devices').catch(() => [])) || [];
    for (const b of Q.branches || []) if (b.id === REG.branch || isGuideBranch(b)) {
      for (const d of devs.filter(x => x.branch === b.id)) { try { await api('DELETE', '/api/queue/devices/' + d.id); } catch (e) { } }
      try { await api('DELETE', '/api/queue/b/' + b.id); } catch (e) { }
    }
  } catch (e) { }
  REG.branch = ''; REG.dev = {}; saveReg();
}

// ---------- the 3D waiting room ----------
let scene3d = null, sceneRoom = null;
async function showRoom(r, force) {
  if (sceneRoom === r && scene3d && !force) return; sceneRoom = r;
  scene3d?.dispose?.(); scene3d = null;
  $('#sceneTag').textContent = fill(T.sceneTag, { room: T.rooms[r] });
  const src = typ => REG.dev[typ] ? `/queue/${typ}?k=${encodeURIComponent(REG.dev[typ].key)}` : '';
  scene3d = await import('./live-scene.js').then(m => m.room($('#scene'), { room: r, tv: src('tv'), kiosk: src('kiosk'), display: src('display'), reduced: REDUCED, T })).catch(e => { console.error(e); return null; });
}

// ---------- Queue Pro's page and the spotlight ----------
const frame = $('#console'), spot = $('#spot'), bub = $('#bub'), ptr = $('#ptr'), con = $('#con');
const doc = () => { try { return frame.contentDocument; } catch (e) { return null; } };
const vis = el => !!el && el.isConnected && el.getClientRects().length > 0 && getComputedStyle(el).visibility !== 'hidden';
const C = {   // what lessons see
  q: sel => { const d = doc(); try { return d && sel ? d.querySelector(sel) : null; } catch (e) { return null; } },
  qa: sel => { const d = doc(); try { return d ? [...d.querySelectorAll(sel)] : []; } catch (e) { return []; } },
  vis, hash: () => { try { return frame.contentWindow.location.hash || '#'; } catch (e) { return ''; } },
  S: null, Q: null, start: {}, T, L: lang, LI,
  firstWait: () => (C.Q?.tk || []).filter(t => t.st === 'wait' && t.cls === 'std').sort((a, b) => a.tq - b.tq)[0]?.id,
  searchNo: () => ((C.Q?.tk || []).filter(t => t.st === 'wait').sort((a, b) => a.tq - b.tq)[0]?.no || 'R0').slice(0, 3),
  closedCounter: () => C.start.closed,
  freeLogin: () => { const used = new Set((C.S?.users || []).map(u => u.username)); let n = T.userLogin; for (let i = 2; used.has(n); i++) n = T.userLogin + i; return n; },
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
const ICON = { counter: '🪑', reception: '🛎️', office: '📊' };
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
  wireCert(); store.set('hsQueueLiveRoom', v);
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
    if (i === q.right && !quizOk) { quizOk = true; const p = DONE(); p[L.id] = true; store.set('hsQueueLiveDone', p); roomBar(L.room); setTimeout(() => { const box = $('#lesson .cert'); if (box) { box.outerHTML = certBox(); wireCert(); } }, 300); }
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
  await showRoom(L.room, true); scene3d?.view(L.final === 'tv' ? 'wide' : 'wide');
  try { localStorage.setItem('qp.b', REG.branch); localStorage.setItem('qp.c', '0'); localStorage.setItem('wp-lang', lang); } catch (e) { }   // Queue Pro opens on the guide's branch and counter 1
  await new Promise(r => { frame.onload = r; frame.src = '/queue/?lang=' + lang + '#' + (L.setup.view || 'overview'); setTimeout(r, 8000); });
  await sleep(1200);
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
  if (polling || !L || !REG.branch) return; polling = true;
  try { C.Q = await live(); } catch (e) { } finally { polling = false; lastPoll = Date.now(); }
  if (L.id === 'users') { try { C.S = await api('GET', '/api/state'); } catch (e) { } }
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
if (startL && LESSONS.some(l => l.id === startL)) intro(LESSONS.find(l => l.id === startL)); else listRoom(ROOM_ORDER.includes(store.get('hsQueueLiveRoom')) ? store.get('hsQueueLiveRoom') : 'counter');
window.LIVE = { C, LESSONS, REG, go: i => go(i), get step() { return step; }, get view() { return view; } };
window.LIVE_READY = true;
