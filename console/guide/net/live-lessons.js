// 28 Dec 2026: the Net Pro live guide's lessons, in three places: the IT desk (reading the network every day), daily jobs
// (a device, a block, a report) and the settings. Each lesson says how to set it up and its steps. A step names the element
// to point at (target) in Net Pro's own page (/), when it is done (in the page, or checked on the server: c.D devices,
// c.B blocks, c.R reports, c.S settings), and what "Show me" does. The words are in live-text.js, in English, Arabic and
// Chinese.
//
// The lessons change nothing of the customer's network: they only look, or work on the guide's own things, which they
// remove again: a guide device on a documentation address (192.0.2.10, never on a real network), a block of another
// documentation address (192.0.2.66) for one hour, a guide report, and planned work for tomorrow night. "Tidy up" removes
// anything a lesson left behind.
export const ROOM_ORDER = ['desk', 'jobs', 'admin'];
export { gdev, gblock, gmaint };
export const GUIDE_IP = '192.0.2.10', GUIDE_BLOCK = '192.0.2.66';

const S = {
  nav: (id, view) => ({ id, target: c => c.q(`nav a[href="#${view}"]`) || c.q(`a[href="#${view}"]`), done: c => c.hash() === '#' + view, show: (c, el) => el.click() }),
  tab: (id, t) => ({ id, target: c => c.q(`[data-a="set:ss:${t}"]`), need: c => c.hash() === '#setup', done: c => c.q(`[data-a="set:ss:${t}"]`)?.getAttribute('aria-pressed') === 'true', show: (c, el) => el.click() }),
  click: (id, sel, done, extra = {}) => ({ id, target: c => typeof sel === 'function' ? sel(c) : c.q(sel), done, show: (c, el) => el.click(), ...extra }),
  type: (id, sel0, value, ok = (c, v) => v.trim() === value(c)) => { const sel = c => typeof sel0 === 'function' ? sel0(c) : sel0; return { id, target: c => c.q(sel(c)), need: c => c.vis(c.q(sel(c))), done: c => ok(c, c.q(sel(c))?.value || ''), show: (c, el) => c.set(el, value(c)) }; },
  select: (id, sel, value) => ({ id, target: c => c.q(sel), need: c => c.vis(c.q(sel)), done: c => c.q(sel)?.value === value(c), show: (c, el) => c.set(el, value(c)) }),
  watch: (id, view, wait = 6000) => ({ id, view, done: () => false, wait }),
  look: (id, sel, extra = {}) => ({ id, target: c => typeof sel === 'function' ? sel(c) : c.q(sel), manual: true, optional: true, done: () => false, ...extra }),
};
const dlg = c => c.q('dialog[open]');
const yes = c => c.q('dialog[open] [data-x="1"]');   // the "Delete" button of Net Pro's own question
const gdev = c => (c.D || []).find(d => d.ip === GUIDE_IP);
const gblock = c => (c.B?.blocks || []).find(b => b.ip === GUIDE_BLOCK && (b.status === 'active' || b.status === 'refused')) || null;
const gmaint = c => (c.S?.maint || []).find(m => Object.values(c.TX).some(t => m.name === t.maint));

