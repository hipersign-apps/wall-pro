// 26 Dec 2026: the live guide's twelve lessons, three for each place. Each lesson says which virtual screens and
// playlists it needs, how to set them up (always the same starting point, however often it is done), and its steps.
// A step names the console element to point at (target), when it is done (checked in the console and on the
// server), and what "Show me" does. The words are in live-text.js, in English, Arabic and Chinese.
//
// What a lesson makes (makes: a playlist, layout, kiosk, an added screen, uploaded pictures) is noted while it runs,
// only of the kinds that lesson makes, so the next try and "Tidy up" remove it and nothing else.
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
// 30 Dec 2026: a schedule and a screen's hours run on the screen's clock (the server's time zone, or the screen's own),
// not on the learner's PC clock. A learner in another time zone than the server could never finish these steps: the
// times they set were right on their PC and wrong on the screen. "Now" is taken from the screen's own plan.
const scrNow = (c, k) => { const m = /^(\d+)-(\d+)-(\d+)T(\d+):(\d+)/.exec(c.plan(k)?.serverTime || ''); return m ? new Date(+m[1], m[2] - 1, +m[3], +m[4], +m[5]) : new Date(); };
const nowSlot = n => { const f = new Date(n); f.setMinutes(0, 0, 0); const t = new Date(n.getTime() + 2 * 3600e3); return [hhmm(f), t.getDate() !== n.getDate() ? '23:59' : hhmm(new Date(t.setMinutes(0, 0, 0)))]; };
const hoursSlot = n => { const h = n.getHours(); return [String((h + 1) % 24).padStart(2, '0') + ':00', String((h + 2) % 24).padStart(2, '0') + ':00']; };
const today = d => { return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`; };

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
  { id: 'rest1', makes: ['playlist'], venue: 'restaurant', screens: ['b1', 'b2', 'b3'], playlists: ['breakfast'],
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
      { id: 'time', target: c => c.q('#evF'), need: c => c.vis(c.q('#evC')), done: c => { const f = c.q('#evF')?.value, t = c.q('#evT')?.value, n = hhmm(scrNow(c, 'b1')); return !!f && !!t && f <= n && n < t; }, tip: c => nowSlot(scrNow(c, 'b1')).join(' – '), show: c => { const [f, t] = nowSlot(scrNow(c, 'b1')); c.set(c.q('#evF'), f); c.set(c.q('#evT'), t); } },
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
      { id: 'days', target: c => c.q('#evS'), need: c => c.vis(c.q('#evC')), done: c => c.q('#evS')?.value === today(scrNow(c, 'reception')) && c.q('#evE')?.value === today(scrNow(c, 'reception')), show: c => { const d = today(scrNow(c, 'reception')); c.set(c.q('#evS'), d); c.set(c.q('#evE'), d); } },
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

  // ---------------- 26 Dec 2026: the second set (touch kiosks, layouts, designer, widgets, your own picture, adding a
  // screen, screen hours, reports). Kiosk lessons end on the kiosk in the room: the learner touches it with the mouse.
  ...['lobby', 'retail', 'restaurant'].map(v => {
    const scr = { lobby: 'gkiosk', retail: 'skiosk', restaurant: 'okiosk' }[v], demo = { lobby: 'hotel', retail: 'mall', restaurant: 'restaurant' }[v];
    const others = { lobby: ['tv', 'lift'], retail: ['totem', 'counter'], restaurant: ['b1', 'b2', 'b3'] }[v];
    const pls = { lobby: ['welcome'], retail: ['collection'], restaurant: ['breakfast'] }[v];
    return { id: { lobby: 'lobby4', retail: 'retail4', restaurant: 'rest4' }[v], makes: ['kiosk', 'media'], venue: v, screens: [...others, scr], playlists: pls,
      setup: { defaults: Object.fromEntries([...others.map(o => [o, pls[0]]), [scr, '']]) }, final: scr,
      steps: [
        S.nav('nav', 'signage/kiosks'),
        S.click('new', '[data-dg="newki"]', c => c.vis(c.q('#kdmL'))),
        S.select('lang', '#kdmL', c => c.L),
        S.click('demo', `[data-kdemo="${demo}"]`, c => c.vis(c.q('#kiN')), { need: c => c.vis(c.q('#kdmL')) || c.vis(c.q('#kiN')) }),
        { id: 'save', srv: true, target: c => c.q('#mok'), need: c => c.vis(c.q('#kiN')) || !!c.made('kiosk'), done: c => !!c.made('kiosk'), show: (c, el) => el.click() },
        S.nav('back', 'signage'),
        { id: 'pick', srv: true, target: c => c.q(`select[data-dgpdef="${c.sid(scr)}"]`), done: c => c.vis(c.q('.askbox')) || playerOf(c, scr)?.default === 'kiosk:' + c.made('kiosk'), show: (c, el) => c.set(el, 'kiosk:' + c.made('kiosk')) },
        S.confirm('confirm', c => playerOf(c, scr)?.default === 'kiosk:' + c.made('kiosk')),
        { id: 'touch', view: scr, srv: true, done: c => !!c.tv(scr)?.querySelector('.khome-btn'), show: c => c.tv(scr)?.querySelector('.kbtn')?.click() },
        { id: 'home', view: scr, done: c => { const d = c.tv(scr); return !!d && !!d.querySelector('.kbtn') && !d.querySelector('.khome-btn'); }, show: c => { const d = c.tv(scr); (d?.querySelector('.khome-btn:not(.kback)') || d?.querySelector('.khome-btn'))?.click(); } },
      ] };
  }),
  { id: 'rest5', makes: ['layout'], venue: 'restaurant', screens: ['b1', 'b2', 'b3'], playlists: ['breakfast', 'lunch'],
    setup: { defaults: { b1: 'breakfast', b2: 'breakfast', b3: 'breakfast' } }, final: 'b2',
    steps: [
      S.nav('nav', 'signage/layouts'),
      S.click('new', '[data-dg="newly"]', c => c.vis(c.q('.dgtpl'))),
      S.click('tpl', '.dgtpl[data-t="main-ticker"]', c => c.vis(c.q('#lyN')), { need: c => c.vis(c.q('.dgtpl')) || c.vis(c.q('#lyN')) }),
      S.type('name', '#lyN', c => c.T.layoutName, (c, v) => v.trim().length > 1 && v.trim() !== 'Main with a ticker' && !/ticker|شريط|滚动/i.test(v)),
      S.select('plays', '#lyZ select[data-zf="playlist"]', c => c.pl('lunch'), { need: c => c.vis(c.q('#lyN')) }),
      S.click('tick', '#lyZ [data-lysel="1"]', c => c.vis(c.q('#lyZ textarea[data-zf="text"]')), { need: c => c.vis(c.q('#lyN')) }),
      S.type('text', '#lyZ textarea[data-zf="text"]', c => c.T.ticker, (c, v) => v.trim().length > 3 && v.trim() !== 'Welcome'),
      { id: 'save', srv: true, target: c => c.q('#mok'), need: c => c.vis(c.q('#lyN')) || !!c.made('layout'), done: c => !!c.made('layout'), show: (c, el) => el.click() },
      S.click('play', c => `[data-dg="playnow"][data-id="layout:${c.made('layout')}"]`, c => c.vis(c.q('#pnC'))),
      S.chosen('who', 'pnW', '.pnP', c => [c.sid('b2')]),
      S.click('go', '#mok', c => c.vis(c.q('.askbox')) || c.plan('b2')?.playing?.content === 'layout:' + c.made('layout'), { srv: true, need: c => c.vis(c.q('#pnC')) || c.vis(c.q('.askbox')) }),
      S.confirm('confirm', c => c.plan('b2')?.playing?.content === 'layout:' + c.made('layout')),
      S.watch('watch', 'b2', c => c.plan('b2')?.player?.content === 'layout:' + c.made('layout')),
    ] },
  { id: 'rest6', venue: 'restaurant', screens: ['b1', 'b2', 'b3'], playlists: ['lunch'],
    setup: { defaults: { b1: 'lunch', b2: 'lunch', b3: 'lunch' }, reset: ['lunch'] }, final: 'b2',
    steps: [
      S.nav('nav', 'signage/playlists'),
      S.click('edit', c => `[data-dg="editpl"][data-id="${c.pl('lunch')}"]`, c => c.vis(c.q('#plItems .dgitem'))),
      S.click('design', '[data-add="design"]', c => c.vis(c.q('.dgtpc')) || c.vis(c.q('#dsN')), { need: c => c.vis(c.q('#plN')) }),
      S.click('tpl', '.dgtpgrid .dgtpc:nth-child(2)', c => c.vis(c.q('#dsN')), { need: c => c.vis(c.q('.dgtpc')) || c.vis(c.q('#dsN')) }),
      { id: 'words', manual: true, target: c => c.q('#dsC'), need: c => c.vis(c.q('#dsN')), done: () => false },
      S.type('name', '#dsN', c => c.T.slideName),
      { id: 'done', target: c => c.q('#ckAny') || c.q('#dsDone'), need: c => c.vis(c.q('#dsN')) || c.qa('#plItems .dgitem').length > 2, done: c => !c.vis(c.q('#dsN')) && c.qa('#plItems .dgitem').length > 2, show: (c, el) => el.click() },
      S.click('save', '#mok', c => c.vis(c.q('.askbox')) || (plOf(c, 'lunch')?.items || []).some(i => i.kind === 'design'), { srv: true, need: c => c.vis(c.q('#plN')) || c.vis(c.q('.askbox')) }),
      S.confirm('confirm', c => (plOf(c, 'lunch')?.items || []).some(i => i.kind === 'design')),
      S.pause('watch', 'b2', 26000),
    ] },
  { id: 'retail5', makes: ['media'], venue: 'retail', screens: ['totem', 'counter'], playlists: ['collection'],
    setup: { defaults: { totem: 'collection', counter: 'collection' }, reset: ['collection'] }, final: 'counter',
    steps: [
      S.nav('nav', 'signage/playlists'),
      S.click('edit', c => `[data-dg="editpl"][data-id="${c.pl('collection')}"]`, c => c.vis(c.q('#plItems .dgitem'))),
      { id: 'upload', target: c => c.q('label[for="plFile"]'), need: c => c.vis(c.q('#plN')), done: c => c.qa('#plItems .dgitem').length > 3, show: async c => c.upload(c.q('#plFile'), await c.picture()) },
      S.click('save', '#mok', c => c.vis(c.q('.askbox')) || (plOf(c, 'collection')?.items || []).some(i => i.kind === 'media'), { srv: true, need: c => c.vis(c.q('#plN')) || c.vis(c.q('.askbox')) }),
      S.confirm('confirm', c => (plOf(c, 'collection')?.items || []).some(i => i.kind === 'media')),
      S.pause('watch', 'counter', 26000),
    ] },
  { id: 'office4', makes: ['player'], venue: 'office', screens: ['reception', 'meeting', 'newtv'], playlists: ['officeWelcome'],
    setup: { defaults: { reception: 'officeWelcome', meeting: 'officeWelcome' }, reset: ['officeWelcome'] }, final: 'newtv',
    steps: [
      { id: 'look', manual: true, view: 'newtv', done: () => false },
      S.click('add', '[data-dg="pair"]', c => c.vis(c.q('#pcC'))),
      S.type('code', '#pcC', c => c.pairCode(), (c, v) => v.replace(/\D/g, '').length === 6 && v.replace(/\D/g, '') === c.pairCode().replace(/\D/g, '')),
      S.type('name', '#pcN', c => c.T.newScreen),
      { id: 'save', srv: true, target: c => c.q('#mok'), need: c => c.vis(c.q('#pcC')) || !!c.made('player'), done: c => !!c.made('player'), show: (c, el) => el.click() },
      { id: 'pick', srv: true, target: c => c.q(`select[data-dgpdef="${c.made('player')}"]`), done: c => c.vis(c.q('.askbox')) || (c.D?.players || []).find(p => p.id === c.made('player'))?.default === content('officeWelcome')(c), show: (c, el) => c.set(el, content('officeWelcome')(c)) },
      S.confirm('confirm', c => (c.D?.players || []).find(p => p.id === c.made('player'))?.default === content('officeWelcome')(c)),
      S.pause('watch', 'newtv', 14000),
    ] },
  { id: 'office5', venue: 'office', screens: ['reception', 'meeting'], playlists: ['officeWelcome'],
    setup: { defaults: { reception: 'officeWelcome', meeting: 'officeWelcome' }, reset: ['officeWelcome'] }, final: 'reception',
    steps: [
      S.nav('nav', 'signage/playlists'),
      S.click('edit', c => `[data-dg="editpl"][data-id="${c.pl('officeWelcome')}"]`, c => c.vis(c.q('#plItems .dgitem'))),
      S.click('widget', '[data-add="widget"]', c => c.vis(c.q('[data-w="clock"]')) || c.vis(c.q('#wOk')), { need: c => c.vis(c.q('#plN')) }),
      S.click('clock', '[data-w="clock"]', c => c.vis(c.q('#wOk'))),
      S.click('add', '#wOk', c => c.qa('#plItems .dgitem').length > 1, { need: c => c.vis(c.q('#plN')) }),
      S.click('save', '#mok', c => c.vis(c.q('.askbox')) || (plOf(c, 'officeWelcome')?.items || []).some(i => i.kind === 'widget'), { srv: true, need: c => c.vis(c.q('#plN')) || c.vis(c.q('.askbox')) }),
      S.confirm('confirm', c => (plOf(c, 'officeWelcome')?.items || []).some(i => i.kind === 'widget')),
      S.pause('watch', 'reception', 26000),
    ] },
  { id: 'office6', venue: 'office', screens: ['reception', 'meeting'], playlists: ['officeWelcome'],
    setup: { defaults: { reception: 'officeWelcome', meeting: 'officeWelcome' }, reset: ['officeWelcome'] }, final: 'meeting',
    steps: [
      { id: 'open', target: c => { const e = c.q(`[data-dg="edit"][data-id="${c.sid('meeting')}"]`); return c.vis(e) ? e : c.q(`details.dgmore[data-pid="${c.sid('meeting')}"] > summary`); }, done: c => c.vis(c.q('#peHa')), show: (c, el) => { el.click(); if (el.tagName === 'SUMMARY') setTimeout(() => c.q(`[data-dg="edit"][data-id="${c.sid('meeting')}"]`)?.click(), 600); } },
      S.click('add', '#peHa', c => c.qa('#peH .peh').length > 0, { need: c => c.vis(c.q('#peHa')), show: (c, el) => { if (!c.qa('#peH .peh').length) el.click(); } }),
      { id: 'times', target: c => c.q('#peH [data-h=on]'), need: c => c.vis(c.q('#peHa')), done: c => { const on = c.q('#peH [data-h=on]')?.value, off = c.q('#peH [data-h=off]')?.value, n = hhmm(scrNow(c, 'meeting')); return !!on && !!off && !(on <= off ? (on <= n && n < off) : (n >= on || n < off)); },
        tip: c => hoursSlot(scrNow(c, 'meeting')).join(' – '), show: c => { const [on, off] = hoursSlot(scrNow(c, 'meeting')); c.set(c.q('#peH [data-h=on]'), on); c.set(c.q('#peH [data-h=off]'), off); } },
      { id: 'save', srv: true, target: c => c.q('#mok'), need: c => c.vis(c.q('#peHa')) || (playerOf(c, 'meeting')?.hours || []).length > 0, done: c => (playerOf(c, 'meeting')?.hours || []).length > 0, show: (c, el) => el.click() },
      S.watch('watch', 'meeting', c => !!playerOf(c, 'meeting')?.asleep, 45000),
    ] },
  { id: 'office7', venue: 'office', screens: ['reception', 'meeting'], playlists: ['officeWelcome'],
    setup: { defaults: { reception: 'officeWelcome', meeting: 'officeWelcome' } }, final: 'wide',
    steps: [
      S.nav('nav', 'signage/reports'),
      S.click('days', '[data-dg="days"][data-id="1"]', c => c.vis(c.q('#rpS')) && c.q('[data-dg="days"][data-id="1"]')?.classList.contains('on'), { need: c => c.hash() === '#signage/reports' }),
      S.select('screen', '#rpS', c => 'p:' + c.sid('reception')),
      { id: 'read', manual: true, target: c => c.q('#dgRep table') || c.q('#dgRep'), need: c => c.vis(c.q('#rpS')), done: () => false },
      { id: 'csv', manual: true, target: c => c.q('#dgCsv'), need: c => c.vis(c.q('#rpS')), done: () => false },
    ] },

  // ---------------- 26 Dec 2026: the head office, for administrators: users, approvals, ad sales, licence, event
  // log, system settings, the API. Lessons that change a setting for the whole server (approval) put it back as it
  // was; the licence, system and API lessons only look, they change nothing.
  { id: 'admin1', makes: ['user'], poll: ['state'], venue: 'admin', screens: ['reception', 'meeting'], playlists: ['officeWelcome'],
    setup: { defaults: { reception: 'officeWelcome', meeting: 'officeWelcome' } }, final: 'wide',
    steps: [
      S.nav('nav', 'users'),
      S.click('add', '[data-act="adduser"]', c => c.vis(c.q('#uN'))),
      S.type('name', '#uN', c => c.T.userName),
      S.type('login', '#uU', c => { const taken = new Set((c.X.state?.users || []).map(u => u.username)); let n = c.T.userLogin, i = 2; while (taken.has(n)) n = c.T.userLogin + i++; return n; }, (c, v) => /^[\w.@-]{3,}$/.test(v.trim()) && !(c.X.state?.users || []).some(u => u.username === v.trim())),
      S.type('password', '#uP', () => 'Guide-' + Math.random().toString(36).slice(2, 10) + 'a1A!', (c, v) => v.length >= 8),
      S.select('role', '#uR', () => 'Editor'),
      { id: 'save', srv: true, target: c => c.q('#mok'), need: c => c.vis(c.q('#uN')) || !!c.made('user'), done: c => !!c.made('user'), show: (c, el) => el.click() },
      { id: 'roles', manual: true, target: c => [...c.qa('.sec h2')].find(h => /Roles|الأدوار|角色/.test(h.textContent))?.parentElement || null, done: () => false },
    ] },
  { id: 'admin2', poll: ['changes'], venue: 'admin', screens: ['reception', 'meeting'], playlists: ['officeWelcome', 'townhall'],
    setup: { defaults: { reception: 'officeWelcome', meeting: 'officeWelcome' }, editor: true, approval: true }, final: 'reception',
    steps: [
      S.nav('nav', 'signage/approvals'),
      { id: 'on', srv: true, target: c => c.q('#apOn'), done: c => c.X.changes?.approval === true, show: (c, el) => { if (!el.checked) el.click(); } },   // a second press would switch it off again
      { id: 'ask', srv: true, auto: c => c.editorChange(), show: c => c.editorChange(), done: c => !!c.pendingFor('reception') },
      { id: 'approve', srv: true, target: c => c.q(`[data-apr="approve"][data-id="${c.pendingFor('reception')?.id || c.lastChange}"]`), done: c => playerOf(c, 'reception')?.default === content('townhall')(c), show: (c, el) => el.click() },
      S.watch('watch', 'reception', c => showsOn(c, 'reception', 'townhall'), 25000),
      { id: 'off', srv: true, target: c => c.q('#apOn'), done: c => c.X.changes?.approval === c.approvalBefore, show: (c, el) => { if (el.checked !== c.approvalBefore) el.click(); } },
    ] },
  { id: 'admin3', makes: ['advertiser', 'campaign'], poll: ['ads'], venue: 'admin', screens: ['reception', 'meeting'], playlists: ['officeAds'],
    setup: { defaults: { reception: 'officeAds', meeting: 'officeAds' }, group2: ['reception', 'meeting'], advert: true }, final: 'reception',
    steps: [
      S.nav('nav', 'signage/ads'),
      S.click('adv', '[data-ad="adv"]', c => c.vis(c.q('#avN'))),
      S.type('name', '#avN', c => c.T.advertiser),
      { id: 'save', srv: true, target: c => c.q('#mok'), need: c => c.vis(c.q('#avN')) || !!c.made('advertiser'), done: c => !!c.made('advertiser'), show: (c, el) => el.click() },
      S.click('book', '[data-ad="new"]', c => c.vis(c.q('#cpN'))),
      { id: 'who', target: c => { const w = c.qa('.cpG'), adv = c.q('#cpA'); if (adv && c.made('advertiser') && adv.value !== c.made('advertiser')) return adv; return w.find(x => (x.value === c.group2()) !== x.checked) || null; }, need: c => c.vis(c.q('#cpN')),
        done: c => { const on = c.qa('.cpG:checked').map(x => x.value); return on.length === 1 && on[0] === c.group2() && c.q('#cpA')?.value === c.made('advertiser'); },
        show: c => { const adv = c.q('#cpA'); if (adv && c.made('advertiser')) c.set(adv, c.made('advertiser')); for (const x of c.qa('.cpG')) if ((x.value === c.group2()) !== x.checked) c.click(x); } },
      S.type('cname', '#cpN', c => c.T.campaign),
      { id: 'ad', target: c => c.q(`#cpM input[value="${c.advert()}"]`)?.closest('label') || c.q('#cpM'), need: c => c.vis(c.q('#cpN')), done: c => !!c.q(`#cpM input[value="${c.advert()}"]`)?.checked, show: c => c.click(c.q(`#cpM input[value="${c.advert()}"]`)) },
      { id: 'go', srv: true, target: c => c.q('#cpBook'), need: c => c.vis(c.q('#cpN')) || !!c.made('campaign'), done: c => !!c.made('campaign') && ['approved'].includes((c.X.ads?.campaigns || []).find(x => x.id === c.made('campaign'))?.status), show: (c, el) => el.click() },
      S.pause('watch', 'reception', 30000),
    ] },
  { id: 'admin4', venue: 'admin', screens: ['reception', 'meeting'], playlists: ['officeWelcome'],
    setup: { defaults: { reception: 'officeWelcome', meeting: 'officeWelcome' } }, final: 'wide',
    steps: [
      S.nav('nav', 'features'),
      { id: 'meta', manual: true, target: c => c.q('.ftmeta'), need: c => c.hash() === '#features', done: () => false },
      { id: 'sign', manual: true, target: c => [...c.qa('.ftsec')].find(x => /Sign Pro/.test(x.querySelector('h2')?.textContent || '')) || c.q('.ftsec'), need: c => c.hash() === '#features', done: () => false },
      { id: 'print', manual: true, target: c => c.q('#ftPrint'), need: c => c.hash() === '#features', done: () => false },
    ] },
  { id: 'admin5', venue: 'admin', screens: ['reception', 'meeting'], playlists: ['officeWelcome'],
    setup: { defaults: { reception: 'officeWelcome', meeting: 'officeWelcome' } }, final: 'wide',
    steps: [
      S.nav('nav', 'logs'),
      { id: 'search', target: c => c.q('#lq'), need: c => c.hash() === '#logs', done: c => (c.q('#lq')?.value || '').trim().length >= 2 && c.qa('#lb tr').some(r => r.children.length >= 4), show: (c, el) => c.set(el, c.T.logWord) },
      { id: 'read', manual: true, target: c => c.q('#lb'), need: c => c.hash() === '#logs', done: () => false },
      { id: 'csv', manual: true, target: c => c.q('[data-act="csv"]'), need: c => c.hash() === '#logs', done: () => false },
    ] },
  { id: 'admin6', venue: 'admin', screens: ['reception', 'meeting'], playlists: ['officeWelcome'],
    setup: { defaults: { reception: 'officeWelcome', meeting: 'officeWelcome' } }, final: 'wide',
    steps: [
      S.nav('nav', 'system'),
      { id: 'lang', manual: true, optional: true, target: c => c.q('#langCard'), need: c => c.hash() === '#system', done: () => false },
      { id: 'live', manual: true, optional: true, target: c => c.q('#liveAsk')?.closest('.card'), need: c => c.hash() === '#system', done: () => false },
      { id: 'clock', manual: true, optional: true, target: c => c.q('#clockCard'), need: c => c.hash() === '#system', done: () => false },
      { id: 'key', manual: true, optional: true, target: c => c.q('#ctlf'), need: c => c.hash() === '#system', done: () => false },
      { id: 'diag', manual: true, optional: true, target: c => c.q('#diagChip') || c.q('#diagCard'), need: c => c.hash() === '#system', done: () => false },
    ] },
  { id: 'admin7', venue: 'admin', screens: ['reception', 'meeting'], playlists: ['officeWelcome'],
    setup: { defaults: { reception: 'officeWelcome', meeting: 'officeWelcome' } }, final: 'wide',
    steps: [
      S.nav('nav', 'api'),
      S.type('cmd', '#cmdi', () => 'HELP', (c, v) => v.trim().toUpperCase() === 'HELP' || (c.q('#term')?.textContent || '').length > 400),
      { id: 'run', target: c => c.q('#cmdf button'), need: c => c.hash() === '#api', done: c => (c.q('#term')?.textContent || '').length > 400, show: (c, el) => el.click() },
      { id: 'read', manual: true, target: c => c.q('#term'), need: c => c.hash() === '#api', done: () => false },
      { id: 'kit', manual: true, target: c => c.q('.devkit'), need: c => c.hash() === '#api', done: () => false },
    ] },
];
export const VENUE_ORDER = ['lobby', 'restaurant', 'retail', 'office', 'admin'];
// The screens of each place (as in live-scene.js). newtv is not a virtual screen: it is a new screen to be added.
export const VENUE_SCREENS = { lobby: ['tv', 'lift', 'gkiosk'], restaurant: ['b1', 'b2', 'b3', 'okiosk'], retail: ['totem', 'counter', 'skiosk'], office: ['reception', 'meeting', 'newtv'], admin: ['reception', 'meeting'] };
// The lessons in the order of the list: each place's own, first set then second.
LESSONS.sort((a, b) => VENUE_ORDER.indexOf(a.venue) - VENUE_ORDER.indexOf(b.venue) || a.id.localeCompare(b.id, 'en', { numeric: true }));
