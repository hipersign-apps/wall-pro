// 28 Dec 2026: the Queue Pro live guide's lessons, in three places: a counter (staff calling and serving visitors), the
// reception (giving tickets, appointments, changes) and the manager's office (counters, questions, the TV, alerts, smart
// order). Each lesson says how to set it up and its steps. A step names the element to point at (target) in Queue Pro's
// own page (/queue/), when it is done (checked on the server: c.Q is the branch's live state, /api/queue/b/{id}/live),
// and what "Show me" does. The words are in live-text.js, in English, Arabic and Chinese.
//
// The lessons use only the guide's own practice branch ("🧪 Guide · …", paused, with simulated visitors) and its own
// kiosk, waiting-room TV and counter display; "Tidy up" removes the branch and its screens. The customer's branches are
// not touched.
export const ROOM_ORDER = ['counter', 'reception', 'office'];

const S = {
  nav: (id, view) => ({ id, target: c => c.q(`#nav a[href="#${view}"]`), done: c => c.hash() === '#' + view, show: (c, el) => el.click() }),
  click: (id, sel, done, extra = {}) => ({ id, target: c => typeof sel === 'function' ? sel(c) : c.q(sel), done, show: (c, el) => el.click(), ...extra }),
  type: (id, sel0, value, ok = (c, v) => v.trim().length > 1) => { const sel = c => typeof sel0 === 'function' ? sel0(c) : sel0; return { id, target: c => c.q(sel(c)), need: c => c.vis(c.q(sel(c))), done: c => ok(c, c.q(sel(c))?.value || ''), show: (c, el) => c.set(el, value(c)) }; },
  select: (id, sel0, value, extra = {}) => { const sel = c => typeof sel0 === 'function' ? sel0(c) : sel0; return { id, target: c => c.q(sel(c)), need: c => c.vis(c.q(sel(c))), done: c => c.q(sel(c))?.value === value(c), show: (c, el) => c.set(el, value(c)), ...extra }; },
  watch: (id, view, wait = 6000) => ({ id, view, srv: true, done: () => false, wait }),
  look: (id, sel) => ({ id, target: c => typeof sel === 'function' ? sel(c) : c.q(sel), manual: true, optional: true, done: () => false }),
};
const cur = c => { const k = c.Q?.cn?.[0]?.cur; return k == null ? null : (c.Q.tk || []).find(t => t.id === k) || null; };   // who counter 1 is serving

