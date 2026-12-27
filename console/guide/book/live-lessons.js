// 27 Dec 2026: the Book Pro live guide's lessons, in three places: at the doors (what everybody does on a door panel),
// the office manager's desk (editors: rooms, the day view, pairing, the panels' settings and signage) and the IT office
// (administrators). Each lesson says how to set it up and its steps. A step names the element to point at (target): in
// the door lessons it is on the real door page (/door, as the guide's own virtual panel), in the others in the console.
// It says when the step is done (checked on the server: c.SP is /api/spaces, c.PN /api/panels, c.DS the door signage,
// c.S /api/state), and what "Show me" does. The words are in live-text.js, in English, Arabic and Chinese.
//
// The lessons only use the guide's own rooms (named "🧪 Guide · …") and its virtual door panels, which "Tidy up" removes
// with everything else the lessons made (a room, a paired panel, a signage slide, a user). The customer's rooms, panels
// and calendars are not touched.
export const ROOM_ORDER = ['door', 'desk', 'admin'];
// The guide's three rooms, each with a virtual door panel in the 3D corridor.
export const GROOMS = ['board', 'huddle', 'training'];

const S = {
  nav: (id, page) => ({ id, target: c => c.q(`a[href="#${page}"]`), done: c => c.hash() === '#' + page, show: (c, el) => el.click() }),
  click: (id, sel, done, extra = {}) => ({ id, target: c => typeof sel === 'function' ? sel(c) : c.q(sel), done, show: (c, el) => el.click(), ...extra }),
  type: (id, sel, value, ok = (c, v) => v.trim().length > 1) => ({ id, target: c => c.q(sel), need: c => c.vis(c.q(sel)), done: c => ok(c, c.q(sel)?.value || ''), show: (c, el) => c.set(el, value(c)) }),
  select: (id, sel, value, extra = {}) => ({ id, target: c => c.q(sel), need: c => c.vis(c.q(sel)), done: c => c.q(sel)?.value === value(c), show: (c, el) => c.set(el, value(c)), ...extra }),
  watch: (id, view, wait = 7000) => ({ id, view, srv: true, done: () => false, wait }),
  look: (id, sel) => ({ id, target: c => typeof sel === 'function' ? sel(c) : c.q(sel), manual: true, optional: true, done: () => false }),
};
// A row of a console table that names the guide's room or panel, and a button in it.
const row = (c, name) => c.qa('#rbBody tr').find(tr => (tr.querySelector('b')?.textContent || '').trim() === name || (tr.querySelector('b')?.textContent || '').replace(/^⋮⋮\s*/, '').trim() === name);
const rowBtn = (c, name, act) => row(c, name)?.querySelector(`[data-rb=${act}]`) || null;

