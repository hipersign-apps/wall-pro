// 26 Dec 2026: the Wall Pro live guide's lessons, in three places: the security control room (operators), the
// operations centre (editors: sources, grids, schedules, alarms) and the IT office (administrators). Each lesson says
// how to set it up (always the same starting point: the guide's own layouts, with the Simulator's demo cameras and
// PCs), and its steps. A step names the console element to point at (target), when it is done (checked in the console
// and on the server), and what "Show me" does. The words are in live-text.js, in English, Arabic and Chinese.
//
// What a lesson makes (a layout, a source, a schedule, an alarm rule, a user) is noted while it runs, so the next try
// and "Tidy up" remove it and nothing else. Lessons only use the guide's layouts (folder "Guide") and the Simulator's
// demo sources (🧪); the wall they change is the controller's main wall.

// The guide's layouts, as parts of the wall (x, y, w, h from 0 to 1), with the Simulator's demo sources.
export const LAYOUTS = {
  day: [['sim-dash', 0, 0, .5, 1], ['sim-cam1', .5, 0, .25, .5], ['sim-cam2', .75, 0, .25, .5], ['sim-cam3', .5, .5, .25, .5], ['sim-cam4', .75, .5, .25, .5]],
  night: [['sim-cam1', 0, 0, .5, .5], ['sim-cam2', .5, 0, .5, .5], ['sim-cam3', 0, .5, .5, .5], ['sim-cam4', .5, .5, .5, .5]],
  practice: [['sim-dash', 0, 0, .5, 1]],
  messy: [['sim-cam1', .04, .06, .3, .35], ['sim-cam2', .42, .02, .22, .3], ['sim-cam3', .1, .55, .38, .38], ['sim-cam4', .62, .45, .3, .45]],
  empty: [],
  gate: [['sim-cam4', 0, 0, .75, 1], ['sim-cam2', .75, 0, .25, .5], ['sim-cam1', .75, .5, .25, .5]],
};
export const ROOM_ORDER = ['control', 'ops', 'admin'];

const onWall = c => (c.S?.layouts || []).find(l => l.id === c.S?.onWall);
const winOf = (c, src, lay) => ((lay ? (c.S?.layouts || []).find(l => l.id === c.lay(lay)) : onWall(c))?.wins || []).find(w => w.src === src);
const hasOnWall = (c, src) => !!winOf(c, src);
const madeNamed = (c, kind, name) => (c.list(kind) || []).find(x => (x.name || x.username) === name && !c.start[kind]?.has(x.id));

const S = {
  nav: (id, page) => ({ id, target: c => c.q(`a[href="#${page}"]`), done: c => c.hash() === '#' + page, show: (c, el) => el.click() }),
  click: (id, sel, done, extra = {}) => ({ id, target: c => c.q(typeof sel === 'function' ? sel(c) : sel), done, show: (c, el) => el.click(), ...extra }),
  type: (id, sel, value, ok = (c, v) => v.trim().length > 1) => ({ id, target: c => c.q(sel), need: c => c.vis(c.q(sel)), done: c => ok(c, c.q(sel)?.value || ''), show: (c, el) => c.set(el, value(c)) }),
  select: (id, sel, value, extra = {}) => ({ id, target: c => c.q(sel), need: c => c.vis(c.q(sel)), done: c => c.q(sel)?.value === value(c), show: (c, el) => c.set(el, value(c)), ...extra }),
  check: (id, sel) => ({ id, target: c => c.q(sel), need: c => c.vis(c.q(sel)), done: c => !!c.q(sel)?.checked, show: (c, el) => el.click() }),
  watch: (id, view, wait = 9000) => ({ id, view, srv: true, done: () => false, wait }),
  look: (id, sel) => ({ id, target: c => c.q(sel), manual: true, optional: true, done: () => false }),
};
const selWin = (id, lay, src) => S.click(id, c => `#props [data-act=selwin][data-id="${winOf(c, src, lay)?.id}"]`, c => c.vis(c.q('#props [data-act=fitcell]')) && c.q('#pSrc')?.value === src);