export const LESSONS = [
  // ---------------- At the IT desk ----------------
  { id: 'overview', room: 'desk', setup: { hash: 'devices' }, final: 'wall',
    steps: [
      S.nav('open', 'overview'),
      S.look('brief', 'h1.brief'),
      S.look('figs', '.figs'),
      S.look('attn', c => c.q('main section, main .card')),
      S.click('tile', 'a.tile', c => c.hash().startsWith('#device-')),
      S.watch('wall', 'wall', 6000),
    ] },
  { id: 'ask', room: 'desk', setup: { hash: 'overview' }, final: 'desk',
    steps: [
      S.type('q', 'input[name=q]', c => c.T.askQ, (c, v) => v.trim().length > 3),
      S.click('go', '#ask button', c => !!c.q('#ans .answer:not(.soft)')),
      S.look('ans', '#ans .answer'),
      S.click('close', '[data-a=closeans]', c => !c.q('#ans .answer')),
    ] },
  { id: 'incident', room: 'desk', setup: { hash: 'overview' }, final: 'desk',
    steps: [
      S.nav('nav', 'incidents'),
      S.click('open', 'a.row[href^="#incident-"]', c => c.hash().startsWith('#incident-')),
      S.look('means', c => c.qa('main h2')[0]),
      S.look('todo', c => c.qa('main h2')[1]),
      S.look('ack', '[data-a="inc:ack"]'),
      S.look('time', c => c.qa('main h2').find(h => h.textContent.trim() === c.T.timelineWord) || c.qa('main h2').pop()),
    ] },
  { id: 'finddev', room: 'desk', setup: { hash: 'overview' }, final: 'rack',
    steps: [
      S.nav('nav', 'devices'),
      S.click('chip', '[data-a="set:df:warn"]', c => c.q('[data-a="set:df:warn"]')?.getAttribute('aria-pressed') === 'true'),
      S.click('open', 'tr[data-a^="go:device-"]', c => c.hash().startsWith('#device-')),
      S.look('read', '[data-a^="set:dk:"]'),
      S.look('checks', '[data-a=addcheck]'),
    ] },
  { id: 'security', room: 'desk', setup: { hash: 'overview' }, final: 'wide',
    steps: [
      S.nav('nav', 'security'),
      S.look('score', 'main .card'),
      S.look('improve', c => c.qa('main h2')[0]),
      S.look('doors', c => c.qa('main h2')[1]),
      S.look('owner', '[data-a=checkrep]'),
    ] },
  // ---------------- Daily jobs ----------------
  { id: 'device', room: 'jobs', setup: { hash: 'overview', clean: 'device' }, final: 'rack',
    steps: [
      S.nav('nav', 'devices'),
      S.click('add', '[data-a=adddev]', c => !!dlg(c)),
      S.type('ip', 'dialog[open] [name=ip]', () => GUIDE_IP),
      S.type('name', 'dialog[open] [name=name]', c => c.T.devName),
      S.click('save', 'dialog[open] button.main', c => !!gdev(c), { srv: true }),
      S.click('pause', '[data-a=pausedev]', c => !!gdev(c)?.paused, { srv: true, need: c => c.hash() === '#device-' + gdev(c)?.id }),
      S.click('del', '[data-a=deldev]', c => !!yes(c) || !gdev(c)),
      S.click('yes', yes, c => !gdev(c), { srv: true }),
    ] },
  { id: 'block', room: 'jobs', setup: { hash: 'overview', clean: 'block' }, final: 'rack',
    steps: [
      S.nav('nav', 'blocks'),
      S.click('add', '[data-a=addblock]', c => !!dlg(c)),
      S.type('ip', 'dialog[open] [name=IP]', () => GUIDE_BLOCK),
      S.type('hours', 'dialog[open] [name=Hours]', () => '1'),
      S.type('reason', 'dialog[open] [name=Reason]', c => c.T.reason, (c, v) => v.trim().length > 2),
      S.click('save', 'dialog[open] button.main', c => !!gblock(c), { srv: true }),
      S.click('release', c => gblock(c) && c.q(`[data-a="release:${gblock(c).id}"]`), c => !gblock(c) && c.start.blockSeen, { srv: true }),
    ] },
  { id: 'report', room: 'jobs', setup: { hash: 'overview' }, final: 'desk',
    steps: [
      S.nav('nav', 'reports'),
      S.click('make', '[data-a=makerep]', c => !!dlg(c)),
      S.select('kind', 'dialog[open] [name=Kind]', () => 'checkup'),
      S.click('save', 'dialog[open] button.main', c => c.hash().startsWith('#report-'), { srv: true }),
      S.look('read', '#rep'),
      S.nav('back', 'reports'),
      S.click('del', c => c.newRep() && c.q(`[data-a="delrep:${c.newRep()}"]`), c => !!yes(c) || (c.start.repSeen && !c.newRep())),
      S.click('yes', yes, c => !c.newRep(), { srv: true }),
    ] },
  // ---------------- Settings (administrators) ----------------
  { id: 'wall', room: 'admin', setup: { hash: 'overview' }, final: 'wall',
    steps: [
      S.nav('nav', 'setup'),
      S.tab('tab', 'wall'),
      S.look('link', '.linkrow .link'),
      S.watch('see', 'wall', 6000),
    ] },
  { id: 'collect', room: 'admin', setup: { hash: 'overview' }, final: 'rack',
    steps: [
      S.nav('nav', 'setup'),
      S.tab('tab', 'collect'),
      S.look('syslog', 'input[name="collect.syslog"]'),
      S.look('flow', 'input[name="collect.flow"]'),
      S.nav('logs', 'logs'),
      S.look('arrive', 'main .card'),
    ] },
  { id: 'maint', room: 'admin', setup: { hash: 'overview', clean: 'maint' }, final: 'desk',
    steps: [
      S.nav('nav', 'setup'),
      S.tab('tab', 'maint'),
      S.click('add', '[data-a=addmaint]', c => !!dlg(c)),
      S.type('name', 'dialog[open] [name=name]', c => c.T.maint),
      S.type('from', 'dialog[open] [name=from]', c => c.night(2)),
      S.type('to', 'dialog[open] [name=to]', c => c.night(3)),
      S.click('save', 'dialog[open] button.main', c => !!gmaint(c), { srv: true }),
      S.click('del', c => gmaint(c) && c.q(`[data-a="rm:maint:${gmaint(c).id}"]`), c => !!yes(c) || (c.start.maintSeen && !gmaint(c))),
      S.click('yes', yes, c => !gmaint(c), { srv: true }),
    ] },
];
