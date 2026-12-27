// 27 Dec 2026: the Meet Pro live guide's lessons, in three places: the boardroom (people who run meetings), a small
// meeting room (editors: the room's settings, the touch panel's buttons, the idle screen, the screens) and the IT office
// (administrators). Each lesson says how to set it up and its steps. A step names the console element to point at
// (target), when it is done (checked in the console and on the server: c.S is /api/state, c.R is /api/room), and what
// "Show me" does. The words are in live-text.js, in English, Arabic and Chinese.
//
// What a lesson changes in the room's settings (the welcome message, host approval, the camera), and the button, slide,
// schedule, layout or user it makes, is noted while it runs, so "Tidy up" puts the room back as it was and removes what
// the guide made, and nothing else. The screens it uses show the guide's own layouts (folder "Guide") with the
// Simulator's demo camera, laptop and PCs (🧪).

// The guide's layouts, as parts of the room screens (x, y, w, h from 0 to 1), with the Simulator's demo sources.
export const LAYOUTS = {
  meeting: [['sim-laptop', 0, 0, .5, 1], ['sim-cam1', .5, 0, .5, .5], ['sim-dash', .5, .5, .5, .5]],
  call: [['sim-cam1', 0, 0, .5, 1], ['sim-news', .5, 0, .5, 1]],
  review: [['sim-dash', 0, 0, 1, 1]],
};
export const ROOM_ORDER = ['board', 'huddle', 'admin'];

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

