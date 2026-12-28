// 28 Dec 2026: the Way Pro live guide's lessons, in three places: at the kiosk (what visitors do: find a place, the
// nearest toilets, a step-free route, another language, a tour), at the map desk (Way Pro's own pages: a new place,
// search words, testing a route, a live-list line, publishing) and in the control room (a notice, closing a lift,
// evacuation, the figures, putting a version back). Each lesson says how to set it up and its steps. A step names the
// element to point at (target), when it is done (checked on the real kiosk page, or on the server: c.V is the guide's
// venue and c.Lv its live state, /api/way/venues/{id}) and what "Show me" does. The words are in live-text.js.
//
// The lessons use only the guide's own venue ("🧪 Guide · …", made from the ready-made Lumen Mall) and its own kiosk;
// "Tidy up" removes them. The customer's venues and kiosks are not touched.
export const ROOM_ORDER = ['kiosk', 'desk', 'control'];

const S = {
  tab: (id, tab) => ({ id, target: c => c.q(`[data-tab="${tab}"]`), done: c => c.hash().endsWith('-' + tab), show: (c, el) => el.click() }),
  click: (id, sel, done, extra = {}) => ({ id, target: c => typeof sel === 'function' ? sel(c) : c.q(sel), done, show: (c, el) => el.click(), ...extra }),
  type: (id, sel0, value, ok = (c, v) => v.trim().length > 1, extra = {}) => { const sel = c => typeof sel0 === 'function' ? sel0(c) : sel0; return { id, target: c => c.q(sel(c)), need: c => c.vis(c.q(sel(c))), done: c => ok(c, c.q(sel(c))?.value || ''), show: (c, el) => c.set(el, value(c)), ...extra }; },
  watch: (id, view, wait = 6000) => ({ id, view, srv: true, done: () => false, wait }),
  look: (id, sel) => ({ id, target: c => typeof sel === 'function' ? sel(c) : c.q(sel), manual: true, optional: true, done: () => false }),
  touch: () => ({ id: 'touch', target: c => c.q('.attract'), done: c => !!c.K() && c.K().S.view !== 'idle', show: (c, el) => { el.click(); setTimeout(() => { const k = c.K(); if (k && k.S.view === 'idle') k.start(); }, 400); } }),
};
const K = c => c.K()?.S || {};
const sel = c => c.K()?.sel?.p?.id;
const place = (c, id) => (c.V?.places || []).find(p => p.id === id);

