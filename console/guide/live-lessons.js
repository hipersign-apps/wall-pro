// 26 Dec 2026: the live guide's twelve lessons, three for each place. Each lesson says which virtual screens and
// playlists it needs, how to set them up (always the same starting point, however often it is done), and its steps.
// A step names the console element to point at (target), when it is done (checked in the console and on the
// server), and what "Show me" does. The words are in live-text.js, in English, Arabic and Chinese.
//
// Safety: a lesson only ever reaches the guide's own virtual screens. Where the console offers "Every screen", the
// lesson asks for "Chosen" and only moves on when exactly the guide's screens are ticked, so a real screen is never
// part of a lesson.

const content = k => c => 'playlist:' + c.pl(k);
const playingIs = (c, scr, src, k) => { const p = c.plan(scr)?.playing; return !!p && p.source === src && p.content === 'playlist:' + c.pl(k); };
// A Play now "until I stop it" has no end, and the plan reports it as a schedule entry: the content tells.
const onNow = (c, scr, k) => c.plan(scr)?.playing?.content === 'playlist:' + c.pl(k);
const showsOn = (c, scr, k) => c.plan(scr)?.player?.content === 'playlist:' + c.pl(k);
const playerOf = (c, scr) => (c.D?.players || []).find(p => p.id === c.sid(scr));
const plOf = (c, k) => (c.D?.playlists || []).find(p => p.id === c.pl(k));
const guideAlert = (c, scrs) => (c.D?.alerts || []).find(a => scrs.every(s => a.players.includes(c.sid(s))));