export const LESSONS = [
  // ---------------- The boardroom (running a meeting) ----------------
  { id: 'code', room: 'board', setup: { page: 'room', meeting: 'none' }, final: 'wall',
    steps: [
      S.look('read', '.roomcode'),
      S.click('new', '[data-act=roomcode]', c => !!c.R && c.R.code !== c.start.code, { srv: true }),
      S.look('where', '#roomScr'),
    ] },
  { id: 'start', room: 'board', setup: { page: 'room', meeting: 'none', recall: 'meeting' }, final: 'wall',
    steps: [
      S.click('start', '[data-act=roomstart]', c => !!c.R?.meetingSince, { srv: true, view: 'wall' }),
      S.watch('watch', 'wall', 6000),
    ] },
  { id: 'layout', room: 'board', setup: { page: 'room', layout: 'auto' }, final: 'wall',
    steps: [
      S.click('side', '[data-act=roomlay][data-id=side]', c => c.R?.layout === 'side', { srv: true, view: 'wall' }),
      S.watch('watch', 'wall', 6000),
      S.click('auto', '[data-act=roomlay][data-id=auto]', c => c.R?.layout === 'auto', { srv: true }),
    ] },
  { id: 'camera', room: 'board', setup: { page: 'room', camera: true, cameraOff: true }, final: 'wall',
    steps: [
      S.click('on', '[data-act=roomcam][data-id="1"]', c => !!c.R?.cameraOn, { srv: true, view: 'wall' }),
      S.watch('watch', 'wall', 7000),
      S.click('off', '[data-act=roomcam][data-id="0"]', c => !c.R?.cameraOn, { srv: true }),
    ] },
  { id: 'welcome', room: 'board', setup: { page: 'room', recall: 'review' }, final: 'wall',
    steps: [
      S.click('show', '[data-act=roomon]', c => c.S?.onWall === 'L-room', { srv: true, view: 'wall' }),
      S.watch('watch', 'wall', 8000),
    ] },
  { id: 'end', room: 'board', setup: { page: 'room', meeting: 'run' }, final: 'wall',
    steps: [
      S.click('arm', '[data-act=roomend]', c => !!c.q('[data-act=roomend][data-armed]') || !c.R?.meetingSince),
      { id: 'end', target: c => c.q('[data-act=roomend]'), srv: true, view: 'wall', done: c => !c.R?.meetingSince && c.R.code !== c.start.code,
        show: (c, el) => { if (!el.dataset.armed) el.click(); const again = c.q('[data-act=roomend]'); if (again) again.click(); } },   // the button asks once more; the panel may draw it anew
      S.watch('watch', 'wall', 6000),
    ] },
  // ---------------- The small meeting room (setting up a room) ----------------
  { id: 'message', room: 'huddle', keepRoom: true, setup: { page: 'room/settings' }, final: 'wide',
    steps: [
      S.type('text', '#rM', c => c.T.welcomeMsg, (c, v) => v.trim() === c.T.welcomeMsg),
      S.click('save', '#roomf button.pri', c => c.R?.message === c.T.welcomeMsg, { srv: true }),
      S.look('see', '#rN'),
    ] },
  { id: 'approve', room: 'huddle', keepRoom: true, setup: { page: 'room/settings', approve: false }, final: 'wide',
    steps: [
      S.check('tick', '#rP'),
      S.click('save', '#roomf button.pri', c => !!c.R?.approve, { srv: true }),
    ] },
  { id: 'button', room: 'huddle', keepRoom: true, setup: { page: 'room/devices', noGuideButton: true }, final: 'wide',
    steps: [
      S.click('open', '[data-act=rbadd]', c => c.vis(c.q('#rbL'))),
      S.select('group', '#rbG', () => 'Lights'),
      S.type('label', '#rbL', c => c.T.btnName, (c, v) => v.trim() === c.T.btnName),
      { id: 'kind', need: c => c.vis(c.q('#rbL')), target: c => c.q('#rbSteps select[data-f=kind]'), done: c => c.q('#rbSteps select[data-f=kind]')?.value === 'http', show: (c, el) => c.set(el, 'http') },
      { id: 'addr', need: c => c.vis(c.q('#rbL')) && c.q('#rbSteps select[data-f=kind]')?.value === 'http', target: c => c.q('#rbSteps input[data-f=target]'),
        done: c => /^https?:\/\/.+/.test((c.q('#rbSteps input[data-f=target]')?.value || '').trim()), show: (c, el) => c.set(el, 'http://10.20.6.40/api/scene/1') },
      S.click('save', '#mok', c => (c.R?.buttons || []).some(b => b.label === c.T.btnName), { srv: true, need: c => c.vis(c.q('#rbL')) }),
    ] },
  { id: 'idle', room: 'huddle', keepRoom: true, setup: { page: 'room/idle', noGuideSlide: true }, final: 'wall',
    steps: [
      S.click('add', '[data-sgadd="text"]', c => !!c.qa('#sgRows input[data-f=title]').some(x => !x.value) || (c.R?.signage?.items || []).some(i => i.title === c.T.slideTitle)),
      { id: 'title', target: c => c.qa('#sgRows input[data-f=title]').find(x => !x.value || x.value === c.T.slideTitle), need: c => c.qa('#sgRows input[data-f=title]').length > 0,
        done: c => c.qa('#sgRows input[data-f=title]').some(x => x.value === c.T.slideTitle), show: (c, el) => c.set(el, c.T.slideTitle) },
      S.click('save', '#sgSave', c => (c.R?.signage?.items || []).some(i => i.title === c.T.slideTitle), { srv: true }),
    ] },
  { id: 'screen', room: 'huddle', setup: { page: 'rooms:wall', recall: 'meeting' }, final: 'wall',
    steps: [
      S.click('tab', c => `#tabs [data-act=tab][data-id="${c.lay('review')}"]`, c => c.S?.onWall === c.lay('review'), { view: 'wall', srv: true }),
      S.watch('watch', 'wall', 6000),
    ] },
  { id: 'schedule', room: 'huddle', makes: ['schedule'], setup: { page: 'room' }, final: 'wide',
    steps: [
      S.nav('nav', 'rooms:layouts'),
      S.select('what', '#scL', c => c.lay('review'), { need: c => c.hash() === '#rooms:layouts' }),
      S.type('time', '#scT', () => '08:30', (c, v) => v === '08:30'),
      S.click('add', '#schf button.pri', c => (c.list('schedule') || []).some(s => !c.start.schedule.has(s.id) && s.lay === c.lay('review')), { srv: true }),
    ] },
  // ---------------- The IT office (administrators) ----------------
  { id: 'users', room: 'admin', makes: ['user'], setup: { page: 'room' }, final: 'wide',
    steps: [
      S.nav('nav', 'users'),
      S.click('open', '[data-act=adduser]', c => c.vis(c.q('#uN')), { need: c => c.hash() === '#users' }),
      S.type('name', '#uN', c => c.T.userName),
      S.type('login', '#uU', c => c.freeLogin(), (c, v) => v.trim().length > 2 && !(c.list('user') || []).some(u => u.username === v.trim() && c.start.user.has(u.id))),
      S.type('pw', '#uP', () => 'Guide-operator-2026!', (c, v) => v.length >= 8),
      S.select('role', '#uR', () => 'Operator'),
      S.click('add', '#mok', c => (c.list('user') || []).some(u => !c.start.user.has(u.id)), { srv: true, need: c => c.vis(c.q('#uN')) }),
    ] },
  { id: 'licence', room: 'admin', setup: { page: 'room' }, final: 'wide',
    steps: [S.nav('nav', 'features'), S.look('mid', '.ftmeta'), S.look('prod', '#view section.ftsec')] },
  { id: 'eventlog', room: 'admin', setup: { page: 'room' }, final: 'wide',
    steps: [S.nav('nav', 'logs'), S.type('search', '#lq', c => c.T.logWord, (c, v) => v.trim().length > 2), S.look('rows', '#lb')] },
  { id: 'api', room: 'admin', setup: { page: 'room' }, final: 'wide',
    steps: [
      S.nav('nav', 'api'),
      S.type('cmd', '#cmdi', () => 'ROOM STATUS', (c, v) => /^room\s+status$/i.test(v.trim())),
      S.click('run', '#cmdf button', c => /OK code \d+/.test(c.q('#term')?.textContent || ''), { srv: true }),
    ] },
];