export const LESSONS = [
  // ---------------- At the kiosk (what visitors do) ----------------
  { id: 'find', room: 'kiosk', setup: { kiosk: true }, final: 'kiosk',
    steps: [
      S.touch(),
      S.type('search', 'input', c => c.T.findWord, (c, v) => K(c).q?.length > 1 || v.trim().length > 1),
      S.click('pick', '[data-p="cinema"]', c => K(c).view === 'place' && sel(c) === 'cinema'),
      S.click('go', '[data-a="go"]', c => K(c).view === 'route' && sel(c) === 'cinema', { view: 'kiosk' }),
      S.look('steps', '[data-s="0"]'),
    ] },
  { id: 'nearest', room: 'kiosk', setup: { kiosk: true }, final: 'kiosk',
    steps: [
      S.touch(),
      S.click('wc', '[data-g="wc"]', c => K(c).view === 'route' && sel(c) === 'wc'),
      S.look('route', 'button.lb.nx'),
    ] },
  { id: 'stepfree', room: 'kiosk', setup: { kiosk: true }, final: 'kiosk',
    steps: [
      S.touch(),
      S.click('pick', '[data-p="fit"]', c => K(c).view === 'place' && sel(c) === 'fit'),
      S.click('free', '.sec[data-a="free"]', c => !!K(c).free),
      S.click('go', '[data-a="go"]', c => K(c).view === 'route' && !!K(c).free, { view: 'kiosk' }),
      S.look('steps', '[data-s="0"]'),
    ] },
  { id: 'language', room: 'kiosk', setup: { kiosk: true }, final: 'kiosk',
    steps: [
      S.touch(),
      S.click('lang', c => c.q(`[data-l="${c.otherLang()}"]`), c => K(c).lang === c.otherLang()),
      S.look('look', 'input'),
      S.click('back', c => c.q(`[data-l="${c.L}"]`), c => K(c).lang === c.L),
    ] },
  { id: 'tour', room: 'kiosk', setup: { kiosk: true }, final: 'kiosk',
    steps: [
      S.touch(),
      S.click('tour', '[data-tour="t1"]', c => !!K(c).tour),
      S.click('next', '[data-a="next"]', c => (K(c).tour?.i || 0) >= 1),
    ] },
  // ---------------- At the map desk (Way Pro's own pages) ----------------
  { id: 'newplace', room: 'desk', setup: { tab: 'map' }, final: 'desk',
    steps: [
      S.tab('tab', 'places'),
      S.click('new', '[data-np]', c => c.q('.r [data-ml="name"]') && !!c.q('.it.on')),
      S.type('name', c => `.r [data-ml="name"][data-l="${c.L}"]`, c => c.T.newPlace, (c, v) => (c.V?.places || []).some(p => p.name?.[c.L] === c.T.newPlace), { srv: true }),
    ] },
  { id: 'words', room: 'desk', setup: { tab: 'places' }, final: 'desk',
    steps: [
      S.click('pick', '[data-p="volt"]', c => !!c.q('[data-p="volt"].on')),
      S.type('kw', '[data-pf="kw"]', c => (place(c, 'volt')?.kw || '').replace(new RegExp('\\s*' + c.T.word + '$'), '') + ' ' + c.T.word, (c, v) => (place(c, 'volt')?.kw || '').includes(c.T.word), { srv: true }),
    ] },
  { id: 'route', room: 'desk', setup: { tab: 'map' }, final: 'desk',
    steps: [
      S.click('tool', '[data-tool="route"]', c => c.ed()?.tool === 'route'),
      { id: 'to', target: c => c.q('[data-r="to"]'), need: c => c.vis(c.q('[data-r="to"]')), done: c => !!c.ed()?.route?.to && c.ed().route.to === c.unitOf('cinema'), show: (c, el) => c.set(el, c.unitOf('cinema')) },
      S.click('sf', '[data-r="sf"]', c => !!c.ed()?.route?.sf),
      S.click('v3', '[data-a="v3"]', c => !!c.q('[data-a="v3"].on')),
      S.look('words', '.insp ol, .insp b'),
    ] },
  { id: 'offer', room: 'desk', setup: { tab: 'list' }, final: 'desk',
    steps: [
      S.click('new', 'main [data-n]', c => c.qa('#ls [data-i]').length > c.start.list),
      S.type('text', c => `#ls [data-i]:last-child [data-ml="text"][data-l="${c.L}"]`, c => c.T.offer, (c, v) => (c.V?.list || []).some(l => l.text?.[c.L] === c.T.offer), { srv: true }),
      { id: 'place', target: c => c.q('#ls [data-i]:last-child [data-k="place"]'), need: c => c.vis(c.q('#ls [data-i]:last-child [data-k="place"]')), done: c => (c.V?.list || []).some(l => l.text?.[c.L] === c.T.offer && l.place === 'gelato'), show: (c, el) => c.set(el, 'gelato'), srv: true },
    ] },
  { id: 'publish', room: 'desk', setup: { tab: 'map' }, final: 'kiosk',
    steps: [
      S.click('pub', '[data-pub]', c => !!c.q('#pbN')),
      S.type('note', '#pbN', c => c.T.note),
      S.click('ok', '#dlg [data-1]', c => (c.pub || 0) > c.start.pub, { srv: true, view: 'kiosk' }),
      S.watch('watch', 'kiosk', 6000),
    ] },
  // ---------------- In the control room ----------------
  { id: 'notice', room: 'control', setup: { tab: 'map', clear: true }, final: 'kiosk',
    steps: [
      S.click('open', '[data-control]', c => !!c.q('[data-ml="notice"]')),
      S.type('text', c => `[data-ml="notice"][data-l="${c.L}"]`, c => c.T.notice),
      S.click('apply', '#dlg [data-1]', c => c.Lv?.notice?.[c.L] === c.T.notice, { srv: true, view: 'kiosk' }),
      S.watch('watch', 'kiosk', 7000),
    ] },
  { id: 'lift', room: 'control', setup: { tab: 'map', clear: true }, final: 'kiosk',
    steps: [
      S.click('open', '[data-control]', c => !!c.q('[data-lk]')),
      S.click('tick', '[data-lk="L1"] [data-cl]', c => !!c.q('[data-lk="L1"] [data-cl]')?.checked),
      S.click('apply', '#dlg [data-1]', c => (c.Lv?.closed || []).some(x => x.id === 'L1'), { srv: true }),
      S.watch('watch', 'kiosk', 6000),
    ] },
  { id: 'evac', room: 'control', setup: { tab: 'map', clear: true }, final: 'kiosk',
    steps: [
      S.click('open', '[data-control]', c => !!c.q('[data-ev]')),
      S.click('start', '[data-ev="1"]', c => !!c.q('#dlg .dg [data-1]') && !c.q('[data-ev]')),
      S.click('sure', '#dlg [data-1]', c => !!c.Lv?.evac, { srv: true, view: 'kiosk' }),
      S.watch('watch', 'kiosk', 8000),
      S.click('open2', '[data-control]', c => !!c.q('[data-ev="0"]'), { optional: false }),
      S.click('end', '[data-ev="0"]', c => !c.Lv?.evac, { srv: true }),
    ] },
  { id: 'insights', room: 'control', setup: { tab: 'map' }, final: 'desk',
    steps: [
      S.tab('tab', 'insights'),
      S.look('kpi', '#ix .kpi'),
      S.look('places', c => c.qa('#ix .card')[2]),
    ] },
  { id: 'restore', room: 'control', setup: { tab: 'map', two: true }, final: 'kiosk',
    steps: [
      S.tab('tab', 'versions'),
      S.click('back', '[data-rs]', c => !!c.q('#dlg [data-1]')),
      S.click('ok', '#dlg [data-1]', c => (c.pub || 0) > c.start.pub, { srv: true, view: 'kiosk' }),
    ] },
];
