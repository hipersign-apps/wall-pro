// 28 Dec 2026: the Way Pro live guide. Hands-on lessons in three places (at the kiosk, at the map desk, in the control
// room): below, the real kiosk page (/way/kiosk) or Way Pro's own pages (/way); above, a 3D shopping mall whose kiosk and
// phone are the real kiosk page and phone map of the guide's own venue, so they show exactly what Way Pro does: the
// route, the notice, a closed lift, evacuation. A lesson panel points at the next button, checks on the real page or on
// the server that each step was really done, and can do a step itself ("Show me"). The lessons use only the guide's own
// venue ("🧪 Guide · …", made from the ready-made Lumen Mall) and its own kiosk; "Tidy up" removes them. A quiz after each
// lesson counts towards the certificate. English, Arabic (right to left) and Simplified Chinese. The same engine as the
// Queue Pro live guide.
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
document.title = 'Hipersign Way Pro · ' + T.title;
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

// ---------- the guide's own venue and kiosk (kept in this browser) ----------
const KEY = 'hsWayLive1';
const REG = Object.assign({ venue: '', kiosk: null, token: '' }, store.get(KEY) || {});
const saveReg = () => store.set(KEY, REG);
const DONE = () => store.get('hsWayLiveDone') || {};
const LI = { en: 0, ar: 1, zh: 2 }[lang];
const KID = 'guide';   // the kiosk page's own name for its key in this browser (way.k.guide.key)
const isGuide = v => Object.values(v.name || {}).some(n => Object.values(TEXT).some(t => n === '🧪 ' + t.venue));
const vName = () => Object.fromEntries(LANGS.map(l => [l, '🧪 ' + TEXT[l].venue]));
const getV = () => api('GET', '/api/way/venues/' + REG.venue);
async function makeVenue() {
  const d = JSON.parse(JSON.stringify((window.WAY_DEMOS || []).find(x => x.id === 'mall'))); if (!d) throw new Error('Way Pro is not on this server');
  for (const k of ['id', 'icon', 'type', 'sell']) delete d[k];
  d.name = vName(); d.phone = true;
  d.tours = [{ id: 't1', name: Object.fromEntries(LANGS.map(l => [l, TEXT[l].tours[0]])), stops: ['steps', 'play', 'gelato', 'cinema'] },
    { id: 't2', name: Object.fromEntries(LANGS.map(l => [l, TEXT[l].tours[1]])), stops: ['saffron', 'luma', 'olive'] }];
  for (const l of d.list || []) l.when = { 'Till 22:00': '10:00–22:00', 'All day': '10:00–22:00', 'Till 20:00': '10:00–20:00' }[l.when] || l.when;
  return api('POST', '/api/way/venues', { venue: d });
}
async function ensureVenue() {
  const D = await api('GET', '/api/way');
  let h = (D.venues || []).find(x => x.id === REG.venue) || (D.venues || []).find(isGuide);
  if (!h) h = await makeVenue();
  REG.venue = h.id; saveReg();
  let r = await getV(), v = r.venue;
  // the kiosk starts in the lesson's language
  const want = [lang, ...LANGS.filter(l => l !== lang)];
  if (!r.published || (v.langs || [])[0] !== lang) { v.langs = want; r = await api('PUT', '/api/way/venues/' + REG.venue, v); await api('POST', '/api/way/venues/' + REG.venue + '/publish', { note: T.firstNote }); r = await getV(); v = r.venue; }
  REG.token = v.token || ''; C.V = v; C.Lv = r.live || {}; C.pub = r.published || 0;
  // the guide's kiosk, at Kiosk 1 on the Ground floor
  const ks = D.kiosks || [], have = REG.kiosk && ks.find(k => k.id === REG.kiosk.id && k.venue === REG.venue);
  if (!have) {
    for (const o of ks.filter(k => k.venue === REG.venue)) { try { await api('DELETE', '/api/way/kiosks/' + o.id); } catch (e) { } }   // a stray copy from an earlier visit: its key is not known here
    const p = await api('POST', '/api/way/pair', {}, { anon: true });
    const k = await api('POST', '/api/way/kiosks', { code: p.code, venue: REG.venue, name: T.kioskName, at: 'k1' });
    const c = await api('POST', '/api/way/pair/check', { code: p.code, secret: p.secret }, { anon: true });
    REG.kiosk = { id: k.id, key: c.key };
  }
  try { localStorage.setItem('way.k.' + KID + '.key', REG.kiosk.key); } catch (e) { }
  saveReg();
}
async function setUp(L) {
  await api('GET', '/api/sim');   // an administrator, signed in
  await ensureVenue(); const st = L.setup;
  if (st.clear) { await api('POST', '/api/way/evac', { venue: REG.venue, on: false }); C.Lv = await api('POST', `/api/way/venues/${REG.venue}/live`, { closed: [], shut: [], notice: null }); }
  if (st.two && C.pub < 2) { await api('POST', '/api/way/venues/' + REG.venue + '/publish', { note: T.note }); }
  await poll(true);
  C.start = { pub: C.pub, list: (C.V?.list || []).length };
}
async function tidyUp() {
  try {
    const D = await api('GET', '/api/way');
    for (const k of D.kiosks || []) if (k.id === REG.kiosk?.id || (D.venues || []).some(v => v.id === k.venue && isGuide(v))) { try { await api('DELETE', '/api/way/kiosks/' + k.id); } catch (e) { } }
    for (const v of D.venues || []) if (v.id === REG.venue || isGuide(v)) { try { await api('POST', '/api/way/evac', { venue: v.id, on: false }); } catch (e) { } try { await api('DELETE', '/api/way/venues/' + v.id); } catch (e) { } }
  } catch (e) { }
  try { localStorage.removeItem('way.k.' + KID + '.key'); } catch (e) { }
  REG.venue = ''; REG.kiosk = null; REG.token = ''; saveReg();
}

