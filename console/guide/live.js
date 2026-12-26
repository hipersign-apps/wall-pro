// 26 Dec 2026: the Sign Pro live guide. The first lesson, "Put your first picture on the lobby TV": the real console
// on the right, a 3D hotel lobby above it whose TV is a Simulator virtual screen (the real Sign Pro player), and a
// lesson panel that points at the next button, checks on the server that each step was really done, and can do a
// step itself ("Show me"). It never touches real screens: the lesson makes its own virtual screen, picture and
// playlist, and "Tidy up" takes them away again.
import { TEXT, VENUES } from './live-text.js';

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
$('#tSub').textContent = T.title; $('#tVoice').textContent = T.voice; $('#tBack').textContent = T.back;
$('#lang').value = lang;
$('#lang').onchange = e => { try { localStorage.setItem('wp-lang', e.target.value); } catch (er) { } const u = new URL(location.href); u.searchParams.set('lang', e.target.value); location.href = u.href; };
const esc = s => String(s).replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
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
vbtn.onclick = () => { voiceOn = !voiceOn; store.set('hsLiveVoice', voiceOn); vset(); if (!voiceOn) speechSynthesis?.cancel(); };
const FEMALE = /female|woman|zira|aria|jenny|sonia|libby|samantha|victoria|karen|moira|tessa|fiona|serena|hoda|salma|zariyah|amira|laila|mariam|huihui|xiaoxiao|xiaoyi|yaoyao|ting-?ting|mei-?jia|lili|google (uk english female|us english)/i;
const MALE = /\bmale\b|david|mark|guy|ryan|george|daniel|alex|fred|naayf|hamed|kangkang|yunxi|yunyang/i;
function pickVoice() {
  const vs = (window.speechSynthesis && speechSynthesis.getVoices()) || []; const want = { en: 'en', ar: 'ar', zh: 'zh' }[lang];
  const mine = vs.filter(v => v.lang.toLowerCase().startsWith(want));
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
window.speechSynthesis && speechSynthesis.addEventListener?.('voiceschanged', () => { });

// ---------- venues (the hotel lobby first; the others follow) ----------
$('#venues').innerHTML = VENUES.map(v => `<button type="button" class="venue${v.id === 'lobby' ? ' on' : ''}"${v.id === 'lobby' ? '' : ' disabled'}>${v.icon} ${esc(v[lang])}${v.id === 'lobby' ? '' : ` <small>· ${esc(T.soon)}</small>`}</button>`).join('');

// ---------- the 3D lobby ----------
const scene3d = await import('./live-scene.js').then(m => m.lobby($('#scene'), { reduced: REDUCED, T })).catch(e => { console.error(e); return null; });
$('#sceneTag').textContent = T.sceneTag;

// ---------- the lesson's own things on the server ----------
const KEY = 'hsLiveGuide1';
let S = null;   // { screen, key, media, playlist }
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
async function setUp() {
  const sim = await api('GET', '/api/sim');   // 401/403: not signed in as an administrator
  const ds = await api('GET', '/api/ds');
  const old = store.get(KEY);
  if (old && sim.screens.some(s => s.id === old.screen) && ds.playlists.some(p => p.id === old.playlist)) S = old;
  else if (sim.screens.find(s => s.name === '🧪 ' + T.screenName) && ds.playlists.find(p => p.name === T.playlist && p.items?.[0]?.src)) {
    // Made in this language before, in another browser: used again rather than made twice.
    const sc = sim.screens.find(s => s.name === '🧪 ' + T.screenName), pl = ds.playlists.find(p => p.name === T.playlist);
    S = { screen: sc.id, key: sc.key, media: pl.items[0].src, playlist: pl.id }; store.set(KEY, S);
  }
  else {
    const fd = new FormData(); fd.append('file', await welcomePicture(), 'guide-lobby-welcome.png');
    const m = await api('POST', '/api/media', fd);
    const pl = await api('PUT', '/api/ds/playlists', { name: T.playlist, items: [{ kind: 'media', src: m.id, secs: 20, transition: 'fade' }] });
    const sc = await api('POST', '/api/sim/screens', { name: T.screenName, orientation: 'landscape' });
    S = { screen: sc.id, key: sc.key, media: m.id, playlist: pl.id }; store.set(KEY, S);
  }
  // A lesson starts from an empty TV: a Play now left from an earlier try is ended.
  const plan = await api('GET', `/api/ds/players/${S.screen}/plan`).catch(() => null);
  if (plan?.playing?.source === 'playnow' && plan.playing.entry) await api('DELETE', '/api/ds/schedule/' + plan.playing.entry).catch(() => { });
}
async function tidyUp() {
  if (!S) return;
  // The Play now made in the lesson first (a playlist still used by the schedule is not removed), then the rest.
  const ds = await api('GET', '/api/ds').catch(() => null);
  for (const e of (ds?.events || []).filter(e => e.content === 'playlist:' + S.playlist)) await api('DELETE', '/api/ds/schedule/' + e.id).catch(() => { });
  await api('DELETE', '/api/sim/screens/' + S.screen).catch(() => { });
  await api('DELETE', '/api/ds/playlists/' + S.playlist).catch(() => { });
  await api('DELETE', '/api/sources/' + S.media).catch(() => { });
  store.set(KEY, null); S = null;
}

// ---------- the console and the spotlight ----------
const frame = $('#console'), spot = $('#spot'), bub = $('#bub'), ptr = $('#ptr'), con = $('#con');
const doc = () => { try { return frame.contentDocument; } catch (e) { return null; } };
const q = sel => { const d = doc(); return d ? d.querySelector(sel) : null; };
const visible = el => !!el && el.getClientRects().length > 0 && getComputedStyle(el).visibility !== 'hidden';
function place(el, text) {
  if (!visible(el)) { spot.style.display = bub.style.display = 'none'; return; }
  const r = el.getBoundingClientRect(), pad = 6;
  if (r.bottom < 0 || r.top > frame.clientHeight) el.scrollIntoView({ block: 'center' });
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
  const r = el.getBoundingClientRect();
  ptr.style.display = 'block';
  if (!ptr.style.left) Object.assign(ptr.style, { left: con.clientWidth / 2 + 'px', top: con.clientHeight - 40 + 'px' });
  await sleep(30); Object.assign(ptr.style, { left: r.left + Math.min(r.width / 2, 40) + 'px', top: r.top + r.height / 2 + 'px' });
  await sleep(REDUCED ? 100 : 1000); act(); await sleep(400); ptr.style.display = 'none';
}

// ---------- the lesson ----------
let planNow = null; const playing = () => planNow?.playing?.source === 'playnow' && planNow.playing.content === 'playlist:' + S.playlist;
const shows = () => planNow?.player?.content === 'playlist:' + S.playlist;
const STEPS = [
  { id: 'find', target: () => q(`[data-dg="pnscreen"][data-id="${S.screen}"]`) || [...(doc()?.querySelectorAll('[data-dg="playnow"],[data-dg="pn"]') || [])][0],
    done: () => visible(q('#pnC')), show: el => el.click() },
  { id: 'choose', target: () => q('#pnC'), need: () => visible(q('#pnC')),
    done: () => q('#pnC')?.value === 'playlist:' + S.playlist,
    show: el => { el.value = 'playlist:' + S.playlist; el.dispatchEvent(new Event('change', { bubbles: true })); } },
  { id: 'play', target: () => q('#mok'), need: () => visible(q('#pnC')) || visible(q('.askbox')),
    done: () => visible(q('.askbox')) || playing(), show: el => el.click() },
  { id: 'confirm', target: () => q('.askbox [data-yes]'), need: () => visible(q('.askbox')) || playing(),
    done: () => playing(), show: el => el.click() },
  { id: 'watch', target: () => null, done: () => shows(), wait: 25000 },
];
let step = -1, busy = false, watchStart = 0, quizDone = false;
function draw() {
  const L = $('#lesson');
  if (step < 0) {
    L.innerHTML = `<div class="kick">${esc(T.lessonKick)}</div><h1>${esc(T.lessonTitle)}</h1><div class="say">${esc(T.intro)}</div>
      <div class="acts"><button class="b1" id="go" type="button">${esc(T.start)}</button></div><p class="note">${esc(T.safe)}</p>${cert()}`;
    $('#go').onclick = begin; return;
  }
  if (step >= STEPS.length) {
    L.innerHTML = `<div class="kick">${esc(T.lessonKick)}</div><h1>${esc(T.wellDone)}</h1><div class="say">${esc(T.doneSay)}</div>
      <div class="quiz" id="quiz"><b>${esc(T.quiz.q)}</b>${T.quiz.a.map((a, i) => `<button type="button" data-i="${i}">${esc(a)}</button>`).join('')}</div><div id="qr" class="note"></div>
      ${cert()}<div class="acts"><button class="b2" id="again" type="button">${esc(T.again)}</button><button class="b2" id="tidy" type="button">${esc(T.tidy)}</button></div>`;
    L.querySelectorAll('#quiz button').forEach(b => b.onclick = () => {
      const i = +b.dataset.i; b.classList.add(i === T.quiz.right ? 'right' : 'wrong'); $('#qr').textContent = i === T.quiz.right ? T.quiz.yes : T.quiz.no;
      if (i === T.quiz.right && !quizDone) { quizDone = true; const p = store.get('hsLiveDone') || {}; p.lobby1 = true; store.set('hsLiveDone', p); setTimeout(draw, 1600); }
    });
    $('#again').onclick = async () => { busy = true; await setUp().catch(() => { }); busy = false; step = -1; quizDone = false; frame.contentWindow.location.reload(); draw(); };
    $('#tidy').onclick = async () => { $('#tidy').disabled = true; await tidyUp(); location.reload(); };
    return;
  }
  L.innerHTML = `<div class="kick">${esc(T.lessonKick)}</div><h1>${esc(T.lessonTitle)}</h1>
    <ol class="steps">${STEPS.map((s, i) => `<li class="${i < step ? 'done' : i === step ? 'now' : ''}"><span class="n">${i < step ? '✓' : i + 1}</span><span>${esc(T.steps[s.id].short)}</span></li>`).join('')}</ol>
    <div class="say" id="sayBox">${esc(T.steps[STEPS[step].id].say)}</div>
    <div class="acts">${STEPS[step].show ? `<button class="b1" id="show" type="button">▶ ${esc(T.showMe)}</button><button class="b2" id="try" type="button">✋ ${esc(T.letMe)}</button>` : ''}<button class="b2" id="rep" type="button">🔁 ${esc(T.repeat)}</button></div>`;
  $('#rep').onclick = () => say(T.steps[STEPS[step].id].say);
  if ($('#show')) $('#show').onclick = async () => { const s = STEPS[step], el = s.target(); if (!el || busy) return; busy = true; await pointAndDo(el, () => s.show(el)); busy = false; };
  if ($('#try')) $('#try').onclick = () => say(T.steps[STEPS[step].id].tip);
}
function cert() {
  const p = store.get('hsLiveDone') || {}; const n = Object.keys(p).length, of = T.lessonsPlanned;
  return `<div class="cert">🎓 ${esc(T.cert.replace('{n}', n).replace('{of}', of))}<div class="bar"><i style="width:${Math.round(n / of * 100)}%"></i></div></div>`;
}
function go(i) {
  step = i; draw();
  if (step < STEPS.length) {
    const s = STEPS[step]; say(T.steps[s.id].say);
    if (s.id === 'watch') { watchStart = Date.now(); scene3d?.view('close'); }
  } else { spot.style.display = bub.style.display = 'none'; scene3d?.view('close'); say(T.doneSay); }
}
async function begin() {
  $('#go').disabled = true; busy = true;
  try { await setUp(); } catch (e) { busy = false; return gate(e); }
  busy = false; scene3d?.screen('/signage?simkey=' + encodeURIComponent(S.key));
  frame.src = '/?lang=' + lang + '#signage'; scene3d?.view('wide'); go(0);
}
function gate(e) {
  const signIn = e.status === 401 || e.status === 403;
  $('#gT').textContent = signIn ? T.gate.title : T.gate.errTitle; $('#gP').textContent = signIn ? T.gate.text : e.message;
  $('#gA').textContent = T.gate.btn; $('#gA').href = '/'; $('#gate').style.display = 'grid';
}

// The loop: where the next button is, and whether the step is done (the screen's plan is read from the server).
let polling = false;
setInterval(async () => {
  if (step < 0 || step >= STEPS.length || busy) return;
  const s = STEPS[step];
  if (step >= 2 && !polling) { polling = true; planNow = await api('GET', `/api/ds/players/${S.screen}/plan`).catch(() => planNow); polling = false; }
  if (s.need && !s.need() && step > 0) return go(0);   // the window was closed: back to the first step
  if (s.done()) return go(step + 1);
  if (s.wait && Date.now() - watchStart > s.wait) return go(step + 1);   // the TV is slow to report: carry on anyway
  place(s.target?.(), s.target ? T.steps[s.id].bubble : '');
  if (!s.target) spot.style.display = bub.style.display = 'none';
}, 400);
addEventListener('resize', () => scene3d?.resize());

// Who is here: a signed-in administrator can start; anyone else is asked to sign in first.
api('GET', '/api/sim').then(() => { }, e => { if (e.status === 401 || e.status === 403) gate(e); });
scene3d?.screen(null);
draw();
window.LIVE_READY = true;