export const LESSONS = [
  // ---------------- At a counter (staff) ----------------
  { id: 'call', room: 'counter', setup: { view: 'counter', counter: 'free' }, final: 'tv',
    steps: [
      S.look('next', '#view .cur'),
      S.click('call', '[data-a="c:next"]', c => cur(c)?.st === 'called', { srv: true, view: 'tv' }),
      S.watch('watch', 'tv', 6000),
    ] },
  { id: 'serve', room: 'counter', setup: { view: 'counter', counter: 'called' }, final: 'counter',
    steps: [
      S.click('start', '[data-a="c:start"]', c => cur(c)?.st === 'serving', { srv: true, view: 'counter' }),
      S.click('finish', '[data-a="c:finish"]', c => !!c.start.cur && (c.Q?.tk || []).some(t => t.id === c.start.cur && (t.st === 'done' || (t.st === 'wait' && t.s !== c.start.curS))), { srv: true }),
    ] },
  { id: 'noshow', room: 'counter', setup: { view: 'counter', counter: 'called' }, final: 'tv',
    steps: [
      S.click('recall', '[data-a="c:recall"]', c => (cur(c)?.rec || 0) > (c.start.rec || 0), { srv: true, view: 'tv' }),
      S.watch('watch', 'tv', 5000),
      S.click('noshow', '[data-a="c:noshow"]', c => (c.Q?.tk || []).some(t => t.id === c.start.cur && t.st === 'noshow'), { srv: true, view: 'counter' }),
    ] },
  { id: 'hold', room: 'counter', setup: { view: 'counter', counter: 'serving' }, final: 'counter',
    steps: [
      S.click('hold', '[data-a="c:hold"]', c => (c.Q?.tk || []).some(t => t.id === c.start.cur && t.st === 'hold'), { srv: true }),
      S.look('list', '#view section.c'),
      S.click('back', '[data-a^="c:unhold:"]', c => cur(c)?.id === c.start.cur, { srv: true }),
    ] },
  { id: 'pick', room: 'counter', setup: { view: 'counter', counter: 'free' }, final: 'tv',
    steps: [
      S.click('why', c => c.qa('[data-a^="nx:"]')[1] || c.q('[data-a^="nx:"]'), c => c.qa('details[open]').length > 0, { view: 'counter' }),
      S.click('pick', c => c.q('details[open] [data-a^="c:pick:"]'), c => cur(c)?.st === 'called', { srv: true, view: 'tv' }),
      S.watch('watch', 'tv', 5000),
    ] },
  // ---------------- At the reception ----------------
  { id: 'add', room: 'reception', setup: { view: 'reception' }, final: 'tv',
    steps: [
      S.click('open', '[data-a=add]', c => c.vis(c.q('#adn'))),
      S.type('name', '#adn', c => c.T.visitor, (c, v) => v.trim() === c.T.visitor),
      S.select('prio', '#adc', () => 'senior'),
      S.click('give', '#dlg form[data-f=add] button.p', c => (c.Q?.tk || []).some(t => !c.start.tk.has(t.id) && t.name === c.T.visitor), { srv: true, need: c => c.vis(c.q('#adn')) }),
    ] },
  { id: 'change', room: 'reception', setup: { view: 'reception' }, final: 'desk',
    steps: [
      S.click('open', c => c.q(`[data-a="tkm:${c.firstWait()}"]`) || c.q('[data-a^="tkm:"]'), c => c.vis(c.q('#tkc'))),
      S.select('prio', '#tkc', () => 'access'),
      S.click('save', c => c.q('#dlg [data-a$=":change"]'), c => (c.Q?.tk || []).some(t => t.cls === 'access' && !c.start.access.has(t.id)), { srv: true, need: c => c.vis(c.q('#tkc')) }),
    ] },
  { id: 'checkin', room: 'reception', setup: { view: 'reception', appt: true }, final: 'desk',
    steps: [
      S.look('list', c => c.q('[data-a^="chk:"]')?.closest('section')),
      S.click('chk', '[data-a^="chk:"]', c => (c.Q?.tk || []).some(t => !c.start.tk.has(t.id) && t.ap), { srv: true }),
    ] },
  { id: 'occupancy', room: 'reception', setup: { view: 'reception' }, final: 'desk',
    steps: [
      S.click('plus', '[data-a="occ:1"]', c => (c.Q?.occ ?? 0) > (c.start.occ ?? 0), { srv: true }),
      S.look('see', c => c.q('[data-a="occ:1"]')?.closest('section')),
    ] },
  { id: 'search', room: 'reception', setup: { view: 'reception' }, final: 'desk',
    steps: [
      S.type('type', '#rq', c => c.searchNo(), (c, v) => v.trim().length >= 2),
      S.look('found', c => c.q('[data-a^="tkm:"]')?.closest('section')),
    ] },
  // ---------------- The manager's office ----------------
  { id: 'open', room: 'office', setup: { view: 'overview', closed: true }, final: 'counter',
    steps: [
      S.click('open', c => c.q(`[data-a="open:${c.closedCounter()}"]`), c => !!c.Q?.cn?.[c.start.closed]?.open, { srv: true }),
      S.look('see', c => c.q(`[data-a="open:${c.start.closed}"]`)?.closest('section')),
    ] },
  { id: 'ask', room: 'office', setup: { view: 'overview' }, final: 'desk',
    steps: [
      S.click('ask', c => c.q('[data-a^="ask:"]'), c => (c.q('#aska')?.textContent || '').trim().length > 3),
      S.look('answer', '#aska'),
    ] },
  { id: 'ticker', room: 'office', setup: { view: 'screens', noTicker: true }, final: 'tv',
    steps: [
      S.type('text', c => `#tk${c.LI}`, c => c.T.ticker, (c, v) => v.trim() === c.T.ticker),
      S.click('save', '#view form[data-f=ticker] button', c => (c.Q?.cfg?.set?.ticker || []).some(x => x === c.T.ticker), { srv: true, view: 'tv' }),
      S.watch('watch', 'tv', 8000),
    ] },
  { id: 'alert', room: 'office', setup: { view: 'overview', noAlert: true }, final: 'tv',
    steps: [
      S.click('open', '#bAl', c => c.vis(c.q('[data-a="al:1"]')) || !!c.Q?.alert),
      S.click('pick', '[data-a="al:1"]', c => !!c.Q?.alert, { srv: true, view: 'tv', need: c => c.vis(c.q('[data-a="al:1"]')) || !!c.Q?.alert }),
      S.watch('watch', 'tv', 6000),
      S.click('end', '#bAl', c => !c.Q?.alert, { srv: true }),
    ] },
  { id: 'rules', room: 'office', setup: { view: 'rules', vip: 10 }, final: 'desk',
    steps: [
      { id: 'vip', target: c => c.q('#rg_vip'), done: c => (c.Q?.cfg?.rules?.vip ?? 10) >= 25, show: (c, el) => { c.set(el, '30'); } , srv: true },
      S.look('order', '#view section.c:last-of-type'),
    ] },
  { id: 'reports', room: 'office', setup: { view: 'overview' }, final: 'desk',
    steps: [S.nav('nav', 'reports'), S.look('kpi', '#view .kp'), S.look('staff', c => c.qa('#view section.c table')[1]?.closest('section'))] },
];