// ---------- the 3D mall ----------
let scene3d = null, sceneRoom = null;
async function showRoom(r, force) {
  if (sceneRoom === r && scene3d && !force) return; sceneRoom = r;
  scene3d?.dispose?.(); scene3d = null;
  $('#sceneTag').textContent = fill(T.sceneTag, { room: T.rooms[r] });
  const kiosk = REG.kiosk ? `/way/kiosk?id=${KID}3d&l=${lang}` : '', phone = REG.token ? `/way/m/${REG.token}?l=${lang}&f=k1&t=cinema` : '';
  try { if (REG.kiosk) localStorage.setItem('way.k.' + KID + '3d.key', REG.kiosk.key); } catch (e) { }
  scene3d = await import('./live-scene.js').then(m => m.room($('#scene'), { room: r, kiosk, phone, reduced: REDUCED, T })).catch(e => { console.error(e); return null; });
}

// ---------- the page below (the kiosk or Way Pro) and the spotlight ----------
const frame = $('#console'), spot = $('#spot'), bub = $('#bub'), ptr = $('#ptr'), con = $('#con');
const doc = () => { try { return frame.contentDocument; } catch (e) { return null; } };
const vis = el => !!el && el.isConnected && el.getClientRects().length > 0 && getComputedStyle(el).visibility !== 'hidden';
const C = {   // what lessons see
  q: sel => { const d = doc(); try { return d && sel ? d.querySelector(sel) : null; } catch (e) { return null; } },
  qa: sel => { const d = doc(); try { return d ? [...d.querySelectorAll(sel)] : []; } catch (e) { return []; } },
  vis, hash: () => { try { return frame.contentWindow.location.hash || '#'; } catch (e) { return ''; } },
  win: () => frame.contentWindow,
  K: () => { try { return frame.contentWindow.__wk || null; } catch (e) { return null; } },   // the kiosk page's own state
  ed: () => { try { return frame.contentWindow.__way?.ed || null; } catch (e) { return null; } },   // Way Pro's map editor
  unitOf: id => { const e = C.ed(); return e?.M?.units?.find(u => u.p?.id === id)?.id || ''; },
  otherLang: () => lang === 'en' ? 'ar' : 'en',
  V: null, Lv: null, pub: 0, start: {}, T, L: lang, LI,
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
const ICON = { kiosk: '🖐️', desk: '🗺️', control: '🚨' };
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
  wireCert(); store.set('hsWayLiveRoom', v);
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
    if (i === q.right && !quizOk) { quizOk = true; const p = DONE(); p[L.id] = true; store.set('hsWayLiveDone', p); roomBar(L.room); setTimeout(() => { const box = $('#lesson .cert'); if (box) { box.outerHTML = certBox(); wireCert(); } }, 300); }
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
  if (s.view === 'kiosk' && L.room !== 'kiosk') wake3d();
}
// The kiosk in the mall shows the notice, closures and the new map on its start page: a visitor touches it.
function wake3d() { setTimeout(() => { try { const w = scene3d?.frames?.()[0]?.contentWindow?.__wk; if (w && w.S.view === 'idle') w.start(); } catch (e) { } }, 1500); }
function stopLesson() { step = -1; spot.style.display = bub.style.display = 'none'; window.speechSynthesis?.cancel(); }
async function begin() {
  $('#go').disabled = true; busy = true; quizOk = false;
  try { await setUp(L); } catch (e) { busy = false; $('#go').disabled = false; return gate(e); }
  await showRoom(L.room, true); scene3d?.view('wide');
  try { localStorage.setItem('wp-lang', lang); } catch (e) { }
  const url = L.room === 'kiosk' ? `/way/kiosk?id=${KID}&l=${lang}` : `/way?embed=1#v-${REG.venue}-${L.setup.tab || 'map'}`;
  await new Promise(r => { frame.onload = r; frame.src = 'about:blank'; setTimeout(() => { frame.src = url; }, 50); setTimeout(r, 9000); });
  await sleep(1800);
  if (L.room === 'kiosk') for (let i = 0; i < 40 && !(C.K() && C.q('.attract') && (C.K().o?.bundle?.v || 0) >= C.pub); i++) await sleep(500);   // the kiosk has the newest map and waits for a visitor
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
async function poll(force) {
  if ((polling && !force) || !REG.venue) return; polling = true;
  try { const r = await getV(); C.V = r.venue; C.Lv = r.live || {}; C.pub = r.published || 0; } catch (e) { } finally { polling = false; lastPoll = Date.now(); }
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
if (startL && LESSONS.some(l => l.id === startL)) intro(LESSONS.find(l => l.id === startL)); else listRoom(ROOM_ORDER.includes(store.get('hsWayLiveRoom')) ? store.get('hsWayLiveRoom') : 'kiosk');
window.LIVE = { C, LESSONS, REG, go: i => go(i), get step() { return step; }, get view() { return view; } };
window.LIVE_READY = true;