export const LESSONS = [
  // ---------------- The security control room (operators) ----------------
  { id: 'recall', room: 'control', setup: { recall: 'day', page: 'wall' }, final: 'wall',
    steps: [
      S.click('tab', c => `#tabs [data-act=tab][data-id="${c.lay('night')}"]`, c => c.S?.onWall === c.lay('night'), { view: 'wall' }),
      S.watch('watch', 'wall'),
    ] },
  { id: 'add', room: 'control', setup: { recall: 'practice', page: 'wall' }, final: 'wall',
    steps: [
      S.click('pick', '#srclist [data-act=addsrc][data-id="sim-cam4"]', c => hasOnWall(c, 'sim-cam4'), { srv: true, view: 'wall' }),
      S.watch('watch', 'wall'),
    ] },
  { id: 'fill', room: 'control', setup: { recall: 'day', page: 'wall' }, final: 'wall',
    steps: [
      selWin('sel', 'day', 'sim-cam2'),
      S.click('fit', '#props [data-act=fitcell]', c => { const w = winOf(c, 'sim-cam2'), W = c.S?.wall; return !!w && !!W && w.w >= W.dw - 2 && w.h >= W.dh - 2; }, { srv: true, view: 'wall' }),
      S.watch('watch', 'wall'),
    ] },
  { id: 'quick', room: 'control', setup: { recall: 'messy', page: 'wall' }, final: 'wall',
    steps: [
      S.click('open', '[data-act=quickl]', c => c.vis(c.q('#qlS'))),
      S.click('pick', '[data-ql="2x2"]', c => { const l = onWall(c), W = c.S?.wall; if (!l || !W) return false; const ww = W.cols * W.dw, wh = W.rows * W.dh; return l.wins.length === 4 && l.wins.every(w => Math.abs(w.w - ww / 2) < 4 && Math.abs(w.h - wh / 2) < 4); }, { srv: true, view: 'wall', need: c => c.vis(c.q('#qlS')) }),
      S.watch('watch', 'wall'),
    ] },
  { id: 'message', room: 'control', setup: { recall: 'day', page: 'wall', clearMsg: true }, final: 'wall',
    steps: [
      S.click('open', '#tools [data-act=wallmsg]', c => c.vis(c.q('#wmT'))),
      S.type('text', '#wmT', c => c.T.msgText),
      S.select('kind', '#wmS', () => 'warning'),
      S.click('show', '#mok', c => (c.S?.messages || []).length > 0, { srv: true, need: c => c.vis(c.q('#wmT')) }),
      S.watch('watch', 'wall', 7000),
      S.click('clear', '#stats [data-act=wallmsg]', c => c.vis(c.q('#wmC')) || !(c.S?.messages || []).length),
      S.click('down', '#wmC', c => !(c.S?.messages || []).length, { srv: true }),
    ] },
  { id: 'saveas', room: 'control', makes: ['layout'], setup: { recall: 'day', page: 'wall' }, final: 'wide',
    steps: [
      S.click('open', '[data-act=saveas]', c => c.vis(c.q('.modal input'))),
      S.type('name', '.modal input', c => c.T.saveName, (c, v) => v.trim() === c.T.saveName),
      S.click('save', '#mok', c => !!madeNamed(c, 'layout', c.T.saveName), { srv: true, need: c => c.vis(c.q('.modal input')) }),
      { id: 'tabnew', target: c => c.q(`#tabs [data-act=tab][data-id="${madeNamed(c, 'layout', c.T.saveName)?.id}"]`), manual: true, done: () => false },
    ] },
  { id: 'routing', room: 'control', setup: { recall: 'day', page: 'wall' }, final: 'wall',
    steps: [
      S.nav('nav', 'routing'),
      S.click('win', c => `.rtwbox[data-rtdest="main|${winOf(c, 'sim-cam1', 'day')?.id}"]`, c => !!c.q(`.rtwbox.sel[data-rtdest="main|${winOf(c, 'sim-cam1', 'day')?.id}"]`) || hasOnWall(c, 'sim-news'), { need: c => c.hash() === '#routing' }),
      S.click('src', '.rtt[data-rtsrc="sim-news"]', c => hasOnWall(c, 'sim-news'), { srv: true, view: 'wall' }),
      S.watch('watch', 'wall'),
    ] },
  // ---------------- The operations centre (editors) ----------------
  { id: 'addsrc', room: 'ops', makes: ['source'], setup: { recall: 'day', page: 'wall' }, final: 'wide',
    steps: [
      S.nav('nav', 'sources'),
      S.click('open', '[data-act=addsrcm]', c => c.vis(c.q('#fN')), { need: c => c.hash() === '#sources' }),
      S.type('name', '#fN', c => c.T.srcName, (c, v) => v.trim() === c.T.srcName),
      S.type('addr', '#fA', () => 'rtsp://10.20.4.61:554/Streaming/Channels/101', (c, v) => /^rtsp:\/\/.+/.test(v.trim())),
      S.click('add', '#mok', c => !!madeNamed(c, 'source', c.T.srcName), { srv: true, need: c => c.vis(c.q('#fN')) }),
    ] },
  { id: 'grid', room: 'ops', setup: { recall: 'empty', page: 'wall' }, final: 'wall',
    steps: [
      S.click('open', '[data-act=gridm]', c => c.vis(c.q('#gC'))),
      S.type('cols', '#gC', () => '2', (c, v) => v.trim() === '2'),
      S.type('rows', '#gR', () => '2', (c, v) => v.trim() === '2'),
      S.check('fill', '#gF'),
      { id: 'tick', need: c => c.vis(c.q('#gC')), target: c => ['sim-cam1', 'sim-cam2', 'sim-cam3', 'sim-cam4'].map(s => c.q(`[data-gs="${s}"]`)).find(x => x && !x.checked) || null,
        done: c => ['sim-cam1', 'sim-cam2', 'sim-cam3', 'sim-cam4'].every(s => c.q(`[data-gs="${s}"]`)?.checked), show: c => { for (const s of ['sim-cam1', 'sim-cam2', 'sim-cam3', 'sim-cam4']) { const x = c.q(`[data-gs="${s}"]`); if (x && !x.checked) x.click(); } } },
      S.click('apply', '#mok', c => ['sim-cam1', 'sim-cam2', 'sim-cam3', 'sim-cam4'].every(s => hasOnWall(c, s)), { srv: true, view: 'wall', need: c => c.vis(c.q('#gC')) }),
      S.watch('watch', 'wall'),
    ] },
  { id: 'border', room: 'ops', setup: { recall: 'day', page: 'wall' }, final: 'wall',
    steps: [
      selWin('sel', 'day', 'sim-cam4'),
      S.click('border', '#pBd', c => !!winOf(c, 'sim-cam4')?.border, { srv: true }),
      S.click('flash', '#pBl', c => !!winOf(c, 'sim-cam4')?.blink, { srv: true, view: 'wall' }),
      S.watch('watch', 'wall', 7000),
    ] },
  { id: 'schedule', room: 'ops', makes: ['schedule'], setup: { recall: 'day', page: 'wall' }, final: 'wide',
    steps: [
      S.nav('nav', 'layouts'),
      S.select('what', '#scL', c => c.lay('night'), { need: c => c.hash() === '#layouts' }),
      S.type('time', '#scT', () => '23:30', (c, v) => v === '23:30'),
      S.click('add', '#schf button.pri', c => (c.list('schedule') || []).some(s => !c.start.schedule.has(s.id) && s.lay === c.lay('night')), { srv: true }),
    ] },
  { id: 'tour', room: 'ops', setup: { recall: 'day', page: 'wall', tourOff: true }, final: 'wall',
    steps: [
      S.nav('nav', 'layouts'),
      { id: 'tick', need: c => c.hash() === '#layouts', target: c => ['day', 'night'].map(k => c.q(`[data-tour="${c.lay(k)}"]`)).find(x => x && !x.checked) || null,
        done: c => ['day', 'night'].every(k => c.q(`[data-tour="${c.lay(k)}"]`)?.checked), show: c => { for (const k of ['day', 'night']) { const x = c.q(`[data-tour="${c.lay(k)}"]`); if (x && !x.checked) x.click(); } } },
      S.type('secs', '#tS', () => '10', (c, v) => +v === 10),
      S.click('start', '[data-act=tourgo]', c => !!c.S?.settings?.tourOn, { srv: true, view: 'wall' }),
      S.watch('watch', 'wall', 14000),
      S.click('stop', '[data-act=tourgo]', c => !c.S?.settings?.tourOn, { srv: true }),
    ] },
  { id: 'alarm', room: 'ops', makes: ['alarm'], setup: { recall: 'day', page: 'wall', clearAlarms: true }, final: 'wall',
    steps: [
      S.nav('nav', 'alarms'),
      S.click('open', '[data-act=newalarm]', c => c.vis(c.q('#arN')), { need: c => c.hash() === '#alarms' }),
      S.type('name', '#arN', c => c.T.alarmName, (c, v) => v.trim() === c.T.alarmName),
      S.select('layout', '#arL', c => c.lay('gate')),
      S.type('msg', '#arM', c => c.T.alarmMsg),
      S.click('add', '#mok', c => !!madeNamed(c, 'alarm', c.T.alarmName), { srv: true, need: c => c.vis(c.q('#arN')) }),
      S.click('test', c => `[data-act=alarmtest][data-id="${madeNamed(c, 'alarm', c.T.alarmName)?.id}"]`, c => (c.S?.alarms || []).some(a => a.ruleId === madeNamed(c, 'alarm', c.T.alarmName)?.id), { srv: true, view: 'wall' }),
      S.watch('watch', 'wall', 8000),
      S.click('clear', '[data-act=alarmclear]', c => !(c.S?.alarms || []).some(a => a.ruleId === madeNamed(c, 'alarm', c.T.alarmName)?.id), { srv: true }),
    ] },
  // 29 Dec 2026: more cameras per controller (Displays: camera pictures, second streams)
  { id: 'cameras', room: 'ops', setup: { page: 'wall' }, final: 'wide',
    steps: [S.nav('nav', 'displays'), S.look('shrink', '#dSh'), S.look('low', '#dLow')] },
  // ---------------- The IT office (administrators) ----------------
  { id: 'users', room: 'admin', makes: ['user'], setup: { page: 'wall' }, final: 'wide',
    steps: [
      S.nav('nav', 'users'),
      S.click('open', '[data-act=adduser]', c => c.vis(c.q('#uN')), { need: c => c.hash() === '#users' }),
      S.type('name', '#uN', c => c.T.userName),
      S.type('login', '#uU', c => c.freeLogin(), (c, v) => v.trim().length > 2 && !(c.list('user') || []).some(u => u.username === v.trim() && c.start.user.has(u.id))),
      S.type('pw', '#uP', () => 'Guide-operator-2026!', (c, v) => v.length >= 8),
      S.select('role', '#uR', () => 'Operator'),
      S.click('add', '#mok', c => (c.list('user') || []).some(u => !c.start.user.has(u.id)), { srv: true, need: c => c.vis(c.q('#uN')) }),
    ] },
  { id: 'licence', room: 'admin', setup: { page: 'wall' }, final: 'wide',
    steps: [S.nav('nav', 'features'), S.look('mid', '.ftmeta'), S.look('prod', '#view section.ftsec'), S.look('addons', '#view section.ftsec h3:last-of-type')] },
  { id: 'eventlog', room: 'admin', setup: { page: 'wall' }, final: 'wide',
    steps: [S.nav('nav', 'logs'), S.type('search', '#lq', () => 'Guide', (c, v) => v.trim().length > 2), S.look('rows', '#lb')] },
  { id: 'system', room: 'admin', setup: { page: 'wall' }, final: 'wide',
    steps: [S.nav('nav', 'system'), S.look('engine', '#engineCard'), S.look('health', '#hwCard'), S.look('backup', '#view a[href="/api/backup"]')] },
  // 29 Dec 2026: the redundant pair (a backup controller), on the System page
  { id: 'pair', room: 'admin', setup: { page: 'wall' }, final: 'wide',
    steps: [S.nav('nav', 'system'), S.look('card', '#pairCard'), S.look('code', '#prCode'), S.look('join', '#prJoinB')] },
  { id: 'api', room: 'admin', setup: { page: 'wall' }, final: 'wide',
    steps: [
      S.nav('nav', 'api'),
      S.type('cmd', '#cmdi', () => 'LAYOUT LIST', (c, v) => /^layout\s+list$/i.test(v.trim())),
      S.click('run', '#cmdf button', c => (c.q('#term')?.textContent || '').includes(c.T.lay.day), { srv: true }),
    ] },
];