export const LESSONS = [
  // ---------------- At the doors (everybody) ----------------
  { id: 'read', room: 'door', setup: { door: 'board', meetings: 'board' }, final: 'board',
    steps: [S.look('word', '#word'), S.look('line', '#line'), S.look('day', '#agenda')] },
  { id: 'book', room: 'door', setup: { door: 'huddle', free: 'huddle' }, final: 'huddle',
    steps: [
      S.click('open', '[data-a=book]', c => c.vis(c.q('#sheet .lens')), { view: 'huddle' }),
      S.click('len', '#sheet [data-m="15"]', c => !!c.q('#sheet [data-m="15"].on') || !!c.sp('huddle')?.now, { need: c => c.vis(c.q('#sheet .lens')) || !!c.sp('huddle')?.now }),
      S.click('go', '#sheet [data-x=go]', c => !!c.sp('huddle')?.now, { srv: true }),
      S.watch('watch', 'huddle', 6000),
    ] },
  { id: 'extend', room: 'door', setup: { door: 'huddle', busy: 'huddle' }, final: 'huddle',
    steps: [
      S.click('extend', '[data-a=extend]', c => !!c.sp('huddle')?.now && c.start.end && +new Date(c.sp('huddle').now.end) > c.start.end, { srv: true, view: 'huddle' }),
      S.watch('watch', 'huddle', 5000),
    ] },
  { id: 'end', room: 'door', setup: { door: 'huddle', busy: 'huddle' }, final: 'huddle',
    steps: [
      { id: 'arm', target: c => c.q('[data-a=end]'), view: 'huddle', done: c => (c.q('[data-a=end]')?.textContent || '') === c.endSure || !c.sp('huddle')?.now, show: (c, el) => el.click() },
      { id: 'end', target: c => c.q('[data-a=end]'), srv: true, done: c => !!c.sp('huddle') && !c.sp('huddle').now,
        show: (c, el) => { if ((el.textContent || '') !== c.endSure) el.click(); setTimeout(() => c.q('[data-a=end]')?.click(), 150); } },   // the button asks once more
      S.watch('watch', 'huddle', 5000),
    ] },
  { id: 'checkin', room: 'door', setup: { door: 'training', soon: 'training' }, final: 'training',
    steps: [
      S.look('word', '#word'),
      S.click('checkin', '[data-a=checkin]', c => { const b = c.DOOR; return !!(b && ((b.now && b.now.checkedIn) || (b.next && b.next.checkedIn))); }, { srv: true, view: 'training' }),
      S.watch('watch', 'training', 5000),
    ] },
  // ---------------- The office manager's desk (editors) ----------------
  { id: 'addroom', room: 'desk', makes: ['room'], setup: { page: 'booking' }, final: 'wide',
    steps: [
      S.click('open', '[data-rb=add]', c => c.vis(c.q('#rN'))),
      S.type('name', '#rN', c => c.newRoom(), (c, v) => v.trim().length > 2),
      S.type('seats', '#rC', () => '6', (c, v) => +v > 0),
      S.click('add', '#mok', c => (c.SP?.spaces || []).some(s => !c.start.room.has(s.id)), { srv: true, need: c => c.vis(c.q('#rN')) }),
    ] },
  { id: 'drag', room: 'desk', setup: { page: 'booking', free: 'huddle' }, final: 'huddle',
    steps: [
      { id: 'drag', target: c => c.lane('huddle'), view: 'huddle', done: c => c.vis(c.q('#rbkT')) || (c.sp('huddle')?.today || []).length > 0, show: (c, el) => c.dragBook(el) },
      S.type('title', '#rbkT', c => c.T.dragTitle, (c, v) => v.trim() === c.T.dragTitle),
      S.click('book', '#mok', c => (c.sp('huddle')?.today || []).some(m => m.title === c.T.dragTitle), { srv: true, need: c => c.vis(c.q('#rbkT')) }),
      S.watch('watch', 'huddle', 5000),
    ] },
  { id: 'pair', room: 'desk', makes: ['panel'], setup: { page: 'booking', pairCode: true }, final: 'wide',
    steps: [
      { id: 'code', manual: true, done: () => false },
      S.click('open', '[data-rb=pair]', c => c.vis(c.q('#pC'))),
      S.type('type', '#pC', c => c.code, (c, v) => v.replace(/\D/g, '') === c.code),
      S.select('room', '#pR', c => c.gid('board')),
      S.type('name', '#pN', c => c.T.pairName, (c, v) => v.trim() === c.T.pairName),
      S.click('pair', '#mok', c => (c.SP?.spaces || []).some(s => (s.panels || []).some(p => !c.start.panel.has(p.id) && p.name === c.T.pairName)), { srv: true, need: c => c.vis(c.q('#pC')) }),
    ] },
  { id: 'split', room: 'desk', setup: { page: 'booking', display: 'booking', slide: true }, final: 'training',
    steps: [
      S.click('open', c => rowBtn(c, c.pname('training'), 'pedit'), c => c.vis(c.q('#qD'))),
      S.select('shows', '#qD', () => 'split'),
      S.click('save', '#mok', c => (c.PN || []).some(p => p.id === c.pid('training') && p.display === 'split'), { srv: true, need: c => c.vis(c.q('#qD')), view: 'training' }),
      S.watch('watch', 'training', 6000),
    ] },
  { id: 'signage', room: 'desk', setup: { page: 'booking/signage', noSlide: true, splitOn: true }, final: 'training',
    steps: [
      S.click('add', '[data-dsadd=text]', c => c.qa('#dsRows input[data-f=title]').some(x => !x.value) || (c.DS || []).some(i => i.title === c.T.slideTitle)),
      { id: 'title', target: c => c.qa('#dsRows input[data-f=title]').find(x => !x.value || x.value === c.T.slideTitle), need: c => c.qa('#dsRows input[data-f=title]').length > 0,
        done: c => c.qa('#dsRows input[data-f=title]').some(x => x.value === c.T.slideTitle), show: (c, el) => c.set(el, c.T.slideTitle) },
      S.click('save', '#dsSave', c => (c.DS || []).some(i => i.title === c.T.slideTitle), { srv: true, view: 'training' }),
      S.watch('watch', 'training', 7000),
    ] },
  { id: 'checkinset', room: 'desk', setup: { page: 'booking', checkInOff: 'huddle' }, final: 'wide',
    steps: [
      S.click('open', c => rowBtn(c, c.gname('huddle'), 'edit'), c => c.vis(c.q('#rCi'))),
      S.select('mins', '#rCi', () => '10'),
      S.click('save', '#mok', c => c.sp('huddle')?.checkInMin === 10, { srv: true, need: c => c.vis(c.q('#rCi')) }),
    ] },
  // ---------------- The IT office (administrators) ----------------
  { id: 'calendars', room: 'admin', setup: { page: 'booking' }, final: 'wide',
    steps: [
      S.nav('nav', 'booking/calendars'),
      S.look('rows', '#rbBody table'),
      S.click('test', c => rowBtn(c, c.gname('board'), 'test'), c => c.qa('#toasts .toast').some(t => /\d/.test(t.textContent)), { need: c => c.hash() === '#booking/calendars' }),
    ] },
  { id: 'reports', room: 'admin', setup: { page: 'booking' }, final: 'wide',
    steps: [
      S.nav('nav', 'booking/reports'),
      S.click('days', '[data-rpd="7"]', c => !!c.q('[data-rpd="7"].on'), { need: c => c.hash() === '#booking/reports' }),
      S.look('kpis', '#rbBody .kpis'),
    ] },
  { id: 'users', room: 'admin', makes: ['user'], setup: { page: 'booking' }, final: 'wide',
    steps: [
      S.nav('nav', 'users'),
      S.click('open', '[data-act=adduser]', c => c.vis(c.q('#uN')), { need: c => c.hash() === '#users' }),
      S.type('name', '#uN', c => c.T.userName),
      S.type('login', '#uU', c => c.freeLogin(), (c, v) => v.trim().length > 2 && !(c.S?.users || []).some(u => u.username === v.trim() && c.start.user.has(u.id))),
      S.type('pw', '#uP', () => 'Guide-editor-2026!', (c, v) => v.length >= 8),
      S.select('role', '#uR', () => 'Editor'),
      S.click('add', '#mok', c => (c.S?.users || []).some(u => !c.start.user.has(u.id)), { srv: true, need: c => c.vis(c.q('#uN')) }),
    ] },
  { id: 'licence', room: 'admin', setup: { page: 'booking' }, final: 'wide',
    steps: [S.nav('nav', 'features'), S.look('mid', '.ftmeta'), S.look('prod', c => c.qa('#view section.ftsec').find(s => /Book Pro/.test(s.textContent)) || c.q('#view section.ftsec'))] },
  { id: 'eventlog', room: 'admin', setup: { page: 'booking' }, final: 'wide',
    steps: [S.nav('nav', 'logs'), S.type('search', '#lq', c => c.T.logWord, (c, v) => v.trim().length > 2), S.look('rows', '#lb')] },
];