// Steps that come back in many lessons.
const S = {
  nav: (id, page) => ({ id, target: c => c.q(`a[href="#${page}"]`), done: c => c.hash() === '#' + page, show: (c, el) => el.click() }),
  confirm: (id, done) => ({ id, srv: true, target: c => c.q('.askbox [data-yes]'), need: c => c.vis(c.q('.askbox')) || done(c), done, show: (c, el) => el.click() }),
  select: (id, sel, value, extra = {}) => ({ id, target: c => c.q(sel), need: c => c.vis(c.q(sel)), done: c => c.q(sel)?.value === value(c), show: (c, el) => c.set(el, value(c)), ...extra }),
  type: (id, sel, value, ok = (c, v) => v.trim().length > 1) => ({ id, target: c => c.q(sel), need: c => c.vis(c.q(sel)), done: c => ok(c, c.q(sel)?.value || ''), show: (c, el) => c.set(el, value(c)) }),
  click: (id, sel, done, extra = {}) => ({ id, target: c => c.q(typeof sel === 'function' ? sel(c) : sel), done, show: (c, el) => el.click(), ...extra }),
  // "Chosen" screens: the radio, then exactly the guide's screens (or group) ticked, nothing else.
  chosen: (id, radio, box, want) => ({
    id, need: c => c.vis(c.q(`[name=${radio}]`)),
    target: c => { const r = c.q(`[name=${radio}][value=some]`); if (!r?.checked) return r; const w = want(c); return c.qa(box).find(x => w.includes(x.value) !== x.checked) || null; },
    done: c => { const r = c.q(`[name=${radio}][value=some]`); if (!r?.checked) return false; const w = want(c), on = c.qa(box).filter(x => x.checked).map(x => x.value); return on.length === w.length && w.every(v => on.includes(v)) && c.qa(c.otherBox(box)).every(x => !x.checked); },
    show: (c) => { c.click(c.q(`[name=${radio}][value=some]`)); const w = want(c); for (const x of [...c.qa(box), ...c.qa(c.otherBox(box))]) if (w.includes(x.value) !== x.checked && (x.matches(box) || x.checked)) c.click(x); },
  }),
  watch: (id, view, done, wait = 20000) => ({ id, view, srv: true, done, wait }),
  pause: (id, view, wait) => ({ id, view, srv: true, done: () => false, wait }),
};
const hhmm = d => String(d.getHours()).padStart(2, '0') + ':' + String(d.getMinutes()).padStart(2, '0');
const nowSlot = () => { const n = new Date(), f = new Date(n); f.setMinutes(0, 0, 0); const t = new Date(n.getTime() + 2 * 3600e3); return [hhmm(f), t.getDate() !== n.getDate() ? '23:59' : hhmm(new Date(t.setMinutes(0, 0, 0)))]; };
const today = () => { const d = new Date(); return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`; };

export const LESSONS = [
  // ---------------- Hotel lobby ----------------
  { id: 'lobby1', venue: 'lobby', screens: ['tv', 'lift'], playlists: ['welcome'],
    setup: { defaults: { tv: '', lift: '' } }, final: 'tv',
    steps: [
      S.click('find', c => `[data-dg="pnscreen"][data-id="${c.sid('tv')}"]`, c => c.vis(c.q('#pnC'))),
      S.select('choose', '#pnC', content('welcome')),
      S.click('play', '#mok', c => c.vis(c.q('.askbox')) || playingIs(c, 'tv', 'playnow', 'welcome'), { srv: true, need: c => c.vis(c.q('#pnC')) || c.vis(c.q('.askbox')) }),
      S.confirm('confirm', c => playingIs(c, 'tv', 'playnow', 'welcome')),
      S.watch('watch', 'tv', c => showsOn(c, 'tv', 'welcome')),
    ] },
  { id: 'lobby2', venue: 'lobby', screens: ['tv', 'lift'], playlists: ['welcome'],
    setup: { defaults: { tv: '', lift: '' } }, final: 'tv',
    steps: [
      { id: 'pick', target: c => c.q(`select[data-dgpdef="${c.sid('tv')}"]`), done: c => c.vis(c.q('.askbox')) || playerOf(c, 'tv')?.default === content('welcome')(c), srv: true, show: (c, el) => c.set(el, content('welcome')(c)) },
      S.confirm('confirm', c => playerOf(c, 'tv')?.default === content('welcome')(c)),
      S.watch('watch', 'tv', c => showsOn(c, 'tv', 'welcome')),
    ] },
  { id: 'lobby3', venue: 'lobby', screens: ['tv', 'lift'], playlists: ['welcome'],
    setup: { defaults: { tv: 'welcome', lift: 'welcome' } }, final: 'wide',
    steps: [
      S.click('open', '.dgalertbtn', c => c.vis(c.q('#alT'))),
      { id: 'msg', target: c => c.q('[data-alp="2"]'), need: c => c.vis(c.q('#alT')), done: c => (c.q('#alT')?.value || '').trim().length > 3, show: (c, el) => el.click() },
      S.chosen('who', 'alW', '.alPl', c => [c.sid('tv'), c.sid('lift')]),
      S.click('send', '#mok', c => c.vis(c.q('.askbox')) || !!guideAlert(c, ['tv', 'lift']), { srv: true, need: c => c.vis(c.q('#alT')) || c.vis(c.q('.askbox')) }),
      S.confirm('confirm', c => !!guideAlert(c, ['tv', 'lift'])),
      S.pause('watch', 'wide', 7000),
      { id: 'clear', srv: true, target: c => c.q(`[data-dg="clear"][data-id="${guideAlert(c, ['tv', 'lift'])?.id}"]`), done: c => c.D && !guideAlert(c, ['tv', 'lift']), show: (c, el) => el.click() },
    ] },
  // ---------------- Restaurant ----------------
  { id: 'rest1', venue: 'restaurant', screens: ['b1', 'b2', 'b3'], playlists: ['breakfast'],
    setup: { defaults: { b1: 'breakfast', b2: '', b3: 'breakfast' } }, final: 'b2',
    steps: [
      S.nav('nav', 'signage/playlists'),
      S.click('new', '[data-dg="newpl"]', c => c.vis(c.q('#plN'))),
      S.type('name', '#plN', c => c.T.newPlaylist),
      S.click('text', '[data-add="text"]', c => c.vis(c.q('#tsT')) || c.qa('#plItems .dgitem').length > 0, { need: c => c.vis(c.q('#plN')) }),
      { id: 'title', target: c => c.q('#tsT'), need: c => c.vis(c.q('#tsT')) || c.qa('#plItems .dgitem').length > 0, done: c => c.qa('#plItems .dgitem').length > 0 || (c.q('#tsT')?.value || '').trim().length > 1, show: (c, el) => { c.set(el, c.T.special[0]); c.set(c.q('#tsX'), c.T.special[1]); c.click(c.q('[data-sw="#b42318|#ffffff"]')); } },
      S.click('add', '.dgover [data-ok]', c => c.qa('#plItems .dgitem').length > 0, { need: c => c.vis(c.q('#plN')) }),
      { id: 'save', srv: true, target: c => c.q('#mok'), need: c => c.vis(c.q('#plN')) || !!c.made('playlist'), done: c => !!c.made('playlist'), show: (c, el) => el.click() },
      S.nav('back', 'signage'),
      { id: 'pick', srv: true, target: c => c.q(`select[data-dgpdef="${c.sid('b2')}"]`), done: c => c.vis(c.q('.askbox')) || playerOf(c, 'b2')?.default === 'playlist:' + c.made('playlist'), show: (c, el) => c.set(el, 'playlist:' + c.made('playlist')) },
      S.confirm('confirm', c => playerOf(c, 'b2')?.default === 'playlist:' + c.made('playlist')),
      S.watch('watch', 'b2', c => c.plan('b2')?.player?.content === 'playlist:' + c.made('playlist')),
    ] },
  { id: 'rest2', venue: 'restaurant', screens: ['b1', 'b2', 'b3'], playlists: ['breakfast', 'lunch'],
    setup: { defaults: { b1: 'breakfast', b2: 'breakfast', b3: 'breakfast' } }, final: 'wide',
    steps: [
      S.nav('nav', 'signage/schedule'),
      S.click('new', '[data-dg="newev"]', c => c.vis(c.q('#evC'))),
      S.select('what', '#evC', content('lunch')),
      S.chosen('who', 'evW', '.evP', c => ['b1', 'b2', 'b3'].map(c.sid)),
      { id: 'time', target: c => c.q('#evF'), need: c => c.vis(c.q('#evC')), done: c => { const f = c.q('#evF')?.value, t = c.q('#evT')?.value, n = hhmm(new Date()); return !!f && !!t && f <= n && n < t; }, show: c => { const [f, t] = nowSlot(); c.set(c.q('#evF'), f); c.set(c.q('#evT'), t); } },
      S.click('save', '#mok', c => c.vis(c.q('.askbox')) || playingIs(c, 'b1', 'schedule', 'lunch'), { srv: true, need: c => c.vis(c.q('#evC')) || c.vis(c.q('.askbox')) }),
      S.confirm('confirm', c => playingIs(c, 'b1', 'schedule', 'lunch')),
      S.watch('watch', 'wide', c => showsOn(c, 'b2', 'lunch')),
    ] },
  { id: 'rest3', venue: 'restaurant', screens: ['b1', 'b2', 'b3'], playlists: ['breakfast', 'happy'],
    setup: { defaults: { b1: 'breakfast', b2: 'breakfast', b3: 'breakfast' }, group: ['b1', 'b2', 'b3'] }, final: 'wide',
    steps: [
      S.click('open', '[data-dg="playnow"][data-id=""]', c => c.vis(c.q('#pnC'))),
      S.select('what', '#pnC', content('happy')),
      S.chosen('who', 'pnW', '.pnG', c => [c.group()]),
      S.click('play', '#mok', c => c.vis(c.q('.askbox')) || playingIs(c, 'b2', 'playnow', 'happy'), { srv: true, need: c => c.vis(c.q('#pnC')) || c.vis(c.q('.askbox')) }),
      S.confirm('confirm', c => ['b1', 'b2', 'b3'].every(s => playingIs(c, s, 'playnow', 'happy'))),
      S.watch('watch', 'wide', c => showsOn(c, 'b1', 'happy') && showsOn(c, 'b3', 'happy')),
    ] },
  // ---------------- Retail shop ----------------
  { id: 'retail1', venue: 'retail', screens: ['totem', 'counter'], playlists: ['collection'],
    setup: { defaults: { totem: 'collection', counter: 'collection' }, reset: ['collection'] }, final: 'wide',
    steps: [
      S.click('open', '.dgalertbtn', c => c.vis(c.q('#alT'))),
      { id: 'msg', target: c => c.q('[data-alp="4"]'), need: c => c.vis(c.q('#alT')), done: c => (c.q('#alT')?.value || '').trim().length > 3, show: (c, el) => el.click() },
      S.select('where', '#alP', () => 'band'),
      S.chosen('who', 'alW', '.alPl', c => [c.sid('totem'), c.sid('counter')]),
      S.click('send', '#mok', c => c.vis(c.q('.askbox')) || !!guideAlert(c, ['totem', 'counter']), { srv: true, need: c => c.vis(c.q('#alT')) || c.vis(c.q('.askbox')) }),
      S.confirm('confirm', c => !!guideAlert(c, ['totem', 'counter'])),
      S.pause('watch', 'wide', 7000),
      { id: 'clear', srv: true, target: c => c.q(`[data-dg="clear"][data-id="${guideAlert(c, ['totem', 'counter'])?.id}"]`), done: c => c.D && !guideAlert(c, ['totem', 'counter']), show: (c, el) => el.click() },
    ] },
  { id: 'retail2', venue: 'retail', screens: ['totem', 'counter'], playlists: ['collection', 'sale'],
    setup: { defaults: { totem: 'collection', counter: 'collection' }, reset: ['collection'] }, final: 'wide',
    steps: [
      S.click('open', '[data-dg="playnow"][data-id=""]', c => c.vis(c.q('#pnC'))),
      S.select('what', '#pnC', content('sale')),
      S.select('for', '#pnM', () => '0'),
      S.chosen('who', 'pnW', '.pnP', c => [c.sid('totem'), c.sid('counter')]),
      S.click('play', '#mok', c => c.vis(c.q('.askbox')) || onNow(c, 'totem', 'sale'), { srv: true, need: c => c.vis(c.q('#pnC')) || c.vis(c.q('.askbox')) }),
      S.confirm('confirm', c => onNow(c, 'totem', 'sale') && onNow(c, 'counter', 'sale')),
      S.watch('watch', 'wide', c => showsOn(c, 'totem', 'sale') && showsOn(c, 'counter', 'sale')),
      { id: 'stop', srv: true, target: c => c.q(`[data-dg="pnstop"][data-id="${c.plan('totem')?.playing?.entry}"]`) || c.q('.dgpn summary'), done: c => c.vis(c.q('.askbox')) || !onNow(c, 'totem', 'sale'), show: (c, el) => el.click() },
      S.confirm('confirm2', c => !onNow(c, 'totem', 'sale')),
      S.watch('watch2', 'wide', c => showsOn(c, 'totem', 'collection'), 12000),
    ] },
  { id: 'retail3', venue: 'retail', screens: ['totem', 'counter'], playlists: ['collection'],
    setup: { defaults: { totem: 'collection', counter: 'collection' }, reset: ['collection'] }, final: 'totem',
    steps: [
      S.nav('nav', 'signage/playlists'),
      S.click('edit', c => `[data-dg="editpl"][data-id="${c.pl('collection')}"]`, c => c.vis(c.q('#plAll'))),
      S.type('secs', '#plAll', () => '5', (c, v) => +v === 5),
      S.click('apply', '#plAllB', c => { const s = c.qa('#plItems input[data-f="secs"]'); return s.length > 0 && s.every(x => +x.value === 5); }, { need: c => c.vis(c.q('#plAll')) }),
      S.click('save', '#mok', c => c.vis(c.q('.askbox')) || (plOf(c, 'collection')?.items || []).every(i => i.secs === 5), { srv: true, need: c => c.vis(c.q('#plAll')) || c.vis(c.q('.askbox')) }),
      S.confirm('confirm', c => (plOf(c, 'collection')?.items || []).every(i => i.secs === 5)),
      S.pause('watch', 'totem', 16000),
    ] },
  // ---------------- Corporate office ----------------
  { id: 'office1', venue: 'office', screens: ['reception', 'meeting'], playlists: ['officeWelcome'],
    setup: { defaults: { reception: 'officeWelcome', meeting: 'officeWelcome' }, reset: ['officeWelcome'] }, final: 'reception',
    steps: [
      S.nav('nav', 'signage/playlists'),
      S.click('edit', c => `[data-dg="editpl"][data-id="${c.pl('officeWelcome')}"]`, c => c.vis(c.q('#plItems .dgitem'))),
      S.click('item', '#plItems .dgitem [data-it="edit"]', c => c.vis(c.q('#tsT')), { need: c => c.vis(c.q('#plN')) }),
      S.type('name', '#tsT', c => c.T.visitor, (c, v) => v.trim().length > 1 && v.trim() !== c.T.pl.officeWelcome.items[0][0]),
      S.click('done', '.dgover [data-ok]', c => !c.vis(c.q('#tsT')) && c.vis(c.q('#plN')), { need: c => c.vis(c.q('#plN')) }),
      S.click('save', '#mok', c => c.vis(c.q('.askbox')) || (plOf(c, 'officeWelcome')?.items?.[0]?.title || '') !== c.T.pl.officeWelcome.items[0][0], { srv: true, need: c => c.vis(c.q('#plN')) || c.vis(c.q('.askbox')) }),
      S.confirm('confirm', c => !!plOf(c, 'officeWelcome') && plOf(c, 'officeWelcome').items[0].title !== c.T.pl.officeWelcome.items[0][0]),
      S.pause('watch', 'reception', 9000),
    ] },
  { id: 'office2', venue: 'office', screens: ['reception', 'meeting'], playlists: ['officeWelcome', 'townhall'],
    setup: { defaults: { reception: 'officeWelcome', meeting: 'officeWelcome' }, reset: ['officeWelcome'] }, final: 'wide',
    steps: [
      S.nav('nav', 'signage/schedule'),
      S.click('new', '[data-dg="newev"]', c => c.vis(c.q('#evC'))),
      S.select('what', '#evC', content('townhall')),
      S.chosen('who', 'evW', '.evP', c => [c.sid('reception'), c.sid('meeting')]),
      { id: 'days', target: c => c.q('#evS'), need: c => c.vis(c.q('#evC')), done: c => c.q('#evS')?.value === today() && c.q('#evE')?.value === today(), show: c => { c.set(c.q('#evS'), today()); c.set(c.q('#evE'), today()); } },
      S.click('save', '#mok', c => c.vis(c.q('.askbox')) || playingIs(c, 'reception', 'schedule', 'townhall'), { srv: true, need: c => c.vis(c.q('#evC')) || c.vis(c.q('.askbox')) }),
      S.confirm('confirm', c => playingIs(c, 'reception', 'schedule', 'townhall')),
      S.watch('watch', 'wide', c => showsOn(c, 'reception', 'townhall') && showsOn(c, 'meeting', 'townhall')),
    ] },
  { id: 'office3', venue: 'office', screens: ['reception', 'meeting'], playlists: ['officeWelcome'],
    setup: { defaults: { reception: 'officeWelcome', meeting: '' }, reset: ['officeWelcome'] }, final: 'reception',
    steps: [
      S.click('open', c => `[data-dg="plan"][data-id="${c.sid('reception')}"]`, c => c.vis(c.q('#plB')) && !/^\s*(Loading|…)/.test(c.q('#plB').textContent) && c.q('#plB').children.length > 0),
      { id: 'read', manual: true, target: c => c.q('#plB'), need: c => c.vis(c.q('#plB')), done: () => false },
      S.click('close', '#mcancel', c => !c.vis(c.q('#plB'))),
    ] },
];
export const VENUE_ORDER = ['lobby', 'restaurant', 'retail', 'office'];
