// Hipersign Wall Pro web console. Talks to the control server's REST API and listens on /ws for changes.
'use strict';
{
const $ = (q, el = document) => el.querySelector(q);
const $$ = (q, el = document) => [...el.querySelectorAll(q)];
// 12 Dec 2026: pages that refresh every few seconds only touch the page when something changed (no blinking,
// no lost scroll position, pictures not loaded again).
const setH = (el, html) => { if (!el || el.__h === html) return false; el.innerHTML = html; el.__h = html; return true; };
const esc = s => String(s ?? '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
const TCOL = { hdmi: '#3d6dff', stream: '#1fa463', web: '#9b5cf6', media: '#e19516', image: '#c2410c', vnc: '#139fb0', rdp: '#139fb0', pattern: '#64748b', clock: '#0f766e', ticker: '#b45309', cycle: '#4f46e5', desktop: '#0369a1', document: '#be123c', share: '#7c3aed', welcome: '#0e7490', airplay: '#334155', miracast: '#15803d', sender: '#b91c1c' };
const TSHORT = { hdmi: 'HDMI', stream: 'IP', web: 'WEB', media: 'VIDEO', image: 'IMG', vnc: 'VNC', rdp: 'RDP', pattern: 'TEST', clock: 'CLOCK', ticker: 'TEXT', cycle: 'CYCLE', desktop: 'PC', document: 'PDF', share: 'SHARE', welcome: 'ROOM', airplay: 'AIR', miracast: 'CAST', sender: 'OPS' };
const GROUP = { hdmi: 'Inputs', stream: 'Cameras', web: 'Web', media: 'Media', image: 'Media', vnc: 'PCs', rdp: 'PCs', pattern: 'Test', clock: 'Overlays', ticker: 'Overlays', cycle: 'Cameras', desktop: 'Inputs', document: 'Media', share: 'Sharing', welcome: 'Sharing', airplay: 'Sharing', miracast: 'Sharing', sender: 'PCs' };
const GENERATED = ['pattern', 'clock', 'ticker'];
const docPager = s => `<div class="row pager"><button class="btn sm" data-act="docpg" data-id="${esc(s.id)}" data-p="1" title="First page" aria-label="First page">«</button><button class="btn sm" data-act="docpg" data-id="${esc(s.id)}" data-d="-1" title="Previous page" aria-label="Previous page">‹</button><b>Page ${s.page || 1}${s.pages ? ' of ' + s.pages : ''}</b><button class="btn sm" data-act="docpg" data-id="${esc(s.id)}" data-d="1" title="Next page" aria-label="Next page">›</button></div>`;
const deskLabel = a => /^window:/.test(a || '') ? 'Window: ' + a.slice(7) : /^wgc:/.test(a || '') ? 'Window (video capture): ' + a.slice(4) : /^monitor:/.test(a || '') ? 'Monitor ' + a.slice(8) : a;
const KVM_TYPES = ['vnc', 'rdp', 'web', 'sender'];
// 1.5 operator node: where an "Operator PC" source comes from, instead of an address.
const senderLabel = s => s.sender?.live ? `Live from ${s.sender.machine}${s.sender.control ? ' (control allowed)' : ''}` : 'Hipersign Operator app (not sending now)';
const FILES = ['media', 'image', 'document'];
const ICON = {
  touch: '<path d="M9 11V5.5a1.5 1.5 0 0 1 3 0V10m0-1.5a1.5 1.5 0 0 1 3 0V11m0-1a1.5 1.5 0 0 1 3 0v4.5A5.5 5.5 0 0 1 12.5 20h-1a5 5 0 0 1-4-2l-3-4a1.5 1.5 0 0 1 2.3-1.9L9 14"/>',
  wall: '<rect x="3" y="4" width="18" height="14" rx="2"/><path d="M12 4v14M3 11h18"/>',
  sources: '<path d="M9 3v5M15 3v5M7 8h10v3a5 5 0 0 1-10 0zM12 16v5"/>',
  layouts: '<rect x="3" y="3" width="8" height="8" rx="1.5"/><rect x="13" y="3" width="8" height="5" rx="1.5"/><rect x="13" y="10" width="8" height="11" rx="1.5"/><rect x="3" y="13" width="8" height="8" rx="1.5"/>',
  displays: '<rect x="2" y="4" width="20" height="13" rx="2"/><path d="M8 21h8M12 17v4"/>',
  users: '<circle cx="9" cy="8" r="3.5"/><path d="M2.5 20c.8-3.6 3.4-5.5 6.5-5.5s5.7 1.9 6.5 5.5M16 4.5a3.5 3.5 0 0 1 0 7M18.5 14.8c1.6.8 2.6 2.5 3 5.2"/>',
  features: '<path d="M9 11l2 2 4-4"/><rect x="4" y="3" width="16" height="18" rx="2"/><path d="M8 17h8"/>',
  logs: '<path d="M8 6h13M8 12h13M8 18h13M3.5 6h.01M3.5 12h.01M3.5 18h.01"/>',
  system: '<circle cx="12" cy="12" r="3"/><path d="M12 2v3M12 19v3M2 12h3M19 12h3M4.9 4.9 7 7M17 17l2.1 2.1M4.9 19.1 7 17M17 7l2.1-2.1"/>',
  api: '<path d="M8 7l-5 5 5 5M16 7l5 5-5 5M14 4l-4 16"/>',
  audio: '<path d="M4 9h4l5-4v14l-5-4H4zM16.5 9a4 4 0 0 1 0 6M19 6.5a8 8 0 0 1 0 11"/>',
  room: '<rect x="2" y="3" width="20" height="12" rx="2"/><path d="M7 21l2-6M17 21l-2-6M9 9l2 2 4-4"/>',
  alarms: '<path d="M6 16V11a6 6 0 0 1 12 0v5l2 2H4zM10 21h4"/>',
  recordings: '<circle cx="12" cy="12" r="9"/><circle cx="12" cy="12" r="3.5" fill="currentColor"/>',
  routing: '<rect x="3" y="3" width="18" height="18" rx="2"/><path d="M3 9h18M3 15h18M9 3v18M15 3v18"/><circle cx="12" cy="12" r="1.6" fill="currentColor"/>',
  sites: '<path d="M3 21h18M5 21V8l7-5 7 5v13"/><path d="M9 21v-6h6v6M9 11h.01M15 11h.01"/>',
  camera: '<rect x="2" y="6" width="14" height="12" rx="2"/><path d="M16 10.5 22 7v10l-6-3.5"/>',
  booking: '<rect x="3" y="4" width="18" height="17" rx="2"/><path d="M3 9h18M8 2v4M16 2v4M8 14l2.5 2.5L16 12"/>',
  media: '<rect x="3" y="4" width="18" height="16" rx="2"/><circle cx="8.5" cy="9.5" r="1.8"/><path d="M21 16l-5-5-9 9"/>',
  chart: '<path d="M4 20V10M10 20V4M16 20v-7M21 20H3"/>',
  money: '<rect x="3" y="6" width="18" height="12" rx="2"/><circle cx="12" cy="12" r="2.5"/><path d="M6 9v.01M18 15v.01"/>',
  apps: '<rect x="3.5" y="3.5" width="5" height="5" rx="1"/><rect x="9.5" y="3.5" width="5" height="5" rx="1"/><rect x="15.5" y="3.5" width="5" height="5" rx="1"/><rect x="3.5" y="9.5" width="5" height="5" rx="1"/><rect x="9.5" y="9.5" width="5" height="5" rx="1"/><rect x="15.5" y="9.5" width="5" height="5" rx="1"/><rect x="3.5" y="15.5" width="5" height="5" rx="1"/><rect x="9.5" y="15.5" width="5" height="5" rx="1"/><rect x="15.5" y="15.5" width="5" height="5" rx="1"/>',
  home: '<path d="M3 11 12 4l9 7"/><path d="M5 10v10h14V10"/><path d="M10 20v-5h4v5"/>',
  sliders: '<path d="M4 6h10M18 6h2M4 12h4M12 12h8M4 18h12M20 18h0"/><circle cx="16" cy="6" r="2"/><circle cx="10" cy="12" r="2"/><circle cx="18" cy="18" r="2"/>',
  devices: '<rect x="3" y="4" width="12" height="16" rx="2"/><path d="M8 17h2"/><rect x="17" y="8" width="4" height="12" rx="1"/>',
  calendar: '<rect x="3" y="4" width="18" height="17" rx="2"/><path d="M3 9h18M8 2v4M16 2v4"/>',
  ai: '<path d="M12 3l1.8 4.7L18.5 9.5l-4.7 1.8L12 16l-1.8-4.7L5.5 9.5l4.7-1.8z"/><path d="M19 15l.8 2.2L22 18l-2.2.8L19 21l-.8-2.2L16 18l2.2-.8z"/>',
  laptop: '<rect x="4" y="5" width="16" height="11" rx="1.5"/><path d="M2 19h20"/>',
  led: '<rect x="3" y="4" width="18" height="13" rx="1"/><path d="M7 8h.01M11 8h.01M15 8h.01M7 12h.01M11 12h.01M15 12h.01M19 8h.01M19 12h.01" stroke-width="2.6" stroke-linecap="round"/><path d="M9 21h6M12 17v4"/>',
  check: '<path d="M4 12l5 5L20 6"/>',
  bell: '<path d="M6 16V11a6 6 0 0 1 12 0v5l2 2H4z"/><path d="M10 21h4"/>',
  signage: '<rect x="3" y="3" width="18" height="13" rx="2"/><path d="M10 7.5v5l4-2.5z"/><path d="M12 16v5M8 21h8"/>',
  search: '<circle cx="11" cy="11" r="7"/><path d="m20 20-3.5-3.5"/>',
  gear: '<circle cx="12" cy="12" r="3"/><path d="M19.4 15a1.7 1.7 0 0 0 .3 1.8l.1.1a2 2 0 1 1-2.8 2.8l-.1-.1a1.7 1.7 0 0 0-1.8-.3 1.7 1.7 0 0 0-1 1.5V21a2 2 0 1 1-4 0v-.1a1.7 1.7 0 0 0-1.1-1.5 1.7 1.7 0 0 0-1.8.3l-.1.1a2 2 0 1 1-2.8-2.8l.1-.1a1.7 1.7 0 0 0 .3-1.8 1.7 1.7 0 0 0-1.5-1H3a2 2 0 1 1 0-4h.1a1.7 1.7 0 0 0 1.5-1.1 1.7 1.7 0 0 0-.3-1.8l-.1-.1a2 2 0 1 1 2.8-2.8l.1.1a1.7 1.7 0 0 0 1.8.3H9a1.7 1.7 0 0 0 1-1.5V3a2 2 0 1 1 4 0v.1a1.7 1.7 0 0 0 1 1.5 1.7 1.7 0 0 0 1.8-.3l.1-.1a2 2 0 1 1 2.8 2.8l-.1.1a1.7 1.7 0 0 0-.3 1.8V9a1.7 1.7 0 0 0 1.5 1H21a2 2 0 1 1 0 4h-.1a1.7 1.7 0 0 0-1.5 1z"/>'
};
const ic = n => `<svg class="i" viewBox="0 0 24 24" aria-hidden="true">${ICON[n]}</svg>`;
const NAV = [['wall', 'Wall control', 0], ['routing', 'Routing', 1], ['sources', 'Sources', 0], ['layouts', 'Layouts & schedules', 0], ['displays', 'Displays', 2], ['led', 'LED processors', 1, 'led'], ['audio', 'Audio', 1], ['alarms', 'Alarms', 0], ['wallai', 'Private AI', 0, 'ai'], ['recordings', 'Recordings', 0], ['sites', 'Sites', 1],
  ['room', 'Overview', 1, 'home'], ['room/settings', 'Room & sharing', 1, 'sliders'], ['room/devices', 'Touch panels & controls', 2, 'devices'], ['room/calendar', 'Calendar', 1, 'calendar'], ['room/ai', 'Private AI', 3, 'ai'], ['room/byom', 'Bring your own meeting', 1, 'laptop'], ['room/idle', 'Idle screen', 1, 'signage'],
  ['rooms:wall', 'Screen control', 0, 'wall'], ['rooms:sources', 'Sources', 0, 'sources'], ['rooms:layouts', 'Layouts & schedules', 0, 'layouts'], ['rooms:displays', 'Displays & screen power', 2, 'displays'], ['rooms:audio', 'Audio', 1, 'audio'], ['rooms:recordings', 'Recordings', 0, 'recordings'],
  ['booking', 'Rooms & door panels', 2], ['booking/calendars', 'Calendars', 3, 'calendar'], ['booking/signage', 'Signage on panels', 2, 'signage'], ['booking:media', 'Media library', 2, 'media'], ['booking/reports', 'Reports', 1, 'chart'],
  ['signage', 'Screens', 0, 'displays'], ['signage/playlists', 'Playlists', 1, 'layouts'], ['signage/layouts', 'Layouts', 1, 'wall'], ['signage/kiosks', 'Touch kiosks', 1, 'touch'], ['signage/schedule', 'Schedule', 1, 'calendar'], ['signage:media', 'Media library', 2, 'media'], ['signage/reports', 'Reports', 0, 'chart'], ['signage/alerts', 'Alerts', 2, 'bell'], ['signage/approvals', 'Approvals', 1, 'check'], ['signage/ads', 'Ad sales', 1, 'money'],
  ['users', 'Users & access', 3], ['features', 'Licence & features', 0], ['logs', 'Event log', 0], ['system', 'System', 2], ['api', 'API & control', 0]];
// 10 Dec 2026 (note 19): one console, four Hipersign products. The switcher (top left) picks the product; each has its
// own menu, and users, the event log, system and API are shared settings below every menu. Products this server does
// not run are offered under "More Hipersign products".
const PRODUCTS = [
  { id: 'videowall', name: 'Wall Pro', long: 'Advanced video wall controller with private AI', nav: ['wall', 'routing', 'sources', 'layouts', 'displays', 'led', 'audio', 'alarms', 'wallai', 'recordings', 'sites'] },
  // 10 Dec 2026: Meet Pro sold on its own has everything it needs for the room's screens (the controller's main
  // screens): screen control, sources, layouts, displays, audio and recordings, the same pages as Wall Pro.
  { id: 'rooms', name: 'Meet Pro', long: 'Meeting rooms with wireless sharing and private AI', nav: ['room', 'rooms:wall', 'rooms:sources', 'rooms:layouts', 'room/settings', 'rooms:displays', 'rooms:audio', 'room/devices', 'room/calendar', 'room/ai', 'rooms:recordings', 'room/byom', 'room/idle'] },
  { id: 'booking', name: 'Book Pro', long: 'Room booking door panels with digital signage', nav: ['booking', 'booking/calendars', 'booking/signage', 'booking:media', 'booking/reports'] },
  { id: 'signage', name: 'Sign Pro', long: 'Digital signage for every screen, with private AI', nav: ['signage', 'signage/playlists', 'signage/layouts', 'signage/kiosks', 'signage/schedule', 'signage:media', 'signage/reports', 'signage/alerts', 'signage/approvals', 'signage/ads'] }];
const SHARED = ['users', 'features', 'logs', 'system', 'api'];
const prodState = id => ((D && D.products) || []).find(p => p.id === id)?.state || (id === 'signage' ? 'soon' : 'licensed');
// An ended licence or trial keeps its menu (the product shows the Unlicensed mark rather than stopping).
const prodOn = id => ['licensed', 'trial', 'expired', 'trial-ended', 'unlicensed'].includes(prodState(id));
// 11 Dec 2026: an ended product keeps its menu, but every page of it shows the lock screen (no grace days) and the server
// refuses its changes; the wall keeps its last layout with the mark.
const prodLocked = id => ['expired', 'trial-ended', 'unlicensed', 'off'].includes(prodState(id));
const prodOf = p => p.includes(':') ? p.split(':')[0] : (PRODUCTS.find(x => x.nav.includes(p)) || PRODUCTS.find(x => x.nav.includes(p.split('/')[0])))?.id;
function curProduct() {
  let p = U.product || (() => { try { return localStorage.getItem('wp.product'); } catch (e) { return null; } })();
  if (!p || !prodOn(p)) p = PRODUCTS.find(x => prodOn(x.id))?.id || 'videowall';
  return p;
}
// 1.0: the Sites page exists only on a central console.
const BOOKING_ONLY = ['booking', 'users', 'features', 'logs', 'system', 'api'];
const bookingRole = () => D && D.server && D.server.role === 'booking';
// 15 Dec 2026: a server that runs one product only: a RoomBook server ("booking") or a Sign Pro server, on-premise or one
// customer's container in Hipersign's cloud ("signage"). D.server.cloud = hosted by Hipersign (updates are Hipersign's).
const soleRole = () => D && D.server && ['booking', 'signage'].includes(D.server.role) ? D.server.role : null;
const cloudMode = () => !!(D && D.server && D.server.cloud);
const soleNav = id => { const r = soleRole(); if (!r) return true; if (r === 'booking') return BOOKING_ONLY.includes(id); return SHARED.includes(id) || (PRODUCTS.find(p => p.id === r) || { nav: [] }).nav.includes(id); };
const navOk = n => can(n[2]) && (n[0] !== 'sites' || (D.server && D.server.centralOn)) && soleNav(n[0]);

let D = null;                 // state from the server
const U = { page: 'wall', sel: null, active: null, live: true, pending: 0, snap: 'half', grid: null, filter: 'All', pv: null, logQ: '', logCat: 'All', apiOut: [] };
try { Object.assign(U, JSON.parse(localStorage.getItem('wp-ui') || '{}'), { sel: null, pending: 0, apiOut: [], filter: 'All' }); } catch (e) { }
const saveUi = () => { try { localStorage.setItem('wp-ui', JSON.stringify({ live: U.live, snap: U.snap, grid: U.grid, thumbs: U.thumbs })); } catch (e) { } };
let hist = [], drag = null, stageRO = null, ws = null, snapTimer = null;

// ---------- server calls ----------
async function api(method, url, body, headers = {}) {
  const isForm = body instanceof FormData;
  const r = await fetch(url, { method, credentials: 'same-origin', headers: isForm ? headers : { 'Content-Type': 'application/json', ...headers }, body: isForm ? body : body === undefined ? undefined : JSON.stringify(body) });
  if (r.status === 401 && url !== '/api/login') { showLogin(); throw new Error('Please sign in again.'); }
  const ct = r.headers.get('content-type') || '';
  const data = ct.includes('json') ? await r.json() : null;
  if (!r.ok) throw new Error((data && data.error) || `Request failed (${r.status})`);
  // 13 Dec 2026 (Sign Pro approval): held for an approver. Say so, instead of the "saved" message the page shows next.
  if (r.status === 202 && data && data.pending) { toast('Sent for approval: ' + data.summary, 'info'); U.toastHold = Date.now() + 2500; }
  return data;
}
const can = lvl => D && D.me.level >= lvl;
// A source as the server shows it, made fit to send back: without the fields that are only for display
// ("onvif" is shown as yes/no, but stored as the camera's address and kept by the server).
const srcBody = (x, change = {}) => { const { onvif, typeLabel, hasSecret, state, fmt, feedStatus, locked, ...rest } = x; return { ...rest, secret: null, ...change }; };
const src = id => (D.allSources || D.sources).find(s => s.id === id);
// Sources shown only because a layout uses them (limited rights) are kept for drawing, not offered for use.
const ROOM_TYPES = ['share', 'welcome', 'airplay', 'miracast'];
const roomsHere = () => prodOn('rooms');
// 10 Dec 2026: operator PCs, display nodes and wireless share are paid add-ons (none in Standard, Plus or the trial;
// wireless share also comes with Meet Pro).
const addonOn = k => { const a = D && D.addons; if (!a) return true; return k === 'share' ? !!a.share : a[k] > 0; };
const shareHere = () => addonOn('share');
const ADDON_NAME = { operatorPcs: 'Operator PCs', displayNodes: 'Display nodes', share: 'Wireless share' };
const addonNote = k => addonOn(k) ? '' : `<p class="addonlock"><span class="pill addon">🔒 Add-on</span> ${ADDON_NAME[k]} ${k === 'share' ? 'is an add-on to Wall Pro (it comes with Meet Pro)' : 'are an add-on to Wall Pro'}, not included in Standard, Plus or the trial. Ask Hipersign to add ${k === 'share' ? 'it' : 'them'} to your licence.</p>`;
const prep = d => {
  // 10 Dec 2026: the meeting room's own inputs (wireless shares, AirPlay, Miracast, welcome screen) appear only when
  // the Meet Pro product runs on this controller.
  if (d && d.sources) { d.allSources = d.allSources || d.sources; const rm = ((d.products || []).find(p => p.id === 'rooms') || { state: 'licensed' }).state; const sh = d.addons ? d.addons.share : ['licensed', 'trial'].includes(rm); d.sources = d.allSources.filter(s => !s.locked && (sh || !ROOM_TYPES.includes(s.type))); }
  // 0.8 several walls: the console works on one wall at a time (the switcher in the top bar).
  if (d && d.layouts) {
    d.allLayouts = d.allLayouts || d.layouts;
    const walls = d.walls || [];
    if (walls.length) {
      let saved = null; try { saved = localStorage.getItem('wp.wall'); } catch (e) { }
      const w = walls.find(x => x.id === (U.wallId || saved)) || walls[0];
      U.wallId = w.id; d.wall = w; d.onWall = w.onWall;
      d.layouts = d.allLayouts.filter(l => (l.wallId || 'main') === w.id);
    }
  }
  return d;
};
const wallOfLay = l => (D.walls || []).find(w => w.id === (l.wallId || 'main'));
const lay = id => (D.allLayouts || D.layouts).find(l => l.id === id);
const cur = () => lay(U.active) || lay(D.onWall) || D.layouts[0];
const WW = () => D.wall.cols * D.wall.dw, HH = () => D.wall.rows * D.wall.dh;
function toast(msg, kind) { if (U.toastHold > Date.now() && kind !== 'err' && kind !== 'info') return; const t = document.createElement('div'); t.className = 'toast' + (kind ? ' ' + kind : ''); t.textContent = msg; $('#toasts').append(t); setTimeout(() => t.remove(), 3200); }
const fail = e => toast(e.message || String(e), 'err');

// ---------- 19 Dec 2026: drag and drop (mouse, finger and pen) ----------
// One engine for the whole console. A drag source is any element with data-dk="<kind>" (data-dk-id, data-dk-label,
// data-dk-ids for several selected at once, data-dk-thumb: a selector inside it whose copy becomes the picture). A
// place to drop on is data-dt="<type>"; what a drop does is a rule: HSDrag.rule(type, kinds, drop, {label, ok,
// insert}). Lists that reorder use HSDrag.sortable(list, {items, handle, axis, move}). A mouse or pen starts a drag
// after 6 px; a finger after a short press (so the page still scrolls), or at once on a ⋮⋮ grip. Esc puts it back.
// Every drop stays possible without dragging (buttons and pickers are unchanged).
const HSDrag = (() => {
  const rules = [], lists = new Map(); let S = null, supUntil = 0;
  const rule = (type, kinds, drop, o = {}) => { rules.push({ type, kinds: [].concat(kinds), drop, ...o }); };
  const ruleFor = (src, el) => el && el.dataset && rules.find(r => r.type === el.dataset.dt && r.kinds.includes(src.kind) && (!r.ok || r.ok(src, el)));
  const sortable = (list, o) => { lists.set(list, o); list.classList.add('dksort'); };
  const rtl = () => document.documentElement.dir === 'rtl';
  const buzz = n => { try { navigator.vibrate && navigator.vibrate(n); } catch (e) { } };
  const FLIP = (els, mutate) => { const r0 = new Map(els.map(e => [e, e.getBoundingClientRect()])); mutate();
    els.forEach(e => { const a = r0.get(e), b = e.getBoundingClientRect(), dx = a.left - b.left, dy = a.top - b.top; if ((dx || dy) && e.animate) e.animate([{ transform: `translate(${dx}px,${dy}px)` }, { transform: 'none' }], { duration: 200, easing: 'cubic-bezier(.2,.9,.25,1)' }); }); };
  const scroller = el => { for (let p = el; p && p !== document.body; p = p.parentElement) { const s = getComputedStyle(p); if (/(auto|scroll)/.test(s.overflowY + s.overflowX) && (p.scrollHeight > p.clientHeight + 2 || p.scrollWidth > p.clientWidth + 2)) return p; } return document.scrollingElement; };
  function ghostFor(s) {
    const g = document.createElement('div');
    if (s.list) { const r = s.el.getBoundingClientRect(); g.className = 'dkghost dkrow'; g.appendChild(s.el.cloneNode(true)); g.style.width = r.width + 'px'; s.offX = s.x0 - r.left; s.offY = s.y0 - r.top; }
    else { g.className = 'dkghost'; const th = s.el.dataset.dkThumb ? s.el.querySelector(s.el.dataset.dkThumb) : s.el.querySelector('img,video,.dgtxt');
      g.innerHTML = `<div class="dkgt"></div><div class="dkgm"><b></b><span class="dkhint"></span></div>${s.ids.length > 1 ? `<i class="dkcount">${s.ids.length}</i>` : ''}`;
      if (th) { const c = th.cloneNode(true); c.removeAttribute('id'); g.firstChild.appendChild(c); } else g.firstChild.textContent = s.el.dataset.dkIcon || '▦';
      g.querySelector('b').textContent = s.label; s.offX = 26; s.offY = 30; }
    document.body.appendChild(g); return g;
  }
  function start() {
    const s = S; s.started = true; clearTimeout(s.timer); s.el.classList.remove('dkpress');
    document.body.classList.add('dking'); getSelection && getSelection().removeAllRanges();
    s.g = ghostFor(s); s.tilt = 0; s.lx = s.x;
    if (s.list) { s.items = [...s.list.querySelectorAll(s.opt.items)].filter(e => e.parentElement === s.el.parentElement); s.from = s.items.indexOf(s.el); s.el.classList.add('dkhole'); }
    else { s.oks = new Set(); rules.filter(r => r.kinds.includes(s.kind)).forEach(r => document.querySelectorAll(`[data-dt="${r.type}"]`).forEach(t => { if (ruleFor(s, t)) { s.oks.add(t); t.classList.add('dkok'); } }));
      s.g.querySelector('.dkhint').textContent = s.oks.size ? s.hint : 'Nothing here takes this'; }
    requestAnimationFrame(() => s.g && s.g.classList.add('up')); buzz(8);
    const loop = () => { if (S !== s || !s.started) return; frame(s); s.raf = requestAnimationFrame(loop); }; loop();
  }
  function frame(s) {
    s.tilt += (Math.max(-9, Math.min(9, (s.x - s.lx) * .6)) - s.tilt) * .25; s.lx = s.x;
    s.g.style.transform = `translate3d(${s.x - s.offX}px,${s.y - s.offY}px,0) rotate(${s.tilt.toFixed(2)}deg)`;
    const hit = document.elementFromPoint(s.x, s.y);
    // Near an edge: the page (or the box) scrolls.
    const sc = scroller(hit || document.body), b = sc === document.scrollingElement ? { top: 0, left: 0, bottom: innerHeight, right: innerWidth } : sc.getBoundingClientRect(), E = 56;
    const vy = s.y < b.top + E ? -(b.top + E - s.y) : s.y > b.bottom - E ? s.y - (b.bottom - E) : 0;
    if (vy) sc.scrollTop += Math.max(-22, Math.min(22, vy / 2.5));
    if (s.list) {
      const it = hit && hit.closest(s.opt.items);
      if (!it || it === s.el || !s.items.includes(it)) return;
      const r = it.getBoundingClientRect(), after = s.opt.axis === 'x' ? (s.x > r.left + r.width / 2) !== rtl() : s.y > r.top + r.height / 2;
      const ref = after ? it.nextSibling : it; if (ref === s.el) return;
      if ((after && it.nextElementSibling === s.el) || (!after && it.previousElementSibling === s.el)) return;
      FLIP(s.items, () => s.el.parentElement.insertBefore(s.el, ref)); return;
    }
    let t = hit && hit.closest('[data-dt]'); while (t && !s.oks.has(t)) t = t.parentElement && t.parentElement.closest('[data-dt]');
    if (t !== s.over) { if (s.over) s.over.classList.remove('dkover'); s.over = t; s.rule = t ? ruleFor(s, t) : null; if (t) { t.classList.add('dkover'); buzz(4); } s.g.classList.toggle('ok', !!t); }
    const ht = t ? (s.rule.label ? s.rule.label(s, t) : 'Drop here') : s.oks.size ? s.hint : 'Nothing here takes this', he = s.g.querySelector('.dkhint'); if (he.textContent !== ht) he.textContent = ht;
    // A list to drop into: a line shows where it goes.
    s.index = null;
    if (t && s.rule.insert) { const its = [...t.querySelectorAll(s.rule.insert)]; let i = its.findIndex(e => { const r = e.getBoundingClientRect(); return s.y < r.top + r.height / 2; }); if (i < 0) i = its.length; s.index = i;
      const ln = s.line || (s.line = Object.assign(document.createElement('div'), { className: 'dkline' })); if (!ln.parentElement) document.body.appendChild(ln);
      const tr = t.getBoundingClientRect(), ref = its[i] || its[its.length - 1], rr = ref ? ref.getBoundingClientRect() : tr;
      Object.assign(ln.style, { left: tr.left + 8 + 'px', width: tr.width - 16 + 'px', top: (its[i] ? rr.top - 3 : ref ? rr.bottom + 1 : tr.top + 8) + 'px' }); }
    else if (s.line) s.line.remove();
  }
  function fly(s, to, ok) {
    const g = s.g; if (!g) return; const r = g.getBoundingClientRect();
    const tx = to ? to.left + to.width / 2 - r.width / 2 : 0, ty = to ? to.top + to.height / 2 - r.height / 2 : 0;
    g.classList.add('dkbye'); g.style.transition = 'transform .26s cubic-bezier(.3,.8,.3,1), opacity .26s';
    g.style.transform = to ? `translate3d(${s.list ? to.left : tx}px,${s.list ? to.top : ty}px,0) scale(${s.list || !ok ? 1 : .35})` : g.style.transform; g.style.opacity = s.list ? '1' : '0';
    setTimeout(() => g.remove(), 270);
  }
  function end(drop) {
    const s = S; S = null; if (!s) return; clearTimeout(s.timer); s.el.classList.remove('dkpress'); cancelAnimationFrame(s.raf);
    if (!s.started) return;
    supUntil = Date.now() + 400; document.body.classList.remove('dking'); if (s.line) s.line.remove();
    (s.oks || []).forEach(t => t.classList.remove('dkok', 'dkover'));
    if (s.list) { const to = [...s.list.querySelectorAll(s.opt.items)].filter(e => e.parentElement === s.el.parentElement).indexOf(s.el);
      if (!drop && to !== s.from) FLIP(s.items, () => s.el.parentElement.insertBefore(s.el, s.items[s.from + (s.from > to ? 1 : 0)] || null));
      fly(s, s.el.getBoundingClientRect(), true); setTimeout(() => { s.el.classList.remove('dkhole'); if (drop && to !== s.from) { buzz(12); s.opt.move(s.from, to); } }, 240); return; }
    if (drop && s.over && s.rule) { const t = s.over, r = s.rule; fly(s, t.getBoundingClientRect(), true); t.classList.add('dkland'); setTimeout(() => t.classList.remove('dkland'), 700); buzz(14);
      Promise.resolve().then(() => r.drop(s, t, { x: s.x, y: s.y, index: s.index })).catch(fail); }
    else fly(s, s.el.isConnected ? s.el.getBoundingClientRect() : null, false);
  }
  document.addEventListener('pointerdown', e => {
    if (S || e.button > 0 || !e.isPrimary || !e.target.closest) return;
    const tg = e.target; let el = null, list = null, opt = null;
    for (const [l, o] of lists) { if (!l.isConnected) { lists.delete(l); continue; } const it = tg.closest(o.items); if (it && l.contains(it)) { el = it; list = l; opt = o; break; } }
    if (!el) el = tg.closest('[data-dk]'); if (!el || el.closest('[data-nodk]')) return;
    const grip = !!tg.closest('.dkgrip,' + ((opt && opt.handle) || '.dkgrip'));
    if (!grip && tg.closest('input,select,textarea,button,a,label,[contenteditable],.dgzr,.dgcrs')) return;
    if (opt && opt.handle && !grip && e.pointerType === 'touch') return;
    const ids = (el.dataset.dkIds || '').split(',').filter(Boolean);
    S = { el, list, opt, kind: list ? 'sort' : el.dataset.dk, id: el.dataset.dkId || '', label: el.dataset.dkLabel || el.textContent.trim().slice(0, 60), hint: el.dataset.dkHint || 'Drop it on a glowing place',
      ids: ids.length ? ids : [el.dataset.dkId || ''], x0: e.clientX, y0: e.clientY, x: e.clientX, y: e.clientY, pid: e.pointerId, touch: e.pointerType === 'touch', grip, started: false };
    if (S.touch && !grip) { el.classList.add('dkpress'); S.timer = setTimeout(() => { if (S && !S.started) start(); }, 300); }
  }, true);
  document.addEventListener('pointermove', e => {
    const s = S; if (!s || e.pointerId !== s.pid) return; s.x = e.clientX; s.y = e.clientY;
    if (!s.started) { const d = Math.hypot(s.x - s.x0, s.y - s.y0); if (s.touch && !s.grip) { if (d > 10) end(false); return; } if (d < 6) return; start(); }
    e.preventDefault();
  }, { passive: false });
  document.addEventListener('touchmove', e => { if (S && (S.started || S.grip)) e.preventDefault(); }, { passive: false });
  document.addEventListener('pointerup', e => { if (S && e.pointerId === S.pid) end(true); }, true);
  document.addEventListener('pointercancel', e => { if (S && e.pointerId === S.pid) end(false); }, true);
  document.addEventListener('contextmenu', e => { if (S) e.preventDefault(); }, true);
  document.addEventListener('click', e => { if (Date.now() < supUntil) { e.preventDefault(); e.stopPropagation(); supUntil = 0; } }, true);
  document.addEventListener('keydown', e => { if (e.key === 'Escape' && S && S.started) { e.preventDefault(); e.stopImmediatePropagation(); end(false); } }, true);
  document.addEventListener('dragstart', e => { if (S) e.preventDefault(); }, true);
  // A small menu at the drop: what to do with it, or Cancel. items: [{icon, label, sub, danger, run}]
  function menu(x, y, title, sub, items) {
    document.querySelectorAll('.dkmenu').forEach(m => m.remove());
    const m = document.createElement('div'); m.className = 'dkmenu'; m.setAttribute('role', 'menu');
    m.innerHTML = `<div class="dkmh"><b>${esc(title)}</b>${sub ? `<span class="muted small">${esc(sub)}</span>` : ''}</div>${items.map((it, i) => `<button type="button" role="menuitem" class="dkmi${it.danger ? ' bad' : ''}" data-i="${i}"><span class="dkmic">${it.icon || ''}</span><span><b>${esc(it.label)}</b>${it.sub ? `<small>${esc(it.sub)}</small>` : ''}</span></button>`).join('')}<button type="button" class="dkmi dkmx" data-i="-1"><span class="dkmic">✕</span><span><b>Cancel</b></span></button>`;
    document.body.appendChild(m); const r = { width: m.offsetWidth, height: m.offsetHeight };   // (the opening animation scales it)
    m.style.left = Math.max(8, Math.min(innerWidth - r.width - 8, x - r.width / 2)) + 'px'; m.style.top = Math.max(8, Math.min(innerHeight - r.height - 8, y + 14)) + 'px';
    const off = () => { m.classList.add('bye'); setTimeout(() => m.remove(), 160); document.removeEventListener('pointerdown', out, true); document.removeEventListener('keydown', key, true); };
    const out = ev => { if (!m.contains(ev.target)) off(); }, key = ev => { if (ev.key === 'Escape') { ev.preventDefault(); ev.stopImmediatePropagation(); off(); } };
    setTimeout(() => { document.addEventListener('pointerdown', out, true); document.addEventListener('keydown', key, true); }, 0);
    m.onclick = ev => { const b = ev.target.closest('[data-i]'); if (!b) return; off(); const it = items[+b.dataset.i]; if (it) Promise.resolve().then(it.run).catch(fail); };
    m.querySelector('.dkmi').focus();
  }
  return { rule, sortable, menu, get active() { return !!(S && S.started); } };
})();

const fmtTime = iso => { const d = new Date(iso), n = new Date(); return (d.toDateString() === n.toDateString() ? 'Today' : d.toLocaleDateString(undefined, { day: 'numeric', month: 'short' })) + ' ' + d.toLocaleTimeString(); };

// ---------- sign-in ----------
let loginTicket = null;
function loginStep(code) {
  $('#lcodeRow').hidden = !code; $('#lpRow').hidden = !!code; $('#lu').readOnly = !!code; $('#lp').required = !code;
  if (code) setTimeout(() => $('#lcode').focus(), 50);
}
function showLogin() {
  loginTicket = null; loginStep(false); $('#lcode').value = '';
  $('#app').hidden = true; $('#login').hidden = false; $('#loginHost').textContent = location.host;
  if (ws) { try { ws.close(); } catch (e) { } ws = null; }
  ssoLoginButton();
  setTimeout(() => $('#lu').focus(), 50);
}
// 18 Dec 2026 (R3): "Sign in with Microsoft / Google / your company account". With "single sign-on only", the user
// name and password are hidden (local administrators can still sign in from the address ending #local).
async function ssoLoginButton() {
  const m = /^#sso=(.*)$/.exec(location.hash); if (m) { $('#lerr').textContent = decodeURIComponent(m[1]); history.replaceState(null, '', location.pathname + location.search); }
  try {
    const r = await (await fetch('/api/login/sso', { credentials: 'same-origin' })).json();
    $('#ssoBox').hidden = !r.on; if (!r.on) return;
    const ic = r.preset === 'entra' ? '<svg viewBox="0 0 21 21" width="18" height="18" aria-hidden="true"><rect x="1" y="1" width="9" height="9" fill="#f25022"/><rect x="11" y="1" width="9" height="9" fill="#7fba00"/><rect x="1" y="11" width="9" height="9" fill="#00a4ef"/><rect x="11" y="11" width="9" height="9" fill="#ffb900"/></svg>'
      : r.preset === 'google' ? '<svg viewBox="0 0 48 48" width="18" height="18" aria-hidden="true"><path fill="#4285F4" d="M45 24.5c0-1.6-.1-3.1-.4-4.5H24v8.5h11.8c-.5 2.7-2.1 5-4.4 6.6v5.5h7.1c4.2-3.9 6.5-9.6 6.5-16.1z"/><path fill="#34A853" d="M24 46c5.9 0 10.9-2 14.5-5.4l-7.1-5.5c-2 1.3-4.5 2.1-7.4 2.1-5.7 0-10.5-3.8-12.2-9H4.5v5.7C8.1 41.1 15.5 46 24 46z"/><path fill="#FBBC05" d="M11.8 28.2c-.4-1.3-.7-2.7-.7-4.2s.3-2.9.7-4.2v-5.7H4.5C3 17.1 2 20.4 2 24s1 6.9 2.5 9.9l7.3-5.7z"/><path fill="#EA4335" d="M24 10.8c3.2 0 6.1 1.1 8.4 3.3l6.3-6.3C34.9 4.2 29.9 2 24 2 15.5 2 8.1 6.9 4.5 14.1l7.3 5.7c1.7-5.2 6.5-9 12.2-9z"/></svg>' : '🔑';
    $('#ssoBtn').innerHTML = ic + '<span>' + esc(r.button) + '</span>';
    const only = r.only && location.hash !== '#local';
    for (const id of ['lu', 'lp']) { $('#' + id).closest('label').hidden = only; $('#' + id).required = !only; }
    $('#lbtn').hidden = only; $('#ssoOr').hidden = only; $('#forgotLink').hidden = only;
  } catch (e) { }
}
$('#loginForm').onsubmit = async e => {
  e.preventDefault(); $('#lerr').textContent = '';
  try {
    let r;
    if (loginTicket) {
      const res = await fetch('/api/login/code', { method: 'POST', credentials: 'same-origin', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ ticket: loginTicket, code: $('#lcode').value }) });
      r = await res.json();
      if (!res.ok) { $('#lcode').value = ''; if (!r.needCode) showLogin(); throw new Error(r.error || 'Sign in again.'); }
    } else {
      r = await api('POST', '/api/login', { username: $('#lu').value.trim(), password: $('#lp').value });
      $('#lp').value = '';
      if (r.needCode) { loginTicket = r.ticket; loginStep(true); return; }
    }
    loginTicket = null; loginStep(false); $('#lcode').value = '';
    await start();
    if (r.mustChange && !D.me.setup2fa) changePassword(true);
  } catch (err) { $('#lerr').textContent = err.message; }
};
// 16 Dec 2026: "Forgot password?" sends a reset link to the account's email; the link opens the page with ?reset=…
$('#forgotLink').onclick = e => {
  e.preventDefault();
  modal('Forgot your password?', `<p class="muted" style="margin:0">Type your user name or email address. If the account has an email address, a link to choose a new password is sent there (valid 30 minutes).</p>
    <label class="f"><span>User name or email</span><input type="text" id="fgW" value="${esc($('#lu').value.trim())}" autocomplete="username"></label>
    <p class="muted" style="margin:0;font-size:12.5px">No email on the account? An administrator can set a new password on the Users page${location.host.includes('.signpro.') ? ', and Hipersign support can set a new admin password' : ''}.</p>`,
    async () => { const r = await api('POST', '/api/login/forgot', { who: $('#fgW').value.trim() }); toast(r.message, 'info'); }, 'Send the link');
  setTimeout(() => $('#fgW') && $('#fgW').focus(), 50);
};
(function resetFromLink() {
  const t = new URLSearchParams(location.search).get('reset'); if (!t) return;
  history.replaceState(null, '', location.pathname + location.hash);
  setTimeout(() => {
    modal('Choose a new password', `<label class="f"><span>New password (8 or more characters)</span><input type="password" id="rsP" autocomplete="new-password"></label>
      <label class="f"><span>Type it again</span><input type="password" id="rsP2" autocomplete="new-password"></label>`,
      async () => {
        if ($('#rsP').value !== $('#rsP2').value) throw new Error('The two passwords are not the same.');
        const r = await api('POST', '/api/login/reset', { token: t, password: $('#rsP').value });
        toast('Password changed. Sign in with the new password.'); if (r.username) $('#lu').value = r.username; setTimeout(() => $('#lp').focus(), 50);
      }, 'Save the new password');
    setTimeout(() => $('#rsP') && $('#rsP').focus(), 50);
  }, 300);
})();
// Two-step sign-in: scan the code with Google or Microsoft Authenticator (or any TOTP app), then type its first code.
async function twoStepSetup(forced) {
  let k; try { k = await api('POST', '/api/me/2fa/start'); } catch (e) { return fail(e); }
  let qr = '';
  try { const q = qrcode(0, 'M'); q.addData(k.uri); q.make(); qr = q.createSvgTag({ cellSize: 4, margin: 2, scalable: true }); } catch (e) { }
  modal('Set up two-step sign-in', `${forced ? '<p class="muted" style="margin:0">Your administrator asks everyone to use a code from a phone app as well as the password.</p>' : ''}
    <p style="margin:0">1. Open Google Authenticator, Microsoft Authenticator or a similar app and add an account by scanning this code.</p>
    <div class="qr2fa">${qr}</div>
    <p class="muted" style="margin:0;font-size:12.5px">Cannot scan? Type this key into the app: <code class="k">${esc(k.secret.replace(/(.{4})/g, '$1 ').trim())}</code></p>
    <label class="f"><span>2. Type the 6-digit code the app shows</span><input type="text" id="tfC" inputmode="numeric" autocomplete="one-time-code" maxlength="8"></label>`,
    async () => { await api('POST', '/api/me/2fa/confirm', { code: $('#tfC').value }); toast('Two-step sign-in is on'); if (forced) await start(); else await reload(); }, 'Switch on');
  setTimeout(() => $('#tfC') && $('#tfC').focus(), 50);
  if (forced) $('#mcancel').onclick = async () => { $('#modalRoot').innerHTML = ''; try { await api('POST', '/api/logout'); } catch (e) { } showLogin(); };
}
function twoStepOff() {
  modal('Switch off two-step sign-in', `<label class="f"><span>Type a code from your authenticator app to confirm</span><input type="text" id="tfC" inputmode="numeric" autocomplete="one-time-code" maxlength="8"></label>`,
    async () => { await api('POST', '/api/me/2fa/off', { code: $('#tfC').value }); toast('Two-step sign-in is off'); await reload(); }, 'Switch off');
}
function changePassword(first) {
  modal(first ? 'Choose a new password' : 'Change password', `${first ? '<p style="margin:0" class="muted">You are using the default password, or it is time for a new one. Set your own before going on.</p>' : ''}
    <label class="f"><span>Current password</span><input type="password" id="pc" autocomplete="current-password"></label>
    <label class="f"><span>New password: ${esc(pwRuleText())}</span><input type="password" id="pn" autocomplete="new-password"></label>`,
    async () => { await api('POST', '/api/me/password', { current: $('#pc').value, next: $('#pn').value }); toast('Password changed'); await reload(); });
}

// ---------- boot and live updates ----------
// 1.1 password rules, as set on the Users and access page.
function pwRuleText() {
  const r = D?.me?.pwRules || { min: 8 };
  return `${r.min} or more characters${r.mix ? ', capital and small letters and a number' : ''}${r.symbol ? ', a symbol' : ''}`;
}
// 1.1 idle sign-out: the page notices the mouse and keyboard; while someone is using it, the server is told now and then.
const IDLE = { last: Date.now(), ping: 0 };
['pointerdown', 'pointermove', 'keydown', 'wheel', 'touchstart'].forEach(ev => addEventListener(ev, () => { IDLE.last = Date.now(); }, { passive: true, capture: true }));
setInterval(async () => {
  if (!D?.me || $('#app').hidden) return;
  const mins = D.me.idleMinutes || 0, now = Date.now();
  if (mins > 0 && now - IDLE.last > mins * 60000) {
    try { await api('POST', '/api/logout'); } catch (e) { }
    showLogin(); $('#lerr').textContent = `Signed out after ${mins} minute${mins === 1 ? '' : 's'} without use.`; return;
  }
  if (mins > 0 && now - IDLE.last < 60000 && now - IDLE.ping > 60000) { IDLE.ping = now; api('POST', '/api/me/ping').catch(() => { }); }
}, 15000);
async function start() {
  IDLE.last = Date.now();
  D = prep(await api('GET', '/api/state'));
  if (D.me.setup2fa) { $('#app').hidden = true; $('#login').hidden = false; return twoStepSetup(true); }
  $('#login').hidden = true; $('#app').hidden = false;
  if (!U.active || !lay(U.active)) U.active = D.onWall;
  if (U.live) U.active = D.onWall;
  connectWs();
  go(location.hash.slice(1) || (soleRole() || (PRODUCTS.find(x => x.id === curProduct()).nav[0])));
}
async function reload(what) {
  // 4 Dec 2026: never swap the data under a window being moved or resized (the drag kept changing the old copy, so
  // the first resize was lost); it reloads when the mouse is let go.
  if (drag) { U.reloadLater = what || 'all'; return; }
  const seq0 = EDSEQ.n, keepId = U.active;
  const keep0 = !U.live && U.pending ? JSON.stringify(cur().wins) : null;
  const st = await api('GET', '/api/state');
  if (drag) { U.reloadLater = what || 'all'; return; }
  // 1.1: an edit made while this was loading (or still being saved) is newer than what came back; keep it.
  const keep = keep0 || (U.live && (EDSEQ.n !== seq0 || EDSEQ.saving) && lay(keepId) ? JSON.stringify(lay(keepId).wins) : null);
  D = prep(st);
  if (D.me.setup2fa) return start();
  if (keep && lay(keepId)) lay(keepId).wins = JSON.parse(keep);
  if (!lay(U.active)) U.active = D.onWall;
  if (U.live) U.active = D.onWall;
  renderTop();
  if (drag) return;
  if (U.page === 'wall') { if (what === 'sourcestate') { renderSrcList(); renderPv(); } else { refreshWall(); if (what === 'sources') { renderSrcList(); renderPv(); renderProps(); } } }
  else if (U.page === 'room' && U.sgDirty) return;
  // 10 Dec 2026 (note 11): the Meeting room page is rebuilt only when the whole state changes; room reports (sharing,
  // calendar, people count, AI) redraw just the live card, and only when it shows something new.
  else if (U.page === 'room' && what !== 'all' && what !== 'sources') { refreshRoomLive(); return; }
  // 1.1: do not rebuild a page under someone choosing in a list or typing (the list would close); it catches up later.
  else if (document.activeElement?.closest('#view') && document.activeElement.matches('select,textarea,input:not([type=checkbox]):not([type=radio]):not([type=file])')) { U.redrawLater = true; return; }   // 1.0: don't lose an idle-screen playlist being edited
  // 4 Dec 2026: the System page is not rebuilt for every change message (it flickered every few seconds); its cards
  // update themselves in place when what they show changed.
  else if (U.page === 'system') { if (what === 'all' || what === 'users') render(); else if (what === 'settings') { loadCentral(); loadUpdates(); } }
  // 12 Dec 2026: pages with their own live data refresh it in place (they blinked when rebuilt on every change); the
  // event log and source states change all the time and rebuild only the pages that show them.
  else if (U.page === 'wallai') { if (what !== 'logs' && what !== 'sourcestate') aiwLoad(); }
  else if (U.page === 'signage') { if (what === 'sources' || what === 'all') dgSoon(); }
  else if (U.page === 'features' || U.page === 'recordings' || U.page === 'sites' || U.page === 'booking') { if (what === 'all') render(); }
  else if (what === 'logs' ? U.page !== 'logs' : what === 'sourcestate' && !['sources', 'layouts'].includes(U.page)) { }
  else if (!(U.page === 'api' || (U.page === 'logs' && what !== 'logs'))) render();
}
let wsPend = null;
function connectWs() {
  if (ws) return;
  ws = new WebSocket((location.protocol === 'https:' ? 'wss://' : 'ws://') + location.host + '/ws');
  let t = null;
  ws.onmessage = ev => {
    let m; try { m = JSON.parse(ev.data); } catch (e) { return; }
    if (m.type === 'engine') { if (m.connected && !D.engine.connected && D.engine.stopped) reload('engine').catch(() => { }); D.engine.connected = m.connected; D.engine.status = m.status; renderTop(); if (U.page === 'displays' || U.page === 'system') renderEngineBits(); if (U.page === 'audio') { if (!document.activeElement?.closest('#view')) renderAudio($('#view')); else updateMeters(); } return; }
    if (m.type === 'changed' && m.what === 'fleet') { if (U.page === 'sites') sitesSoon(); return; }
    if (m.type === 'changed' && (m.what === 'spaces' || m.what === 'panels') && U.page === 'booking') { rbSoon(); return; }
    if (m.type === 'changed' && m.what === 'signage') { if (U.page === 'signage') dgSoon(); return; }
    if (m.type === 'changed' && m.what === 'led') { if (U.page === 'led') ledSoon(); return; }
    // 1.5: display nodes report often: only the Display nodes list refreshes, never the whole page.
    if (m.type === 'changed' && (m.what === 'nodes' || m.what === 'nodeview')) { if ($('#nodeBox')) loadNodes(); return; }
    // 12 Dec 2026: changes that arrive together are merged; before, a "logs" message right after "sources" replaced it,
    // so an upload never showed in the media library until the page was reloaded.
    if (m.type === 'changed') { clearTimeout(t); const minor = x => x === 'logs' || x === 'sourcestate'; let w = m.what;
      if (wsPend && wsPend !== w) w = minor(w) ? (minor(wsPend) ? (U.page === 'logs' ? 'logs' : 'sourcestate') : wsPend) : minor(wsPend) ? w : 'all';
      wsPend = w; t = setTimeout(() => { wsPend = null; reload(w).catch(() => { }); }, minor(w) ? 600 : 120); }
  };
  ws.onclose = () => { ws = null; if (!$('#app').hidden) setTimeout(connectWs, 2000); };
}

// ---------- shell ----------
function renderTop() {
  $('#ver').textContent = 'v' + D.server.version; renderSwitch();
  const ws = D.walls || [];
  if (ws.length > 1) {
    // The top bar redraws on every engine status (about once a second): rebuild the wall list only when the walls
    // change, otherwise an open drop-down would close before the user can pick a wall.
    const sig = ws.map(w => w.id + '\u0001' + w.name + (w.network ? '\u0003' : '')).join('\u0002'), sel = $('#wallSel');
    if (!sel || sel.dataset.sig !== sig) {
      $('#machine').innerHTML = `<select id="wallSel" aria-label="Wall" class="wallsel" data-sig="${esc(sig)}">${ws.map(w => `<option value="${esc(w.id)}"${w.id === U.wallId ? ' selected' : ''}>${esc(w.name)}${w.network ? ' (network displays)' : ''}</option>`).join('')}</select>`;
      $('#wallSel').onchange = e => setWall(e.target.value);
    } else if (document.activeElement !== sel && sel.value !== U.wallId) sel.value = U.wallId;
  } else $('#machine').textContent = D.server.machine;
  $('#whoName').textContent = D.me.name; $('#whoRole').textContent = D.me.role === D.me.name ? '' : D.me.role; $('#whoAv').textContent = String(D.me.name || '?').split(/\s+/).map(x => x[0]).join('').slice(0, 2).toUpperCase();
  const e = D.engine, st = e.status || {}, hd = D.sources.filter(s => s.type === 'hdmi'), ok = hd.filter(s => s.state === 'playing').length;
  mtBanner();
  { const g = $('#gsBtn'), lab = `Search ${gsProdName()}`; if (g && g.dataset.l !== lab) { g.dataset.l = lab; g.innerHTML = `${ic('search')}<span>${esc(lab)}</span><kbd>Ctrl K</kbd>`; g.title = lab + ' (Ctrl+K or /)'; } }
  $('#stats').innerHTML = soleRole() ? `<span class="stat"><i></i>${bookingRole() ? 'RoomBook server' : cloudMode() ? 'Sign Pro Cloud' : 'Sign Pro server'}</span>` : e.stopped ? `<span class="stat bad"><i></i>Engine stopped for maintenance</span>` : e.connected
    ? `<span class="stat"><i></i>Engine ${esc(st.fps ?? '–')} fps</span><span class="stat ${hd.length && ok < hd.length ? 'warn' : ''}"><i></i>Inputs ${ok}/${hd.length}</span><span class="stat ${st.video === false ? 'warn' : ''}"><i></i>${st.video === false ? 'Video runtime missing' : esc(st.mode === 'span' ? 'Wall output' : 'Preview window')}</span>`
    : `<span class="stat bad"><i></i>Engine offline</span>`;
  if ((D.missingOutputs || []).length) $('#stats').insertAdjacentHTML('afterbegin', `<a class="stat bad" href="#displays" title="${esc(D.missingOutputs.join(', '))}"><i></i>Display disconnected</a>`);
  const ownNow = Object.fromEntries((D.owners || []).map(o => [o.wall, o]));
  if (U.ownSeen) for (const [w, o] of Object.entries(ownNow)) {
    const was = U.ownSeen[w], wn = (D.walls || []).find(x => x.id === w)?.name || 'the wall';
    if (o.mine && (!was || !was.mine) && was) toast(`${was.name} handed ${wn} over to you${o.note ? ': ' + o.note : ''}`);
    if (!o.mine && was?.mine) toast(`${o.name} took over ${wn}${o.note ? ': ' + o.note : ''}`, 'bad');
  }
  U.ownSeen = ownNow;
  const myMsg = (D.messages || []).find(m => (m.wall || 'main') === (U.wallId || 'main'));
  if (myMsg) $('#stats').insertAdjacentHTML('afterbegin', `<button class="stat ${myMsg.style === 'emergency' ? 'bad' : 'warn'}" data-act="wallmsg" title="${esc(myMsg.text)}"><i></i>Message on the wall</button>`);
  if (D.me?.kind === 'central') $('#stats').insertAdjacentHTML('afterbegin', `<span class="stat" title="You are using this controller's console through the central console."><i style="background:#3e63dd"></i>Via central console</span>`);
  if (D.recovery) $('#stats').insertAdjacentHTML('afterbegin', `<a class="stat bad" href="#system" title="The control server started in recovery mode after crashing: the wall is off. Open System to go back a version or restart normally."><i></i>RECOVERY MODE</a>`);
  if (D.recordingNow) $('#stats').insertAdjacentHTML('afterbegin', `<a class="stat bad recstat" href="#recordings" title="Recordings running now"><i></i>REC${D.recordingNow > 1 ? ' ' + D.recordingNow : ''}</a>`);
  if (D.maintenance) $('#stats').insertAdjacentHTML('afterbegin', `<a class="stat warn" href="#layouts" title="Health alerts are not sent and signal alarms do not start"><i></i>${esc(D.maintenance)}</a>`);
  if ((D.alarms || []).length) {
    const a = D.alarms[0], n = D.alarms.length;
    $('#stats').insertAdjacentHTML('afterbegin', `<a class="stat bad alarmstat${D.alarms.some(x => !x.acked) ? ' blink' : ''}" href="#alarms" title="${esc(a.reason)}"><i></i>Alarm: ${esc(a.name)}${n > 1 ? ` +${n - 1}` : ''}</a>`);
  }
  const lc = D.licence;
  if (lc && lc.state !== 'licensed' && (lc.state !== 'trial' || lc.daysLeft <= 7))
    $('#stats').innerHTML += `<span class="stat ${lc.state === 'trial' ? 'warn' : 'bad'}" title="${esc(lc.message)}"><i></i>${lc.state === 'trial' ? `Trial: ${lc.daysLeft} days left` : 'Not licensed'}</span>`;
  const si = D.addons?.shareInfo;   // 12 Dec 2026: wireless share resting on the Meet Pro trial
  if (si && ((si.from === 'rooms-trial' && si.daysLeft <= 7) || si.from === 'trial-ended'))
    $('#stats').innerHTML += `<a class="stat ${si.from === 'trial-ended' ? 'bad' : 'warn'}" href="#system" title="${esc(si.note)}"><i></i>${si.from === 'trial-ended' ? 'Wireless share stopped: trial ended' : `Wireless share: trial ends in ${si.daysLeft} day${si.daysLeft === 1 ? '' : 's'}`}</a>`;
}
// 12 Dec 2026: wireless share says where it comes from, so a Meet Pro trial is never taken for part of Wall Pro.
function shareRow(si, on) {
  si = si || { on, from: on ? 'addon' : '' };
  const pill = si.from === 'addon' ? ['ok', 'On · add-on'] : si.from === 'rooms' ? ['ok', 'On · with Meet Pro'] : si.from === 'rooms-trial' ? ['warn', `Trial · ${si.daysLeft} day${si.daysLeft === 1 ? '' : 's'} left`]
    : si.from === 'test' ? ['ok', 'On'] : si.from === 'trial-ended' ? ['bad', '🔒 Trial ended'] : ['off', '🔒 Add-on'];
  return `<div class="lprod"><b>Wireless share</b><span class="pill ${pill[0]}">${pill[1]}</span>${['rooms-trial', 'trial-ended'].includes(si.from) ? `<div class="muted small" style="grid-column:1/-1">${esc(si.note)}</div>` : ''}</div>`;
}
// 1.4: Standard licence: the Plus features say so where they are used.
const proOff = () => D.licence && D.licence.pro === false;
const proNote = what => proOff() ? `<div class="pronote">🔒 <b>${what}</b> ${what.endsWith('s') && !what.endsWith('ss') ? 'are' : 'is'} in the <b>Pro</b> tier of Wall Pro. This controller has a Standard licence: ask Hipersign to upgrade it to Plus (System → Licence).</div>` : '';
// 14 Dec 2026: menus in each person's order, with pages they do not use hidden (their own menu, else the one the
// administrator set for their role, else the usual one). Hidden pages still open from the search and "N hidden".
const menuPref = () => (D && D.me && (D.me.menu || D.me.roleMenu)) || null;
function menuArrange(ids, pref, pre = '') {
  const o = (pref && pref.order) || [], h = new Set((pref && pref.hidden) || []);
  const at = id => { const i = o.indexOf(pre + id); return i < 0 ? 1e6 + ids.indexOf(id) : i; };
  const all = ids.slice().sort((a, b) => at(a) - at(b));
  return { all, shown: all.filter(id => id === 'system' || !h.has(pre + id)), hidden: all.filter(id => id !== 'system' && h.has(pre + id)) };
}
function renderNav() {
  const pr = curProduct(), P = PRODUCTS.find(x => x.id === pr), here = U.nav || U.page, mp = menuPref();
  const item = (id, hid) => { const n = NAV.find(x => x[0] === id); if (!n || !navOk(n)) return ''; const on = here === id; if (hid && !on && !U.navAll) return ''; return `<a href="#${id}" title="${n[1]}" class="${on ? 'on' : ''}${hid ? ' hid' : ''}${prodLocked(prodOf(id) || '') && !SHARED.includes(id) ? ' lk' : ''}" ${on ? 'aria-current="page"' : ''}>${ic(n[3] || id)}<span>${n[1]}</span></a>`; };
  const AP = menuArrange(P.nav, mp), AS = menuArrange(SHARED, mp), hs = new Set([...AP.hidden, ...AS.hidden]);
  const hidN = [...hs].filter(id => { const n = NAV.find(x => x[0] === id); return n && navOk(n); }).length;
  const shared = AS.all.map(id => item(id, hs.has(id))).join('');
  $('#nav').innerHTML = `<div class="navh">${esc(P.name)}${(() => { const ps = (D.products || []).find(x => x.id === pr) || {}; return ps.state === 'trial' && ps.daysLeft != null ? ` <span class="navtrial">Trial: ${ps.daysLeft} days</span>` : ['expired', 'trial-ended', 'unlicensed'].includes(ps.state) ? ' <span class="navtrial bad">Unlicensed</span>' : ''; })()}</div>` + AP.all.map(id => item(id, hs.has(id))).join('') +
    (shared ? `<div class="navh sec">Settings</div>${shared}` : '') +
    `<div class="navcust">${hidN ? `<button type="button" data-act="navall">${U.navAll ? 'Hide the hidden pages' : hidN + ' hidden'}</button> · ` : ''}<button type="button" data-act="menucust">Customise menu</button></div>` +
    (pr === 'videowall' && D.wall ? `<div class="foot">${esc(D.wall.name)} · ${D.wall.cols}×${D.wall.rows} displays</div>` : `<div class="foot">Hipersign ${esc(P.name)}</div>`);
  renderSwitch();
}
// The product switcher in the top bar.
function renderSwitch() {
  const el = $('#prodSw'); if (!el) return;
  const pr = curProduct(), P = PRODUCTS.find(x => x.id === pr);
  // 10 Dec 2026 (note 3): the Hipersign mark (a partner's own logo when a white-label brand is in use).
  const B = window.I18N?.brand, mark = B?.logo || '/brand/hipersign-mark-192.png';
  const html = `<button class="prodbtn" data-act="prodmenu" aria-haspopup="true" title="Switch product"><img class="hmark" src="${esc(mark)}" alt=""><span class="pn"><b>${esc(B?.company || B?.product || 'Hipersign')}</b> ${esc(P.name)}</span><span class="caret" aria-hidden="true">${ic('apps')}</span></button>`;
  if (el._html !== html) { el.innerHTML = html; el._html = html; }
}
function prodMenu() {
  const old = $('#prodPop'); if (old) { old.remove(); return; }
  const pr = curProduct(), own = PRODUCTS.filter(p => prodOn(p.id) && !soleRole() || soleRole() === p.id), more = PRODUCTS.filter(p => !own.includes(p));
  // 14 Dec 2026: in the person's order; hidden products stay out (the one in use always shows).
  const PA = menuArrange(own.map(p => p.id), menuPref(), 'p:'), mine = PA.all.filter(id => id === pr || !PA.hidden.includes(id)).map(id => own.find(p => p.id === id));
  const tile = p => `<button class="ptile${p.id === pr ? ' on' : ''}" data-prod="${p.id}">${ic(p.id === 'videowall' ? 'wall' : p.id === 'rooms' ? 'room' : p.id === 'booking' ? 'booking' : 'signage')}<span><b>${esc(p.name)}</b><small>${esc(p.long)}${prodState(p.id) === 'trial' ? ' · trial' : ''}</small></span></button>`;
  const pop = document.createElement('div'); pop.id = 'prodPop'; pop.className = 'prodpop panel';
  pop.innerHTML = `<div class="ph">Your Hipersign products</div>${mine.map(tile).join('')}${soleRole() ? '' : `<button type="button" class="pcust" data-act="menucust" data-tab="prods">Customise this list and the menu</button>`}
    ${more.length && !D.server?.hideMore ? `<div class="ph">More Hipersign products</div>${more.map(p => `<div class="ptile off">${ic(p.id === 'videowall' ? 'wall' : p.id === 'rooms' ? 'room' : p.id === 'booking' ? 'booking' : 'signage')}<span><b>${esc(p.name)}</b><small>${esc(p.long)}</small>
      ${prodState(p.id) === 'soon' ? '<em class="pill off">Coming soon</em>' : `<span class="row" style="margin-top:6px">${(D.products || []).find(x => x.id === p.id)?.state === 'trial-ended' ? '<em class="pill bad">Trial ended</em>' : `<button class="btn sm pri" data-trial="${p.id}">Try free for 90 days</button>`}<button class="btn sm" data-buy="${p.id}">Buy / enter key</button></span>`}</span></div>`).join('')}` : ''}`;
  document.body.append(pop);
  const r = $('#prodSw').getBoundingClientRect(); pop.style.left = Math.max(8, r.left) + 'px'; pop.style.top = (r.bottom + 6) + 'px';
  pop.onclick = e => {
    const t = e.target.closest('[data-prod]'); if (t) { pop.remove(); setProduct(t.dataset.prod); return; }
    if (e.target.closest('[data-act]')) { pop.remove(); return; }
    const tr = e.target.closest('[data-trial],[data-buy]'); if (tr) { pop.remove(); productOffer(tr.dataset.trial || tr.dataset.buy, !!tr.dataset.trial); }
  };
  setTimeout(() => document.addEventListener('click', function off(e) { if (!pop.contains(e.target) && !e.target.closest('#prodSw')) { pop.remove(); document.removeEventListener('click', off); } }), 0);
}
function setProduct(id) {
  U.product = id; try { localStorage.setItem('wp.product', id); } catch (e) { }
  const P = PRODUCTS.find(x => x.id === id);
  go(menuArrange(P.nav, menuPref()).shown.find(n => { const it = NAV.find(x => x[0] === n); return it && navOk(it); }) || SHARED[0]);
}
// Until licence key v2 (online 90-day trials per product), a product not on this server's licence is asked for from Hipersign.
function productOffer(id, trial) {
  if (trial && can(3)) { if (!LIC) loadLicence(); return startTrial(id); }
  const P = PRODUCTS.find(x => x.id === id), m = D.licence || {};
  modal(`${trial ? 'Try' : 'Buy'} Hipersign ${P.name}`, `<p style="margin:0">${esc(P.long)}.</p>
    <p style="margin:0">${trial ? 'A free 90-day trial of' : 'A licence for'} <b>Hipersign ${esc(P.name)}</b> is added to this server's licence key by Hipersign. Send them this server's Machine ID; the new key is entered under <b>System → Licence</b> (or comes by itself with online activation).</p>
    <p class="muted small" style="margin:0">Machine ID: <code class="k">${esc(m.machine || D.server?.machineId || 'see System → Licence')}</code></p>`, async () => { go('system'); }, 'Open System → Licence');
}
function go(p) {
  // 0.8: the installer's last page opens #hwcheck to run the hardware check straight away.
  if (p === 'hwcheck') { go('system'); setTimeout(() => ACT.hwcheck(), 300); return; }
  // A shared page (#wall, #sources…) opened while in a product that has it under its own name stays in that product.
  if (!p.includes(':')) { const cp = PRODUCTS.find(x => x.id === (U.product || curProduct())); const alias = cp?.nav.find(n => n.endsWith(':' + p)); if (alias && (cp.id !== 'videowall') && (!prodOn(prodOf(p) || '') || U.product === cp.id)) p = alias; }
  const item = NAV.find(n => n[0] === p), prod = prodOf(p);
  if (!item || !navOk(item) || (prod && !prodOn(prod) && !(soleRole() === prod))) {
    const P = PRODUCTS.find(x => x.id === curProduct());
    p = P.nav.find(n => { const it = NAV.find(x => x[0] === n); return it && navOk(it); }) || 'system';
  }
  const pr = prodOf(p); if (pr) { U.product = pr; try { localStorage.setItem('wp.product', pr); } catch (e) { } }
  const base = p.includes(':') ? p.split(':')[1] : p, page = base.split('/')[0];
  U.nav = p; U.roomSec = page === 'room' ? (base.split('/')[1] || 'overview') : null; U.bkSec = page === 'booking' ? (base.split('/')[1] || 'rooms') : null; U.dgSec = page === 'signage' ? (base.split('/')[1] || 'screens') : null;
  U.page = page; U.sel = null; U.sgDirty = false; $('#app').dataset.page = page;
  if (location.hash.slice(1) !== p) location.hash = p;
  renderTop(); renderNav(); render();
}
// 10 Dec 2026 (note 19): Sign Pro, the fourth product, is still to come; what is here today is pointed to.
// 10 Dec 2026: the Media library: pictures, videos and PDFs uploaded once and used everywhere (the video wall and
// meeting room as sources, the idle screen and the door panels' signage, and Sign Pro later).
// 18 Dec 2026 (R4, Private AI): a picture made by the image model on site, straight into the media library.
document.addEventListener('click', e => { if (e.target && e.target.id === 'mAi') aiPicture(() => reload()); });
async function aiPicture(done) {
  let st = {}; try { st = await api('GET', '/api/ds/ai/image'); } catch (e) { return fail(e); }
  const STY = [['photo', 'Photo'], ['food', 'Food photo'], ['flat', 'Flat illustration'], ['3d', '3D'], ['poster', 'Poster background'], ['festive', 'Festive background']];
  const ov = dgOverlay(`<div class="modal"><h2>✨ Make a picture with AI</h2>
    ${st.allowed ? '' : `<div class="note warn">${esc(st.message)}</div>`}
    <p class="muted small" style="margin:0">Made by the image model on your own network (V-Server graphics card or the Hipersign AI box): your words and pictures stay inside. It goes into the media library, folder "AI pictures". Words on the picture are best added in the slide designer.</p>
    <label class="f"><span>What the picture shows</span><textarea id="aiP" rows="3" maxlength="500" placeholder="A plate of Kerala chicken biryani on a banana leaf, steam rising"></textarea></label>
    <div class="g2"><label class="f"><span>Style</span><select id="aiS">${STY.map(([k, l]) => `<option value="${k}">${l}</option>`).join('')}</select></label><label class="f"><span>Shape</span><select id="aiH"><option value="landscape">Landscape (16:9)</option><option value="portrait">Portrait (9:16)</option><option value="square">Square</option></select></label></div>
    <div id="aiOut"></div><p class="err" id="aiE"></p>
    ${can(3) ? `<details${st.ready ? '' : ' open'}><summary class="small">Settings: the image model${st.ready ? ` (${esc(st.url)})` : ' (not set up)'}</summary><div class="g2" style="margin-top:6px"><label class="f"><span>Kind</span><select id="aiK"><option value="openai"${st.kind !== 'a1111' ? ' selected' : ''}>OpenAI-style (/v1/images/generations)</option><option value="a1111"${st.kind === 'a1111' ? ' selected' : ''}>AUTOMATIC1111 / Forge (/sdapi/v1/txt2img)</option></select></label>
      <label class="f"><span>Address</span><input type="url" id="aiU" value="${esc(st.url || '')}" placeholder="http://192.168.1.50:7860"></label><label class="f"><span>Key (if it asks for one)</span><input type="password" id="aiKy" autocomplete="new-password" placeholder="${st.hasKey ? 'Saved; type to change' : ''}"></label></div><button type="button" class="btn sm" id="aiSv">Save settings</button></details>` : ''}
    <div class="acts"><button type="button" class="btn" data-close>Close</button><button type="button" class="btn pri" id="aiGo"${st.allowed && st.ready ? '' : ' disabled'}>Make it</button></div></div>`);
  const q = x => ov.querySelector(x);
  q('[data-close]').onclick = () => ov.remove();
  if (q('#aiSv')) q('#aiSv').onclick = async () => { try { const body = { kind: q('#aiK').value, url: q('#aiU').value.trim() }; if (q('#aiKy').value) body.key = q('#aiKy').value; const r = await api('PUT', '/api/ds/ai/image', body); toast('Saved'); ov.remove(); aiPicture(done); } catch (e) { q('#aiE').textContent = e.message; } };
  q('#aiGo').onclick = async () => {
    const b = q('#aiGo'); b.disabled = true; b.textContent = 'Making… (up to a minute)'; q('#aiE').textContent = '';
    try { const r = await api('POST', '/api/ds/ai/image', { prompt: q('#aiP').value.trim(), style: q('#aiS').value, shape: q('#aiH').value });
      q('#aiOut').innerHTML = `<img src="/api/media/${esc(r.id)}/file" alt="" style="max-width:100%;max-height:260px;border-radius:8px;display:block;margin:6px auto"><p class="muted small" style="text-align:center">Saved in the media library as "${esc(r.name)}". Make another, or close.</p>`;
      if (done) done(r); }
    catch (e) { q('#aiE').textContent = e.message; }
    b.disabled = false; b.textContent = 'Make another'; };
}
// 19 Dec 2026: drag files (or the selected files) onto a folder.
async function mediaToFolder(ids, f) {
  const old = new Map(); ids.forEach(id => { const x = D.sources.find(y => y.id === id); if (x) { const k = x.folder || ''; old.set(k, [...(old.get(k) || []), id]); } });
  const r = await api('POST', '/api/media/bulk', { ids, action: 'folder', value: f }); if (U.media) U.media.usage = null;
  undoToast(`${r.done} file${r.done === 1 ? '' : 's'} moved to ${f ? '📁 ' + f : 'no folder'}`, async () => { for (const [k, l] of old) await api('POST', '/api/media/bulk', { ids: l, action: 'folder', value: k }); reload(); }); reload();
}
HSDrag.rule('mfolder', 'mfile', (s, t) => { const f = t.dataset.f;
  if (f !== '+') return mediaToFolder(s.ids, f);
  modal('New folder', `<label class="f"><span>Folder name</span><input type="text" id="nfN" maxlength="60" placeholder="Offers"></label>`, async () => { const n = $('#nfN').value.trim(); if (!n) throw new Error('Type a name for the folder.'); await mediaToFolder(s.ids, n); }, 'Move'); },
  { label: (s, t) => t.dataset.f === '+' ? '+ Make a new folder' : t.dataset.f ? `📁 Move to ${t.dataset.f}` : 'Take out of its folder' });
function renderMedia(v) {
  // 12 Dec 2026 (Sign Pro phase 2b): folders, tags, expiry dates, where each file is used, video length and size, and
  // many files at once. Filters stay as they were when the page redraws.
  const ed = can(2), all = D.sources.filter(x => ['image', 'media', 'document'].includes(x.type));
  const M = U.media = U.media || { q: '', kind: 'all', folder: '', tag: '', sel: new Set(), usage: null };
  const kind = x => x.type === 'image' ? 'Picture' : x.type === 'media' ? 'Video' : 'PDF';
  const today = new Date().toISOString().slice(0, 10), soon = new Date(Date.now() + 7 * 864e5).toISOString().slice(0, 10);
  const folders = [...new Set(all.map(x => x.folder).filter(Boolean))].sort(), tags = [...new Set(all.flatMap(x => x.tags || []))].sort();
  const items = all.filter(x => (M.kind === 'all' || x.type === M.kind) && (!M.folder || (M.folder === '-' ? !x.folder : x.folder === M.folder)) && (!M.tag || (x.tags || []).includes(M.tag))
    && (!M.q || (x.name + ' ' + (x.folder || '') + ' ' + (x.tags || []).join(' ')).toLowerCase().includes(M.q.toLowerCase())));
  [...M.sel].forEach(id => { if (!all.some(x => x.id === id)) M.sel.delete(id); });
  const mb = b => b >= 1073741824 ? (b / 1073741824).toFixed(1) + ' GB' : b >= 1048576 ? (b / 1048576).toFixed(b < 10485760 ? 1 : 0) + ' MB' : Math.max(1, Math.round(b / 1024)) + ' KB';
  const dur = s => s >= 3600 ? Math.floor(s / 3600) + ':' + String(Math.floor(s % 3600 / 60)).padStart(2, '0') + ':' + String(Math.round(s % 60)).padStart(2, '0') : Math.floor(s / 60) + ':' + String(Math.round(s % 60)).padStart(2, '0');
  // Heavy for a small player: beyond 4K, or above 40 Mbit/s.
  const heavy = x => x.type === 'media' && ((x.mw > 3840 || x.mh > 3840) || (x.dur > 0 && x.bytes * 8 / x.dur > 40e6));
  const info = x => [kind(x), x.mw ? `${x.mw}×${x.mh}` : '', x.type === 'media' && x.dur ? dur(x.dur) : '', x.bytes ? mb(x.bytes) : (x.fmt || '').split(' · ').pop()].filter(Boolean).join(' · ');
  const use = id => (M.usage && M.usage[id]) || [];
  v.innerHTML = `<div class="pghead"><div><h1>Media library</h1><p>${all.length} file${all.length === 1 ? '' : 's'}${all.length ? ' · ' + mb(all.reduce((s, x) => s + (x.bytes || 0), 0)) : ''} · pictures, videos and PDFs for the screens, the idle screen and the door panels' signage</p></div>
    ${ed ? `<div class="row"><span class="muted small">or drop files here</span><button type="button" class="btn" id="mAi" title="Make a picture with the AI on your own network (Private AI)">✨ AI picture</button><label class="btn pri" for="mUp">Upload pictures, videos, PDFs or PowerPoint</label><input type="file" id="mUp" accept="video/*,image/*,application/pdf,.pdf,.pptx,.ppt,.ppsx,.odp,.docx,.doc" multiple hidden></div>` : ''}</div>
    <div class="panel card mbar"><input type="search" id="mQ" placeholder="Search by name, folder or tag" value="${esc(M.q)}">
      ${[['all', 'All'], ['image', 'Pictures'], ['media', 'Videos'], ['document', 'PDFs']].map(([k, l]) => `<button class="chip${M.kind === k ? ' on' : ''}" data-mk="${k}">${l}</button>`).join('')}
      <select id="mF"><option value="">Every folder</option>${folders.map(f => `<option value="${esc(f)}"${M.folder === f ? ' selected' : ''}>📁 ${esc(f)}</option>`).join('')}<option value="-"${M.folder === '-' ? ' selected' : ''}>Not in a folder</option></select>
      ${tags.length ? `<select id="mT"><option value="">Every tag</option>${tags.map(t => `<option value="${esc(t)}"${M.tag === t ? ' selected' : ''}># ${esc(t)}</option>`).join('')}</select>` : ''}
      ${ed && items.length ? `<label class="ck small"><input type="checkbox" id="mAll"${items.length && items.every(x => M.sel.has(x.id)) ? ' checked' : ''}> Select all ${items.length}</label>` : ''}</div>
    ${ed && M.sel.size ? `<div class="panel card mbulk"><b>${M.sel.size} selected</b><button class="btn sm" data-mb="folder">Move to folder…</button><button class="btn sm" data-mb="tag">Add a tag…</button>${tags.length ? '<button class="btn sm" data-mb="untag">Remove a tag…</button>' : ''}<button class="btn sm" data-mb="expires">Expiry date…</button><button class="btn sm dan" data-mb="delete">Delete</button><button class="btn sm" data-mb="none">Clear selection</button></div>` : ''}
    ${ed && all.length ? `<div class="dkshelf row"><span class="muted small">📁 Folders</span>${folders.map(f => `<button type="button" class="chip${M.folder === f ? ' on' : ''}" data-dt="mfolder" data-f="${esc(f)}" data-mfold="${esc(f)}">📁 ${esc(f)} <span class="muted">${all.filter(x => x.folder === f).length}</span></button>`).join('')}<button type="button" class="chip${M.folder === '-' ? ' on' : ''}" data-dt="mfolder" data-f="" data-mfold="-">Not in a folder</button><button type="button" class="chip dkdash" data-dt="mfolder" data-f="+" data-mnew>+ New folder</button><span class="dktip">${folders.length ? 'Drag files onto a folder to move them' : 'Drag files onto “+ New folder” to sort them'}</span></div>` : ''}
    <div class="mgrid">${items.map(x => { const u = use(x.id), ex = x.expires && x.expires < today, exs = x.expires && !ex && x.expires <= soon;
      return `<article class="mcard panel${M.sel.has(x.id) ? ' msel' : ''}" data-mid="${esc(x.id)}"${ed ? ` data-dk="mfile" data-dk-id="${esc(x.id)}" data-dk-label="${esc(M.sel.has(x.id) && M.sel.size > 1 ? M.sel.size + ' files' : x.name)}" data-dk-thumb=".mth>*" data-dk-hint="Drop on a folder to move ${M.sel.has(x.id) && M.sel.size > 1 ? 'them' : 'it'}"${M.sel.has(x.id) && M.sel.size > 1 ? ` data-dk-ids="${esc([...M.sel].join(','))}"` : ''}` : ''}>${ed ? `<input type="checkbox" class="mck" data-mid="${esc(x.id)}"${M.sel.has(x.id) ? ' checked' : ''} aria-label="Select">` : ''}<div class="mth">${x.type === 'image' ? `<img src="/api/media/${esc(x.id)}/file" alt="" loading="lazy">` : x.type === 'media' ? `<video src="/api/media/${esc(x.id)}/file#t=1" muted preload="metadata"></video><span class="mplay">▶</span>` : '<span class="mpdf">PDF</span>'}</div>
      <div class="mmeta"><b title="${esc(x.name)}">${esc(x.name)}</b><span class="muted small">${esc(info(x))}</span>
        <div class="mtags">${x.folder ? `<span class="pill off">📁 ${esc(x.folder)}</span>` : ''}${(x.tags || []).map(t => `<span class="pill off"># ${esc(t)}</span>`).join('')}
        ${ex ? `<span class="pill bad" title="Stopped playing in Sign Pro after ${esc(x.expires)}">Expired ${esc(x.expires)}</span>` : x.expires ? `<span class="pill${exs ? ' warn' : ' off'}">Until ${esc(x.expires)}</span>` : ''}
        ${heavy(x) ? '<span class="pill warn" title="Over 4K or over 40 Mbit/s: it may stutter on an HS-Media Box or a small PC. The video wall controller plays it fine.">Heavy for small players</span>' : ''}</div>
        <span class="muted small" title="${esc(u.join('\n'))}">${M.usage ? (u.length ? `Used in ${u.length} place${u.length === 1 ? '' : 's'}` : 'Not used anywhere') : ''}</span></div>
      ${ed ? `<div class="row"><button class="btn sm" data-act="medit" data-id="${esc(x.id)}">Edit</button><button class="btn sm dan" data-act="delsrc" data-id="${esc(x.id)}">Delete</button></div>` : ''}</article>`; }).join('') || `<p class="muted">${all.length ? 'Nothing matches.' : 'Nothing uploaded yet.'}</p>`}</div>`;
  const rd = () => renderMedia(v);
  $('#mQ').oninput = e => { M.q = e.target.value; const p = e.target.selectionStart; rd(); const q = $('#mQ'); q.focus(); q.setSelectionRange(p, p); };
  $$('[data-mk]').forEach(b => b.onclick = () => { M.kind = b.dataset.mk; rd(); });
  $('#mF').onchange = e => { M.folder = e.target.value; rd(); };
  $$('[data-mfold]').forEach(b => b.onclick = () => { M.folder = M.folder === b.dataset.mfold ? '' : b.dataset.mfold; rd(); });
  if ($('[data-mnew]')) $('[data-mnew]').onclick = () => M.sel.size ? modal('New folder', `<label class="f"><span>Folder name</span><input type="text" id="nfN" maxlength="60" placeholder="Offers"></label><p class="muted small" style="margin:0">The ${M.sel.size} selected file${M.sel.size === 1 ? ' goes' : 's go'} into it.</p>`, async () => { const n = $('#nfN').value.trim(); if (!n) throw new Error('Type a name for the folder.'); await mediaToFolder([...M.sel], n); }, 'Move') : toast('Drag files onto it, or tick files first'); if ($('#mT')) $('#mT').onchange = e => { M.tag = e.target.value; rd(); };
  if ($('#mAll')) $('#mAll').onchange = e => { items.forEach(x => e.target.checked ? M.sel.add(x.id) : M.sel.delete(x.id)); rd(); };
  $$('.mck').forEach(c => c.onchange = () => { c.checked ? M.sel.add(c.dataset.mid) : M.sel.delete(c.dataset.mid); rd(); });
  const bulk = async (action, value = '') => { try { const r = await api('POST', '/api/media/bulk', { ids: [...M.sel], action, value }); toast(`${r.done} file${r.done === 1 ? '' : 's'} ${action === 'delete' ? 'deleted' : 'changed'}`); if (action === 'delete') M.sel.clear(); M.usage = null; } catch (e) { fail(e); } };
  $$('[data-mb]').forEach(b => b.onclick = () => { const a = b.dataset.mb;
    if (a === 'none') { M.sel.clear(); return rd(); }
    if (a === 'delete') { const used = [...M.sel].filter(id => use(id).length); if (!confirm(`Delete ${M.sel.size} file${M.sel.size === 1 ? '' : 's'}?${used.length ? ` ${used.length} of them ${used.length === 1 ? 'is' : 'are'} used and will disappear from where ${used.length === 1 ? 'it is' : 'they are'} used.` : ''} This cannot be undone.`)) return; return bulk('delete'); }
    const title = { folder: 'Move to folder', tag: 'Add a tag', untag: 'Remove a tag', expires: 'Expiry date' }[a];
    modal(title, a === 'expires' ? `<label class="f"><span>Stops playing in Sign Pro after (empty = never)</span><input type="date" id="mbV"></label>`
      : `<label class="f"><span>${a === 'folder' ? 'Folder (empty = no folder)' : 'Tag'}</span><input type="text" id="mbV" maxlength="${a === 'folder' ? 60 : 30}" list="mbL"><datalist id="mbL">${(a === 'folder' ? folders : tags).map(x => `<option value="${esc(x)}">`).join('')}</datalist></label>`,
      async () => { const val = $('#mbV').value.trim(); if ((a === 'tag' || a === 'untag') && !val) throw new Error('Type the tag.'); await bulk(a, val); }, 'Apply'); });
  v.onclick = async e => { const t = e.target.closest('[data-act="medit"]'); if (!t) return; const x = all.find(y => y.id === t.dataset.id); if (!x) return;
    modal('Edit ' + x.name, `<label class="f"><span>Name</span><input type="text" id="meN" maxlength="80" value="${esc(x.name)}"></label>
      <div class="g2"><label class="f"><span>Folder</span><input type="text" id="meF" maxlength="60" value="${esc(x.folder || '')}" list="meFl"><datalist id="meFl">${folders.map(f => `<option value="${esc(f)}">`).join('')}</datalist></label>
      <label class="f"><span>Stops playing in Sign Pro after</span><input type="date" id="meE" value="${esc(x.expires || '')}"></label></div>
      <label class="f"><span>Tags (comma-separated)</span><input type="text" id="meT" value="${esc((x.tags || []).join(', '))}" placeholder="menu, offers, kochi"></label>
      <div class="muted small">${esc(info(x))}</div>${use(x.id).length ? `<div class="muted small">Used in: ${use(x.id).map(esc).join(' · ')}</div>` : ''}`,
      async () => { await api('PUT', '/api/media/' + x.id, { name: $('#meN').value, folder: $('#meF').value, expires: $('#meE').value, tags: $('#meT').value.split(',').map(s => s.trim()).filter(Boolean) }); toast('Saved'); }); };
  // Where each file is used (asked once per visit), and the size and length of videos (measured here, once).
  if (!M.usage) api('GET', '/api/media/usage').then(u => { M.usage = u; if (U.page === 'media') rd(); }).catch(() => { });
  all.filter(x => x.type === 'media' && !x.mw && !(M.probed || (M.probed = new Set())).has(x.id)).slice(0, 4).forEach(x => { M.probed.add(x.id);
    const vd = document.createElement('video'); vd.preload = 'metadata'; vd.muted = true; vd.src = `/api/media/${x.id}/file`;
    vd.onloadedmetadata = () => { if (vd.videoWidth) api('POST', `/api/media/${x.id}/info`, { w: vd.videoWidth, h: vd.videoHeight, dur: vd.duration }).catch(() => { }); vd.removeAttribute('src'); vd.load(); }; });
  // Drop files anywhere on the page to upload them (into the folder being looked at).
  const send = async files => { let box = $('#uplFloat'); if (!box) { box = document.createElement('div'); box.id = 'uplFloat'; document.body.appendChild(box); }
    for (const f of files) { const fd = new FormData(); fd.append('file', f); fd.append('name', f.name); if (M.folder && M.folder !== '-') fd.append('folder', M.folder); try { const s0 = await uploadWithProgress('/api/media', fd, box, 'Uploading ' + f.name); toast(s0.name + ' added'); M.usage = M.usage || {}; } catch (e) { fail(e); } } };
  if (ed) { v.ondragover = e => { if (e.dataTransfer.types.includes('Files')) { e.preventDefault(); v.classList.add('dropping'); } }; v.ondragleave = e => { if (!v.contains(e.relatedTarget)) v.classList.remove('dropping'); };
    v.ondrop = e => { v.classList.remove('dropping'); if (e.dataTransfer.files.length) { e.preventDefault(); send([...e.dataTransfer.files]); } }; }
  const up = $('#mUp'); if (up) up.onchange = async () => { await send([...up.files]); up.value = ''; };
}
// 10 Dec 2026: the room's screens (the controller's main wall) on the Meeting room overview: the live picture when the
// wall engine runs, otherwise a drawing of the windows and what is in them.
function roomScreens() {
  const w = (D.walls || []).find(x => x.id === 'main') || D.wall, l = (D.allLayouts || D.layouts).find(x => x.id === (w.onWall || D.onWall)); if (!w) return '';
  const W = w.cols * w.dw, H = w.rows * w.dh;
  const live = D.engine?.connected ? `<img class="rsnap" id="rsnap" src="/api/engine/snapshot?w=960&wall=main&t=${Date.now()}" alt="What the room screens show now">` : '';
  const boxes = (l?.wins || []).map((x, i) => `<span class="rtwbox" style="left:${x.x / W * 100}%;top:${x.y / H * 100}%;width:${x.w / W * 100}%;height:${x.h / H * 100}%;z-index:${x.z || i};--tc:${TCOL[src(x.src)?.type] || '#475569'}"><span class="sn">${esc(src(x.src)?.name || 'Empty')}</span></span>`).join('');
  return `<h3>Room screens <span class="muted small">${esc(l?.name || '')} · ${w.cols}×${w.rows} displays</span></h3><div class="rtmap rscreens" style="aspect-ratio:${W}/${H}">${live || boxes}</div>
    <div class="row"><a class="btn sm pri" href="#rooms:wall">Screen control</a><a class="btn sm" href="#rooms:layouts">Layouts</a><a class="btn sm" href="#rooms:displays">Displays</a></div>`;
}
// 11 Dec 2026: the lock screen of an ended product, with the ways back: activate, add a key, ask for a renewal (to
// Hipersign's licence server, by WhatsApp or by email), a 90-day trial if that product's is still unused, no internet.
let CONTACT = null;
function renderLocked(v, id) {
  const P = PRODUCTS.find(x => x.id === id), ps = (D.products || []).find(x => x.id === id) || {}, adm = can(3);
  if (adm && !LIC) loadLicence().then(() => { if (prodOf(U.nav || '') === id && $('#lockMid')) $('#lockMid').textContent = LIC?.machine || ''; });
  if (!CONTACT) api('GET', '/api/licence/contact').then(c => { CONTACT = c; if (prodOf(U.nav || '') === id && $('#lockCt')) $('#lockCt').innerHTML = lockContact(id); }).catch(() => { });
  const why = ps.state === 'trial-ended' ? 'The free trial has ended' : ps.state === 'expired' ? 'The licence has ended' : ps.state === 'unlicensed' ? 'The trial has ended and there is no licence' : 'Not licensed on this controller';
  v.innerHTML = `<div class="lockpg"><div class="panel card lockcard">
    <div class="lockic">🔒</div><h1>Hipersign ${esc(P.name)} is locked</h1>
    <p class="lockwhy"><b>${why}.</b> ${esc(ps.note || '')}</p>
    <p class="muted" style="margin:0">${id === 'booking' ? 'The door panels keep showing the schedule, but nobody can book from them' : id === 'rooms' ? 'The room keeps its screens as they are, but its controls and panels are locked' : 'The wall keeps showing its last layout with the licence mark, but nothing can be changed'} until the licence is renewed. Users, logs and System stay open.</p>
    ${adm ? `<p class="small" style="margin:4px 0 0">Machine ID <code class="k" id="lockMid">${esc(LIC?.machine || '')}</code></p>
    <div class="lockacts">
      <button class="btn pri" data-act="renewreq" data-id="${id}">${ps.state === 'expired' ? 'Request renewal' : 'Request a licence'}</button>
      <button class="btn" data-act="licact">Activate online</button>
      <button class="btn" data-act="addlic">Add licence key</button>
      ${ps.canTry && ps.state !== 'trial-ended' && id !== 'signage' ? `<button class="btn" data-trial90="${id}">Try free for 90 days</button>` : ''}
      <button class="btn" data-act="liclocal">No internet?</button>
    </div><div id="lockCt">${lockContact(id)}</div>` : `<p class="lockwhy" style="margin-top:6px">Please contact your administrator to renew it.</p>`}
  </div></div>`;
}
// 11 Dec 2026: renewals go to the partner who supplied the products (on the licence key, or the white-label brand),
// never to Hipersign's own contact.
function reqText(id, contact = '', note = '', kind = '') {
  const P = PRODUCTS.find(x => x.id === id), ps = (D.products || []).find(x => x.id === id) || {}, sp = (LIC?.support || []).find(x => x.product === id);
  return [kind === 'support' ? `Support plan renewal request: Hipersign ${P.name}` : `Licence renewal request: Hipersign ${P.name}`,
    kind === 'support' && sp ? `Support and updates plan: ${sp.state === 'ended' ? 'ended on ' : 'until '}${sp.until || ''}` : '', `Customer: ${LIC?.customer || ''}`, `Machine ID: ${LIC?.machine || ''}`, `Licence key ID: ${LIC?.keyId || LIC?.id || ''}`,
    `State: ${ps.state || ''}${ps.note ? ' (' + ps.note + ')' : ''}`, `Server: ${D.server?.name || location.host}`, contact && `Contact: ${contact}`, note && `Note: ${note}`].filter(Boolean).join('\n');
}
function lockContact(id) {
  if (!CONTACT || !(CONTACT.whatsapp || CONTACT.email)) return '';
  const P = PRODUCTS.find(x => x.id === id), txt = reqText(id);
  return `<p class="muted small" style="margin:12px 0 4px">Supplied by <b>${esc(CONTACT.company)}</b>${CONTACT.phone ? ' · ' + esc(CONTACT.phone) : ''}${CONTACT.email ? ' · ' + esc(CONTACT.email) : ''}</p>
    <div class="row" style="justify-content:center">${CONTACT.whatsapp ? `<a class="btn sm" target="_blank" rel="noopener" href="https://wa.me/${esc(CONTACT.whatsapp)}?text=${encodeURIComponent(txt)}">WhatsApp</a>` : ''}
    ${CONTACT.email ? `<a class="btn sm" href="mailto:${esc(CONTACT.email)}?subject=${encodeURIComponent('Licence renewal: Hipersign ' + P.name)}&body=${encodeURIComponent(txt)}">Email</a>` : ''}</div>`;
}
// 12 Dec 2026: Licence & features. Per product: the licence, what its tier includes, what Pro adds and the add-ons
// (purchased, a trial, or not purchased), from the licence itself. Everyone may read it; "Request a quote" goes to the
// partner who supplied the products (never Hipersign's own contact). Print gives a record for the handover.
let FEAT = null;
const FST = { included: ['ok', '✓ Included'], purchased: ['ok', '✓ Purchased'], 'with-rooms': ['ok', '✓ With Meet Pro'], trial: ['warn', 'Trial'], not: ['off', 'Not purchased'], ended: ['bad', 'Ended'], locked: ['off', '🔒 Not active'] };
async function renderFeatures(v) {
  v.innerHTML = `<div class="pghead"><div><h1>Licence &amp; features</h1><p>What this PC's licence includes, what was purchased, and the add-ons. Read from the licence itself.</p></div>
    <div class="row noprint"><button class="btn" id="ftPrint">Print / PDF</button></div></div><div id="ftBody"><div class="panel card muted">Loading…</div></div>`;
  $('#ftPrint').onclick = () => window.print();
  try { FEAT = await api('GET', '/api/licence/features'); if (!CONTACT) CONTACT = await api('GET', '/api/licence/contact').catch(() => null); } catch (e) { $('#ftBody').innerHTML = `<div class="note warn">${esc(e.message)}</div>`; return; }
  const F = FEAT, pt = F.partner, st = k => { const [c, l] = FST[k] || ['off', k]; return `<span class="pill ${c}">${l}</span>`; };
  const row = (sec, it) => `<tr><td><b>${esc(it.name)}</b>${it.detail ? `<div class="muted small">${esc(it.detail)}</div>` : ''}</td><td class="ftst">${st(it.status)}${it.quote ? `<button class="btn sm noprint" data-quote="${esc(sec.id)}|${esc(it.name)}">Request a quote</button>` : ''}</td></tr>`;
  const prodPill = s => ({ licensed: ['ok', 'Licensed'], trial: ['warn', 'Trial'], expired: ['bad', 'Ended'], 'trial-ended': ['bad', 'Trial ended'], unlicensed: ['bad', 'Not licensed'], soon: ['off', 'Coming soon'] }[s] || ['off', 'Not purchased']);
  $('#ftBody').innerHTML = `<div class="panel card ftmeta"><div><span class="muted small">Customer</span><b>${esc(F.customer || '—')}</b></div><div><span class="muted small">Machine ID</span><code class="k">${esc(F.machine || '')}</code></div>
      <div><span class="muted small">Licence key</span><b>${esc(F.keyId || 'none')}</b></div><div><span class="muted small">Supplied by</span><b>${esc(pt?.name || CONTACT?.company || '—')}</b>${CONTACT?.phone || CONTACT?.email ? `<div class="muted small">${esc([CONTACT.phone, CONTACT.email].filter(Boolean).join(' · '))}</div>` : ''}</div>
      <div><span class="muted small">As of</span><b>${esc(fmtTime(F.at))}</b></div></div>
    ${F.products.map(sec => { const [pc, pl] = prodPill(sec.state);
      return `<section class="panel card ftsec"><div class="row" style="justify-content:space-between;align-items:flex-start;flex-wrap:wrap"><div><h2 style="margin:0">Hipersign ${esc(sec.name)}</h2>
        <div class="muted">${esc(sec.stateText)}${sec.tier ? ' · ' + esc(sec.tier) : ''}${sec.amount ? ' · ' + esc(sec.amount) : ''}</div></div><div class="row"><span class="pill ${pc}">${pl}</span>${sec.quote && sec.state !== 'soon' ? `<button class="btn sm pri noprint" data-quote="${esc(sec.id)}|${sec.state === 'trial' ? 'Licence after the trial' : sec.state === 'expired' ? 'Renewal' : 'Licence'}">Request a quote</button>` : ''}</div></div>
        <h3>Included${sec.tier ? ' in ' + esc(sec.tier) : ''}</h3><table class="stack fttab"><tbody>${sec.included.map(it => row(sec, it)).join('')}</tbody></table>
        ${sec.pro.length ? `<h3>Plus tier</h3><table class="stack fttab"><tbody>${sec.pro.map(it => row(sec, it)).join('')}</tbody></table>` : ''}
        ${sec.addons.length ? `<h3>Add-ons (sold separately)</h3><table class="stack fttab"><tbody>${sec.addons.map(it => row(sec, it)).join('')}</tbody></table>` : ''}</section>`; }).join('')}
    <p class="muted small">Trials include the Plus tier but none of the add-ons except what comes with a product (wireless sharing with Meet Pro) and trying the AI. Anything marked Trial stops when its trial ends unless it is purchased.</p>`;
  $$('[data-quote]').forEach(b => b.onclick = () => { const [id, what] = b.dataset.quote.split('|'); quoteDialog(id, what); });
}
function quoteDialog(id, what) {
  const P = PRODUCTS.find(x => x.id === id), txt = (c = '', n = '') => [`Quote request: Hipersign ${P.name} – ${what}`, `Customer: ${FEAT?.customer || ''}`, `Machine ID: ${FEAT?.machine || ''}`,
    `Licence key ID: ${FEAT?.keyId || ''}`, `Server: ${D.server?.name || location.host}`, c && `Contact: ${c}`, n && `Note: ${n}`].filter(Boolean).join('\n');
  const ct = CONTACT || {}, sup = ct.company ? esc(ct.company) : 'your supplier';
  modal(`Request a quote: ${what}`, `<p class="muted" style="margin:0">The quote comes from ${sup}, who supplied Hipersign ${esc(P.name)} to you.</p>
    <label class="f"><span>Your name and phone or email</span><input type="text" id="qtC" maxlength="200"></label>
    <label class="f"><span>Note (optional)</span><textarea id="qtN" maxlength="1000" rows="2" placeholder="e.g. 4 operator PCs, for 1 year"></textarea></label>
    <label class="f"><span>Request (to copy and send by hand if needed)</span><textarea id="qtT" rows="6" readonly style="font:12px Consolas,monospace">${esc(txt())}</textarea></label>
    <div class="row"><button type="button" class="btn sm" id="qtCopy">Copy request</button>
      ${ct.whatsapp ? `<a class="btn sm" id="qtWa" target="_blank" rel="noopener" href="#">WhatsApp ${sup}</a>` : ''}${ct.email ? `<a class="btn sm" id="qtEm" href="#">Email ${sup}</a>` : ''}<span class="muted small" id="qtMsg"></span></div>
    ${can(3) ? '' : '<p class="muted small" style="margin:6px 0 0">Copy the request or use WhatsApp or email; an administrator can also send it from here.</p>'}`,
    can(3) ? async () => {
      if (!$('#qtC').value.trim()) throw new Error('Type how your supplier can reach you.');
      try { await api('POST', '/api/licence/renewal', { product: id, kind: 'quote', contact: $('#qtC').value, note: what + ($('#qtN').value ? ': ' + $('#qtN').value : '') }); toast('Quote request sent to your supplier'); }
      catch (e) { throw new Error('The request could not be sent (' + e.message + '). Copy it, or use WhatsApp or email to your supplier.'); }
    } : null, can(3) ? 'Send request' : undefined);
  const upd = () => { const t = txt($('#qtC').value, $('#qtN').value); $('#qtT').value = t;
    if ($('#qtWa')) $('#qtWa').href = `https://wa.me/${ct.whatsapp}?text=${encodeURIComponent(t)}`;
    if ($('#qtEm')) $('#qtEm').href = `mailto:${ct.email}?subject=${encodeURIComponent('Quote request: Hipersign ' + P.name + ' – ' + what)}&body=${encodeURIComponent(t)}`; };
  $('#qtC').oninput = upd; $('#qtN').oninput = upd; upd();
  $('#qtCopy').onclick = async () => { upd(); try { await navigator.clipboard.writeText($('#qtT').value); } catch (e) { $('#qtT').select(); document.execCommand('copy'); } $('#qtMsg').textContent = 'Copied'; };
}
function renderSignageSoon(v) {
  v.innerHTML = `<div class="pghead"><div><h1>Sign Pro</h1><p>Players, playlists, schedules and content for every screen</p></div></div>
  <div class="panel card soon"><h3>Coming in a later version</h3><p style="margin:0">Hipersign Sign Pro will run screens anywhere (Android players and Windows PCs) with playlists, zones, schedules, templates, approvals and proof of play, managed from this console.</p>
  <p style="margin:0" class="muted">Already here today: the meeting room's <a href="#room/idle">idle screen</a>, and media, web pages and tickers as sources on the video wall.</p></div>`;
}
function render() {
  if (stageRO) { stageRO.disconnect(); stageRO = null; }
  clearInterval(snapTimer); snapTimer = null;
  const v = $('#view'); v.ondragover = v.ondragleave = v.ondrop = null; v.classList.remove('dropping');
  const lp = prodOf(U.nav || U.page || ''); if (lp && prodLocked(lp)) return renderLocked(v, lp);
  ({ wall: renderWall, audio: renderAudio, room: renderRoom, sources: renderSources, layouts: renderLayouts, displays: renderDisplays, users: renderUsers, logs: renderLogs, system: renderSystem, api: renderApi, alarms: renderAlarms, wallai: renderWallAi, recordings: renderRecordings, sites: renderSites, routing: renderRouting, booking: renderBooking, signage: renderSignage, media: renderMedia, features: renderFeatures, led: renderLed }[U.page] || renderWall)(v);
}
function modal(title, body, ok, label = 'Save') {
  const r = $('#modalRoot');
  r.innerHTML = `<div class="mask"><form class="modal" id="mform" novalidate><h2>${esc(title)}</h2>${body}<p class="err" id="merr"></p><div class="acts"><button type="button" class="btn" id="mcancel">${ok ? 'Cancel' : 'Close'}</button>${ok ? `<button class="btn pri" id="mok">${esc(label)}</button>` : ''}</div></form></div>`;
  const close = () => r.innerHTML = '';
  $('#mcancel').onclick = close;
  $('#mform').onsubmit = async e => {
    e.preventDefault(); if (!ok) return close();
    $('#mok').disabled = true; $('#merr').textContent = '';
    try { if (await ok() !== false) close(); } catch (err) { if (err.html) $('#merr').innerHTML = err.html; else $('#merr').textContent = err.message; }
    if ($('#mok')) $('#mok').disabled = false;
  };
  const f = $('#mform input,#mform select'); f && f.focus();
}
// 19 Dec 2026: every pop-up box closes with a click outside it or Esc, like its Cancel button. If something was typed
// or changed in it, it asks first, so a stray click loses nothing. The full-screen slide editor is not included (it
// has no "outside"); fields marked data-nodirty (pickers that only change what the box shows) don't count.
const topMask = () => { const l = [...document.querySelectorAll('.mask')]; return l[l.length - 1] || null; };
document.addEventListener('input', e => { const m = e.target.closest && e.target.closest('.mask'); if (m && !e.target.closest('[data-nodirty]') && e.target.type !== 'search') m.dataset.dirty = '1'; }, true);
async function closeMask(m) {
  if (!m || m.classList.contains('askmask')) { if (m) m.querySelector('[data-no]')?.click(); return; }
  if (m.dataset.dirty && !(await askBox('Close without saving?', 'What you typed or changed in this box is lost.', 'Close', 'Keep editing'))) return;
  const b = m.querySelector('#mcancel,[data-close]');
  if (b) b.click(); else if (m.parentElement && m.parentElement.id === 'modalRoot') m.parentElement.innerHTML = ''; else m.remove();
}
let maskDown = null;
document.addEventListener('mousedown', e => { maskDown = e.target.classList && e.target.classList.contains('mask') ? e.target : null; }, true);
document.addEventListener('click', e => { const m = e.target; if (m === maskDown && m.classList.contains('mask') && !m.classList.contains('dgdesov')) closeMask(m); maskDown = null; });
document.addEventListener('keydown', e => { if (e.key !== 'Escape' || e.defaultPrevented) return; const m = topMask(); if (m && !m.classList.contains('dgdesov')) { e.preventDefault(); closeMask(m); } });
// 19 Dec 2026: a short question in the console's own style (instead of the browser's box). Resolves true for yes.
function askBox(title, text, yes = 'OK', no = 'Cancel', danger = false) {
  return new Promise(res => {
    const ov = document.createElement('div'); ov.className = 'mask askmask'; ov.style.zIndex = 30000;
    if (!text && title.length > 70) { text = esc(title); title = 'Are you sure?'; }
    ov.innerHTML = `<div class="modal askbox" role="alertdialog" aria-modal="true"><h2>${esc(title)}</h2>${text ? `<p class="muted" style="margin:0 0 4px">${text}</p>` : ''}<div class="acts"><button type="button" class="btn" data-no>${esc(no)}</button><button type="button" class="btn ${danger ? 'bad' : 'pri'}" data-yes>${esc(yes)}</button></div></div>`;
    document.body.appendChild(ov);
    const done = v => { ov.remove(); res(v); };
    ov.querySelector('[data-no]').onclick = () => done(false); ov.querySelector('[data-yes]').onclick = () => done(true);
    ov.onclick = e => { if (e.target === ov) done(false); };
    ov.querySelector('[data-yes]').focus();
  });
}
// 19 Dec 2026: "Ask before changing live screens" (System; on unless turned off in this browser). liveAsk resolves
// true straight away when it is off.
const liveAskOn = () => { try { return localStorage.getItem('hsLiveAsk') !== '0'; } catch (e) { return true; } };
const liveAsk = (title, text, yes = 'Change', danger = false) => liveAskOn() ? askBox(title, text, yes, 'Cancel', danger) : Promise.resolve(true);
// After a change: "Changed · Undo" for 10 seconds.
function undoToast(msg, undo) {
  document.querySelectorAll('.undotoast').forEach(x => x.remove());   // the newest change is the one to undo
  const t = document.createElement('div'); t.className = 'undotoast'; t.innerHTML = `<span>${esc(msg)}</span><button type="button" class="btn sm">Undo</button>`;
  document.body.appendChild(t); const k = setTimeout(() => t.remove(), 10000);
  t.querySelector('button').onclick = async () => { clearTimeout(k); t.remove(); try { await undo(); toast('Undone'); } catch (er) { toast(er.message, 'bad'); } };
}

// ---------- wall control ----------
const winName = w => src(w.src)?.name || 'Missing source';
const LABEL_POS = [['tl', 'Top left'], ['tc', 'Top centre'], ['tr', 'Top right'], ['bl', 'Bottom left'], ['bc', 'Bottom centre'], ['br', 'Bottom right']];
const startCrop = id => (src(id)?.defaultCrop || [0, 0, 0, 0]).slice();
function cropText(c) {
  if (!c || !c.some(v => v > 0)) return 'Whole picture';
  const z = Math.min(100 / (100 - c[0] - c[2]), 100 / (100 - c[1] - c[3]));
  return `${z >= 1.05 ? 'Zoom ' + z.toFixed(1) + '×, ' : ''}trimmed ${c.map(v => Math.round(v)).join(' / ')} %`;
}
// ---------- 1.1 folders and favourites ----------
const favs = () => D.me?.favs || [];
const isFav = id => favs().includes(id);
const favBtn = id => `<button class="star${isFav(id) ? ' on' : ''}" data-fav="${esc(id)}" title="${isFav(id) ? 'Remove from favourites' : 'Add to favourites'}" aria-label="Favourite" aria-pressed="${isFav(id)}">${isFav(id) ? '★' : '☆'}</button>`;
const favFirst = (list) => [...list].sort((a, b) => (isFav(b.id) ? 1 : 0) - (isFav(a.id) ? 1 : 0));
// Every folder in use, with its parent folders (Lobby/Cameras also lists Lobby).
const folderList = list => [...new Set(list.flatMap(x => (x.folder || '').split('/').filter(Boolean).map((_, i, p) => p.slice(0, i + 1).join('/'))))].sort((a, b) => a.localeCompare(b));
// Folder filter: '' all, '*' favourites, '-' no folder, or a folder (its sub-folders included).
const inFolder = (x, f) => !f || (f === '*' ? isFav(x.id) : f === '-' ? !x.folder : (x.folder || '') === f || (x.folder || '').startsWith(f + '/'));
const folderSel = (id, list, cur) => `<select id="${id}" aria-label="Folder" class="fsel"><option value="">All folders</option><option value="*"${cur === '*' ? ' selected' : ''}>★ Favourites</option>${folderList(list).map(f => `<option value="${esc(f)}"${cur === f ? ' selected' : ''}>${esc(f.split('/').map((_, i, a) => i < a.length - 1 ? '\u00a0\u00a0' : '').join('') + f.split('/').pop())}</option>`).join('')}<option value="-"${cur === '-' ? ' selected' : ''}>Not in a folder</option></select>`;
document.addEventListener('click', e => { $$('details.more[open]').forEach(d => { if (!d.contains(e.target) || e.target.closest('.menu button')) d.open = false; }); });
// 10 Dec 2026 (note 6): a ⋯ menu opens above everything and inside the window, never under the side menu or cut off
// by the page's scrolling area: it is placed in window coordinates next to its button, flipped up or left if needed.
function placeMenu(d) {
  const m = d.querySelector('.menu'), b = d.querySelector('summary'); if (!m || !b) return;
  m.style.position = 'fixed'; m.style.right = 'auto'; m.style.left = '0px'; m.style.top = '0px'; m.style.zIndex = 1000;
  const r = b.getBoundingClientRect(), mw = m.offsetWidth, mh = m.offsetHeight, W = innerWidth, H = innerHeight;
  let x = r.right - mw; if (x < 8) x = Math.min(r.left, W - mw - 8);
  let y = r.bottom + 4; if (y + mh > H - 8) y = Math.max(8, r.top - mh - 4);
  m.style.left = Math.max(8, x) + 'px'; m.style.top = y + 'px';
}
document.addEventListener('toggle', e => { const d = e.target; if (d.matches?.('details.more') && d.open) { $$('details.more[open]').forEach(o => { if (o !== d) o.open = false; }); placeMenu(d); } }, true);
addEventListener('scroll', () => $$('details.more[open]').forEach(d => d.open = false), true);
addEventListener('resize', () => $$('details.more[open]').forEach(d => d.open = false));
document.addEventListener('click', async e => {
  const b = e.target.closest('[data-fav]'); if (!b) return; e.preventDefault(); e.stopPropagation();
  const id = b.dataset.fav, on = !isFav(id);
  try { const r = await api('POST', '/api/me/favs', { id, on }); D.me.favs = r.favs; toast(on ? 'Added to favourites' : 'Removed from favourites'); render(); } catch (err) { fail(err); }
}, true);
function folderModal(kind, ids, cur) {
  const list = kind === 'source' ? D.sources : D.layouts;
  modal(ids.length > 1 ? `Move ${ids.length} ${kind}s to a folder` : 'Folder', `<label class="f"><span>Folder (use / for a sub-folder, e.g. Lobby/Cameras; empty = no folder)</span><input type="text" id="mF" list="mFl" value="${esc(cur || '')}" placeholder="Lobby"><datalist id="mFl">${folderList(list).map(f => `<option value="${esc(f)}">`).join('')}</datalist></label>`,
    async () => { const r = await api('POST', '/api/folders', { kind, ids, folder: $('#mF').value }); toast(`Moved ${r.moved}`); }, 'Move');
}
// Download an export; read an import file and show what came in.
async function exportFile(url) {
  try {
    const res = await fetch(url, { credentials: 'same-origin' }); if (!res.ok) throw new Error((await res.json().catch(() => ({}))).error || res.statusText);
    const name = decodeURIComponent((res.headers.get('content-disposition') || '').match(/filename\*=UTF-8''([^;]+)/)?.[1] || 'export.wallpro.json');
    const a = document.createElement('a'); a.href = URL.createObjectURL(await res.blob()); a.download = name; a.click(); setTimeout(() => URL.revokeObjectURL(a.href), 4000);
  } catch (e) { fail(e); }
}
function importFile() {
  const inp = document.createElement('input'); inp.type = 'file'; inp.accept = '.json,application/json';
  inp.onchange = async () => {
    const f = inp.files[0]; if (!f) return;
    let j; try { j = JSON.parse(await f.text()); } catch (e) { return toast('That file is not a Wall Pro export.'); }
    if (j.kind === 'wallpro-layout') j.wallId = U.wallId || 'main';
    try {
      const r = await api('POST', '/api/import', j);
      const parts = [];
      if (r.layout) parts.push(`<p style="margin:0 0 8px">Layout <b>${esc(r.layout.name)}</b> added with ${r.layout.windows} window${r.layout.windows === 1 ? '' : 's'}${r.layout.left ? ` (${r.layout.left} left out: their sources are not on this controller)` : ''}.</p>`);
      if (r.added.length) parts.push(`<p style="margin:0 0 8px">New sources: ${r.added.map(esc).join(', ')}. Passwords are not in export files: enter them again where needed.</p>`);
      if (r.reused.length) parts.push(`<p style="margin:0 0 8px" class="muted">Already here, used as they are: ${r.reused.map(esc).join(', ')}.</p>`);
      if (r.skipped.length) parts.push(`<p style="margin:0" class="muted">Not added: ${r.skipped.map(esc).join(', ')} (videos, images, PDFs, capture inputs and room sources come from this controller itself; upload the files here first).</p>`);
      modal('Import finished', parts.join('') || '<p style="margin:0">Nothing new: everything in the file is already here.</p>', null);
    } catch (e) { fail(e); }
  };
  inp.click();
}
// A locked layout can only be changed by an administrator.
const layLocked = () => !!cur()?.locked && !can(3);
function lockedMsg() { toast('This layout is locked. An administrator can unlock it on the Layouts page.'); }
function pushHist() { hist.push({ lay: U.active, w: JSON.stringify(cur().wins) }); if (hist.length > 60) hist.shift(); fut = fut.filter(h => h.lay !== U.active); }
// ---------- 1.1 editor: selection of several windows, groups, locks, clipboard, guides ----------
let fut = [];                     // redo stack
U.msel = [];                      // every selected window (U.sel = the one shown in the properties)
const selIds = () => U.msel.length ? U.msel : (U.sel ? [U.sel] : []);
const selWins = () => { const ids = new Set(selIds()); return cur().wins.filter(w => ids.has(w.id)); };
const isSel = id => selIds().includes(id);
// A window in a group brings the whole group with it.
const withGroups = ids => { const ws = cur().wins, set = new Set(ids); ws.filter(w => set.has(w.id) && w.group).forEach(g => ws.filter(x => x.group === g.group).forEach(x => set.add(x.id))); return [...set]; };
let saveT = null, saveMsg = '';
const EDSEQ = { n: 0, saving: 0 };
function commit(msg) {
  if (layLocked()) { lockedMsg(); hist = hist.filter(h => h.lay !== U.active); reload('layouts').catch(() => { }); return; }
  if (U.live) {
    U.active = D.onWall; saveMsg = msg; EDSEQ.n++; EDSEQ.saving++;
    clearTimeout(saveT);
    const l = cur();
    saveT = setTimeout(() => api('PUT', '/api/layouts/' + l.id, { name: l.name, desc: l.desc, wins: l.wins }, { 'X-Change': encodeURIComponent(saveMsg) }).catch(fail).finally(() => { EDSEQ.saving = 0; }), 120);
  } else U.pending++;
  renderStrip(); renderTools();
}
const onWallNow = () => U.active === D.onWall && !(U.pending && !U.live);
function setStyle(el, w) { const W = WW(), H = HH(); el.style.left = w.x / W * 100 + '%'; el.style.top = w.y / H * 100 + '%'; el.style.width = w.w / W * 100 + '%'; el.style.height = w.h / H * 100 + '%'; }
function winHTML(w) {
  const s = src(w.src), ghost = onWallNow() && D.engine.connected;
  return `<div class="win${isSel(w.id) && selIds().length === 1 ? ' sel' : ''}${isSel(w.id) && selIds().length > 1 ? ' msel' : ''}${w.locked ? ' lk' : ''}${ghost ? ' ghost' : ''}${w.border ? ' bd' : ''}${w.blink ? ' blink' : ''}" data-w="${esc(w.id)}" style="z-index:${w.z + 1};--bc:${esc(w.bcol)}">${ghost ? '' : `<div class="fill" style="background:${s ? TCOL[s.type] : '#555'}cc">${esc(winName(w))}</div>`}${w.cap ? `<span class="cap lp-${esc(w.labelPos || 'tl')}">${esc(w.label || winName(w))}</span>` : ''}${w.aud ? `<span class="aud" title="Sound plays from this window">${ic('audio')}</span>` : ''}${w.locked ? '<span class="lock" title="Locked">&#128274;</span>' : ''}${w.group ? '<span class="grpm" title="In a group"></span>' : ''}${w.locked ? '' : '<i class="hd nw" data-h="nw"></i><i class="hd ne" data-h="ne"></i><i class="hd sw" data-h="sw"></i><i class="hd se" data-h="se"></i>'}</div>`;
}
const stateLabel = s => GENERATED.includes(s.type) ? 'Built in' : FILES.includes(s.type) && s.state === 'idle' ? 'Ready' : ({ playing: 'Live', connecting: 'Connecting', nosignal: 'No signal', error: 'Error', unsupported: 'Not available', paused: 'Paused', ended: 'Finished', idle: s.type === 'media' ? 'Ready' : 'Not on the wall' }[s.state] || s.state);
const stateClass = s => GENERATED.includes(s.type) || s.state === 'playing' || s.state === 'paused' || s.state === 'ended' || (s.state === 'idle' && FILES.includes(s.type)) ? '' : s.state === 'idle' ? 'off' : 'warn';
// ---------- 1.0 live previews in the source list ----------
// Each visible source's icon becomes a small live picture, refreshed every few seconds. The server limits how many
// sources that are not on a wall may be started for this (12), so a big controller is not made to decode everything.
const THUMBS = {};          // id -> object URL of the latest picture
let thumbBusy = false;
function thumbTile(s, big) {
  const u = U.thumbs !== false && THUMBS[s.id];
  return `<span class="tile lt${big ? ' xl' : ''}${u ? ' has' : ''}" data-th="${esc(s.id)}" style="background:${TCOL[s.type]}"${big ? ' title="Click for a bigger live picture"' : ''}>${u ? `<img src="${u}" alt="">` : ''}<b>${TSHORT[s.type]}</b></span>`;
}
// The zoom a web page is shown at now: what was just asked for (for a few seconds), otherwise what the wall reports
// in the source's status ("· zoom 125%"), otherwise its saved zoom.
const WZ = {};
const ZSTEPS = [25, 33, 50, 67, 75, 80, 90, 100, 110, 125, 150, 175, 200, 250, 300, 400];
function webZoom(s) {
  const w = WZ[s.id]; if (w && Date.now() - w.at < 6000) return w.z;
  const m = /zoom (\d+)%/.exec(s.fmt || ''); return m ? +m[1] : (s.zoom || 100);
}
function wzSel(s) {
  const z = webZoom(s), saved = s.zoom || 100, list = [...new Set([...ZSTEPS, z, saved])].sort((a, b) => a - b);
  return `<select class="wzsel" data-wz="${esc(s.id)}" title="Zoom of the page on the wall (saved: ${saved} %)" aria-label="Zoom">${list.map(v => `<option value="${v}"${v === z ? ' selected' : ''}>${v} %${v === saved ? ' (saved)' : ''}</option>`).join('')}</select>`;
}
function wzShow(id, z) {
  WZ[id] = { z, at: Date.now() };
  const s = src(id); if (!s) return;
  $$(`select[data-wz="${CSS.escape(id)}"]`).forEach(el => { el.outerHTML = wzSel(s); });
}
// Keep the shown zoom in step with the wall (another person, Telnet or a schedule may change it).
setInterval(() => $$('select[data-wz]').forEach(el => { if (document.activeElement === el) return; const s = src(el.dataset.wz); if (s && +el.value !== webZoom(s)) el.outerHTML = wzSel(s); }), 1500);
document.addEventListener('change', async e => {
  const el = e.target.closest('select[data-wz]'); if (!el) return;
  const id = el.dataset.wz, z = +el.value, s = src(id);
  try { await api('POST', `/api/sources/${encodeURIComponent(id)}/web`, { action: 'zoom', zoom: z }); wzShow(id, z); toast(`${s ? s.name : 'Web page'}: zoom ${z} %`); } catch (err) { fail(err); }
});
// 1.1 web page controls: the same row in the source preview, the bigger preview and a window's settings.
function webCtl(s) {
  if (s.type !== 'web' || !can(1)) return '';
  const b = (a, t, l) => `<button type="button" class="btn sm" data-web="${a}" data-id="${esc(s.id)}" title="${t}" aria-label="${t}">${l}</button>`;
  return `<div class="wctl"><div class="row vctl">${b('reload', 'Refresh', '⟳')}${b('hard', 'Hard refresh (clears the cache)', '⟳!')}${b('home', 'Back to its own address', '⌂')}${b('back', 'Back', '←')}${b('forward', 'Forward', '→')}</div>
  <div class="row vctl">${b('zoomout', 'Zoom out (10 %)', '−')}${wzSel(s)}${b('zoomin', 'Zoom in (10 %)', '+')}${s.reload ? '<i class="vsep"></i>' + b('pause', 'Pause auto-refresh', '❚❚') + b('resume', 'Resume auto-refresh', '▶') : ''}</div>
  <div class="row vctl">${b('top', 'Scroll to the top', '⤒')}${b('up', 'Scroll up', '↑')}${b('down', 'Scroll down', '↓')}${b('bottom', 'Scroll to the bottom', '⤓')}${b('fullvideo', 'Video full screen on or off (the biggest video on the page fills it)', '⛶')}${b('open', 'Show another address for now', 'Open…')}</div></div>`;
}
document.addEventListener('click', async e => {
  const v = e.target.closest('[data-web]'); if (!v) return;
  const id = v.dataset.id, s = src(id), a = v.dataset.web;
  const send = async (body, msg) => { try { await api('POST', `/api/sources/${encodeURIComponent(id)}/web`, body); toast(`${s ? s.name : 'Web page'}: ${msg}`); } catch (err) { fail(err); } };
  if (a === 'up' || a === 'down') return send({ action: 'scroll', dy: (a === 'up' ? -1 : 1) * Math.round((s?.height || 1080) * 0.8) }, a === 'up' ? 'scrolled up' : 'scrolled down');
  if (a === 'open') return modal('Show another address', `<p class="muted" style="margin:0 0 8px">Shown in this source until Home, a refresh of the saved address, or the next time the source starts. The saved address does not change.</p><label class="f"><span>Address</span><input type="url" id="wOpen" placeholder="https://" value="${esc(s?.addr || '')}"></label>`,
    async () => { await api('POST', `/api/sources/${encodeURIComponent(id)}/web`, { action: 'open', url: $('#wOpen').value.trim() }); toast('Showing the new address'); }, 'Show');
  if (a === 'zoomin' || a === 'zoomout') {
    const z = Math.max(25, Math.min(400, webZoom(s || { id }) + (a === 'zoomin' ? 10 : -10)));
    try { await api('POST', `/api/sources/${encodeURIComponent(id)}/web`, { action: 'zoom', zoom: z }); wzShow(id, z); toast(`${s ? s.name : 'Web page'}: zoom ${z} %`); } catch (err) { fail(err); }
    return;
  }
  send({ action: a }, v.getAttribute('aria-label').toLowerCase());
});
// Wall page: the source list; Sources page: the table. Only tiles that are on screen are refreshed.
// A bigger live picture of one source in a window, refreshed every second while it is open.
function bigPreview(id) {
  const s = D.sources.find(x => x.id === id); if (!s) return;
  modal(s.name, `<div class="pvpic big"><img id="bpImg" alt=""><span>${D.engine.connected ? 'Loading the picture…' : 'The wall engine is not connected'}</span></div>
    <div class="row"><span class="muted small">${esc(s.typeLabel)}${s.fmt ? ' · ' + esc(s.fmt) : ''}</span><span class="sp"></span>${s.type === 'media' && can(1) ? `<button type="button" class="btn sm" data-vid="restart" data-id="${esc(s.id)}" title="Play again from the start" aria-label="Restart">⟲</button><button type="button" class="btn sm" data-vid="pause" data-id="${esc(s.id)}" title="Pause" aria-label="Pause">❚❚</button><button type="button" class="btn sm" data-vid="play" data-id="${esc(s.id)}" title="Play" aria-label="Play">▶</button>` : ''}</div>${webCtl(s)}`, null);
  let busy = false;
  const tick = async () => {
    const im = $('#bpImg'); if (!im) return clearInterval(it); if (busy || document.hidden) return; busy = true;
    try {
      const res = await fetch(`/api/sources/${encodeURIComponent(id)}/picture?w=960`, { credentials: 'same-origin', cache: 'no-store' });
      if (res.status === 200 && $('#bpImg')) { const u = URL.createObjectURL(await res.blob()), o = im.dataset.u; im.src = u; im.dataset.u = u; im.parentElement.classList.add('has'); if (o) setTimeout(() => URL.revokeObjectURL(o), 2000); }
    } catch (e) { } finally { busy = false; }
  };
  const it = setInterval(tick, 1000); tick();
}
async function thumbTick() {
  if (thumbBusy || U.thumbs === false || !['wall', 'sources'].includes(U.page) || document.hidden || !D || !D.engine || !D.engine.connected) return;
  const box = U.page === 'wall' ? $('#srclist') : $('#view'); if (!box) return;
  const r0 = U.page === 'wall' ? box.getBoundingClientRect() : { top: 0, bottom: innerHeight };
  const ids = [...new Set($$('[data-th]', box).filter(el => { const r = el.getBoundingClientRect(); return r.bottom > r0.top - 40 && r.top < r0.bottom + 40; }).map(el => el.dataset.th))];
  thumbBusy = true;
  try {
    const q = ids.slice();
    await Promise.all([0, 1, 2].map(async () => {
      for (let id; (id = q.shift());) {
        try {
          const res = await fetch(`/api/sources/${encodeURIComponent(id)}/picture?w=160&thumb=1`, { credentials: 'same-origin', cache: 'no-store' });
          if (res.status !== 200 || !(res.headers.get('content-type') || '').startsWith('image/')) continue;
          const url = URL.createObjectURL(await res.blob()), old = THUMBS[id]; THUMBS[id] = url;
          $$(`[data-th="${CSS.escape(id)}"]`).forEach(t => { let im = t.querySelector('img'); if (!im) { im = document.createElement('img'); im.alt = ''; t.prepend(im); } im.src = url; t.classList.add('has'); });
          if (old) setTimeout(() => URL.revokeObjectURL(old), 2000);
        } catch (e) { }
      }
    }));
  } finally { thumbBusy = false; }
}
setInterval(thumbTick, 4000);
// The bigger live picture in the source preview box, every 1.5 s while the Wall page is open.
let pvBusy = false;
async function pvTick() {
  const im = $('#pvImg'); if (!im || pvBusy || document.hidden || !D.engine.connected) return;
  pvBusy = true; const id = U.pv;
  try {
    const res = await fetch(`/api/sources/${encodeURIComponent(id)}/picture?w=480`, { credentials: 'same-origin', cache: 'no-store' });
    if (res.status === 200 && U.pv === id && $('#pvImg')) { const u = URL.createObjectURL(await res.blob()), o = im.dataset.u; im.src = u; im.dataset.u = u; im.parentElement.classList.add('has'); if (o) setTimeout(() => URL.revokeObjectURL(o), 2000); }
  } catch (e) { } finally { pvBusy = false; }
}
setInterval(pvTick, 1500);

function srcItem(s) {
  const sub = s.type === 'hdmi' ? s.fmt || 'Capture input' : s.typeLabel + (s.fmt ? ' · ' + s.fmt : '');
  const st = { playing: '', connecting: 'reconnecting', nosignal: 'nosignal', error: 'reconnecting', unsupported: 'nosignal' }[s.state] ?? '';
  return `<div class="src${U.pv === s.id ? ' on' : ''}" draggable="true" data-pick="${esc(s.id)}" tabindex="0" title="Drag onto the wall, or double-click to put it in the emptiest display or grid cell">${thumbTile(s)}<div class="si"><b>${esc(s.name)}</b><span>${esc(s.folder ? s.folder + ' · ' + sub : sub)}</span></div>${favBtn(s.id)}${s.state !== 'idle' ? `<i class="sd ${st}"></i>` : ''}<button class="ic" data-act="addsrc" data-id="${esc(s.id)}" aria-label="Add ${esc(s.name)} to the wall">+</button></div>`;
}
function renderWall(v) {
  v.innerHTML = `<div class="wallpage">
  <section class="panel srcpanel" aria-label="Sources"><div class="pv" id="pv"></div>
    <div class="srchead"><div class="row" style="gap:8px;flex-wrap:nowrap"><input type="search" id="srcq" placeholder="Search ${D.sources.length} sources" aria-label="Search sources" style="flex:1;min-width:0"><label class="ck small" title="Show a small live picture of each source instead of its icon"><input type="checkbox" id="thOn"${U.thumbs === false ? '' : ' checked'}>Live</label></div><div class="chips" id="chips"></div></div>
    <div class="srclist" id="srclist"></div></section>
  <section class="center"><div class="tabs" id="tabs" role="tablist"></div><div class="tools" id="tools"></div>
    <div class="stage" id="stage"><div class="wall" id="vw"></div></div><div class="strip" id="strip"></div></section>
  <section class="panel props" id="props" aria-label="Properties"></section></div>`;
  renderPv(); renderChips(); renderSrcList(); refreshWall();
  $('#thOn').onchange = e => { U.thumbs = e.target.checked; saveUi(); renderSrcList(); if (U.thumbs) thumbTick(); };
  setTimeout(thumbTick, 300);
  $('#srcq').oninput = renderSrcList;
  stageRO = new ResizeObserver(fitWall); stageRO.observe($('#stage')); fitWall();
  const wl = $('#vw');
  wl.addEventListener('pointerdown', onDown); wl.addEventListener('dblclick', onDbl);
  wl.addEventListener('dragover', e => { e.preventDefault(); wl.classList.add('drop'); });
  wl.addEventListener('dragleave', () => wl.classList.remove('drop'));
  wl.addEventListener('drop', e => {
    e.preventDefault(); wl.classList.remove('drop');
    const id = e.dataTransfer.getData('text/plain'); if (!src(id)) return;
    const r = wl.getBoundingClientRect(), px = (e.clientX - r.left) / r.width * WW(), py = (e.clientY - r.top) / r.height * HH();
    addWin(id, Math.min(D.wall.cols - 1, Math.floor(px / D.wall.dw)), Math.min(D.wall.rows - 1, Math.floor(py / D.wall.dh)), [px, py]);
  });
  const sl = $('#srclist');
  sl.addEventListener('dragstart', e => { const it = e.target.closest('[data-pick]'); if (it) { e.dataTransfer.setData('text/plain', it.dataset.pick); e.dataTransfer.effectAllowed = 'copy'; } });
  sl.addEventListener('click', e => { if (e.target.closest('button')) return; const it = e.target.closest('[data-pick]'); if (it) { U.pv = it.dataset.pick; renderPv(); $$('.src').forEach(x => x.classList.toggle('on', x.dataset.pick === U.pv)); } });
  sl.addEventListener('dblclick', e => { if (e.target.closest('button')) return; const it = e.target.closest('[data-pick]'); if (it) addWin(it.dataset.pick); });
  sl.addEventListener('keydown', e => { const it = e.target.closest('[data-pick]'); if (it && (e.key === 'Enter' || e.key === ' ')) { e.preventDefault(); addWin(it.dataset.pick); } });
  snapTimer = setInterval(refreshSnap, 1000); refreshSnap();
}
function refreshWall() { renderTabs(); renderTools(); renderStage(); renderStrip(); renderProps(); }
function fitWall() {
  const st = $('#stage'), wl = $('#vw'); if (!st || !wl) return;
  const ar = WW() / HH(), b = st.getBoundingClientRect(), narrow = matchMedia('(max-width:760px)').matches, pad = narrow ? 20 : 28;
  let w = Math.min(b.width - pad, narrow ? Infinity : (b.height - pad) * ar); w = Math.max(120, w);
  wl.style.width = w + 'px'; wl.style.height = w / ar + 'px';
}
function refreshSnap() {
  const wl = $('#vw'); if (!wl || drag || document.hidden) return;
  let img = $('img.snap', wl);
  if (!onWallNow() || !D.engine.connected) { if (img) img.remove(); return; }
  const w = Math.min(1280, Math.round(wl.clientWidth * (devicePixelRatio || 1)));
  const next = new Image(); next.className = 'snap'; next.alt = '';
  next.onload = () => { const old = $('img.snap', wl); if (old) old.replaceWith(next); else wl.prepend(next); };
  next.src = `/api/engine/snapshot?w=${w}${U.wallId && U.wallId !== 'main' ? '&wall=' + encodeURIComponent(U.wallId) : ''}&t=${Date.now()}`;
}
function renderPv() {
  const s = src(U.pv) || D.sources[0]; if (!s) { $('#pv').innerHTML = '<p class="muted" style="margin:0">No sources yet.</p>'; return; }
  U.pv = s.id;
  const stl = stateLabel(s);
  // 1.1: while the pointer is over the preview of the same source, only its status changes, so its buttons stay
  // put under the mouse (a click must not land on a button that was just redrawn).
  const pvEl = $('#pv');
  if (pvEl && pvEl.matches(':hover') && $('#pvImg')?.dataset.id === s.id) {
    const pill = pvEl.querySelector('.pill'); if (pill) { pill.className = 'pill ' + stateClass(s); pill.textContent = stl; }
    return;
  }
  const keep = $('#pvImg') && $('#pvImg').dataset.id === s.id ? $('#pvImg').dataset.u : (THUMBS[s.id] || '');
  $('#pv').innerHTML = `<div class="pvbox"><div class="row"><span class="tile" style="background:${TCOL[s.type]}">${TSHORT[s.type]}</span><div class="pvmeta"><b>${esc(s.name)}</b><span>${esc(s.typeLabel)}</span></div></div>
    <div class="pvpic${keep ? ' has' : ''}"><img id="pvImg" data-id="${esc(s.id)}"${keep ? ` src="${keep}" data-u="${keep}"` : ''} alt=""><span>${D.engine.connected ? 'Loading the picture…' : 'The wall engine is not connected'}</span></div>
    ${s.type === 'media' && can(1) ? `<div class="row vctl"><button type="button" class="btn sm" data-vid="restart" data-id="${esc(s.id)}" title="Play again from the start" aria-label="Restart">⟲</button><button type="button" class="btn sm" data-vid="pause" data-id="${esc(s.id)}" title="Pause" aria-label="Pause">❚❚</button><button type="button" class="btn sm" data-vid="play" data-id="${esc(s.id)}" title="Play" aria-label="Play">▶</button><span class="muted small">${s.loop === false ? 'Plays once' : 'Loops'}</span></div>` : ''}${webCtl(s)}
    <dl class="kv"><dt>Address</dt><dd>${esc(FILES.includes(s.type) ? 'Media library' : s.type === 'desktop' ? deskLabel(s.addr) : s.type === 'sender' ? senderLabel(s) : s.addr)}</dd>${s.fmt ? `<dt>Format</dt><dd>${esc(s.fmt)}</dd>` : ''}</dl>
    ${s.type === 'document' ? docPager(s) : ''}<div class="row"><button class="btn sm pri" data-act="addsrc" data-id="${esc(s.id)}">Add to wall</button>${s.ptz && can(1) ? `<button class="btn sm" data-act="ptz" data-id="${esc(s.id)}">Camera</button>` : ''}${KVM_TYPES.includes(s.type) && can(1) ? `<button class="btn sm" data-act="kvm" data-id="${esc(s.id)}" title="Use your keyboard and mouse on this source">Control</button>` : ''}<span class="pill ${stateClass(s)}">${esc(stl)}</span></div></div>`;
}
function renderChips() {
  const fl = folderList(D.sources);
  // 10 Dec 2026: operator PCs, VNC and RDP together under PCs; the meeting room's own inputs only where a meeting room runs.
  if (!['All', '★', 'Inputs', 'Cameras', 'PCs', 'Web', 'Media', 'Overlays', 'Sharing', 'Test'].includes(U.filter) || (U.filter === 'Sharing' && !shareHere())) U.filter = 'All';
  $('#chips').innerHTML = ['All', '★', 'Inputs', 'Cameras', 'PCs', 'Web', 'Media', 'Overlays', ...(shareHere() ? ['Sharing'] : []), 'Test'].map(c => `<button class="chip${U.filter === c ? ' on' : ''}" data-act="chip" data-id="${c}"${c === '★' ? ' title="Favourites" aria-label="Favourites"' : ''}>${c}</button>`).join('') +
    (fl.length ? folderSel('srcFold', D.sources, U.srcFold || '').replace('<option value="*"', '<option hidden value="*"') : '');
  const fs = $('#srcFold'); if (fs) fs.onchange = () => { U.srcFold = fs.value; saveUi(); renderSrcList(); };
}
function renderSrcList() {
  const el = $('#srclist'); if (!el) return;
  const q = ($('#srcq')?.value || '').toLowerCase();
  const list = favFirst(D.sources.filter(s => (U.filter === 'All' || (U.filter === '★' ? isFav(s.id) : GROUP[s.type] === U.filter)) && inFolder(s, U.srcFold || '') && (!q || (s.name + ' ' + s.addr + ' ' + s.typeLabel + ' ' + (s.folder || '')).toLowerCase().includes(q))));
  el.innerHTML = list.length ? list.map(srcItem).join('') : `<p class="muted" style="padding:10px">${D.sources.length ? 'No sources match.' : 'No sources yet. Add them on the Sources page.'}</p>`;
}
function renderTabs() {
  const t = $('#tabs'); if (!t) return;
  t.innerHTML = favFirst(D.layouts).map(l => `<button class="tab${l.id === U.active ? ' on' : ''}" role="tab" aria-selected="${l.id === U.active}" data-act="tab" data-id="${esc(l.id)}"${l.folder ? ` title="${esc(l.folder)}"` : ''}>${l.id === D.onWall ? '<i class="ow" title="On the wall now"></i>' : ''}${isFav(l.id) ? '<span class="tfav">★</span>' : ''}${esc(l.name)}${l.locked ? ' 🔒' : ''}</button>`).join('') + (can(2) ? `<button class="tab" data-act="newlay">+ New layout</button>` : '');
}
// 1.4 control room: who controls this wall. A wall someone has taken can only be changed by them (or after a takeover).
const wallOwner = () => (D.owners || []).find(o => o.wall === (U.wallId || 'main'));
function ownChip() {
  if (!can(1) || !D.meKey) return '';
  const o = wallOwner(), t = o ? new Date(o.since).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' }) : '';
  if (!o) return '<button class="btn sm" data-act="owntake" title="Others cannot change this wall until you release it or hand it over">Take control</button>';
  if (o.mine) return `<span class="ownchip mine" title="Since ${t}${o.note ? ' · ' + esc(o.note) : ''}. Released after ${D.control?.idleMin || 0} minutes without use.">You control this wall</span><button class="btn sm" data-act="ownhand">Hand over…</button><button class="btn sm" data-act="ownrel">Release</button>`;
  return `<span class="ownchip other" title="${o.note ? esc(o.note) + ' · ' : ''}since ${t}">🔒 ${esc(o.name)} controls this wall</span>${o.canTakeOver ? '<button class="btn sm" data-act="owntakeover">Take over…</button>' : ''}`;
}
async function ownDo(action, body = {}) {
  try { await api('POST', `/api/walls/${encodeURIComponent(U.wallId || 'main')}/control`, { action, ...body }); await reload(); } catch (e) { toast(e.message, "bad"); }
}
function renderTools() {
  const t = $('#tools'); if (!t) return;
  const dirty = U.pending || U.active !== D.onWall;
  t.innerHTML = `<button class="btn sm" data-act="undo" title="Undo (Ctrl+Z)" ${hist.some(h => h.lay === U.active) ? '' : 'disabled'}>Undo</button><button class="btn sm" data-act="redo" title="Redo (Ctrl+Y)" ${fut.some(h => h.lay === U.active) ? '' : 'disabled'}>Redo</button>
  <select id="snap" aria-label="Snap to grid">${[['off', 'Snap off'], ['display', 'Snap to displays'], ['half', 'Snap to halves'], ['quarter', 'Snap to quarters'], ...(U.grid ? [['grid', 'Snap to ' + gridName(U.grid)]] : [])].map(([k, l]) => `<option value="${k}"${U.snap === k ? ' selected' : ''}>${l}</option>`).join('')}</select>
  <button class="btn sm" data-act="wallmsg" title="Show a message across the wall (emergency, warning or information)">Message…</button><button class="btn sm" data-act="gridm" title="Split the wall or each display into a grid, and fill it with sources">Grid…</button><button class="btn sm" data-act="clear">Clear wall</button>${can(2) ? '<button class="btn sm" data-act="saveas">Save as…</button>' : ''}<span class="sp"></span>
  ${ownChip()}<label class="sw" title="Live sends every change to the wall at once"><input type="checkbox" id="live"${U.live ? ' checked' : ''}>${U.live ? 'Live' : 'Preview'}</label>
  ${U.live ? '' : `<button class="btn sm pri" data-act="take" ${dirty ? '' : 'disabled'}>Take to wall${U.pending ? ' (' + U.pending + ')' : ''}</button>`}`;
  $('#snap').onchange = e => { U.snap = e.target.value; saveUi(); renderStage(); };
  $('#live').onchange = e => { U.live = e.target.checked; saveUi(); if (U.live && (U.pending || U.active !== D.onWall)) ACT.take(); else { refreshWall(); refreshSnap(); } };
}
function renderStage() {
  const wl = $('#vw'); if (!wl) return;
  const { cols, rows } = D.wall; let g = '';
  for (let i = 1; i < cols; i++) g += `<div class="gl" style="left:calc(${i / cols * 100}% - 1px);top:0;bottom:0;width:2px"></div>`;
  for (let i = 1; i < rows; i++) g += `<div class="gl" style="top:calc(${i / rows * 100}% - 1px);left:0;right:0;height:2px"></div>`;
  g += gridLines();
  for (let r = 0; r < rows; r++) for (let c = 0; c < cols; c++) g += `<div class="dcell" style="left:${c / cols * 100}%;top:${r / rows * 100}%;width:${100 / cols}%;height:${100 / rows}%"><span class="dl">${r * cols + c + 1}</span></div>`;
  const img = $('img.snap', wl);
  wl.style.background = D.wall.bg;
  wl.innerHTML = g + cur().wins.map(winHTML).join('') + (D.engine.connected ? '' : '<div class="restart">The wall engine is not connected.<br>Layouts can still be edited.</div>');
  if (img && onWallNow()) wl.prepend(img);
  $$('.win', wl).forEach(el => setStyle(el, cur().wins.find(w => w.id === el.dataset.w)));
  const st = $('#stage'); $('.badge', st)?.remove();
  if (!U.live && (U.pending || U.active !== D.onWall)) { const b = document.createElement('div'); b.className = 'badge'; b.textContent = 'Preview: not on the wall yet'; st.append(b); }
}
function renderStrip() {
  const s = $('#strip'); if (!s) return;
  const l = cur(), ow = lay(D.onWall);
  s.innerHTML = `<span>On the wall: <b>${esc(ow ? ow.name : 'Nothing')}</b></span><span>Editing <b>${esc(l.name)}</b> · ${l.wins.length} window${l.wins.length === 1 ? '' : 's'}</span><span>${D.wall.cols}×${D.wall.rows} displays · ${WW()}×${HH()} px</span><span>${U.live ? 'Changes go live immediately' : 'Preview mode: press Take to send'}</span>`;
}
function select(id, add) {
  if (!id) { U.sel = null; U.msel = []; }
  else if (add) { const cur0 = selIds(), g = withGroups([id]); U.msel = cur0.includes(id) ? cur0.filter(x => !g.includes(x)) : [...new Set([...cur0, ...g])]; U.sel = U.msel.includes(id) ? id : U.msel.at(-1) || null; }
  else { U.msel = withGroups([id]); U.sel = id; }
  if (U.msel.length <= 1) U.msel = [];
  const ids = selIds();
  $$('#vw .win').forEach(el => { el.classList.toggle('sel', ids.length === 1 && ids.includes(el.dataset.w)); el.classList.toggle('msel', ids.length > 1 && ids.includes(el.dataset.w)); });
  renderProps(); renderTools();
}
document.addEventListener('focusout', () => setTimeout(() => { if (U.redrawLater && !document.activeElement?.matches('select,textarea,input')) { U.redrawLater = false; render(); } }, 0));
// 1.2 picture controls per window.
const PIC = [['bright', 'Brightness', -100, 100], ['contrast', 'Contrast', -100, 100], ['sat', 'Saturation', -100, 100], ['hue', 'Hue', -180, 180],
  ['temp', 'Colour temperature', -100, 100], ['gamma', 'Gamma', 20, 300], ['sharp', 'Sharpness', 0, 100]];
const picVal = (k, v) => k === 'gamma' ? (v / 100).toFixed(2) : k === 'hue' ? v + '°' : k === 'temp' ? (v > 0 ? 'warmer ' + v : v < 0 ? 'cooler ' + -v : '0') : (v > 0 && k !== 'sharp' ? '+' + v : '' + v);
function picGroup(w) {
  const changed = PIC.some(([k]) => k === 'gamma' ? (w.gamma ?? 1) !== 1 : (w[k] || 0) !== 0) || !!w.key;
  return `<details class="grp pic"${changed ? ' open' : ''}><summary><h4 style="display:inline">Picture${changed ? ' <span class="pill">Adjusted</span>' : ''}</h4></summary>
  ${PIC.map(([k, lb, lo, hi]) => { const v = k === 'gamma' ? Math.round((w.gamma ?? 1) * 100) : (w[k] || 0); return `<label class="f"><span>${lb} <b id="pqv_${k}">${picVal(k, v)}</b></span><input type="range" id="pq_${k}" min="${lo}" max="${hi}" step="1" value="${v}"></label>`; }).join('')}
  <label class="ck"><input type="checkbox" id="pqKey"${w.key ? ' checked' : ''}>Colour key (green screen): this colour becomes see-through</label>
  <div class="row"><input type="color" id="pqKc" value="${esc(w.key || '#00ff00')}" aria-label="Key colour" style="width:60px"><label class="f" style="flex:1"><span>Tolerance <b id="pqKtv">${w.keyTol ?? 20}</b></span><input type="range" id="pqKt" min="0" max="100" value="${w.keyTol ?? 20}"></label></div>
  <div class="row"><button type="button" class="btn sm" id="pqReset">Back to normal</button></div></details>`;
}
function renderProps(force) {
  const p = $('#props'); if (!p) return;
  // 1.1: never rebuild the panel under someone who is choosing in a list or typing in it (it would close the list);
  // it is redrawn as soon as they leave the field.
  const ae = document.activeElement;
  if (!force && ae && p.contains(ae) && ae.matches('select,input:not([type=checkbox]):not([type=radio]):not([type=button]),textarea')) {
    if (!p.dataset.later) { p.dataset.later = '1'; ae.addEventListener('blur', () => { delete p.dataset.later; setTimeout(() => renderProps(), 0); }, { once: true }); }
    return;
  }
  const l = cur(); let w = l.wins.find(x => x.id === U.sel);
  // The layout may have been reloaded since this panel was drawn: always change the window as it is now.
  const fresh = () => { const f = cur().wins.find(x => x.id === (w && w.id)); if (f) w = f; return w; };
  if (selIds().length > 1) {
    const ws = selWins(), locked = ws.every(x => x.locked), grouped = ws.length > 1 && ws.every(x => x.group && x.group === ws[0].group);
    const ib = (act, id, title, svg) => `<button class="btn sm ico" data-act="${act}" data-id="${id}" title="${title}" aria-label="${title}">${svg}</button>`;
    const sv = d => `<svg viewBox="0 0 20 20" width="18" height="18" fill="none" stroke="currentColor" stroke-width="1.6">${d}</svg>`;
    p.innerHTML = `<h3>${ws.length} windows <button class="btn sm" data-act="desel">Done</button></h3>
    <div class="grp"><h4>Line up</h4><div class="row tight">${ib('align', 'left', 'Align left edges', sv('<path d="M3 2v16"/><rect x="5" y="5" width="10" height="3"/><rect x="5" y="12" width="6" height="3"/>'))}${ib('align', 'center', 'Align centres across', sv('<path d="M10 2v16"/><rect x="4" y="5" width="12" height="3"/><rect x="6" y="12" width="8" height="3"/>'))}${ib('align', 'right', 'Align right edges', sv('<path d="M17 2v16"/><rect x="5" y="5" width="10" height="3"/><rect x="9" y="12" width="6" height="3"/>'))}
      ${ib('align', 'top', 'Align top edges', sv('<path d="M2 3h16"/><rect x="5" y="5" width="3" height="10"/><rect x="12" y="5" width="3" height="6"/>'))}${ib('align', 'middle', 'Align middles', sv('<path d="M2 10h16"/><rect x="5" y="4" width="3" height="12"/><rect x="12" y="6" width="3" height="8"/>'))}${ib('align', 'bottom', 'Align bottom edges', sv('<path d="M2 17h16"/><rect x="5" y="5" width="3" height="10"/><rect x="12" y="9" width="3" height="6"/>'))}</div>
      <div class="row tight">${ib('dist', 'h', 'Space evenly across', sv('<path d="M2 3v14M18 3v14"/><rect x="5" y="6" width="3" height="8"/><rect x="12" y="6" width="3" height="8"/>'))}${ib('dist', 'v', 'Space evenly down', sv('<path d="M3 2h14M3 18h14"/><rect x="6" y="5" width="8" height="3"/><rect x="6" y="12" width="8" height="3"/>'))}
      <button class="btn sm" data-act="samesize" data-id="wh" title="Give every selected window the size of ${esc(w ? winName(w) : '')}">Same size</button></div>
      <p class="muted small" style="margin:4px 0 0">Same size copies the size of the window you clicked last${w ? `: <b>${esc(winName(w))}</b>` : ''}.</p></div>
    <div class="grp"><h4>Together</h4><div class="row">${grouped ? '<button class="btn sm" data-act="ungroup">Ungroup</button>' : '<button class="btn sm" data-act="group">Group</button>'}${locked ? '<button class="btn sm" data-act="unlock">Unlock</button>' : '<button class="btn sm" data-act="lock">Lock</button>'}<button class="btn sm" data-act="dupwins">Duplicate</button><button class="btn sm" data-act="copywins">Copy</button><button class="btn sm dan" data-act="delwin">Remove</button></div></div>
    <div class="grp"><h4>Selected</h4><div class="wl">${[...ws].sort((a, b) => b.z - a.z).map(x => { const s = src(x.src); return `<button data-act="selwin" data-id="${esc(x.id)}"><i style="background:${s ? TCOL[s.type] : '#777'}"></i>${esc(winName(x))}${x.locked ? ' &#128274;' : ''}</button>`; }).join('')}</div></div>
    ${edKeys()}`;
    return;
  }
  if (!w) {
    p.innerHTML = `<h3>Layout${l.locked ? ' 🔒' : ''}</h3>${l.locked ? `<p class="muted small" style="margin:0 0 8px">${can(3) ? 'Locked: only administrators can change it. Unlock it on the Layouts page.' : 'Locked: you can put it on the wall, but not change it.'}</p>` : ''}<div class="grp"><label class="f"><span>Name</span><input type="text" id="pLn" value="${esc(l.name)}"${can(2) ? '' : ' disabled'}></label><label class="f"><span>Description</span><input type="text" id="pLd" value="${esc(l.desc || '')}"${can(2) ? '' : ' disabled'}></label>
    <div class="g2"><label class="f"><span>Background</span><select id="pLb"${can(2) ? '' : ' disabled'}><option value="">Wall colour</option><option value="c"${l.bg ? ' selected' : ''}>Own colour</option></select></label><label class="f"><span>Colour</span><input type="color" id="pLc" value="${esc(l.bg || D.wall.bg)}"${can(2) && l.bg ? '' : ' disabled'}></label></div>
    <label class="f"><span>Background picture</span><select id="pLi"${can(2) ? '' : ' disabled'}><option value="">None</option>${D.sources.filter(x => x.type === 'image').map(x => `<option value="${esc(x.id)}"${x.id === l.bgImage ? ' selected' : ''}>${esc(x.name)}</option>`).join('')}</select></label></div>
    <div class="grp"><h4>Windows, top layer first</h4><div class="wl">${[...l.wins].sort((a, b) => b.z - a.z).map(x => { const s = src(x.src); return `<button data-act="selwin" data-id="${esc(x.id)}"><i style="background:${s ? TCOL[s.type] : '#777'}"></i>${esc(winName(x))}<span class="muted" style="margin-left:auto">${Math.round(x.w)}×${Math.round(x.h)}</span></button>`; }).join('') || '<span class="muted">Empty. Drag a source onto the wall, or press + on a source.</span>'}</div></div>
    ${edKeys()}`;
    const ln = $('#pLn'), ld = $('#pLd');
    const saveMeta = () => api('PUT', '/api/layouts/' + l.id, { name: ln.value.trim() || l.name, desc: ld.value, wins: l.wins, bg: $('#pLb').value ? $('#pLc').value : '', bgImage: $('#pLi').value || null }, { 'X-Change': encodeURIComponent('Changed layout details or background') }).catch(fail);
    ln.onchange = saveMeta; ld.onchange = saveMeta; $('#pLc').onchange = saveMeta; $('#pLi').onchange = saveMeta;
    $('#pLb').onchange = () => { $('#pLc').disabled = !$('#pLb').value; saveMeta(); };
    return;
  }
  p.innerHTML = `<h3>Window <button class="btn sm" data-act="desel">Done</button></h3>
  <div class="grp"><label class="f"><span>Source</span><select id="pSrc"${src(w.src)?.locked ? ' disabled title="You do not have access to this source"' : ''}>${(src(w.src)?.locked ? [src(w.src)] : []).concat(D.sources).map(o => `<option value="${esc(o.id)}"${o.id === w.src ? ' selected' : ''}>${esc(o.name)} · ${esc(o.typeLabel)}</option>`).join('')}</select></label>
  <div class="g2">${[['pX', 'X', w.x], ['pY', 'Y', w.y], ['pW', 'Width', w.w], ['pH', 'Height', w.h]].map(([id, lb, val]) => `<label class="f"><span>${lb}</span><input type="number" id="${id}" value="${Math.round(val)}" step="10"></label>`).join('')}</div>
  <div class="row">${gridOn() ? `<button class="btn sm" data-act="fitgrid"${w.locked ? ' disabled' : ''}>Fit to grid cells</button>` : ''}<button class="btn sm" data-act="fitcell"${w.locked ? ' disabled' : ''}>Fit to display</button><button class="btn sm" data-act="fitwall"${w.locked ? ' disabled' : ''}>Full wall</button>${prevOf(w) ? `<button class="btn sm" data-act="fitback"${w.locked ? ' disabled' : ''} title="Put the window back where it was before it was enlarged">Back to previous size</button>` : ''}</div>
  <div class="row"><label class="ck"><input type="checkbox" id="pLk"${w.locked ? ' checked' : ''}>Locked (cannot be moved, resized or removed)</label></div>${w.group ? '<div class="row"><span class="muted small">In a group: moves with its group.</span><button class="btn sm" data-act="ungroup">Ungroup</button></div>' : ''}</div>
${src(w.src)?.type === 'web' && can(1) ? `<div class="grp"><h4>Web page</h4>${webCtl(src(w.src))}<p class="muted small" style="margin:0">${esc(src(w.src).fmt || '')}</p></div>` : ''}
  <div class="grp"><h4>Layer</h4><div class="row"><button class="btn sm" data-act="z" data-id="front">To front</button><button class="btn sm" data-act="z" data-id="up">Forward</button><button class="btn sm" data-act="z" data-id="down">Backward</button><button class="btn sm" data-act="z" data-id="back">To back</button></div></div>
  <div class="grp"><h4>Appearance</h4><label class="f"><span>Picture shape</span><select id="pFit">${[['stretch', 'Stretch to the window'], ['fit', 'Fit, keep shape (bars)'], ['fill', 'Fill, keep shape (crop)']].map(([k, lb]) => `<option value="${k}"${(w.fit || 'stretch') === k ? ' selected' : ''}>${lb}</option>`).join('')}</select></label>
  <div class="f"><span>Rotation, degrees clockwise</span><div class="rotrow"><input type="range" id="pRotR" min="0" max="359" step="1" value="${w.rotate || 0}" aria-label="Rotation"><input type="number" id="pRot" min="0" max="359" step="1" value="${w.rotate || 0}" aria-label="Rotation in degrees"><span class="rotq">${[0, 90, 180, 270].map(d => `<button type="button" class="btn sm${(w.rotate || 0) === d ? ' pri' : ''}" data-rot="${d}">${d}°</button>`).join('')}</span></div></div>
  <div class="row"><label class="ck"><input type="checkbox" id="pFh"${w.flipH ? ' checked' : ''}>Mirror left-right</label><label class="ck"><input type="checkbox" id="pFv"${w.flipV ? ' checked' : ''}>Upside down</label></div>
  <label class="f"><span>Opacity <b id="pOv">${w.opacity ?? 100}%</b></span><input type="range" id="pOp" min="5" max="100" step="5" value="${w.opacity ?? 100}"></label></div>
  ${['pattern', 'clock', 'ticker'].includes(src(w.src)?.type) ? '' : picGroup(w)}
  <div class="grp"><h4>Label</h4><label class="ck"><input type="checkbox" id="pCap"${w.cap ? ' checked' : ''}>Show a label on the wall</label>
  <label class="f"><span>Text (empty = the source's name)</span><input type="text" id="pLt" maxlength="80" value="${esc(w.label || '')}" placeholder="${esc(src(w.src)?.name || '')}"></label>
  <label class="f"><span>Position</span><select id="pLp">${LABEL_POS.map(([k, lb]) => `<option value="${k}"${(w.labelPos || 'tl') === k ? ' selected' : ''}>${lb}</option>`).join('')}</select></label></div>
  <div class="grp"><h4>Border</h4><div class="row"><label class="ck"><input type="checkbox" id="pBd"${w.border ? ' checked' : ''}>Border</label><input type="color" id="pBc" value="${esc(w.bcol)}" aria-label="Border colour"></div>
  <label class="f"><span>Width, pixels (0 = automatic)</span><input type="number" id="pBw" min="0" max="60" value="${w.borderW || 0}"></label>
  <label class="ck"><input type="checkbox" id="pBl"${w.blink ? ' checked' : ''}>Flash the border (alarm)</label></div>
  <div class="grp"><h4>Sound</h4><label class="ck"><input type="checkbox" id="pAud"${w.aud ? ' checked' : ''}>Play this window's sound on the wall</label>
    <label class="f"><span>This window's level <b id="pVolV">${w.vol ?? 100}%</b></span><input type="range" id="pVol" min="0" max="100" step="1" value="${w.vol ?? 100}"${w.aud ? '' : ' disabled'}></label>
    <label class="f"><span>Wall volume <b id="pMVolV">${D.settings?.masterVolume ?? 80}%</b>${D.settings?.masterMute ? ' <span class="tbad">(muted)</span>' : ''}</span><input type="range" id="pMVol" min="0" max="100" step="1" value="${D.settings?.masterVolume ?? 80}"></label>${src(w.src)?.type === 'stream' && /^rtsps?:/i.test(src(w.src).addr) ? '<span class="muted" style="font-size:12.5px">RTSP cameras play without sound.</span>' : ''}</div>
  <div class="grp"><h4>Crop and zoom</h4><div class="row"><span class="muted">${esc(cropText(w.crop))}</span><span class="sp"></span><button class="btn sm" data-act="cropwin">Crop and zoom…</button>${w.crop.some(v => v > 0) ? '<button class="btn sm" data-act="cropreset">Whole picture</button>' : ''}</div></div>
  ${src(w.src)?.type === 'document' ? `<div class="grp"><h4>Document</h4>${docPager(src(w.src))}</div>` : ''}${src(w.src)?.ptz && can(1) ? `<button class="btn" data-act="ptz" data-id="${esc(w.src)}">Move this camera</button>` : ''}${KVM_TYPES.includes(src(w.src)?.type) ? `<button class="btn" data-act="kvm" data-id="${esc(w.src)}">Control this source</button>` : ''}<button class="btn dan" data-act="delwin">Remove window</button>`;
  const upd = (fn, msg) => { fresh(); pushHist(); fn(); const el = $(`#vw .win[data-w="${CSS.escape(w.id)}"]`); if (el) { el.outerHTML = winHTML(w); setStyle($(`#vw .win[data-w="${CSS.escape(w.id)}"]`), w); } commit(msg); };
  $('#pSrc').onchange = e => upd(() => w.src = e.target.value, `Switched window to ${src(e.target.value).name}`);
  ['pX', 'pY', 'pW', 'pH'].forEach(id => $('#' + id).onchange = e => upd(() => { w[{ pX: 'x', pY: 'y', pW: 'w', pH: 'h' }[id]] = +e.target.value || 0; clampWin(w); }, `Set position of ${winName(w)}`));
  $('#pCap').onchange = e => upd(() => w.cap = e.target.checked, `Caption ${e.target.checked ? 'on' : 'off'} for ${winName(w)}`);
  $('#pBd').onchange = e => upd(() => w.border = e.target.checked, `Border ${e.target.checked ? 'on' : 'off'} for ${winName(w)}`);
  $('#pBc').onchange = e => upd(() => { w.bcol = e.target.value; w.border = true; }, `Border colour for ${winName(w)}`);
  $('#pBw').onchange = e => upd(() => { w.borderW = Math.max(0, Math.min(60, +e.target.value || 0)); w.border = true; }, `Border width for ${winName(w)}`);
  $('#pBl').onchange = e => upd(() => { w.blink = e.target.checked; if (w.blink) w.border = true; }, `Flashing border ${e.target.checked ? 'on' : 'off'} for ${winName(w)}`);
  $('#pLt').onchange = e => upd(() => { w.label = e.target.value.trim().slice(0, 80); if (w.label) w.cap = true; }, `Label of ${winName(w)}: ${e.target.value.trim() || 'source name'}`);
  $('#pLp').onchange = e => upd(() => { w.labelPos = e.target.value; w.cap = true; }, `Label position of ${winName(w)}`);
  $('#pFit').onchange = e => upd(() => w.fit = e.target.value, `Picture shape of ${winName(w)}: ${e.target.value}`);
  // 10 Dec 2026 (note 1): any angle: a slider and a number for the exact value, and buttons for the usual quarter turns.
  const setRot = v => { v = ((Math.round(+v || 0) % 360) + 360) % 360; $('#pRot').value = v; $('#pRotR').value = v; upd(() => w.rotate = v, `Rotated ${winName(w)} ${v}°`); };
  $('#pRot').onchange = e => setRot(e.target.value);
  $('#pRotR').oninput = e => { $('#pRot').value = e.target.value; };
  $('#pRotR').onchange = e => setRot(e.target.value);
  $$('[data-rot]').forEach(b => b.onclick = () => setRot(b.dataset.rot));
  $('#pFh').onchange = e => upd(() => w.flipH = e.target.checked, `${e.target.checked ? 'Mirrored' : 'Unmirrored'} ${winName(w)}`);
  $('#pFv').onchange = e => upd(() => w.flipV = e.target.checked, `${winName(w)} ${e.target.checked ? 'upside down' : 'the right way up'}`);
  $('#pLk').onchange = e => { fresh(); pushHist(); w.locked = e.target.checked; renderStage(); renderProps(); commit(`${w.locked ? 'Locked' : 'Unlocked'} ${winName(w)}`); };
  ['pX', 'pY', 'pW', 'pH'].forEach(id => { if (w.locked) $('#' + id).disabled = true; });
  $('#pOp').oninput = e => { $('#pOv').textContent = e.target.value + '%'; };
  // 1.2 picture controls: the value shows while dragging; the wall changes when the slider is let go.
  if ($('#pqKey')) PIC.forEach(([k, lb]) => { const el = $('#pq_' + k); if (!el) return; el.oninput = () => { $('#pqv_' + k).textContent = picVal(k, +el.value); }; el.onchange = () => upd(() => w[k] = k === 'gamma' ? +el.value / 100 : +el.value, `${lb} of ${winName(w)}: ${picVal(k, +el.value)}`); });
  if ($('#pqKey')) $('#pqKey').onchange = e => upd(() => w.key = e.target.checked ? $('#pqKc').value : null, `${e.target.checked ? 'Colour key on' : 'Colour key off'} for ${winName(w)}`);
  if ($('#pqKey')) $('#pqKc').onchange = e => { if ($('#pqKey').checked) upd(() => w.key = e.target.value, `Key colour of ${winName(w)}: ${e.target.value}`); };
  if ($('#pqKey')) $('#pqKt').oninput = e => { $('#pqKtv').textContent = e.target.value; };
  if ($('#pqKey')) $('#pqKt').onchange = e => upd(() => w.keyTol = +e.target.value, `Key tolerance of ${winName(w)}: ${e.target.value}`);
  if ($('#pqKey')) $('#pqReset').onclick = () => upd(() => { w.bright = w.contrast = w.sat = w.hue = w.temp = w.sharp = 0; w.gamma = 1; w.key = null; }, `Picture of ${winName(w)} back to normal`);
  $('#pOp').onchange = e => upd(() => w.opacity = +e.target.value, `Opacity of ${winName(w)}: ${e.target.value}%`);
  $('#pAud').onchange = e => upd(() => w.aud = e.target.checked, `Sound ${e.target.checked ? 'on' : 'off'} for ${winName(w)}`);
  $('#pVol').oninput = e => { $('#pVolV').textContent = e.target.value + '%'; };
  $('#pVol').onchange = e => upd(() => w.vol = +e.target.value, `Sound level of ${winName(w)}: ${e.target.value}%`);
  $('#pMVol').oninput = e => { $('#pMVolV').textContent = e.target.value + '%'; };
  $('#pMVol').onchange = async e => { try { await api('PUT', '/api/audio', { volume: +e.target.value }); } catch (err) { fail(err); } };
}
const edKeys = () => `<details class="kbd"><summary><b style="color:var(--ink)">Shortcuts</b></summary>Drag to move, corners to resize; <kbd>Shift</kbd> keeps the shape. Windows line up with each other and the displays; hold <kbd>Alt</kbd> to place freely.<br>
  Double-click a window to fill the grid cells it covers (when a grid is set), again for its display, again for the full wall. Double-click an input to put it in the emptiest display or grid cell. <kbd>Shift</kbd>/<kbd>Ctrl</kbd>+click or drag on the empty wall selects several.<br>
  <kbd>Ctrl</kbd>+<kbd>Z</kbd> undo · <kbd>Ctrl</kbd>+<kbd>Y</kbd> redo · <kbd>Ctrl</kbd>+<kbd>C</kbd>/<kbd>V</kbd> copy and paste (also into another layout) · <kbd>Ctrl</kbd>+<kbd>D</kbd> duplicate · <kbd>Ctrl</kbd>+<kbd>A</kbd> select all · <kbd>Ctrl</kbd>+<kbd>G</kbd> group (<kbd>Shift</kbd> ungroup) · <kbd>Ctrl</kbd>+<kbd>L</kbd> lock · <kbd>Delete</kbd> remove · arrows nudge 10 px, <kbd>Shift</kbd> 100 px</details>`;
function clampWin(w) { const W = WW(), H = HH(); w.w = Math.max(160, Math.min(W, w.w)); w.h = Math.max(90, Math.min(H, w.h)); w.x = Math.max(0, Math.min(W - w.w, w.x)); w.y = Math.max(0, Math.min(H - w.h, w.y)); }
function step() {
  const d = D.wall, g = U.grid;
  if (U.snap === 'grid' && g) return g.scope === 'wall' ? [WW() / g.c, HH() / g.r] : [d.dw / g.c, d.dh / g.r];
  return U.snap === 'off' ? null : U.snap === 'display' ? [d.dw, d.dh] : U.snap === 'half' ? [d.dw / 2, d.dh / 2] : [d.dw / 4, d.dh / 4];
}
const gridName = g => g.scope === 'wall' ? `${g.c}×${g.r} grid over the wall` : `${g.c}×${g.r} grid in ${g.disp ? 'display ' + g.disp : 'each display'}`;
// Cells of a grid, in wall pixels: display by display (left to right, top to bottom), then cell by cell.
function gridCells(g) {
  const { dw, dh, cols, rows } = D.wall, out = [];
  if (g.scope === 'wall') { const cw = WW() / g.c, ch = HH() / g.r; for (let r = 0; r < g.r; r++) for (let c = 0; c < g.c; c++) out.push({ x: c * cw, y: r * ch, w: cw, h: ch }); return out; }
  const disps = g.disp ? [g.disp - 1] : Array.from({ length: cols * rows }, (_, i) => i);
  disps.forEach(i => { const ox = (i % cols) * dw, oy = Math.floor(i / cols) * dh; for (let r = 0; r < g.r; r++) for (let c = 0; c < g.c; c++) out.push({ x: ox + c * dw / g.c, y: oy + r * dh / g.r, w: dw / g.c, h: dh / g.r }); });
  return out;
}
function gridLines() {
  const g = U.grid; if (!g) return '';
  const W = WW(), H = HH(), { dw, dh, cols, rows } = D.wall; let h = '';
  const v = x => h += `<div class="gg" style="left:${x / W * 100}%;top:0;bottom:0;width:0;border-left-width:1px"></div>`;
  const hz = y => h += `<div class="gg" style="top:${y / H * 100}%;left:0;right:0;height:0;border-top-width:1px"></div>`;
  if (g.scope === 'wall') { for (let i = 1; i < g.c; i++) v(i * W / g.c); for (let i = 1; i < g.r; i++) hz(i * H / g.r); return h; }
  const disps = g.disp ? [g.disp - 1] : Array.from({ length: cols * rows }, (_, i) => i);
  disps.forEach(i => { const ox = (i % cols) * dw, oy = Math.floor(i / cols) * dh;
    for (let c = 1; c < g.c; c++) h += `<div class="gg" style="left:${(ox + c * dw / g.c) / W * 100}%;top:${oy / H * 100}%;height:${dh / H * 100}%;width:0;border-left-width:1px"></div>`;
    for (let r = 1; r < g.r; r++) h += `<div class="gg" style="top:${(oy + r * dh / g.r) / H * 100}%;left:${ox / W * 100}%;width:${dw / W * 100}%;height:0;border-top-width:1px"></div>`; });
  return h;
}
function gridModal() {
  if (U.page !== 'wall') go('wall');
  const g = U.grid || { scope: 'display', c: 2, r: 2, disp: 0 }, n = D.wall.cols * D.wall.rows, order = [];
  const pickable = D.sources;
  modal('Grid', `<p class="muted" style="margin:0">Split the whole wall, every display or one display into a grid. Windows snap to its lines, and you can fill it with sources in one step. Use it again on another display to mix grids.</p>
  <div class="g2"><label class="f"><span>Grid over</span><select id="gS"><option value="display"${g.scope !== 'wall' ? ' selected' : ''}>Displays</option><option value="wall"${g.scope === 'wall' ? ' selected' : ''}>The whole wall</option></select></label>
  <label class="f"><span>Which displays</span><select id="gD"><option value="0">All displays</option>${Array.from({ length: n }, (_, i) => `<option value="${i + 1}"${g.disp === i + 1 ? ' selected' : ''}>Display ${i + 1}</option>`).join('')}</select></label>
  <label class="f"><span>Columns</span><input type="number" id="gC" min="1" max="8" value="${g.c}"></label><label class="f"><span>Rows</span><input type="number" id="gR" min="1" max="8" value="${g.r}"></label></div>
  <label class="ck"><input type="checkbox" id="gF">Fill the grid with these sources, in the order you tick them</label>
  <div id="gL" class="glist">${pickable.map(s => `<label class="ck"><input type="checkbox" data-gs="${esc(s.id)}"><span class="tile sm" style="background:${TCOL[s.type]}">${TSHORT[s.type]}</span>${esc(s.name)}<b class="gn"></b></label>`).join('')}</div>
  <label class="ck"><input type="checkbox" id="gX" checked>Remove the windows already in that area first</label><p class="muted" id="gI" style="margin:0;font-size:12.5px"></p>
  <p class="muted" style="margin:0;font-size:12.5px">The grid stays on the wall even with snapping off: double-click a window to fill the grid cells it covers, or double-click an input to put it in the emptiest cell.${U.grid ? ' <button type="button" class="btn sm" id="gRm">Remove the grid</button>' : ''}</p>`, async () => {
    const ng = { scope: $('#gS').value, c: Math.max(1, Math.min(8, +$('#gC').value || 1)), r: Math.max(1, Math.min(8, +$('#gR').value || 1)), disp: $('#gS').value === 'wall' ? 0 : +$('#gD').value };
    U.grid = ng; U.snap = 'grid'; saveUi();
    if (!$('#gF').checked) { renderTools(); renderStage(); toast('Windows now snap to the ' + gridName(ng)); return; }
    if (!order.length) throw new Error('Tick the sources to place, or untick "Fill the grid".');
    const cells = gridCells(ng), l = cur(), { dw, dh, cols } = D.wall;
    pushHist();
    if ($('#gX').checked) {
      const inArea = w => { const cx = w.x + w.w / 2, cy = w.y + w.h / 2; if (ng.scope === 'wall' || !ng.disp) return true; const i = ng.disp - 1, ox = (i % cols) * dw, oy = Math.floor(i / cols) * dh; return cx >= ox && cx < ox + dw && cy >= oy && cy < oy + dh; };
      l.wins = l.wins.filter(w => !inArea(w));
    }
    let z = Math.max(0, ...l.wins.map(w => w.z));
    cells.slice(0, order.length).forEach((c, i) => l.wins.push({ id: newId(), src: order[i], x: Math.round(c.x), y: Math.round(c.y), w: Math.round(c.w), h: Math.round(c.h), z: ++z, cap: true, border: false, bcol: '#e5484d', crop: startCrop(order[i]), aud: false, fit: 'stretch', opacity: 100 }));
    U.sel = null; renderTools(); renderStage(); renderProps();
    commit(`Filled the ${gridName(ng)} with ${Math.min(order.length, cells.length)} sources`);
    toast(`${Math.min(order.length, cells.length)} windows placed` + (order.length > cells.length ? ` (${order.length - cells.length} did not fit)` : ''));
  }, 'Apply');
  const info = () => { const sc = $('#gS').value; $('#gD').disabled = sc === 'wall'; const ng = { scope: sc, c: +$('#gC').value || 1, r: +$('#gR').value || 1, disp: sc === 'wall' ? 0 : +$('#gD').value }; $('#gI').textContent = `${gridCells(ng).length} cells` + (order.length ? ` · ${order.length} sources ticked` : ''); };
  ['gS', 'gD', 'gC', 'gR'].forEach(id => $('#' + id).oninput = info);
  if ($('#gRm')) $('#gRm').onclick = () => { U.grid = null; if (U.snap === 'grid') U.snap = 'off'; saveUi(); $('#modalRoot').innerHTML = ''; renderTools(); renderStage(); renderProps(); toast('Grid removed'); };
  $$('[data-gs]').forEach(cb => cb.onchange = () => {
    const id = cb.dataset.gs, i = order.indexOf(id);
    if (cb.checked && i < 0) order.push(id); if (!cb.checked && i >= 0) order.splice(i, 1);
    $$('[data-gs]').forEach(x => { const k = order.indexOf(x.dataset.gs); x.parentElement.querySelector('.gn').textContent = k >= 0 ? k + 1 : ''; });
    if (order.length) $('#gF').checked = true; info();
  });
  info();
}
const sn = (v, s) => s ? Math.round(v / s) * s : Math.round(v);
const newId = () => 'w' + Math.random().toString(16).slice(2, 10);
function addWin(id, col, row, at) {
  if (U.page !== 'wall') go('wall');
  if (layLocked()) return lockedMsg();
  const l = cur(), { dw, dh, cols, rows } = D.wall;
  if (col === undefined) {
    let best = 0, bs = Infinity;
    for (let i = 0; i < cols * rows; i++) {
      const cx = (i % cols) * dw, cy = Math.floor(i / cols) * dh; let ov = 0;
      l.wins.forEach(w => { ov += Math.max(0, Math.min(cx + dw, w.x + w.w) - Math.max(cx, w.x)) * Math.max(0, Math.min(cy + dh, w.y + w.h) - Math.max(cy, w.y)); });
      if (ov < bs) { bs = ov; best = i; }
    }
    col = best % cols; row = Math.floor(best / cols);
  }
  // With the custom grid on, a new window takes a grid cell: the one it was dropped on, or the emptiest one.
  let cell = null;
  if (gridOn()) {
    if (at) cell = gridCellAt(at[0], at[1]);
    else { let bs = Infinity; gridCells(U.grid).forEach(c => { let ov = 0; l.wins.forEach(w => { ov += Math.max(0, Math.min(c.x + c.w, w.x + w.w) - Math.max(c.x, w.x)) * Math.max(0, Math.min(c.y + c.h, w.y + w.h) - Math.max(c.y, w.y)); }); if (ov < bs - 1e-6) { bs = ov; cell = c; } }); }
  }
  pushHist();
  const z = Math.max(0, ...l.wins.map(w => w.z)) + 1;
  // Shared screens, AirPlay and Miracast come in any shape (phones are tall): keep their shape unless changed.
  const fit0 = ['share', 'airplay', 'miracast'].includes(src(id)?.type) ? 'fit' : 'stretch';
  const w = { id: newId(), src: id, ...(cell ? { x: Math.round(cell.x), y: Math.round(cell.y), w: Math.round(cell.w), h: Math.round(cell.h) } : { x: col * dw, y: row * dh, w: dw, h: dh }), z, cap: true, border: false, bcol: '#e5484d', crop: startCrop(id), aud: false, fit: fit0, opacity: 100, rotate: 0 };
  l.wins.push(w); U.sel = w.id; renderStage(); renderProps();
  commit(`Added ${src(id).name} to display ${row * cols + col + 1}`);
  toast(`${src(id).name} added to display ${row * cols + col + 1}`);
}
function onDown(e) {
  const el = e.target.closest('.win'), vw = $('#vw');
  if (e.button > 0) return;
  const sc = vw.clientWidth / WW();
  if (!el) {
    if (!e.target.closest('#vw')) return;
    // Drag on empty wall: select every window the band touches.
    const rc = vw.getBoundingClientRect(), x0 = (e.clientX - rc.left) / sc, y0 = (e.clientY - rc.top) / sc;
    if (!e.shiftKey && !e.ctrlKey && !e.metaKey) select(null);
    drag = { mode: 'band', sx: e.clientX, sy: e.clientY, x0, y0, sc, rc, keep: selIds(), moved: false };
    return;
  }
  const w = cur().wins.find(x => x.id === el.dataset.w); if (!w) return;
  e.preventDefault();
  if (e.shiftKey || e.ctrlKey || e.metaKey) { select(w.id, true); return; }
  if (!isSel(w.id)) select(w.id); else if (U.sel !== w.id) { U.sel = w.id; renderProps(); }
  const resize = !!e.target.dataset.h;
  if (layLocked()) return;
  if (w.locked) { if (selIds().length === 1) toast('Locked: unlock it to move or resize'); return; }
  const moving = resize ? [w] : selWins().filter(x => !x.locked);
  drag = { w, el, mode: resize ? 'rs' : 'mv', dir: e.target.dataset.h || '', sx: e.clientX, sy: e.clientY, o: { x: w.x, y: w.y, w: w.w, h: w.h },
    others: moving.map(x => ({ x, o: { x: x.x, y: x.y } })), sc, snap: JSON.stringify(cur().wins), moved: false };
  try { el.setPointerCapture(e.pointerId); } catch (_) { }
}
// Edges and centres a moving window lines up with: other windows, display edges, the wall's middle.
function guideLines(skip) {
  const { dw, dh, cols, rows } = D.wall, xs = [], ys = [];
  for (let c = 0; c <= cols; c++) xs.push(c * dw); for (let r = 0; r <= rows; r++) ys.push(r * dh);
  xs.push(WW() / 2); ys.push(HH() / 2);
  cur().wins.filter(w => !skip.has(w.id)).forEach(w => { xs.push(w.x, w.x + w.w / 2, w.x + w.w); ys.push(w.y, w.y + w.h / 2, w.y + w.h); });
  return { xs, ys };
}
// Best shift (within thr) that puts one of the edges on a line; returns [shift, line] or null.
function magnet(edges, lines, thr) { let best = null; for (const e of edges) for (const l of lines) { const d = l - e; if (Math.abs(d) <= thr && (!best || Math.abs(d) < Math.abs(best[0]))) best = [d, l]; } return best; }
function showGuides(gx, gy) {
  $$('#vw .guide').forEach(g => g.remove()); const vw = $('#vw'); if (!vw) return;
  gx.forEach(x => { const g = document.createElement('div'); g.className = 'guide v'; g.style.left = x / WW() * 100 + '%'; vw.append(g); });
  gy.forEach(y => { const g = document.createElement('div'); g.className = 'guide h'; g.style.top = y / HH() * 100 + '%'; vw.append(g); });
}
document.addEventListener('pointermove', e => {
  if (!drag) return;
  const sc = drag.sc, dx = (e.clientX - drag.sx) / sc, dy = (e.clientY - drag.sy) / sc;
  if (!drag.moved && Math.abs(dx) + Math.abs(dy) < 4 / sc) return;
  drag.moved = true;
  if (drag.mode === 'band') {
    const x1 = Math.min(drag.x0, drag.x0 + dx), y1 = Math.min(drag.y0, drag.y0 + dy), x2 = Math.max(drag.x0, drag.x0 + dx), y2 = Math.max(drag.y0, drag.y0 + dy);
    let b = $('#vw .band'); if (!b) { b = document.createElement('div'); b.className = 'band'; $('#vw').append(b); }
    Object.assign(b.style, { left: x1 / WW() * 100 + '%', top: y1 / HH() * 100 + '%', width: (x2 - x1) / WW() * 100 + '%', height: (y2 - y1) / HH() * 100 + '%' });
    const hit = cur().wins.filter(w => w.x < x2 && w.x + w.w > x1 && w.y < y2 && w.y + w.h > y1).map(w => w.id);
    U.msel = withGroups([...new Set([...drag.keep, ...hit])]); U.sel = U.msel.at(-1) || null; if (U.msel.length <= 1) U.msel = [];
    const ids = selIds(); $$('#vw .win').forEach(el => { el.classList.toggle('sel', ids.length === 1 && ids.includes(el.dataset.w)); el.classList.toggle('msel', ids.length > 1 && ids.includes(el.dataset.w)); });
    return;
  }
  const { w, o } = drag, st = step(), W = WW(), H = HH(), thr = 8 / sc, free = e.altKey || st;
  const gx = [], gy = [];
  if (drag.mode === 'mv') {
    // Bounding box of everything that moves.
    const os = drag.others, bx = Math.min(...os.map(m => m.o.x)), by = Math.min(...os.map(m => m.o.y));
    const bx2 = Math.max(...os.map(m => m.o.x + m.x.w)), by2 = Math.max(...os.map(m => m.o.y + m.x.h)), bw = bx2 - bx, bh = by2 - by;
    let nx = bx + dx, ny = by + dy;
    if (st) { nx = sn(nx, st[0]); ny = sn(ny, st[1]); }
    else if (!free) {
      const L = guideLines(new Set(os.map(m => m.x.id)));
      const mx = magnet([nx, nx + bw / 2, nx + bw], L.xs, thr), my = magnet([ny, ny + bh / 2, ny + bh], L.ys, thr);
      if (mx) { nx += mx[0]; gx.push(mx[1]); } if (my) { ny += my[0]; gy.push(my[1]); }
    }
    nx = Math.max(0, Math.min(W - bw, nx)); ny = Math.max(0, Math.min(H - bh, ny));
    const ddx = nx - bx, ddy = ny - by;
    os.forEach(m => { m.x.x = Math.round(m.o.x + ddx); m.x.y = Math.round(m.o.y + ddy); setStyle($(`#vw .win[data-w="${CSS.escape(m.x.id)}"]`), m.x); });
  } else {
    let x1 = o.x, y1 = o.y, x2 = o.x + o.w, y2 = o.y + o.h; const d = drag.dir;
    const L = !st && !free ? guideLines(new Set([w.id])) : null;
    const edge = (v, lines, out, s0) => { if (s0) return sn(v, s0); if (!L) return v; const m = magnet([v], lines, thr); if (m) { out.push(m[1]); return v + m[0]; } return v; };
    if (d.includes('e')) x2 = edge(x2 + dx, L && L.xs, gx, st && st[0]); if (d.includes('w')) x1 = edge(x1 + dx, L && L.xs, gx, st && st[0]);
    if (d.includes('s')) y2 = edge(y2 + dy, L && L.ys, gy, st && st[1]); if (d.includes('n')) y1 = edge(y1 + dy, L && L.ys, gy, st && st[1]);
    x1 = Math.max(0, x1); y1 = Math.max(0, y1); x2 = Math.min(W, x2); y2 = Math.min(H, y2);
    if (x2 - x1 < 160) { d.includes('w') ? x1 = x2 - 160 : x2 = x1 + 160; }
    if (y2 - y1 < 90) { d.includes('n') ? y1 = y2 - 90 : y2 = y1 + 90; }
    if (e.shiftKey) { const ar = o.w / o.h, nh = (x2 - x1) / ar; d.includes('n') ? y1 = y2 - nh : y2 = y1 + nh; }
    w.x = Math.round(x1); w.y = Math.round(y1); w.w = Math.round(x2 - x1); w.h = Math.round(y2 - y1); clampWin(w);
    setStyle(drag.el, w);
  }
  showGuides(gx, gy);
  const px = $('#pX'); if (px) { px.value = Math.round(w.x); $('#pY').value = Math.round(w.y); $('#pW').value = Math.round(w.w); $('#pH').value = Math.round(w.h); }
});
document.addEventListener('pointerup', () => {
  if (!drag) return; const d = drag; drag = null;
  $$('#vw .guide, #vw .band').forEach(g => g.remove());
  if (d.mode === 'band') { renderProps(); renderTools(); afterDrag(); return; }
  if (!d.moved) { afterDrag(); return; }
  hist.push({ lay: U.active, w: d.snap }); fut = fut.filter(h => h.lay !== U.active);
  const n = d.mode === 'mv' ? d.others.length : 1;
  if (d.w) prevSet(d.w, null);   // moved or resized by hand: its own new place is what counts now
  commit(n > 1 ? `Moved ${n} windows` : `${d.mode === 'mv' ? 'Moved' : 'Resized'} ${winName(d.w)} to ${Math.round(d.w.x)},${Math.round(d.w.y)} ${Math.round(d.w.w)}×${Math.round(d.w.h)}`);
  renderProps(); renderTools();
  afterDrag();
});
function afterDrag() { if (U.reloadLater) { const w = U.reloadLater; U.reloadLater = null; setTimeout(() => reload(w).catch(() => { }), 250); } }
// Copy, paste, duplicate. The clipboard is kept in the browser, so windows can be pasted into another layout.
function edCopy(quiet) {
  const ws = selWins(); if (!ws.length) return;
  U.clip = JSON.stringify(ws); try { localStorage.setItem('wp-clip', U.clip); } catch (e) { }
  if (!quiet) toast(ws.length > 1 ? `Copied ${ws.length} windows` : `Copied ${winName(ws[0])}`);
}
function edPaste(dup) {
  let c = U.clip; try { c = localStorage.getItem('wp-clip') || c; } catch (e) { }
  if (!c) return; let ws; try { ws = JSON.parse(c); } catch (e) { return; }
  ws = ws.filter(w => src(w.src)); if (!ws.length) { toast('The copied sources are not available here'); return; }
  const l = cur(), z0 = Math.max(0, ...l.wins.map(w => w.z)), groups = {}, W = WW(), H = HH();
  // Same place in another layout; 40 px down and right when they would land on themselves.
  const clash = ws.some(w => l.wins.some(x => x.src === w.src && x.x === w.x && x.y === w.y));
  pushHist();
  const out = ws.map((w, i) => ({ ...w, id: newId(), z: z0 + 1 + i, locked: false, group: w.group ? (groups[w.group] ||= newId()) : null,
    x: clash ? Math.min(W - w.w, w.x + 40) : w.x, y: clash ? Math.min(H - w.h, w.y + 40) : w.y }));
  l.wins.push(...out); U.msel = out.length > 1 ? out.map(w => w.id) : []; U.sel = out.at(-1).id;
  renderStage(); renderProps(); renderTools(); commit(`${dup ? 'Duplicated' : 'Pasted'} ${out.length > 1 ? out.length + ' windows' : winName(out[0])}`);
}
function edAlign(how) {
  const ws = selWins().filter(w => !w.locked); if (ws.length < 2) return; pushHist();
  const x1 = Math.min(...ws.map(w => w.x)), y1 = Math.min(...ws.map(w => w.y)), x2 = Math.max(...ws.map(w => w.x + w.w)), y2 = Math.max(...ws.map(w => w.y + w.h));
  ws.forEach(w => { if (how === 'left') w.x = x1; if (how === 'right') w.x = x2 - w.w; if (how === 'center') w.x = Math.round((x1 + x2 - w.w) / 2); if (how === 'top') w.y = y1; if (how === 'bottom') w.y = y2 - w.h; if (how === 'middle') w.y = Math.round((y1 + y2 - w.h) / 2); });
  renderStage(); renderProps(); commit(`Aligned ${ws.length} windows ${how}`);
}
function edDistribute(how) {
  const ws = selWins().filter(w => !w.locked); if (ws.length < 3) { toast('Select three or more windows to space them evenly'); return; } pushHist();
  const k = how === 'h' ? 'x' : 'y', sz = how === 'h' ? 'w' : 'h', o = [...ws].sort((a, b) => a[k] - b[k]);
  const start = o[0][k], end = Math.max(...o.map(w => w[k] + w[sz])), total = o.reduce((a, w) => a + w[sz], 0), gap = (end - start - total) / (o.length - 1);
  let p = start; o.forEach(w => { w[k] = Math.round(p); p += w[sz] + gap; });
  renderStage(); renderProps(); commit(`Spaced ${ws.length} windows evenly ${how === 'h' ? 'across' : 'down'}`);
}
function edSameSize(how) {
  const ws = selWins().filter(w => !w.locked), ref = cur().wins.find(w => w.id === U.sel); if (ws.length < 2 || !ref) return; pushHist();
  ws.forEach(w => { if (how !== 'h') w.w = ref.w; if (how !== 'w') w.h = ref.h; clampWin(w); });
  renderStage(); renderProps(); commit(`Made ${ws.length} windows the size of ${winName(ref)}`);
}
function edGroup(on) {
  const ws = selWins(); if (on && ws.length < 2) return; pushHist();
  const g = on ? newId() : null; ws.forEach(w => w.group = g);
  renderStage(); renderProps(); commit(on ? `Grouped ${ws.length} windows` : `Ungrouped ${ws.length} windows`);
}
function edLock(on) {
  const ws = selWins(); if (!ws.length) return; pushHist(); ws.forEach(w => w.locked = on);
  renderStage(); renderProps(); commit(`${on ? 'Locked' : 'Unlocked'} ${ws.length > 1 ? ws.length + ' windows' : winName(ws[0])}`);
}
function cellAt(w) { const { dw, dh, cols, rows } = D.wall; return [Math.min(cols - 1, Math.max(0, Math.floor((w.x + w.w / 2) / dw))), Math.min(rows - 1, Math.max(0, Math.floor((w.y + w.h / 2) / dh)))]; }
// Rectangles a window can be fitted to: the grid cell it sits in (when the custom grid is on), its display, the whole wall.
// The custom grid stays on the wall (and double-click and drops use it) whatever the snap setting, as on VuWall;
// snapping to it is a separate choice. Removed in the Grid dialog.
const gridOn = () => !!U.grid;
function gridCellAt(px, py) { if (!gridOn()) return null; return gridCells(U.grid).find(c => px >= c.x && px < c.x + c.w && py >= c.y && py < c.y + c.h) || null; }
// The grid cells a window covers (a cell it only touches by a sliver, under a tenth of the cell, does not count),
// as one rectangle: double-click grows the window to fill exactly those cells, as on VuWall.
function gridSpan(w) {
  if (!gridOn()) return null;
  const ov = (a0, a1, b0, b1) => Math.min(a1, b1) - Math.max(a0, b0);
  const hit = gridCells(U.grid).filter(c => ov(w.x, w.x + w.w, c.x, c.x + c.w) > c.w * 0.1 && ov(w.y, w.y + w.h, c.y, c.y + c.h) > c.h * 0.1);
  if (!hit.length) { const c = gridCellAt(w.x + w.w / 2, w.y + w.h / 2); return c ? { ...c, n: 1 } : null; }
  const x0 = Math.min(...hit.map(c => c.x)), y0 = Math.min(...hit.map(c => c.y)), x1 = Math.max(...hit.map(c => c.x + c.w)), y1 = Math.max(...hit.map(c => c.y + c.h));
  return { x: x0, y: y0, w: x1 - x0, h: y1 - y0, n: hit.length };
}
function fitTargets(w) {
  const { dw, dh } = D.wall, [cx, cy] = cellAt(w), r = c => ({ x: Math.round(c.x), y: Math.round(c.y), w: Math.round(c.w), h: Math.round(c.h) });
  const out = [], g = gridSpan(w);
  if (g) out.push({ ...r(g), name: g.n > 1 ? `the ${g.n} grid cells it covers` : 'its grid cell' });
  out.push({ x: cx * dw, y: cy * dh, w: dw, h: dh, name: 'its display' }, { x: 0, y: 0, w: WW(), h: HH(), name: 'the full wall' });
  return out.filter((t, i) => !out.slice(0, i).some(o => o.x === t.x && o.y === t.y && o.w === t.w && o.h === t.h));
}
function fitTo(w, t) { if (w.locked) { toast('This window is locked'); return; } pushHist(); w.x = t.x; w.y = t.y; w.w = t.w; w.h = t.h; renderStage(); renderProps(); commit(`Fitted ${winName(w)} to ${t.name}`); }
// 4 Dec 2026: where a window was before it was enlarged (double-click or the Fit buttons), so it can go back there,
// like restoring a maximised window. Kept per layout and window in this browser.
const PREV = (() => { try { return JSON.parse(localStorage.getItem('wp.prevpos') || '{}'); } catch (e) { return {}; } })();
const prevKey = w => (U.active || '') + '/' + w.id;
const prevOf = w => PREV[prevKey(w)];
function prevSet(w, v) { const k = prevKey(w); if (v) PREV[k] = v; else delete PREV[k]; try { localStorage.setItem('wp.prevpos', JSON.stringify(PREV)); } catch (e) { } }
const atTarget = (w, ts) => ts.findIndex(t => Math.abs(t.x - w.x) < 1 && Math.abs(t.y - w.y) < 1 && Math.abs(t.w - w.w) < 1 && Math.abs(t.h - w.h) < 1);
// Remember the window's own position before it is first enlarged (kept while it only steps from one fit to another;
// moving or resizing it by hand forgets it).
function rememberPos(w) { if (w.locked || prevOf(w)) return; prevSet(w, { x: w.x, y: w.y, w: w.w, h: w.h }); }
function backToPrev(w) { const p = prevOf(w); if (!p) return false; prevSet(w, null); fitTo(w, { ...p, name: 'where it was before' }); return true; }
function fit(w, mode) { const ts = fitTargets(w), name = { grid: ts[0] && ts[0].name.includes('grid') ? ts[0].name : '', cell: 'its display', wall: 'the full wall' }[mode]; rememberPos(w); fitTo(w, ts.find(t => t.name === name) || ts[ts.length - 1]); }
// 4 Dec 2026: the biggest rectangle of grid cells (the custom grid, or the displays when there is none) that holds the
// window's own cells and otherwise only free cells, so the window grows into the empty space around it without covering
// anything else.
function freeFill(w) {
  const { dw, dh, cols, rows } = D.wall;
  const cells = gridOn() ? gridCells(U.grid) : Array.from({ length: cols * rows }, (_, i) => ({ x: (i % cols) * dw, y: Math.floor(i / cols) * dh, w: dw, h: dh }));
  const R = v => Math.round(v);
  const xs = [...new Set(cells.flatMap(c => [R(c.x), R(c.x + c.w)]))].sort((a, b) => a - b), ys = [...new Set(cells.flatMap(c => [R(c.y), R(c.y + c.h)]))].sort((a, b) => a - b);
  const nx = xs.length - 1, ny = ys.length - 1, has = new Set(cells.map(c => xs.indexOf(R(c.x)) + ',' + ys.indexOf(R(c.y))));
  const ov = (a0, a1, b0, b1) => Math.min(a1, b1) - Math.max(a0, b0);
  const covers = (o, i, j) => ov(o.x, o.x + o.w, xs[i], xs[i + 1]) > (xs[i + 1] - xs[i]) * 0.1 && ov(o.y, o.y + o.h, ys[j], ys[j + 1]) > (ys[j + 1] - ys[j]) * 0.1;
  const others = cur().wins.filter(o => o.id !== w.id && (!w.group || o.group !== w.group));
  const busy = (i, j) => others.some(o => covers(o, i, j));
  let mine = [];
  for (let i = 0; i < nx; i++) for (let j = 0; j < ny; j++) if (has.has(i + ',' + j) && covers(w, i, j)) mine.push([i, j]);
  if (!mine.length) {
    const cx = w.x + w.w / 2, cy = w.y + w.h / 2, i = xs.findIndex((x, k) => k < nx && cx >= x && cx < xs[k + 1]), j = ys.findIndex((y, k) => k < ny && cy >= y && cy < ys[k + 1]);
    if (i < 0 || j < 0) return null; mine = [[i, j]];
  }
  const si1 = Math.min(...mine.map(m => m[0])), si2 = Math.max(...mine.map(m => m[0])), sj1 = Math.min(...mine.map(m => m[1])), sj2 = Math.max(...mine.map(m => m[1]));
  const own = (i, j) => i >= si1 && i <= si2 && j >= sj1 && j <= sj2;
  let best = null;
  for (let i1 = si1; i1 >= 0; i1--) for (let i2 = si2; i2 < nx; i2++) for (let j1 = sj1; j1 >= 0; j1--) for (let j2 = sj2; j2 < ny; j2++) {
    let ok = true;
    for (let i = i1; i <= i2 && ok; i++) for (let j = j1; j <= j2 && ok; j++) if (!has.has(i + ',' + j) || (!own(i, j) && busy(i, j))) ok = false;
    if (!ok) continue;
    const area = (xs[i2 + 1] - xs[i1]) * (ys[j2 + 1] - ys[j1]);
    if (!best || area > best.area) best = { area, x: xs[i1], y: ys[j1], w: xs[i2 + 1] - xs[i1], h: ys[j2 + 1] - ys[j1], n: (i2 - i1 + 1) * (j2 - j1 + 1) };
  }
  return best;
}
// Double-click: 1st grows the window into the free grid cells around it, 2nd fills the whole wall, 3rd puts it back
// where it was (or, when that is not known, round again).
function onDbl(e) {
  const el = e.target.closest('.win'); if (!el) return; const w = cur().wins.find(x => x.id === el.dataset.w); if (!w || w.locked) { if (w?.locked) toast('This window is locked'); return; }
  const f = freeFill(w), full = { x: 0, y: 0, w: WW(), h: HH(), name: 'the full wall' };
  const ts = [];
  if (f) ts.push({ x: f.x, y: f.y, w: f.w, h: f.h, name: f.n > 1 ? `the ${f.n} free ${gridOn() ? 'grid cells' : 'displays'} around it` : gridOn() ? 'its grid cell' : 'its display' });
  ts.push(full);
  const list = ts.filter((t, i) => !ts.slice(0, i).some(o => Math.abs(o.x - t.x) < 1 && Math.abs(o.y - t.y) < 1 && Math.abs(o.w - t.w) < 1 && Math.abs(o.h - t.h) < 1));
  const at = atTarget(w, list);
  if (at === list.length - 1 && backToPrev(w)) return;   // full wall: back where it was
  if (at < list.length - 1) rememberPos(w);
  fitTo(w, list[at < 0 ? 0 : (at + 1) % list.length]);
}

// ---------- actions ----------
const ACT = {
  recnew: () => recModal(),
  recstop: async id => { try { await api('POST', `/api/recordings/${encodeURIComponent(id)}/stop`); toast('Recording stopped'); loadRecordings(); } catch (e) { toast(e.message, 'bad'); } },
  recplay: id => recPlay(id),
  updapply: async name => {
    const p = UPD?.packages.find(x => x.name === name); if (!p) return;
    if (!(await askBox(`Install Wall Pro ${p.version}? The wall goes dark and comes back with the new version in about a minute. If the new version does not run properly, the current one (${UPD.package || UPD.version}) is put back by itself.`, '', 'OK', 'Cancel'))) return;
    try { await api('POST', '/api/updates/apply', { file: name }); updWait('Installing ' + p.version); } catch (e) { toast(e.message, 'bad'); }
  },
  updback: async () => {
    const b = UPD?.backups?.[0]; if (!b || !(await askBox(`Go back to Wall Pro ${b.from}? The wall restarts.`, '', 'OK', 'Cancel'))) return;
    try { await api('POST', '/api/updates/rollback'); updWait('Going back to ' + b.from); } catch (e) { toast(e.message, 'bad'); }
  },
  upddel: async name => { try { await api('DELETE', '/api/updates/files/' + encodeURIComponent(name)); loadUpdates(); } catch (e) { toast(e.message, 'bad'); } },
  updhelper: async () => { try { await api('POST', '/api/updates/helper/start'); toast('Starting the helper service…'); setTimeout(loadUpdates, 4000); } catch (e) { toast(e.message, 'bad'); } },
  updcheck: async () => {
    $('#updChk').innerHTML = '<div class="row" style="gap:8px;margin-top:8px"><div class="spin"></div><span>Checking every file…</span></div>';
    try {
      const r = await api('GET', '/api/updates/check');
      $('#updChk').innerHTML = r.ok ? `<p class="tok" style="margin:8px 0 0">All ${r.files} files are as installed (version ${esc(r.version)}).</p>`
        : `<div class="tbad" style="margin-top:8px">${r.problems.length} file${r.problems.length === 1 ? '' : 's'} differ from the installed version${r.version ? ' ' + esc(r.version) : ''}: ${r.problems.slice(0, 12).map(p => `<br><code>${esc(p.path)}</code> ${esc(p.problem)}`).join('')}${r.problems.length > 12 ? '<br>…' : ''}<br>Reinstall this version, or install an update, to repair it.</div>`;
    } catch (e) { $('#updChk').textContent = e.message; }
  },
  libroute: v => libRoute(v),
  devremote: async id => {
    const w = window.open('about:blank', '_blank');   // opened now, so pop-up blockers allow it
    try { const r = await api('POST', `/api/fleet/${encodeURIComponent(id)}/remote`); if (w) w.location = r.url; else location.href = r.url; }
    catch (e) { if (w) w.close(); toast(e.message, 'bad'); }
  },
  owntake: () => ownDo('take'),
  ownrel: () => ownDo('release'),
  owntakeover: () => {
    const o = wallOwner(); if (!o) return ownDo('take');
    modal('Take over the wall?', `<p style="margin:0 0 10px">${esc(o.name)} controls this wall. They see that you took over, and it is written in the event log.</p><label class="f"><span>Reason (optional)</span><input type="text" id="owN" maxlength="80" placeholder="Incident on screen 3"></label>`,
      async () => { await api('POST', `/api/walls/${encodeURIComponent(U.wallId || 'main')}/control`, { action: "takeover", note: $("#owN").value }); await reload(); }, 'Take over');
  },
  ownhand: async () => {
    let users = []; try { users = (await api('GET', '/api/users/brief?wall=' + encodeURIComponent(U.wallId || 'main'))).users; } catch (e) { }
    const list = (users || []).filter(u => u.on !== false && u.id !== D.me.id && u.role !== 'API client');
    modal('Hand the wall over', list.length ? `<label class="f"><span>To</span><select id="owTo">${list.map(u => `<option value="${esc(u.id)}">${esc(u.name)} (${esc(u.role)})</option>`).join('')}</select></label><label class="f"><span>Note for them (optional)</span><input type="text" id="owN" maxlength="80" placeholder="Night shift: camera 4 is being repaired"></label>`
      : '<p class="muted" style="margin:0">There is nobody else to hand it to.</p>', list.length ? async () => { await api('POST', `/api/walls/${encodeURIComponent(U.wallId || 'main')}/control`, { action: 'handover', to: $('#owTo').value, note: $("#owN").value }); await reload(); toast("Handed over"); } : null, 'Hand over');
  },
  ronew: name => roNew(name),
  roupdel: async name => { if (!(await askBox('Remove this package from the central console?', '', 'Remove', 'Cancel', true))) return; try { await api('DELETE', '/api/updates/files/' + encodeURIComponent(name)); roLoad(); } catch (e) { toast(e.message, 'bad'); } },
  roact: async v => {
    const [id, act, device] = v.split('|');
    if (act === 'cancel' && !(await askBox('Cancel this rollout? Controllers still waiting are skipped; updates already started finish.', '', 'OK', 'Cancel'))) return;
    try { await api('POST', `/api/fleet/rollouts/${encodeURIComponent(id)}/${act}`, device ? { device } : {}); roLoad(); } catch (e) { toast(e.message, 'bad'); }
  },
  rodel: async id => { try { await api('DELETE', '/api/fleet/rollouts/' + encodeURIComponent(id)); roLoad(); } catch (e) { toast(e.message, 'bad'); } },
  recexit: async () => { try { await api('POST', '/api/recovery/exit'); updWait('Restarting normally'); } catch (e) { toast(e.message, 'bad'); } },
  recexp: id => recExport(id),
  recxdel: async v => { const [id, xid] = v.split('|'); try { await api('DELETE', `/api/recordings/${encodeURIComponent(id)}/exports/${encodeURIComponent(xid)}`); loadRecordings(); } catch (e) { toast(e.message, 'bad'); } },
  reckeep: async id => { const r = RECS?.recordings.find(x => x.id === id); if (!r) return; try { await api('POST', `/api/recordings/${encodeURIComponent(id)}`, { keep: !r.keep }); toast(r.keep ? 'The clean-up rules may delete it' : 'Kept: never deleted automatically'); loadRecordings(); } catch (e) { toast(e.message, 'bad'); } },
  recdl: id => recDownload(id),
  recren: id => { const r = RECS?.recordings.find(x => x.id === id); if (!r) return; modal('Rename recording', `<label class="f"><span>Name</span><input type="text" id="rnN" maxlength="80" value="${esc(r.name)}"></label>`, async () => { await api('POST', `/api/recordings/${encodeURIComponent(id)}`, { name: $('#rnN').value }); loadRecordings(); }); },
  recdel: async id => { const r = RECS?.recordings.find(x => x.id === id); if (!r || !(await askBox(`Delete the recording "${r.name}" and its video files? This cannot be undone.`, '', 'Delete', 'Cancel', true))) return; try { await api('DELETE', `/api/recordings/${encodeURIComponent(id)}`); toast('Deleted'); loadRecordings(); } catch (e) { toast(e.message, 'bad'); } },
  recset: async () => { try { await api('POST', '/api/recordings/settings', { dir: $('#rsD').value.trim(), quality: $('#rsQ').value, fps: +$('#rsF').value, pieceMin: +$('#rsP').value, keepDays: +$('#rsK').value || 0, maxGB: +$('#rsG').value || 0, makeRoom: $('#rsR').checked, sound: $('#rsS').checked }); toast('Saved'); $('#recSet').dataset.on = ''; loadRecordings(); } catch (e) { toast(e.message, 'bad'); } },
  prodmenu: () => prodMenu(),
  mypw: () => changePassword(false),
  menucust: (id, b) => { document.querySelectorAll('details.usermenu[open]').forEach(d => d.open = false); menuEditor(null, b?.dataset?.tab); },
  navall: () => { U.navAll = !U.navAll; renderNav(); },
  logout: async () => { try { await api('POST', '/api/logout'); } catch (e) { } showLogin(); },
  chip: id => { U.filter = id; saveUi(); renderChips(); renderSrcList(); },
  wallmsg: () => {
    const cur = (D.messages || []).find(m => (m.wall || 'main') === (U.wallId || 'main'));
    modal('Message on the wall', `${cur ? `<p style="margin:0 0 8px">On now: <b>${esc(cur.text)}</b> <span class="muted">(${esc(cur.style)}, by ${esc(cur.by)}${cur.until ? ', until ' + new Date(cur.until).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' }) : ''})</span></p>` : ''}
      <label class="f"><span>Message (shown over everything)</span><textarea id="wmT" rows="2" maxlength="300" placeholder="Fire drill at 15:00. Please leave by the nearest exit.">${esc(cur?.text || '')}</textarea></label>
      <div class="g2"><label class="f"><span>Kind</span><select id="wmS">${[['info', 'Information (blue)'], ['warning', 'Warning (amber)'], ['emergency', 'Emergency (red)']].map(([k, l]) => `<option value="${k}"${(cur?.style || 'info') === k ? ' selected' : ''}>${l}</option>`).join('')}</select></label>
      <label class="f"><span>Where</span><select id="wmP">${[['bottom', 'A band at the bottom'], ['top', 'A band at the top'], ['middle', 'A band in the middle'], ['full', 'Full screen']].map(([k, l]) => `<option value="${k}"${(cur?.pos || 'bottom') === k ? ' selected' : ''}>${l}</option>`).join('')}</select></label>
      <label class="f"><span>Show on</span><select id="wmW"><option value="">Each display (repeated)</option><option value="1"${cur?.span ? ' selected' : ''}>The entire wall (one message across all displays)</option></select></label>
      <label class="f"><span>Take it down after, minutes (0 = when cleared)</span><input type="number" id="wmM" min="0" max="10080" value="0"></label><label class="ck" style="align-self:end"><input type="checkbox" id="wmB"${cur?.blink ? ' checked' : ''}>Blink</label></div>
      ${cur ? '<div class="row"><button type="button" class="btn dan" id="wmC">Take the message down</button></div>' : ''}`,
      async () => { await api('POST', '/api/message', { wall: U.wallId || 'main', text: $('#wmT').value, style: $('#wmS').value, pos: $('#wmP').value, blink: $('#wmB').checked, span: !!$('#wmW').value, minutes: +$('#wmM').value || 0 }); toast('Message on the wall'); }, cur ? 'Update' : 'Show it');
    $('#wmS').onchange = e => { if (e.target.value === 'emergency') $('#wmB').checked = true; };
    const c = $('#wmC'); if (c) c.onclick = async () => { try { await api('DELETE', '/api/message?wall=' + encodeURIComponent(U.wallId || 'main')); $('#modalRoot').innerHTML = ''; toast('Message taken down'); } catch (e) { fail(e); } };
  },
  forgetout: async () => { try { const r = await api('POST', '/api/displays/forget'); toast(`Forgot ${r.forgot.length} display${r.forgot.length === 1 ? '' : 's'}`); await reload(); } catch (e) { fail(e); } },
  mainton: async () => { try { await api('PUT', '/api/maintenance', { minutes: +($('#mtM').value || 60) }); toast('Maintenance on'); } catch (e) { fail(e); } },
  maintoff: async () => { try { await api('PUT', '/api/maintenance', { minutes: 0 }); toast('Maintenance ended'); } catch (e) { fail(e); } },
  delmw: id => api('PUT', '/api/maintenance', { windows: (D.maintWindows || []).filter(w => w.id !== id) }).then(() => toast('Window deleted')).catch(fail),
  power: id => modal(id === 'restart' ? 'Restart the controller?' : 'Shut down the controller?', `<p style="margin:0">The wall stops ${id === 'restart' ? 'until Windows has started again (a few minutes)' : 'until someone switches the controller on again'}. Windows waits 60 seconds first.</p>`,
    async () => { await api('POST', '/api/system/power', { action: id }); toast(id === 'restart' ? 'Restarting in 60 seconds' : 'Shutting down in 60 seconds'); }, id === 'restart' ? 'Restart' : 'Shut down'),
  unlockname: async id => { try { await api('POST', '/api/security/unlock', { name: id }); toast(id + ' unlocked'); await reload(); } catch (e) { fail(e); } },
  certdel: async () => { try { await api('DELETE', '/api/security/cert'); toast('Using the built-in certificate'); await reload(); } catch (e) { fail(e); } },
  certup: () => modal('Install your own HTTPS certificate', `<p class="muted" style="margin:0 0 8px">A certificate from your company's certificate authority (or a public one) for this controller's name or address stops the browser warning. Use a .pfx/.p12 file with its private key.</p><label class="f"><span>Certificate file</span><input type="file" id="cF" accept=".pfx,.p12"></label><label class="f"><span>File password</span><input type="password" id="cP" autocomplete="new-password"></label>`,
    async () => { const f = $('#cF').files[0]; if (!f) throw new Error('Choose the certificate file.'); const fd = new FormData(); fd.append('file', f); fd.append('password', $('#cP').value); const r = await api('POST', '/api/security/cert', fd); toast('Certificate installed: ' + r.subject); await reload(); }, 'Install'),
  importf: () => importFile(),
  dupsrc: async id => { try { const r = await api('POST', `/api/sources/${encodeURIComponent(id)}/duplicate`); toast(r.name + ' added'); } catch (e) { fail(e); } },
  foldsrc: id => folderModal('source', [id], src(id)?.folder),
  expsrc: id => exportFile('/api/sources/export?ids=' + encodeURIComponent(id)),
  foldsel: () => folderModal('source', [...U.srcSel], ''),
  expsel: () => exportFile('/api/sources/export?ids=' + [...U.srcSel].map(encodeURIComponent).join(',')),
  clrsel: () => { U.srcSel.clear(); render(); },
  foldlay: id => folderModal('layout', [id], lay(id)?.folder),
  explay: id => exportFile(`/api/layouts/${encodeURIComponent(id)}/export`),
  locklay: async (id, b) => { try { await api('POST', `/api/layouts/${encodeURIComponent(id)}/lock`, { locked: b.dataset.on === '1' }); toast(b.dataset.on === '1' ? 'Layout locked' : 'Layout unlocked'); } catch (e) { fail(e); } },
  addsrc: id => { if (src(id)) addWin(id); },
  tab: async id => {
    if (U.live) { try { await api('POST', '/api/recall', { id }); U.active = id; D.onWall = id; U.sel = null; hist = hist.filter(h => h.lay === id); refreshWall(); } catch (e) { fail(e); } }
    else { U.active = id; U.sel = null; U.pending = 0; refreshWall(); refreshSnap(); }
  },
  take: async () => {
    const l = cur();
    try { await api('PUT', '/api/layouts/' + l.id, { name: l.name, desc: l.desc, wins: l.wins }, { 'X-Change': encodeURIComponent('Edited in preview') }); await api('POST', '/api/recall', { id: l.id }); U.pending = 0; D.onWall = l.id; toast(l.name + ' is on the wall'); refreshWall(); refreshSnap(); }
    catch (e) { fail(e); }
  },
  undo: () => { for (let i = hist.length - 1; i >= 0; i--) if (hist[i].lay === U.active) { fut.push({ lay: U.active, w: JSON.stringify(cur().wins) }); cur().wins = JSON.parse(hist[i].w); hist.splice(i, 1); U.sel = null; U.msel = []; renderStage(); renderProps(); commit('Undid last change'); return; } },
  redo: () => { for (let i = fut.length - 1; i >= 0; i--) if (fut[i].lay === U.active) { hist.push({ lay: U.active, w: JSON.stringify(cur().wins) }); cur().wins = JSON.parse(fut[i].w); fut.splice(i, 1); U.sel = null; U.msel = []; renderStage(); renderProps(); commit('Redid a change'); return; } },
  copywins: () => edCopy(), pastewins: () => edPaste(), dupwins: () => { edCopy(true); edPaste(true); },
  align: how => edAlign(how), dist: how => edDistribute(how), samesize: how => edSameSize(how),
  group: () => edGroup(true), ungroup: () => edGroup(false), lock: () => edLock(true), unlock: () => edLock(false),
  selall: () => { U.msel = cur().wins.map(w => w.id); U.sel = U.msel.at(-1) || null; if (U.msel.length <= 1) U.msel = []; renderStage(); renderProps(); renderTools(); },
  gridm: () => gridModal(),
  traptest: async (id, el) => { el.disabled = true; try { await api('POST', '/api/snmp/trap-test'); toast('Test trap sent'); } catch (e) { fail(e); } el.disabled = false; },
  altest: async (id, el) => { el.disabled = true; try { const r = await api('POST', '/api/alerts/test'); toast(r.result); } catch (e) { fail(e); } el.disabled = false; },
  scrpow: async (id, el) => { try { const r = await api('POST', '/api/screens/power', { on: el.dataset.on === '1', ids: [id] }); toast(r.results.join(' · ')); } catch (e) { fail(e); } },
  scrall: async (id, el) => { el.disabled = true; try { const r = await api('POST', '/api/screens/power', { on: el.dataset.on === '1' }); const bad = r.results.filter(x => x.startsWith('ERR')); toast(bad.length ? bad.join(' · ') : `All screens ${el.dataset.on === '1' ? 'on' : 'off'}`); } catch (e) { fail(e); } el.disabled = false; },
  scrref: async () => { try { await api('POST', '/api/screens/refresh'); toast('Power state checked'); } catch (e) { fail(e); } },
  scrdel: id => { const x = (D.screens || []).find(y => y.id === id); modal('Delete ' + x.name + '?', '<p style="margin:0">The screen itself is not changed.</p>', () => api('DELETE', '/api/screens/' + id), 'Delete'); },
  scredit: id => screenModal((D.screens || []).find(y => y.id === id)),
  roomok: (id, el) => api('POST', '/api/room/approve', { id, ok: el.dataset.ok === '1' }).then(() => render()).catch(fail),
  roomcode: () => api('POST', '/api/room/code').then(() => render()).catch(fail),
  roomstop: id => api('POST', '/api/room/stop', { slot: +id }).then(() => render()).catch(fail),
  roomlay: id => api('PUT', '/api/room', { layout: id }).then(() => render()).catch(fail),
  roomon: () => api('POST', '/api/recall', { id: 'L-room' }).then(() => render()).catch(fail),
  roomstart: async () => { try { await api('POST', '/api/room/start'); toast('Meeting started'); refreshRoomLive(); } catch (e) { fail(e); } },
  roomcc: async on => { try { await api('POST', '/api/ai/captions', { on: on === '1' }); toast(on === '1' ? 'Captions on' : 'Captions off'); render(); } catch (e) { fail(e); } },
  aiprev: async () => { try { await api('POST', '/api/ai/captions/preview'); toast('Sample captions on the wall for 8 seconds'); } catch (e) { fail(e); } },
  roomcam: async on => { try { await api('POST', '/api/room/camera', { on: on === '1' }); toast(on === '1' ? 'Room camera on' : 'Room camera off'); refreshRoomLive(); } catch (e) { fail(e); } },
  roomend: async (id, el) => { if (el.dataset.armed) { await api('POST', '/api/room/end').catch(fail); refreshRoomLive(); return; } el.dataset.armed = '1'; el.textContent = 'Click again to end the meeting'; setTimeout(() => { if (el.isConnected) { delete el.dataset.armed; el.textContent = 'End meeting'; } }, 4000); },
  tourgo: async () => { const s = D.settings; try { await api('PUT', '/api/tour', { layouts: U.tourSel || s.tourLayouts || [], sec: +($('#tS')?.value || s.tourSec || 30), on: !s.tourOn }); toast(s.tourOn ? 'Layout tour stopped' : 'Layout tour started'); } catch (e) { fail(e); } },
  clear: () => { if (!cur().wins.length) return; pushHist(); cur().wins = []; U.sel = null; renderStage(); renderProps(); commit('Cleared all windows'); toast('Wall cleared. Undo brings it back.'); },
  selwin: id => select(id), desel: () => select(null),
  delwin: () => { const l = cur(), del = selWins().filter(w => !w.locked); if (!del.length) { if (selWins().length) toast('Locked windows cannot be removed; unlock them first'); return; } pushHist(); l.wins = l.wins.filter(x => !del.includes(x)); U.sel = null; U.msel = []; renderStage(); renderProps(); commit(del.length > 1 ? `Removed ${del.length} windows` : `Removed ${winName(del[0])}`); if (selWins().length) toast('Locked windows were kept'); },
  cropwin: () => { const w = cur().wins.find(x => x.id === U.sel); w && cropEditor(w); },
  cropreset: () => { const w = cur().wins.find(x => x.id === U.sel); if (!w) return; pushHist(); w.crop = [0, 0, 0, 0]; renderStage(); renderProps(); commit(`Whole picture for ${winName(w)}`); },
  fitgrid: () => { const w = cur().wins.find(x => x.id === U.sel); w && fit(w, 'grid'); },
  fitcell: () => { const w = cur().wins.find(x => x.id === U.sel); w && fit(w, 'cell'); },
  fitwall: () => { const w = cur().wins.find(x => x.id === U.sel); w && fit(w, 'wall'); },
  fitback: () => { const w = cur().wins.find(x => x.id === U.sel); w && backToPrev(w); },
  z: id => { const l = cur(), w = l.wins.find(x => x.id === U.sel); if (!w) return; pushHist(); const o = [...l.wins].sort((a, b) => a.z - b.z), i = o.indexOf(w); o.splice(i, 1); const ni = { front: o.length, back: 0, up: Math.min(o.length, i + 1), down: Math.max(0, i - 1) }[id]; o.splice(ni, 0, w); o.forEach((x, k) => x.z = k + 1); renderStage(); commit(`Layer of ${winName(w)}: ${id}`); },
  saveas: () => modal('Save layout as', `<label class="f"><span>Name</span><input type="text" id="mN" value="${esc(cur().name)} copy"></label><label class="f"><span>Description</span><input type="text" id="mD" value="${esc(cur().desc || '')}"></label>`, async () => {
    const l = await api('POST', '/api/layouts', { name: $('#mN').value, desc: $('#mD').value, wins: cur().wins, wallId: D.wall.id });
    D.layouts.push(l); U.active = l.id; U.pending = 0;
    if (U.live) { await api('POST', '/api/recall', { id: l.id }); D.onWall = l.id; }
    refreshWall(); toast('Saved ' + l.name);
  }),
  newlay: () => modal('New layout', `<label class="f"><span>Name</span><input type="text" id="mN" placeholder="Night shift"></label><label class="f"><span>Start from</span><select id="mT"><option value="empty">Empty wall</option><option value="copy">Copy of ${esc(cur().name)}</option></select></label>`, async () => {
    const l = await api('POST', '/api/layouts', { name: $('#mN').value, desc: '', wins: $('#mT').value === 'copy' ? cur().wins : [], wallId: D.wall.id });
    D.layouts.push(l); U.active = l.id; U.sel = null; U.pending = 0;
    if (U.live) { await api('POST', '/api/recall', { id: l.id }); D.onWall = l.id; }
    if (U.page !== 'wall') go('wall'); else refreshWall();
  }, 'Create'),
  recall: async id => { try { await api('POST', '/api/recall', { id }); U.active = id; toast(lay(id).name + ' is on the wall'); } catch (e) { fail(e); } },
  editlay: id => { U.active = id; if (U.live && id !== D.onWall) { U.live = false; saveUi(); toast('Preview mode: edits stay off the wall until you press Take'); } go('wall'); },
  duplay: async id => { const o = lay(id); try { await api('POST', '/api/layouts', { name: o.name + ' copy', desc: o.desc, wins: o.wins, wallId: o.wallId, folder: o.folder || '' }); } catch (e) { fail(e); } },
  dellay: id => { const l = lay(id); modal('Delete ' + l.name + '?', `<p style="margin:0">This removes the layout and ${D.schedules.filter(s => s.lay === id).length} schedule(s) that use it.</p>`, () => api('DELETE', '/api/layouts/' + id), 'Delete'); },
  delsched: id => api('DELETE', '/api/schedules/' + id).catch(fail),
  addsrcm: () => srcModal(), editsrc: id => srcModal(src(id)),
  delsrc: id => { const s = src(id), n = D.layouts.reduce((a, l) => a + l.wins.filter(w => w.src === id).length, 0); modal('Delete ' + s.name + '?', `<p style="margin:0">${n ? `It is used in ${n} window${n > 1 ? 's' : ''}; those windows will be removed.` : 'It is not used in any layout.'}</p>`, () => api('DELETE', '/api/sources/' + id), 'Delete'); },
  pvsrc: id => { U.pv = id; go('wall'); },
  kvm: id => openKvm(id),
  pickwall: id => setWall(id),
  addnetwall: () => { ACT.addwall(); setTimeout(() => { const c = $('#awNet'); if (c) c.checked = true; const n = $('#awN'); if (n && !n.value) n.placeholder = 'Lobby network wall'; }, 0); },
  addwall: () => modal('Add another wall', `<p class="muted" style="margin:0">Another set of displays on this controller, with its own layouts. Pick its outputs on the Displays page afterwards.</p><div class="g2"><label class="f"><span>Name</span><input type="text" id="awN" maxlength="60" placeholder="Lobby wall"></label><label class="f"><span>Columns × rows</span><select id="awG">${['1x1', '2x1', '2x2', '3x2', '3x3', '4x2', '4x3', '4x4'].map(g => `<option${g === '2x2' ? ' selected' : ''}>${g.replace('x', '×')}</option>`).join('')}</select></label></div><label class="ck"><input type="checkbox" id="awNet">Network wall: its displays are display nodes on the network (none of this controller's outputs)</label>`,
    async () => { const [c, r] = $('#awG').value.split('×').map(Number); const w = await api('POST', '/api/walls', { name: $('#awN').value, cols: c, rows: r, dw: 1920, dh: 1080, bg: '#000000', network: !!($('#awNet') && $('#awNet').checked) }); toast('Wall added: ' + w.name); U.wallId = w.id; try { localStorage.setItem('wp.wall', w.id); } catch (e) { } }, 'Add wall'),
  delwall: id => { const w = D.walls.find(x => x.id === id), n = (D.allLayouts || []).filter(l => l.wallId === id).length; modal('Delete ' + w.name + '?', `<p style="margin:0">Its ${n} layout${n === 1 ? '' : 's'} and their schedules are deleted too. The outputs go back to the main wall.</p>`, async () => { await api('DELETE', '/api/walls/' + encodeURIComponent(id)); U.wallId = 'main'; toast('Wall deleted'); }, 'Delete'); },
  newalarm: () => alarmModal(), editalarm: id => alarmModal((D.alarmRules || []).find(r => r.id === id)),
  delalarm: id => { const r = D.alarmRules.find(x => x.id === id); modal('Delete ' + r.name + '?', '<p style="margin:0">Systems that call this alarm by name will get "not found" afterwards.</p>', async () => { await api('DELETE', '/api/alarms/' + encodeURIComponent(id)); toast('Alarm rule deleted'); }, 'Delete'); },
  alarmtest: async id => { const r = D.alarmRules.find(x => x.id === id); try { await api('POST', '/api/alarm/' + encodeURIComponent(r.name) + '?reason=' + encodeURIComponent('Test from the console')); toast('Alarm started: ' + r.name); } catch (e) { fail(e); } },
  alarmack: id => api('POST', `/api/alarms/active/${encodeURIComponent(id)}/ack`).catch(fail),
  alarmclear: id => api('POST', `/api/alarms/active/${encodeURIComponent(id)}/clear`).then(() => toast('Alarm cleared')).catch(fail),
  ptz: id => openPtz(id),
  findcams: () => findCameras(),
  docpg: (id, el) => api('POST', `/api/sources/${id}/page`, el.dataset.p ? { page: +el.dataset.p } : { delta: +el.dataset.d }).catch(fail),
  adduser: () => userModal(), edituser: id => userModal(D.users.find(u => u.id === id)),
  deluser: id => { const u = D.users.find(x => x.id === id); modal('Delete ' + u.name + '?', `<p style="margin:0">${u.kind === 'directory' ? 'They can sign in again with their directory account while they are in a mapped group. To keep them out, switch the account off instead.' : 'The account is removed. The event log keeps what they did.'}</p>`, async () => { await api('DELETE', '/api/users/' + encodeURIComponent(id)); toast('User deleted'); }, 'Delete'); },
  reset2fa: id => { const u = D.users.find(x => x.id === id); modal('Reset two-step sign-in for ' + u.name + '?', `<p style="margin:0">Use this when they lost or replaced their phone. They are signed out, and set it up again at their next sign-in${D.security?.require2fa ? '' : ' if they want to'}.</p>`, async () => { await api('POST', `/api/users/${encodeURIComponent(id)}/2fa/reset`); toast('Two-step sign-in reset'); }, 'Reset'); },
  twostep: () => D.me.totpOn ? twoStepOff() : twoStepSetup(false),
  addgroup: () => groupModal(), editgroup: id => groupModal(D.groups.find(g => g.id === id)),
  delgroup: id => { const g = D.groups.find(x => x.id === id); modal('Delete ' + g.name + '?', '<p style="margin:0">Members of this directory group lose the access it gave at their next sign-in.</p>', async () => { await api('DELETE', '/api/groups/' + encodeURIComponent(id)); toast('Group deleted'); }, 'Delete'); },
  dirtest: () => modal('Try a directory sign-in', `<p class="muted" style="margin:0">Save the settings first. This checks a name and password with the directory and shows the groups it finds, without signing in.</p><div class="g2"><label class="f"><span>User name</span><input type="text" id="dtU" autocomplete="off"></label><label class="f"><span>Password</span><input type="password" id="dtP" autocomplete="off"></label></div><div id="dtR"></div>`,
    async () => { const r = await api('POST', '/api/directory/test', { username: $('#dtU').value, password: $('#dtP').value }); $('#dtR').innerHTML = `<dl class="kv"><dt>Account</dt><dd>${esc(r.account)} (${esc(r.displayName)})</dd><dt>Directory groups</dt><dd>${r.groups.map(esc).join(', ') || 'None'}</dd><dt>Wall Pro access</dt><dd>${r.role ? `${esc(r.role)} through ${r.mapped.map(esc).join(', ')}` : '<b>None</b>: no group above is mapped, so this person cannot sign in.'}</dd></dl>`; return false; }, 'Try'),
  licchk: async () => { const r = await api('POST', '/api/licence/checkin'); toast(r.changed); await loadLicence(); D = prep(await api('GET', '/api/state')); },
  licact: () => modal('Activate online', `<p class="muted" style="margin:0">Type the activation code Hipersign sent. This PC (Machine ID <code class="k">${esc(LIC?.machine || '')}</code>) needs internet for a moment.</p>
    <label class="f"><span>Activation code</span><input id="lcC" placeholder="HSWP-XXXX-XXXX-XXXX-XXXX" autocomplete="off" required style="font-family:Consolas,monospace;text-transform:uppercase"></label>`,
    async () => { await api('POST', '/api/licence/activate', { code: $('#lcC').value }); toast('Licence activated'); await loadLicence(); D = prep(await api('GET', '/api/state')); }, 'Activate'),
  liclocal: () => (modal('Activate without internet', `<ol style="margin:0;padding-left:20px;display:grid;gap:8px">
    <li>Type the activation code and download a request file: <div class="row" style="margin-top:6px"><input id="lqC" placeholder="HSWP-XXXX-XXXX-XXXX-XXXX" style="font-family:Consolas,monospace;text-transform:uppercase;max-width:300px"> <button type="button" class="btn sm" id="lqD">Download request file</button></div></li>
    <li>On any PC with internet, open <b>${esc((LIC?.server || '') + '/offline')}</b>, load the request file, and download the licence file.</li>
    <li>Bring the licence file back here: <div class="row" style="margin-top:6px"><input type="file" id="lqF" accept=".hwl,.txt"></div></li></ol>`,
    async () => { const f = $('#lqF').files[0]; if (!f) throw new Error('Choose the licence file (step 3).'); await api('POST', '/api/licence', { key: (await f.text()).trim() }); toast('Licence added'); await loadLicence(); D = prep(await api('GET', '/api/state')); }, 'Load licence file'), $('#lqD').onclick = () => { location.href = '/api/licence/request?code=' + encodeURIComponent($('#lqC').value.trim()); }),
  licrel: () => modal('Move the licence to another PC', `<p style="margin:0">This removes the licence from this PC${LIC?.online ? ' and frees its place on the activation code, so the code can be activated on another PC' : ''}. The wall then shows "Unlicensed copy" here.</p>${LIC?.online ? '' : '<p class="muted" style="margin:0">This key was not activated online: ask Hipersign for a key for the new PC.</p>'}`,
    async () => { await api('POST', '/api/licence/release'); toast('Licence removed from this PC'); await loadLicence(); D = prep(await api('GET', '/api/state')); }, 'Remove from this PC'),
  licsrv: () => modal('Licence server', `<p class="muted" style="margin:0">Leave it as it is unless Hipersign or your partner gave you another address.</p><label class="f"><span>Address</span><input id="lsU" value="${esc(LIC?.server || '')}"></label>`,
    async () => { await api('PUT', '/api/licence/server', { url: $('#lsU').value }); toast('Saved'); await loadLicence(); }, 'Save'),
  // Request renewal: sent through the licence server when it can be reached, and always shown as text to copy and send
  // by hand (WhatsApp, email, letter) to the supplier: the manual way works without any licence server.
  supreq: (id, b) => ACT.renewreq(id, b, 'support'),
  renewreq: (id, b, kind) => { const P = PRODUCTS.find(x => x.id === id);
    modal(kind === 'support' ? `Renew the support plan: Hipersign ${P.name}` : `Request renewal: Hipersign ${P.name}`, `<p class="muted" style="margin:0">Your supplier${CONTACT?.company ? ' (' + esc(CONTACT.company) + ')' : ''} renews it; the new licence then arrives here by itself (online activation) or as a key to add.</p>
      <label class="f"><span>Your name and phone or email</span><input type="text" id="rqC" maxlength="200" required></label>
      <label class="f"><span>Note (optional)</span><textarea id="rqN" maxlength="1000" rows="2" placeholder="e.g. renew for one year, add 2 operator PCs"></textarea></label>
      <label class="f"><span>Request (to copy and send by hand if needed)</span><textarea id="rqT" rows="7" readonly style="font:12px Consolas,monospace">${esc(reqText(id, '', '', kind))}</textarea></label>
      <div class="row"><button type="button" class="btn sm" id="rqCopy">Copy request</button><span class="muted small" id="rqMsg"></span></div>`,
      async () => {
        if (!$('#rqC').value.trim()) throw new Error('Type how your supplier can reach you.');
        try { await api('POST', '/api/licence/renewal', { product: id, contact: $('#rqC').value, note: $('#rqN').value, kind: kind === 'support' ? 'support' : undefined }); toast('Request sent to your supplier'); }
        catch (e) { $('#rqMsg').textContent = ''; throw new Error('The licence server could not be reached (' + e.message + '). Copy the request and send it to your supplier by WhatsApp or email.'); }
      }, 'Send request');
    const upd = () => $('#rqT').value = reqText(id, $('#rqC').value, $('#rqN').value, kind);
    $('#rqC').oninput = upd; $('#rqN').oninput = upd;
    $('#rqCopy').onclick = async () => { upd(); try { await navigator.clipboard.writeText($('#rqT').value); $('#rqMsg').textContent = 'Copied'; } catch (e) { $('#rqT').select(); document.execCommand('copy'); $('#rqMsg').textContent = 'Copied'; } };
  },
  addlic: () => modal('Add licence key', `<p class="muted" style="margin:0">Paste the key Hipersign sent for this PC (Machine ID <code class="k">${esc(LIC?.machine || '')}</code>).</p><label class="f"><span>Licence key</span><textarea id="lkK" rows="5" spellcheck="false" style="font-family:ui-monospace,monospace;font-size:12px"></textarea></label>`,
    async () => { await api('POST', '/api/licence', { key: $('#lkK').value }); toast('Licence added'); await loadLicence(); }, 'Add key'),
  hwcheck: async () => {
    modal('Hardware check', '<p class="muted" id="hcBody" style="margin:0">Checking this PC…</p>', null);
    let r; try { r = await api('GET', '/api/hwcheck'); } catch (e) { $('#hcBody').textContent = e.message; return; }
    const ic = { ok: '✓', warn: '!', fail: '✕' };
    $('#hcBody').outerHTML = `<div id="hcBody"><p class="hcv ${r.verdict}"><b>${ic[r.verdict]}</b> ${esc(r.summary)}</p>
      <ul class="hcl">${r.items.map(i => `<li class="${i.result}"><b class="ic">${ic[i.result]}</b><div><b>${esc(i.area)}</b> <span>${esc(i.detail)}</span>${i.fix ? `<div class="muted small">${esc(i.fix)}</div>` : ''}</div></li>`).join('')}</ul>
      <div class="row"><button type="button" class="btn" id="hcDl">Download report</button></div></div>`;
    $('#hcDl').onclick = () => {
      const txt = `Hipersign Pro Suite hardware check\n${r.machine} · ${r.os}\n${new Date(r.at).toLocaleString()}\n\n${r.summary}\n\n` +
        r.items.map(i => `[${i.result.toUpperCase()}] ${i.area}: ${i.detail}${i.fix ? '\n        ' + i.fix : ''}`).join('\n') + '\n';
      const a = document.createElement('a'); a.href = URL.createObjectURL(new Blob([txt], { type: 'text/plain' })); a.download = `wallpro-hardware-check-${r.machine}.txt`; a.click();
    };
  },
  panelpair: () => modal('Pair a touch panel', `<p class="muted" style="margin:0">On the tablet, open <b>/panel</b> on this controller's address. It shows a six-digit code.</p>
    <label class="f"><span>Code shown on the panel</span><input type="text" id="ppC" inputmode="numeric" maxlength="7" autocomplete="off" style="font-size:22px;letter-spacing:.2em"></label>
    <label class="f"><span>Name</span><input type="text" id="ppN" maxlength="60" placeholder="Boardroom table"></label>
    <label class="f"><span>Where is it?</span><select id="ppM"><option value="table">In the room: full room control</option><option value="door">Outside the door: booking status and Book now</option></select></label>`,
    async () => { const r = await api('POST', '/api/panels', { code: $('#ppC').value, name: $('#ppN').value, mode: $('#ppM').value }); toast(r.name + ' paired'); loadPanels(); }, 'Pair'),
  panelren: (id, b) => modal('Edit panel', `<label class="f"><span>Name</span><input type="text" id="prN" maxlength="60" value="${esc(b.dataset.name)}"></label>
    <label class="f"><span>Where is it?</span><select id="prM"><option value="table"${b.dataset.mode !== 'door' ? ' selected' : ''}>In the room: full room control</option><option value="door"${b.dataset.mode === 'door' ? ' selected' : ''}>Outside the door: booking status and Book now</option></select></label>`,
    async () => { await api('PUT', '/api/panels/' + b.dataset.id, { name: $('#prN').value, mode: $('#prM').value }); loadPanels(); }),
  paneldel: (id, b) => modal('Remove ' + b.dataset.name + '?', '<p style="margin:0">The tablet goes back to its pairing screen and can be paired again.</p>',
    async () => { await api('DELETE', '/api/panels/' + b.dataset.id); toast('Panel removed'); loadPanels(); }, 'Remove'),
  byomoff: async () => { try { await api('POST', '/api/room/byom/disconnect'); toast('Laptop disconnected'); render(); } catch (e) { fail(e); } },
  calbook: async () => { try { await api('POST', '/api/room/book', { minutes: 30 }); toast('Booked for 30 minutes'); render(); } catch (e) { fail(e); } },
  calext: async () => { try { await api('POST', '/api/room/extend', { minutes: 15 }); toast('Extended by 15 minutes'); render(); } catch (e) { fail(e); } },
  calend: async () => { try { await api('POST', '/api/room/release'); toast('The room is free'); render(); } catch (e) { fail(e); } },
  centralleave: () => modal('Leave the central console?', '<p style="margin:0">It stops reporting there. To join again you need a new code.</p>', async () => { await api('POST', '/api/central/leave'); toast('Left'); loadCentral(); }, 'Leave'),
  siteadd: async () => {
    const sites = [...new Set((FLEET ? FLEET.devices : []).map(d => d.site))];
    modal('Add a controller', `<p class="muted" style="margin:0">Make a one-time code, then on the controller open <b>System → Central management</b> and type this console's address and the code. The code works once and for two days.</p>
      <label class="f"><span>Site (optional)</span><input type="text" id="saS" list="saL" placeholder="Dubai office" maxlength="60"></label><datalist id="saL">${sites.map(s => `<option value="${esc(s)}">`).join('')}</datalist>
      <div id="saOut"></div>`, async () => {
        const r = await api('POST', '/api/fleet/codes', { site: $('#saS').value.trim() });
        $('#saOut').innerHTML = `<div class="code-out"><div class="muted small">Address</div><code class="k">${esc(r.address)}</code><div class="muted small" style="margin-top:8px">Code</div><div class="bigcode">${esc(r.code)}</div><div class="muted small">Valid until ${new Date(r.expires).toLocaleString()}</div></div>`;
        $('#mok').remove(); $('#mcancel').textContent = 'Done'; $('#saS').disabled = true;
        return false;
      }, 'Make a code');
  },
  rbadd: () => rbModal(null),
  rbedit: (id) => rbModal(+id),
  rbdel: (id) => { const bs = U.roomButtons.slice(), x = bs[+id]; modal('Delete ' + x.label + '?', '<p style="margin:0">The button disappears from the touch panels.</p>', async () => { bs.splice(+id, 1); await saveButtons(bs); }, 'Delete'); },
  rbpress: async (id) => { try { const r = await api('POST', '/api/room/buttons/' + id); toast(r.ok ? 'Done: ' + r.results.join('; ') : r.results.join('; ')); } catch (e) { fail(e); } },
  restart: async () => { try { await api('POST', '/api/engine/restart'); toast('Restarting the wall engine…'); } catch (e) { fail(e); } },
  copy: (id, b) => copy(b.dataset.txt), apirun: (id, b) => runApi(b.dataset.txt),
  csv: () => { const rows = [['Time', 'User', 'Category', 'Event', 'Result'], ...LOGS.map(l => [l.t, l.user, l.cat, l.ev, l.res])]; download('wallpro-log.csv', rows.map(r => r.map(v => `"${String(v).replace(/"/g, '""')}"`).join(',')).join('\r\n'), 'text/csv'); },
  newkey: () => modal('Make a new API key?', '<p style="margin:0">Control systems using the old key stop working until you give them the new one.</p>', async () => { await api('PUT', '/api/settings', { newApiKey: true }); toast('New API key made'); }, 'Make new key'),
  pw: () => changePassword(false)
};
document.addEventListener('click', async e => { const v = e.target.closest('[data-vid]'); if (!v) return; try { await api('POST', `/api/sources/${encodeURIComponent(v.dataset.id)}/playback`, { action: v.dataset.vid }); toast('Video: ' + v.getAttribute('aria-label')); } catch (err) { fail(err); } });
document.addEventListener('click', e => { const b = e.target.closest('[data-act]'); if (!b || b.disabled) return; const f = ACT[b.dataset.act]; if (f) { e.preventDefault(); f(b.dataset.id, b, e); } });
function copy(t) { navigator.clipboard?.writeText(t).then(() => toast('Copied'), () => toast('Copy was blocked by the browser', 'err')); }
function download(name, text, type) { const a = document.createElement('a'); a.href = URL.createObjectURL(new Blob([text], { type })); a.download = name; a.click(); setTimeout(() => URL.revokeObjectURL(a.href), 2000); }
document.addEventListener('keydown', e => {
  if (KVM.open) return;
  // Tick boxes and buttons keep the shortcuts working; typing fields, lists and sliders do not.
  if (U.page !== 'wall' || e.target.closest('input:not([type=checkbox]):not([type=radio]),select,textarea') || $('#modalRoot').innerHTML) return;
  const mod = e.ctrlKey || e.metaKey, key = e.key.toLowerCase();
  if (mod && key === 'z' && !e.shiftKey) { e.preventDefault(); ACT.undo(); return; }
  if (mod && (key === 'y' || (key === 'z' && e.shiftKey))) { e.preventDefault(); ACT.redo(); return; }
  if (mod && key === 'a') { e.preventDefault(); ACT.selall(); return; }
  if (mod && key === 'v') { e.preventDefault(); edPaste(); return; }
  const ws = selWins(); if (!ws.length) return;
  if (mod && key === 'c') { e.preventDefault(); edCopy(); return; }
  if (mod && key === 'x') { e.preventDefault(); edCopy(true); ACT.delwin(); toast('Cut'); return; }
  if (mod && key === 'd') { e.preventDefault(); edCopy(true); edPaste(true); return; }
  if (mod && key === 'g') { e.preventDefault(); edGroup(!e.shiftKey); return; }
  if (mod && key === 'l') { e.preventDefault(); edLock(!ws.every(w => w.locked)); return; }
  if (e.key === 'Delete' || e.key === 'Backspace') { e.preventDefault(); ACT.delwin(); return; }
  if (e.key === 'Escape') { select(null); return; }
  const k = { ArrowLeft: [-1, 0], ArrowRight: [1, 0], ArrowUp: [0, -1], ArrowDown: [0, 1] }[e.key];
  if (k) {
    e.preventDefault(); const mv = ws.filter(w => !w.locked); if (!mv.length) return; pushHist(); const d = e.shiftKey ? 100 : 10;
    // Move the selection as one block, kept inside the wall.
    const bx = Math.min(...mv.map(w => w.x)), by = Math.min(...mv.map(w => w.y)), bx2 = Math.max(...mv.map(w => w.x + w.w)), by2 = Math.max(...mv.map(w => w.y + w.h));
    const ddx = Math.max(-bx, Math.min(WW() - bx2, k[0] * d)), ddy = Math.max(-by, Math.min(HH() - by2, k[1] * d));
    mv.forEach(w => { w.x += ddx; w.y += ddy; setStyle($(`#vw .win[data-w="${CSS.escape(w.id)}"]`), w); });
    commit(mv.length > 1 ? `Nudged ${mv.length} windows` : `Nudged ${winName(mv[0])}`); renderProps();
  }
});

// ---------- sources ----------
function renderSources(v) {
  const ed = can(2), room = ['share', 'welcome', 'airplay', 'miracast'];
  U.srcSel = U.srcSel || new Set();
  const more = s => ed ? `<details class="more"><summary class="btn sm" aria-label="More for ${esc(s.name)}">⋯</summary><div class="menu">${s.type !== 'hdmi' && !room.includes(s.type) && s.type !== 'document' ? `<button data-act="dupsrc" data-id="${esc(s.id)}">Duplicate</button>` : ''}<button data-act="foldsrc" data-id="${esc(s.id)}">Move to folder…</button><button data-act="expsrc" data-id="${esc(s.id)}">Export…</button></div></details>` : '';
  const row = s => `<tr><td class="cb">${ed ? `<input type="checkbox" data-ssel="${esc(s.id)}"${U.srcSel.has(s.id) ? ' checked' : ''} aria-label="Select ${esc(s.name)}">` : ''}${favBtn(s.id)}</td><td>${thumbTile(s, true)}</td><td><b>${esc(s.name)}</b>${s.folder ? `<br><span class="muted small">📁 ${esc(s.folder)}</span>` : ''}</td><td>${esc(s.typeLabel)}</td><td class="addr">${esc(FILES.includes(s.type) ? 'Media library' : s.type === 'desktop' ? deskLabel(s.addr) : s.type === 'sender' ? senderLabel(s) : s.addr)}${s.backup ? `<br>Backup: ${esc(s.backup)}` : ''}</td><td>${esc(s.fmt)}</td><td><span class="pill ${stateClass(s)}">${esc(stateLabel(s))}</span></td><td class="acts">${s.ptz && can(1) ? `<button class="btn sm" data-act="ptz" data-id="${esc(s.id)}">Camera</button> ` : ''}${KVM_TYPES.includes(s.type) && can(1) ? `<button class="btn sm" data-act="kvm" data-id="${esc(s.id)}">Control</button> ` : ''}<button class="btn sm" data-act="pvsrc" data-id="${esc(s.id)}">Use</button> ${ed ? `<button class="btn sm" data-act="editsrc" data-id="${esc(s.id)}">Edit</button> ${s.type !== 'hdmi' && !room.includes(s.type) ? `<button class="btn sm dan" data-act="delsrc" data-id="${esc(s.id)}">Delete</button>` : ''}${more(s)}` : ''}</td></tr>`;
  const hd = D.sources.filter(x => x.type === 'hdmi');
  const shown = () => { const q = ($('#sq')?.value || '').toLowerCase(); return favFirst(D.sources.filter(x => inFolder(x, U.srcFold2 || '') && (!q || (x.name + ' ' + x.addr + ' ' + (x.folder || '')).toLowerCase().includes(q)))); };
  // Grouped by folder when showing everything; a flat list when one folder is chosen.
  const body = () => {
    const list = shown(); if (!list.length) return `<tr><td colspan="8" class="muted">No sources here.</td></tr>`;
    if (U.srcFold2) return list.map(row).join('');
    const fl = folderList(list), favs0 = list.filter(x => isFav(x.id));
    const sect = (t, xs) => xs.length ? `<tr class="fold"><td colspan="8">${t} <span class="muted">${xs.length}</span></td></tr>` + xs.map(row).join('') : '';
    return (fl.length || favs0.length ? sect('★ Favourites', favs0) : '') + fl.map(f => sect('📁 ' + esc(f), list.filter(x => !isFav(x.id) && x.folder === f))).join('') + (fl.length || favs0.length ? sect('Not in a folder', list.filter(x => !isFav(x.id) && !x.folder)) : list.map(row).join(''));
  };
  v.innerHTML = `<div class="pghead"><div><h1>Sources</h1><p>${D.sources.length} sources · ${hd.length} capture input${hd.length === 1 ? '' : 's'} detected automatically</p></div>${ed ? '<div class="row"><label class="btn" for="upl">Upload video, image or PDF</label><input type="file" id="upl" accept="video/*,image/*,application/pdf,.pdf,.pptx,.ppt,.ppsx,.odp,.docx,.doc" hidden><button class="btn" data-act="importf" title="Add sources or a layout from a Wall Pro export file">Import…</button><button class="btn" data-act="findcams">Find cameras</button><button class="btn pri" data-act="addsrcm">Add source</button></div>' : ''}</div>
  <div class="row" style="margin-bottom:10px;flex-wrap:wrap"><input type="search" id="sq" placeholder="Search name, address or folder" style="max-width:280px" aria-label="Search sources">${folderSel('sfold', D.sources, U.srcFold2 || '')}<label class="ck" title="Show a small live picture of each source instead of its icon"><input type="checkbox" id="thOn2"${U.thumbs === false ? '' : ' checked'}>Live previews</label>
  ${ed ? `<span class="sp"></span><span class="row tight" id="sbulk"${U.srcSel.size ? '' : ' hidden'}><span class="muted small" id="scount">${U.srcSel.size} selected</span><button class="btn sm" data-act="foldsel">Move to folder…</button><button class="btn sm" data-act="expsel">Export</button><button class="btn sm" data-act="clrsel">Clear</button></span>` : ''}</div>
  <div class="panel scroll"><table class="stack"><thead><tr><th class="cb">${ed ? '<input type="checkbox" id="sall" aria-label="Select all shown">' : ''}</th><th>Type</th><th>Name</th><th>Kind</th><th>Input or address</th><th>Format</th><th>Status</th><th></th></tr></thead><tbody id="stb">${body()}</tbody></table></div>
  <p class="muted" style="font-size:13px">Web pages use Microsoft Edge WebView2. VNC servers must allow "VNC password" sign-in. RDP needs Remote Desktop enabled on the target PC. Favourites (★) are your own; folders are shared by everyone.</p>`;
  const bulk = () => { const b = $('#sbulk'); if (b) { b.hidden = !U.srcSel.size; $('#scount').textContent = U.srcSel.size + ' selected'; } };
  $('#sq').oninput = () => { $('#stb').innerHTML = body(); thumbTick(); };
  $('#sfold').onchange = e => { U.srcFold2 = e.target.value; $('#stb').innerHTML = body(); thumbTick(); };
  $('#thOn2').onchange = e => { U.thumbs = e.target.checked; saveUi(); renderSources(v); };
  $('#stb').onclick = e => { const t = e.target.closest('.tile.xl'); if (t) bigPreview(t.dataset.th); };
  $('#stb').onchange = e => { const c = e.target.closest('[data-ssel]'); if (!c) return; c.checked ? U.srcSel.add(c.dataset.ssel) : U.srcSel.delete(c.dataset.ssel); bulk(); };
  const sa = $('#sall'); if (sa) sa.onchange = () => { shown().forEach(x => sa.checked ? U.srcSel.add(x.id) : U.srcSel.delete(x.id)); $('#stb').innerHTML = body(); bulk(); thumbTick(); };
  setTimeout(thumbTick, 300);
  const up = $('#upl');
  if (up) up.onchange = async () => {
    const f = up.files[0]; if (!f) return;
    const fd = new FormData(); fd.append('file', f); fd.append('name', f.name);
    let box = $('#uplFloat'); if (!box) { box = document.createElement('div'); box.id = 'uplFloat'; document.body.appendChild(box); }
    try { const s = await uploadWithProgress('/api/media', fd, box, 'Uploading ' + f.name); toast(s.name + ' added'); } catch (e) { fail(e); }
    up.value = '';
  };
}
const RES = [['1280x720', '1280×720'], ['1920x1080', '1920×1080'], ['2560x1440', '2560×1440'], ['3840x2160', '3840×2160']];
const resSel = s => `<label class="f"><span>Resolution</span><select id="fRes">${RES.map(([k, l]) => `<option value="${k}"${k === (s.width || 1920) + 'x' + (s.height || 1080) ? ' selected' : ''}>${l}</option>`).join('')}</select></label>`;
// 1.7: PTZ cameras that speak VISCA over IP (cameras and capture inputs).
const viscaField = s => `<label class="f"><span>PTZ over VISCA (optional): the camera's address, e.g. 192.168.1.60:52381 (Sony) or tcp:192.168.1.60:5678</span><input type="text" id="fVi" value="${esc(s.visca || '')}" placeholder="192.168.1.60:52381"></label>`;
// 10 Dec 2026 (note 5): every kind of input is offered in Add source. Some are not typed in here (an operator PC, a
// capture card, a file, meeting-room sharing): choosing them explains how they arrive, with the button that does it.
const SRC_TYPES = [
  ['Network', [['stream', 'IP stream or camera (RTSP, HLS, UDP, SRT)'], ['web', 'Web page'], ['vnc', 'Another PC\'s screen (VNC)'], ['rdp', 'Remote desktop (RDP)'], ['operator', 'Operator PC (Hipersign Operator app)']]],
  ['This controller', [['capture', 'HDMI / SDI capture input'], ['desktop', 'An application window or monitor of this PC'], ['file', 'Video, image or PDF file']]],
  ['Made by Wall Pro', [['clock', 'Clock'], ['ticker', 'Text ticker'], ['cycle', 'Source cycle (one window, several sources in turn)']]],
  ['Sharing', [['roomshare', 'Wireless sharing (browser, AirPlay, Miracast) and laptop cable']]]];
const SRC_GUIDED = ['operator', 'capture', 'file', 'roomshare'];
const SRC_ADDON = { operator: 'operatorPcs', roomshare: 'share' };
const srcTypeOptions = () => SRC_TYPES.map(([g, xs]) => `<optgroup label="${g}">${xs.map(([k, l]) => `<option value="${k}">${l}${SRC_ADDON[k] && !addonOn(SRC_ADDON[k]) ? ' — 🔒 add-on' : ''}</option>`).join('')}</optgroup>`).join('');
function srcGuide(t) {
  const lan = ((D.server.lan || [])[0] || location.origin + '/').replace(/\/$/, ''), list = (ty, none) => { const xs = D.sources.filter(x => ty.includes(x.type)); return xs.length ? `<p class="muted small" style="margin:0">Already here: ${xs.map(x => `<b>${esc(x.name)}</b>`).join(', ')}</p>` : `<p class="muted small" style="margin:0">${none}</p>`; };
  if (t === 'operator') return `<div class="guide"><p style="margin:0">An operator's PC sends its screen, or part of it, to the wall with the <b>Hipersign Operator</b> app. Its source appears here by itself, named after the PC, the first time it sends.</p>
    <ol><li>On the operator's PC, download and run the app: <a class="btn sm" href="/app/operator.exe" download>Download Hipersign Operator</a></li><li>Type this controller's address: <code class="k">${esc(lan)}</code>, then sign in with a Wall Pro user.</li><li>Choose <b>Send to wall</b> (a whole monitor or part of the screen). The source shows as <b>Live from &lt;PC name&gt;</b>.</li></ol>
    <p class="muted small" style="margin:0">The PC needs to reach this controller on TCP ${esc(location.port || '8080')} and UDP 9100–9163 (Wall Pro opens them in the Windows firewall).</p>${list(['sender'], 'No operator PC has sent a picture yet.')}</div>`;
  if (t === 'capture') return `<div class="guide"><p style="margin:0">Capture cards (Blackmagic DeckLink, Magewell, AVerMedia, Yuan and other DirectShow cards) are found by themselves when the controller starts: every input shows up as a source. Rename them and choose their sound with ⋯ → Edit.</p>${list(['hdmi'], 'No capture input was found. Install the card\'s Windows driver, then restart the wall engine (System → Engine) or the PC.')}</div>`;
  if (t === 'file') return `<div class="guide"><p style="margin:0">Upload a video (MP4, MOV, MKV…), an image (JPG, PNG…) or a PDF. Each file becomes a source; a PDF pages through on the wall.</p><div class="row"><button type="button" class="btn pri" id="fUp">Choose a file…</button></div></div>`;
  return `<div class="guide"><p style="margin:0">Laptops, phones and tablets share with no source to add: the sharing screens (browser, AirPlay, Miracast and the laptop cable) are built in. Switch them on and set them up on the Meeting room page.</p><div class="row"><a class="btn pri" href="#room">Open Meeting room</a></div></div>`;
}
function srcFields(t, s = {}) { if (SRC_GUIDED.includes(t)) return (SRC_ADDON[t] ? addonNote(SRC_ADDON[t]) : '') + srcGuide(t); const f = srcFields0(t, s); return t === 'stream' || t === 'hdmi' ? f + viscaField(s) : f; }
function srcFields0(t, s = {}) {
  const v = k => esc(s[k] ?? '');
  if (t === 'hdmi') {
    const ins = D.engine.audioIn || [];
    return `<p class="muted" style="margin:0">${esc(s.typeLabel || '')}${s.fmt ? ' · ' + esc(s.fmt) : ''}. You can rename it and choose where its sound comes from.</p>
    <label class="f"><span>Sound from</span><select id="fAd"><option value="">No sound</option>${/^decklink:/.test(s?.addr || '') ? `<option value="embedded"${s.audioDevice === 'embedded' ? ' selected' : ''}>Sound in the SDI/HDMI signal</option>` : ''}${ins.map(d => `<option value="${esc(d.id)}"${d.id === s.audioDevice ? ' selected' : ''}>${esc(d.name)}</option>`).join('')}</select></label>${ins.length ? '' : '<span class="muted" style="font-size:12.5px">No audio inputs reported by the engine yet.</span>'}`;
  }
  if (t === 'share' || t === 'welcome' || t === 'airplay' || t === 'miracast') return `<p class="muted" style="margin:0">${esc(s.typeLabel || '')}. Built in for meeting rooms; you can rename it. Its settings are on the Meeting room page.</p>`;
  if (t === 'sender') return `<p class="muted" style="margin:0">${esc(s.typeLabel || 'Operator PC')}: ${esc(s.sender ? senderLabel(s) : '')}. The picture comes from the Hipersign Operator app on that PC (Send to wall); you can rename it here. Control from the wall works only while its operator allows it.</p>`;
  if (t === 'desktop') {
    const isWin = !/^monitor:/.test(s.addr || ''), wins = D.engine.windows || [], mons = (D.engine.status?.outputs || []).length || 1;
    return `<label class="f"><span>Show</span><select id="fDm"><option value="window"${isWin ? ' selected' : ''}>An application window (Teams, Zoom, PowerPoint…)</option><option value="monitor"${isWin ? '' : ' selected'}>A whole monitor of this PC</option></select></label>
    <label class="f" id="fDwL"${isWin ? '' : ' hidden'}><span>Part of the window title</span><input type="text" id="fDw" list="fDwList" value="${esc(isWin ? (s.addr || '').replace(/^(window|wgc):/, '') : '')}" placeholder="Microsoft Teams"><datalist id="fDwList">${wins.map(t => `<option value="${esc(t)}">`).join('')}</datalist></label>
    <label class="ck" id="fDgL"${isWin ? '' : ' hidden'}><input type="checkbox" id="fDg"${/^wgc:/.test(s.addr || '') ? ' checked' : ''}>Smooth video capture (Windows graphics capture: for video players and apps that show black)</label>
    <label class="f" id="fDnL"${isWin ? ' hidden' : ''}><span>Monitor</span><select id="fDn">${Array.from({ length: Math.max(mons, 1) }, (_, i) => `<option value="${i + 1}"${s.addr === 'monitor:' + (i + 1) ? ' selected' : ''}>Monitor ${i + 1}</option>`).join('')}</select></label>
    <span class="muted" style="font-size:12.5px">${wins.length ? 'Pick from the windows open on the controller, or type part of a title.' : 'The engine has not reported any open windows yet.'} A window keeps updating even when the wall covers it, but not while it is minimised. A monitor that is part of the wall would show the wall itself.</span>`;
  }
  if (t === 'clock') return `<div class="g2"><label class="f"><span>Shows</span><select id="fCs">${[['time', 'Time'], ['seconds', 'Time with seconds'], ['datetime', 'Time and date'], ['date', 'Date']].map(([k, l]) => `<option value="${k}"${(s.addr || 'time') === k ? ' selected' : ''}>${l}</option>`).join('')}</select></label><span></span>${colours(s)}</div><span class="muted" style="font-size:12.5px">Uses the controller's clock and time zone.</span>`;
  if (t === 'ticker') return `<label class="f"><span>Text${s.feed ? ' (comes from the news feed below)' : ''}</span><textarea id="fA" rows="3" placeholder="Welcome to Hipersign · Safety first · Visitors please sign in at reception"${s.feed ? ' disabled' : ''}>${s.feed ? '' : v('addr')}</textarea></label>
  <div class="row"><label class="f" style="flex:1"><span>Or headlines from a news feed (RSS or Atom address)</span><input type="url" id="fFd" value="${esc(s.feed || '')}" placeholder="https://feeds.bbci.co.uk/news/world/rss.xml"></label><label class="f" style="width:130px"><span>Read every, min</span><input type="number" id="fFm" min="1" max="1440" value="${s.feedMin || 10}"></label><button type="button" class="btn" id="fFt" style="align-self:end">Try</button></div>
  <span class="muted small" id="fFs">${esc(s.feedStatus || 'Control systems can also set the text: POST /api/sources/{id}/text, or TEXT <name> "…" over Telnet.')}</span><div class="g2"><label class="f"><span>Speed, pixels per second</span><input type="number" id="fSp" min="20" max="2000" value="${s.speed ?? 160}"></label><span></span>${colours(s)}</div>`;
  if (t === 'cycle') { const items = s.items || []; const opts = D.sources.filter(x => x.type !== 'cycle' && x.id !== s.id); return `<label class="f"><span>Seconds per source</span><input type="number" id="fIv" min="3" max="3600" value="${s.interval ?? 10}"></label><div class="glist" id="fIt">${opts.map(x => `<label class="ck"><input type="checkbox" data-cy="${esc(x.id)}"${items.includes(x.id) ? ' checked' : ''}><span class="tile sm" style="background:${TCOL[x.type]}">${TSHORT[x.type]}</span>${esc(x.name)}</label>`).join('')}</div><span class="muted" style="font-size:12.5px">One window shows these sources in turn. All of them keep running, so each switch is instant.</span>`; }
  if (t === 'media') return `<p class="muted" style="margin:0">${esc(s.fmt || 'Video')}. You can rename it.</p>
    <label class="f"><span>When the video ends</span><select id="fLp"><option value="1"${s.loop === false ? '' : ' selected'}>Play it again from the start (loop)</option><option value="0"${s.loop === false ? ' selected' : ''}>Stop and keep showing the last picture</option></select></label>
    <span class="muted small">Restart, pause and play it any time from the source preview on the Wall page, or with VIDEO &lt;name&gt; RESTART over Telnet/RS232.</span>`;
  if (t === 'pattern' || FILES.includes(t)) return `<p class="muted" style="margin:0">${esc(s.typeLabel || '')}${s.fmt ? ' · ' + esc(s.fmt) : ''}. You can rename it.</p>`;
  if (t === 'stream') return `<label class="f"><span>Stream address</span><input type="text" id="fA" value="${v('addr')}" placeholder="rtsp://user:pass@10.20.1.40:554/main"></label><label class="f"><span>Backup address, used if the main stream fails</span><input type="text" id="fB" value="${v('backup')}" placeholder="rtsp://10.20.1.40:554/sub"></label><div class="g2"><label class="f"><span>Transport</span><select id="fTr"><option${s.transport === 'UDP' ? '' : ' selected'}>TCP</option><option${s.transport === 'UDP' ? ' selected' : ''}>UDP</option></select></label><label class="f"><span>Reconnect after, seconds</span><input type="number" id="fTo" value="${s.reconnectSec ?? 5}" min="1"></label></div><label class="ck"><input type="checkbox" id="fLl"${s.lowLatency === false ? '' : ' checked'}>Low latency (less buffering)</label>`;
  if (t === 'web') return `<label class="f"><span>Web address</span><input type="url" id="fA" value="${v('addr')}" placeholder="https://dashboard.example.com"></label><div class="g2">${resSel(s)}<label class="f"><span>Zoom, %</span><input type="number" id="fZm" value="${s.zoom ?? 100}" min="25" max="400"></label><label class="f"><span>Reload every, seconds (0 = off)</span><input type="number" id="fRe" value="${s.reload ?? 0}" min="0"></label></div><span class="muted" style="font-size:12.5px">The page is drawn at this resolution, then scaled into its window on the wall.</span>`;
  if (t === 'vnc') return `<label class="f"><span>Host, with :port or :display if not 5900</span><input type="text" id="fA" value="${v('addr')}" placeholder="10.20.5.15:5900"></label><label class="f"><span>VNC password${s.hasSecret ? ' (leave empty to keep)' : ''}</span><input type="password" id="fP" autocomplete="new-password"></label><span class="muted" style="font-size:12.5px">View only. The wall shows the remote screen at its own resolution.</span>`;
  return `<label class="f"><span>Host, with :port if not 3389</span><input type="text" id="fA" value="${v('addr')}" placeholder="10.20.5.41"></label><div class="g2"><label class="f"><span>User (DOMAIN\\user for domain accounts)</span><input type="text" id="fU" value="${v('user')}" autocomplete="off"></label><label class="f"><span>Password${s.hasSecret ? ' (leave empty to keep)' : ''}</span><input type="password" id="fP" autocomplete="new-password"></label></div>${resSel(s)}<span class="muted" style="font-size:12.5px">View only. Signing in starts a session on that PC as this user.</span>`;
}
const colours = s => `<label class="f"><span>Text colour</span><input type="color" id="fCo" value="${esc(s.color || '#ffffff')}"></label><label class="f"><span>Background</span><input type="color" id="fBg" value="${esc(s.bg || '#101522')}"></label>`;
function srcModal(s) {
  const edit = !!s, t0 = s ? s.type : 'stream';
  modal(edit ? 'Edit ' + s.name : 'Add source', `<label class="f"><span>Name</span><input type="text" id="fN" value="${esc(s ? s.name : '')}" placeholder="Loading bay camera"></label>${edit ? '' : `<label class="f"><span>Type</span><select id="fT">${srcTypeOptions()}</select></label>`}<div id="fX" style="display:grid;gap:12px">${srcFields(t0, s || {})}</div>`, async () => {
    const t = edit ? s.type : $('#fT').value;
    if (SRC_GUIDED.includes(t)) return;
    const body = { name: $('#fN').value, type: t, addr: t === 'clock' ? $('#fCs').value : t === 'desktop' ? ($('#fDm').value === 'monitor' ? 'monitor:' + $('#fDn').value : ($('#fDg').checked ? 'wgc:' : 'window:') + $('#fDw').value.trim()) : $('#fA')?.value ?? s?.addr ?? '',
      feed: $('#fFd') ? $('#fFd').value.trim() : undefined, feedMin: +($('#fFm')?.value || 10),
      color: $('#fCo')?.value, bg: $('#fBg')?.value, speed: +($('#fSp')?.value || 160), interval: +($('#fIv')?.value || 10), items: $$('[data-cy]:checked').map(c => c.dataset.cy), backup: $('#fB')?.value, transport: $('#fTr')?.value || 'TCP', reconnectSec: +($('#fTo')?.value || 5), lowLatency: $('#fLl') ? $('#fLl').checked : true, loop: $('#fLp') ? $('#fLp').value === '1' : (s ? s.loop !== false : true), reload: +($('#fRe')?.value || 0), zoom: +($('#fZm')?.value || 100), user: $('#fU')?.value, secret: $('#fP')?.value || null, visca: $('#fVi') ? $('#fVi').value : (s ? s.visca : null),
      width: +(($('#fRes')?.value || (s ? s.width + 'x' + s.height : '1920x1080')).split('x')[0]), height: +(($('#fRes')?.value || (s ? s.width + 'x' + s.height : '1920x1080')).split('x')[1]), audioDevice: $('#fAd') ? $('#fAd').value : s?.audioDevice };
    const r = edit ? await api('PUT', '/api/sources/' + s.id, body) : await api('POST', '/api/sources', body);
    U.pv = r.id; toast(edit ? 'Saved ' + r.name : r.name + ' added');
  }, edit ? 'Save' : 'Add source');
  const wire = () => {
    const ft2 = $('#fFt'); if (ft2) ft2.onclick = async () => { $('#fFs').textContent = 'Reading…'; try { const r = await api('POST', '/api/feed/test', { url: $('#fFd').value.trim() }); $('#fFs').textContent = `${r.count} headlines: ${r.text}`; } catch (e) { $('#fFs').textContent = e.message; } };
    const fd = $('#fFd'); if (fd) fd.oninput = () => { $('#fA').disabled = !!fd.value.trim(); };
    const m = $('#fDm'); if (m) m.onchange = () => { $('#fDwL').hidden = m.value !== 'window'; $('#fDgL').hidden = m.value !== 'window'; $('#fDnL').hidden = m.value !== 'monitor'; }; };
  const ft = $('#fT'); if (ft) ft.onchange = () => { $('#fX').innerHTML = srcFields(ft.value, {}); wire(); const g = SRC_GUIDED.includes(ft.value); $('#mok').hidden = g; $('#fN').closest('label').hidden = g; $('#mcancel').textContent = g ? 'Close' : 'Cancel'; const up = $('#fUp'); if (up) up.onclick = () => { $('#modalRoot').innerHTML = ''; $('#upl')?.click(); }; $$('#fX a[href="#room"]').forEach(a => a.onclick = () => { $('#modalRoot').innerHTML = ''; }); };
  wire();
}

// ---------- layouts & schedules ----------
function thumb(l) {
  const W = WW(), H = HH(), { cols, rows } = D.wall; let g = '';
  for (let i = 1; i < cols; i++) g += `<span class="gl" style="left:${i / cols * 100}%;top:0;bottom:0;width:1px"></span>`;
  for (let i = 1; i < rows; i++) g += `<span class="gl" style="top:${i / rows * 100}%;left:0;right:0;height:1px"></span>`;
  return `<div class="lthumb" style="aspect-ratio:${W}/${H}">${[...l.wins].sort((a, b) => a.z - b.z).map(w => { const s = src(w.src); return `<i style="left:${w.x / W * 100}%;top:${w.y / H * 100}%;width:${w.w / W * 100}%;height:${w.h / H * 100}%;background:${s ? TCOL[s.type] : '#555'}">${esc(s ? s.name : '')}</i>`; }).join('')}${g}</div>`;
}
// 1.1 days for schedules and maintenance: weekly, monthly (days or nth weekday) or one date.
const WD = ['Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat', 'Sun'], WDL = { Mon: 'Monday', Tue: 'Tuesday', Wed: 'Wednesday', Thu: 'Thursday', Fri: 'Friday', Sat: 'Saturday', Sun: 'Sunday' };
function daysText(d) {
  if (!d) return '';
  if (d.startsWith('Date:')) return 'Once on ' + d.slice(5);
  if (d.startsWith('M:')) return 'Monthly: ' + d.slice(2).split(',').map(p => p === 'L' ? 'last day' : /^\d+$/.test(p) ? 'day ' + p : ({ L: 'last', 1: '1st', 2: '2nd', 3: '3rd', 4: '4th' }[p[0]] + ' ' + WDL[p.slice(1)])).join(', ');
  return d;
}
const daysPicker = p => `<select id="${p}K" style="width:auto" aria-label="Repeat"><option value="Daily">Every day</option><option value="Mon–Fri">Mon–Fri</option><option value="Sat–Sun">Sat–Sun</option>${WD.map(d => `<option value="${d}">Every ${WDL[d]}</option>`).join('')}<option value="days">Monthly on days…</option><option value="nth">Monthly on the…</option><option value="date">Once on a date…</option></select>
  <input type="text" id="${p}Md" placeholder="1,15,L (L = last day)" style="width:170px" hidden aria-label="Days of the month">
  <span id="${p}Nt" hidden><select id="${p}Nn" style="width:auto" aria-label="Which">${[['1', '1st'], ['2', '2nd'], ['3', '3rd'], ['4', '4th'], ['L', 'last']].map(([k, l]) => `<option value="${k}">${l}</option>`).join('')}</select> <select id="${p}Nw" style="width:auto" aria-label="Weekday">${WD.map(d => `<option value="${d}">${WDL[d]}</option>`).join('')}</select></span>
  <input type="date" id="${p}Dt" style="width:auto" hidden aria-label="Date">`;
function wireDays(p) {
  const k = $('#' + p + 'K'); if (!k) return;
  k.onchange = () => { $('#' + p + 'Md').hidden = k.value !== 'days'; $('#' + p + 'Nt').hidden = k.value !== 'nth'; $('#' + p + 'Dt').hidden = k.value !== 'date'; };
}
function daysVal(p) {
  const k = $('#' + p + 'K').value;
  if (k === 'days') return 'M:' + $('#' + p + 'Md').value.replace(/\s+/g, '').toUpperCase().replace(/LAST/g, 'L');
  if (k === 'nth') return 'M:' + $('#' + p + 'Nn').value + $('#' + p + 'Nw').value;
  if (k === 'date') return 'Date:' + $('#' + p + 'Dt').value;
  return k;
}
const schedWhat = s => s.action === 'record' ? `Record ${recTargetName(s.rec)} for ${fmtMin(s.recMin)}` : ({ 'screens-on': 'Turn screens on', 'screens-off': 'Turn screens off', restart: 'Restart the controller', shutdown: 'Shut down the controller', command: 'Command: ' + (s.cmd || '') })[s.action] || ('Layout: ' + (lay(s.lay)?.name || 'Deleted'));
const fmtMin = m => m >= 60 ? (m % 60 ? `${Math.floor(m / 60)} h ${m % 60} min` : `${m / 60} h`) : `${m} min`;
// 1.3: what a schedule records, as one choice: a whole wall, one display of a wall, or a source.
function recTargets() {
  const walls = (D.walls || []).length ? D.walls : [{ ...D.wall, id: 'main' }], many = walls.length > 1, out = [];
  for (const w of walls) {
    out.push([`wall:${w.id}`, 'Whole wall' + (many ? ': ' + w.name : '')]);
    const cols = w.cols || 1, rows = w.rows || 1;
    if (cols * rows > 1) for (let i = 0; i < cols * rows; i++) out.push([`region:${w.id}:${i % cols}:${Math.floor(i / cols)}:${cols}:${rows}`, `Display ${i + 1}${many ? ' of ' + w.name : ''}`]);
  }
  for (const x of D.sources.filter(x => !['share', 'welcome'].includes(x.type))) out.push([`source:${x.id}`, 'Source: ' + x.name]);
  return out;
}
function recTargetVal(v) {
  const [k, a, c, r, cols, rows] = v.split(':');
  if (k === 'source') return { kind: 'source', source: a };
  if (k === 'region') return { kind: 'region', wall: a, x: c / cols, y: r / rows, w: 1 / cols, h: 1 / rows };
  return { kind: 'wall', wall: a };
}
function recTargetName(t) {
  if (!t) return '?';
  if (t.kind === 'source') return src(t.source)?.name || 'a removed source';
  const w = recWall(t.wall || 'main'), many = (D.walls || []).length > 1;
  if (t.kind === 'wall') return 'the whole wall' + (many ? ' ' + w.name : '');
  const cols = w.cols || 1, n = Math.round(t.y * (w.rows || 1)) * cols + Math.round(t.x * cols) + 1;
  return Math.abs(t.w - 1 / cols) < 0.01 ? `display ${n}${many ? ' of ' + w.name : ''}` : 'part of ' + w.name;
}
function layCards() {
  const ed = can(2), adm = can(3);
  const card = l => `<article class="panel card"><h3 class="lh">${favBtn(l.id)}<span class="ln">${esc(l.name)}</span> ${l.locked ? '<span class="pill" title="Only administrators can change it">🔒 Locked</span>' : ''} ${l.id === D.onWall ? '<span class="pill">On the wall</span>' : ''}</h3>${thumb(l)}<p class="muted" style="margin:0">${esc(l.desc || 'No description')} · ${l.wins.length} windows${l.folder ? ' · 📁 ' + esc(l.folder) : ''}</p><div class="row"><button class="btn sm pri" data-act="recall" data-id="${esc(l.id)}"${l.id === D.onWall ? ' disabled' : ''}>Recall to wall</button><button class="btn sm" data-act="editlay" data-id="${esc(l.id)}">${l.locked && !adm ? 'Open' : 'Edit'}</button>${ed ? `<button class="btn sm" data-act="duplay" data-id="${esc(l.id)}">Duplicate</button><button class="btn sm dan" data-act="dellay" data-id="${esc(l.id)}"${l.id === D.onWall || l.locked ? ` disabled title="${l.locked ? 'Locked' : 'On the wall'}"` : ''}>Delete</button><details class="more"><summary class="btn sm" aria-label="More for ${esc(l.name)}">⋯</summary><div class="menu">${!l.locked || adm ? `<button data-act="foldlay" data-id="${esc(l.id)}">Move to folder…</button>` : ''}<button data-act="explay" data-id="${esc(l.id)}">Export…</button>${adm ? `<button data-act="locklay" data-id="${esc(l.id)}" data-on="${l.locked ? '0' : '1'}">${l.locked ? 'Unlock' : 'Lock (only administrators can change it)'}</button>` : ''}</div></details>` : ''}</div></article>`;
  const list = favFirst(D.layouts.filter(l => inFolder(l, U.layFold || '')));
  if (!list.length) return '<p class="muted">No layouts here.</p>';
  const fl = folderList(list), fv = list.filter(l => isFav(l.id));
  if (U.layFold || (!fl.length && !fv.length)) return `<div class="cards">${list.map(card).join('')}</div>`;
  const sect = (t, xs) => xs.length ? `<h2 class="foldh">${t} <span class="muted">${xs.length}</span></h2><div class="cards">${xs.map(card).join('')}</div>` : '';
  return sect('★ Favourites', fv) + fl.map(f => sect('📁 ' + esc(f), list.filter(l => !isFav(l.id) && l.folder === f))).join('') + sect('Not in a folder', list.filter(l => !isFav(l.id) && !l.folder));
}
function renderLayouts(v) {
  const ed = can(2), nm = id => esc(lay(id)?.name || 'Deleted');
  v.innerHTML = `<div class="pghead"><div><h1>Layouts and schedules</h1><p>${D.layouts.length} layouts for ${esc(D.wall.name)} · ${esc(lay(D.onWall)?.name || '')} is on the wall now</p></div>${ed ? '<div class="row"><button class="btn" data-act="importf" title="Add a layout from a Wall Pro export file">Import…</button><button class="btn pri" data-act="newlay">New layout</button></div>' : ''}</div>
  <div class="row" style="margin-bottom:10px">${folderSel('lfold', D.layouts, U.layFold || '')}</div>
  ${layCards()}
  <div class="sec"><h2>Layout tour ${D.settings.tourOn ? '<span class="pill">Running</span>' : ''}</h2><p class="muted" style="margin:-4px 0 10px">Shows the ticked layouts in turn. Recalling a layout by hand stops the tour.</p>
  <div class="panel" style="padding:12px;display:grid;gap:12px"><div class="row" style="flex-wrap:wrap;gap:6px 16px">${D.layouts.map(l => `<label class="ck"><input type="checkbox" data-tour="${esc(l.id)}"${(U.tourSel || D.settings.tourLayouts || []).includes(l.id) ? ' checked' : ''}${can(1) ? '' : ' disabled'}>${esc(l.name)}</label>`).join('')}</div>
  <div class="row"><label class="f" style="width:170px"><span>Seconds per layout</span><input type="number" id="tS" min="5" value="${D.settings.tourSec || 30}"${can(1) ? '' : ' disabled'}></label>${can(1) ? `<button class="btn ${D.settings.tourOn ? 'dan' : 'pri'}" data-act="tourgo" style="align-self:end">${D.settings.tourOn ? 'Stop tour' : 'Start tour'}</button>` : ''}</div></div></div>
  <div class="sec"><h2>Schedules</h2><p class="muted" style="margin:-4px 0 10px">Schedules run on the controller itself, even when no browser is open, using the controller clock.</p>
  <div class="panel scroll"><table class="stack"><thead><tr><th>Time</th><th>Days</th><th>Does</th><th>Enabled</th><th></th></tr></thead><tbody>${D.schedules.slice().sort((a, b) => a.time.localeCompare(b.time)).map(s => `<tr><td><b>${esc(s.time)}</b></td><td>${esc(daysText(s.days))}</td><td>${esc(schedWhat(s))}</td><td><label class="sw"><input type="checkbox" data-sch="${esc(s.id)}"${s.on ? ' checked' : ''}${ed ? '' : ' disabled'} aria-label="Enable schedule"></label></td><td class="acts">${ed ? `<button class="btn sm dan" data-act="delsched" data-id="${esc(s.id)}">Delete</button>` : ''}</td></tr>`).join('') || '<tr><td colspan="5" class="muted">No schedules yet.</td></tr>'}</tbody></table></div>
  ${ed ? `<form class="panel" id="schf" style="padding:10px;margin-top:10px;display:grid;gap:8px"><div class="row" style="flex-wrap:wrap"><select id="scL" style="width:auto" aria-label="What to do">${D.layouts.map(l => `<option value="${esc(l.id)}">${esc(l.name)}</option>`).join('')}${(D.screens || []).length ? '<option value="!screens-on">Turn screens on</option><option value="!screens-off">Turn screens off</option>' : ''}<option value="!command">Run a control command…</option><option value="!record">Record…</option>${can(3) ? '<option value="!restart">Restart the controller</option><option value="!shutdown">Shut down the controller</option>' : ''}</select><input type="text" id="scC" placeholder="e.g. WEB Dashboard RELOAD" style="width:260px" hidden aria-label="Command"><span class="row" id="scR" hidden style="gap:6px"><select id="scRk" style="width:auto" aria-label="What to record">${recTargets().map(([v, l]) => `<option value="${esc(v)}">${esc(l)}</option>`).join('')}</select><span>for</span><input type="number" id="scRm" value="60" min="1" max="1440" style="width:80px" aria-label="Minutes"><span>min, from</span></span>${daysPicker('sc')}<input type="time" id="scT" value="18:00" style="width:auto" aria-label="Time"><button class="btn pri">Add schedule</button></div></form>` : ''}</div>
  <div class="sec"><h2>Maintenance ${D.maintenance ? '<span class="pill warn">On now</span>' : ''}</h2><p class="muted" style="margin:-4px 0 10px">During maintenance, health alerts (email, webhook, SNMP) are not sent and signal alarms do not start; everything is still written to the event log. Use it for planned work, restarts and updates.</p>
  <div class="panel" style="padding:12px;display:grid;gap:10px">
    <div class="row" style="flex-wrap:wrap">${D.maintenance ? `<b>${esc(D.maintenance)}</b>${ed ? '<button class="btn sm" data-act="maintoff">End maintenance now</button>' : ''}` : (ed ? `<span>Start maintenance now for</span><input type="number" id="mtM" value="60" min="5" max="10080" style="width:90px" aria-label="Minutes"><span>minutes</span><button class="btn sm" data-act="mainton">Start</button>` : '<span class="muted">Not in maintenance.</span>')}${can(3) ? '<span class="sp"></span><button class="btn sm" data-act="power" data-id="restart">Restart the controller…</button><button class="btn sm dan" data-act="power" data-id="shutdown">Shut down…</button>' : ''}</div>
    <table class="stack"><thead><tr><th>Regular window</th><th>Days</th><th>From</th><th>To</th><th>Enabled</th><th></th></tr></thead><tbody>${(D.maintWindows || []).map(w => `<tr><td><b>${esc(w.name)}</b></td><td>${esc(daysText(w.days))}</td><td>${esc(w.from)}</td><td>${esc(w.to)}</td><td><label class="sw"><input type="checkbox" data-mw="${esc(w.id)}"${w.on ? ' checked' : ''}${ed ? '' : ' disabled'} aria-label="Enable window"></label></td><td class="acts">${ed ? `<button class="btn sm dan" data-act="delmw" data-id="${esc(w.id)}">Delete</button>` : ''}</td></tr>`).join('') || '<tr><td colspan="6" class="muted">No regular maintenance windows.</td></tr>'}</tbody></table>
    ${ed ? `<form class="row" id="mwf" style="flex-wrap:wrap"><input type="text" id="mwN" placeholder="Name, e.g. Weekly updates" style="width:200px" aria-label="Name">${daysPicker('mw')}<span>from</span><input type="time" id="mwF" value="02:00" style="width:auto" aria-label="From"><span>to</span><input type="time" id="mwT" value="04:00" style="width:auto" aria-label="To"><button class="btn">Add window</button></form>` : ''}
  </div></div>`;
  $('#lfold').onchange = e => { U.layFold = e.target.value; renderLayouts(v); };
  // Ticks are kept here and saved together, so a re-render between quick clicks cannot drop one.
  const saveTour = () => api('PUT', '/api/tour', { layouts: U.tourSel || D.settings.tourLayouts || [], sec: +($('#tS').value || 30) }).catch(fail);
  $$('[data-tour]').forEach(i => i.onchange = () => { const sel = new Set(U.tourSel || D.settings.tourLayouts || []); i.checked ? sel.add(i.dataset.tour) : sel.delete(i.dataset.tour); U.tourSel = D.layouts.map(l => l.id).filter(id => sel.has(id)); clearTimeout(U.tourT); U.tourT = setTimeout(saveTour, 400); });
  const ts = $('#tS'); if (ts) ts.onchange = saveTour;
  $$('[data-sch]').forEach(i => i.onchange = () => { const s = D.schedules.find(x => x.id === i.dataset.sch); api('POST', '/api/schedules', { ...s, on: i.checked }).catch(fail); });
  wireDays('sc'); wireDays('mw');
  const scl = $('#scL'); if (scl) scl.onchange = () => { $('#scC').hidden = scl.value !== '!command'; $('#scR').hidden = scl.value !== '!record'; };
  const f = $('#schf'); if (f) f.onsubmit = e => {
    e.preventDefault(); const v = $('#scL').value;
    if ((v === '!restart' || v === '!shutdown') && !confirm(`The controller will ${v === '!restart' ? 'restart' : 'shut down'} at this time, stopping the wall for a few minutes. Add this schedule?`)) return;
    api('POST', '/api/schedules', { ...(v.startsWith('!') ? { action: v.slice(1), lay: '' } : { action: 'layout', lay: v }), cmd: $('#scC').value, days: daysVal('sc'), time: $('#scT').value, on: true, ...(v === '!record' ? { rec: recTargetVal($('#scRk').value), recMin: +$('#scRm').value || 60 } : {}) }).then(() => toast('Schedule added')).catch(fail);
  };
  const mwf = $('#mwf'); if (mwf) mwf.onsubmit = e => {
    e.preventDefault();
    const w = [...(D.maintWindows || []), { name: $('#mwN').value || 'Maintenance', days: daysVal('mw'), from: $('#mwF').value, to: $('#mwT').value, on: true }];
    api('PUT', '/api/maintenance', { windows: w }).then(() => toast('Maintenance window added')).catch(fail);
  };
  $$('[data-mw]').forEach(c => c.onchange = () => api('PUT', '/api/maintenance', { windows: (D.maintWindows || []).map(w => w.id === c.dataset.mw ? { ...w, on: c.checked } : w) }).catch(fail));
}

// ---------- crop and zoom editor (0.8) ----------
// Drag the box over a live picture of the source; the corners resize it, the slider zooms around its centre.
// With "keep the window's shape" the box has the window's proportions, so nothing is stretched.
function cropEditor(w) {
  const s = src(w.src); if (!s) return;
  let c = w.crop.slice(), nat = [16, 9], keep = true, timer = 0, url = '', stopped = false, sized = false;
  const LIM = 12;  // at least 12 % of the picture stays: 8x zoom at most
  const box = () => ({ x: c[0], y: c[1], w: 100 - c[0] - c[2], h: 100 - c[1] - c[3] });
  const ratio = () => (w.w / w.h) / (nat[0] / nat[1]);  // box width % over height % for the window's shape
  const set = (x, y, bw, bh) => {
    bw = Math.max(LIM, Math.min(100, bw)); bh = Math.max(LIM, Math.min(100, bh));
    x = Math.max(0, Math.min(100 - bw, x)); y = Math.max(0, Math.min(100 - bh, y));
    c = [x, y, 100 - x - bw, 100 - y - bh].map(v => Math.round(Math.max(0, v) * 100) / 100);
  };
  const shape = (cx, cy, bw) => {  // a box of the window's shape, bw wide, centred on cx, cy
    let bh = bw / ratio();
    if (bh > 100) { bh = 100; bw = 100 * ratio(); }
    if (bw > 100) { bw = 100; bh = 100 / ratio(); }
    set(cx - bw / 2, cy - bh / 2, bw, bh);
  };
  const full = () => keep ? Math.min(100, 100 * ratio()) : 100;  // the box width at 1x
  const zoomOf = () => Math.max(1, full() / box().w);
  const show = () => {
    const b = box(), r = $('#cropR'); if (!r) return;
    r.style.left = b.x + '%'; r.style.top = b.y + '%'; r.style.width = b.w + '%'; r.style.height = b.h + '%';
    [0, 1, 2, 3].forEach(i => { const el = $('#cc' + i); if (el && document.activeElement !== el) el.value = c[i]; });
    $('#czv').textContent = zoomOf().toFixed(1) + '×'; if (document.activeElement !== $('#cz')) $('#cz').value = zoomOf().toFixed(1);
    $('#cinfo').textContent = c.some(v => v > 0) ? 'trimmed ' + c.map(v => Math.round(v)).join(' / ') + ' %' : 'whole picture';
  };
  modal(`Crop and zoom: ${winName(w)}`, `<div class="cropbox" id="cropBox"><img id="cropImg" alt="" draggable="false"><div class="cropr" id="cropR"><i class="hd nw" data-h="nw"></i><i class="hd ne" data-h="ne"></i><i class="hd sw" data-h="sw"></i><i class="hd se" data-h="se"></i></div><div class="cropmsg" id="cropMsg">Loading a picture of ${esc(s.name)}…</div></div>
    <label class="f"><span>Zoom <b id="czv">1.0×</b> <span class="muted" id="cinfo"></span></span><input type="range" id="cz" min="1" max="8" step="0.1" value="1"></label>
    <label class="ck"><input type="checkbox" id="ckeep" checked>Keep the window's shape (no stretching)</label>
    <div class="g4">${['Left', 'Top', 'Right', 'Bottom'].map((lb, i) => `<label class="f"><span>${lb} %</span><input type="number" min="0" max="88" step="0.5" id="cc${i}"></label>`).join('')}</div>
    <div class="row"><button type="button" class="btn sm" id="cwhole">Whole picture</button>${can(2) ? `<button type="button" class="btn sm" id="csave">Save as this source's default</button>` : ''}${s.defaultCrop ? `<button type="button" class="btn sm" id="cdef">Use the source's default</button>` : ''}</div>`,
    async () => { stopped = true; const cw = cur().wins.find(x => x.id === w.id); if (!cw) return; pushHist(); cw.crop = c.slice(); renderStage(); renderProps(); commit(`${cropText(c)} for ${winName(cw)}`); }, 'Apply');  // the layout may have been reloaded meanwhile
  const stop = () => { stopped = true; clearTimeout(timer); if (url) URL.revokeObjectURL(url); };
  $('#mcancel').addEventListener('click', stop);
  const img = $('#cropImg'), boxEl = $('#cropBox');
  img.onload = () => {
    if (!img.naturalWidth) return;
    nat = [img.naturalWidth, img.naturalHeight];
    // A window without a crop starts with the largest box of its shape, so Apply changes nothing visible.
    if (!sized) { sized = true; if (!c.some(v => v > 0)) shape(50, 50, full()); }
    show();
  };
  const load = async () => {
    if (stopped || !document.body.contains(img)) return stop();
    try {
      const r = await fetch(`/api/sources/${encodeURIComponent(s.id)}/picture?w=960&t=${Date.now()}`, { credentials: 'same-origin' });
      if (r.ok && (r.headers.get('content-type') || '').startsWith('image/')) {
        const u = URL.createObjectURL(await r.blob());
        img.src = u; if (url) URL.revokeObjectURL(url); url = u; $('#cropMsg').hidden = true;
      } else $('#cropMsg').textContent = 'No picture yet: ' + decodeURIComponent(r.headers.get('X-Source-Detail') || r.statusText);
    } catch (e) { $('#cropMsg').textContent = 'No picture: ' + e.message; }
    if (!stopped) timer = setTimeout(load, 1000);
  };
  load(); show();
  $('#cz').oninput = e => { const b = box(), z = +e.target.value, cx = b.x + b.w / 2, cy = b.y + b.h / 2; if (keep) shape(cx, cy, full() / z); else set(cx - 50 / z, cy - 50 / z, 100 / z, 100 / z); show(); };
  $('#ckeep').onchange = e => { keep = e.target.checked; if (keep) { const b = box(); shape(b.x + b.w / 2, b.y + b.h / 2, b.w); } show(); };
  [0, 1, 2, 3].forEach(i => $('#cc' + i).onchange = e => { const v = c.slice(); v[i] = Math.max(0, Math.min(88, +e.target.value || 0)); set(v[0], v[1], 100 - v[0] - v[2], 100 - v[1] - v[3]); show(); });
  $('#cwhole').onclick = () => { if (keep) shape(50, 50, full()); else c = [0, 0, 0, 0]; show(); };
  if ($('#cdef')) $('#cdef').onclick = () => { c = s.defaultCrop.slice(); show(); };
  if ($('#csave')) $('#csave').onclick = async () => { try { await api('POST', `/api/sources/${encodeURIComponent(s.id)}/crop`, { crop: c }); s.defaultCrop = c.some(v => v > 0) ? c.slice() : null; toast(`New windows of ${s.name} start with this crop`); } catch (e) { fail(e); } };
  let drag = null;
  boxEl.onpointerdown = e => {
    if (!e.target.closest('#cropR')) return;
    e.preventDefault(); boxEl.setPointerCapture(e.pointerId);
    drag = { h: e.target.dataset.h, sx: e.clientX, sy: e.clientY, b: box(), rect: img.getBoundingClientRect() };
  };
  boxEl.onpointermove = e => {
    if (!drag) return;
    const dx = (e.clientX - drag.sx) / drag.rect.width * 100, dy = (e.clientY - drag.sy) / drag.rect.height * 100, b = drag.b;
    if (!drag.h) set(b.x + dx, b.y + dy, b.w, b.h);
    else {
      const L = drag.h.includes('w'), T = drag.h.includes('n');
      let nw = Math.max(LIM, Math.min(100, b.w + (L ? -dx : dx))), nh = Math.max(LIM, Math.min(100, b.h + (T ? -dy : dy)));
      if (keep) { nh = nw / ratio(); if (nh > 100) { nh = 100; nw = 100 * ratio(); } }
      set(L ? b.x + b.w - nw : b.x, T ? b.y + b.h - nh : b.y, nw, nh);
    }
    show();
  };
  boxEl.onpointerup = boxEl.onpointercancel = () => { drag = null; };
}

// ---------- displays ----------
function renderDisplays(v) {
  const d = D.wall; let cols = d.cols, rows = d.rows;
  const ledOn = () => !!$('input[name=dK][value=led]:checked');
  const L = () => ({ ow: +$('#lOW').value || 1920, oh: +$('#lOH').value || 1080, w: +$('#lW').value || 0, h: +$('#lH').value || 0, x: +$('#lX').value || 0, y: +$('#lY').value || 0, cw: +$('#lCW').value || 0, ch: +$('#lCH').value || 0 });
  const prev = () => { const n = cols * rows, led = $('#ledBox') && ledOn(), l = led ? L() : null;
    if (led) { const ok = l.x + l.w <= l.ow && l.y + l.h <= l.oh; const s = $('#ledSum'); if (s) s.innerHTML = ok ? `LED wall content: <b>${cols * l.w}×${rows * l.h}</b> pixels${l.cw && l.ch ? ` · ${Math.ceil(l.w / l.cw) * Math.ceil(l.h / l.ch)} cabinets per output, ${Math.ceil(l.w / l.cw) * cols}×${Math.ceil(l.h / l.ch) * rows} in all` : ''}. Layouts use these pixels.` : '<span style="color:var(--bad)">The LED area does not fit inside the output.</span>'; }
    return `<div class="dprev" style="grid-template-columns:repeat(${cols},minmax(0,1fr))">${Array.from({ length: n }, (_, i) => `<div class="${i >= 4 ? 'x' : ''}${led ? ' ledo' : ''}" ${led ? `style="aspect-ratio:${l.ow}/${l.oh}"` : ''}>${led ? `<i class="leda" style="left:${l.x / l.ow * 100}%;top:${l.y / l.oh * 100}%;width:${Math.min(100, l.w / l.ow * 100)}%;height:${Math.min(100, l.h / l.oh * 100)}%"></i>` : ''}<span>${led ? 'Output' : 'Display'} ${i + 1}<br>${i < 4 ? 'GPU 1 output ' + (i + 1) : 'GPU 2 output ' + (i - 3)}</span></div>`).join('')}</div>${n > 4 ? `<div class="note warn">This wall needs ${n} outputs. One NVIDIA T1000 has 4, so displays 5 to ${n} need a second graphics card.</div>` : ''}`; };
  const walls = D.walls || [], outs = (D.engine.status || {}).outputs || [];
  const owner = name => walls.find(w => w.id !== d.id && (w.monitors || []).some(m => m.toLowerCase() === name.toLowerCase()));
  v.innerHTML = `<div class="pghead"><div><h1>Displays</h1><p>Wall geometry and the outputs the engine sees</p></div>${can(3) ? `<div class="row"><button class="btn" data-act="addwall">Add another wall</button>${d.id !== 'main' ? `<button class="btn" data-act="delwall" data-id="${esc(d.id)}">Delete ${esc(d.name)}</button>` : ''}</div>` : ''}</div>
  ${(D.missingOutputs || []).length ? `<div class="panel" style="padding:12px;margin-bottom:12px;border-color:var(--bad)"><b>Display output${D.missingOutputs.length > 1 ? 's' : ''} not connected:</b> ${D.missingOutputs.map(esc).join(', ')}<p class="muted" style="margin:6px 0 8px">Wall Pro saw ${D.missingOutputs.length > 1 ? 'these outputs' : 'this output'} before and does not any more: check the cable, the screen's power and the graphics card. If a screen was taken away on purpose, forget it so it is no longer reported.</p>${can(2) ? '<button class="btn sm" data-act="forgetout">Forget missing displays</button>' : ''}</div>` : ''}
  ${walls.length > 1 ? `<div class="tabs wallsw" role="tablist" style="margin-bottom:12px">${walls.map(w => `<button class="tab${w.id === d.id ? ' on' : ''}" data-act="pickwall" data-id="${esc(w.id)}">${esc(w.name)} <span class="muted">${w.cols}×${w.rows}</span></button>`).join('')}</div>` : ''}
  <div class="two"><form class="panel card" id="dform"><h3>Wall setup</h3>
  <div class="seg" role="radiogroup" style="margin-bottom:4px"><label class="ck"><input type="radio" name="dK" value="lcd"${d.led ? '' : ' checked'}>Displays (LCD/LED video wall panels, projectors)</label><label class="ck"><input type="radio" name="dK" value="led"${d.led ? ' checked' : ''}>LED wall through an LED processor or sending card</label></div>
  <div id="ledBox" class="ledbox"${d.led ? '' : ' hidden'}>
    <p class="muted small" style="margin:0">Each output goes to an LED processor input. Wall Pro draws the LED area pixel for pixel at its position in the output and keeps the rest black. Use the same output resolution and position in the LED processor's mapping.</p>
    <div class="g4"><label class="f"><span>Output width</span><input type="number" id="lOW" min="320" max="7680" value="${d.outW || 1920}"></label><label class="f"><span>Output height</span><input type="number" id="lOH" min="180" max="4320" value="${d.outH || 1080}"></label>
      <label class="f"><span>LED area width</span><input type="number" id="lW" min="32" max="7680" value="${d.led ? d.dw : 1920}"></label><label class="f"><span>LED area height</span><input type="number" id="lH" min="32" max="4320" value="${d.led ? d.dh : 1080}"></label>
      <label class="f"><span>Area left (X)</span><input type="number" id="lX" min="0" value="${d.ledX || 0}"></label><label class="f"><span>Area top (Y)</span><input type="number" id="lY" min="0" value="${d.ledY || 0}"></label>
      <label class="f"><span>Cabinet width (px)</span><input type="number" id="lCW" min="0" max="2048" value="${d.cabW || 0}" placeholder="e.g. 128"></label><label class="f"><span>Cabinet height (px)</span><input type="number" id="lCH" min="0" max="2048" value="${d.cabH || 0}" placeholder="e.g. 128"></label></div>
    <p class="muted small" style="margin:0" id="ledSum"></p>
  </div>
  <div class="g2"><label class="f"><span>Wall name</span><input type="text" id="dN" value="${esc(d.name)}"></label><label class="f" id="dRL"${d.led ? ' hidden' : ''}><span>Display resolution</span><select id="dR">${[['1920x1080', '1920×1080 (FHD)'], ['3840x2160', '3840×2160 (4K)'], ['1280x720', '1280×720'], ['2560x1440', '2560×1440'], ['1080x1920', '1080×1920 (portrait FHD)'], ['2160x3840', '2160×3840 (portrait 4K)']].concat([['1920x1080', '3840x2160', '1280x720', '2560x1440', '1080x1920', '2160x3840'].includes(d.dw + 'x' + d.dh) || d.led ? [] : [[d.dw + 'x' + d.dh, d.dw + '×' + d.dh + ' (now)']]]).map(([k, l]) => `<option value="${k}"${k === d.dw + 'x' + d.dh ? ' selected' : ''}>${l}</option>`).join('')}</select></label>
  <label class="f"><span>Columns</span><select id="dC">${[1, 2, 3, 4, 5, 6, 7, 8].map(i => `<option${i === cols ? ' selected' : ''}>${i}</option>`).join('')}</select></label><label class="f"><span>Rows</span><select id="dW">${[1, 2, 3, 4, 5, 6, 7, 8].map(i => `<option${i === rows ? ' selected' : ''}>${i}</option>`).join('')}</select></label>
  <label class="f"><span>Background colour</span><input type="color" id="dG" value="${esc(d.bg)}"></label><label class="f"><span>Fade between layouts, milliseconds (0 = cut)</span><input type="number" id="dT" min="0" max="3000" step="100" value="${D.settings.transitionMs ?? 400}"${can(3) ? '' : ' disabled'}></label><label class="f" id="dBL"${d.led ? ' hidden' : ''}><span>Bezel compensation, pixels (0 = off)</span><input type="number" id="dB" min="0" max="400" value="${d.bezel || 0}"></label><label class="f"><span>Window label size, pixels (0 = automatic)</span><input type="number" id="dLs" min="0" max="200" value="${D.settings.labelSize || 0}"${can(3) ? '' : ' disabled'}></label><label class="f"><span>Label text, background, background opacity %</span><span class="row" style="gap:6px"><input type="color" id="dLc" value="${esc(D.settings.labelColor || '#ffffff')}"${can(3) ? '' : ' disabled'} aria-label="Label text colour"><input type="color" id="dLb" value="${esc(D.settings.labelBg || '#000000')}"${can(3) ? '' : ' disabled'} aria-label="Label background colour"><input type="number" id="dLo" min="0" max="100" style="width:80px" value="${D.settings.labelBgOpacity ?? 66}"${can(3) ? '' : ' disabled'} aria-label="Label background opacity"></span></label><label class="f"><span>Output mode</span><select id="dM">${[['auto', 'Automatic'], ['span', 'Full wall across all monitors'], ['window', 'Preview window (testing)']].map(([k, l]) => `<option value="${k}"${D.settings.engineMode === k ? ' selected' : ''}>${l}</option>`).join('')}</select></label></div>
  ${!d.network && (walls.length > 1 || (d.monitors || []).length) ? `<div class="f"><span>Outputs this wall uses${d.id === 'main' ? ' (none ticked = every output not used by another wall)' : ''}</span><div class="monpick">${outs.length ? outs.map(m => { const o = owner(m.name); return `<label class="ck"><input type="checkbox" data-mon="${esc(m.name)}"${(d.monitors || []).some(x => x.toLowerCase() === m.name.toLowerCase()) ? ' checked' : ''}${o ? ' disabled' : ''}>${esc(m.name.replace(/^\\\\\.\\/, ''))} <span class="muted">${m.w}×${m.h} at ${m.x}, ${m.y}${o ? ' · ' + esc(o.name) : ''}</span></label>`; }).join('') : '<span class="muted">The engine is not connected, so outputs are unknown.</span>'}</div></div>` : ''}
  ${d.id !== 'main' ? `<label class="ck"><input type="checkbox" id="dNet"${d.network ? ' checked' : ''}>Network wall: shown only on display nodes, not on this controller's outputs</label>` : ''}
  <div id="dprev">${prev()}</div><div class="row"><button class="btn pri">Apply to wall</button><span class="muted">Windows scale with the wall.</span></div></form>
  <div class="panel card" id="outs"></div></div>
  ${can(2) ? '<div class="sec"><h2>EDID</h2><p class="muted" style="margin:-4px 0 10px">What each output tells the graphics card about its screen or LED processor, and what each capture input tells the laptop or player plugged into it.</p><div id="edidBox" class="panel card"><span class="muted">Loading…</span></div></div>' : ''}
  ${can(2) ? `<div class="sec"><h2>Display nodes</h2><p class="muted" style="margin:-4px 0 10px">Displays anywhere on the network, each with a small Windows PC or Android box that plays its part of a wall. Install the Display Node app (<a href="/app/display-node-setup.exe">Windows</a> · <a href="/app/display-node.apk">Android box</a>), give it this controller's address, then approve it here and choose what it shows.</p>${addonNote('displayNodes')}
    <p class="muted" style="margin:-4px 0 10px">For a separate video wall made of display nodes, add a <b>network wall</b>: it is a wall of its own with its own layouts (choose it in the wall menu at the top), and any source can be put on it without changing the main wall. Then give each node one of its displays.</p>
    ${can(3) ? '<div class="row" style="margin:-2px 0 10px"><button class="btn" data-act="addnetwall">Add a network wall…</button></div>' : ''}<div id="nodeBox" class="panel card"><span class="muted">Loading…</span></div></div>` : ''}
  <div class="sec"><h2>Screen power</h2><p class="muted" style="margin:-4px 0 10px">Switch the physical screens over the network or RS232. Most professional displays and projectors support one of these.</p>
  <div class="panel scroll"><table><thead><tr><th>Screen</th><th>Control</th><th>Address</th><th>Power</th><th></th></tr></thead><tbody>${(D.screens || []).map(x => `<tr><td><b>${esc(x.name)}</b></td><td>${esc({ pjlink: 'PJLink', samsung: 'Samsung MDC', lg: 'LG', wol: 'Wake-on-LAN' }[x.protocol] || x.protocol)}${x.transport === 'serial' ? ' · RS232' : ''}</td><td class="addr">${esc(x.transport === 'serial' ? (x.serialPort || '') + ' · ' + x.baud + ' baud' : x.protocol === 'wol' ? x.mac : x.host + ':' + x.port)}</td><td><span class="pill ${x.state === 'on' ? '' : x.state === 'error' ? 'warn' : 'off'}" title="${esc(x.detail || '')}">${esc({ on: 'On', off: 'Off', error: 'No answer', unknown: 'Unknown' }[x.state] || x.state)}</span></td><td class="acts">${can(1) ? `<button class="btn sm" data-act="scrpow" data-id="${esc(x.id)}" data-on="1">On</button> <button class="btn sm" data-act="scrpow" data-id="${esc(x.id)}" data-on="0">Off</button>` : ''} ${can(2) ? `<button class="btn sm" data-act="scredit" data-id="${esc(x.id)}">Edit</button> <button class="btn sm dan" data-act="scrdel" data-id="${esc(x.id)}">Delete</button>` : ''}</td></tr>`).join('') || '<tr><td colspan="5" class="muted">No screens set up yet.</td></tr>'}</tbody></table></div>
  <div class="row" style="margin-top:10px">${can(2) ? '<button class="btn" data-act="scredit">Add screen</button>' : ''}${(D.screens || []).length && can(1) ? '<button class="btn pri" data-act="scrall" data-on="1">All screens on</button><button class="btn" data-act="scrall" data-on="0">All screens off</button><button class="btn" data-act="scrref">Check power</button>' : ''}</div></div>`;
  const up = () => { cols = +$('#dC').value; rows = +$('#dW').value; $('#ledBox').hidden = !ledOn(); $('#dRL').hidden = ledOn(); $('#dBL').hidden = ledOn(); $('#dprev').innerHTML = prev(); };
  $('#dC').onchange = up; $('#dW').onchange = up; $$('input[name=dK]').forEach(x => x.onchange = up); $$('#ledBox input').forEach(x => x.oninput = up); up();
  $('#dform').onsubmit = async e => {
    e.preventDefault();
    let [dw, dh] = $('#dR').value.split('x').map(Number); const led = ledOn(), l = L();
    if (led) { dw = l.w; dh = l.h; }
    try {
      await api('PUT', '/api/wall', { id: d.id, name: $('#dN').value, cols, rows, dw, dh, bg: $('#dG').value, bezel: led ? 0 : Math.max(0, Math.min(400, +$('#dB').value || 0)),
        led, outW: l.ow, outH: l.oh, ledX: l.x, ledY: l.y, cabW: l.cw, cabH: l.ch, network: !!($('#dNet') && $('#dNet').checked),
        monitors: $$('[data-mon]').length ? $$('[data-mon]').filter(c => c.checked).map(c => c.dataset.mon) : (d.monitors || []) });
      if (can(3)) await api('PUT', '/api/settings', { engineMode: $('#dM').value, transitionMs: +$('#dT').value || 0, labelSize: Math.max(0, Math.min(200, +$('#dLs').value || 0)), labelColor: $('#dLc').value, labelBg: $('#dLb').value, labelBgOpacity: Math.max(0, Math.min(100, +$('#dLo').value || 0)) });
      toast(`Wall updated: ${cols}×${rows} displays`);
    } catch (err) { fail(err); }
  };
  renderEngineBits(); loadEdid(); loadNodes();
  clearInterval(nodeTimer); nodeTimer = setInterval(() => { if (!$('#nodeBox')) { clearInterval(nodeTimer); return; } if (!document.hidden && !$('#nodeBox').contains(document.activeElement)) loadNodes(); }, 5000);
}
// ---------- 1.5 display nodes ----------
let nodeTimer = 0;
const nodePlace = n => !n.wall ? '' : `${n.wall}|${n.col}|${n.row}`;
function nodePlaces(cur) {
  const o = ['<option value="">Nothing (not used)</option>'];
  for (const w of [...(D.walls || [])].sort((a, b) => (b.network ? 1 : 0) - (a.network ? 1 : 0))) {
    o.push(`<optgroup label="${esc(w.name)}${w.network ? ' (network wall)' : ''}"><option value="${esc(w.id)}|-1|-1">${esc(w.name)}: the whole wall</option>`);
    for (let r = 0; r < w.rows; r++) for (let c = 0; c < w.cols; c++) o.push(`<option value="${esc(w.id)}|${c}|${r}">${esc(w.name)}: display ${r * w.cols + c + 1} (column ${c + 1}, row ${r + 1})</option>`);
    o.push('</optgroup>');
  }
  return o.join('').replace(`value="${esc(cur)}"`, `value="${esc(cur)}" selected`);
}
async function loadNodes() {
  const box = $('#nodeBox'); if (!box) return;
  let R; try { R = await api('GET', '/api/nodes'); } catch (e) { box.innerHTML = `<span class="muted">${esc(e.message)}</span>`; return; }
  const adm = can(3), list = R.nodes || [];
  const st = n => !n.online ? `<span class="pill off" title="Last seen ${esc(new Date(n.seen).toLocaleString())}">Offline</span>`
    : !n.approved ? `<span class="pill warn">Waiting · code ${esc(n.code.slice(0, 3) + ' ' + n.code.slice(3))}</span>`
    : !n.stream ? '<span class="pill">Connected, shows nothing</span>'
    : n.player && n.player.playing ? '<span class="pill ok">Playing</span>'
    : `<span class="pill warn" title="${esc((n.player && n.player.error) || (n.stream && n.stream.error) || '')}">Starting</span>`;
  if (!setH(box, list.length ? `<div class="scroll"><table class="stack"><thead><tr><th>Display</th><th>State</th><th>Shows</th><th>Picture</th><th></th></tr></thead><tbody>${list.map(n => `<tr>
      <td><b>${esc(n.name)}</b><div class="muted small">${esc(n.machine)} · ${esc(n.ip)} · ${n.kind === 'android' ? 'Android' : 'Windows'} · ${n.screenW}×${n.screenH}</div></td>
      <td>${st(n)}</td>
      <td>${n.approved ? (adm ? `<select data-nplace="${esc(n.id)}" style="max-width:280px">${nodePlaces(nodePlace(n))}</select>` : esc(n.wall ? ((D.walls || []).find(w => w.id === n.wall)?.name || n.wall) + (n.col >= 0 ? ` · display ${n.col + 1},${n.row + 1}` : ' · whole wall') : '—')) : '<span class="muted">Approve it first</span>'}</td>
      <td class="small">${n.stream ? `${n.stream.w}×${n.stream.h} · ${n.fps} fps · ${Math.round(n.stream.kbps / 1000)} Mbit/s${n.stream.encoder ? ' · ' + esc(n.stream.encoder) : ''}${n.stream.error ? `<div class="bad">${esc(n.stream.error)}</div>` : ''}${n.player && n.player.error && !n.player.playing ? `<div class="muted">${esc(n.player.error)}</div>` : ''}` : '<span class="muted">—</span>'}</td>
      <td class="acts">${!n.approved && adm ? `<button class="btn sm pri" data-napprove="${esc(n.id)}">Approve…</button>` : ''}${n.online && n.approved ? `<button class="btn sm" data-nident="${esc(n.id)}" title="Shows its name on that display for 10 seconds">Identify</button>` : ''}${adm && n.approved ? `<button class="btn sm" data-nedit="${esc(n.id)}">Settings</button>` : ''}${adm ? `<button class="btn sm" data-ndel="${esc(n.id)}">Remove</button>` : ''}</td></tr>`).join('')}</tbody></table></div>
    <p class="muted small" style="margin:6px 0 0">Each display uses one UDP port on this controller (${R.portBase}–${R.portBase + 63}); the installer opens them in the Windows firewall. About 12 Mbit/s per full HD display at 30 pictures a second.</p>`
    : '<p class="muted" style="margin:0">No display nodes yet. Install the Display Node app on a PC or Android box at a display and type this controller\'s address; it then appears here with a code.</p>')) return;
  const byId = id => list.find(n => n.id === id);
  $$('[data-nplace]', box).forEach(sel => sel.onchange = async () => { const [wall, col, row] = sel.value ? sel.value.split('|') : ['', '-1', '-1'];
    try { await api('PUT', '/api/nodes/' + sel.dataset.nplace, { wall, col: +col, row: +row }); toast('Saved'); loadNodes(); } catch (e) { fail(e); loadNodes(); } });
  $$('[data-nident]', box).forEach(b => b.onclick = () => api('POST', `/api/nodes/${b.dataset.nident}/identify`).then(() => toast('Its name shows on that display for 10 seconds')).catch(fail));
  $$('[data-napprove]', box).forEach(b => b.onclick = () => { const n = byId(b.dataset.napprove);
    modal('Approve ' + n.name, `<p class="muted" style="margin:0">Type the code shown on that display (${esc(n.machine)}, ${esc(n.ip)}), so you approve the right one.</p>
      <label class="f"><span>Code on the display</span><input type="text" id="naC" inputmode="numeric" maxlength="7" autocomplete="off" placeholder="123 456"></label>
      <label class="f"><span>Show on it</span><select id="naP">${nodePlaces('')}</select></label>`, async () => {
      const [wall, col, row] = $('#naP').value ? $('#naP').value.split('|') : ['', '-1', '-1'];
      await api('POST', `/api/nodes/${n.id}/approve`, Object.assign({ code: $('#naC').value.replace(/\s/g, '') }, $('#naP').value ? { wall, col: +col, row: +row } : {}));
      toast(n.name + ' approved'); loadNodes(); }, 'Approve'); });
  $$('[data-nedit]', box).forEach(b => b.onclick = () => { const n = byId(b.dataset.nedit);
    modal(n.name, `<label class="f"><span>Name</span><input type="text" id="neN" maxlength="60" value="${esc(n.name)}"></label>
      <div class="g2"><label class="f"><span>Pictures a second</span><select id="neF">${[25, 30, 60].map(f => `<option${f === n.fps ? ' selected' : ''}>${f}</option>`).join('')}</select></label>
      <label class="f"><span>Quality, Mbit/s (0 = automatic)</span><input type="number" id="neK" min="0" max="80" value="${Math.round((n.kbps || 0) / 1000)}"></label></div>
      <p class="muted small" style="margin:0">More pictures a second and higher quality need more network and more of the controller's graphics card.</p>`, async () => {
      await api('PUT', '/api/nodes/' + n.id, { name: $('#neN').value, fps: +$('#neF').value, kbps: (+$('#neK').value || 0) * 1000 }); toast('Saved'); loadNodes(); }, 'Save'); });
  $$('[data-ndel]', box).forEach(b => b.onclick = () => { const n = byId(b.dataset.ndel);
    modal('Remove ' + n.name + '?', '<p style="margin:0">It stops showing the wall and asks to join again (with a new code) while its app is running.</p>', async () => { await api('DELETE', '/api/nodes/' + n.id); loadNodes(); }, 'Remove'); });
}
// ---------- 1.0 EDID ----------
const b64file = f => new Promise((ok, no) => { const r = new FileReader(); r.onload = () => ok(String(r.result).split(',')[1]); r.onerror = no; r.readAsDataURL(f); });
const edidRes = i => i && i.native ? `${i.native.w}×${i.native.h} at ${Math.round(i.native.hz)} Hz` : '—';
async function loadEdid() {
  const box = $('#edidBox'); if (!box) return;
  let E; try { E = await api('GET', '/api/edid'); } catch (e) { box.innerHTML = `<span class="muted">${esc(e.message)}</span>`; return; }
  const adm = can(3), outs = (D.engine.status || {}).outputs || [];
  // Which Windows output shows this monitor: the same monitor name or product code.
  const winOf = o => { const i = o.info || {}; const m = outs.find(w => (w.monitor && i.name && w.monitor === i.name) || (w.product >= 0 && w.product === i.product && w.mfr === i.manufacturer)); return m ? m.name.replace(/^\\\\.\\/, '') : ''; };
  if (!E.helper) { box.innerHTML = `<div class="note warn">${esc(E.helperError || 'The Wall Pro helper service is not running.')}</div>`; return; }
  box.innerHTML = `<h3>Outputs</h3>
    ${E.nvidia ? `<p class="muted small" style="margin:0">Locking keeps each output's EDID even when a screen is switched off or its cable comes out, so Windows does not drop or rearrange the outputs and the wall stays put. Needs an NVIDIA professional card (RTX A/T series such as the T1000, or Quadro).</p>
      <div class="scroll"><table><thead><tr><th>Output</th><th>Card · connector</th><th>Screen or processor</th><th>EDID resolution</th><th>State</th><th></th></tr></thead><tbody>${E.outputs.map(o => `<tr><td><b>${esc(winOf(o) || '—')}</b></td><td>${esc(o.gpu)}${o.connector ? ' · ' + esc(o.connector) : ''}</td>
        <td>${o.info ? `${esc(o.info.name || '')} <span class="muted small">${esc(o.info.manufacturer)}${o.info.serial ? ' · ' + esc(o.info.serial) : ''}</span>` : '<span class="muted">Nothing connected</span>'}</td><td>${esc(edidRes(o.info))}</td>
        <td>${o.forced ? '<span class="pill">Locked</span>' : o.connected ? '<span class="pill off">Not locked</span>' : '<span class="pill off">Empty</span>'}</td>
        <td class="acts">${o.info ? `<a class="btn sm" href="/api/edid/outputs/${o.id}/file">Save .bin</a>` : ''}${adm ? `<button class="btn sm" data-eo="${o.id}">Set…</button>${o.forced ? `<button class="btn sm" data-eu="${o.id}">Unlock</button>` : o.connected && o.info ? `<button class="btn sm" data-el="${o.id}">Lock</button>` : ''}` : ''}</td></tr>`).join('') || '<tr><td colspan="6" class="muted">No NVIDIA outputs found.</td></tr>'}</tbody></table></div>
      ${adm ? '<div class="row"><button class="btn pri" id="eLockAll">Lock all connected outputs</button><button class="btn" id="eUnlockAll">Unlock all</button></div>' : ''}` : `<div class="note">${esc(E.nvidiaWhy || 'No NVIDIA card found.')}</div>`}
    <h3 style="margin-top:14px">Capture inputs</h3>
    ${E.magewell ? `<div class="scroll"><table><thead><tr><th>Input</th><th>Card</th><th>Offers sources</th><th>Modes</th><th></th></tr></thead><tbody>${E.inputs.map(i => `<tr><td><b>Input ${i.index + 1}</b></td><td>${esc(i.product || i.family || 'Magewell')}</td><td>${esc(edidRes(i.info))}</td>
        <td class="small">${esc((i.info && i.info.modes || []).join(', '))}${i.info && i.info.audio ? ' · audio' : ''}</td>
        <td class="acts">${i.info ? `<a class="btn sm" href="/api/edid/inputs/${i.index}/file">Save .bin</a>` : ''}${adm ? `<select data-ip="${i.index}" style="width:auto;max-width:220px"><option value="">Set to…</option>${E.presets.map(p => `<option value="${esc(p.id)}">${esc(p.label)}</option>`).join('')}<option value="custom">Other resolution…</option><option value="file">From a .bin file…</option></select>${i.saved ? `<button class="btn sm" data-ir="${i.index}">Restore original</button>` : ''}` : ''}</td></tr>`).join('') || '<tr><td colspan="5" class="muted">No Magewell inputs found.</td></tr>'}</tbody></table></div>
      <p class="muted small" style="margin:0">The card's own EDID is kept the first time you change it, so it can be restored. Unplug and replug the source if it does not pick up the change.</p>` : `<div class="note">${esc(E.magewellWhy || 'No Magewell capture card found.')}</div>`}`;
  const go = async (fn, msg) => { try { await fn(); toast(msg); loadEdid(); } catch (e) { fail(e); } };
  $$('[data-el]').forEach(b => b.onclick = () => go(() => api('POST', '/api/edid/outputs/lock', { ids: [+b.dataset.el] }), 'EDID locked'));
  $$('[data-eu]').forEach(b => b.onclick = () => go(() => api('POST', '/api/edid/outputs/lock', { ids: [+b.dataset.eu], unlock: true }), 'EDID unlocked'));
  const la = $('#eLockAll'); if (la) la.onclick = () => go(async () => { const r = await api('POST', '/api/edid/outputs/lock', {}); if (r.errors && r.errors.length) toast(r.errors[0]); }, 'Connected outputs locked');
  const ua = $('#eUnlockAll'); if (ua) ua.onclick = () => modal('Unlock every output?', '<p style="margin:0">Windows will use whatever each screen reports again. A screen that is off or unplugged then disappears from Windows, and the wall may move.</p>', async () => { await api('POST', '/api/edid/outputs/lock', { unlock: true }); toast('Outputs unlocked'); loadEdid(); }, 'Unlock all');
  $$('[data-eo]').forEach(b => b.onclick = () => edidModal('output', +b.dataset.eo));
  $$('[data-ir]').forEach(b => b.onclick = () => go(() => api('POST', `/api/edid/inputs/${b.dataset.ir}`, { restore: true }), 'Original EDID restored'));
  $$('[data-ip]').forEach(s => s.onchange = () => { const v = s.value, i = +s.dataset.ip; s.value = ''; if (!v) return;
    if (v === 'custom' || v === 'file') edidModal('input', i, v); else go(() => api('POST', `/api/edid/inputs/${i}`, { preset: v }), `Input ${i + 1}: ${v}`); });
}
function edidModal(kind, id, mode) {
  const out = kind === 'output';
  modal(out ? 'Set an EDID on this output' : `Set the EDID of input ${id + 1}`, `
    ${out ? '<p class="muted" style="margin:0">Forces an EDID on this output and locks it. Use it for LED processors and other devices that report the wrong resolution: Windows then offers exactly the size you give here as the output\'s own resolution.</p>' : '<p class="muted" style="margin:0">The source plugged into this input will offer this resolution.</p>'}
    <div class="seg"><label class="ck"><input type="radio" name="emK" value="res"${mode === 'file' ? '' : ' checked'}>A resolution</label><label class="ck"><input type="radio" name="emK" value="file"${mode === 'file' ? ' checked' : ''}>An EDID file (.bin)</label></div>
    <div class="g4" id="emR"><label class="f"><span>Width</span><input type="number" id="emW" value="${out ? (D.wall.led ? D.wall.outW : 1920) : 1920}" min="320" max="4096"></label><label class="f"><span>Height</span><input type="number" id="emH" value="${out ? (D.wall.led ? D.wall.outH : 1080) : 1080}" min="180" max="4096"></label><label class="f"><span>Refresh, Hz</span><input type="number" id="emZ" value="60" min="23" max="120"></label></div>
    <label class="f" id="emF" hidden><span>EDID file</span><input type="file" id="emFile" accept=".bin,.edid,.dat,application/octet-stream"></label>`, async () => {
      const file = $('input[name=emK][value=file]').checked;
      let body;
      if (file) { const f = $('#emFile').files[0]; if (!f) throw new Error('Choose an EDID file.'); body = { edid: await b64file(f) }; }
      else body = { width: +$('#emW').value, height: +$('#emH').value, hz: +$('#emZ').value };
      await api('POST', out ? `/api/edid/outputs/${id}` : `/api/edid/inputs/${id}`, body);
      toast(out ? 'EDID set and locked on the output' : `Input ${id + 1} EDID changed`); loadEdid();
    }, 'Apply');
  const sw = () => { const f = $('input[name=emK][value=file]').checked; $('#emR').hidden = f; $('#emF').hidden = !f; };
  $$('input[name=emK]').forEach(x => x.onchange = sw); sw();
}
function renderEngineBits() {
  const o = $('#outs'), st = D.engine.status || {};
  if (o) o.innerHTML = `<h3>Outputs</h3>${D.engine.connected ? `<div class="scroll"><table><thead><tr><th>Monitor</th><th>Position</th><th>Size</th></tr></thead><tbody>${(st.outputs || []).map(m => `<tr><td>${esc(m.name)}${m.primary ? ' (primary)' : ''}</td><td class="num">${m.x}, ${m.y}</td><td class="num">${m.w}×${m.h}</td></tr>`).join('')}</tbody></table></div>
    <dl class="kv"><dt>Graphics</dt><dd>${esc(st.gpu || '')}</dd><dt>Mode</dt><dd>${st.mode === 'span' ? 'Full wall across all monitors' : 'Preview window'}</dd><dt>Frame rate</dt><dd>${esc(st.fps ?? '')} fps</dd></dl>
    <p class="muted" style="margin:0;font-size:13px">In Windows display settings, arrange the monitors in the same grid as the wall.</p>` : '<div class="off-note">The wall engine is not connected, so outputs are unknown.</div>'}`;
  const e = $('#engineCard'); if (e) e.innerHTML = engineCard();
  const mc = $('#mtCard'); if (mc && !mc.contains(document.activeElement)) mc.innerHTML = mtCard();
}

function screenModal(x) {
  const e = x || { protocol: 'samsung', transport: 'tcp', setId: 1, baud: 9600 };
  const f = () => { const p = $('#sP').value, ser = $('#sT').value === 'serial' && p !== 'pjlink' && p !== 'wol';
    $('#sTL').hidden = p === 'pjlink' || p === 'wol'; $('#sHL').hidden = ser || p === 'wol'; $('#sCL').hidden = !ser; $('#sIL').hidden = p === 'pjlink' || p === 'wol'; $('#sWL').hidden = p !== 'pjlink'; };
  modal(x ? 'Edit ' + x.name : 'Add screen', `<label class="f"><span>Name</span><input type="text" id="sN" value="${esc(e.name || '')}" placeholder="Display 1 (top left)"></label>
  <div class="g2"><label class="f"><span>Control</span><select id="sP">${[['samsung', 'Samsung MDC'], ['lg', 'LG'], ['pjlink', 'PJLink (projectors, many displays)'], ['wol', 'Wake-on-LAN only (on, not off)']].map(([k, l]) => `<option value="${k}"${e.protocol === k ? ' selected' : ''}>${l}</option>`).join('')}</select></label>
  <label class="f" id="sTL"><span>Connection</span><select id="sT"><option value="tcp"${e.transport !== 'serial' ? ' selected' : ''}>Network</option><option value="serial"${e.transport === 'serial' ? ' selected' : ''}>RS232</option></select></label>
  <label class="f" id="sHL"><span>IP address</span><input type="text" id="sH" value="${esc(e.host || '')}" placeholder="10.20.5.31"></label>
  <label class="f" id="sCL"><span>COM port and speed</span><div class="row"><input type="text" id="sC" value="${esc(e.serialPort || '')}" placeholder="COM3" style="width:90px"><select id="sB" style="width:auto">${[9600, 19200, 38400, 115200].map(b => `<option${e.baud === b ? ' selected' : ''}>${b}</option>`).join('')}</select></div></label>
  <label class="f" id="sIL"><span>Display ID / set ID (0 = all on the RS232 chain)</span><input type="number" id="sI" min="0" max="254" value="${e.setId ?? 1}"></label>
  <label class="f" id="sWL"><span>PJLink password${x && x.hasSecret ? ' (leave empty to keep)' : ' (if set on the device)'}</span><input type="password" id="sW" autocomplete="new-password"></label>
  <label class="f"><span>MAC address for Wake-on-LAN (optional)</span><input type="text" id="sM" value="${esc(e.mac || '')}" placeholder="00:11:22:33:44:55"></label></div>
  <span class="muted" style="font-size:12.5px">Samsung: turn on MDC in the display menu (network port 1515). LG: network control port 9761. Many displays switch their network off in standby; add the MAC address so the controller can wake them.</span>`, async () => {
    await api('POST', '/api/screens', { id: x?.id, name: $('#sN').value, protocol: $('#sP').value, transport: $('#sT').value, host: $('#sH').value, serialPort: $('#sC').value, baud: +$('#sB').value, setId: +$('#sI').value, secret: $('#sW').value || null, mac: $('#sM').value });
    toast('Screen saved');
  }, x ? 'Save' : 'Add screen');
  $('#sP').onchange = f; $('#sT').onchange = f; f();
}

// ---------- meeting room ----------
// 10 Dec 2026 (note 11): the live part of the Meeting room page is its own card, redrawn in place only when what it
// shows changed, so the page no longer blinks when the room reports (calendar, people count, sharing, AI).
function roomLive(R) {
  const LBL = { auto: 'Automatic', full: 'Full screen', side: 'Side by side', quad: 'Four screens', camera: 'Presenter with camera' };
  return `<h3>Sharing now</h3>
    <div class="row" style="align-items:baseline"><span class="muted">Code</span><b class="roomcode">${esc(R.code)}</b><button class="btn sm" data-act="roomcode">New code</button></div>
    ${(R.waiting || []).length ? `<div class="note warn">${R.waiting.map(w => `<div class="row"><b>${esc(w.name)}</b><span class="muted">${esc(w.from || '')} wants to share</span><span class="sp"></span><button class="btn sm pri" data-act="roomok" data-id="${esc(w.id)}" data-ok="1">Let in</button><button class="btn sm" data-act="roomok" data-id="${esc(w.id)}" data-ok="0">Decline</button></div>`).join('')}</div>` : ''}
    ${R.wired ? '<div class="note">Laptop cable connected: its picture is on the wall.</div>' : ''}
    <div class="scroll"><table><thead><tr><th>Screen</th><th>Presenter</th><th>From</th><th></th></tr></thead><tbody>${(R.presenters || []).map(p => `<tr><td>${p.slot === 0 ? 'AirPlay' : p.slot === 9 ? 'Miracast' : p.slot}</td><td><b>${esc(p.name)}</b></td><td class="muted">${esc(p.from || '')}</td><td class="acts"><button class="btn sm" data-act="roomstop" data-id="${p.slot}">Stop</button></td></tr>`).join('') || '<tr><td colspan="4" class="muted">Nobody is sharing.</td></tr>'}</tbody></table></div>
    <div class="row">${Object.entries(LBL).map(([k, l]) => `<button class="btn sm${R.layout === k ? ' pri' : ''}" data-act="roomlay" data-id="${k}">${l}</button>`).join('')}</div>
    <div class="meetbar${R.meetingSince ? ' live' : ''}">
      <div class="meetst">${R.meetingSince ? `<i></i><div><b>Meeting in progress</b><span>since ${esc(new Date(R.meetingSince).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' }))}</span></div>` : '<i></i><div><b>No meeting</b><span>The room is ready</span></div>'}</div>
      ${R.people != null ? `<span class="pill" title="People the room camera counts">${R.people} ${R.people === 1 ? 'person' : 'people'} in the room</span>` : ''}
      <span class="sp"></span>
      ${R.camera || R.byom?.laptop || R.cameraOn ? `<button class="btn sm tog${R.cameraOn ? ' on' : ''}" data-act="roomcam" data-id="${R.cameraOn ? 0 : 1}" aria-pressed="${R.cameraOn}" title="${R.cameraOn ? 'Switch the room camera off' : 'Switch the room camera on'}">${ic('camera')} Camera ${R.cameraOn ? 'on' : 'off'}</button>`
        : `<button class="btn sm tog" disabled title="Choose the room camera first: Room settings → Camera for &quot;Presenter with camera&quot; (or a laptop on Room Connect)">${ic('camera')} No camera chosen</button>`}
      ${R.captions ? `<button class="btn sm tog${R.captions.on ? ' on' : ''}" data-act="roomcc" data-id="${R.captions.on ? 0 : 1}" aria-pressed="${!!R.captions.on}" title="Live captions on the wall (meeting-room AI)">Captions ${R.captions.on ? 'on' : 'off'}</button>` : ''}
      ${R.meetingSince ? '<button class="btn dan" data-act="roomend">End meeting</button>' : '<button class="btn pri" data-act="roomstart">Start meeting</button><button class="btn" disabled title="No meeting is running">End meeting</button>'}
    </div>
    <p class="muted" style="margin:0;font-size:12.5px">End meeting stops every share, switches the room camera off (off the wall, and no longer sent to a laptop using Room Connect) and makes a new sharing code.</p>
    <p class="muted" style="margin:0;font-size:13px">Visitors open ${R.urls.length ? R.urls.map(u => `<code class="k">${esc(u)}</code>`).join(' or ') : '<b>the HTTPS address</b> (HTTPS is off)'} on a laptop on the same network and type the code. The first time, the browser warns that the certificate is self-signed: choose Advanced, then Continue.${R.airplay ? ` iPhones, iPads and Macs can also use <b>Screen Mirroring</b> and pick <b>${esc(R.name)}</b>${R.airplayCode ? '; the first time in each meeting they type the code' : ''}.` : ''}${R.miracast ? ` Android phones (Smart View, Cast or Screen mirroring) and Windows laptops (Windows key + K) pick <b>${esc(R.miracastName)}</b>.` : ''}</p>
  `;
}
async function refreshRoomLive() {
  let R; try { R = await api('GET', '/api/room'); } catch (e) { return; }
  if (U.page !== 'room') return;
  U.roomR = R;
  setCard($('#roomLive'), roomLive(R));
  setCard($('#calSt'), calStatus(R.booking));
  setCard($('#roomToday'), calStatus(R.booking));
}
async function renderRoom(v) {
  let R; try { R = await api('GET', '/api/room'); } catch (e) { v.innerHTML = `<div class="off-note">${esc(e.message)}</div>`; return; }
  if (U.page !== 'room') return;
  const ed = can(2), cams = D.sources.filter(s => ['hdmi', 'stream', 'vnc', 'rdp', 'desktop'].includes(s.type));
  const LBL = { auto: 'Automatic', full: 'Full screen', side: 'Side by side', quad: 'Four screens', camera: 'Presenter with camera' };
  const sec = U.roomSec || 'overview', SEC = { overview: ['Meeting room', 'What is happening in the room now: sharing, the meeting, the camera and today\'s bookings'], settings: ['Room & sharing', 'The room\'s name, welcome screen and how laptops, phones and tablets share (browser, AirPlay, Miracast, cable)'], devices: ['Touch panels & controls', 'Tablets in the room, and buttons for lights, blinds, screens and air conditioning'], calendar: ['Calendar', 'The room\'s calendar: Microsoft 365, Google, a published calendar or Wall Pro\'s own'], ai: ['Meeting AI', 'Private AI on this PC: captions, notes, voice commands, framing and people count'], byom: ['Bring your own meeting', 'A laptop in a Teams, Zoom or Meet call uses the room camera, microphone and screens'], idle: ['Idle screen', 'What the room screen shows while nobody uses the room'] }[sec] || [];
  v.innerHTML = `<div class="pghead"><div><h1>${esc(SEC[0])}</h1><p>${esc(SEC[1])}</p></div><div class="row"${sec === 'overview' ? '' : ' hidden'}><a class="btn" href="/draw?host=1" target="_blank" rel="noopener">Draw / whiteboard</a><a class="btn" href="/room" target="_blank" rel="noopener">Open room control</a>${R.layout && D.onWall !== 'L-room' ? '<button class="btn pri" data-act="roomon">Show the meeting room on the wall</button>' : ''}</div></div>
  <div class="two" data-sec="overview">
  <div class="panel card" id="roomLive">${roomLive(R)}</div>
  <div style="display:grid;gap:14px;align-content:start"><div class="panel card" id="roomScr">${roomScreens()}</div>
  <div class="panel card"><h3>Today in this room</h3><div id="roomToday">${calStatus(R.booking)}</div>${R.booking ? '' : '<p class="muted small" style="margin:0">Connect the room\'s calendar under <a href="#room/calendar">Calendar</a> to see its meetings here and on the touch panel.</p>'}</div></div></div>
  <div data-sec="settings">
  <form class="panel card" id="roomf"><h3>Room settings</h3>
    <label class="f"><span>Room name</span><input type="text" id="rN" value="${esc(R.name)}" maxlength="60"${ed ? '' : ' disabled'}></label>
    <label class="f"><span>Message on the welcome screen</span><input type="text" id="rM" value="${esc(R.message)}" maxlength="160"${ed ? '' : ' disabled'}></label>
    <label class="f"><span>Wi-Fi name for guests (optional)</span><input type="text" id="rW" value="${esc(R.wifi)}" maxlength="60"${ed ? '' : ' disabled'}></label>
    <label class="f"><span>Camera for "Presenter with camera"</span><select id="rC"${ed ? '' : ' disabled'}><option value="">None</option>${cams.map(c => `<option value="${esc(c.id)}"${c.id === R.camera ? ' selected' : ''}>${esc(c.name)}</option>`).join('')}</select></label>
    <label class="f"><span>Laptop cable (HDMI input shown as soon as a laptop is plugged in)</span><select id="rH"${ed ? '' : ' disabled'}><option value="">None</option>${D.sources.filter(x => x.type === 'hdmi').map(c => `<option value="${esc(c.id)}"${c.id === R.hdmi ? ' selected' : ''}>${esc(c.name)}</option>`).join('')}</select></label>
    <label class="ck"><input type="checkbox" id="rA"${R.auto ? ' checked' : ''}${ed ? '' : ' disabled'}>Change the wall by itself when people start or stop sharing</label>
    <label class="ck"><input type="checkbox" id="rP"${R.approve ? ' checked' : ''}${ed ? '' : ' disabled'}>The host lets each presenter in (from here or the room control page)</label>
    <label class="ck"><input type="checkbox" id="rS"${R.screens ? ' checked' : ''}${ed ? '' : ' disabled'}${(D.screens || []).length ? '' : ' title="Set up screens on the Displays page first"'}>Switch the screens on when someone presents and off at End meeting</label>
    <label class="ck"><input type="checkbox" id="rAp"${R.airplayOn ? ' checked' : ''}${ed && R.airplayInstalled ? '' : ' disabled'}>AirPlay: iPhones, iPads and Macs mirror with Screen Mirroring (no app needed)</label>
    <label class="ck" style="margin-left:26px"><input type="checkbox" id="rApC"${R.airplayCode ? ' checked' : ''}${ed && R.airplayInstalled ? '' : ' disabled'}>Ask for the sharing code the first time a device mirrors in each meeting</label>
    ${!R.airplayInstalled ? '<span class="muted" style="font-size:12.5px">The AirPlay receiver is not installed with this copy of Wall Pro.</span>' : R.airplayStatus ? `<span class="muted" style="font-size:12.5px">AirPlay: ${esc(R.airplayStatus.detail || R.airplayStatus.state)}</span>` : ''}
    <label class="ck"><input type="checkbox" id="rMc"${R.miracastOn ? ' checked' : ''}${ed ? '' : ' disabled'}>Miracast: Android phones and Windows laptops project with no app (needs a Wi-Fi card and Windows' Wireless Display feature)</label>
    ${R.miracastStatus && R.miracastStatus.state !== 'off' ? `<span class="muted" style="font-size:12.5px">Miracast: ${esc(R.miracastStatus.detail || R.miracastStatus.state)}${R.miracastStatus.wifi ? ' · ' + esc(R.miracastStatus.wifi) : ''}</span>` : ''}
    <label class="ck"><input type="checkbox" id="rTi"${R.touchInk ? ' checked' : ''}${ed ? '' : ' disabled'}>The room's touch screen draws on the picture (annotation and whiteboard)</label>
    <label class="f"><span>Switch the screens off after this many idle minutes (0 = never)</span><input type="number" id="rZ" min="0" max="720" value="${R.sleepMin || 0}"${ed ? '' : ' disabled'}></label>
    ${(D.screens || []).length ? '' : '<span class="muted" style="font-size:12.5px">Screen power needs the screens set up under Displays → Screen power.</span>'}
    ${ed ? '<div class="row"><button class="btn pri">Save</button></div>' : ''}
  </form></div>
  ${ed ? `<div class="two" data-sec="devices">
  <div class="panel card"><h3>Touch panels</h3>
    <p class="muted" style="margin:0">A tablet or touch screen in the room runs sharing, layouts, the camera, sound, screens, lights and blinds. On the tablet's browser open ${(D.server.lan || []).slice(0, 1).map(u => `<code class="k">${esc(u.replace(/\/$/, ''))}/panel</code>`).join('') || '<code class="k">http://&lt;this PC&gt;:8080/panel</code>'}, then pair it here with the code it shows.${R.urls.length ? ` For an encrypted connection (no "Not secure" warning), first trust the controller's certificate on the tablet (<a href="/trust" target="_blank" rel="noopener">steps</a>), then open <code class="k">${esc(R.urls[0].replace(/\/share$/, '/panel'))}</code> instead.` : ''}</p>
    <div id="panelsT" class="scroll"><span class="muted">Loading…</span></div>
    <div class="row"><button class="btn pri" data-act="panelpair">Pair a panel</button></div>
    <form class="row" id="pinf" style="align-items:flex-end"><label class="f" style="flex:1;margin:0"><span>PIN for the panels' settings (4 to 8 digits${R.panelPin ? '; a PIN is set' : '; none set, so the settings button is hidden'})</span><input type="password" inputmode="numeric" id="pinV" maxlength="8" autocomplete="new-password" placeholder="${R.panelPin ? '••••' : 'e.g. 4321'}"></label><button class="btn">Set PIN</button>${R.panelPin ? '<button type="button" class="btn" id="pinRm">Remove</button>' : ''}</form>
  </div>
  <div class="panel card"><h3>Room controls</h3>
    <p class="muted" style="margin:0">Buttons on the touch panel for lights, blinds, projector screens, air conditioning and anything else that takes a network, serial or web command.</p>
    <div id="rbT">${roomButtonsTable(R.buttons || [])}</div>
    <div class="row"><button class="btn" data-act="rbadd">Add button</button></div>
  </div></div>` : ''}
  <div class="panel card" id="calCard" data-sec="calendar"><h3>Room calendar</h3><div id="calBody"><span class="muted">Loading…</span></div></div>
  ${can(3) ? '<div class="panel card" id="aiCard" data-sec="ai"><h3>Meeting Room Private AI</h3><p class="muted small" style="margin:0 0 8px">Runs only on this PC: no internet, no cloud. A yearly add-on to Meet Pro. The control room AI is under Wall Pro → Private AI.</p><div id="aiBody"><span class="muted">Loading…</span></div></div>' : ''}
  <div class="panel card" id="byomCard" data-sec="byom"><h3>Bring your own meeting</h3>${byomBody(R.byom, ed)}</div>
  <div class="panel card" id="sgCard" data-sec="idle"><h3>Idle screen (signage)</h3><div id="sgBody"></div></div>`;
  U.roomButtons = R.buttons || []; U.roomR = R;
  clearInterval(U.rsnapT); U.rsnapT = setInterval(() => { const im = $('#rsnap'); if (!im || U.page !== 'room') return clearInterval(U.rsnapT); if (!document.hidden) im.src = `/api/engine/snapshot?w=960&wall=main&t=${Date.now()}`; }, 4000);
  $('#roomLive')._html = roomLive(R);
  // 10 Dec 2026 (note 12): one part of the meeting room at a time, chosen in the menu; only that part loads.
  $$('#view [data-sec]').forEach(e => e.hidden = e.dataset.sec !== sec);
  if (sec === 'calendar') renderCal(R.booking);
  wireByom(R.byom, ed); renderSg(R.signage, ed);
  if (can(3) && sec === 'ai') loadAi(true);
  if (ed) {
    if (sec === 'devices') loadPanels();
    $('#pinf').onsubmit = async e => { e.preventDefault(); const v = $('#pinV').value.trim(); if (!/^\d{4,8}$/.test(v)) return fail(new Error('Use a PIN of 4 to 8 digits.')); try { await api('PUT', '/api/room', { panelPin: v }); toast('Panel PIN set'); render(); } catch (err) { fail(err); } };
    const rm = $('#pinRm'); if (rm) rm.onclick = async () => { try { await api('PUT', '/api/room', { panelPin: '' }); toast('Panel PIN removed'); render(); } catch (err) { fail(err); } };
  }
  const f = $('#roomf'); if (f && ed) f.onsubmit = async e => { e.preventDefault(); try { await api('PUT', '/api/room', { touchInk: $('#rTi').checked,  name: $('#rN').value, message: $('#rM').value, wifi: $('#rW').value, camera: $('#rC').value, auto: $('#rA').checked, hdmi: $('#rH').value, approve: $('#rP').checked, screens: $('#rS').checked, sleepMin: +$('#rZ').value || 0, ...(R.airplayInstalled ? { airplay: $('#rAp').checked, airplayCode: $('#rApC').checked } : {}), miracast: $('#rMc').checked }); toast('Room settings saved'); } catch (err) { fail(err); } };
}

// ---------- 1.6 meeting-room AI ----------
let AI = null, aiTimer = 0;
const aiSize = n => n >= 1e9 ? (n / 1e9).toFixed(n >= 1e10 ? 0 : 1) + ' GB' : Math.round(n / 1e6) + ' MB';
const AI_LANGS = [['auto', 'Detect it (any language)'], ['en', 'English'], ['hi', 'Hindi'], ['ar', 'Arabic'], ['zh', 'Chinese (Mandarin)'], ['yue', 'Chinese (Cantonese)'], ['es', 'Spanish'], ['de', 'German'], ['it', 'Italian'], ['fr', 'French']];
const AI_PILL = { running: '', starting: 'warn', error: 'bad', stopped: 'off' };
async function loadAi(full) {
  clearTimeout(aiTimer);
  if (U.page === 'wallai') { aiwLoad(); return; }
  try { AI = await api('GET', '/api/ai'); } catch (e) { if ($('#aiBody')) $('#aiBody').innerHTML = `<div class="note warn">${esc(e.message)}</div>`; return; }
  if (U.page !== 'room' || !$('#aiBody')) return;
  if (full || !$('#aiForm')) aiDraw(); else { $('#aiStat').innerHTML = aiStatus(); $('#aiModels').innerHTML = aiModels(); aiWireModels(); }
  const busy = AI.models.some(m => m.download && ['downloading', 'checking'].includes(m.download.state)) || [AI.speech, AI.text].some(p => p.state === 'starting' || p.state === 'error') || AI.captions?.state === 'listening';
  aiTimer = setTimeout(() => loadAi(false), busy ? 2000 : 10000);
}
function aiStatus() {
  const p = (lbl, x) => `<div class="row" style="gap:8px;align-items:baseline"><span class="pill ${AI_PILL[x.state] ?? 'off'}">${lbl}</span><span class="muted small">${esc(x.detail || x.state)}</span></div>`;
  const c = AI.captions;
  return (AI.blocker && AI.on ? `<div class="note warn">${esc(AI.blocker)}</div>` : '') + p('Speech (captions)', AI.speech) + p('Text (meeting notes)', AI.text)
    + (AI.presence && AI.presenceStatus ? p('People', { state: AI.presenceStatus.state === 'watching' ? 'running' : AI.presenceStatus.state === 'error' ? 'error' : AI.presenceStatus.state === 'waiting' ? 'starting' : 'stopped', detail: AI.presenceStatus.detail }) : '')
    + ((AI.framing || AI.ptzTrack) && AI.framingStatus ? p('Camera', { state: AI.framingStatus.state === 'running' ? 'running' : AI.framingStatus.state === 'error' ? 'error' : AI.framingStatus.state === 'waiting' ? 'starting' : 'stopped', detail: AI.framingStatus.detail }) : '')
    + (AI.faces && AI.faceModel ? p('Faces', { state: AI.faceModel.state === 'watching' ? 'running' : AI.faceModel.state === 'error' ? 'error' : AI.faceModel.state === 'waiting' ? 'starting' : 'stopped', detail: AI.faceModel.detail || AI.faceModel.error || '' }) : '')
    + (c ? p('Captions', { state: c.state === 'listening' ? 'running' : c.state === 'error' ? 'error' : c.state === 'waiting' ? 'starting' : 'stopped', detail: c.detail + (c.lines?.length ? ' Now: “' + c.lines.join(' ') + '”' : '') }) : '');
}
function aiModels() {
  return `<table><thead><tr><th>Model</th><th>Size</th><th>Use</th><th>Status</th><th></th></tr></thead><tbody>${AI.models.map(m => {
    const d = m.download, act = d && ['downloading', 'checking'].includes(d.state);
    const rec = AI.recommended[m.kind] === m.id ? ' <span class="pill">Recommended for this PC</span>' : '';
    const st = m.installed ? '<span class="pill">On this PC</span>' : act ? (d.state === 'checking' ? 'Checking the file…' : `Downloading ${Math.floor(100 * d.done / d.total)}% (${aiSize(d.done)} of ${aiSize(d.total)})`) + (d.error ? `<br><span class="muted small">${esc(d.error)}</span>` : '')
      : d && d.state === 'error' ? `<span class="pill bad">Failed</span> <span class="muted small">${esc(d.error || '')}</span>` : m.partial ? `<span class="muted">${aiSize(m.partial)} downloaded</span>` : '<span class="muted">Not downloaded</span>';
    const btn = m.installed ? `<button class="btn sm" data-aidel="${m.id}">Remove</button>` : act ? `<button class="btn sm" data-aistop="${m.id}">Stop</button>` : `<button class="btn sm" data-aidl="${m.id}">${m.partial ? 'Resume' : 'Download'}</button>`;
    return `<tr><td><b>${esc(m.name)}</b>${rec}<br><span class="muted small">${m.kind === 'speech' ? 'Speech' : m.kind === 'text' ? 'Text' : 'Vision (Control Room Private AI)'} · ${esc(m.licence)} licence</span></td><td class="nowrap">${aiSize(m.size)}</td><td class="small">${esc(m.note)}</td><td>${st}</td><td class="acts">${btn}</td></tr>`;
  }).join('')}</tbody></table>`;
}
function aiWireModels() {
  $$('[data-aidl]').forEach(b => b.onclick = async () => { try { await api('POST', `/api/ai/models/${b.dataset.aidl}/download`); loadAi(false); } catch (e) { fail(e); } });
  $$('[data-aistop]').forEach(b => b.onclick = async () => { try { await api('DELETE', `/api/ai/models/${b.dataset.aistop}/download`); loadAi(false); } catch (e) { fail(e); } });
  $$('[data-aidel]').forEach(b => b.onclick = async () => { if (confirm('Remove this model from the PC? You can download it again later.')) { try { await api('DELETE', `/api/ai/models/${b.dataset.aidel}`); loadAi(false); } catch (e) { fail(e); } } });
}
async function aiShifts() {
  let L; try { L = await api('GET', '/api/ai/shifts'); } catch { return; }
  const box = $('#aiShifts'); if (!box || !L.length) return;
  box.innerHTML = `<details><summary class="muted">Shift reports (${L.length})</summary>${L.map(r => `<div class="row" style="align-items:center;gap:8px;padding:4px 0"><span style="flex:1">${esc(r.first || r.id)}</span><button type="button" class="btn sm" data-shv="${r.id}">Read</button><button type="button" class="btn sm" data-shw="${r.id}">Show on the wall</button></div>`).join('')}</details>`;
  $$('[data-shv]').forEach(b => b.onclick = async () => { const t = await (await fetch('/api/ai/shifts/' + b.dataset.shv)).text(); modal('Shift report', `<pre style="white-space:pre-wrap;max-height:60vh;overflow:auto;font:inherit">${esc(t)}</pre>`); });
  $$('[data-shw]').forEach(b => b.onclick = async () => { try { await api('POST', `/api/ai/shifts/${b.dataset.shw}/wall`); toast('Summary on the wall for a minute'); } catch (e) { fail(e); } });
}
async function aiUse() {
  let D; try { D = await api('GET', '/api/ai/occupancy?days=14'); } catch { return; }
  const box = $('#aiUse'); if (!box) return;
  const h = m => m >= 60 ? `${Math.floor(m / 60)} h ${m % 60} min` : `${m} min`;
  box.innerHTML = `<details><summary class="muted">Room use, last 14 days</summary><table><thead><tr><th>Day</th><th>People in the room</th><th>Most at once</th><th>On average</th><th>Busiest hour</th></tr></thead><tbody>${D.map(d => `<tr><td>${new Date(d.date + 'T00:00').toLocaleDateString([], { weekday: 'short', day: 'numeric', month: 'short' })}</td>
    <td>${d.watched ? h(d.occupiedMin) : '<span class="muted">not counted</span>'}</td><td>${d.watched ? d.peak : ''}</td><td>${d.occupiedMin ? d.avgPeople : ''}</td><td>${d.busiestHour != null ? `${String(d.busiestHour).padStart(2, '0')}:00` : ''}</td></tr>`).join('')}</tbody></table></details>`;
}
const NOTE_ST = { none: 'No notes', waiting: 'Waiting for the text model', writing: 'Writing notes…', done: 'Notes ready', failed: 'Notes failed', short: 'Too short for notes' };
async function aiMeetings() {
  let L; try { L = await api('GET', '/api/ai/meetings'); } catch (e) { return; }
  const box = $('#aiMeet'); if (!box) return;
  const t = d => d ? new Date(d).toLocaleString([], { day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit' }) : '';
  box.innerHTML = L.length ? `<table><thead><tr><th>Meeting</th><th>Heard</th><th>Notes</th><th></th></tr></thead><tbody>${L.map(m => `<tr data-mid="${esc(m.id)}"><td><b>${esc(m.title || 'Meeting')}</b><br><span class="muted small">${t(m.start)}${m.end ? '–' + new Date(m.end).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' }) : ''}</span></td>
    <td class="nowrap">${m.heard ? `${m.words} words` : '<span class="muted">Nothing heard</span>'}${m.speakers ? `<br><span class="muted small">${m.speakers} ${m.speakers === 1 ? 'voice' : 'voices'}</span>` : ''}${m.people ? `<br><span class="muted small">${m.people} ${m.people === 1 ? 'person' : 'people'} seen</span>` : ''}</td><td><span class="pill ${m.notes === 'done' ? '' : m.notes === 'failed' ? 'bad' : m.notes === 'writing' || m.notes === 'waiting' ? 'warn' : 'off'}">${NOTE_ST[m.notes] || m.notes}</span>${m.error && m.notes !== 'done' ? `<br><span class="muted small">${esc(m.error)}</span>` : ''}${m.sentTo ? `<br><span class="muted small">Sent to ${esc(m.sentTo)}</span>` : ''}</td>
    <td class="acts">${m.notes === 'done' ? `<button class="btn sm" data-mact="view">Notes</button><button class="btn sm" data-mact="send">Email</button>${AI.erpUrl ? `<button class="btn sm" data-mact="erp" title="Action items to Hipersign ERP">${m.erp ? `ERP (${m.erp})` : 'To ERP'}</button>` : ''}` : ''}${m.speakers ? '<button class="btn sm" data-mact="spk">Speakers</button>' : ''}${m.people ? '<button class="btn sm" data-mact="ppl">People</button>' : ''}${m.heard ? `<button class="btn sm" data-mact="tr">Transcript</button><button class="btn sm" data-mact="redo">${m.notes === 'done' ? 'Write again' : 'Write notes'}</button>` : ''}<button class="btn sm" data-mact="del">Delete</button></td></tr>`).join('')}</tbody></table>`
    : '<span class="muted">No meetings yet. With captions on, each meeting\'s words are kept here and its notes written when it ends.</span>';
  $$('#aiMeet [data-mact]').forEach(b => b.onclick = async () => {
    const id = b.closest('tr').dataset.mid, a = b.dataset.mact;
    try {
      if (a === 'view') { const r = await fetch(`/api/ai/meetings/${id}/notes`); modal('Meeting notes', `<pre style="white-space:pre-wrap;max-height:60vh;overflow:auto;font:inherit">${esc(await r.text())}</pre>`); }
      else if (a === 'erp') { b.disabled = true; b.textContent = 'Sending…'; try { const r = await api('POST', `/api/ai/meetings/${id}/erp`); modal('Sent to Hipersign ERP', `<ul>${r.made.map(x => `<li>${esc(x)}</li>`).join('')}</ul>`); } finally { aiMeetings(); } }
      else if (a === 'tr') exportFile(`/api/ai/meetings/${id}/transcript`);
      else if (a === 'ppl') {
        const F = await api('GET', `/api/ai/meetings/${id}/faces`);
        modal('Who was in the room', F.length ? `<p class="muted">People the room camera saw. Name them for the notes; tick "Remember" to know them in later meetings.</p><div style="display:grid;grid-template-columns:repeat(auto-fill,minmax(150px,1fr));gap:12px">${F.map(f => `<div>
          ${f.picture ? `<img src="/api/ai/meetings/${id}/faces/${f.n}" style="width:112px;height:112px;border-radius:8px;display:block" alt="Person ${f.n}">` : ''}
          <label class="f" style="margin:4px 0 0"><span class="small">Person ${f.n}${f.known ? ` (looks like ${esc(f.known)})` : ''}</span><input type="text" data-face="${f.n}" value="${esc(f.name || '')}" placeholder="${esc(f.known || 'Name')}" maxlength="60"></label>
          <label class="ck small" style="margin:2px 0 0"><input type="checkbox" data-frem="${f.n}">Remember</label></div>`).join('')}</div>` : '<p class="muted">No one was recognised in this meeting (faces are only looked for while the room camera is on).</p>', F.length ? async () => {
          const names = {}; $$('[data-face]').forEach(i => names[i.dataset.face] = i.value);
          await api('PUT', `/api/ai/meetings/${id}/faces`, { names, remember: $$('[data-frem]').filter(c => c.checked).map(c => +c.dataset.frem) });
          toast('Names saved'); loadAi(true);
        } : null, 'Save names');
      }
      else if (a === 'spk') {
        const P = await api('GET', `/api/ai/meetings/${id}/speakers`);
        const seen = AI.faces ? await api('GET', `/api/ai/meetings/${id}/faces`).catch(() => []) : [];
        const sugg = [...new Set([...seen.map(f => f.name || f.known), ...(AI.speakerModel?.remembered || []).map(v => v.name)].filter(Boolean))];
        modal('Who spoke', `<p class="muted">Give each voice a name. The transcript and the notes use the names (press "Write again" for new notes).</p>${P.map(p => `<div style="border-top:1px solid var(--line);padding:8px 0">
          <div class="row" style="align-items:flex-end;gap:10px"><label class="f" style="flex:1;margin:0"><span>Speaker ${p.n}${p.known ? ` (sounds like ${esc(p.known)})` : ''} · ${p.phrases} phrases, ${p.words} words</span><input type="text" data-spk="${p.n}" value="${esc(p.name || '')}" placeholder="${esc(p.known || 'Name')}" maxlength="60" list="spkSugg"></label>
          ${p.canRemember ? `<label class="ck" style="margin:0 0 6px"><input type="checkbox" data-rem="${p.n}">Remember this voice</label>` : ''}</div>
          ${p.said.map(t => `<div class="muted small">“${esc(t)}”</div>`).join('')}</div>`).join('')}${sugg.length ? `<datalist id="spkSugg">${sugg.map(n => `<option value="${esc(n)}">`).join('')}</datalist><p class="muted small">Seen or known in this room: ${sugg.map(esc).join(', ')}</p>` : ''}`, async () => {
          const names = {}; $$('[data-spk]').forEach(i => names[i.dataset.spk] = i.value);
          await api('PUT', `/api/ai/meetings/${id}/speakers`, { names, remember: $$('[data-rem]').filter(c => c.checked).map(c => +c.dataset.rem) });
          toast('Names saved'); aiMeetings(); loadAi(true);
        }, 'Save names');
      }
      else if (a === 'send') modal('Email the notes', `<label class="f"><span>To (leave empty for the usual people)</span><input type="text" id="mTo" placeholder="${esc(AI.notesTo || 'name@company.com')}"></label>`, async () => { await api('POST', `/api/ai/meetings/${id}/send`, { to: $('#mTo').value }); toast('Notes sent'); aiMeetings(); }, 'Send');
      else if (a === 'redo') { await api('POST', `/api/ai/meetings/${id}/notes`); toast('Writing the notes…'); setTimeout(aiMeetings, 1500); }
      else if (a === 'del' && confirm('Delete what was heard in this meeting, and its notes? This cannot be undone.')) { await api('DELETE', `/api/ai/meetings/${id}`); aiMeetings(); }
    } catch (e) { fail(e); }
  });
  if (L.some(m => m.notes === 'writing' || m.notes === 'waiting')) setTimeout(() => { if (U.page === 'room') aiMeetings(); }, 4000);
}
function aiDraw() {
  const L = AI.licence, H = AI.hardware, opt = kind => `<option value="">Choose…</option>` + AI.models.filter(m => m.kind === kind).map(m =>
    `<option value="${m.id}"${(kind === 'speech' ? AI.speechModel : AI.textModel) === m.id ? ' selected' : ''}>${esc(m.name)}${m.installed ? '' : ' (download it below)'}${AI.recommended[kind] === m.id ? ' · recommended' : ''}</option>`).join('');
  $('#aiBody').innerHTML = `<p class="muted" style="margin:0">Live captions on the wall and meeting notes (summary, decisions, action items), worked out on this PC. Sound and text never leave it. English, Hindi, Arabic, Chinese (Mandarin and Cantonese), Spanish, German, Italian and French.</p>
    <div class="note${L.allowed ? '' : ' warn'}">${esc(L.message)}</div>
    <div class="muted small">This PC: graphics <b>${esc(H.graphics)}</b>${H.kind === 'card' ? ` (${H.gpuMemGb} GB of its own)` : H.kind === 'built-in' ? ' (built in, uses the PC\'s memory)' : ''}, memory <b>${H.memGb} GB</b>${AI.freeGb != null ? `, ${AI.freeGb} GB free on the data drive` : ''}. ${esc(H.advice)}</div>
    <form id="aiForm" style="display:grid;gap:10px">
      <label class="ck"><input type="checkbox" id="aiOn"${AI.on ? ' checked' : ''}${L.allowed || AI.on ? '' : ' disabled'}>Switch the meeting-room AI on</label>
      <div class="g2"><label class="f"><span>Speech model (captions)</span><select id="aiSp">${opt('speech')}</select></label><label class="f"><span>Text model (meeting notes)</span><select id="aiTx">${opt('text')}</select></label></div>
      <div class="g2"><label class="f"><span>Keep transcripts and notes for this many days</span><input type="number" id="aiDays" min="1" max="365" value="${AI.notesDays}"></label>
        <label class="ck" style="align-self:end"><input type="checkbox" id="aiGpu"${AI.gpu ? ' checked' : ''}>Use the graphics (switch off to use only the processor)</label></div>
      <label class="ck"><input type="checkbox" id="aiFace"${AI.faces ? ' checked' : ''}>Recognise who is in the room by face, while the room camera is on in a meeting (off by default; tell people first. Switching this off deletes every face kept)${AI.faceModel && !AI.faceModel.available ? ' <span class="muted small">(needs AI pack 1.6.2 or later)</span>' : ''}</label>
      ${AI.faces && AI.faceModel?.remembered?.length ? `<div class="muted small">Faces known: ${AI.faceModel.remembered.map(v => `${esc(v.name)} <a href="#" data-forgetface="${esc(v.name)}">forget</a>`).join(' · ')}</div>` : ''}
      <h4 style="margin:6px 0 0">Live captions</h4>
      <label class="ck"><input type="checkbox" id="aiCcAuto"${AI.captionsAuto ? ' checked' : ''}>Captions during meetings (anyone can switch them off or on from the touch panel or this page)</label>
      <div class="g2"><label class="f"><span>Language spoken</span><select id="aiLang">${AI_LANGS.map(([k, l]) => `<option value="${k}"${AI.language === k ? ' selected' : ''}>${l}</option>`).join('')}</select></label>
        <label class="f"><span>Microphone</span><select id="aiMic"><option value="">The first microphone found</option>${AI.mic ? `<option value="${esc(AI.mic)}" selected>${esc(AI.mic)}</option>` : ''}</select></label></div>
      <label class="ck"><input type="checkbox" id="aiEn"${AI.captionsEnglish ? ' checked' : ''}>Show the captions in English, whatever language is spoken</label>
      <div class="g2" style="grid-template-columns:repeat(4,minmax(0,1fr))"><label class="ck" style="align-self:end"><input type="checkbox" id="aiOnWall"${AI.captionsOnWall ? ' checked' : ''}>On the wall</label>
        <label class="f"><span>Text size (% of a screen's height)</span><input type="number" id="aiSize" min="2" max="12" value="${AI.captionSize}"></label>
        <label class="f"><span>Lines</span><select id="aiLines">${[1, 2, 3].map(n => `<option${AI.captionLines === n ? ' selected' : ''}>${n}</option>`).join('')}</select></label>
        <label class="f"><span>Place</span><select id="aiTop"><option value="0">Bottom</option><option value="1"${AI.captionTop ? ' selected' : ''}>Top</option></select></label></div>
      <h4 style="margin:6px 0 0">Smart room</h4>
      <label class="ck"><input type="checkbox" id="aiPres"${AI.presence ? ' checked' : ''}${AI.camera ? '' : ' disabled'}>Count the people in the room with the room camera${AI.camera ? '' : ' (choose the room camera in Room settings first)'}. Only the number is used, nothing is kept; the camera and its light stay on.</label>
      <div class="g2" style="grid-template-columns:repeat(3,minmax(0,1fr))"><label class="ck" style="align-self:end"><input type="checkbox" id="aiWake"${AI.wakeOnEntry ? ' checked' : ''}>Screens on when someone walks in</label>
        <label class="f"><span>Empty for this many minutes: screens off and an unbooked meeting ended (0 = never)</span><input type="number" id="aiEmpty" min="0" max="240" value="${AI.emptyMin}"></label>
        <label class="f"><span>Free a booking when nobody turns up within (minutes, 0 = never)${AI.calendar && AI.calendar !== 'none' ? '' : ' (needs a room calendar)'}</span><input type="number" id="aiNoShow" min="0" max="60" value="${AI.checkInMin}"></label></div>
      <div id="aiUse"></div>
      <label class="ck"><input type="checkbox" id="aiVc"${AI.voiceCommands ? ' checked' : ''}>Voice commands: say the wake word, then a command (the microphone is listened to all the time; outside meetings only commands are acted on and nothing is kept)</label>
      <div class="g2"><label class="f"><span>Wake word</span><input type="text" id="aiWw" value="${esc(AI.wakeWord || 'Wall Pro')}" maxlength="30"></label>
        <div class="f"><span>Try one (type what someone would say)</span><div class="row" style="gap:6px"><input type="text" id="aiTry" placeholder="${esc(AI.wakeWord || 'Wall Pro')}, captions on" style="flex:1"><button type="button" class="btn" id="aiTryB">Try</button></div></div></div>
      <div class="muted small">Commands: ${(AI.commands || []).map(esc).join(' · ')}. Other languages and wordings are understood when a text model is running.${AI.heard?.length ? '<br>Last heard: ' + AI.heard.slice(0, 3).map(h => `“${esc(h.text)}” → ${esc(h.result)}`).join(' · ') : ''}</div>
      <label class="ck"><input type="checkbox" id="aiFrm"${AI.framing ? ' checked' : ''}${AI.camera ? '' : ' disabled'}>Auto framing: the camera picture (on the wall and in a laptop's call) closes in on the people in the room</label>
      <label class="ck"><input type="checkbox" id="aiTrk"${AI.ptzTrack ? ' checked' : ''}${AI.cameraPtz ? '' : ' disabled'}>Follow the presenter with the PTZ camera${AI.cameraPtz ? '' : ' (the room camera needs ONVIF pan/tilt or a VISCA address)'}</label>
      <h4 style="margin:6px 0 0">Hipersign ERP (action items)</h4>
      <div class="g2" style="grid-template-columns:2fr 1fr 1fr 1fr"><label class="f"><span>ERP address</span><input type="url" id="aiErpU" value="${esc(AI.erpUrl || '')}" placeholder="https://nexus365.hipersignerp.cloud"></label>
        <label class="f"><span>API key</span><input type="text" id="aiErpK" value="${esc(AI.erpKey || '')}" autocomplete="off"></label>
        <label class="f"><span>API secret${AI.erpSecretSet ? ' (set; leave empty to keep)' : ''}</span><input type="password" id="aiErpS" autocomplete="new-password"></label>
        <label class="f"><span>Create</span><select id="aiErpD"><option value="ToDo">ToDo</option><option value="Task"${AI.erpDoctype === 'Task' ? ' selected' : ''}>Task</option></select></label></div>
      <div class="row" style="align-items:center"><label class="ck" style="margin:0"><input type="checkbox" id="aiErpA"${AI.erpAuto ? ' checked' : ''}>Send each meeting's action items by themselves when its notes are written</label><span class="sp"></span><button type="button" class="btn" id="aiErpT">Test the connection</button></div>
      <h4 style="margin:6px 0 0">AI agents (MCP)</h4>
      <label class="ck"><input type="checkbox" id="aiMcp"${AI.mcp ? ' checked' : ''}>Let AI agents control the room and walls (MCP server at <code>${esc(location.origin)}/mcp</code>, signing in with the API key from System → Control systems)</label>
      <label class="ck"><input type="checkbox" id="aiMcpN"${AI.mcpNotes ? ' checked' : ''}>…and read meeting notes, ask about past meetings and write shift reports</label>
      <h4 style="margin:6px 0 0">Control room shift reports</h4>
      <div class="row" style="align-items:flex-end;flex-wrap:wrap"><label class="f" style="flex:1;margin:0;min-width:220px"><span>Shift changes (a report is written at each)</span><input type="text" id="aiShT" value="${esc(AI.shiftTimes || '')}" placeholder="06:00, 14:00, 22:00"></label>
        <label class="ck" style="margin:0 0 8px"><input type="checkbox" id="aiShE"${AI.shiftEmail ? ' checked' : ''}>Email them to the notes' addresses</label>
        <button type="button" class="btn" id="aiShN">Write a report now</button></div><div id="aiShifts"></div>
      <h4 style="margin:6px 0 0">Who spoke</h4>
      <label class="ck"><input type="checkbox" id="aiSpk"${AI.speakers ? ' checked' : ''}>Tell speakers apart by their voices (Speaker 1, Speaker 2… in the transcript and notes; name them afterwards under Meetings)${AI.speakerModel && !AI.speakerModel.available ? ' <span class="muted small">(needs AI pack 1.6.1 or later)</span>' : ''}</label>
      <label class="ck"><input type="checkbox" id="aiVoice"${AI.voices ? ' checked' : ''}>Remember voices that you name, to know those people in later meetings (off by default; voice prints identify people: tell them first. Switching this off deletes every voice kept)</label>
      ${AI.voices && AI.speakerModel?.remembered?.length ? `<div class="muted small">Voices known: ${AI.speakerModel.remembered.map(v => `${esc(v.name)} <a href="#" data-forget="${esc(v.name)}">forget</a>`).join(' · ')}</div>` : ''}
      <label class="ck"><input type="checkbox" id="aiCcName"${AI.captionNames ? ' checked' : ''}>Put the speaker's name before their captions on the wall</label>
      <h4 style="margin:6px 0 0">Meeting notes</h4>
      <label class="ck"><input type="checkbox" id="aiNotes"${AI.notes ? ' checked' : ''}>When a meeting ends, write notes from its captions: summary, decisions, action items, open questions</label>
      <label class="ck"><input type="checkbox" id="aiNoteEn"${AI.notesEnglish ? ' checked' : ''}>Write the notes in English (off: in the meeting's own language)</label>
      <label class="ck"><input type="checkbox" id="aiMail"${AI.notesEmail ? ' checked' : ''}>Email the notes${AI.mailReady ? '' : ' (set up the mail server first: System → Alerts)'}</label>
      <div class="g2"><label class="f"><span>Send them to (email addresses, separated by commas)</span><input type="text" id="aiTo" value="${esc(AI.notesTo || '')}" placeholder="team@company.com"></label>
        <label class="ck" style="align-self:end"><input type="checkbox" id="aiOrg"${AI.notesToOrganizer ? ' checked' : ''}>…and to the organiser when the room was booked</label></div>
      ${(D.walls || []).length > 1 ? `<label class="f"><span>Wall</span><select id="aiWall">${D.walls.map(w => `<option value="${esc(w.id)}"${AI.captionWall === w.id ? ' selected' : ''}>${esc(w.name)}</option>`).join('')}</select></label>` : ''}
      <div class="row"><button class="btn pri">Save</button><button type="button" class="btn" id="aiTest">Test the AI</button><button type="button" class="btn" data-act="aiprev">Show sample captions</button><span class="muted small" id="aiTestR"></span></div>
    </form>
    <div id="aiStat" style="display:grid;gap:6px">${aiStatus()}</div>
    <h4 style="margin:6px 0 0">Meetings (kept ${AI.notesDays} days)</h4>
    <div class="row" style="gap:6px"><input type="text" id="aiAsk" placeholder="Ask the room about past meetings: what did we decide about the budget?" style="flex:1" maxlength="500"><button type="button" class="btn" id="aiAskB">Ask</button></div><div id="aiAns"></div>
    <div class="scroll" id="aiMeet"><span class="muted">Loading…</span></div>
    <h4 style="margin:6px 0 0">Models</h4>
    <div class="scroll" id="aiModels">${aiModels()}</div>
    <div class="row" style="align-items:flex-end;flex-wrap:wrap"><label class="f" style="flex:1;margin:0;min-width:260px"><span>No internet? Copy models from a folder or USB stick (the file names above)</span><input type="text" id="aiDir" placeholder="E:\\WallPro-AI"></label><button class="btn" id="aiImp">Copy models</button></div>
    <div class="row" style="align-items:center;flex-wrap:wrap"><span class="muted">AI pack: ${AI.runtime.installed ? `<b>${esc(AI.runtime.version || '')}</b> installed` : '<b>not installed</b>: add the .wpa file from Hipersign'}</span><span class="sp"></span>
      <label class="btn">${AI.runtime.installed ? 'Update the AI pack…' : 'Add the AI pack…'}<input type="file" id="aiPack" accept=".wpa" hidden></label></div><div id="aiProg"></div>`;
  aiWireModels(); aiMeetings();
  $('#aiAskB').onclick = async () => { const b = $('#aiAskB'), q = $('#aiAsk').value.trim(); if (!q) return; b.disabled = true; $('#aiAns').innerHTML = '<span class="muted">Reading the meetings…</span>';
    try { const r = await api('POST', '/api/ai/ask', { question: q }); $('#aiAns').innerHTML = `<div class="note" style="white-space:pre-wrap">${esc(r.text)}${r.meetings.length ? `<div class="muted small" style="margin-top:6px">From: ${r.meetings.map(esc).join(' · ')}</div>` : ''}</div>`; }
    catch (e) { $('#aiAns').innerHTML = `<div class="note warn">${esc(e.message)}</div>`; } finally { b.disabled = false; } };
  $('#aiAsk').onkeydown = e => { if (e.key === 'Enter') { e.preventDefault(); $('#aiAskB').click(); } }; if (AI.presence) aiUse();
  api('GET', '/api/ai/mics').then(list => { const sel = $('#aiMic'); if (!sel) return; list.filter(n => n !== AI.mic).forEach(n => sel.insertAdjacentHTML('beforeend', `<option value="${esc(n)}">${esc(n)}</option>`)); }).catch(() => { });
  $$('[data-forgetface]').forEach(a => a.onclick = async ev => { ev.preventDefault(); if (!(await askBox(`Forget the face of ${a.dataset.forgetface}?`, '', 'Forget', 'Cancel', true))) return; try { await api('DELETE', '/api/ai/faces?name=' + encodeURIComponent(a.dataset.forgetface)); loadAi(true); } catch (e) { fail(e); } });
  $$('[data-forget]').forEach(a => a.onclick = async ev => { ev.preventDefault(); if (!(await askBox(`Forget the voice of ${a.dataset.forget}?`, '', 'Forget', 'Cancel', true))) return; try { await api('DELETE', '/api/ai/voices?name=' + encodeURIComponent(a.dataset.forget)); loadAi(true); } catch (e) { fail(e); } });
  $('#aiForm').onsubmit = async e => { e.preventDefault();
    if (AI.voices && !$('#aiVoice').checked && !(await askBox('Switching off "Remember voices" deletes every voice kept. Go on?', '', 'OK', 'Cancel'))) return;
    if (AI.faces && !$('#aiFace').checked && !(await askBox('Switching off face recognition deletes every face and face picture kept. Go on?', '', 'OK', 'Cancel'))) return;
    try { AI = await api('PUT', '/api/ai', { on: $('#aiOn').checked, speechModel: $('#aiSp').value, textModel: $('#aiTx').value, notesDays: +$('#aiDays').value || 30, gpu: $('#aiGpu').checked, faces: $('#aiFace').checked,
      captionsAuto: $('#aiCcAuto').checked, language: $('#aiLang').value, mic: $('#aiMic').value, captionsEnglish: $('#aiEn').checked, captionsOnWall: $('#aiOnWall').checked,
      erpUrl: $('#aiErpU').value, erpKey: $('#aiErpK').value, ...($('#aiErpS').value ? { erpSecret: $('#aiErpS').value } : {}), erpDoctype: $('#aiErpD').value, erpAuto: $('#aiErpA').checked,
      mcp: $('#aiMcp').checked, mcpNotes: $('#aiMcpN').checked, shiftTimes: $('#aiShT').value, shiftEmail: $('#aiShE').checked,
      framing: $('#aiFrm').checked, ptzTrack: $('#aiTrk').checked,
      voiceCommands: $('#aiVc').checked, wakeWord: $('#aiWw').value,
      presence: $('#aiPres').checked, wakeOnEntry: $('#aiWake').checked, emptyMin: +$('#aiEmpty').value || 0, checkInMin: +$('#aiNoShow').value || 0,
      speakers: $('#aiSpk').checked, voices: $('#aiVoice').checked, captionNames: $('#aiCcName').checked,
      notes: $('#aiNotes').checked, notesEnglish: $('#aiNoteEn').checked, notesEmail: $('#aiMail').checked, notesTo: $('#aiTo').value, notesToOrganizer: $('#aiOrg').checked,
      captionSize: +$('#aiSize').value || 5, captionLines: +$('#aiLines').value || 2, captionTop: $('#aiTop').value === '1', ...($('#aiWall') ? { captionWall: $('#aiWall').value } : {}) }); toast('AI settings saved'); loadAi(true); } catch (err) { fail(err); } };
  $('#aiErpT').onclick = async () => { try { const r = await api('POST', '/api/ai/erp/test'); toast('Connected to the ERP as ' + r.user); } catch (e) { fail(e); } };
  $('#aiShN').onclick = async () => { const b = $('#aiShN'); b.disabled = true; b.textContent = 'Writing…'; try { const r = await api('POST', '/api/ai/shift', {}); modal('Shift report', `<pre style="white-space:pre-wrap;max-height:60vh;overflow:auto;font:inherit">${esc(r.text)}</pre>`); aiShifts(); } catch (e) { fail(e); } finally { b.disabled = false; b.textContent = 'Write a report now'; } };
  aiShifts();
  $('#aiTryB').onclick = async () => { try { const h = await api('POST', '/api/ai/commands/try', { text: $('#aiTry').value }); toast(`${h.command ? h.command + ': ' : ''}${h.result}`, h.command ? '' : 'bad'); loadAi(true); } catch (e) { fail(e); } };
  $('#aiTest').onclick = async () => { const r = $('#aiTestR'); r.textContent = 'Testing… (the first answer can take a minute)';
    try { const j = await api('POST', '/api/ai/test'); r.innerHTML = `Speech: ${esc(j.speech)}<br>Text: ${esc(j.text)}`; } catch (err) { r.textContent = err.message; } };
  $('#aiImp').onclick = async () => { const b = $('#aiImp'); b.disabled = true; b.textContent = 'Copying and checking…';
    try { const j = await api('POST', '/api/ai/import', { folder: $('#aiDir').value }); toast(j.copied.length ? 'Copied: ' + j.copied.join(', ') : 'Nothing copied', j.copied.length ? '' : 'bad'); if (j.problems.length) fail(new Error(j.problems.join(' '))); }
    catch (err) { fail(err); } finally { b.disabled = false; b.textContent = 'Copy models'; loadAi(true); } };
  $('#aiPack').onchange = async e => { const f = e.target.files[0]; if (!f) return; const fd = new FormData(); fd.append('file', f);
    try { const j = await uploadWithProgress('/api/ai/pack', fd, $('#aiProg'), `Installing ${f.name}`); toast(`AI pack ${j.version} installed`); } catch (err) { fail(err); } finally { $('#aiProg').innerHTML = ''; loadAi(true); } };
}

// ---------- 1.0 idle screen (signage) ----------
const DAYS = ['Sun', 'Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat'];
const SG_KIND = { source: 'Picture or video', web: 'Web page', text: 'Text', info: 'Sharing screen' };
let SGL = null;   // playlist being edited
function sgMedia() { return D.sources.filter(x => x.type === 'image' || x.type === 'media'); }
const sgPlayable = src => /\.(mp4|webm|m4v|mov|png|jpe?g|gif|bmp)$/i.test(src.addr || '');
function sgRow(it, i, ed) {
  const med = sgMedia(), dis = ed ? '' : ' disabled';
  const what = it.kind === 'source' ? `<select data-f="src"${dis}><option value="">Choose a picture or video…</option>${med.map(m => `<option value="${esc(m.id)}"${m.id === it.src ? ' selected' : ''}${sgPlayable(m) ? '' : ' disabled'}>${esc(m.name)}${m.type === 'media' ? ' (video)' : ''}${sgPlayable(m) ? '' : ' – cannot play here'}</option>`).join('')}</select>`
    : it.kind === 'web' ? `<input type="url" data-f="url" value="${esc(it.url || '')}" placeholder="https://dashboard.company.com/today"${dis}>`
    : it.kind === 'text' ? `<div class="g2" style="gap:6px"><input type="text" data-f="title" maxlength="80" value="${esc(it.title || '')}" placeholder="Title"${dis}><input type="text" data-f="text" maxlength="240" value="${esc(it.text || '')}" placeholder="One line of text"${dis}></div>`
    : '<span class="muted small">The welcome screen with the sharing code and QR code</span>';
  const vid = it.kind === 'source' && (med.find(m => m.id === it.src) || {}).type === 'media';
  return `<tr data-i="${i}"><td class="nowrap muted">${i + 1}</td><td class="nowrap">${SG_KIND[it.kind]}</td><td style="width:100%">${what}</td>
    <td class="nowrap"><input type="number" data-f="secs" min="0" max="3600" value="${it.secs}" style="width:74px"${dis}> <span class="muted small">s${vid ? ' (0 = whole video)' : ''}</span></td>
    ${ed ? `<td class="acts"><button type="button" class="btn sm" data-sg="up"${i ? '' : ' disabled'} title="Earlier">↑</button><button type="button" class="btn sm" data-sg="down"${i < SGL.length - 1 ? '' : ' disabled'} title="Later">↓</button><button type="button" class="btn sm" data-sg="del" title="Remove">✕</button></td>` : ''}</tr>`;
}
function renderSg(S, ed) {
  const b = $('#sgBody'); if (!b || !S) return;
  SGL = (S.items || []).map(x => ({ ...x })); U.sgDirty = false;
  b.innerHTML = `<p class="muted" style="margin:0">While nobody uses the room, the room screen plays your pictures, videos, web pages and messages. It stops the moment someone shares, plugs in, connects a laptop or draws, and before booked meetings (15 minutes ahead). Upload pictures and videos on the Sources page (MP4 or WebM videos; they play without sound).</p>
    <div class="note${S.playing ? '' : ' muted'}" id="sgState">${S.playing ? '<b>Playing now</b> on the room screen' : 'Not playing: ' + esc(S.reason || '')}</div>
    <label class="ck"><input type="checkbox" id="sgOn"${S.on ? ' checked' : ''}${ed ? '' : ' disabled'}>Play the idle screen</label>
    <div class="g2" style="grid-template-columns:repeat(3,minmax(0,1fr))"><label class="f"><span>Start after this many idle minutes</span><input type="number" id="sgAfter" min="0" max="240" value="${S.afterMin}"${ed ? '' : ' disabled'}></label>
      <label class="f"><span>From</span><input type="time" id="sgFrom" value="${esc(S.from)}"${ed ? '' : ' disabled'}></label><label class="f"><span>Until</span><input type="time" id="sgTo" value="${esc(S.to)}"${ed ? '' : ' disabled'}></label></div>
    <div class="row">${DAYS.map((d, i) => `<label class="ck" style="margin-right:6px"><input type="checkbox" data-day="${i}"${S.days.includes(i) ? ' checked' : ''}${ed ? '' : ' disabled'}>${d}</label>`).join('')}</div>
    <label class="ck"><input type="checkbox" id="sgCorner"${S.corner ? ' checked' : ''}${ed ? '' : ' disabled'}>Keep a small "Share to this screen" card with the code and QR code in the corner</label>
    <div class="scroll"><table class="sgt"><thead><tr><th>#</th><th>Slide</th><th>Shows</th><th>Time</th>${ed ? '<th></th>' : ''}</tr></thead><tbody id="sgRows"></tbody></table></div>
    ${ed ? `<div class="row">${Object.entries(SG_KIND).map(([k, l]) => `<button type="button" class="btn sm" data-sgadd="${k}">+ ${l}</button>`).join('')}<span class="sp"></span>
      <a class="btn" href="/room-welcome.html?preview=1" target="_blank" rel="noopener">Preview</a><button class="btn pri" id="sgSave">Save</button></div>` : ''}
    <p class="muted small" style="margin:0">During its hours the idle screen keeps the screens on (the idle switch-off above applies outside them). Some web sites refuse to be shown inside another page; dashboards and your own pages usually work.</p>`;
  const draw = () => {
    $('#sgRows').innerHTML = SGL.map((it, i) => sgRow(it, i, ed)).join('') || `<tr><td colspan="5" class="muted">No slides yet${ed ? ': add pictures, videos, web pages or text below.' : '.'}</td></tr>`;
    $$('#sgRows [data-f]').forEach(el => el.onchange = el.oninput = () => { const it = SGL[+el.closest('tr').dataset.i]; it[el.dataset.f] = el.dataset.f === 'secs' ? +el.value : el.value; if (el.dataset.f === 'src') draw(); });
    $$('#sgRows [data-sg]').forEach(bt => bt.onclick = () => { const i = +bt.closest('tr').dataset.i, a = bt.dataset.sg;
      if (a === 'del') SGL.splice(i, 1); else { const j = a === 'up' ? i - 1 : i + 1; [SGL[i], SGL[j]] = [SGL[j], SGL[i]]; } draw(); });
  };
  draw();
  if (!ed) return;
  b.addEventListener('input', () => U.sgDirty = true); b.addEventListener('click', e => { if (e.target.closest('[data-sg],[data-sgadd]')) U.sgDirty = true; });
  $$('[data-sgadd]').forEach(bt => bt.onclick = () => { const k = bt.dataset.sgadd; SGL.push({ id: '', kind: k, secs: k === 'web' ? 30 : k === 'source' ? 10 : 10 }); draw(); });
  $('#sgSave').onclick = async () => {
    try {
      const r = await api('PUT', '/api/room/signage', { on: $('#sgOn').checked, afterMin: +$('#sgAfter').value, from: $('#sgFrom').value, to: $('#sgTo').value, corner: $('#sgCorner').checked,
        days: $$('[data-day]').filter(x => x.checked).map(x => +x.dataset.day), items: SGL });
      toast('Idle screen saved'); renderSg(r, ed);
    } catch (e) { fail(e); }
  };
}

// ---------- 0.9 bring your own meeting ----------
function byomBody(b, ed) {
  if (!b) return '';
  const d = b.devices || { cams: [], mics: [], speakers: [] }, sel = (id, list, v) => `<select id="${id}"${ed ? '' : ' disabled'}><option value="">Windows default</option>${list.map(x => `<option${x === v ? ' selected' : ''}>${esc(x)}</option>`).join('')}${v && !list.includes(v) ? `<option selected>${esc(v)} (not found)</option>` : ''}</select>`;
  const lv = b.live || {};
  return `<p class="muted" style="margin:0">A laptop in a Teams, Zoom, Meet or Webex call uses the room's camera, microphone and speakers: the meeting sound plays in the room and the room microphone cancels its echo. The laptop opens ${(D.server.lan || []).slice(0, 1).map(u => `<code class="k">https://${esc(u.replace(/^https?:\/\//, '').replace(/:\d+\/?$/, ''))}:8443/connect</code>`).join('') || '<code class="k">/connect</code>'} (or the Hipersign Room Connect app) and types the room code.</p>
    <label class="ck"><input type="checkbox" id="byOn"${b.on ? ' checked' : ''}${ed ? '' : ' disabled'}>Lend the room's camera, microphone and speakers to a laptop</label>
    <div class="g2" style="grid-template-columns:repeat(3,minmax(0,1fr))"><label class="f"><span>Camera</span>${sel('byCam', d.cams || [], b.camera)}</label><label class="f"><span>Microphone</span>${sel('byMic', d.mics || [], b.mic)}</label><label class="f"><span>Speakers</span>${sel('bySpk', d.speakers || [], b.speaker)}</label></div>
    ${!b.on ? '' : !b.roomPage ? `<div class="note warn">${esc(b.browser || 'The room media window is starting…')}</div>`
      : b.laptop ? `<div class="note"><b>${esc(b.laptop.name)}</b> is using the room's camera and microphone (${esc(b.laptop.from)})${lv.w ? ` · camera ${lv.w}×${lv.h} at ${lv.fps} fps` : ''}${lv.rtt != null ? ` · ${lv.rtt} ms` : ''} <button class="btn sm" data-act="byomoff">Disconnect</button></div>`
      : '<div class="note">Ready: no laptop connected.</div>'}
    <p class="muted" style="margin:0;font-size:12.5px">A camera that is also a source on the wall may be busy; use the room camera in one place at a time. The devices list fills in once the room media window is running.</p>
    ${ed ? '<div class="row"><button class="btn pri" id="bySave">Save</button></div>' : ''}`;
}
function wireByom(b, ed) {
  const s = $('#bySave'); if (!s) return;
  s.onclick = async () => { try { await api('PUT', '/api/room/byom', { on: $('#byOn').checked, camera: $('#byCam').value.replace(/ \(not found\)$/, ''), mic: $('#byMic').value.replace(/ \(not found\)$/, ''), speaker: $('#bySpk').value.replace(/ \(not found\)$/, '') }); toast('Saved'); render(); } catch (e) { fail(e); } };
}

// ---------- 0.9 room booking ----------
const CAL_SRC = { none: 'Off', local: 'Wall Pro calendar (book from the panels and here)', ms365: 'Microsoft 365 / Exchange Online room mailbox', google: 'Google Workspace room calendar', ics: 'Published calendar link (ICS, read-only)' };
const hmL = s => new Date(s).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' });
function calStatus(B) {
  if (!B) return '<p class="muted" style="margin:0">Room booking is off.</p>';
  const list = (B.today || []);
  return `${B.error ? `<div class="note warn">${esc(B.error)}</div>` : `<div class="note">${B.now ? `In use until ${hmL(B.now.end)}: <b>${esc(B.now.title)}</b>` : B.next ? `Free until ${hmL(B.next.start)}` : 'Free for the rest of the day'}${B.checkInNeeded ? ' · waiting for check-in' : ''}</div>`}
    ${list.length ? `<table><tbody>${list.map(m => `<tr><td class="nowrap muted">${hmL(m.start)}–${hmL(m.end)}</td><td><b>${esc(m.title)}</b>${m.organizer ? ` <span class="muted">${esc(m.organizer)}</span>` : ''}</td></tr>`).join('')}</tbody></table>` : '<p class="muted" style="margin:0">No meetings today.</p>'}
    <div class="row">${B.now && B.writable ? '<button class="btn sm" data-act="calext">Extend 15 min</button><button class="btn sm" data-act="calend">End now</button>' : !B.now && B.canBook ? '<button class="btn sm" data-act="calbook">Book 30 min now</button>' : ''}</div>`;
}
async function renderCal(B) {
  const body = $('#calBody'); if (!body) return;
  if (!can(3)) { body.innerHTML = calStatus(B); return; }
  let c; try { c = await api('GET', '/api/room/calendar'); } catch (e) { body.innerHTML = `<span class="muted">${esc(e.message)}</span>`; return; }
  const sec = (id, html, on) => `<div data-cs="${id}"${on ? '' : ' hidden'} style="display:grid;gap:10px">${html}</div>`;
  body.innerHTML = `<div class="two" style="gap:18px;align-items:start"><form id="calf" style="display:grid;gap:10px">
    <label class="f"><span>Calendar</span><select id="cS">${Object.entries(CAL_SRC).map(([k, l]) => `<option value="${k}"${c.source === k ? ' selected' : ''}>${l}</option>`).join('')}</select></label>
    ${sec('ms365', `<div class="g2"><label class="f"><span>Tenant (domain or ID)</span><input type="text" id="cT" value="${esc(c.msTenant)}" placeholder="contoso.onmicrosoft.com"></label><label class="f"><span>Application (client) ID</span><input type="text" id="cC" value="${esc(c.msClient)}"></label></div>
      <div class="g2"><label class="f"><span>Client secret${c.msSecretSet ? ' (saved; type to replace)' : ''}</span><input type="password" id="cK" autocomplete="new-password"></label><label class="f"><span>Room mailbox</span><input type="email" id="cM" value="${esc(c.mailbox)}" placeholder="boardroom@contoso.com"></label></div>
      <p class="muted small" style="margin:0">In Microsoft Entra: App registrations → New registration → API permissions → Microsoft Graph → <b>Application</b> permission <b>Calendars.ReadWrite</b> → Grant admin consent → Certificates &amp; secrets → New client secret. To limit the app to room mailboxes, add an application access policy in Exchange Online.</p>`, c.source === 'ms365')}
    ${sec('google', `<label class="f"><span>Service account key (JSON)${c.googleKeySet ? ' (saved; paste to replace)' : ''}</span><textarea id="cG" rows="3" spellcheck="false" style="font-family:ui-monospace,monospace;font-size:12px" placeholder='{"type": "service_account", ...}'></textarea></label>
      <div class="g2"><label class="f"><span>Room calendar ID</span><input type="text" id="cGi" value="${esc(c.googleId)}" placeholder="c_188...@resource.calendar.google.com"></label><label class="f"><span>Act as user (optional, domain-wide delegation)</span><input type="email" id="cGu" value="${esc(c.googleUser)}"></label></div>
      <p class="muted small" style="margin:0">In Google Cloud: create a service account and a JSON key, enable the Calendar API, then share the room's calendar with the service account's email with "Make changes to events". The room calendar ID is in Google Calendar → room calendar → Settings → Integrate calendar.</p>`, c.source === 'google')}
    ${sec('ics', `<label class="f"><span>Published calendar address${c.icsSet ? ' (saved; paste to replace)' : ''}</span><input type="url" id="cI" placeholder="https://outlook.office365.com/owa/calendar/…/calendar.ics"></label>
      <p class="muted small" style="margin:0">Outlook: room calendar → Share → Publish → ICS link. Google: Settings → Secret address in iCal format. The panels show the meetings; booking and check-in need Microsoft 365, Google or the Wall Pro calendar.</p>`, c.source === 'ics')}
    ${sec('opts', `<label class="ck"><input type="checkbox" id="cTi"${c.showTitles ? ' checked' : ''}>Show meeting titles (private meetings always show only the organiser)</label>
      <label class="ck"><input type="checkbox" id="cB"${c.allowBook ? ' checked' : ''}>People can book the room from the panels</label>
      <label class="ck"><input type="checkbox" id="cAs"${c.autoStart ? ' checked' : ''}>Get the room ready 2 minutes before each meeting (screens on, welcome screen)</label>
      <label class="ck"><input type="checkbox" id="cAe"${c.autoEnd ? ' checked' : ''}>Reset the room when the last meeting ends (stop sharing, new code, screens off)</label>
      <label class="f"><span>Give the room back if nobody checks in (on a panel, or by sharing) within</span><select id="cCi">${[0, 5, 10, 15, 20, 30].map(n => `<option value="${n}"${c.checkInMin === n ? ' selected' : ''}>${n ? n + ' minutes' : 'Never (no check-in)'}</option>`).join('')}</select></label>`, c.source !== 'none')}
    <div class="row"><button class="btn pri">Save</button>${c.source !== 'none' ? '<button type="button" class="btn" id="cTest">Check the calendar</button>' : ''}</div></form>
    <div id="calSt" style="display:grid;gap:10px">${calStatus(B)}</div></div>`;
  $('#cS').onchange = () => { const v = $('#cS').value; $$('[data-cs]').forEach(e => e.hidden = !(e.dataset.cs === v || (e.dataset.cs === 'opts' && v !== 'none'))); };
  $('#calf').onsubmit = async e => {
    e.preventDefault();
    const b = { source: $('#cS').value, showTitles: $('#cTi').checked, allowBook: $('#cB').checked, autoStart: $('#cAs').checked, autoEnd: $('#cAe').checked, checkInMin: +$('#cCi').value,
      msTenant: $('#cT').value.trim(), msClient: $('#cC').value.trim(), msSecret: $('#cK').value, mailbox: $('#cM').value.trim(),
      googleKey: $('#cG').value.trim(), googleId: $('#cGi').value.trim(), googleUser: $('#cGu').value.trim(), ics: $('#cI').value.trim() };
    try { const r = await api('PUT', '/api/room/calendar', b); toast(r.status?.error ? 'Saved, but: ' + r.status.error : 'Room booking saved'); renderCal(r.status); } catch (err) { fail(err); }
  };
  const t = $('#cTest'); if (t) t.onclick = async () => { t.disabled = true; try { const r = await api('POST', '/api/room/calendar/test'); toast(r.ok ? `Calendar OK: ${r.count} meeting${r.count === 1 ? '' : 's'} today and tomorrow` : r.error); $('#calSt').innerHTML = calStatus(r.status); } catch (e) { fail(e); } t.disabled = false; };
}

// ---------- 0.9 touch panels and room controls ----------
const RB_GROUPS = ['Lights', 'Blinds', 'Display', 'Climate', 'Other'];
const RB_KINDS = { tcp: 'Network (TCP)', udp: 'Network (UDP)', serial: 'Serial port (RS232)', http: 'Web address (HTTP)', wol: 'Wake-on-LAN', command: 'Wall Pro command' };
const rbStep = a => a.kind === 'command' ? `Command <code class="k">${esc(a.data)}</code>` : a.kind === 'wol' ? `Wake ${esc(a.target)}` : a.kind === 'http' ? `${esc(a.method)} ${esc(a.target)}` : `${RB_KINDS[a.kind]} ${esc(a.target)}${a.kind === 'serial' ? ' @' + a.baud : ''}: <code class="k">${esc(a.data)}</code>`;
function roomButtonsTable(bs) {
  if (!bs.length) return '<p class="muted" style="margin:0">No buttons yet.</p>';
  return `<div class="scroll"><table class="stack"><thead><tr><th>Group</th><th>Button</th><th>Does</th><th></th></tr></thead><tbody>${bs.map((b, i) => `<tr><td>${esc(b.group)}</td><td><b>${esc(b.label)}</b></td><td class="small">${(b.actions || []).map(a => (a.delayMs ? `<span class="muted">wait ${a.delayMs / 1000}s, </span>` : '') + rbStep(a)).join('<br>')}</td><td class="nowrap"><button class="btn sm" data-act="rbpress" data-id="${esc(b.id)}">Press</button><button class="btn sm" data-act="rbedit" data-id="${i}">Edit</button><button class="btn sm" data-act="rbdel" data-id="${i}">Delete</button></td></tr>`).join('')}</tbody></table></div>`;
}
async function loadPanels() {
  const t = $('#panelsT'); if (!t) return;
  try {
    // 10 Dec 2026: door panels of other bookable rooms are managed under Book Pro, not here.
    const ps = (await api('GET', '/api/panels')).filter(p => !p.space);
    const ago = d => { if (!d) return 'never'; const m = Math.round((Date.now() - new Date(d)) / 60000); return m < 6 ? 'online' : m < 60 ? m + ' min ago' : m < 1440 ? Math.round(m / 60) + ' h ago' : new Date(d).toLocaleDateString(); };
    t.innerHTML = ps.length ? `<table><thead><tr><th>Panel</th><th>Address</th><th>Last seen</th><th></th></tr></thead><tbody>${ps.map(p => `<tr><td><b>${esc(p.name)}</b><br><span class="muted small">${p.mode === 'door' ? 'Door panel' : 'Room control'}</span></td><td class="muted">${esc(p.ip || '')}</td><td>${ago(p.lastSeen) === 'online' ? '<span class="pill ok">Online</span>' : esc(ago(p.lastSeen))}</td><td class="nowrap"><button class="btn sm" data-act="panelren" data-id="${esc(p.id)}" data-name="${esc(p.name)}" data-mode="${esc(p.mode)}">Edit</button><button class="btn sm" data-act="paneldel" data-id="${esc(p.id)}" data-name="${esc(p.name)}">Remove</button></td></tr>`).join('')}</tbody></table>`
      : '<p class="muted" style="margin:0">No panels paired yet.</p>';
  } catch (e) { t.innerHTML = `<span class="muted">${esc(e.message)}</span>`; }
}
function rbStepRow(a, i) {
  return `<div class="rbstep" data-i="${i}"><div class="g2"><label class="f"><span>Step ${i + 1}</span><select data-f="kind">${Object.entries(RB_KINDS).map(([k, l]) => `<option value="${k}"${a.kind === k ? ' selected' : ''}>${l}</option>`).join('')}</select></label>
    <label class="f" data-show="tcp udp serial http wol"><span data-lbl>Address</span><input type="text" data-f="target" value="${esc(a.target || '')}"></label></div>
    <div class="g2"><label class="f" data-show="http"><span>Method</span><select data-f="method">${['GET', 'POST', 'PUT'].map(m => `<option${a.method === m ? ' selected' : ''}>${m}</option>`).join('')}</select></label>
    <label class="f" data-show="serial"><span>Speed (baud)</span><input type="number" data-f="baud" value="${a.baud || 9600}" min="300" max="921600"></label></div>
    <label class="f" data-show="tcp udp serial http command"><span data-dlbl>Send</span><input type="text" data-f="data" value="${esc(a.data || '')}" spellcheck="false" style="font-family:ui-monospace,monospace"></label>
    <div class="row"><label class="f" style="margin:0;width:170px"><span>Wait before (seconds)</span><input type="number" data-f="delay" value="${(a.delayMs || 0) / 1000}" min="0" max="10" step="0.5"></label><span class="sp"></span><span class="muted small" data-res></span><button type="button" class="btn sm" data-test>Test</button><button type="button" class="btn sm" data-rm>Remove step</button></div></div>`;
}
function rbModal(idx) {
  const bs = U.roomButtons.slice(), b = idx == null ? { group: 'Lights', label: '', actions: [{ kind: 'tcp', target: '', data: '', method: 'GET', baud: 9600, delayMs: 0 }] } : JSON.parse(JSON.stringify(bs[idx]));
  modal(idx == null ? 'Add room control button' : 'Edit ' + b.label, `<div class="g2"><label class="f"><span>Group on the panel</span><select id="rbG">${RB_GROUPS.map(g => `<option${b.group === g ? ' selected' : ''}>${g}</option>`).join('')}</select></label>
    <label class="f"><span>Label on the button</span><input type="text" id="rbL" value="${esc(b.label)}" maxlength="40" placeholder="All lights on"></label></div>
    <div id="rbSteps"></div><div class="row"><button type="button" class="btn sm" id="rbAddS">Add a step</button></div>
    <p class="muted" style="margin:0;font-size:12.5px">Write control characters as \\r (carriage return), \\n (line feed) or \\xHH (any byte), as in the equipment's manual. For a web address with a password write http://user:password@host/…</p>`, async () => {
      const nb = { id: b.id, group: $('#rbG').value, label: $('#rbL').value.trim(), actions: readSteps() };
      if (idx == null) bs.push(nb); else bs[idx] = nb;
      await saveButtons(bs);
    });
  const box = $('#rbSteps');
  const draw = acts => {
    box.innerHTML = acts.map(rbStepRow).join('');
    box.querySelectorAll('.rbstep').forEach(st => {
      const kind = st.querySelector('[data-f=kind]'), upd = () => {
        st.querySelectorAll('[data-show]').forEach(e => e.hidden = !e.dataset.show.split(' ').includes(kind.value));
        st.querySelector('[data-lbl]').textContent = { tcp: 'Address (host:port)', udp: 'Address (host:port)', serial: 'Port (COM3)', http: 'Web address', wol: 'MAC address' }[kind.value] || 'Address';
        st.querySelector('[data-dlbl]').textContent = kind.value === 'command' ? 'Command (as on Telnet, e.g. SCREENS ON)' : kind.value === 'http' ? 'Body (for POST or PUT)' : 'Send';
      };
      kind.onchange = upd; upd();
      st.querySelector('[data-rm]').onclick = () => { const a = readSteps(); a.splice(+st.dataset.i, 1); draw(a.length ? a : [{ kind: 'tcp', target: '', data: '' }]); };
      st.querySelector('[data-test]').onclick = async () => {
        const res = st.querySelector('[data-res]'); res.textContent = 'Sending…';
        try { const r = await api('POST', '/api/room/buttons/test', { ...readSteps()[+st.dataset.i], delayMs: 0 }); res.textContent = r.result; } catch (e) { res.textContent = e.message; }
      };
    });
  };
  const readSteps = () => [...box.querySelectorAll('.rbstep')].map(st => { const v = n => st.querySelector(`[data-f=${n}]`).value; return { kind: v('kind'), target: v('target').trim(), data: v('data'), method: v('method'), baud: +v('baud') || 9600, delayMs: Math.round((+v('delay') || 0) * 1000) }; });
  draw(b.actions);
  $('#rbAddS').onclick = () => draw([...readSteps(), { kind: readSteps().slice(-1)[0]?.kind || 'tcp', target: readSteps().slice(-1)[0]?.target || '', data: '', method: 'GET', baud: 9600, delayMs: 0 }]);
}
async function saveButtons(bs) {
  const r = await api('PUT', '/api/room/buttons', { buttons: bs });
  U.roomButtons = r.buttons || []; const t = $('#rbT'); if (t) t.innerHTML = roomButtonsTable(U.roomButtons); toast('Room controls saved');
}

// ---------- audio ----------
// 1.2 sound meter: -60 dB (empty) to 0 dB (full), green, amber above -12 dB, red above -3 dB.
function meter(peak) {
  const p = peak == null || peak <= -60 ? 0 : Math.min(100, (peak + 60) / 60 * 100);
  return `<span class="meter" title="${peak == null ? 'No sound' : peak + ' dB'}"><i style="width:${p}%;background:${peak > -3 ? 'var(--bad)' : peak > -12 ? 'var(--warn)' : 'var(--good)'}"></i></span>`;
}
function updateMeters() { const st = D.engine.status || {}; $$('[data-meter]').forEach(td => { if (!td.innerHTML) return; td.innerHTML = meter((st.sources || []).find(x => x.id === td.dataset.meter)?.peak); }); }
function renderAudio(v) {
  const s = D.settings, ow = lay(D.onWall), outs = D.engine.audioOut || [], st = D.engine.status || {};
  const srcAudio = id => (st.sources || []).find(x => x.id === id);
  const rows = (ow?.wins || []).slice().sort((a, b) => a.z - b.z).map(w => {
    const so = src(w.src), live = srcAudio(w.src);
    const can0 = so && !['pattern', 'image', 'vnc', 'rdp', 'desktop', 'document', 'clock', 'ticker'].includes(so.type) && !(so.type === 'stream' && /^rtsps?:/i.test(so.addr)) && !(so.type === 'hdmi' && !so.audioDevice);
    const why = !so ? '' : so.type === 'hdmi' && !so.audioDevice ? 'Choose its sound input below' : ['vnc', 'rdp'].includes(so.type) ? 'Remote screens carry no sound' : so.type === 'stream' && /^rtsps?:/i.test(so.addr) ? 'RTSP cameras play without sound' : ['pattern', 'image'].includes(so.type) ? 'No sound' : '';
    return `<tr><td><span class="tile" style="background:${so ? TCOL[so.type] : '#555'}">${so ? TSHORT[so.type] : ''}</span></td><td><b>${esc(winName(w))}</b></td><td>${can0 ? `<label class="sw"><input type="checkbox" data-aud="${esc(w.id)}"${w.aud ? ' checked' : ''}${can(1) ? '' : ' disabled'} aria-label="Sound from ${esc(winName(w))}">${w.aud ? 'Playing' : 'Off'}</label>` : `<span class="muted">${why}</span>`}</td><td class="muted">${live && w.aud ? (live.state === 'playing' ? 'Live' : esc(live.state)) : ''}</td>
      <td data-meter="${esc(w.src)}">${can0 ? meter(live?.peak) : ''}</td>
      </tr>${can0 && w.aud ? `<tr class="sndrow"><td></td><td colspan="4"><div class="sndgrid">
        <label class="f"><span>Level <b>${w.vol ?? 100}%</b></span><input type="range" min="0" max="150" step="5" value="${w.vol ?? 100}" data-sv="${esc(w.id)}" data-k="vol"${can(1) ? '' : ' disabled'}></label>
        <label class="f"><span>Speakers</span><select data-sv="${esc(w.id)}" data-k="audioOut"${can(1) ? '' : ' disabled'}><option value="">The wall output</option>${outs.map(o => `<option value="${esc(o.id)}"${o.id === w.audioOut ? ' selected' : ''}>${esc(o.name)}</option>`).join('')}</select></label>
        <label class="f"><span>Delay, ms</span><input type="number" min="0" max="5000" step="10" value="${w.audioDelay || 0}" data-sv="${esc(w.id)}" data-k="audioDelay" title="Lip sync with slow screens"${can(1) ? '' : ' disabled'}></label>
        <label class="f"><span>Priority</span><select data-sv="${esc(w.id)}" data-k="audioPrio" title="0 = always plays; 1–9 = only the highest one that has a picture plays (the next takes over when it loses its signal)"${can(1) ? '' : ' disabled'}>${[0, 1, 2, 3, 4, 5, 6, 7, 8, 9].map(n => `<option value="${n}"${(w.audioPrio || 0) === n ? ' selected' : ''}>${n === 0 ? 'Always plays' : n}</option>`).join('')}</select></label>
      </div></td></tr>` : ''}`;
  }).join('');
  const hd = D.sources.filter(x => x.type === 'hdmi'), ins = D.engine.audioIn || [];
  v.innerHTML = `<div class="pghead"><div><h1>Audio</h1><p>${s.masterMute ? 'The wall is muted' : `Wall volume ${s.masterVolume}%`} · output ${esc((outs.find(o => o.id === s.audioOut) || {}).name || 'Windows default')}</p></div></div>
  <div class="two"><div class="panel card"><h3>Wall output</h3>
    <label class="f"><span>Volume <b id="volv">${s.masterVolume}%</b></span><input type="range" id="vol" min="0" max="100" value="${s.masterVolume}"${can(1) ? '' : ' disabled'} style="width:100%;accent-color:var(--acc)"></label>
    <div class="row"><button class="btn${s.masterMute ? ' dan' : ''}" id="mute"${can(1) ? '' : ' disabled'}>${s.masterMute ? 'Unmute the wall' : 'Mute the wall'}</button></div>
    <label class="f"><span>Plays through</span><select id="aout"${can(1) ? '' : ' disabled'}><option value="">Windows default output</option>${outs.map(o => `<option value="${esc(o.id)}"${o.id === s.audioOut ? ' selected' : ''}>${esc(o.name)}</option>`).join('')}</select></label><span class="muted" style="font-size:12.5px">Web pages and wireless shares (phones, laptops) always play through the Windows default output; their level follows the wall volume and each window's level.</span>
    ${D.engine.connected ? '' : '<div class="off-note">The wall engine is not connected, so audio devices are unknown.</div>'}</div>
  <div class="panel card"><h3>Sound from windows on the wall</h3><p class="muted" style="margin:0">${esc(ow?.name || '')}: turn on the windows whose sound should play. Several at once are mixed; give windows a priority to have only the highest one with a picture play, the next taking over if it loses its signal.</p>
    <div class="scroll"><table><tbody>${rows || '<tr><td class="muted">No windows on the wall.</td></tr>'}</tbody></table></div></div></div>
  ${can(2) ? `<div class="sec"><h2>Sound for HDMI inputs</h2><p class="muted" style="margin:-4px 0 10px">Each Magewell input also appears in Windows as an audio input. Match them here once.</p>
  <div class="panel scroll"><table class="stack"><thead><tr><th>Input</th><th>Video device</th><th>Sound from</th></tr></thead><tbody>${hd.map(x => `<tr><td><b>${esc(x.name)}</b></td><td class="addr">${esc(x.addr)}</td><td><select data-ad="${esc(x.id)}" aria-label="Sound for ${esc(x.name)}"><option value="">No sound</option>${/^decklink:/.test(x.addr) ? `<option value="embedded"${x.audioDevice === 'embedded' ? ' selected' : ''}>Sound in the SDI/HDMI signal</option>` : ''}${ins.map(d => `<option value="${esc(d.id)}"${d.id === x.audioDevice ? ' selected' : ''}>${esc(d.name)}</option>`).join('')}</select></td></tr>`).join('') || '<tr><td colspan="3" class="muted">No HDMI inputs detected.</td></tr>'}</tbody></table></div></div>` : ''}`;
  const vol = $('#vol'); let t;
  if (vol) { vol.oninput = () => { $('#volv').textContent = vol.value + '%'; clearTimeout(t); t = setTimeout(() => api('PUT', '/api/audio', { volume: +vol.value }).catch(fail), 150); }; }
  const m = $('#mute'); if (m) m.onclick = () => api('PUT', '/api/audio', { mute: !s.masterMute }).catch(fail);
  const ao = $('#aout'); if (ao) ao.onchange = () => api('PUT', '/api/audio', { out: ao.value }).catch(fail);
  $$('[data-aud]').forEach(i => i.onchange = () => {
    const l = lay(D.onWall), w = l.wins.find(x => x.id === i.dataset.aud); w.aud = i.checked;
    api('PUT', '/api/layouts/' + l.id, { name: l.name, desc: l.desc, wins: l.wins }, { 'X-Change': encodeURIComponent(`Sound ${i.checked ? 'on' : 'off'} for ${winName(w)}`) }).catch(fail);
  });
  // 1.2 sound settings per window.
  $$('[data-sv]').forEach(el => el.onchange = () => {
    const l = lay(D.onWall), w = l.wins.find(x => x.id === el.dataset.sv); if (!w) return;
    const k = el.dataset.k; w[k] = k === 'audioOut' ? (el.value || null) : +el.value;
    api('PUT', '/api/layouts/' + l.id, { name: l.name, desc: l.desc, wins: l.wins }, { 'X-Change': encodeURIComponent(`Sound ${({ vol: 'level', audioOut: 'speakers', audioDelay: 'delay', audioPrio: 'priority' })[k]} of ${winName(w)}`) }).catch(fail);
  });
  $$('[data-ad]').forEach(sel => sel.onchange = () => { const x = src(sel.dataset.ad); api('PUT', '/api/sources/' + x.id, srcBody(x, { audioDevice: sel.value })).then(() => toast('Saved')).catch(fail); });
}

// ---------- users ----------
// Rights: "All" or a ticked list of sources / layouts (null = all).
const accessText = (sources, layouts, role) => role === 'Administrator' ? 'Everything' : sources == null && layouts == null ? 'All sources and layouts'
  : `${sources == null ? 'All sources' : sources.length + ' source' + (sources.length === 1 ? '' : 's')}, ${layouts == null ? 'all layouts' : layouts.length + ' layout' + (layouts.length === 1 ? '' : 's')}`;
function rightsPicker(id, label, items, sel) {
  return `<div class="f rights"><span>${label}</span><div class="row"><label class="ck"><input type="radio" name="${id}m" value="all"${sel == null ? ' checked' : ''}>All, including new ones</label><label class="ck"><input type="radio" name="${id}m" value="some"${sel != null ? ' checked' : ''}>Only these</label></div>
    <div class="glist" id="${id}"${sel == null ? ' hidden' : ''}>${items.map(x => `<label class="ck"><input type="checkbox" data-r="${esc(x.id)}"${sel && sel.includes(x.id) ? ' checked' : ''}>${x.type ? `<span class="tile sm" style="background:${TCOL[x.type]}">${TSHORT[x.type]}</span>` : ''}${esc(x.name)}</label>`).join('') || '<span class="muted">None yet</span>'}</div></div>`;
}
const wirePicker = id => $$(`[name=${id}m]`).forEach(r => r.onchange = () => $('#' + id).hidden = $(`[name=${id}m]:checked`).value === 'all');
const pickerVal = id => $(`[name=${id}m]:checked`).value === 'all' ? null : $$(`#${id} [data-r]`).filter(c => c.checked).map(c => c.dataset.r);
const rightsBlock = (p, s, l, wl) => `<div class="rightsbox" id="${p}Rb"><h3 style="margin:0">What they may use</h3><p class="muted" style="margin:0;font-size:12.5px">Operators and editors see and control only these. A layout can still show other sources; they cannot add or control those.</p>${(D.walls || []).length > 1 ? rightsPicker(p + 'W', 'Walls', D.walls, wl) : ''}${rightsPicker(p + 'S', 'Sources', D.sources, s)}${rightsPicker(p + 'L', 'Layouts', (D.allLayouts || D.layouts).map(x => ({ id: x.id, name: (D.walls || []).length > 1 ? `${wallOfLay(x)?.name || ''}: ${x.name}` : x.name })), l)}</div>`;
const wallsVal = p => $('#' + p + 'W') ? pickerVal(p + 'W') : null;
function renderUsers(v) {
  const sec = D.security || {}, me = D.me;
  v.innerHTML = `<div class="pghead"><div><h1>Users and access</h1><p>${D.users.filter(u => u.on).length} active accounts · roles decide what each person can change, rights decide which sources and layouts</p></div><div class="row">${me.kind === 'local' ? '<button class="btn" data-act="pw">Change my password</button>' : ''}${me.kind === 'sso' ? '' : `<button class="btn" data-act="twostep">${me.totpOn ? 'Switch off my two-step sign-in' : 'Set up my two-step sign-in'}</button>`}<button class="btn pri" data-act="adduser">Add user</button></div></div>
  <div class="panel scroll"><table class="stack"><thead><tr><th>Name</th><th>Sign-in</th><th>Role</th><th>Access</th><th>Group</th><th>Last sign-in</th><th>Status</th><th></th></tr></thead><tbody>${D.users.map(u => `<tr><td><b>${esc(u.name)}</b>${u.kind === 'directory' ? ' <span class="pill">Directory</span>' : u.kind === 'sso' ? ' <span class="pill">Single sign-on</span>' : ''}${u.totpOn ? ' <span class="pill" title="Signs in with a code from a phone app">2-step</span>' : ''}</td><td>${esc(u.username)}</td><td>${esc(u.role)}</td><td>${esc(accessText(u.sources, u.layouts, u.role))}</td><td>${esc(u.group)}</td><td>${u.last ? esc(fmtTime(u.last)) : 'Never'}</td><td><span class="pill ${u.on ? '' : 'off'}">${u.on ? 'Active' : 'Disabled'}</span></td><td class="acts"><button class="btn sm" data-act="edituser" data-id="${esc(u.id)}">Edit</button>${u.totpOn ? `<button class="btn sm" data-act="reset2fa" data-id="${esc(u.id)}">Reset 2-step</button>` : ''}${u.id !== me.id ? `<button class="btn sm" data-act="deluser" data-id="${esc(u.id)}" aria-label="Delete ${esc(u.name)}">Delete</button>` : ''}</td></tr>`).join('')}</tbody></table></div>
  <div class="secgrid">
  ${can(3) ? `<div class="panel card" id="roleMenus">${roleMenusHTML()}</div>` : ''}
  <form class="panel card" id="secf"><h3>Sign-in</h3>
    <label class="ck"><input type="checkbox" id="s2f"${sec.require2fa ? ' checked' : ''}>Everyone must use two-step sign-in (a code from a phone app after the password)</label>
    <label class="ck"><input type="checkbox" id="sDo"${sec.dirOn ? ' checked' : ''}>Sign in with Active Directory (or another LDAP directory)</label>
    <div id="sDir"${sec.dirOn ? '' : ' hidden'}>
    <div class="g2"><label class="f"><span>Directory server</span><input type="text" id="sDs" value="${esc(sec.dirServer || '')}" placeholder="dc1.corp.local"></label><label class="f"><span>Port</span><input type="number" id="sDp" value="${sec.dirPort || 389}" min="1" max="65535"></label>
    <label class="f"><span>Domain</span><input type="text" id="sDd" value="${esc(sec.dirDomain || '')}" placeholder="corp.local or CORP"></label><label class="f"><span>Search base (optional)</span><input type="text" id="sDb" value="${esc(sec.dirBaseDn || '')}" placeholder="DC=corp,DC=local"></label>
    <label class="f"><span>Service account (only for directories that are not Active Directory)</span><input type="text" id="sDu" value="${esc(sec.dirBindUser || '')}" autocomplete="off" placeholder="cn=reader,dc=example,dc=com"></label><label class="f"><span>Service account password</span><input type="password" id="sDw" autocomplete="new-password" placeholder="${sec.dirHasSecret ? 'Saved; type to change' : ''}"></label></div>
    <label class="ck"><input type="checkbox" id="sDl"${sec.dirSsl ? ' checked' : ''}>Secure connection (LDAPS, usually port 636)</label>
    <p class="muted" style="margin:0;font-size:12.5px">People sign in with their usual Windows name and password. Who gets in, with which role and rights, is set by the directory groups below. Local accounts above keep working.</p></div>
    <div class="row"><button class="btn pri">Save</button>${sec.dirOn ? '<button type="button" class="btn" data-act="dirtest">Try a sign-in</button>' : ''}</div></form>
  <form class="panel card" id="secx"><h3>Security</h3>
    <label class="ck"><input type="checkbox" id="xHt"${sec.httpsOnly ? ' checked' : ''}${sec.httpsPort ? '' : ' disabled'}>Other computers must use the console over HTTPS (port ${sec.httpsPort || 8443})</label>
    <div class="g2"><label class="f"><span>Sign out when idle for, minutes (0 = never)</span><input type="number" id="xId" min="0" max="1440" value="${sec.idleMinutes ?? 0}"></label><label class="f"><span>Sign out after hours without use</span><input type="number" id="xSh" min="1" max="168" value="${sec.sessionHours ?? 12}"></label></div>
    <h4 style="margin:4px 0 0">Passwords (accounts made here)</h4>
    <div class="g2"><label class="f"><span>Minimum length</span><input type="number" id="xPl" min="8" max="64" value="${sec.pwMinLen ?? 8}"></label><label class="f"><span>Must be changed after, days (0 = never)</span><input type="number" id="xPd" min="0" max="3650" value="${sec.pwMaxDays ?? 0}"></label></div>
    <label class="ck"><input type="checkbox" id="xPm"${sec.pwMix ? ' checked' : ''}>Capital and small letters and a number</label><label class="ck"><input type="checkbox" id="xPs"${sec.pwSymbol ? ' checked' : ''}>At least one symbol</label>
    <h4 style="margin:4px 0 0">Wrong passwords</h4>
    <div class="g2"><label class="f"><span>Lock the sign-in name after</span><input type="number" id="xLf" min="3" max="20" value="${sec.lockFails ?? 5}"></label><label class="f"><span>Locked for, minutes</span><input type="number" id="xLm" min="1" max="1440" value="${sec.lockMinutes ?? 5}"></label></div>
    ${(sec.locked || []).length ? `<div class="glist">${sec.locked.map(l => `<div class="row"><span>🔒 <b>${esc(l.name)}</b> <span class="muted small">until ${esc(new Date(l.until).toLocaleTimeString())}</span></span><span class="sp"></span><button type="button" class="btn sm" data-act="unlockname" data-id="${esc(l.name)}">Unlock</button></div>`).join('')}</div>` : '<p class="muted small" style="margin:0">No sign-in names are locked now.</p>'}
    <h4 style="margin:4px 0 0">HTTPS certificate</h4>
    <p class="muted small" style="margin:0">${sec.cert?.own ? 'Your own certificate' : 'Built-in certificate (browsers warn once)'}: <b>${esc(sec.cert?.subject || '–')}</b>${sec.cert?.issuer && sec.cert.issuer !== sec.cert.subject ? ' from ' + esc(sec.cert.issuer) : ''}, valid until ${esc(sec.cert?.expires || '–')}${(sec.cert?.names || []).length ? '<br>Names: ' + sec.cert.names.map(esc).join(', ') : ''}</p>
    <div class="row"><button class="btn pri">Save</button><button type="button" class="btn" data-act="certup">Install own certificate…</button>${sec.cert?.own ? '<button type="button" class="btn" data-act="certdel">Use the built-in one</button>' : ''}</div></form>
  ${ssoCard(sec.sso || {})}
  <div class="panel card"${sec.dirOn || sec.sso?.on ? '' : ' hidden'}><h3>Directory and sign-on groups</h3><p class="muted" style="margin:0">Members of these directory or single sign-on groups may sign in (for Microsoft Entra, the group's Object ID or name as the provider sends it). Someone in several groups gets the highest role and everything the groups allow.</p>
    <table class="stack"><thead><tr><th>Group</th><th>In the directory</th><th>Role</th><th>Access</th><th></th></tr></thead><tbody>${(D.groups || []).map(g => `<tr><td><b>${esc(g.name)}</b></td><td>${esc(g.directory)}</td><td>${esc(g.role)}</td><td>${esc(accessText(g.sources, g.layouts, g.role))}</td><td class="acts"><button class="btn sm" data-act="editgroup" data-id="${esc(g.id)}">Edit</button><button class="btn sm" data-act="delgroup" data-id="${esc(g.id)}">Delete</button></td></tr>`).join('') || '<tr><td colspan="5" class="muted">No groups yet, so nobody can sign in with the directory.</td></tr>'}</tbody></table>
    <div class="row"><button class="btn" data-act="addgroup">Add directory group</button></div></div></div>
  <div class="sec"><h2>Roles</h2><div class="cards">${[['Administrator', 'Everything, including users, system settings, the API key and backups.'], ['Editor', 'Creates sources, layouts and schedules; sets up displays. No user or system settings.'], ['Operator', 'Recalls layouts, moves and swaps windows on the wall. Cannot add sources or save new layouts.'], ['API client', 'Control systems such as Crestron or AMX. Signs in with the API key on the System page.']].map(([r, d]) => `<div class="panel card"><h3>${r}</h3><p class="muted" style="margin:0">${d}</p></div>`).join('')}</div></div>`;
  $('#sDo').onchange = e => $('#sDir').hidden = !e.target.checked;
  wireSso(sec.sso || {});
  $('#secx').onsubmit = async e => {
    e.preventDefault();
    try {
      await api('PUT', '/api/security', { httpsOnly: $('#xHt').checked, idleMinutes: +$('#xId').value || 0, sessionHours: +$('#xSh').value || 12, pwMinLen: +$('#xPl').value || 8, pwMaxDays: +$('#xPd').value || 0,
        pwMix: $('#xPm').checked, pwSymbol: $('#xPs').checked, lockFails: +$('#xLf').value || 5, lockMinutes: +$('#xLm').value || 5 });
      toast('Security settings saved'); await reload();
    } catch (err) { fail(err); }
  };
  $('#secf').onsubmit = async e => {
    e.preventDefault();
    try {
      await api('PUT', '/api/security', { require2fa: $('#s2f').checked, dirOn: $('#sDo').checked, dirServer: $('#sDs').value.trim(), dirPort: +$('#sDp').value || 389, dirSsl: $('#sDl').checked,
        dirDomain: $('#sDd').value.trim(), dirBaseDn: $('#sDb').value.trim(), dirBindUser: $('#sDu').value.trim(), dirBindPassword: $('#sDw').value });
      toast('Sign-in settings saved'); await reload();
    } catch (err) { fail(err); }
  };
}
// ---------- 18 Dec 2026 (R3): single sign-on settings ----------
function ssoCard(o) {
  const origin = location.origin, kind = o.kind || 'oidc', pre = o.preset || '';
  return `<form class="panel card" id="ssof"><h3>Single sign-on</h3>
    <p class="muted" style="margin:0;font-size:12.5px">People sign in with their Microsoft 365, Google Workspace or other company account. Who gets in and with which role comes from their groups (the list below) or, for everyone from your e-mail domains, a default role.</p>
    <label class="ck"><input type="checkbox" id="soOn"${o.on ? ' checked' : ''}>Use single sign-on</label>
    <div id="soBody"${o.on ? '' : ' hidden'}>
    <div class="g2"><label class="f"><span>Provider</span><select id="soPre"><option value="entra"${pre === 'entra' ? ' selected' : ''}>Microsoft Entra ID (Office 365)</option><option value="google"${pre === 'google' ? ' selected' : ''}>Google Workspace</option><option value="oidc"${pre === '' && kind === 'oidc' ? ' selected' : ''}>Other OpenID Connect provider</option><option value="saml"${kind === 'saml' ? ' selected' : ''}>SAML 2.0 provider (ADFS, Okta, Entra…)</option></select></label>
      <label class="f"><span>Button text (optional)</span><input type="text" id="soName" value="${esc(o.name || '')}" placeholder="Sign in with Microsoft"></label></div>
    <div id="soOidc"><div class="g2"><label class="f"><span>Issuer address</span><input type="text" id="soIss" value="${esc(o.issuer || '')}" placeholder="https://login.microsoftonline.com/TENANT-ID/v2.0"></label>
      <label class="f"><span>Client (application) ID</span><input type="text" id="soCid" value="${esc(o.clientId || '')}" autocomplete="off"></label>
      <label class="f"><span>Client secret</span><input type="password" id="soSec" autocomplete="new-password" placeholder="${o.hasSecret ? 'Saved; type to change' : ''}"></label>
      <label class="f"><span>Groups claim</span><input type="text" id="soGc" value="${esc(o.groupsClaim || 'groups')}"></label></div>
      <p class="muted small" style="margin:0">Redirect URI to register at the provider: <code>${esc(origin)}/auth/sso/callback</code></p></div>
    <div id="soSaml"><div class="g2"><label class="f"><span>Provider sign-in address (SSO URL)</span><input type="text" id="soSu" value="${esc(o.samlUrl || '')}" placeholder="https://…/saml2"></label>
      <label class="f"><span>Provider Entity ID (optional check)</span><input type="text" id="soSi" value="${esc(o.samlIssuer || '')}"></label></div>
      <label class="f"><span>Provider signing certificate (Base64 or PEM)</span><textarea id="soSc" rows="3" spellcheck="false">${esc(o.samlCert || '')}</textarea></label>
      <p class="muted small" style="margin:0">Entity ID: <code>${esc(origin)}/auth/saml/metadata</code> · Reply (ACS) URL: <code>${esc(origin)}/auth/saml/acs</code> · <a href="/auth/saml/metadata" target="_blank">metadata</a></p></div>
    <div class="g2"><label class="f"><span>Allowed e-mail domains (comma separated; empty = any)</span><input type="text" id="soDom" value="${esc(o.domains || '')}" placeholder="company.com"></label>
      <label class="f"><span>Role for people from these domains who are in no group</span><select id="soRole"><option value="">Nobody (groups only)</option>${['Operator', 'Editor', 'Administrator'].map(r => `<option${o.defaultRole === r ? ' selected' : ''}>${r}</option>`).join('')}</select></label></div>
    <label class="ck"><input type="checkbox" id="soOnly"${o.only ? ' checked' : ''}>Single sign-on only: hide the user name and password (local administrators use ${esc(origin)}/#local)</label></div>
    <div class="row"><button class="btn pri">Save</button>${o.on ? '<a class="btn" href="/auth/sso/start" target="_blank">Try it</a>' : ''}</div></form>`;
}
function wireSso(o) {
  const pre = $('#soPre'), show = () => {
    const saml = pre.value === 'saml'; $('#soOidc').hidden = saml; $('#soSaml').hidden = !saml;
    $('#soIss').placeholder = pre.value === 'google' ? 'https://accounts.google.com' : pre.value === 'entra' ? 'https://login.microsoftonline.com/TENANT-ID/v2.0' : 'https://…';
    if (pre.value === 'google' && !$('#soIss').value) $('#soIss').value = 'https://accounts.google.com';
    $('#soGc').closest('label').hidden = pre.value === 'google';
  };
  pre.onchange = show; show();
  $('#soOn').onchange = e => $('#soBody').hidden = !e.target.checked;
  $('#ssof').onsubmit = async e => {
    e.preventDefault();
    const p = pre.value;
    try {
      await api('PUT', '/api/security', { sso: { on: $('#soOn').checked, kind: p === 'saml' ? 'saml' : 'oidc', preset: p === 'entra' || p === 'google' ? p : '', name: $('#soName').value.trim(), issuer: $('#soIss').value.trim(), clientId: $('#soCid').value.trim(), clientSecret: $('#soSec').value,
        groupsClaim: $('#soGc').value.trim(), samlUrl: $('#soSu').value.trim(), samlIssuer: $('#soSi').value.trim(), samlCert: $('#soSc').value.trim(), domains: $('#soDom').value.trim(), defaultRole: $('#soRole').value, only: $('#soOnly').checked } });
      toast('Single sign-on saved'); await reload();
    } catch (err) { fail(err); }
  };
}
function userModal(u) {
  const ed = !!u;
  if (u && u.kind === 'sso') return modal('Edit ' + u.name, `<p style="margin:0">This person signs in with single sign-on as <b>${esc(u.username)}</b>. Their role (${esc(u.role)}) and rights come from their groups at the sign-in provider (${esc(u.group)}) and are updated at every sign-in.</p><label class="ck"><input type="checkbox" id="uA"${u.on ? ' checked' : ''}>Account active</label>`,
    async () => { await api('POST', '/api/users', { id: u.id, on: $('#uA').checked }); toast('Saved'); });
  if (u && u.kind === 'directory') return modal('Edit ' + u.name, `<p style="margin:0">This person signs in with the directory as <b>${esc(u.username)}</b>. Their role (${esc(u.role)}) and rights come from their directory groups (${esc(u.group)}) and are updated at every sign-in.</p><label class="ck"><input type="checkbox" id="uA"${u.on ? ' checked' : ''}>Account active</label>`,
    async () => { await api('POST', '/api/users', { id: u.id, on: $('#uA').checked }); toast('Saved'); });
  modal(ed ? 'Edit ' + u.name : 'Add user', `<label class="f"><span>Full name</span><input type="text" id="uN" value="${esc(u?.name || '')}"></label><div class="g2"><label class="f"><span>Sign-in name</span><input type="text" id="uU" value="${esc(u?.username || '')}" autocomplete="off"></label><label class="f"><span>${ed ? 'New password (optional)' : 'First password'}: ${esc(pwRuleText())}</span><input type="password" id="uP" autocomplete="new-password"></label></div><label class="f"><span>Email (for "Forgot password?"; optional)</span><input type="email" id="uE" value="${esc(u?.email || '')}" autocomplete="off"></label><div class="g2"><label class="f"><span>Role</span><select id="uR">${['Administrator', 'Editor', 'Operator', 'API client'].map(r => `<option${u?.role === r ? ' selected' : ''}>${r}</option>`).join('')}</select></label><label class="f"><span>Group</span><input type="text" id="uG" value="${esc(u?.group || 'All access')}"></label></div>${rightsBlock('u', u?.sources ?? null, u?.layouts ?? null, u?.walls ?? null)}<label class="ck" id="uRecw"><input type="checkbox" id="uRec"${u?.noRecord ? '' : ' checked'}>May start recordings</label>
    <div class="f" id="uSignw"><span>Sign Pro</span><div class="g2"><label class="f"><span>Screens (empty = every screen; or only these groups)</span><input type="text" id="uSg" value="${esc((u?.signGroups || []).join(', '))}" placeholder="every screen"></label>
      <label class="ck" style="align-self:end"><input type="checkbox" id="uSa"${u?.signApprover ? ' checked' : ''}> May approve what others publish</label></div></div>${ed ? `<label class="ck"><input type="checkbox" id="uA"${u.on ? ' checked' : ''}>Account active</label>` : ''}`,
    async () => { const adm = $('#uR').value === 'Administrator'; await api('POST', '/api/users', { id: u?.id, name: $('#uN').value, username: $('#uU').value, email: $('#uE').value.trim(), password: $('#uP').value, role: $('#uR').value, group: $('#uG').value, on: ed ? $('#uA').checked : true, sources: adm ? null : pickerVal('uS'), layouts: adm ? null : pickerVal('uL'), walls: adm ? null : wallsVal('u'), noRecord: !adm && !$('#uRec').checked, signGroups: adm ? null : $('#uSg').value.split(',').map(x => x.trim()).filter(Boolean), signApprover: $('#uSa').checked }); toast(ed ? 'Saved' : 'User added'); }, ed ? 'Save' : 'Add user');
  wireRights('u');
}
function wireRights(p) {
  wirePicker(p + 'S'); wirePicker(p + 'L'); if ($('#' + p + 'W')) wirePicker(p + 'W');
  const role = $('#' + p + 'R'), show = () => { $('#' + p + 'Rb').hidden = role.value === 'Administrator' || role.value === 'API client'; if ($('#' + p + 'Recw')) $('#' + p + 'Recw').hidden = role.value === 'Administrator'; };
  role.addEventListener('change', show); show();
}
function groupModal(g) {
  const ed = !!g;
  modal(ed ? 'Edit ' + g.name : 'Add directory group', `<div class="g2"><label class="f"><span>Group in the directory</span><input type="text" id="gD" value="${esc(g?.directory || '')}" placeholder="VideoWall Operators"></label><label class="f"><span>Name shown here (optional)</span><input type="text" id="gN" value="${esc(g?.name || '')}"></label></div>
    <label class="f"><span>Role</span><select id="gR">${['Administrator', 'Editor', 'Operator'].map(r => `<option${(g?.role || 'Operator') === r ? ' selected' : ''}>${r}</option>`).join('')}</select></label>${rightsBlock('g', g?.sources ?? null, g?.layouts ?? null, g?.walls ?? null)}<label class="ck" id="gRecw"><input type="checkbox" id="gRec"${g?.noRecord ? '' : ' checked'}>Members may start recordings</label>
    <p class="muted" style="margin:0;font-size:12.5px">Type the group's name as it appears in Active Directory, or its full distinguished name (CN=…,OU=…,DC=…). Groups inside groups count too.</p>`,
    async () => { const adm = $('#gR').value === 'Administrator'; await api('POST', '/api/groups', { id: g?.id, directory: $('#gD').value, name: $('#gN').value, role: $('#gR').value, sources: adm ? null : pickerVal('gS'), layouts: adm ? null : pickerVal('gL'), walls: adm ? null : wallsVal('g'), noRecord: !adm && !$('#gRec').checked }); toast(ed ? 'Saved' : 'Group added'); }, ed ? 'Save' : 'Add group');
  wireRights('g');
}

// ---------- logs ----------
let LOGS = [];
async function renderLogs(v) {
  if (!$('#lb')) {
    v.innerHTML = `<div class="pghead"><div><h1>Event log</h1><p>Every change by people, schedules, control systems and the system itself</p></div><button class="btn" data-act="csv">Download CSV</button></div>
    <div class="row" style="margin-bottom:10px"><input type="search" id="lq" placeholder="Search events or users" style="max-width:280px" value="${esc(U.logQ)}" aria-label="Search log"><select id="lc" style="width:auto" aria-label="Category">${['All', 'Layout', 'Window', 'Source', 'Schedule', 'Recording', 'Alarm', 'User', 'Display', 'Audio', 'Engine', 'System'].map(c => `<option${c === U.logCat ? ' selected' : ''}>${c}</option>`).join('')}</select></div>
    <div class="panel scroll"><table class="stack"><thead><tr><th>Time</th><th>User</th><th>Category</th><th>Event</th><th>Result</th></tr></thead><tbody id="lb"></tbody></table></div>`;
    let t; $('#lq').oninput = e => { U.logQ = e.target.value; clearTimeout(t); t = setTimeout(() => renderLogs(v), 250); };
    $('#lc').onchange = e => { U.logCat = e.target.value; renderLogs(v); };
  }
  try { LOGS = await api('GET', `/api/logs?q=${encodeURIComponent(U.logQ)}&cat=${encodeURIComponent(U.logCat)}&limit=500`); } catch (e) { fail(e); return; }
  if ($('#lb')) $('#lb').innerHTML = LOGS.map(l => `<tr><td>${esc(fmtTime(l.t))}</td><td>${esc(l.user)}</td><td>${esc(l.cat)}</td><td>${esc(l.ev)}</td><td><span class="pill ${l.res === 'OK' ? '' : l.res === 'Warning' ? 'warn' : 'bad'}">${esc(l.res)}</span></td></tr>`).join('') || '<tr><td colspan="5" class="muted">Nothing matches.</td></tr>';
}

// ---------- system ----------
let HEALTH = null;
async function loadHealth() {
  try { HEALTH = await api('GET', '/api/health'); } catch (e) { return; }
  setH($('#hwCard'), hwCard());
  const st = $('#snSt'); if (st && D.settings.snmp?.on) { st.textContent = /^Listening/.test(HEALTH.snmp) ? 'On' : 'Problem'; st.className = 'pill ' + (/^Listening/.test(HEALTH.snmp) ? '' : 'bad'); st.title = HEALTH.snmp; }
}
const pct = (v, warn, bad) => v == null ? '<span class="muted">not reported</span>' : `<span class="meter ${v >= bad ? 'bad' : v >= warn ? 'warn' : ''}"><i style="width:${Math.min(100, v)}%"></i></span> ${Math.round(v)} %`;
const deg = (v, lim) => v == null ? '<span class="muted">not reported</span>' : `<b class="${lim && v >= lim ? 'tbad' : lim && v >= lim - 10 ? 'twarn' : ''}">${Math.round(v)} °C</b>`;
const dur = s => { const d = Math.floor(s / 86400), h = Math.floor(s % 86400 / 3600), m = Math.floor(s % 3600 / 60); return d ? `${d} d ${h} h` : h ? `${h} h ${m} min` : `${m} min`; };
function hwCard() {
  const h = HEALTH, a = D.settings.alerts || {};
  if (!h) return '<h3>Health</h3><p class="muted" style="margin:0">Reading…</p>';
  const w = h.hardware, P = { ok: ['All good', ''], warning: ['Needs attention', 'warn'], critical: ['Critical', 'bad'] }[h.status] || ['…', ''];
  return `<h3>Health <span class="pill ${P[1]}">${P[0]}</span></h3>
  ${h.problems.length ? `<ul class="probs">${h.problems.map(p => `<li><b>${esc(p.name)}</b>: ${esc(p.detail)}</li>`).join('')}</ul>` : ''}
  <dl class="kv hw"><dt>Processor</dt><dd>${pct(w.cpuLoad, 80, 95)}${w.cpuTemp != null ? ' · ' + deg(w.cpuTemp, a.cpuTemp) : ''}<div class="muted small">${esc(w.cpu)} · ${w.cores} threads</div></dd>
  <dt>Memory</dt><dd>${pct(w.memUsedPct, 85, a.memory || 95)} <span class="muted small">of ${w.memTotalGb} GB</span></dd>
  ${w.gpus.map(g => `<dt>Graphics</dt><dd>${pct(g.load, 85, 98)} · ${deg(g.temp, a.gpuTemp)}${g.memTotalMb ? ` · memory ${Math.round(g.memUsedMb)} / ${Math.round(g.memTotalMb)} MB` : ''}${g.fan != null ? ` · fan ${Math.round(g.fan)} %` : ''}<div class="muted small">${esc(g.name)}</div></dd>`).join('') || '<dt>Graphics</dt><dd class="muted">No NVIDIA card found</dd>'}
  ${w.disks.map(d => `<dt>Disk ${esc(d.name)}</dt><dd>${d.freeGb} GB free of ${d.totalGb} GB <span class="${d.freePct < (a.diskFree || 10) ? 'tbad' : ''}">(${Math.round(d.freePct)} %)</span></dd>`).join('')}
  <dt>Running for</dt><dd>${dur(w.uptimeSec)} <span class="muted small">(Wall Pro ${dur(w.serverUptimeSec)})</span></dd></dl>`;
}
let LIC = null;
const LIC_PILL = { licensed: ['Licensed', ''], trial: ['Trial', 'warn'], unlicensed: ['Not licensed', 'bad'], expired: ['Expired', 'bad'], 'wrong-machine': ['Other PC', 'bad'], 'over-limit': ['Too many displays', 'bad'] };
// ---------- 1.4 updates and recovery ----------
let UPD = null;
async function loadUpdates() {
  try { UPD = await api('GET', '/api/updates'); } catch (e) { return; }
  if (!$('#updCard') || UPLOADING) return;
  if (!setCard($('#updCard'), updCard())) return;
  $('#updF').onchange = e => updUpload(e.target.files[0]);
  // While an update is in progress, look again now and then; stop when it is over.
  clearTimeout(loadUpdates.t);
  if (['applying', 'started', 'rollingback'].includes(UPD.status?.state) && !updStale()) loadUpdates.t = setTimeout(() => { if (U.page === 'system') loadUpdates(); }, 5000);
}
// 4 Dec 2026: a card is only redrawn when what it shows changed, and never under someone typing or choosing in it.
function setCard(el, html) {
  if (!el) return false;
  if (el._html === html) return false;
  const a = document.activeElement;
  if (a && el.contains(a) && a.matches('input:not([type=checkbox]):not([type=radio]):not([type=file]),select,textarea')) return false;
  el.innerHTML = html; el._html = html; return true;
}
// "Installed and starting" for longer than its wait: the new version is running, only the helper did not confirm it.
const updStale = () => { const st = UPD?.status || {}; return st.state === 'started' && st.deadline && new Date(st.deadline) < new Date(UPD.now || Date.now()); };
function updCard() {
  const u = UPD, st = u.status || {}, back = u.backups?.[0];
  const when = st.updated ? fmtTime(st.updated) : '';
  const startedLine = u.package === st.to && (updStale() || !u.helper)
    ? `<div class="${u.helper ? 'muted' : 'twarn'}">Version ${esc(st.to)} is running.${u.helper ? ' Waiting for the helper service to confirm it.' : ' The Wall Pro helper service is not running, so the update cannot be confirmed and going back by itself is off.'}</div>`
    : `<div class="twarn">Version ${esc(st.to)} is installed and starting. If it does not run properly within a few minutes, ${esc(st.from)} is put back by itself.</div>`;
  const line = { applying: `<div class="twarn">Installing ${esc(st.to)}…</div>`, started: startedLine,
    done: `<p class="muted" style="margin:0">Updated from ${esc(st.from)} to ${esc(st.to)} · ${esc(when)}</p>`, rolledback: `<div class="twarn">${esc(st.message || '')} · ${esc(when)}</div>`,
    rollingback: '<div class="twarn">Putting the earlier version back…</div>', failed: `<div class="tbad">${esc(st.message || 'The update failed.')}</div>` }[st.state] || '';
  return `<h3>Updates</h3>
    ${u.recovery ? `<div class="tbad"><b>Recovery mode.</b> The control server stopped several times in a row, so it started without the wall engine, schedules and alarms. Go back to the earlier version, restore a backup, or look at the event log, then restart normally.<div class="row" style="margin-top:8px">${back ? `<button class="btn sm" data-act="updback">Go back to ${esc(back.from)}</button>` : ''}<button class="btn sm pri" data-act="recexit">Restart normally</button></div></div>` : ''}
    ${u.helper ? '' : `<div class="tbad" style="margin-bottom:6px"><b>The Wall Pro helper service is not running.</b> Updates cannot be installed or undone until it runs.<div class="row" style="margin-top:6px"><button class="btn sm pri" data-act="updhelper">Start the helper</button></div></div>`}
    <dl class="kv"><dt>Installed</dt><dd>${esc(u.package || u.version)}${u.built ? ` <span class="muted">built ${esc(fmtTime(u.built))}</span>` : ''} ${u.package ? (u.signed ? '<span class="pill ok" title="The installed files are listed in a manifest signed by Hipersign">Signed</span>' : '<span class="pill" title="Installed without a signed manifest (a test build)">Not signed</span>') : ''}</dd></dl>
    ${supLine(u.support)}
    ${line}
    <div class="fclist">${(u.packages || []).map(p => `<div class="row" style="justify-content:space-between;gap:8px"><span><b>${esc(p.version || p.name)}</b> <span class="muted">${esc(p.name)} · ${fmtBytes(p.bytes)}${p.error ? '' : ` · ${p.files} files`}</span>${p.security ? ' <span class="pill ok" title="Security updates install even when the support plan has ended">Security update</span>' : ''}${p.error ? `<br><span class="tbad">${esc(p.error)}</span>` : ''}${!p.error && p.blocked && verCmp(p.version, u.package || u.version) > 0 ? `<br><span class="twarn small">🔒 ${esc(p.blocked)}</span>` : ''}</span>
      <span class="row" style="gap:6px">${p.error ? '' : (() => { const c = verCmp(p.version, u.package || u.version);
        if (p.blocked && c > 0) return `<button class="btn sm pri" data-act="supreq" data-id="${esc((u.support || []).find(x => x.state === 'ended')?.product || 'videowall')}">Renew support</button>`;
        return `<button class="btn sm${c > 0 ? ' pri' : ''}" data-act="updapply" data-id="${esc(p.name)}" title="${c > 0 ? 'Install this newer version' : c === 0 ? 'Install the same version again (repairs changed or missing files)' : 'Install this older version'}">${c > 0 ? 'Install' : c === 0 ? 'Reinstall' : 'Go back to ' + esc(p.version)}</button>`; })()}<button class="btn sm ghost" data-act="upddel" data-id="${esc(p.name)}" title="Remove the package">×</button></span></div>`).join('')}</div>
    <div id="updProg"></div>
    ${UPDERR ? `<div class="tbad" style="margin-top:6px"><b>The last upload did not work:</b> ${esc(UPDERR)}</div>` : ''}
    <div class="row" style="flex-wrap:wrap;gap:6px;margin-top:8px"><label class="btn sm">Upload a package (.wpu)…<input type="file" id="updF" accept=".wpu" hidden></label>
      ${back && !u.recovery ? `<button class="btn sm" data-act="updback" title="Undo the last update">Go back to ${esc(back.from)}</button>` : ''}
      <button class="btn sm" data-act="updcheck" title="Compare every installed file with the signed list">Check installation</button></div>
    <div id="updChk"></div>
    <p class="muted" style="margin:6px 0 0;font-size:12.5px">Update packages are signed, and the signature is checked before anything is installed. Installing restarts the wall for about a minute; the settings are kept.</p>`;
}
// The control server restarts while an update is installed or undone: wait for it and reload.
function updWait(what) {
  modal(what, '<div class="row" style="gap:10px"><div class="spin"></div><span id="updW">The wall and this console restart. This page reloads when the control server is back (usually within 2 minutes).</span></div>', null, 'Hide');
  const t0 = Date.now();
  const tick = async () => {
    if (Date.now() - t0 > 6 * 60000) { if ($('#updW')) $('#updW').textContent = 'The control server has not come back yet. Check the controller, or reload this page later.'; return; }
    try { const r = await fetch('/api/session', { cache: 'no-store' }); if (r.ok && Date.now() - t0 > 8000) { location.reload(); return; } } catch (e) { }
    setTimeout(tick, 3000);
  };
  setTimeout(tick, 5000);
}
// 4 Dec 2026: big uploads show their progress (a 258 MB package takes a while).
let UPLOADING = false;
function uploadWithProgress(url, body, box, label) {
  return new Promise((resolve, reject) => {
    const x = new XMLHttpRequest();
    const show = (pct, text) => { if (!box) return; box.innerHTML = `<div class="upl"><div class="row" style="gap:10px;align-items:center"><div class="spin"></div><span>${esc(text)}</span></div><div class="ubar"><i style="width:${pct}%"></i></div></div>`; };
    show(0, `${label}: starting…`);
    x.upload.onprogress = e => { if (e.lengthComputable) { const p = Math.round(e.loaded * 100 / e.total); show(p, p < 100 ? `${label}: ${p} % (${fmtBytes(e.loaded)} of ${fmtBytes(e.total)})` : `${label}: checking the package…`); } };
    x.onload = () => { let j = {}; try { j = JSON.parse(x.responseText || '{}'); } catch (e) { } if (box) box.innerHTML = ''; x.status >= 200 && x.status < 300 ? resolve(j) : reject(new Error(j.error || 'Upload failed')); };
    x.onerror = () => { if (box) box.innerHTML = ''; reject(new Error('The upload was interrupted. Check the connection and try again.')); };
    x.open('POST', url); x.send(body);
  });
}
let UPDERR = '';
// 1.5: "0.9.116" vs "0.9.109" (numbers, not text): >0 when a is newer.
function verCmp(a, b) { const x = String(a || '').split('.').map(Number), y = String(b || '').split('.').map(Number); for (let i = 0; i < Math.max(x.length, y.length); i++) { const d = (x[i] || 0) - (y[i] || 0); if (d) return d; } return 0; }
async function updUpload(f, after, box) {
  if (!f) return;
  const fd = new FormData(); fd.append('file', f);
  UPLOADING = true;
  const btns = $$('#updCard button, #updCard label.btn, #roBody button, #roBody label.btn'); btns.forEach(b => b.classList.add('disabled'));
  try {
    const j = await uploadWithProgress('/api/updates/upload', fd, box || $('#updProg'), `Uploading ${f.name}`);
    UPDERR = ''; toast(`Package ${j.version} is ready: press Install`);
  } catch (e) { UPDERR = `${f.name}: ${e.message || 'the upload stopped'}`; toast(e.message, 'bad'); }
  finally { UPLOADING = false; btns.forEach(b => b.classList.remove('disabled')); if ($('#updCard')) $('#updCard')._html = null; (after || loadUpdates)(); }
}
// 1.4 white-label: a partner's branding package from Hipersign (name, logo, colour, support details).
async function loadBrand() {
  let b; try { b = await api('GET', '/api/brand/installed'); } catch (e) { return; }
  const i = b.installed, el = $('#brandCard'); if (!el) return;
  el.innerHTML = `<h3>Branding ${i ? `<span class="pill ${b.active ? 'ok' : 'warn'}">${b.active ? 'In use' : 'Not in use'}</span>` : ''}</h3>
  ${i ? `<p style="margin:0"><b>${esc(i.product)}</b> by ${esc(i.company)} (brand <code class="k">${esc(i.id)}</code>)</p>${b.why ? `<p class="muted" style="margin:0">${esc(b.why)}</p>` : ''}
    ${i.supportEmail || i.supportPhone || i.supportUrl ? `<p class="muted" style="margin:0;font-size:12.5px">Support: ${[i.supportEmail, i.supportPhone, i.supportUrl].filter(Boolean).map(esc).join(' · ')}</p>` : ''}`
    : '<p class="muted" style="margin:0">Partners selling Wall Pro under their own name get a branding package (.hwb) from Hipersign. It changes the product name, logo and colour in the console, on the share pages and on the wall, while the licence on this PC is for that partner.</p>'}
  <div class="row"><label class="btn">${i ? 'Replace package…' : 'Install branding package…'}<input type="file" id="brF" accept=".hwb" hidden></label>${i ? '<button type="button" class="btn" id="brRm">Remove</button>' : ''}</div>`;
  $('#brF').onchange = async e => { const f = e.target.files[0]; if (!f) return;
    try { const r = await fetch('/api/brand', { method: 'POST', body: f, headers: { 'Content-Type': 'application/octet-stream' } }); const j = await r.json(); if (!r.ok) throw new Error(j.error || r.statusText); toast(j.active ? 'Branding installed: reloading' : 'Branding installed (not in use: see the card)'); if (j.active) setTimeout(() => location.reload(), 900); else loadBrand(); }
    catch (x) { toast(x.message, 'bad'); } };
  if ($('#brRm')) $('#brRm').onclick = async () => { await api('DELETE', '/api/brand'); toast('Branding removed: reloading'); setTimeout(() => location.reload(), 900); };
}
async function loadLicence() { try { LIC = await api('GET', '/api/licence'); } catch (e) { return; } if ($('#licCard')) $('#licCard').innerHTML = licCard(); }
// 10 Dec 2026: licence key v2: each Hipersign product with its tier, quantity, last day and trial.
const PQ = { videowall: 'displays', rooms: 'rooms', booking: 'door panels', signage: 'players' };
const PSTATE = { unlicensed: ['Not licensed', 'bad'], licensed: ['Licensed', 'ok'], trial: ['Trial', 'warn'], expired: ['Ended', 'bad'], 'trial-ended': ['Trial ended', 'bad'], off: ['Not on this licence', 'off'], soon: ['Coming soon', 'off'] };
function licProducts(ps) {
  return `<div class="f"><span class="muted" style="font-size:12.5px">Hipersign products on this PC</span><div class="lprods">${ps.map(p => { const P = PRODUCTS.find(x => x.id === p.id), st = PSTATE[p.state] || [p.state, ''];
    return `<div class="lprod"><b>${esc(P?.name || p.id)}</b><span class="pill ${st[1]}">${st[0]}</span><span class="muted small">${[p.tier && p.state !== 'off' ? { standard: 'Standard', pro: 'Plus', enterprise: 'Enterprise', workplace: 'Workplace' }[p.tier] : '', p.state === 'licensed' || p.state === 'trial' ? (p.qty ? p.qty + ' ' + PQ[p.id] : 'any number of ' + PQ[p.id]) : '', p.until ? (p.state === 'licensed' ? 'until ' : 'ends ') + new Date(p.until).toLocaleDateString(undefined, { day: 'numeric', month: 'short', year: 'numeric' }) : p.state === 'licensed' ? 'permanent' : '', p.daysLeft != null && p.daysLeft > 0 && p.state === 'trial' ? p.daysLeft + ' days left' : '', p.ai && p.state === 'licensed' ? 'AI until ' + new Date(p.ai).toLocaleDateString(undefined, { day: 'numeric', month: 'short', year: 'numeric' }) : '', p.note && !['trial'].includes(p.state) ? p.note : ''].filter(Boolean).map(esc).join(' · ')}</span>
      ${p.canTry && (p.state === 'off' || p.state === 'unlicensed') && can(3) ? `<button type="button" class="btn sm pri" data-trial90="${esc(p.id)}">Try free for 90 days</button>` : ''}</div>`; }).join('')}</div></div>`;
}
async function startTrial(id) {
  const P = PRODUCTS.find(x => x.id === id);
  modal(`Try Hipersign ${P.name} free for 90 days`, `<p style="margin:0">${esc(P.long)}.</p><p style="margin:0">The trial starts now on this PC and runs for 90 days, once per PC. It is recorded on Hipersign's licence server, so this PC needs the internet for a moment. At the end ${esc(P.name)} shows a small "Unlicensed" mark until a licence is added; nothing is deleted.</p>
    <p class="muted small" style="margin:0">No internet here? Ask Hipersign for a trial key for Machine ID <code class="k">${esc(LIC?.machine || '')}</code> and add it with Add licence key.</p>`,
    async () => { const r = await api('POST', '/api/licence/trial', { product: id }); toast(`${P.name} trial started: ${r.daysLeft} days`); LIC = null; await loadLicence(); await reload('all'); setProduct(id); }, 'Start the trial');
}
document.addEventListener('click', e => { const b = e.target.closest('[data-trial90]'); if (b) startTrial(b.dataset.trial90); });
function licCard() {
  const l = LIC || D.licence || {}, p = LIC_PILL[l.state] || ['…', ''];
  return `<h3>Licence <span class="pill ${p[1]}">${p[0]}</span></h3><p style="margin:0">${esc(l.message || '')}</p>
  <div class="f"><span class="muted" style="font-size:12.5px">Machine ID</span><div class="row">${LIC ? `<code class="k nowrap">${esc(LIC.machine)}</code> <button type="button" class="btn sm" data-act="copy" data-txt="${esc(LIC.machine)}">Copy</button>` : '…'}</div></div><dl class="kv">${LIC?.customer ? `<dt>Licensed to</dt><dd>${esc(LIC.customer)}</dd>` : ''}${LIC?.id ? `<dt>Licence number</dt><dd>${esc(LIC.id)}</dd>` : ''}</dl>
  ${LIC?.online ? `<p class="muted" style="margin:0;font-size:12.5px">Activated online${LIC.code ? ` with code <code class="k">${esc(LIC.code)}</code>` : ''}. Checks in with Hipersign once a day${LIC.checked ? ` (last ${fAgo(LIC.checked)})` : ''}: renewals and upgrades arrive by themselves. <a href="#" data-act="licchk">Check now</a></p>` : ''}
  ${(LIC?.proFeatures || []).length ? `<div class="f"><span class="muted" style="font-size:12.5px">${l.state === 'licensed' ? (l.tier === 'standard' ? 'Standard licence: the Plus features below are off' : 'Plus licence: includes') : 'During the trial everything is on, including the Plus features'}</span>
    <ul class="profeat">${LIC.proFeatures.map(f => `<li class="${l.pro ? 'on' : 'off'}">${l.pro ? '✓' : '🔒'} ${esc(f.name)}</li>`).join('')}</ul></div>` : ''}
  ${LIC?.products ? licProducts(LIC.products) : ''}
  ${(LIC?.support || []).length ? `<div class="f"><span class="muted" style="font-size:12.5px">Support &amp; updates plan (per product)</span><div class="lsup">${LIC.support.map(x => supRow(x, can(3))).join('')}</div>
    <p class="muted small" style="margin:4px 0 0">Your licence is for ever. The plan covers updates released until its last day, new player and panel apps, and remote help. When it ends everything keeps working; security updates always install.</p></div>` : ''}
  ${LIC?.products?.some(p => p.ai && ['licensed', 'trial'].includes(p.state)) && LIC.aiNeeds ? `<div class="note" style="margin-top:8px"><b>Private AI is on this licence.</b> Phase 1 runs on most controllers (an 8 GB NVIDIA card and 32 GB of memory recommended). ${esc(LIC.aiNeeds)}</div>` : ''}
  ${LIC?.seats ? `<div class="f"><span class="muted" style="font-size:12.5px">Wall Pro add-ons (not included in Standard, Plus or the trial)</span><div class="lprods">${[['operatorPcs', 'Operator PCs (connected at once)'], ['displayNodes', 'Display nodes']].map(([k, l]) => { const x = LIC.seats[k], any = x.allowed > 100000; return `<div class="lprod"><b>${l}</b><span class="pill ${x.allowed === 0 ? (x.used ? 'bad' : 'off') : !any && x.used > x.allowed ? 'bad' : 'ok'}">${x.allowed === 0 ? `🔒 Add-on${x.used ? ` · ${x.used} waiting` : ''}` : `${x.used} of ${any ? 'any number' : x.allowed}`}</span></div>`; }).join('')}${shareRow(LIC.seats.shareInfo, LIC.seats.share)}</div></div>` : ''}
  <p class="small" style="margin:6px 0 0"><a href="#features">Licence &amp; features: everything included, purchased and available →</a></p>
  <div class="row">
    <button type="button" class="btn${l.state === 'licensed' ? '' : ' pri'}" data-act="licact">${l.state === 'licensed' ? 'Activate another code' : 'Activate online'}</button>
    <button type="button" class="btn" data-act="liclocal">No internet?</button>
    <button type="button" class="btn" data-act="addlic">${l.state === 'licensed' ? 'Replace licence key' : 'Add licence key'}</button>
    ${l.state === 'licensed' || l.state === 'over-limit' || l.state === 'expired' ? '<button type="button" class="btn" data-act="licrel">Move to another PC</button>' : ''}
  </div>
  <p class="muted" style="margin:0;font-size:12.5px">Hipersign sends an activation code (HSWP-…) or a licence key. Licence server: <code class="k">${esc(LIC?.server || '')}</code> <a href="#" data-act="licsrv">change</a></p>`;
}
// 15 Dec 2026: support and updates plan, per product.
const SUP_PN = { videowall: 'Wall Pro', rooms: 'Meet Pro', booking: 'Book Pro', signage: 'Sign Pro' };
const fDay = d => d ? new Date(d).toLocaleDateString(undefined, { day: 'numeric', month: 'short', year: 'numeric' }) : '';
function supRow(x, adm) {
  const cls = x.state === 'ended' ? 'bad' : x.state === 'ending' ? (x.daysLeft <= 30 ? 'warn' : 'info') : 'ok';
  const txt = x.state === 'trial' ? 'Included during the trial' : x.state === 'ended' ? `Ended on ${fDay(x.until)}` : x.until ? `Until ${fDay(x.until)} · ${x.daysLeft} day${x.daysLeft === 1 ? '' : 's'} left` : 'Included';
  return `<div class="lsr ${cls}"><b>${esc(SUP_PN[x.product] || x.product)}</b><span>${esc(txt)}</span>${adm && (x.state === 'ended' || x.state === 'ending') ? `<button type="button" class="btn sm${x.state === 'ended' ? ' pri' : ''}" data-act="supreq" data-id="${esc(x.product)}">Renew support</button>` : ''}</div>`;
}
function supLine(list) {
  if (!list || !list.length) return '';
  const worst = list.find(x => x.state === 'ended') || list.filter(x => x.state === 'ending').sort((a, b) => a.daysLeft - b.daysLeft)[0];
  if (!worst) { const first = list.filter(x => x.until).sort((a, b) => a.until < b.until ? -1 : 1)[0]; return `<p class="muted small" style="margin:4px 0">Support &amp; updates: ${first ? 'until ' + fDay(first.until) + (list.length > 1 ? ' (earliest of your products)' : '') : 'included'}.</p>`; }
  return `<p class="${worst.state === 'ended' ? 'twarn' : 'muted'} small" style="margin:4px 0">Support &amp; updates for ${esc(SUP_PN[worst.product])}: ${worst.state === 'ended' ? `ended on ${fDay(worst.until)}. Updates released after that day need a renewed plan; security updates always install.` : `${worst.daysLeft} days left (until ${fDay(worst.until)}).`} <a href="#" data-act="supreq" data-id="${esc(worst.product)}">Renew support</a></p>`;
}

// 14 Dec 2026: System → Maintenance. A red band on every page while the walls are in maintenance or the engine is stopped.
const mtUntil = e => e.stoppedUntil ? new Date(e.stoppedUntil).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' }) : '';
function mtBanner() {
  const e = D.engine || {}, m = e.maintenance || {}, on = !soleRole() && (m.on || e.stopped);
  let b = $('#mtBan');
  if (!on) { if (b) b.remove(); return; }
  if (!b) { b = document.createElement('div'); b.id = 'mtBan'; b.className = 'mtban'; document.body.prepend(b); }
  const txt = e.stopped ? `🛠 The wall engine is stopped for maintenance${e.stoppedUntil ? ', it starts again by itself at ' + mtUntil(e) : ' until someone starts it'}${e.stoppedBy ? ' (' + esc(e.stoppedBy) + ')' : ''}. The screens show the Windows desktop.`
    : `🛠 Maintenance mode: the walls show ${m.show === 'black' ? 'black' : 'the maintenance slide'}${m.by ? ' (turned on by ' + esc(m.by) + ')' : ''}. Changes you make show when maintenance ends.`;
  const sig = txt + can(3);
  if (b.dataset.sig === sig) return; b.dataset.sig = sig;
  b.innerHTML = `<span>${txt}</span>${can(3) ? `<button class="btn sm" id="mtEnd">${e.stopped ? 'Start the engine' : 'End maintenance'}</button>` : ''}`;
  const x = $('#mtEnd'); if (x) x.onclick = () => e.stopped ? mtAct('/api/engine/start', {}, 'Starting the wall engine…') : mtAct('/api/maintenance', { on: false }, 'Maintenance ended');
}
async function mtAct(url, body, msg) { try { const r = await api('POST', url, body); Object.assign(D.engine, r); toast(msg); renderTop(); const c = $('#mtCard'); if (c) c.innerHTML = mtCard(); } catch (e) { fail(e); } }
function mtCard() {
  const e = D.engine || {}, m = e.maintenance || {}, adm = can(3);
  return `<h3>🛠 Maintenance ${m.on ? '<span class="pill bad">On</span>' : ''}${e.stopped ? ' <span class="pill bad">Engine stopped</span>' : ''}</h3>
  <p class="muted small" style="margin-top:0">For technicians working on the screens, cables or this PC. Everything is logged.</p>
  <h4 style="margin:10px 0 4px">Maintenance mode</h4>
  <p class="muted small" style="margin:0 0 6px">The engine keeps running; the walls show black or a slide. Layouts, sources and schedules can still be changed and show when it ends.</p>
  <div class="row"><select id="mtShow"${adm ? '' : ' disabled'}><option value="slate"${m.show !== 'black' ? ' selected' : ''}>Show a maintenance slide</option><option value="black"${m.show === 'black' ? ' selected' : ''}>Show black</option></select>
  <input type="text" id="mtText" maxlength="200" value="${esc(m.text || 'Under maintenance. Back shortly.')}" style="flex:1;min-width:180px"${adm ? '' : ' disabled'}></div>
  ${adm ? `<div class="row" style="margin-top:6px">${m.on ? '<button class="btn" id="mtSave">Update</button><button class="btn pri" id="mtOff">End maintenance</button>' : '<button class="btn pri" id="mtOn">Start maintenance</button>'}</div>` : ''}
  <h4 style="margin:14px 0 4px">Stop the wall engine</h4>
  <p class="muted small" style="margin:0 0 6px">Closes the engine so the screens show the Windows desktop (to change Windows display settings or drivers). It starts again by itself when the time is up.</p>
  ${e.stopped ? `<p class="tbad" style="margin:0 0 6px">Stopped${e.stoppedUntil ? ' until ' + mtUntil(e) : ' until someone starts it'}.</p>` : ''}
  ${adm ? `<div class="row">${e.stopped ? '<button class="btn pri" id="mtStart">Start the engine now</button>' : `<select id="mtMin"><option value="30">for 30 minutes</option><option value="60">for 1 hour</option><option value="240">for 4 hours</option><option value="0">until I start it</option></select><button class="btn dan" id="mtStop"${e.supervised ? '' : ' disabled title="The engine is not supervised on this machine"'}>Stop the engine</button>`}</div>` : '<p class="muted small">Only administrators can do this.</p>'}`;
}
function mtWire() {
  const c = $('#mtCard'); if (!c) return;
  c.onclick = ev => {
    const id = ev.target.id, v = () => ({ show: $('#mtShow').value, text: $('#mtText').value });
    if (id === 'mtOn') mtAct('/api/maintenance', { on: true, ...v() }, 'Maintenance mode is on');
    if (id === 'mtSave') mtAct('/api/maintenance', { on: true, ...v() }, 'Maintenance updated');
    if (id === 'mtOff') mtAct('/api/maintenance', { on: false }, 'Maintenance ended');
    if (id === 'mtStart') mtAct('/api/engine/start', {}, 'Starting the wall engine…');
    if (id === 'mtStop') { const n = +$('#mtMin').value; if (confirm(`Stop the wall engine ${n ? 'for ' + (n >= 60 ? n / 60 + ' hour' + (n > 60 ? 's' : '') : n + ' minutes') : 'until you start it'}? The screens will show the Windows desktop.`)) mtAct('/api/engine/stop', { minutes: n }, 'The wall engine is stopping'); }
  };
}
function engineCard() {
  const e = D.engine, st = e.status || {};
  return `<h3>Wall engine <span class="pill ${e.connected ? '' : 'bad'}">${e.connected ? 'Running' : 'Not connected'}</span></h3>
  <dl class="kv"><dt>Version</dt><dd>${esc(e.version || '–')}</dd><dt>Graphics</dt><dd>${(st.surfaces || []).length > 1 ? `${st.surfaces.length} graphics cards, each drawing its own screens:<br>${st.surfaces.map(x => `${esc(x.adapter)} <span class="muted small">(${x.w}×${x.h})</span>`).join('<br>')}` : esc(st.gpu || '–')}</dd><dt>Frame rate</dt><dd>${esc(st.fps ?? '–')} fps</dd><dt>Video playback</dt><dd>${st.video === false ? 'GStreamer runtime not found. Install it to play cameras and video files.' : st.video ? 'GStreamer ready' : '–'}</dd><dt>Web pages</dt><dd>${esc(st.web || '–')}</dd><dt>RDP</dt><dd>${e.connected ? (e.rdpHelper ? 'RDP helper installed' : 'RDP helper not installed') : '–'}</dd><dt>Supervised</dt><dd>${e.supervised ? 'Yes, restarts automatically' : 'No (started by hand)'}</dd><dt>Restarts</dt><dd>${e.restarts}</dd></dl>
  <div class="row"><button class="btn" data-act="hwcheck">Hardware check</button>${can(2) ? `<button class="btn" data-act="restart"${e.supervised ? '' : ' disabled'}>Restart wall engine</button>` : ''}</div>`;
}
// 14 Dec 2026: Diagnose. The checks for the product in use (and the shared ones), "Fix it" for small problems, and
// one file to send to Hipersign support.
let DIAG = null, diagBusy = false;
const DIAG_PROD = { videowall: ['wall'], rooms: ['wall', 'meet'], booking: ['book'], signage: ['sign'] };
async function diagLoad() { if (diagBusy) return; diagBusy = true; try { DIAG = await api('GET', '/api/diag'); } catch (e) { DIAG = { error: e.message }; } diagBusy = false; diagDraw(); }
function diagDraw() {
  const box = $('#diagCard'); if (!box) return;
  if (!DIAG) { box.innerHTML = '<h3>🩺 Diagnose</h3><span class="muted">Checking…</span>'; return; }
  if (DIAG.error) { box.innerHTML = `<h3>🩺 Diagnose</h3><p class="tbad">${esc(DIAG.error)}</p>`; return; }
  const want = ['suite', ...(DIAG_PROD[curProduct()] || [])], list = DIAG.checks.filter(c => want.includes(c.product));
  const rank = { bad: 0, warn: 1, info: 2, ok: 3 }, probs = list.filter(c => c.status === 'bad' || c.status === 'warn');
  const chip = $('#diagChip'); if (chip) { const bad = probs.some(c => c.status === 'bad'); chip.className = 'diagchip ' + (bad ? 'bad' : probs.length ? 'warn' : 'ok'); chip.textContent = probs.length ? `🩺 ${probs.length} thing${probs.length === 1 ? '' : 's'} to look at` : '🩺 All checks OK'; }
  const icon = { bad: '⛔', warn: '⚠', info: 'ℹ', ok: '✓' };
  box.innerHTML = `<div class="row" style="justify-content:space-between;align-items:center;flex-wrap:wrap;gap:8px"><h3 style="margin:0">🩺 Diagnose</h3>
      <div class="row" style="gap:6px"><button type="button" class="btn sm" id="dgRun">Check again</button>${can(3) ? '<a class="btn sm pri" id="dgFile" href="/api/diag/file" download>⬇ Download the diagnose file</a>' : ''}</div></div>
    <p class="${probs.length ? '' : 'muted'}" style="margin:6px 0 10px">${probs.length ? `<b>${probs.length} thing${probs.length === 1 ? '' : 's'} to look at.</b> Use <b>Fix it</b> where offered; for anything else, download the diagnose file and send it to Hipersign support.` : '✓ Everything checked looks fine.'} <span class="muted small">Checked ${esc(new Date(DIAG.at).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' }))}.</span></p>
    <div class="diagl">${list.sort((a, b) => rank[a.status] - rank[b.status]).map(c => `<div class="diagi ${c.status}"><span class="di">${icon[c.status]}</span><div class="dt"><b>${esc(c.title)}</b> <span class="muted small">${esc(c.area)}</span>${c.detail ? `<div class="small">${esc(c.detail)}</div>` : ''}</div>
      <div class="da">${c.fix && can(3) ? `<button type="button" class="btn sm pri" data-dfix="${esc(c.fix)}">Fix it: ${esc(c.fixLabel || 'fix')}</button>` : ''}${c.page && c.status !== 'ok' ? `<button type="button" class="btn sm" data-dgo="${esc(c.page)}">Open</button>` : ''}</div></div>`).join('')}</div>
    <p class="muted small" style="margin:10px 0 0">The diagnose file has the checks, versions, hardware, logs and the screens' own logs. Passwords, keys and tokens are always left out; you can open the zip before sending it.</p>`;
  $('#dgRun').onclick = () => { DIAG = null; diagDraw(); diagLoad(); };
  if ($('#dgFile')) $('#dgFile').onclick = () => toast('Making the diagnose file…', 'info');
  box.querySelectorAll('[data-dfix]').forEach(b => b.onclick = async () => { b.disabled = true; b.textContent = 'Fixing…'; try { const r = await api('POST', '/api/diag/fix/' + b.dataset.dfix); toast(r.message, 'info'); } catch (e) { fail(e); } setTimeout(diagLoad, 2500); });
  box.querySelectorAll('[data-dgo]').forEach(b => b.onclick = () => { location.hash = '#' + b.dataset.dgo; });
}
// 19 Dec 2026: the controller's clock: every Sign Pro screen follows it, so it is checked against a time server.
async function loadClock(res) {
  const c = $('#clockCard'); if (!c) return; let k = res;
  if (!k) try { k = await api('GET', '/api/clock'); } catch (e) { c.innerHTML = '<h3>Clock</h3><p class="muted">' + esc(e.message) + '</p>'; return; }
  const adm = can(3), when = t => t ? fmtTime(t) : 'not yet';
  c.innerHTML = `<h3>Clock</h3><p class="muted small" style="margin:0 0 6px">Every Sign Pro screen follows this ${k.cloud ? 'server' : 'controller'}'s clock, so schedules, clocks and countdowns are right even when a box's own clock is wrong.</p>
    <dl class="kv"><dt>Now</dt><dd id="clkNow"></dd><dt>Time server</dt><dd>${esc(k.server)}</dd><dt>Last check</dt><dd><span class="pill ${k.ok ? 'ok' : k.checkedAt ? 'bad' : ''}" style="white-space:normal;max-width:100%">${esc(k.result)}</span> <span class="muted small">${esc(when(k.checkedAt))}</span></dd>
    ${k.canSet ? `<dt>Windows time</dt><dd>${esc(k.setResult || 'Set every 6 hours')} <span class="muted small">${k.setAt ? esc(when(k.setAt)) : ''}</span></dd>` : `<dt>Kept right by</dt><dd>${k.cloud ? 'Hipersign’s cloud server (internet time)' : 'the computer’s own time service'}</dd>`}</dl>
    ${adm && !k.cloud ? `<div class="row" style="gap:6px;align-items:end;flex-wrap:wrap"><label class="f" style="flex:1;min-width:200px;margin:0"><span>Time server (a name or address; for sites without internet, the router or domain controller)</span><input type="text" id="clkSrv" maxlength="100" value="${esc(k.server)}" placeholder="pool.ntp.org"></label><button type="button" class="btn" id="clkSave">Save</button></div>` : ''}
    ${can(2) ? '<div class="row" style="margin-top:8px"><button type="button" class="btn sm" id="clkSync">Sync now</button></div>' : ''}`;
  const dl = k.now ? Date.parse(k.now) - Date.now() : 0; const tick = () => { const e = $('#clkNow'); if (!e) return clearInterval(t); e.textContent = new Date(Date.now() + dl).toLocaleString() + (Math.abs(dl) > 5000 ? ' (this PC’s clock differs)' : ''); }; const t = setInterval(tick, 1000); tick();
  if ($('#clkSync')) $('#clkSync').onclick = async e => { e.target.disabled = true; e.target.textContent = 'Checking…'; try { loadClock(await api('POST', '/api/clock/sync')); toast('Clock checked'); } catch (er) { fail(er); e.target.disabled = false; } };
  if ($('#clkSave')) $('#clkSave').onclick = async e => { e.target.disabled = true; try { const r = await api('PUT', '/api/clock', { server: $('#clkSrv').value }); toast('Saved'); loadClock({ ...k, ...r }); } catch (er) { fail(er); e.target.disabled = false; } };
}
function renderSystem(v) {
  const s = D.settings, adm = can(3);
  // 15 Dec 2026: Diagnose and Maintenance are used rarely, so they sit at the end of the page; a chip at the top says
  // how many things Diagnose found and jumps down to it.
  v.innerHTML = `<div class="pghead"><div><h1>System</h1><p>${esc(D.server.machine)} · ${esc(D.server.os)}</p></div>${can(2) ? '<div class="row"><button type="button" class="diagchip" id="diagChip" title="Go to Diagnose at the end of this page">🩺 Checking…</button></div>' : ''}</div>
  <div class="cards">
  ${soleRole() === 'signage' ? '' : `<div class="panel card" id="engineCard">${engineCard()}</div>`}
  ${cloudMode() ? '' : `<div class="panel card" id="hwCard">${hwCard()}</div>`}
  ${cloudMode() ? '<div class="panel card"><h3>Updates</h3><p class="muted" style="margin:0">Hipersign keeps this Sign Pro Cloud account up to date. New versions arrive by themselves; the screens get their new player app from here.</p></div>' : ''}
  ${adm && !cloudMode() ? '<div class="panel card" id="updCard"><h3>Updates</h3><span class="muted">Loading…</span></div>' : ''}
  ${adm ? `<div class="panel card" id="brandCard"><h3>Branding</h3><span class="muted">Loading…</span></div><div class="panel card" id="langCard"><h3>Language</h3><p class="muted" style="margin:0">Default language of the console, the wall's welcome and sharing screens, and the share pages on phones and laptops. Each person can still choose their own at the top of the console.</p>
    <div class="row"><select id="langDef" data-noi18n><option value="en">English</option><option value="ar">العربية (Arabic)</option><option value="zh">简体中文 (Chinese)</option></select><button type="button" class="btn" id="langSave">Save</button></div></div><div class="panel card" id="licCard">${licCard()}</div>` : ''}
  ${adm && !soleRole() ? '<div class="panel card" id="centralCard"><h3>Central management</h3><span class="muted">Loading…</span></div>' : ''}
  <div class="panel card" id="clockCard"><h3>Clock</h3><span class="muted">Loading…</span></div>
  ${prodOn('signage') ? `<div class="panel card"><h3>Changing live screens</h3><label class="ck"><input type="checkbox" id="liveAsk"${liveAskOn() ? ' checked' : ''}> Ask before changing what screens show</label><p class="muted small" style="margin:4px 0 0">Play now, what plays when nothing is scheduled, schedule entries, publishing a playlist, kiosk or layout that is in use, alerts, restarts and removals ask first, and most can be undone for 10 seconds. Recommended; experienced operators can turn it off. This setting is for this browser.</p></div>` : ''}
  <div class="panel card"><h3>Control server</h3><dl class="kv"><dt>Version</dt><dd>${esc(D.server.version)}</dd><dt>Data folder</dt><dd>${esc(D.server.dataDir)}</dd><dt>Console</dt><dd>${esc(location.origin)}</dd><dt>From other PCs</dt><dd>${(D.server.lan || []).map(u => `<code class="k">${esc(u)}</code>`).join(' ') || 'No network address found'}<div class="muted small" style="margin-top:4px">The browser says "Not secure" on these plain addresses. <a href="/trust" target="_blank" rel="noopener">Remove the warning</a>: trust this controller once on a PC, then use the https address.</div></dd><dt>Telnet / RS232</dt><dd>Port ${esc(String(D.settings.telnetPort ?? 23))} on the same addresses</dd></dl></div>
  ${adm ? `<form class="panel card" id="ctlf"><h3>Control systems</h3>
    <label class="f"><span>API key (header X-Api-Key)</span><div class="row"><code class="k" id="key">${esc(s.apiKey)}</code><button type="button" class="btn sm" data-act="copy" data-txt="${esc(s.apiKey)}">Copy</button><button type="button" class="btn sm" data-act="newkey">New key</button></div></label>
    <div class="g2"><label class="f"><span>Telnet port (0 = off)</span><input type="number" id="tp" value="${s.telnetPort}" min="0" max="65535"></label><label class="f"><span>Telnet password (optional)</span><input type="text" id="tw" value="${esc(s.telnetPassword || '')}" autocomplete="off"></label>
    <label class="f"><span>RS232 port (empty = off)</span><input type="text" id="sp" value="${esc(s.serialPort || '')}" placeholder="COM1"></label><label class="f"><span>Baud rate</span><select id="sb">${[9600, 19200, 38400, 57600, 115200].map(b => `<option${b === s.serialBaud ? ' selected' : ''}>${b}</option>`).join('')}</select></label></div>
    <div class="row"><button class="btn pri">Save</button><span class="muted">Port changes apply after the server restarts.</span></div></form>
  ${adm && D.control ? `<form class="panel card" id="crf"><h3>Control room</h3>${proNote('Wall ownership')}<p class="muted" style="margin:0">An operator can take control of a wall (Wall page → Take control): until they release it or hand it over, others cannot change what is on it. Emergency messages, schedules and alarms always go through.</p>
    <div class="g2"><label class="f"><span>Release a taken wall after, minutes without use (0 = never)</span><input type="number" id="crI" value="${D.control.idleMin}" min="0" max="1440"></label>
    <label class="f"><span>Who can take over a wall someone controls</span><select id="crT">${[['admins', 'Administrators only'], ['higher', 'Administrators, or a higher role'], ['anyone', 'Anyone who may use the wall']].map(([k, l]) => `<option value="${k}"${D.control.takeover === k ? ' selected' : ''}>${l}</option>`).join('')}</select></label>
    <label class="f"><span>Computer windows (VNC, RDP, web pages): one person at a time, seconds after their last input (0 = off)</span><input type="number" id="crK" value="${D.control.kvmLockSec}" min="0" max="3600"></label></div>
    <label class="ck"><input type="checkbox" id="crC"${D.control.controlSystems ? ' checked' : ''}>Telnet, RS232 and the API key also wait while someone controls a wall</label>
    <div class="row"><button class="btn pri">Save</button></div>
    <h3 style="margin-top:14px">Operator PCs</h3>${addonNote('operatorPcs')}<p class="muted" style="margin:0">With the Hipersign Operator app, an operator pushes the mouse past an edge of their screens and carries on across the wall, to work in its computer windows. <a href="/app/operator.exe">Download the Operator app</a> (Windows) and sign in with the operator's own account.</p>
    <div id="opList" class="muted small">Loading…</div></form>` : ''}
  <div class="panel card"><h3>Backup and restore</h3><p class="muted" style="margin:0">Sources, layouts, schedules, the wall and settings in one file. Users are not included.</p><div class="row"><a class="btn" href="/api/backup">Download backup</a><label class="btn" for="imp">Restore from file</label><input type="file" id="imp" accept=".json,application/json" hidden></div></div>` : ''}</div>
  ${adm && s.alerts ? (() => { const a = s.alerts; return `<form class="panel card" id="alf" style="margin-top:16px"><h3>Alerts</h3><p class="muted" style="margin:0">Email or a webhook (Teams, Slack, your helpdesk) when something on the wall stops working, and again when it is back.</p>
  <div class="g2"><label class="f"><span>Send email to (comma between addresses)</span><input type="text" id="aTo" value="${esc(a.to)}" placeholder="support@hipersign.com"></label><label class="f"><span>Webhook address (optional)</span><input type="url" id="aWh" value="${esc(a.webhook)}" placeholder="https://…"></label>
  <label class="f"><span>Mail server</span><input type="text" id="aH" value="${esc(a.smtpHost)}" placeholder="smtp.office365.com"></label><label class="f"><span>Port</span><input type="number" id="aP" value="${a.smtpPort || 587}"></label>
  <label class="f"><span>Mail account</span><input type="text" id="aU" value="${esc(a.smtpUser)}" autocomplete="off"></label><label class="f"><span>Password${a.hasSecret ? ' (leave empty to keep)' : ''}</span><input type="password" id="aW" autocomplete="new-password"></label>
  <label class="f"><span>Sender address (optional)</span><input type="text" id="aF" value="${esc(a.from)}"></label><label class="f"><span>Alert after a problem lasts, seconds</span><input type="number" id="aD" min="10" max="3600" value="${a.delaySec}"></label></div>
  <div class="row" style="flex-wrap:wrap;gap:6px 18px"><label class="ck"><input type="checkbox" id="aT"${a.smtpTls ? ' checked' : ''}>Encrypted mail (TLS)</label><label class="ck"><input type="checkbox" id="aS"${a.sources ? ' checked' : ''}>Inputs and streams on the wall</label><label class="ck"><input type="checkbox" id="aE"${a.engine ? ' checked' : ''}>Wall engine</label><label class="ck"><input type="checkbox" id="aC"${a.screens ? ' checked' : ''}>Screens that stop answering</label><label class="ck"><input type="checkbox" id="aHw"${a.hardware ? ' checked' : ''}>Hardware limits below</label><label class="ck"><input type="checkbox" id="aDi"${a.displays !== false ? ' checked' : ''}>A display output disconnected</label></div>
  <div class="g2 lims"><label class="f"><span>Processor hotter than, °C</span><input type="number" id="lCt" min="0" max="120" value="${a.cpuTemp}"></label><label class="f"><span>Graphics card hotter than, °C</span><input type="number" id="lGt" min="0" max="120" value="${a.gpuTemp}"></label>
  <label class="f"><span>Memory use above, %</span><input type="number" id="lMe" min="0" max="100" value="${a.memory}"></label><label class="f"><span>Disk free space below, %</span><input type="number" id="lDf" min="0" max="90" value="${a.diskFree}"></label>
  <label class="f"><span>Processor load above, % (0 = off)</span><input type="number" id="lCl" min="0" max="100" value="${a.cpuLoad}"></label>
  <label class="f"><span>Camera or stream picture frozen for, seconds (0 = off)</span><input type="number" id="lFz" min="0" max="3600" value="${a.frozenSec || 0}"></label><label class="f"><span>Picture black for, seconds (0 = off)</span><input type="number" id="lBk" min="0" max="3600" value="${a.blackSec || 0}"></label></div>
  <div class="row"><button class="btn pri">Save</button><button type="button" class="btn" data-act="altest">Send a test alert</button></div></form>`; })() : ''}
  ${adm && s.snmp ? (() => { const n = s.snmp; return `<form class="panel card" id="snf" style="margin-top:16px"><h3>SNMP monitoring <span class="pill" id="snSt">${n.on ? '…' : 'Off'}</span></h3><p class="muted" style="margin:0">Lets network monitoring (PRTG, Zabbix, Nagios, SolarWinds, LibreNMS) read the controller's status, hardware, sources and screens, and receive a trap when an alert starts or clears. Read-only, SNMP v1 and v2c.</p>
  <label class="ck"><input type="checkbox" id="snOn"${n.on ? ' checked' : ''}>Answer SNMP</label>
  <div class="g2"><label class="f"><span>Community (like a password)</span><input type="text" id="snC" value="${esc(n.community)}" autocomplete="off"></label><label class="f"><span>UDP port</span><input type="number" id="snP" min="1" max="65535" value="${n.port}"></label>
  <label class="f"><span>Send traps to (optional)</span><input type="text" id="snT" value="${esc(n.trapHost)}" placeholder="192.168.1.10 or nms.local:162"></label><label class="f"><span>Location</span><input type="text" id="snL" value="${esc(n.location)}" placeholder="Control room, 2nd floor"></label>
  <label class="f"><span>Contact</span><input type="text" id="snK" value="${esc(n.contact)}" placeholder="it@customer.com"></label></div>
  <p class="muted" style="margin:0;font-size:12.5px">Wall Pro objects are under ${esc(n.enterprise)}. Load <a href="/sdk/HIPERSIGN-WALLPRO-MIB.txt" download>HIPERSIGN-WALLPRO-MIB</a> into the monitoring tool. ${n.community === 'public' ? '<b>Change the community from "public".</b> ' : ''}If Windows' own SNMP service is installed, use another port.</p>
  <div class="row"><button class="btn pri">Save</button><button type="button" class="btn" data-act="traptest">Send a test trap</button></div></form>`; })() : ''}
  <h2 class="syssec" id="diagSec">Diagnose and maintenance</h2>
  ${can(2) ? '<div class="panel card" id="diagCard" style="margin-bottom:14px"><h3>🩺 Diagnose</h3><span class="muted">Checking…</span></div>' : ''}
  ${soleRole() ? '' : `<div class="cards"><div class="panel card" id="mtCard">${mtCard()}</div></div>`}`;
  // 15 Dec 2026: a Sign Pro server has no wall to control; in Hipersign's cloud the server's own branding and SNMP are Hipersign's.
  if (soleRole() === 'signage') ['#ctlf', '#crf'].forEach(x => { const el = $(x); if (el) el.remove(); });
  if (cloudMode()) ['#brandCard', '#snf'].forEach(x => { const el = $(x); if (el) el.remove(); });
  const chip = $('#diagChip'); if (chip) chip.onclick = () => { const c = $('#diagCard'); if (c) { c.scrollIntoView({ block: 'start', behavior: 'smooth' }); c.classList.remove('gsflash'); void c.offsetWidth; c.classList.add('gsflash'); } };
  if (adm) { loadCentral(); loadLicence(); loadUpdates(); }
  if ($('#brandCard')) loadBrand();
  if ($('#clockCard')) loadClock();
  if ($('#liveAsk')) $('#liveAsk').onchange = e => { try { localStorage.setItem('hsLiveAsk', e.target.checked ? '1' : '0'); } catch (er) { } toast(e.target.checked ? 'Changes to live screens ask first' : 'Changes to live screens no longer ask'); };
  if ($('#langDef')) {
    fetch('/api/language').then(r => r.json()).then(j => { $('#langDef').value = j.lang || 'en'; }).catch(() => { });
    $('#langSave').onclick = async () => { await api('PUT', '/api/language', { lang: $('#langDef').value }); toast('Saved'); };
  }
  loadHealth(); clearInterval(snapTimer); snapTimer = setInterval(loadHealth, 10000);
  const snf = $('#snf');
  if (snf) snf.onsubmit = async e => { e.preventDefault(); try { await api('PUT', '/api/snmp', { on: $('#snOn').checked, community: $('#snC').value, port: +$('#snP').value, trapHost: $('#snT').value, location: $('#snL').value, contact: $('#snK').value }); toast('SNMP settings saved'); setTimeout(loadHealth, 2500); } catch (err) { fail(err); } };
  const f = $('#ctlf');
  if ($('#opList')) api('GET', '/api/operators').then(r => { const el = $('#opList'); if (!el) return; el.innerHTML = r.pcs.length ? `<table class="stack" style="margin-top:6px"><tbody>${r.pcs.map(p => `<tr><td><span style="display:inline-block;width:10px;height:10px;border-radius:50%;background:${esc(p.color)}"></span> <b>${esc(p.machine || 'PC')}</b></td><td>${esc(p.user)}</td><td>${esc((D.walls || []).find(w => w.id === p.wall)?.name || p.wall)} · past the ${esc(p.edge)} edge</td><td>${p.onWall ? '<span class="pill warn">Mouse on the wall</span>' : '<span class="pill">Connected</span>'}</td></tr>`).join('')}</tbody></table>` : 'No operator PCs connected.'; }).catch(() => { });
  const crf = $('#crf'); if (crf) crf.onsubmit = async e => { e.preventDefault(); try { await api('PUT', '/api/settings', { ownIdleMin: +$('#crI').value, ownTakeover: $('#crT').value, kvmLockSec: +$('#crK').value, ownControlSystems: $('#crC').checked }); toast('Saved'); } catch (err) { fail(err); } };
  if (f) f.onsubmit = async e => { e.preventDefault(); try { const r = await api('PUT', '/api/settings', { telnetPort: +$('#tp').value, telnetPassword: $('#tw').value, serialPort: $('#sp').value, serialBaud: +$('#sb').value }); toast(r.restartNeeded ? 'Saved. Restart the controller to apply port changes.' : 'Saved'); } catch (err) { fail(err); } };
  const alf = $('#alf');
  if (alf) alf.onsubmit = async e => { e.preventDefault(); try { await api('PUT', '/api/alerts', { to: $('#aTo').value, webhook: $('#aWh').value, smtpHost: $('#aH').value, smtpPort: +$('#aP').value, smtpUser: $('#aU').value, secret: $('#aW').value || null, from: $('#aF').value, delaySec: +$('#aD').value, smtpTls: $('#aT').checked, sources: $('#aS').checked, engine: $('#aE').checked, screens: $('#aC').checked,
    hardware: $('#aHw').checked, displays: $('#aDi').checked, frozenSec: +$('#lFz').value || 0, blackSec: +$('#lBk').value || 0, cpuTemp: +$('#lCt').value, gpuTemp: +$('#lGt').value, memory: +$('#lMe').value, diskFree: +$('#lDf').value, cpuLoad: +$('#lCl').value }); toast('Alert settings saved'); } catch (err) { fail(err); } };
  const imp = $('#imp');
  if (imp) imp.onchange = async () => {
    const file = imp.files[0]; if (!file) return;
    try { const doc = JSON.parse(await file.text()); await api('POST', '/api/restore', doc); toast('Configuration restored'); } catch (err) { fail(err.message.includes('JSON') ? new Error('That file is not a Wall Pro backup') : err); }
    imp.value = '';
  };
  if ($('#diagCard')) { if (DIAG && !DIAG.error && Date.now() - new Date(DIAG.at) < 60000) diagDraw(); else diagLoad(); }
  mtWire();
}

// ---------- API & control ----------
async function runApi(cmd) {
  cmd = cmd.trim(); if (!cmd) return;
  U.apiOut.push({ k: 'in', t: '> ' + cmd });
  try { const r = await api('POST', '/api/command', { cmd }); (r.reply || '').split('\n').forEach(l => U.apiOut.push({ k: l.startsWith('ERR') ? 'err' : l.startsWith('OK') ? 'ok' : '', t: l })); }
  catch (e) { U.apiOut.push({ k: 'err', t: e.message }); }
  renderTerm();
}
function renderTerm() { const t = $('#term'); if (!t) return; t.innerHTML = U.apiOut.slice(-300).map(o => `<div class="${o.k}">${esc(o.t)}</div>`).join(''); t.scrollTop = t.scrollHeight; }
function renderApi(v) {
  if (!U.apiOut.length) U.apiOut.push({ k: '', t: 'Hipersign Pro Suite command console. Type HELP.' });
  const host = location.hostname, tp = D.settings.telnetPort, key = can(3) ? D.settings.apiKey : '<API key from the System page>';
  const REF = [
    ['Recall a layout', `curl -X POST http://${location.host}/api/recall -H "X-Api-Key: ${key}" -H "Content-Type: application/json" -d "{\\"layout\\":\\"${lay(D.onWall)?.name || 'Operations'}\\"}"`, `LAYOUT RECALL "${lay(D.onWall)?.name || 'Operations'}"`, `LAYOUT RECALL "${lay(D.onWall)?.name || ''}"`],
    ['Run any command', `curl -X POST http://${location.host}/api/command -H "X-Api-Key: ${key}" -H "Content-Type: application/json" -d "{\\"cmd\\":\\"STATUS?\\"}"`, 'STATUS?', 'STATUS?'],
    ['Add a source to display 2', '', `WINDOW ADD ${D.sources[0]?.id || 'id'} DISPLAY 2`, `WINDOW ADD ${D.sources[0]?.id || 'id'} DISPLAY 2`],
    ['List layouts', '', 'LAYOUT LIST', 'LAYOUT LIST'],
    ['Set the wall volume', `curl -X PUT http://${location.host}/api/audio -H "X-Api-Key: ${key}" -H "Content-Type: application/json" -d "{\\"volume\\":60}"`, 'AUDIO VOLUME 60', 'AUDIO VOLUME 60'],
    ['Mute the wall', '', 'AUDIO MUTE', 'AUDIO MUTE']];
  v.innerHTML = `<div class="pghead"><div><h1>API and control</h1><p>The same commands work here, over Telnet ${tp ? `(${esc(host)} port ${tp})` : '(off)'}, over RS232 ${D.settings.serialPort ? '(' + esc(D.settings.serialPort) + ')' : '(off)'} and over HTTP with the API key.</p></div></div>
  <div class="two"><div><div class="term" id="term" aria-live="polite"></div><form class="cmd" id="cmdf"><input type="text" id="cmdi" placeholder="Type a command, e.g. STATUS?" aria-label="Command" autocomplete="off"><button class="btn pri">Run</button></form></div>
  <div class="ref">${REF.map(([t, rest, tel, run]) => `<div class="it"><b>${t}</b>${rest ? `<code>${esc(rest)}</code>` : ''}<code>${esc(tel)}</code><div class="row"><button class="btn sm" data-act="apirun" data-txt="${esc(run)}">Run here</button>${rest ? `<button class="btn sm" data-act="copy" data-txt="${esc(rest)}">Copy HTTP</button>` : ''}<button class="btn sm" data-act="copy" data-txt="${esc(tel)}">Copy command</button></div></div>`).join('')}</div></div>`;
  v.insertAdjacentHTML('beforeend', `<div class="panel card devkit" style="margin-top:16px"><h3>Developer kit</h3>
    <p class="muted" style="margin:0">For integrators and in-house developers: the full HTTP API, ready-made clients and the SNMP MIB.</p>
    <div class="row" style="flex-wrap:wrap"><a class="btn pri" href="/api.html" target="_blank" rel="noopener">API reference</a><a class="btn" href="/api/openapi.json" download="wallpro-openapi.json">OpenAPI file</a>
    <a class="btn" href="/sdk/wallpro.py" download>Python client</a><a class="btn" href="/sdk/wallpro.js" download>JavaScript client</a><a class="btn" href="/sdk/WallProClient.cs" download>C# client</a><a class="btn" href="/sdk/HIPERSIGN-WALLPRO-MIB.txt" download>SNMP MIB</a></div>
    <code class="blk">from wallpro import WallPro\nwall = WallPro("${esc(location.hostname)}", api_key="${can(3) ? esc(D.settings.apiKey) : '&lt;API key&gt;'}")\nwall.recall("${esc(lay(D.onWall)?.name || 'Operations')}")\nprint(wall.health()["status"])</code></div>`);
  renderTerm();
  $('#cmdf').onsubmit = e => { e.preventDefault(); runApi($('#cmdi').value); $('#cmdi').value = ''; };
  if (can(3)) whPanel(v);
}
// ---------- 18 Dec 2026 (R3): outgoing webhooks ----------
const WH_EV = { 'screen.offline': 'A screen goes offline', 'screen.online': 'A screen is back online', 'alert.started': 'An alert starts on the screens', 'alert.ended': 'An alert ends',
  'proof_of_play.ready': 'Yesterday\'s proof of play is ready (each morning)', 'content.published': 'A playlist is saved' };
async function whPanel(v) {
  let w; try { w = await api('GET', '/api/webhooks'); } catch (e) { return; }
  let box = v.querySelector('#whp'); if (!box) { box = document.createElement('div'); box.id = 'whp'; box.className = 'panel card'; box.style.marginTop = '16px'; v.append(box); }
  const subName = id => (w.hooks.find(h => h.id === id) || {}).name || id;
  box.innerHTML = `<h3>Webhooks</h3><p class="muted" style="margin:0">Tell another system (your ERP, helpdesk, Slack or Teams through Zapier or Power Automate) when something happens. Each call is a signed JSON POST; see <a href="/api.html#webhooks" target="_blank">how to check the signature</a>.</p>
    ${w.hooks.length ? `<table class="stack"><thead><tr><th>Name</th><th>Address</th><th>Events</th><th></th></tr></thead><tbody>${w.hooks.map(h => `<tr><td><b>${esc(h.name)}</b>${h.on ? '' : ' <span class="pill off">Off</span>'}</td><td class="small" style="word-break:break-all">${esc(h.url)}</td><td class="small">${h.events.includes('*') ? 'All events' : h.events.map(e => esc(WH_EV[e] || e)).join('<br>')}</td>
      <td class="acts"><button class="btn sm" data-wh="test" data-id="${esc(h.id)}">Send a test</button><button class="btn sm" data-wh="edit" data-id="${esc(h.id)}">Edit</button><button class="btn sm" data-wh="del" data-id="${esc(h.id)}">Delete</button></td></tr>`).join('')}</tbody></table>` : '<p class="muted small">No webhooks yet.</p>'}
    <div class="row"><button class="btn" data-wh="add">Add a webhook</button><button class="btn" data-wh="reload">Refresh</button></div>
    ${w.recent.length ? `<h4 style="margin:8px 0 4px">Recent calls</h4><div class="glist">${w.recent.slice(0, 12).map(d => `<div class="row small"><span>${d.status >= 200 && d.status < 300 ? '✅' : '⚠'} <b>${esc(d.event)}</b> → ${esc(subName(d.sub))}</span><span class="sp"></span><span class="muted">${esc(d.result)}${d.tries > 1 ? ` · ${d.tries} tries` : ''} · ${esc(fmtTime(d.at))}</span></div>`).join('')}</div>` : ''}`;
  box.querySelectorAll('[data-wh]').forEach(b => b.onclick = async () => {
    const k = b.dataset.wh, h = w.hooks.find(x => x.id === b.dataset.id);
    try {
      if (k === 'reload') return whPanel(v);
      if (k === 'test') { await api('POST', `/api/webhooks/${encodeURIComponent(h.id)}/test`); toast('Test sent; see Recent calls in a few seconds'); setTimeout(() => whPanel(v), 2500); return; }
      if (k === 'del') { if (!(await askBox(`Delete the webhook ${h.name}?`, '', 'Delete', 'Cancel', true))) return; await api('DELETE', `/api/webhooks/${encodeURIComponent(h.id)}`); return whPanel(v); }
      whEdit(h, w.events, () => whPanel(v));
    } catch (e) { fail(e); }
  });
}
function whEdit(h, events, done) {
  const ev = h ? h.events : ['screen.offline', 'screen.online', 'alert.started', 'alert.ended'];
  modal(h ? 'Edit webhook' : 'Add a webhook', `<div class="g2"><label class="f"><span>Name</span><input type="text" id="whN" value="${esc(h?.name || '')}" placeholder="Helpdesk"></label><label class="f"><span>Address (https://…)</span><input type="url" id="whU" value="${esc(h?.url || '')}" placeholder="https://hooks.zapier.com/…"></label></div>
    <div class="f"><span>Send when</span>${events.map(e => `<label class="ck"><input type="checkbox" class="whE" value="${e}"${ev.includes('*') || ev.includes(e) ? ' checked' : ''}> ${esc(WH_EV[e] || e)}</label>`).join('')}</div>
    ${h ? `<label class="ck"><input type="checkbox" id="whO"${h.on ? ' checked' : ''}> On</label><label class="ck"><input type="checkbox" id="whS"> Make a new signing secret (the old one stops working)</label>` : ''}`,
    async () => {
      const r = await api('POST', '/api/webhooks', { id: h?.id, name: $('#whN').value.trim(), url: $('#whU').value.trim(), events: $$('.whE').filter(x => x.checked).map(x => x.value), on: h ? $('#whO').checked : true, newSecret: h ? $('#whS').checked : false });
      if (r.secret) setTimeout(() => modal('Signing secret', `<p style="margin:0">Keep this secret in the receiving system to check that calls come from this console. It is shown only now.</p><code class="blk" style="user-select:all">${esc(r.secret)}</code>`, null, 'Close'), 50);
      done();
    }, h ? 'Save' : 'Add');
}

// ---------- soft KVM: keyboard and mouse on a VNC, RDP or web source ----------
const KVM = { open: false };
function openKvm(id) {
  const s = src(id); if (!s) return;
  closeKvm();
  const root = document.createElement('div'); root.className = 'kvm'; root.id = 'kvm';
  root.innerHTML = `<div class="kvmbar"><span class="tile sm" style="background:${TCOL[s.type]}">${TSHORT[s.type]}</span><b>${esc(s.name)}</b><span class="pill" id="kvmSt">Connecting</span><span class="muted" id="kvmHint">Click the picture, then type. Your keys and mouse go to ${esc(s.name)}.</span><span class="sp"></span>
    ${s.type === 'rdp' ? '<button class="btn sm" id="kvmCad" title="Ctrl+Alt+Del cannot be typed in a browser">Send Ctrl+Alt+Del</button>' : ''}<button class="btn sm" id="kvmWin" title="The Windows key">Win</button><button class="btn sm pri" id="kvmClose">Close</button></div>
    <div class="kvmstage" id="kvmStage" tabindex="0"><img id="kvmImg" alt="" draggable="false"><div class="kvmmsg" id="kvmMsg">Starting ${esc(s.name)}…</div></div>`;
  document.body.append(root);
  Object.assign(KVM, { open: true, id, q: [], move: null, sending: false, stop: false, size: [16, 9], url: null });
  const img = $('#kvmImg'), stage = $('#kvmStage');
  const pos = e => {  // fraction of the source picture under the pointer (the image is letterboxed with object-fit: contain)
    const r = img.getBoundingClientRect(), [w, h] = KVM.size, k = Math.min(r.width / w, r.height / h), dw = w * k, dh = h * k;
    const ox = r.left + (r.width - dw) / 2, oy = r.top + (r.height - dh) / 2;
    return { x: Math.max(0, Math.min(1, (e.clientX - ox) / dw)), y: Math.max(0, Math.min(1, (e.clientY - oy) / dh)) };
  };
  const mods = e => (e.altKey ? 1 : 0) | (e.ctrlKey ? 2 : 0) | (e.metaKey ? 4 : 0) | (e.shiftKey ? 8 : 0);
  const push = ev => { KVM.q.push(ev); flush(); };
  stage.onpointermove = e => { KVM.move = { k: 'move', ...pos(e), mods: mods(e) }; flush(); };
  stage.onpointerdown = e => { stage.focus(); e.preventDefault(); try { stage.setPointerCapture(e.pointerId); } catch (_) { } push({ k: 'down', b: [0, 1, 2][e.button] ?? 0, ...pos(e), mods: mods(e) }); };
  stage.onpointerup = e => push({ k: 'up', b: [0, 1, 2][e.button] ?? 0, ...pos(e), mods: mods(e) });
  stage.onwheel = e => { e.preventDefault(); push({ k: 'wheel', dy: e.deltaY, ...pos(e), mods: mods(e) }); };
  stage.oncontextmenu = e => e.preventDefault();
  KVM.key = e => { if (!KVM.open || document.activeElement !== stage) return; e.preventDefault(); e.stopPropagation(); push({ k: 'key', code: e.code, key: e.key, down: e.type === 'keydown', mods: mods(e) }); };
  window.addEventListener('keydown', KVM.key, true); window.addEventListener('keyup', KVM.key, true);
  const combo = codes => { codes.forEach(([code, key]) => KVM.q.push({ k: 'key', code, key, down: true })); [...codes].reverse().forEach(([code, key]) => KVM.q.push({ k: 'key', code, key, down: false })); flush(); stage.focus(); };
  $('#kvmClose').onclick = closeKvm;
  $('#kvmWin').onclick = () => combo([['MetaLeft', 'Meta']]);
  if ($('#kvmCad')) $('#kvmCad').onclick = () => combo([['ControlLeft', 'Control'], ['AltLeft', 'Alt'], ['Delete', 'Delete']]);
  stage.focus();
  pictureLoop();
}
async function flush() {
  if (KVM.sending || !KVM.open) return;
  if (KVM.move) { KVM.q.push(KVM.move); KVM.move = null; }
  if (!KVM.q.length) return;
  const events = KVM.q.splice(0, 200);
  KVM.sending = true;
  const h = $('#kvmHint'); if (h && KVM.hint0 == null) KVM.hint0 = h.textContent;
  try { await api('POST', `/api/sources/${KVM.id}/input`, { events }); if (h && h.textContent !== KVM.hint0) { h.textContent = KVM.hint0; h.classList.remove('tbad'); } }
  catch (e) { if (h) { h.textContent = e.message; h.classList.toggle('tbad', !!e.taken || /using/.test(e.message)); } }
  KVM.sending = false;
  if (KVM.q.length || KVM.move) setTimeout(flush, 25);
}
async function pictureLoop() {
  const id = KVM.id;
  while (KVM.open && KVM.id === id) {
    const t0 = performance.now();
    try {
      const w = Math.min(1920, Math.round(($('#kvmStage')?.clientWidth || 1280) * (window.devicePixelRatio || 1)));
      const r = await fetch(`/api/sources/${id}/picture?w=${w}&t=${Date.now()}`, { credentials: 'same-origin' });
      if (!KVM.open || KVM.id !== id) break;
      const st = r.headers.get('X-Source-State') || '', det = decodeURIComponent(r.headers.get('X-Source-Detail') || '');
      const sz = (r.headers.get('X-Source-Size') || '16x9').split('x').map(Number); if (sz[0] > 0 && sz[1] > 0) KVM.size = sz;
      const pill = $('#kvmSt'); pill.textContent = { playing: 'Live', connecting: 'Connecting', error: 'Error', unsupported: 'Not available' }[st] || st || 'Waiting'; pill.className = 'pill ' + (st === 'playing' ? '' : 'warn');
      $('#kvmMsg').textContent = st === 'playing' ? '' : det || 'Connecting…'; $('#kvmMsg').hidden = st === 'playing';
      if (r.status === 200) { const b = await r.blob(); const u = URL.createObjectURL(b); $('#kvmImg').src = u; if (KVM.url) URL.revokeObjectURL(KVM.url); KVM.url = u; }
      else if (!r.ok) { const j = await r.json().catch(() => ({})); $('#kvmMsg').hidden = false; $('#kvmMsg').textContent = j.error || 'No picture'; await new Promise(res => setTimeout(res, 1000)); }
    } catch (e) { await new Promise(res => setTimeout(res, 1000)); }
    // About 8 pictures a second; 20 for an operator PC (its picture is already live video, so control feels direct).
    const gap = src(id)?.type === 'sender' ? 50 : 110;
    const dt = performance.now() - t0; if (dt < gap) await new Promise(res => setTimeout(res, gap - dt));
  }
}
// ---------- 1.0 central management ----------
// On every controller (System page): join a central console, or be one.
async function loadCentral() {
  const box = $('#centralCard'); if (!box) return;
  let c; try { c = await api('GET', '/api/central'); } catch (e) { box.innerHTML = `<h3>Central management</h3><span class="muted">${esc(e.message)}</span>`; return; }
  const ago = d => d ? new Date(d).toLocaleString() : '';
  if (!setCard(box, `<h3>Central management</h3>
    <p class="muted" style="margin:0">Manage and watch every Wall Pro controller and meeting room from one console, across sites.</p>
    ${c.joined ? `<div class="note${c.connected ? '' : ' warn'}">${c.connected ? `Reporting to <b>${esc(c.name)}</b> since ${esc(ago(c.since))}` : `Not connected to <b>${esc(c.name)}</b>${c.problem ? ': ' + esc(c.problem) : ' (trying again)'}`}<br><span class="small">Site: ${esc(c.site || '')} · ${esc(c.url)}${c.pin ? ` · certificate ${esc(c.pin.slice(0, 16))}…` : ''}</span></div>
      <div class="row"><button class="btn" data-act="centralleave">Leave the central console</button></div>`
    : `<form id="cjf" style="display:grid;gap:10px"><div class="g2"><label class="f"><span>Central console address</span><input type="text" id="cjU" placeholder="192.168.10.5 or wallpro-hq.company.local"></label><label class="f"><span>Code (from its Sites page)</span><input type="text" id="cjC" placeholder="ABCD-2345" autocomplete="off" style="letter-spacing:.12em;text-transform:uppercase"></label></div>
      <label class="f"><span>Site name (optional; the code may already set it)</span><input type="text" id="cjS" placeholder="Dubai office"></label>
      <div class="row"><button class="btn pri">Join</button></div></form>`}
    <hr style="border:0;border-top:1px solid var(--line);margin:4px 0">
    ${c.centralOn ? '' : proNote('The central console')}<label class="ck"><input type="checkbox" id="ccOn"${c.centralOn ? ' checked' : ''}${proOff() && !c.centralOn ? ' disabled' : ''}><span>Use this server as the central console (adds the <b>Sites</b> page)</span></label>
    <div class="row"><input type="text" id="ccName" value="${esc(c.centralName || '')}" placeholder="Name shown to controllers" style="flex:1"><button class="btn" id="ccSave">Save</button>${c.centralOn ? '<a class="btn" href="#sites">Open Sites</a>' : ''}</div>`)) return;
  const f = $('#cjf');
  if (f) f.onsubmit = async e => { e.preventDefault(); const b = f.querySelector('button'); b.disabled = true; b.textContent = 'Joining…';
    try { const r = await api('POST', '/api/central/join', { url: $('#cjU').value.trim(), code: $('#cjC').value.trim(), site: $('#cjS').value.trim() }); toast(r.connected ? 'Joined ' + r.name : 'Joined; connecting…'); } catch (err) { fail(err); } loadCentral(); };
  $('#ccSave').onclick = async () => { try { await api('PUT', '/api/central', { on: $('#ccOn').checked, name: $('#ccName').value.trim() }); toast('Saved'); D = prep(await api('GET', '/api/state')); renderNav(); loadCentral(); } catch (e) { fail(e); } };
}

// ---------- 1.9 RoomBook: bookable rooms without their own Wall Pro PC, and their door panels ----------
let RB = null, rbT = 0, rbTick = 0;
const RB_SRC = { local: 'Wall Pro calendar', ms365: 'Microsoft 365 room mailbox', google: 'Google room calendar', ics: 'Published calendar link (read-only)', none: 'No calendar (status only)' };
const RB_EQ = [['screen', 'Screen'], ['video', 'Video call'], ['whiteboard', 'Whiteboard'], ['phone', 'Phone'], ['projector', 'Projector'], ['ac', 'Air conditioning'], ['accessible', 'Accessible']];
const RB_ST = { free: ['Available', ''], busy: ['In use', 'off'], checkin: ['Waiting for check-in', 'warn'], soon: ['Starting soon', 'warn'], off: ['No calendar', 'warn'] };
const rbTime = iso => new Date(iso).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' });
function rbSoon() { clearTimeout(rbT); rbT = setTimeout(() => { if (U.page === 'booking' && !$('#modalRoot .mask')) rbLoad(); }, 600); }
async function rbLoad() { try { RB = await api('GET', '/api/spaces'); } catch (e) { $('#rbBody') && ($('#rbBody').innerHTML = `<p class="muted">${esc(e.message)}</p>`); return; } if (U.page === 'booking') rbDraw(); }
function renderBooking(v) {
  // 10 Dec 2026: Book Pro's own pages: rooms and door panels, calendars, signage on panels, reports.
  const sec = U.bkSec || 'rooms', T = { rooms: ['Room booking', ''], calendars: ['Calendars', 'Where each room\'s meetings come from: Microsoft 365, Google, a published calendar or Wall Pro\'s own'], signage: ['Signage on door panels', 'Pictures, videos, web pages and text the door panels show when idle or beside the booking view'], reports: ['Reports', 'How the rooms were booked and used'] }[sec] || ['Room booking', ''];
  v.innerHTML = `<div class="pghead"><div><h1>${esc(T[0])}</h1><p id="rbSub">${esc(T[1] || 'Hipersign RoomBook: door panels for every meeting room, including rooms without a Wall Pro PC.')}</p></div>
    <div class="row">${sec === 'rooms' ? `<button class="btn" data-rb="pair">Pair a door panel</button><button class="btn pri" data-rb="add">Add a room</button>` : sec === 'calendars' && can(3) ? '<button class="btn pri" data-rb="accounts">Calendar accounts</button>' : ''}</div></div>
    <div id="rbBody"><p class="muted">Loading…</p></div>`;
  v.onclick = rbClick;
  clearInterval(rbTick); rbTick = setInterval(() => { if (U.page !== 'booking') return clearInterval(rbTick); if (U.bkSec === 'rooms' || U.bkSec === 'calendars') rbSoon(); }, 30000);
  if (sec === 'signage') { $('#rbBody').innerHTML = '<div class="panel card" id="dsCard"><div id="dsBody"><span class="muted">Loading…</span></div></div>'; dsLoad(); return; }
  if (sec === 'reports') { rpLoad(); return; }
  if (RB) rbDraw(); rbLoad();
}
async function rpLoad(days) {
  U.rpDays = days || U.rpDays || 30;
  let R; try { R = await api('GET', '/api/booking/report?days=' + U.rpDays); } catch (e) { $('#rbBody').textContent = e.message; return; }
  const b = $('#rbBody'); if (!b) return;
  const tot = k => R.rooms.reduce((a, r) => a + r[k], 0), max = Math.max(1, ...R.perDay.map(d => d.booked));
  const tile = (n, l, h) => `<div class="kpi panel"><b>${n}</b><span>${l}</span>${h ? `<small class="muted">${h}</small>` : ''}</div>`;
  const noShow = tot('booked') + tot('checkedIn') ? Math.round(tot('released') * 100 / Math.max(1, tot('released') + tot('checkedIn'))) : 0;
  b.innerHTML = `<div class="row" style="margin-bottom:12px"><div class="seg2">${[7, 30, 90].map(d => `<button class="${U.rpDays === d ? 'on' : ''}" data-rpd="${d}">${d} days</button>`).join('')}</div></div>
    <div class="kpis">${tile(tot('booked'), 'Booked at the door')}${tile(tot('checkedIn'), 'Check-ins')}${tile(tot('released'), 'Given back (no-shows)', noShow ? noShow + ' % of meetings needing check-in' : '')}${tile(tot('extended'), 'Extended')}${tile(tot('endedEarly'), 'Ended early')}</div>
    <div class="panel card" style="margin-top:14px"><h3>Booked at the door, per day</h3>${R.perDay.length ? `<div class="bars">${R.perDay.map(d => `<div class="bar" title="${esc(d.day)}: ${d.booked}"><i style="height:${d.booked / max * 100}%"></i><span>${esc(d.day.slice(5))}</span></div>`).join('')}</div>` : '<p class="muted" style="margin:0">No bookings at the door in this period.</p>'}</div>
    <div class="panel scroll" style="margin-top:14px"><table><thead><tr><th>Room</th><th>Booked at the door</th><th>Check-ins</th><th>Given back</th><th>Extended</th><th>Ended early</th></tr></thead><tbody>${R.rooms.map(r => `<tr><td><b>${esc(r.room)}</b></td><td>${r.booked}</td><td>${r.checkedIn}</td><td>${r.released}</td><td>${r.extended}</td><td>${r.endedEarly}</td></tr>`).join('') || '<tr><td colspan="6" class="muted">No rooms yet.</td></tr>'}</tbody></table></div>
    <p class="muted small">From the event log. Meetings booked in Outlook or Google are counted when they are checked in, extended, ended early or given back at the door.</p>`;
  $$('[data-rpd]').forEach(x => x.onclick = () => rpLoad(+x.dataset.rpd));
}
function rbDraw() {
  const b = $('#rbBody'); if (!b || !RB || !['rooms', 'calendars'].includes(U.bkSec || 'rooms')) return;
  const L = RB.licence || {}, sp = RB.spaces || [];
  $('#rbSub').innerHTML = `${sp.length} room${sp.length === 1 ? '' : 's'} · ${esc(L.message || '')}${L.allowed > 0 ? ` (${L.used} in use)` : ''}`;
  const panels = sp.flatMap(s => s.panels.map(p => ({ ...p, room: s.name, space: s.id })));
  if (U.bkSec === 'calendars') {
    $('#rbSub').textContent = 'Where each room\'s meetings come from. Microsoft 365 and Google use the accounts under Calendar accounts; change a room\'s calendar with Edit.';
    b.innerHTML = `<div class="panel scroll"><table class="stack"><thead><tr><th>Room</th><th>Calendar</th><th>Mailbox or calendar</th><th>Status</th><th></th></tr></thead><tbody>${sp.map(s => `<tr><td><b>${esc(s.name)}</b></td><td>${esc(RB_SRC[s.source] || s.source)}</td><td class="muted">${esc(s.source === 'ms365' ? s.mailbox || '' : s.source === 'google' ? s.googleId || '' : s.source === 'ics' ? 'Published calendar' : 'Bookings kept by Wall Pro')}</td>
      <td>${s.error ? `<span class="pill bad">${esc(s.error)}</span>` : '<span class="pill">OK</span>'}</td><td class="acts"><button class="btn sm" data-rb="test" data-id="${esc(s.id)}">Check calendar</button> <button class="btn sm" data-rb="edit" data-id="${esc(s.id)}">Edit</button></td></tr>`).join('') || '<tr><td colspan="5" class="muted">No rooms yet: add them under Rooms & door panels.</td></tr>'}</tbody></table></div>
      <p class="muted small">This controller's own meeting room has its calendar under Meet Pro → Calendar.</p>`;
    return;
  }
  b.innerHTML = `<div class="panel scroll"><table class="stack"><thead><tr><th>Room</th><th>Where</th><th>Seats</th><th>Calendar</th><th>Now</th><th>Door panels</th><th></th></tr></thead><tbody>${sp.map(s => {
      const st = RB_ST[s.state] || RB_ST.off;
      const now = s.now ? `${esc(s.now.title)} · until ${rbTime(s.now.end)}` : s.next ? `Next ${rbTime(s.next.start)}: ${esc(s.next.title)}` : 'Free all day';
      const on = s.panels.filter(p => p.online).length;
      return `<tr><td><b>${esc(s.name)}</b>${s.equipment.length ? `<div class="muted small">${esc(s.equipment.map(e => (RB_EQ.find(x => x[0] === e) || [e, e])[1]).join(', '))}</div>` : ''}</td>
        <td>${esc([s.floor, s.site].filter(Boolean).join(' · ') || '–')}</td><td>${s.capacity || '–'}</td>
        <td>${esc(RB_SRC[s.source] || s.source)}${s.mailbox && s.source === 'ms365' ? `<div class="muted small">${esc(s.mailbox)}</div>` : ''}${s.error ? `<div class="small" style="color:var(--bad)">${esc(s.error)}</div>` : ''}</td>
        <td><span class="pill ${st[1]}">${st[0]}</span><div class="muted small">${now}</div></td>
        <td>${s.panels.length ? `${on}/${s.panels.length} online` : '<span class="muted">None</span>'}</td>
        <td class="acts"><button class="btn sm" data-rb="pairto" data-id="${esc(s.id)}">Pair panel</button> <button class="btn sm" data-rb="test" data-id="${esc(s.id)}">Check calendar</button> <button class="btn sm" data-rb="edit" data-id="${esc(s.id)}">Edit</button> <button class="btn sm dan" data-rb="del" data-id="${esc(s.id)}">Remove</button></td></tr>`;
    }).join('') || '<tr><td colspan="7" class="muted">No rooms yet. Add each meeting room that should have a door panel. This controller\'s own meeting room is on the Meeting room page.</td></tr>'}</tbody></table></div>
  <div class="sec"><h2>Door panels</h2><div class="panel scroll"><table class="stack"><thead><tr><th>Panel</th><th>Room</th><th>Status</th><th>App</th><th>Device</th><th>LED bar</th><th></th></tr></thead><tbody>${panels.map(p => `<tr>
      <td><b>${esc(p.name)}</b></td><td>${esc(p.room)}</td><td><span class="pill ${p.online ? '' : 'off'}">${p.online ? 'Online' : 'Offline'}</span><div class="muted small">${p.online ? '' : 'Last seen ' + fAgo(p.lastSeen)}</div></td>
      <td>${esc(p.app || '–')}</td><td>${esc([p.device, p.os].filter(Boolean).join(' · ') || '–')}</td><td>${esc(p.led || '–')}</td>
      <td class="acts"><button class="btn sm" data-rb="pedit" data-id="${esc(p.id)}">Edit</button> <button class="btn sm dan" data-rb="pdel" data-id="${esc(p.id)}">Remove</button></td></tr>`).join('') || '<tr><td colspan="7" class="muted">No door panels paired yet.</td></tr>'}</tbody></table></div></div>
  <div class="sec"><h2>Setting up a door panel</h2><div class="panel card"><ol style="margin:0;padding-inline-start:20px;display:grid;gap:6px">
    <li><b>Any Android 8 or later device</b> (tablet or commercial PoE panel): install <b>RoomBook Panel</b> from <a href="/app/roombook-panel.apk">${esc(location.host)}/app/roombook-panel.apk</a>${RB.app?.available ? ` (version ${esc(RB.app.versionName || '')})` : ' <span class="muted">(not included with this server yet)</span>'}, open it and type this server's address: <b>${esc(location.hostname)}:${esc(location.port || (location.protocol === 'https:' ? '443' : '80'))}</b>.</li>
    <li><b>Any other tablet or screen</b> with a browser: open <b>${esc(location.origin)}/door</b> in full screen.</li>
    <li>The panel shows a six-digit code. Press <b>Pair panel</b> on its room above and type the code.</li>
    <li>For a locked kiosk, choose RoomBook Panel as the device's <b>Home app</b> when Android asks. Panels with an LED bar light it in the room's colour; the colour always shows round the screen's edge too.</li>
    <li>Panel settings (reload, unpair, LED test): tap the clock five times and type the panel PIN set on the Meeting room page.</li></ol></div></div>`;
}
// 10 Dec 2026 (notes 14, 15): the playlist door panels play when idle or beside the booking view (each panel's display
// mode is set with Edit in the list above).
let DSL = null;
async function dsLoad() {
  if (!DSL) { try { DSL = (await api('GET', '/api/booking/signage')).items || []; } catch (e) { $('#dsBody').textContent = e.message; return; } }
  dsDraw();
}
function dsDraw() {
  const b = $('#dsBody'); if (!b) return;
  const kinds = Object.entries(SG_KIND).filter(([k]) => k !== 'info');
  b.innerHTML = `<p class="muted" style="margin:0">Pictures, videos, web pages and text that door panels show. For each panel choose (Edit) <b>Booking only</b>, <b>Signage when idle</b> (after a few minutes with nobody at the door while the room is free; a touch brings the booking back) or <b>Split screen</b> (signage and booking side by side). The room's status colour and LED bar stay on either way.</p>
    <div class="scroll"><table class="sgt"><thead><tr><th>#</th><th>Slide</th><th>Shows</th><th>Time</th><th></th></tr></thead><tbody id="dsRows"></tbody></table></div>
    <div class="row"><label class="btn sm pri" for="dsUp">Upload pictures or videos…</label><input type="file" id="dsUp" accept="video/*,image/*" multiple hidden>${kinds.map(([k, l]) => `<button type="button" class="btn sm" data-dsadd="${k}">+ ${l}</button>`).join('')}<span class="sp"></span><button class="btn pri" id="dsSave">Save</button></div>
    <p class="muted small" style="margin:0">Uploaded files go to the Media library and are added as slides here. Press Save to send the playlist to the panels.</p>`;
  const draw = () => {
    const keep = SGL; SGL = DSL;
    $('#dsRows').innerHTML = DSL.map((it, i) => sgRow(it, i, true)).join('') || '<tr><td colspan="5" class="muted">No slides yet: add pictures, videos, web pages or text below (upload pictures and videos on the Sources page).</td></tr>';
    SGL = keep;
    $$('#dsRows [data-f]').forEach(el => el.onchange = el.oninput = () => { const it = DSL[+el.closest('tr').dataset.i]; it[el.dataset.f] = el.dataset.f === 'secs' ? +el.value : el.value; if (el.dataset.f === 'src') draw(); });
    $$('#dsRows [data-sg]').forEach(bt => bt.onclick = () => { const i = +bt.closest('tr').dataset.i, a = bt.dataset.sg;
      if (a === 'del') DSL.splice(i, 1); else { const j = a === 'up' ? i - 1 : i + 1; [DSL[i], DSL[j]] = [DSL[j], DSL[i]]; } draw(); });
  };
  draw();
  $$('[data-dsadd]').forEach(bt => bt.onclick = () => { DSL.push({ id: '', kind: bt.dataset.dsadd, secs: bt.dataset.dsadd === 'web' ? 30 : 10 }); draw(); });
  // 10 Dec 2026: upload straight from here (the files also land in the Media library) and add each as a slide.
  $('#dsUp').onchange = async () => {
    const up = $('#dsUp'); let box = $('#uplFloat'); if (!box) { box = document.createElement('div'); box.id = 'uplFloat'; document.body.appendChild(box); }
    for (const f of [...up.files]) {
      const fd = new FormData(); fd.append('file', f); fd.append('name', f.name.replace(/\.[^.]+$/, ''));
      try { const s0 = await uploadWithProgress('/api/media', fd, box, 'Uploading ' + f.name); D.sources.push(s0); DSL.push({ id: '', kind: 'source', src: s0.id, secs: s0.type === 'media' ? 0 : 10 }); draw(); toast(s0.name + ' added: press Save'); }
      catch (e) { fail(e); }
    }
    up.value = '';
  };
  $('#dsSave').onclick = async () => { try { DSL = (await api('PUT', '/api/booking/signage', { items: DSL })).items; toast('Door panel signage saved'); dsDraw(); } catch (e) { fail(e); } };
}
function rbRoomForm(s) {
  s = s || { name: '', site: '', floor: '', capacity: 0, equipment: [], source: 'local', mailbox: '', googleId: '', showTitles: true, allowBook: true, checkInMin: 0 };
  const sites = [...new Set((RB.spaces || []).map(x => x.site).filter(Boolean))];
  return `<div class="g2"><label class="f"><span>Room name</span><input type="text" id="rN" maxlength="60" value="${esc(s.name)}" required></label><label class="f"><span>Seats</span><input type="number" id="rC" min="0" max="2000" value="${s.capacity || ''}"></label></div>
    <div class="g2"><label class="f"><span>Site or building</span><input type="text" id="rS" maxlength="60" value="${esc(s.site)}" list="rSl"><datalist id="rSl">${sites.map(x => `<option value="${esc(x)}">`).join('')}</datalist></label><label class="f"><span>Floor</span><input type="text" id="rF" maxlength="30" value="${esc(s.floor)}"></label></div>
    <div class="f"><span>Equipment shown on the panel</span><div class="row" style="flex-wrap:wrap;gap:6px 16px">${RB_EQ.map(([k, l]) => `<label class="ck"><input type="checkbox" data-eq="${k}"${s.equipment.includes(k) ? ' checked' : ''}>${l}</label>`).join('')}</div></div>
    <label class="f"><span>Calendar</span><select id="rSrc">${Object.entries(RB_SRC).map(([k, l]) => `<option value="${k}"${s.source === k ? ' selected' : ''}>${l}</option>`).join('')}</select></label>
    <label class="f" data-rs="ms365"${s.source === 'ms365' ? '' : ' hidden'}><span>Room mailbox (uses the Microsoft 365 account under Calendar accounts)</span><input type="email" id="rM" value="${esc(s.mailbox || '')}" placeholder="huddle-2@company.com"></label>
    <label class="f" data-rs="google"${s.source === 'google' ? '' : ' hidden'}><span>Google room calendar ID</span><input type="text" id="rG" value="${esc(s.googleId || '')}" placeholder="c_188...@resource.calendar.google.com"></label>
    <label class="f" data-rs="ics"${s.source === 'ics' ? '' : ' hidden'}><span>Published calendar address${s.icsSet ? ' (saved; paste to replace)' : ''}</span><input type="url" id="rI" placeholder="https://…/calendar.ics"></label>
    <label class="ck"><input type="checkbox" id="rT"${s.showTitles ? ' checked' : ''}>Show meeting titles (private meetings show only the organiser)</label>
    <label class="ck"><input type="checkbox" id="rB"${s.allowBook ? ' checked' : ''}>People can book the room at the door</label>
    <label class="f"><span>Free the room if nobody checks in at the door within</span><select id="rCi">${[0, 5, 10, 15, 20, 30].map(n => `<option value="${n}"${s.checkInMin === n ? ' selected' : ''}>${n ? n + ' minutes' : 'Never (no check-in)'}</option>`).join('')}</select></label>`;
}
function rbRoomRead() {
  return { name: $('#rN').value, capacity: +$('#rC').value || 0, site: $('#rS').value, floor: $('#rF').value, equipment: $$('[data-eq]').filter(x => x.checked).map(x => x.dataset.eq),
    source: $('#rSrc').value, mailbox: $('#rM').value, googleId: $('#rG').value, ics: $('#rI').value, showTitles: $('#rT').checked, allowBook: $('#rB').checked, checkInMin: +$('#rCi').value };
}
function rbWireSrc() { const f = () => $$('[data-rs]').forEach(x => x.hidden = x.dataset.rs !== $('#rSrc').value); $('#rSrc').onchange = f; }
function rbPair(spaceId) {
  const sp = RB.spaces || [];
  if (!sp.length) return toast('Add a room first', 'err');
  modal('Pair a door panel', `<p class="muted" style="margin:0">Open RoomBook Panel on the device (or ${esc(location.origin)}/door in its browser): it shows a six-digit code.</p>
    <label class="f"><span>Code on the panel</span><input type="text" id="pC" inputmode="numeric" maxlength="7" placeholder="123 456" required></label>
    <div class="g2"><label class="f"><span>Room</span><select id="pR">${sp.map(s => `<option value="${esc(s.id)}"${s.id === spaceId ? ' selected' : ''}>${esc(s.name)}${s.site ? ' · ' + esc(s.site) : ''}</option>`).join('')}</select></label>
    <label class="f"><span>Panel name</span><input type="text" id="pN" maxlength="60" placeholder="Door of the room"></label></div>`, async () => {
    const room = sp.find(s => s.id === $('#pR').value);
    await api('POST', '/api/panels', { code: $('#pC').value, name: $('#pN').value || (room ? room.name + ' door' : ''), mode: 'door', space: $('#pR').value });
    toast('Door panel paired'); rbLoad();
  }, 'Pair');
}
async function rbClick(e) {
  const t = e.target.closest('[data-rb]'); if (!t) return;
  const k = t.dataset.rb, id = t.dataset.id, s = (RB?.spaces || []).find(x => x.id === id);
  if (k === 'add' || k === 'edit') {
    modal(k === 'add' ? 'Add a room' : 'Edit ' + s.name, rbRoomForm(s), async () => {
      await api(k === 'add' ? 'POST' : 'PUT', k === 'add' ? '/api/spaces' : '/api/spaces/' + id, rbRoomRead());
      toast(k === 'add' ? 'Room added' : 'Room saved'); rbLoad();
    }, k === 'add' ? 'Add' : 'Save');
    rbWireSrc();
  }
  if (k === 'del') { if (!(await askBox(`Remove ${s.name}? Its door panels are unpaired and its Wall Pro calendar bookings deleted (Microsoft 365 and Google calendars are not touched).`, '', 'Remove', 'Cancel', true))) return; await api('DELETE', '/api/spaces/' + id).catch(fail); toast('Room removed'); rbLoad(); }
  if (k === 'test') { t.disabled = true; try { const r = await api('POST', `/api/spaces/${id}/test`); toast(r.ok ? `Calendar OK: ${r.count} meeting${r.count === 1 ? '' : 's'} today and tomorrow` : r.error, r.ok ? '' : 'err'); } catch (err) { fail(err); } t.disabled = false; rbLoad(); }
  if (k === 'pair') rbPair('');
  if (k === 'pairto') rbPair(id);
  if (k === 'pedit') {
    const p = (RB.spaces || []).flatMap(x => x.panels.map(q => ({ ...q, space: x.id }))).find(q => q.id === id);
    const all = await api('GET', '/api/panels').catch(() => []); const full = all.find(q => q.id === id) || {};
    const drv = full.ledDriver || 'auto';
    modal('Door panel ' + p.name, `<div class="g2"><label class="f"><span>Name</span><input type="text" id="qN" maxlength="60" value="${esc(p.name)}"></label>
      <label class="f"><span>Room</span><select id="qR">${RB.spaces.map(s => `<option value="${esc(s.id)}"${s.id === p.space ? ' selected' : ''}>${esc(s.name)}</option>`).join('')}</select></label></div>
      <div class="g2"><label class="f"><span>Shows</span><select id="qD">${[['booking', 'Booking only'], ['idle', 'Signage when idle'], ['split', 'Split screen: signage and booking']].map(([k, l]) => `<option value="${k}"${(full.display || 'booking') === k ? ' selected' : ''}>${l}</option>`).join('')}</select></label>
      <label class="f" id="qIw"><span>Signage after this many minutes with nobody at the door</span><input type="number" id="qI" min="1" max="60" value="${full.idleMin || 2}"></label>
      <label class="f" id="qSw"><span>Signage on the</span><select id="qS"><option value="start"${full.splitSide !== 'end' ? ' selected' : ''}>Left (top when portrait)</option><option value="end"${full.splitSide === 'end' ? ' selected' : ''}>Right (bottom when portrait)</option></select></label>
      <label class="f" id="qPw"><span>Signage takes</span><select id="qP">${[50, 60, 70].map(n => `<option value="${n}"${(full.splitPct || 60) === n ? ' selected' : ''}>${n} % of the screen</option>`).join('')}</select></label></div>
      <label class="f"><span>Mounted</span><select id="qO">${[['auto', 'Automatic (as the device is turned)'], ['landscape', 'Landscape'], ['portrait', 'Portrait'], ['landscape-180', 'Landscape, upside down'], ['portrait-180', 'Portrait, upside down']].map(([k, l]) => `<option value="${k}"${(full.orient || 'auto') === k ? ' selected' : ''}>${l}</option>`).join('')}</select></label>
      <label class="f"><span>LED bar</span><select id="qL"><option value="auto"${drv === 'auto' ? ' selected' : ''}>Automatic (known panel models)</option><option value="none"${drv === 'none' ? ' selected' : ''}>None: colour on the screen only</option><option value="custom"${/^(sysfs|intent):/.test(drv) ? ' selected' : ''}>Custom (from the panel maker's developer kit)</option></select></label>
      <label class="f" id="qCw"${/^(sysfs|intent):/.test(drv) ? '' : ' hidden'}><span>Custom LED control: <code>sysfs:/path/with/{r}{g}{b}</code> or <code>intent:com.maker.LED_ACTION</code></span><input type="text" id="qC" value="${esc(/^(sysfs|intent):/.test(drv) ? drv : '')}"></label>
      <p class="muted small" style="margin:0">${esc([p.device, p.os, p.app && 'app ' + p.app, p.led && 'LED: ' + p.led].filter(Boolean).join(' · '))}</p>`, async () => {
      const l = $('#qL').value === 'custom' ? $('#qC').value.trim() : $('#qL').value;
      await api('PUT', '/api/panels/' + id, { name: $('#qN').value, space: $('#qR').value, ledDriver: l, orient: $('#qO').value, display: $('#qD').value, idleMin: +$('#qI').value || 2, splitSide: $('#qS').value, splitPct: +$('#qP').value });
      toast('Door panel saved'); rbLoad();
    });
    $('#qL').onchange = () => $('#qCw').hidden = $('#qL').value !== 'custom';
    const qd = () => { const d = $('#qD').value; $('#qIw').hidden = d !== 'idle'; $('#qSw').hidden = $('#qPw').hidden = d !== 'split'; }; $('#qD').onchange = qd; qd();
  }
  if (k === 'pdel') { if (!(await askBox('Remove this door panel? It shows its pairing code again.', '', 'Remove', 'Cancel', true))) return; await api('DELETE', '/api/panels/' + id).catch(fail); toast('Door panel removed'); rbLoad(); }
  if (k === 'accounts') {
    const a = RB.accounts || {};
    modal('Calendar accounts for all rooms', `<p class="muted" style="margin:0">One Microsoft 365 app or Google service account reads every room's calendar. Leave these empty to use the account set on the Meeting room page${a.roomMs || a.roomGoogle ? ' (one is set there)' : ''}.</p>
      <h4 style="margin:6px 0 0">Microsoft 365</h4>
      <div class="g2"><label class="f"><span>Tenant (domain or ID)</span><input type="text" id="aT" value="${esc(a.msTenant || '')}" placeholder="contoso.onmicrosoft.com"></label><label class="f"><span>Application (client) ID</span><input type="text" id="aC" value="${esc(a.msClient || '')}"></label></div>
      <label class="f"><span>Client secret${a.msSecretSet ? ' (saved; type to replace)' : ''}</span><input type="password" id="aK" autocomplete="new-password"></label>
      <p class="muted small" style="margin:0">Microsoft Entra → App registrations → API permissions → Microsoft Graph → Application permission <b>Calendars.ReadWrite</b> → Grant admin consent. Limit it to the room mailboxes with an application access policy in Exchange Online.</p>
      <h4 style="margin:6px 0 0">Google Workspace</h4>
      <label class="f"><span>Service account key (JSON)${a.googleKeySet ? ' (saved; paste to replace)' : ''}</span><textarea id="aG" rows="3" spellcheck="false" style="font-family:ui-monospace,monospace;font-size:12px"></textarea></label>
      <label class="f"><span>Act as user (optional, domain-wide delegation)</span><input type="email" id="aU" value="${esc(a.googleUser || '')}"></label>
      <h4 style="margin:6px 0 0">Door panels</h4>
      <div class="g2"><label class="f"><span>Accent colour</span><input type="color" id="aCol" value="${esc(a.color || '#4775ff')}"></label>
      <label class="f"><span>Book-now lengths, minutes</span><input type="text" id="aL" value="${esc((a.lengths || [15, 30, 60]).join(', '))}" placeholder="15, 30, 60"></label></div>
      <div class="row">${a.msClient ? '<label class="ck"><input type="checkbox" id="aXm">Remove the Microsoft 365 account</label>' : ''}${a.googleKeySet ? '<label class="ck"><input type="checkbox" id="aXg">Remove the Google account</label>' : ''}</div>`, async () => {
      await api('PUT', '/api/spaces-accounts', { msTenant: $('#aT').value, msClient: $('#aC').value, msSecret: $('#aK').value, googleKey: $('#aG').value, googleUser: $('#aU').value,
        color: $('#aCol').value, lengths: $('#aL').value.split(/[^0-9]+/).filter(Boolean).map(Number), clearMs: !!$('#aXm')?.checked, clearGoogle: !!$('#aXg')?.checked });
      toast('Calendar accounts saved'); rbLoad();
    });
  }
}

// On the central console: the Sites page.
let FLEET = null, SITES = { tab: 'overview', site: '', q: '', problems: false, days: 30 }, sitesT = 0;
function sitesSoon() { clearTimeout(sitesT); sitesT = setTimeout(() => { if (U.page === 'sites' && SITES.tab === 'overview' && !$('#modalRoot .mask')) sitesLoad(); }, 800); }
async function sitesLoad() { try { FLEET = await api('GET', '/api/fleet'); } catch (e) { return; } if (U.page === 'sites') sitesDraw(); }
function renderSites(v) {
  v.innerHTML = `<div class="pghead"><div><h1>Sites</h1><p id="stSub">Loading…</p></div>
    <div class="row">${can(3) ? '<button class="btn pri" data-act="siteadd">Add a controller</button>' : ''}</div></div>
    <div class="tabs" id="stTabs">${[['overview', 'Controllers'], ['usage', 'Room use'], ['events', 'Events'], ...(can(2) ? [['library', 'Sources']] : []), ...(can(3) ? [['updates', 'Updates']] : [])].map(([k, l]) => `<button class="tab${SITES.tab === k ? ' on' : ''}" data-tab="${k}">${l}</button>`).join('')}</div>
    <div id="stBody"></div>`;
  $$('#stTabs [data-tab]').forEach(b => b.onclick = () => { SITES.tab = b.dataset.tab; renderSites(v); });
  if (SITES.tab === 'overview') sitesLoad(); else if (SITES.tab === 'usage') usageLoad(); else if (SITES.tab === 'updates') roLoad(); else if (SITES.tab === 'library') libLoad(); else eventsLoad();
}
// ---------- 1.4 control room: routing matrix ----------
// Sources down the side, the windows of the layout on each wall across the top (numbered in reading order, as Telnet
// ROUTE does); a dot shows what is in each window. Click a cell to route, or click a window number and then a source.
const readingOrder = l => [...(l?.wins || [])].sort((a, b) => Math.round(a.y / 10) - Math.round(b.y / 10) || a.x - b.x || a.z - b.z);
const rtToggle = () => `<div class="seg2" role="tablist"><button class="${(U.rtView || 'wall') === 'wall' ? 'on' : ''}" data-rtview="wall">Wall view</button><button class="${U.rtView === 'matrix' ? 'on' : ''}" data-rtview="matrix">Matrix</button></div>`;
// 13 Dec 2026: LED processors (NovaStar) in Routing like our own walls: the processor's layers are the windows, its
// inputs the sources, its presets the layouts; brightness, freeze and blackout beside them.
let LEDR = null, LEDRat = 0, LEDRbusy = false;
function ledRouting(v) {
  if (!LEDRbusy && Date.now() - LEDRat > 4000) {
    LEDRbusy = true;
    api('GET', '/api/led').then(r => { LEDR = r; LEDRat = Date.now(); LEDRbusy = false; if (U.page === 'routing' && (U.rtView || 'wall') === 'wall' && !document.activeElement?.closest?.('.rtled')) renderRouting(v); })
      .catch(() => { LEDRbusy = false; LEDRat = Date.now(); });
  }
  return (LEDR && LEDR.procs) || [];
}
const ledIn = (p, n) => (p.inputNames && p.inputNames[n - 1]) || p.inputs[n - 1] || ('Input ' + n);
const ledPr = (p, n) => (p.presetNames && p.presetNames[n - 1]) || ('Preset ' + n);
function ledRtHTML(p, sel) {
  const lay = n => { const k = `led|${p.id}|${n}`, cur = p.layerInputs[n - 1] || 0;
    const box = n === 1 ? 'left:0;top:0;width:100%;height:100%' : 'left:56%;top:52%;width:40%;height:42%';
    return `<button type="button" class="rtwbox${sel === k ? ' sel' : ''}" data-rtdest="${esc(k)}" ${p.online ? '' : 'disabled'} style="${box};z-index:${n};--tc:#7c3aed"><span class="n">L${n}</span><span class="sn">${cur ? esc(ledIn(p, cur)) : 'Layer ' + n + ': choose an input'}</span></button>`; };
  const layers = Array.from({ length: p.layerCount }, (_, i) => lay(i + 1)).join('');
  return `<section class="rtw panel rtled"><header><b>💡 ${esc(p.name)}</b><span class="muted small">${esc(p.seen || p.modelName)}</span><span class="pill ${p.online ? 'ok' : 'bad'}">${p.online ? 'online' : 'offline'}</span>${p.display && p.display !== 'normal' ? `<span class="pill warn">${p.display === 'black' ? 'BLACKOUT' : 'FROZEN'}</span>` : ''}${can(2) ? `<button type="button" class="btn sm" data-ledname="${esc(p.id)}" style="margin-left:auto">Names…</button>` : ''}</header>
    ${p.layerCount ? `<div class="rtmap" style="aspect-ratio:16/9;background:#0b1020">${layers}</div><p class="muted small" style="margin:4px 0 0">${p.layerCount > 1 ? 'Layer positions and sizes are as set on the processor.' : 'The processor\'s main layer.'} ${p.layerInputs.some(x => x) ? '' : 'The input shown is the last one chosen here.'}</p>` : '<p class="muted small">This sending box has no inputs to switch.</p>'}
    ${p.presets ? `<div class="rtledp"><span class="muted small">Presets</span>${Array.from({ length: p.presets }, (_, i) => `<button type="button" class="chip${p.preset === i + 1 ? ' on' : ''}" data-ledp="${esc(p.id)}|${i + 1}" ${p.online ? '' : 'disabled'}>${esc(ledPr(p, i + 1))}</button>`).join('')}</div>` : ''}
    <div class="rtledc"><label class="small">☀ <input type="range" min="0" max="100" step="5" value="${p.brightness ?? 50}" data-ledb="${esc(p.id)}" ${p.online ? '' : 'disabled'}> <b>${p.brightness ?? '?'}%</b></label>
      <span class="seg2">${[['normal', 'Picture'], ['freeze', 'Freeze'], ['black', 'Black']].map(([m, l]) => `<button type="button" class="${(p.display || 'normal') === m ? 'on' : ''}" data-ledd="${esc(p.id)}|${m}" ${p.online ? '' : 'disabled'}>${l}</button>`).join('')}</span></div></section>`;
}
function ledNames(p) {
  modal('Names for ' + p.name, `<p class="muted" style="margin-top:0">Call the inputs and presets what people know them as; operators then pick "Stage camera", not "SDI".</p>
    <div class="g2"><div><h4 style="margin:4px 0">Inputs</h4>${p.inputs.map((x, i) => `<label class="f"><span>${esc(x)}</span><input type="text" class="lnI" maxlength="30" value="${esc((p.inputNames || [])[i] || '')}" placeholder="${esc(x)}"></label>`).join('')}</div>
    <div><h4 style="margin:4px 0">Presets</h4>${Array.from({ length: p.presets }, (_, i) => `<label class="f"><span>Preset ${i + 1}</span><input type="text" class="lnP" maxlength="30" value="${esc((p.presetNames || [])[i] || '')}" placeholder="Preset ${i + 1}"></label>`).join('')}</div></div>`,
    async () => { await api('PUT', `/api/led/${p.id}/names`, { inputs: $$('.lnI').map(x => x.value.trim()), presets: $$('.lnP').map(x => x.value.trim()) }); LEDRat = 0; toast('Saved'); renderRouting($('#view')); }, 'Save');
}
function renderRoutingWall(v, cols, list, total) {
  const sel = U.rtDest, [sw, swin] = (sel || '').split('|');
  const selC = cols.find(c => c.w.id === sw), selW = selC?.wins.find(o => o.x.id === swin);
  const LP = ledRouting(v), selL = sel && sel.startsWith('led|') ? LP.find(p => p.id === sel.split('|')[1]) : null, selLn = selL ? +sel.split('|')[2] : 0;
  const wallHTML = c => { const W = c.w.cols * c.w.dw, H = c.w.rows * c.w.dh; let g = '';
    for (let i = 1; i < c.w.cols; i++) g += `<i class="rg" style="left:${i / c.w.cols * 100}%;top:0;bottom:0;width:1px"></i>`;
    for (let i = 1; i < c.w.rows; i++) g += `<i class="rg" style="top:${i / c.w.rows * 100}%;left:0;right:0;height:1px"></i>`;
    return `<section class="rtw panel"><header><b>${esc(c.w.name)}</b>${c.l ? `<span class="muted small">${esc(c.l.name)}</span>` : ''}${c.blocked ? `<span class="pill bad">${esc(c.blocked)} controls it</span>` : ''}</header>
    <div class="rtmap" style="aspect-ratio:${W}/${H}">${g}${c.wins.map(({ x, n }) => { const key = `${c.w.id}|${x.id}`, sname = src(x.src)?.name || 'Empty', ty = src(x.src)?.type;
      return `<button type="button" class="rtwbox${sel === key ? ' sel' : ''}${x.locked ? ' lk' : ''}" data-rtdest="${esc(key)}" ${x.locked || c.blocked ? 'disabled' : ''} style="left:${x.x / W * 100}%;top:${x.y / H * 100}%;width:${x.w / W * 100}%;height:${x.h / H * 100}%;z-index:${x.z || n};--tc:${TCOL[ty] || '#475569'}"><span class="n">${n}</span><span class="sn">${esc(sname)}</span>${x.locked ? '<span class="lkk">🔒</span>' : ''}</button>`; }).join('')}</div></section>`; };
  const groups = {}; for (const s0 of list) (groups[s0.folder || s0.typeLabel || 'Other'] ||= []).push(s0);
  const aside = selL ? `<div class="rtstep"><span class="stepn">2</span><div><b>Choose the input for layer ${selLn}</b><span class="muted small">on ${esc(selL.name)} · now ${esc(selL.layerInputs[selLn - 1] ? ledIn(selL, selL.layerInputs[selLn - 1]) : 'not known')}</span></div><button class="btn sm" id="rtX">Cancel</button></div>
    <div class="rtlist"><div class="rtg"><h4>${esc(selL.name)} inputs</h4><div class="rttiles">${selL.inputs.map((x, i) => `<button type="button" class="rtt${selL.layerInputs[selLn - 1] === i + 1 ? ' cur' : ''}" data-ledin="${i + 1}"><span class="tile" style="background:#7c3aed"><b>${esc(x.replace(/\s+/g, '').slice(0, 5))}</b></span><span class="tn">${esc(ledIn(selL, i + 1))}</span></button>`).join('')}</div></div>
    <p class="muted small">The processor's own inputs: what is plugged into it. To show this controller's windows on the LED, feed one of our outputs into one of these inputs.</p></div>`
    : `<div class="rtstep">${selW ? `<span class="stepn">2</span><div><b>Choose the source for window ${selW.n}</b><span class="muted small">on ${esc(selC.w.name)} · now ${esc(src(selW.x.src)?.name || 'empty')}</span></div><button class="btn sm" id="rtX">Cancel</button>` : (LP.length ? '<span class="stepn">1</span><div><b>Choose a window on a wall, or a layer on an LED processor</b><span class="muted small">then the source or input to show in it</span></div>' : '<span class="stepn">1</span><div><b>Choose a window on the wall</b><span class="muted small">then the source to show in it</span></div>')}</div>
    <input type="search" id="rtQ" placeholder="Search sources" value="${esc(U.rtQ || '')}">
    <div class="rtlist">${Object.entries(groups).map(([g, xs]) => `<div class="rtg"><h4>${esc(g)}</h4><div class="rttiles">${xs.map(s0 => `<button type="button" class="rtt${selW && selW.x.src === s0.id ? ' cur' : ''}" data-rtsrc="${esc(s0.id)}" ${selW ? '' : 'aria-disabled="true"'}><span class="tile" style="background:${TCOL[s0.type]}"><b>${TSHORT[s0.type]}</b></span><span class="tn">${isFav(s0.id) ? '★ ' : ''}${esc(s0.name)}</span></button>`).join('')}</div></div>`).join('') || '<p class="muted">No sources match.</p>'}</div>`;
  v.innerHTML = `<div class="pghead"><div><h1>Routing</h1><p>${total} window${total === 1 ? '' : 's'} on ${cols.length} wall${cols.length === 1 ? '' : 's'} · ${D.sources.length} sources${LP.length ? ` · ${LP.length} LED processor${LP.length === 1 ? '' : 's'}` : ''}</p></div><div class="row">${rtToggle()}</div></div>${proNote('Routing')}
  ${total || LP.length ? `<div class="rtgrid"><div class="rtwalls">${cols.map(wallHTML).join('')}${LP.map(p => ledRtHTML(p, sel)).join('')}</div>
  <aside class="rtsrcs panel">${aside}</aside></div>`
  : '<p class="muted">Recall a layout with windows on a wall first: its windows become the destinations here.</p>'}`;
  wireRt(v);
  const qi = $('#rtQ'); if (qi) qi.oninput = () => { U.rtQ = qi.value; clearTimeout(qi._t); qi._t = setTimeout(() => { renderRouting(v); const n = $('#rtQ'); n.focus(); n.setSelectionRange(n.value.length, n.value.length); }, 200); };
  if ($('#rtX')) $('#rtX').onclick = () => { U.rtDest = null; renderRouting(v); };
  const ledDo = async (id, what, body, msg) => { try { const r = await api('POST', `/api/led/${id}/${what}`, body); const i = LEDR.procs.findIndex(x => x.id === id); if (i >= 0) LEDR.procs[i] = r; LEDRat = Date.now(); if (msg) toast(msg); renderRouting(v); } catch (err) { fail(err); } };
  v.querySelectorAll('[data-ledb]').forEach(r => { r.oninput = () => r.nextElementSibling.textContent = r.value + '%'; r.onchange = () => ledDo(r.dataset.ledb, 'brightness', { pct: +r.value }, `Brightness ${r.value}%`); });
  v.querySelector('.rtgrid')?.addEventListener('click', async e => {
    const nm = e.target.closest('[data-ledname]'); if (nm) return ledNames(LP.find(p => p.id === nm.dataset.ledname));
    const lp = e.target.closest('[data-ledp]'); if (lp) { const [id, n] = lp.dataset.ledp.split('|'), p = LP.find(x => x.id === id); return ledDo(id, 'preset', { n: +n }, `${p.name}: ${ledPr(p, +n)}`); }
    const ld = e.target.closest('[data-ledd]'); if (ld) { const [id, m] = ld.dataset.ledd.split('|'), p = LP.find(x => x.id === id);
      if (m === 'black' && p.display !== 'black' && !(await askBox(`Black out ${p.name}? The LED shows nothing until you press Picture.`, '', 'Black out', 'Cancel', true))) return;
      return ledDo(id, 'display', { mode: m }, `${p.name}: ${m === 'black' ? 'blackout' : m === 'freeze' ? 'frozen' : 'picture'}`); }
    const li = e.target.closest('[data-ledin]'); if (li && selL) { U.rtDest = null; return ledDo(selL.id, 'input', { layer: selLn, input: +li.dataset.ledin }, `${ledIn(selL, +li.dataset.ledin)} → ${selL.name} layer ${selLn}`); }
    const d = e.target.closest('[data-rtdest]'); if (d) { U.rtDest = U.rtDest === d.dataset.rtdest ? null : d.dataset.rtdest; return renderRouting(v); }
    const r = e.target.closest('[data-rtsrc]'); if (!r) return;
    if (!U.rtDest || selL) { toast('Choose a window on the wall first'); return; }
    const [wall, win] = U.rtDest.split('|'), l = (D.allLayouts || D.layouts).find(x => x.id === (D.walls.find(w => w.id === wall) || {}).onWall), w = l?.wins.find(x => x.id === win);
    if (w && w.src === r.dataset.rtsrc) { U.rtDest = null; return renderRouting(v); }
    try { await api('POST', '/api/route', { wall, window: win, source: r.dataset.rtsrc }); if (w) w.src = r.dataset.rtsrc; toast(`${src(r.dataset.rtsrc)?.name || 'Source'} → window ${readingOrder(l).indexOf(w) + 1}`); U.rtDest = null; renderRouting(v); } catch (err) { fail(err); }
  });
}
function wireRt(v) { $$('[data-rtview]').forEach(b => b.onclick = () => { U.rtView = b.dataset.rtview; U.rtDest = null; renderRouting(v); }); }
function renderRouting(v) {
  const walls = (D.walls || []).filter(w => (D.allLayouts || D.layouts).some(l => l.id === w.onWall));
  const q = (U.rtQ || '').toLowerCase();
  const list = favFirst(D.sources.filter(s => !q || (s.name + ' ' + s.typeLabel + ' ' + (s.folder || '')).toLowerCase().includes(q)));
  const cols = walls.map(w => {
    const l = (D.allLayouts || D.layouts).find(x => x.id === w.onWall), o = (D.owners || []).find(x => x.wall === w.id);
    const blocked = o && !o.mine ? o.name : null;
    return { w, l, blocked, wins: readingOrder(l).map((x, i) => ({ x, n: i + 1, disp: Math.min(w.rows - 1, Math.max(0, Math.floor((x.y + x.h / 2) / w.dh))) * w.cols + Math.min(w.cols - 1, Math.max(0, Math.floor((x.x + x.w / 2) / w.dw))) + 1 })) };
  });
  const total = cols.reduce((a, c) => a + c.wins.length, 0);
  // 10 Dec 2026 (note 4): the wall view (default): each wall drawn with its windows; choose a window, then a source.
  if ((U.rtView || 'wall') === 'wall') return renderRoutingWall(v, cols, list, total);
  v.innerHTML = `<div class="pghead"><div><h1>Routing</h1><p>${total} window${total === 1 ? '' : 's'} on ${cols.length} wall${cols.length === 1 ? '' : 's'} · ${D.sources.length} sources. Click a cell to show that source in that window, or click a window number and then a source.</p></div><div class="row">${rtToggle()}</div></div>${proNote('The routing matrix')}
    <div class="row" style="margin-bottom:12px;gap:10px"><input type="search" id="rtQ" placeholder="Search sources" value="${esc(U.rtQ || '')}" style="max-width:320px;flex:1">${U.rtDest ? `<span class="pill warn">Window chosen: click a source</span><button class="btn sm ghost" id="rtX">Cancel</button>` : ''}</div>
    ${cols.some(c => c.blocked) ? `<p class="tbad" style="margin:0 0 10px">${cols.filter(c => c.blocked).map(c => `${esc(c.w.name)}: ${esc(c.blocked)} controls it`).join(' · ')}</p>` : ''}
    ${total ? `<div class="panel scroll rtwrap"><table class="rt"><thead><tr><th class="rtsrc" rowspan="2">Source</th>${cols.map(c => `<th colspan="${c.wins.length}" class="rtwall">${esc(c.w.name)}${c.l ? ` <span class="muted small">· ${esc(c.l.name)}</span>` : ''}</th>`).join('')}</tr>
      <tr>${cols.map(c => c.wins.map(({ x, n, disp }) => { const key = `${c.w.id}|${x.id}`; return `<th class="rtwin${U.rtDest === key ? ' sel' : ''}${x.locked ? ' lk' : ''}"><button type="button" data-rtdest="${esc(key)}" title="Window ${n} · display ${disp}${x.locked ? ' · locked' : ''} · now: ${esc(src(x.src)?.name || '–')}"${x.locked || c.blocked ? ' disabled' : ''}>${n}</button><span>D${disp}</span></th>`; }).join('')).join('')}</tr></thead>
      <tbody>${list.map(s => `<tr><th class="rtsrc"><button type="button" data-rtsrc="${esc(s.id)}" title="${U.rtDest ? 'Show in the chosen window' : esc(s.typeLabel)}"><span class="tile" style="background:${TCOL[s.type]}"><b>${TSHORT[s.type]}</b></span>${isFav(s.id) ? '★ ' : ''}${esc(s.name)}</button></th>
        ${cols.map(c => c.wins.map(({ x, n }) => `<td><button type="button" class="rtc${x.src === s.id ? ' on' : ''}" data-rt="${esc(c.w.id)}|${esc(x.id)}|${esc(s.id)}" aria-label="${esc(s.name)} in window ${n} on ${esc(c.w.name)}"${x.locked || c.blocked ? ' disabled' : ''}></button></td>`).join('')).join('')}</tr>`).join('')}</tbody></table></div>`
      : '<p class="muted">Recall a layout with windows on a wall first: its windows become the destinations here.</p>'}`;
  const qi = $('#rtQ'); qi.oninput = () => { U.rtQ = qi.value; clearTimeout(qi._t); qi._t = setTimeout(() => { renderRouting(v); const n = $('#rtQ'); n.focus(); n.setSelectionRange(n.value.length, n.value.length); }, 200); };
  if ($('#rtX')) $('#rtX').onclick = () => { U.rtDest = null; renderRouting(v); };
  wireRt(v);
  const go = async (wall, win, source) => {
    const l = (D.allLayouts || D.layouts).find(x => x.id === (D.walls.find(w => w.id === wall) || {}).onWall), w = l?.wins.find(x => x.id === win);
    if (w && w.src === source) return;
    try { await api('POST', '/api/route', { wall, window: win, source }); if (w) w.src = source; U.rtDest = null; renderRouting(v); toast(`${src(source)?.name || 'Source'} → window ${readingOrder(l).indexOf(w) + 1}`); } catch (e) { fail(e); }
  };
  v.querySelector('.rt')?.addEventListener('click', e => {
    const c = e.target.closest('[data-rt]'); if (c) { const [wall, win, s0] = c.dataset.rt.split('|'); return go(wall, win, s0); }
    const d = e.target.closest('[data-rtdest]'); if (d) { U.rtDest = U.rtDest === d.dataset.rtdest ? null : d.dataset.rtdest; return renderRouting(v); }
    const r = e.target.closest('[data-rtsrc]'); if (r && U.rtDest) { const [wall, win] = U.rtDest.split('|'); return go(wall, win, r.dataset.rtsrc); }
  });
}
// ---------- 1.4 control room: every controller's sources, and routing between rooms ----------
let LIB = null;
async function libLoad(fresh) {
  const body = $('#stBody'); if (!LIB) body.innerHTML = '<p class="muted">Reading the controllers…</p>';
  try { LIB = await api('GET', '/api/fleet/library' + (fresh ? '?fresh=true' : '')); } catch (e) { body.textContent = e.message; return; }
  if (U.page === 'sites' && SITES.tab === 'library') libDraw();
}
function libDraw() {
  const body = $('#stBody'); if (!body || !LIB) return;
  const q = (SITES.libQ || '').toLowerCase(), C = LIB.controllers;
  const n = C.reduce((a, c) => a + c.sources.length, 0);
  $('#stSub').textContent = `${n} sources on ${C.filter(c => c.ok).length} controller${C.length === 1 ? '' : 's'} · show any network source or uploaded file on another controller's wall`;
  body.innerHTML = `<div class="row" style="margin:14px 0;gap:10px"><input type="search" id="libQ" placeholder="Search all sources" value="${esc(SITES.libQ || '')}" style="max-width:340px;flex:1"><label class="ck"><input type="checkbox" id="libR"${SITES.libR ? ' checked' : ''}>Only those that can go to another controller</label><button class="btn sm" id="libF">Refresh</button></div>
    ${C.map(c => {
      const list = c.sources.filter(x => (!q || (x.name + ' ' + x.typeLabel + ' ' + (x.addr || '') + ' ' + c.name + ' ' + c.site).toLowerCase().includes(q)) && (!SITES.libR || x.routable));
      if (c.ok && !list.length && q) return '';
      return `<div class="panel" style="margin-bottom:14px"><div class="row" style="padding:10px 14px;justify-content:space-between"><b>${esc(c.name)} <span class="muted small">· ${esc(c.site)}</span></b>${c.ok ? `<span class="muted small">${c.sources.length} sources</span>` : `<span class="pill bad">${esc(c.why)}</span>`}</div>
        ${c.ok ? `<table class="stack"><tbody>${list.map(x => `<tr><td style="width:44px"><span class="tile" style="background:${TCOL[x.type]};width:36px;height:24px;display:inline-grid;place-items:center;border-radius:5px"><b style="font-size:8px;color:#fff">${TSHORT[x.type] || ''}</b></span></td><td><b>${esc(x.name)}</b><div class="muted small">${esc(x.typeLabel || x.type)}${x.addr ? ' · ' + esc(x.addr) : ''}${x.folder ? ' · ' + esc(x.folder) : ''}</div></td>
          <td class="acts">${x.routable ? `<button class="btn sm" data-act="libroute" data-id="${esc(c.id)}|${esc(x.id)}">Show on a wall…</button>` : `<span class="muted small" title="It cannot be sent to another controller">${esc(x.why)}</span>`}</td></tr>`).join('') || '<tr><td class="muted">No sources.</td></tr>'}</tbody></table>` : ''}</div>`;
    }).join('')}`;
  const qi = $('#libQ'); qi.oninput = () => { SITES.libQ = qi.value; clearTimeout(qi._t); qi._t = setTimeout(() => { libDraw(); const n2 = $('#libQ'); n2.focus(); n2.setSelectionRange(n2.value.length, n2.value.length); }, 200); };
  $('#libR').onchange = e => { SITES.libR = e.target.checked; libDraw(); };
  $('#libF').onclick = () => libLoad(true);
}
function libRoute(v) {
  const [cid, sid] = v.split('|'), from = LIB.controllers.find(c => c.id === cid), s0 = from?.sources.find(x => x.id === sid); if (!s0) return;
  const targets = LIB.controllers.filter(c => c.ok && c.walls.some(w => w.windows.length));
  const winOpts = c => c.walls.filter(w => w.windows.length).map(w => `<optgroup label="${esc(w.name)}${w.layout ? ' · ' + esc(w.layout) : ''}">${w.windows.map(x => `<option value="${esc(w.id)}|${esc(x.id)}"${x.locked ? ' disabled' : ''}>Window ${x.n}${x.source ? ' · now ' + esc(x.source) : ''}${x.locked ? ' (locked)' : ''}</option>`).join('')}</optgroup>`).join('');
  modal(`Show ${s0.name}`, targets.length ? `<p class="muted" style="margin:0 0 10px">From ${esc(from.name)}. ${['media', 'image', 'document'].includes(s0.type) ? 'The file is copied to the other controller.' : 'The other controller adds the same source (same address).'}${s0.needsPassword ? ' Its password is not copied: enter it there.' : ''}</p>
    <label class="f"><span>Controller</span><select id="lrC">${targets.map(c => `<option value="${esc(c.id)}"${c.id === cid ? ' selected' : ''}>${esc(c.name)} · ${esc(c.site)}</option>`).join('')}</select></label>
    <label class="f"><span>Window (of the layout on its wall)</span><select id="lrW"></select></label>` : '<p class="muted" style="margin:0">No controller has a layout with windows on its wall.</p>', targets.length ? async () => {
      const [wall, window] = $('#lrW').value.split('|');
      const r = await api('POST', '/api/fleet/route', { from: cid, source: sid, to: $('#lrC').value, wall, window });
      toast(r.note || `${s0.name} is on ${targets.find(c => c.id === $('#lrC').value)?.name}`); setTimeout(() => libLoad(true), 300);
    } : null, 'Show');
  const fill = () => { const c = targets.find(x => x.id === $('#lrC').value); $('#lrW').innerHTML = c ? winOpts(c) : ''; };
  if ($('#lrC')) { $('#lrC').onchange = fill; fill(); }
}
// ---------- 1.4: sending updates to controllers ----------
let RO = null, roT = 0;
const RO_STATE = { waiting: ['Waiting', 'off'], sending: ['Starting', 'warn'], downloading: ['Downloading', 'warn'], installing: ['Installing', 'warn'], done: ['Updated', 'ok'], failed: ['Failed', 'bad'], skipped: ['Skipped', 'off'] };
const RO_PILL = { running: ['Running', 'warn'], paused: ['Paused', 'bad'], done: ['Finished', 'ok'], cancelled: ['Cancelled', 'off'] };
async function roLoad() {
  clearTimeout(roT);
  try {
    const [ro, upd, fl] = await Promise.all([api('GET', '/api/fleet/rollouts'), api('GET', '/api/updates'), api('GET', '/api/fleet')]);
    RO = { list: ro, upd, fleet: fl };
  } catch (e) { const b = $('#stBody'); if (b) b.textContent = e.message; return; }
  if (U.page !== 'sites' || SITES.tab !== 'updates') return;
  if (!$('#modalRoot .mask')) roDraw();
  if (RO.list.some(r => r.state === 'running')) roT = setTimeout(roLoad, 4000);
}
const fMB = b => b == null ? '' : b >= 1073741824 ? (b / 1073741824).toFixed(1) + ' GB' : Math.round(b / 1048576) + ' MB';
function roDraw() {
  const body = $('#stBody'); if (!body || !RO) return;
  const pk = (RO.upd.packages || []).filter(p => !p.error);
  const devs = RO.fleet.devices || [];
  const vers = {}; devs.forEach(d => { const v = d.status?.update?.package || d.version || '?'; vers[v] = (vers[v] || 0) + 1; });
  $('#stSub').textContent = `${devs.length} controller${devs.length === 1 ? '' : 's'} · ${Object.entries(vers).map(([v, n]) => `${n} on ${v}`).join(', ') || 'none yet'}`;
  body.innerHTML = `<div class="panel card" style="margin:14px 0">
      <h3>Update packages on this console</h3>
      ${pk.length ? `<div class="ulist">${pk.map(p => `<div class="row" style="justify-content:space-between;padding:6px 0;border-bottom:1px solid var(--line)"><span><b>${esc(p.version)}</b> <span class="muted">${esc(p.name)} · ${fMB(p.bytes)}</span></span>
        <span class="row" style="gap:6px"><button class="btn sm pri" data-act="ronew" data-id="${esc(p.name)}">Send to controllers…</button><button class="btn sm ghost" data-act="roupdel" data-id="${esc(p.name)}" title="Remove the package">×</button></span></div>`).join('')}</div>`
        : '<p class="muted" style="margin:0">No packages yet. Upload the .wpu file you received from Hipersign.</p>'}
      <div id="roProg"></div>
      <div class="row" style="margin-top:10px"><label class="btn"><input type="file" accept=".wpu" id="roUp" hidden>Upload a package (.wpu)…</label>
      <span class="muted small">Each controller downloads it from this console and checks Hipersign's signature before installing. Its wall is off for about a minute; a version that does not start properly is undone on the controller by itself.</span></div></div>
    ${RO.list.length ? RO.list.map(roCard).join('') : '<p class="muted">No updates sent yet.</p>'}`;
  $('#roUp').onchange = e => updUpload(e.target.files[0], roLoad, $('#roProg'));
}
function roCard(r) {
  const n = r.targets.length, done = r.targets.filter(t => t.state === 'done').length, bad = r.targets.filter(t => t.state === 'failed').length, p = RO_PILL[r.state] || [r.state, ''];
  const hours = r.fromHour != null && r.toHour != null ? ` · only ${String(r.fromHour).padStart(2, '0')}:00–${String(r.toHour).padStart(2, '0')}:00` : '';
  const acts = [r.state === 'running' ? `<button class="btn sm" data-act="roact" data-id="${r.id}|pause">Pause</button>` : '',
    r.state === 'paused' ? `<button class="btn sm pri" data-act="roact" data-id="${r.id}|resume">Resume</button>` : '',
    r.state === 'running' || r.state === 'paused' ? `<button class="btn sm dan" data-act="roact" data-id="${r.id}|cancel">Cancel</button>` : `<button class="btn sm ghost" data-act="rodel" data-id="${r.id}">Remove</button>`].join('');
  return `<div class="panel card ro" style="margin-bottom:14px">
    <div class="row" style="justify-content:space-between;align-items:flex-start"><div><h3 style="margin:0">Update to ${esc(r.version)} <span class="pill ${p[1]}">${p[0]}</span></h3>
      <div class="muted small">${esc(r.by)} · ${new Date(r.created).toLocaleString()} · ${r.batch} at a time${r.stopOnFail ? ' · pause on failure' : ''}${r.waitIdle ? ' · waits for free rooms' : ''}${hours}</div></div>
      <div class="row" style="gap:6px">${acts}</div></div>
    <div class="row" style="gap:10px;margin:10px 0"><span class="meter" style="width:260px"><i style="width:${n ? Math.round(done * 100 / n) : 0}%;background:#30a46c"></i></span><span>${done} of ${n} updated${bad ? `, <span class="tbad">${bad} failed</span>` : ''}</span></div>
    ${r.note || r.problem ? `<p class="${r.state === 'paused' ? 'tbad' : 'muted'}" style="margin:0 0 8px">${esc(r.problem || r.note)}</p>` : ''}
    <table class="stack"><thead><tr><th>Controller</th><th>Site</th><th>Was</th><th>State</th><th></th></tr></thead><tbody>${r.targets.map(t => {
      const st = RO_STATE[t.state] || [t.state, ''], prog = t.state === 'downloading' ? ` <span class="meter"><i style="width:${t.pct || 0}%;background:#f5a524"></i></span> ${t.pct || 0}%` : '';
      const tact = t.state === 'failed' || t.state === 'skipped' ? `<button class="btn sm" data-act="roact" data-id="${r.id}|retry|${esc(t.device)}">Try again</button>` : t.state === 'waiting' && (r.state === 'running' || r.state === 'paused') ? `<button class="btn sm ghost" data-act="roact" data-id="${r.id}|skip|${esc(t.device)}">Skip</button>` : '';
      return `<tr><td><b>${esc(t.name)}</b>${t.online ? '' : ' <span class="muted small">offline</span>'}</td><td>${esc(t.site)}</td><td>${esc(t.from || '?')}</td>
        <td><span class="pill ${st[1]}">${st[0]}</span>${prog}${t.message ? `<div class="muted small">${esc(t.message)}</div>` : ''}</td><td class="acts">${tact}</td></tr>`;
    }).join('')}</tbody></table></div>`;
}
function roNew(file) {
  const p = (RO.upd.packages || []).find(x => x.name === file); if (!p) return;
  const devs = (RO.fleet.devices || []), sites = [...new Set(devs.map(d => d.site))].sort();
  const ver = d => d.status?.update?.package || d.version || '?';
  const hrs = sel => `<option value="">any time</option>${[...Array(24).keys()].map(h => `<option value="${h}"${sel === h ? ' selected' : ''}>${String(h).padStart(2, '0')}:00</option>`).join('')}`;
  modal(`Send ${p.version} to controllers`, `
    <div class="row" style="gap:8px;margin-bottom:6px"><button type="button" class="btn sm" id="roAll">All that need it</button><button type="button" class="btn sm ghost" id="roNone">None</button></div>
    <div style="max-height:300px;overflow:auto;border:1px solid var(--line);border-radius:8px;padding:6px 10px">${sites.map(s => `<div class="muted small" style="margin:8px 0 2px;font-weight:600">${esc(s)}</div>${devs.filter(d => d.site === s).map(d => `<label class="ck" style="display:flex;gap:8px;padding:3px 0"><input type="checkbox" name="rodev" value="${esc(d.id)}"${ver(d) !== p.version ? ' checked' : ''}><span style="flex:1">${esc(d.name)}</span><span class="muted small">${esc(ver(d))}${ver(d) === p.version ? ' (already)' : ''}${d.online ? '' : ' · offline'}</span></label>`).join('')}`).join('') || '<p class="muted">No controllers have joined yet.</p>'}</div>
    <div class="row" style="gap:16px;margin-top:12px;flex-wrap:wrap;align-items:flex-end"><div class="f" style="margin:0"><label for="roB">Controllers at the same time</label><select id="roB" style="width:90px">${[1, 2, 3, 5, 10, 20].map(n => `<option>${n}</option>`).join('')}</select></div>
      <div class="f" style="margin:0"><label for="roF">Only start updates between</label><div class="row" style="gap:6px;flex-wrap:nowrap"><select id="roF" style="width:120px">${hrs(null)}</select><span>and</span><select id="roT" style="width:120px" aria-label="Until">${hrs(null)}</select></div></div></div>
    <label class="ck"><input type="checkbox" id="roS" checked>Pause everything if one controller fails (recommended: update one first)</label>
    <label class="ck"><input type="checkbox" id="roI" checked>Wait while a room is in use, a meeting is on, or a recording is running</label>
    <p class="muted small">Offline controllers are updated when they come back. The controllers download ${fMB(p.bytes)} each from this console.</p>`, async () => {
    const ids = $$('input[name=rodev]:checked').map(x => x.value);
    if (!ids.length) throw new Error('Choose at least one controller.');
    const f = $('#roF').value, t = $('#roT').value;
    if ((f === '') !== (t === '')) throw new Error('Choose both hours, or neither.');
    await api('POST', '/api/fleet/rollouts', { file, devices: ids, batch: +$('#roB').value, stopOnFail: $('#roS').checked, waitIdle: $('#roI').checked, fromHour: f === '' ? null : +f, toHour: t === '' ? null : +t });
    toast(`Sending ${p.version} to ${ids.length} controller${ids.length === 1 ? '' : 's'}`); setTimeout(roLoad, 300);
  }, 'Start');
  $('#roAll').onclick = () => $$('input[name=rodev]').forEach(x => x.checked = ver(devs.find(d => d.id === x.value)) !== p.version);
  $('#roNone').onclick = () => $$('input[name=rodev]').forEach(x => x.checked = false);
}
const fAgo = d => { if (!d) return 'never'; const m = Math.round((Date.now() - new Date(d)) / 60000); return m < 1 ? 'just now' : m < 60 ? m + ' min ago' : m < 1440 ? Math.round(m / 60) + ' h ago' : Math.round(m / 1440) + ' d ago'; };
const fPct = x => x == null ? '' : Math.round(x) + '%';
function devCard(d) {
  const s = d.status || {}, h = s.health || {}, r = s.room || {}, probs = d.online ? (s.problems || []) : ['Offline since ' + fAgo(d.lastSeen)], lic = s.licence || {};
  const hm = x => new Date(x).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' });
  const roomLine = !s.room ? '' : r.byom ? `In use · ${esc(r.byom)} on the room camera` : r.inUse ? `In use · ${r.presenters} sharing${r.meeting ? ' · ' + esc(r.meeting.title) : ''}` : r.meeting ? `Booked now · ${esc(r.meeting.title)} until ${hm(r.meeting.end)}` : r.signage ? 'Free · showing the idle screen' : r.next ? `Free · next ${esc(r.next.title)} at ${hm(r.next.start)}` : 'Free';
  const chips = [h.cpu != null ? `CPU ${fPct(h.cpu)}` : '', h.cpuTemp != null ? `${Math.round(h.cpuTemp)} °C` : '', h.gpuTemp != null ? `GPU ${Math.round(h.gpuTemp)} °C` : '', s.engine && s.engine.fps ? `${Math.round(s.engine.fps)} fps` : '',
    lic.daysLeft != null && lic.daysLeft <= 30 ? `<span class="dchip warn">Licence ${lic.daysLeft} days</span>` : '', lic.state === 'trial' ? '<span class="dchip warn">Trial</span>' : ''].filter(Boolean);
  const wall = (s.walls || [])[0];
  return `<article class="dev${probs.length ? ' bad' : ''}${d.online ? '' : ' off'}" data-dev="${esc(d.id)}">
    <div class="dthumb">${d.thumb && d.online ? `<img src="/api/fleet/${encodeURIComponent(d.id)}/thumb?t=${Date.now() >> 14}" alt="">` : '<span>No picture</span>'}
      <span class="dstate"><i></i>${d.online ? 'Online' : 'Offline'}</span>${wall && wall.layout ? `<span class="dlay">${esc(wall.layout)}</span>` : ''}</div>
    <div class="dbody"><div class="dname">${esc(d.name)}</div>
      <div class="muted small">${esc((s.update?.package || d.version) ? 'v' + (s.update?.package || d.version) : '')}${d.ip ? ' · ' + esc(d.ip) : ''}${(s.walls || []).length > 1 ? ` · ${s.walls.length} walls` : ''}${s.panels ? ` · ${s.panels} panel${s.panels > 1 ? 's' : ''}` : ''}</div>
      ${roomLine ? `<div class="droom">${roomLine}</div>` : ''}
      ${chips.length ? `<div class="dchips">${chips.map(c => c.startsWith('<') ? c : `<span class="dchip">${c}</span>`).join('')}</div>` : ''}
      ${probs.length ? `<ul class="dprob">${probs.slice(0, 2).map(p => `<li>${esc(p)}</li>`).join('')}${probs.length > 2 ? `<li>+${probs.length - 2} more</li>` : ''}</ul>` : ''}
    </div></article>`;
}
function sitesDraw() {
  const F = FLEET, body = $('#stBody'); if (!F || !body || SITES.tab !== 'overview') return;
  const all = F.devices, online = all.filter(d => d.online), bad = all.filter(d => !d.online || (d.status && (d.status.problems || []).length));
  const inUse = online.filter(d => d.status && d.status.room && (d.status.room.inUse || d.status.room.byom));
  const sites = [...new Set(all.map(d => d.site))].sort();
  $('#stSub').textContent = `${F.name} · ${all.length} controller${all.length === 1 ? '' : 's'} at ${sites.length} site${sites.length === 1 ? '' : 's'}`;
  const list = all.filter(d => (!SITES.site || d.site === SITES.site) && (!SITES.problems || bad.includes(d)) && (!SITES.q || (d.name + ' ' + d.site + ' ' + (d.ip || '')).toLowerCase().includes(SITES.q.toLowerCase())));
  const groups = [...new Set(list.map(d => d.site))].sort();
  const focus = document.activeElement && document.activeElement.id === 'stQ';
  body.innerHTML = `<div class="ftiles">
      <div class="ftile"><b>${online.length}<small>/${all.length}</small></b><span>Controllers online</span></div>
      <div class="ftile${bad.length ? ' bad' : ' ok'}"><b>${bad.length}</b><span>Need attention</span></div>
      <div class="ftile"><b>${inUse.length}</b><span>Rooms in use now</span></div>
      <div class="ftile"><b>${sites.length}</b><span>Sites</span></div></div>
    <div class="row stfilter" style="margin:14px 0"><select id="stSite"><option value="">All sites</option>${sites.map(s => `<option${s === SITES.site ? ' selected' : ''}>${esc(s)}</option>`).join('')}</select>
      <input type="search" id="stQ" placeholder="Search controllers" value="${esc(SITES.q)}" style="flex:1;max-width:320px">
      <label class="ck"><input type="checkbox" id="stP"${SITES.problems ? ' checked' : ''}>Only those needing attention</label></div>
    ${all.length === 0 ? `<div class="empty-state"><h3>No controllers yet</h3><p class="muted">Press <b>Add a controller</b>, then on each controller open System → Central management and type this console's address and the code.</p></div>` :
      groups.map(g => { const ds = list.filter(d => d.site === g); return `<section class="site"><h2>${esc(g)} <span class="muted small">${ds.filter(d => d.online).length}/${ds.length} online</span></h2><div class="devs">${ds.map(devCard).join('')}</div></section>`; }).join('') || '<p class="muted">No controllers match.</p>'}`;
  $('#stSite').onchange = e => { SITES.site = e.target.value; sitesDraw(); };
  $('#stP').onchange = e => { SITES.problems = e.target.checked; sitesDraw(); };
  const q = $('#stQ'); q.oninput = e => { SITES.q = e.target.value; clearTimeout(q._t); q._t = setTimeout(sitesDraw, 250); };
  if (focus) { q.focus(); q.setSelectionRange(q.value.length, q.value.length); }
  $$('#stBody [data-dev]').forEach(c => c.onclick = () => devOpen(c.dataset.dev));
}
async function devOpen(id) {
  let r; try { r = await api('GET', '/api/fleet/' + encodeURIComponent(id)); } catch (e) { return fail(e); }
  const d = r.device, s = d.status || {}, h = s.health || {}, lic = s.licence || {}, ed = can(2), adm = can(3);
  const row = (k, val) => val == null || val === '' ? '' : `<dt>${k}</dt><dd>${val}</dd>`;
  modal(d.name, `<div class="devd">
      <div class="dthumb big">${d.thumb && d.online ? `<img id="ddImg" src="/api/fleet/${encodeURIComponent(d.id)}/thumb?t=${Date.now()}" alt="">` : '<span>No picture</span>'}<span class="dstate"><i></i>${d.online ? 'Online' : 'Offline · ' + fAgo(d.lastSeen)}</span></div>
      <dl class="kv">${row('Site', esc(d.site))}${row('Version', esc(d.version || ''))}${row('Address', esc(d.ip || ''))}${row('Engine', s.engine ? (s.engine.running ? `running, ${Math.round(s.engine.fps || 0)} fps` : 'not running') : '')}
        ${row('Graphics', esc(s.engine && s.engine.gpu || ''))}${row('Processor', h.cpu != null ? `${fPct(h.cpu)}${h.cpuTemp != null ? ', ' + Math.round(h.cpuTemp) + ' °C' : ''}` : '')}${row('Memory', fPct(h.mem))}${row('Lowest free disk', fPct(h.disk))}
        ${row('Walls', (s.walls || []).map(w => `${esc(w.name)}: ${esc(w.layout || '—')}`).join('<br>'))}${row('Room', s.room ? esc(s.room.name) : '')}
        ${row('Licence', lic.state ? `${lic.edition && lic.edition !== lic.state ? esc(lic.edition) + ' · ' : ''}${esc(lic.state)}${lic.customer ? ' · ' + esc(lic.customer) : ''}${lic.daysLeft != null ? ` · ${lic.daysLeft} days left` : ''}` : '')}</dl>
      ${(s.problems || []).length ? `<div class="note warn">${s.problems.map(esc).join('<br>')}</div>` : ''}
      ${ed && d.online ? `<div class="row wrap">${(d.status?.caps || []).includes('tunnel') ? `<button type="button" class="btn pri" data-act="devremote" data-id="${esc(d.id)}" title="Opens through the central console: works from anywhere this console can be reached">Open its console</button>` : ''}${d.console ? `<a class="btn${(d.status?.caps || []).includes('tunnel') ? ' ghost' : ''}" href="${esc(d.console)}" target="_blank" rel="noopener" title="Only works on the controller's own network">${(d.status?.caps || []).includes('tunnel') ? 'On its network' : 'Open its console'}</a>` : ''}
        <select id="ddLay"><option value="">Put a layout on the wall…</option></select>
        <button class="btn" data-dc="screens" data-on="1">Screens on</button><button class="btn" data-dc="screens" data-on="0">Screens off</button>
        <button class="btn" data-dc="endmeeting">End meeting</button><button class="btn" data-dc="restartengine">Restart engine</button></div>
        <form class="row" id="ddCmd"><input type="text" id="ddTxt" placeholder="Control command, e.g. STATUS or SCREENS ON" style="flex:1;font-family:ui-monospace,monospace"><button class="btn">Send</button></form>
        <pre class="small" id="ddOut" hidden></pre>` : ''}
      <h3 style="margin:6px 0 0">Recent events</h3>
      <ul class="evl">${r.events.map(e => `<li class="${e.level}"><time>${new Date(e.at).toLocaleString()}</time>${esc(e.text)}</li>`).join('') || '<li class="muted">None</li>'}</ul>
      ${adm ? `<div class="row">${d.online && (d.status?.caps || []).includes('tunnel') ? '<button class="btn" id="ddCopy">Copy to other controllers…</button>' : ''}<button class="btn" id="ddEdit">Rename or move</button><button class="btn" id="ddDel">Remove from the console</button></div>` : ''}
    </div>`, null);
  const out = t => { const o = $('#ddOut'); if (o) { o.hidden = false; o.textContent = t; } };
  const cmd = async (b, label) => { try { const x = await api('POST', `/api/fleet/${encodeURIComponent(id)}/cmd`, b); out(x.text || (x.ok ? 'Done' : 'Failed')); toast(`${d.name}: ${label || x.text || 'done'}`); sitesLoad(); } catch (e) { out(e.message); fail(e); } };
  $$('[data-dc]').forEach(b => b.onclick = () => cmd({ cmd: b.dataset.dc, on: b.dataset.on === '1' }, b.textContent));
  const f = $('#ddCmd'); if (f) f.onsubmit = e => { e.preventDefault(); const t = $('#ddTxt').value.trim(); if (t) cmd({ cmd: 'command', text: t }); };
  const ls = $('#ddLay');
  if (ls) {
    api('POST', `/api/fleet/${encodeURIComponent(id)}/cmd`, { cmd: 'layouts' }).then(x => {
      ls.innerHTML = '<option value="">Put a layout on the wall…</option>' + (x.walls || []).map(w => `<optgroup label="${esc(w.name)}">${w.layouts.map(l => `<option value="${esc(l.id)}"${l.id === w.onWall ? ' disabled' : ''}>${esc(l.name)}${l.id === w.onWall ? ' (on the wall)' : ''}</option>`).join('')}</optgroup>`).join('');
    }).catch(() => {});
    ls.onchange = () => { if (ls.value) cmd({ cmd: 'recall', id: ls.value }, 'layout ' + ls.selectedOptions[0].textContent); };
  }
  const e1 = $('#ddEdit'); if (e1) e1.onclick = () => modal('Rename or move ' + d.name, `<label class="f"><span>Name</span><input type="text" id="deN" value="${esc(d.name)}" maxlength="60"></label><label class="f"><span>Site</span><input type="text" id="deS" value="${esc(d.site)}" maxlength="60" list="deSites"></label><datalist id="deSites">${[...new Set((FLEET ? FLEET.devices : []).map(x => x.site))].map(s => `<option value="${esc(s)}">`).join('')}</datalist>`,
    async () => { await api('PUT', '/api/fleet/' + encodeURIComponent(id), { name: $('#deN').value, site: $('#deS').value }); sitesLoad(); });
  const e2 = $('#ddDel'); if (e2) e2.onclick = () => modal('Remove ' + d.name + '?', '<p style="margin:0">It stops reporting here and forgets this console; its usage history here is deleted. To add it again, make a new code.</p>', async () => { await api('DELETE', '/api/fleet/' + encodeURIComponent(id)); toast('Removed'); sitesLoad(); }, 'Remove');
  const e3 = $('#ddCopy'); if (e3) e3.onclick = () => copyModal(d);
  // Fresh picture while the window is open.
  const it = setInterval(() => { const im = $('#ddImg'); if (!im) return clearInterval(it); im.src = `/api/fleet/${encodeURIComponent(id)}/thumb?t=${Date.now()}`; }, 15000);
}
// 1.4: copy the idle screen, layouts and alert settings from one controller to others.
async function copyModal(d) {
  let lw = []; try { lw = (await api('POST', `/api/fleet/${encodeURIComponent(d.id)}/cmd`, { cmd: 'layouts' })).walls || []; } catch (e) { }
  const others = (FLEET?.devices || []).filter(x => x.id !== d.id), sites = [...new Set(others.map(x => x.site))].sort();
  modal(`Copy from ${d.name}`, `
    <p class="muted" style="margin:0 0 10px">Copied through each controller's own console, as you. Pictures and videos are copied with the slides and layouts that use them; passwords are never copied.</p>
    <label class="ck"><input type="checkbox" id="cpS">Idle screen: settings and playlist</label>
    <label class="ck"><input type="checkbox" id="cpA">Alert settings (e-mail, webhook, health limits)</label>
    <div class="f" style="margin-top:8px"><span>Layouts (a layout with the same name is replaced)</span>
      <div style="max-height:150px;overflow:auto;border:1px solid var(--line);border-radius:8px;padding:4px 10px">${lw.map(w => (lw.length > 1 ? `<div class="muted small" style="margin-top:6px">${esc(w.name)}</div>` : '') + (w.layouts || []).map(l => `<label class="ck" style="padding:2px 0"><input type="checkbox" name="cpL" value="${esc(l.id)}">${esc(l.name)}</label>`).join('')).join('') || '<span class="muted small">No layouts.</span>'}</div></div>
    <div class="f" style="margin-top:8px"><span>Copy to</span>
      <div style="max-height:190px;overflow:auto;border:1px solid var(--line);border-radius:8px;padding:4px 10px">${sites.map(s => `<div class="muted small" style="margin-top:6px;font-weight:600">${esc(s)}</div>${others.filter(x => x.site === s).map(x => `<label class="ck" style="padding:2px 0"><input type="checkbox" name="cpT" value="${esc(x.id)}"${x.online ? '' : ' disabled'}>${esc(x.name)}${x.online ? '' : ' <span class="muted small">(offline)</span>'}</label>`).join('')}`).join('') || '<span class="muted small">No other controllers.</span>'}</div></div>`, async () => {
    const to = $$('input[name=cpT]:checked').map(x => x.value), layouts = $$('input[name=cpL]:checked').map(x => x.value);
    if (!to.length) throw new Error('Choose the controllers to copy to.');
    if (!$('#cpS').checked && !$('#cpA').checked && !layouts.length) throw new Error('Choose what to copy.');
    const j = await api('POST', '/api/fleet/copy', { from: d.id, to, signage: $('#cpS').checked, alerts: $('#cpA').checked, layouts });
    setTimeout(() => copyWatch(j.id), 50);
  }, 'Copy');
}
async function copyWatch(id) {
  let j; try { j = (await api('GET', '/api/fleet/copy')).find(x => x.id === id); } catch (e) { return; } if (!j) return;
  const P = { waiting: ['Waiting', 'off'], working: ['Copying', 'warn'], done: ['Done', ''], failed: ['Failed', 'bad'] };
  const html = `<p style="margin:0 0 8px">${esc([j.signage ? 'Idle screen' : '', j.layouts.length ? j.layouts.length + ' layout' + (j.layouts.length > 1 ? 's' : '') : '', j.alerts ? 'alert settings' : ''].filter(Boolean).join(', '))} from <b>${esc(j.fromName)}</b>${j.note ? ` · ${esc(j.note)}` : ''}</p>
    ${j.targets.map(t => `<div style="padding:6px 0;border-top:1px solid var(--line)"><b>${esc(t.name)}</b> <span class="pill ${P[t.state][1]}">${P[t.state][0]}</span>${t.lines.length ? `<div class="muted small">${t.lines.map(esc).join('<br>')}</div>` : ''}</div>`).join('')}`;
  if (!$('#cpW')) modal('Copying', `<div id="cpW"></div>`, null); $('#cpW').innerHTML = html;
  if (j.state !== 'done') setTimeout(() => { if ($('#cpW')) copyWatch(id); }, 1500);
}
async function usageLoad() {
  const body = $('#stBody'); body.innerHTML = '<span class="muted">Loading…</span>';
  let r; try { r = await api('GET', `/api/fleet/usage?days=${SITES.days}`); } catch (e) { body.innerHTML = esc(e.message); return; }
  if (!FLEET) try { FLEET = await api('GET', '/api/fleet'); } catch (e) { }
  $('#stSub').textContent = `${FLEET ? FLEET.name + ' · ' : ''}Room use over the last ${r.days} days`;
  const tot = k => r.rows.reduce((a, x) => a + x[k], 0), maxU = Math.max(1, ...r.rows.map(x => x.utilisation));
  const spark = daily => { const m = Math.max(60, ...daily.map(x => x.minutes)); return `<svg class="spark" viewBox="0 0 ${Math.max(1, daily.length) * 6} 24" preserveAspectRatio="none">${daily.map((x, i) => `<rect x="${i * 6}" y="${24 - x.minutes / m * 24}" width="4" height="${x.minutes / m * 24}"/>`).join('')}</svg>`; };
  body.innerHTML = `<div class="row stfilter" style="margin:6px 0 14px"><select id="usD">${[7, 30, 90, 365].map(n => `<option value="${n}"${n === SITES.days ? ' selected' : ''}>Last ${n} days</option>`).join('')}</select>
      <span class="muted small">Utilisation counts in-use time against working hours (9:00–18:00, Monday to Friday).</span><span class="sp"></span><a class="btn" href="/api/fleet/usage?days=${SITES.days}&format=csv">Download CSV</a></div>
    <div class="ftiles"><div class="ftile"><b>${tot('meetings')}</b><span>Meetings</span></div><div class="ftile"><b>${Math.round(tot('minutes') / 60)}</b><span>Hours in use</span></div>
      <div class="ftile"><b>${tot('shares')}</b><span>Screen shares</span></div><div class="ftile"><b>${tot('byom')}</b><span>Laptop calls on room camera</span></div></div>
    <div class="scroll" style="margin-top:14px"><table class="usage"><thead><tr><th>Site</th><th>Controller</th><th>Meetings</th><th>Hours in use</th><th style="min-width:160px">Utilisation</th><th>Avg meeting</th><th>Shares</th><th>Room camera</th><th>Hours booked</th><th>Daily use</th></tr></thead>
    <tbody>${r.rows.map(x => `<tr><td>${esc(x.site)}</td><td><b>${esc(x.name)}</b></td><td>${x.meetings}</td><td>${x.hours}</td>
      <td><div class="ubar"><i style="width:${x.utilisation / maxU * 100}%"></i></div><span class="small">${x.utilisation}%</span></td><td>${x.avgMinutes ? x.avgMinutes + ' min' : '—'}</td><td>${x.shares}</td><td>${x.byom}</td><td>${x.bookedHours}</td><td>${spark(x.daily)}</td></tr>`).join('') || '<tr><td colspan="10" class="muted">No controllers yet.</td></tr>'}</tbody></table></div>`;
  $('#usD').onchange = e => { SITES.days = +e.target.value; usageLoad(); };
}
async function eventsLoad() {
  const body = $('#stBody'); body.innerHTML = '<span class="muted">Loading…</span>';
  let r; try { r = await api('GET', '/api/fleet/events'); } catch (e) { body.innerHTML = esc(e.message); return; }
  $('#stSub').textContent = 'Recent events from every controller';
  body.innerHTML = `<ul class="evl big">${r.map(e => `<li class="${e.level}"><time>${new Date(e.at).toLocaleString()}</time><b>${esc(e.device)}</b> <span class="muted">${esc(e.site)}</span> · ${esc(e.text)}</li>`).join('') || '<li class="muted">Nothing yet.</li>'}</ul>`;
}

// ---------- alarms ----------
const TRIG = { webhook: 'HTTP call or ALARM command', 'signal-lost': 'A source loses its signal', 'signal-back': 'A source gets its signal back', frozen: 'A source\'s picture freezes', black: 'A source\'s picture goes black', 'display-lost': 'A display output is disconnected', alert: 'Any health alert' };
function alarmWhat(r) {
  const bits = [];
  if (r.layout) bits.push('show ' + (lay(r.layout)?.name || 'a layout'));
  if (r.highlight?.length) bits.push('outline ' + r.highlight.map(id => src(id)?.name || id).join(', '));
  if (r.screensOn) bits.push('screens on');
  if (r.commands?.length) bits.push(r.commands.length + ' command' + (r.commands.length > 1 ? 's' : ''));
  if (r.notify) bits.push('alert email/webhook');
  return bits.join(' · ') || 'Log only';
}
// 12 Dec 2026: control-room AI, step 1: tell the wall what to show, typed (or spoken with the wake word), in English or
// Arabic. Every command comes back as a suggestion; the operator applies it. Nothing changes the wall by itself.
let AIW = null, AIWPlan = null, AIWPoll = null, AIWAns = null, AIWFind = null; const AIWWhy = {};
const AIW_Q = ['How often did camera 7 lose signal this week?', 'Which cameras failed most today?', 'What alarms went off yesterday?', 'What is down now?', 'Which layout was recalled most this week?', 'كم مرة فقدت الكاميرا ٧ الإشارة هذا الأسبوع؟'];
const AIW_EX = ['Show cameras 1 to 4 on the left half', 'SCADA full wall', 'Camera 3 on display 2', 'Clear the right side', 'Recall night shift', 'Go back', 'اعرض الكاميرات ١ إلى ٤ على اليسار', 'امسح النصف الأيمن'];
async function aiwLoad() { try { AIW = await api('GET', '/api/ai/wall'); AIW.incidents = (await api('GET', '/api/ai/wall/incidents')).incidents || []; AIW.reports = await api('GET', '/api/ai/wall/reports'); AIW.sops = await api('GET', '/api/ai/sops'); AIW.vision = await api('GET', '/api/ai/vision'); AIW.feat = await api('GET', '/api/ai/features'); if (can(3)) AIW.cfg = await api('GET', '/api/ai'); } catch (e) { AIW = { blocker: e.message, recent: [], incidents: [] }; } if (U.page === 'wallai' && !['aiwIn', 'aiqIn', 'visIn'].includes(document.activeElement?.id) && !document.activeElement?.closest('#aiwSet') && !AIWSetDirty && !$('#modalRoot').innerHTML) aiwDraw(); }
// 12 Dec 2026: AI features. A switch per feature, rated for this PC (green runs well, amber slowly, grey needs more
// hardware). Amber or grey can be switched on with a warning for a few hours; the load guard switches AI off when the
// wall suffers.
const AIF_R = { good: ['', 'Runs well'], slow: ['warn', 'Runs slowly'], needs: ['off', 'Needs more hardware'] };
function aiwFeatures(a) {
  const F = a.feat; if (!F) return '';
  const w = F.warning;
  return `<h2 class="aiwh">AI features</h2>
    ${w ? `<div class="note warn"><b>Load guard.</b> ${esc(w.text)} <span class="muted small">${esc(fmtTime(w.at))}</span></div>` : ''}
    <div class="panel card"><table class="stack aiftab"><tbody>${F.features.map(f => { const [cls, lab] = AIF_R[f.rating];
      return `<tr><td>${f.basic ? '' : `<label class="ck"><input type="checkbox" data-aif="${esc(f.id)}"${f.on ? ' checked' : ''}${can(3) ? '' : ' disabled'}> On</label>`}</td>
      <td><b>${esc(f.name)}</b><div class="muted small">${esc(f.what)}</div>${f.until ? `<div class="small" style="color:var(--warn)">On beyond what this PC handles well: switches off by itself at ${esc(fmtTime(f.until))}</div>` : ''}</td>
      <td><span class="pill ${cls}">${lab}</span><div class="muted small">${esc(f.reason)}</div></td></tr>`; }).join('')}</tbody></table>
      ${can(3) ? `<div class="row" style="margin-top:10px;flex-wrap:wrap"><button class="btn pri" id="aifSetup">Set up for this PC</button><button class="btn" id="aifTest">Run speed test</button>
        <label class="ck small"><input type="checkbox" id="aifGuard"${F.guard ? ' checked' : ''}> Load guard: switch AI off when the wall slows or the PC is overloaded</label></div>` : ''}
      <p class="muted small" style="margin:8px 0 0">${esc(F.hardware?.graphics || '')}${F.hardware?.memGb ? ` · ${F.hardware.memGb} GB memory` : ''}${F.bench ? ` · speed test ${esc(fmtTime(F.bench.at))}${F.bench.notes ? ': ' + esc(F.bench.notes) : ''}` : ' · no speed test yet'}. The load guard watches the wall's frame rate, the processor, memory and graphics memory; when they stay overloaded it switches the heaviest AI feature off (vision first, speech last) and tells you here, in the event log and by alert. Switch it back on when the load allows.</p></div>`;
}
function aiwFeaturesWire() {
  const done = v => { AIW.feat = v; aiwDraw(); };
  $$('[data-aif]').forEach(x => x.onchange = async () => {
    const id = x.dataset.aif, on = x.checked;
    try { done(await api('POST', '/api/ai/features/' + id, { on })); }
    catch (err) {
      x.checked = !on;
      if (!/confirm/i.test(err.message)) { toast(err.message, 'bad'); return; }
      const f = AIW.feat.features.find(z => z.id === id);
      modal('Run beyond what this PC handles?', `<div class="note warn"><b>${esc(f.name)}</b>: ${esc(f.reason)}</div>
        <p>It may slow the wall and the other AI features. It will switch itself off after the time you choose, and the load guard switches it off sooner if the wall suffers.</p>
        <label class="f"><span>Switch off after</span><select id="aifH">${[1, 2, 4, 8].map(h => `<option value="${h}"${h === 2 ? ' selected' : ''}>${h} hour${h > 1 ? 's' : ''}</option>`).join('')}</select></label>`,
        async () => done(await api('POST', '/api/ai/features/' + id, { on: true, confirm: true, hours: +$('#aifH').value })));
    }
  });
  if ($('#aifSetup')) $('#aifSetup').onclick = async () => { if (!(await askBox('Switch on the AI features that run well on this PC and off the rest?', '', 'OK', 'Cancel'))) return;
    try { const r = await api('POST', '/api/ai/features/setup', {}); toast(r.on.length ? 'On: ' + r.on.join(', ') : 'Basic private AI only'); done(r.view); } catch (err) { toast(err.message, 'bad'); } };
  if ($('#aifTest')) $('#aifTest').onclick = async () => { const x = $('#aifTest'); x.disabled = true; x.textContent = 'Testing… (up to a minute)';
    try { await api('POST', '/api/ai/features/test', {}); aiwLoad(); } catch (err) { toast(err.message, 'bad'); x.disabled = false; x.textContent = 'Run speed test'; } };
  if ($('#aifGuard')) $('#aifGuard').onchange = async () => { const on = $('#aifGuard').checked;
    if (!on && !(await askBox('Without the load guard, heavy AI can slow the wall. Switch it off?', '', 'OK', 'Cancel'))) { $('#aifGuard').checked = true; return; }
    try { await api('PUT', '/api/ai/features/guard', { on }); aiwLoad(); } catch (err) { toast(err.message, 'bad'); } };
}
// 12 Dec 2026, phase 2: vision. Watching the cameras (with what to look for), searching what they and the recordings
// showed, and the hardware it needs (this controller or a separate Hipersign AI computer).
const VPRIO = { 1: 'Note', 2: 'Important', 3: 'Urgent' };
function aiwVision(a) {
  const v = a.vision || {}, c = a.cfg, cap = v.capacity || {}, run = v.status === 'running';
  return `<h2 class="aiwh">Vision: watching the cameras <span class="pill">Phase 2</span></h2>
    <div class="note${cap.warn ? ' warn' : ''}"><b>What it needs.</b> ${esc(v.needs || '')}${cap.warn ? `<br><b>This controller:</b> ${esc(cap.warn)}` : ''}</div>
    <div class="panel card"><div class="row" style="justify-content:space-between;align-items:center"><div><b>${run ? '● Running' : '○ ' + esc(v.status || '')}</b>
      <div class="muted small">${run ? `On ${esc(v.where)} · ${v.watching ? `watching ${v.watched} camera${v.watched === 1 ? '' : 's'} about every ${v.everySec} s · ${v.looksLastHour} looks in the last hour` : 'watching is off'} · recordings: ${v.recordings?.on ? `${v.recordings.done} described, ${v.recordings.waiting} waiting` : 'off'}` : ''}</div></div>
      ${c ? '<button class="btn" id="visSet">Set up</button>' : ''}</div></div>
    <div class="panel card"><h3>What to look for</h3>
      <table class="stack"><tbody>${(v.rules || []).map(r => `<tr><td><b>${esc(r.text)}</b></td><td class="muted">${r.sources?.length ? esc(r.sources.map(id => src(id)?.name || id).join(', ')) : 'every watched camera'}${r.from ? ` · ${esc(r.from)}–${esc(r.to)}` : ''}</td><td>${VPRIO[r.priority] || ''}${r.onWall ? ' · <span class="pill warn">on the wall at once</span>' : ''}</td></tr>`).join('')}</tbody></table>
      ${v.defaults ? '<p class="muted small" style="margin:6px 0 0">These are the built-in safety checks. Your own list replaces them.</p>' : ''}
      ${can(2) ? '<button class="btn" id="visRules" style="margin-top:8px">Change the list</button>' : ''}</div>
    ${(v.findings || []).length ? `<div class="panel card"><h3>Noticed recently</h3><div class="visgrid">${v.findings.slice(0, 12).map(f => `<div class="viscell">${f.img ? `<img src="/api/ai/vision/pictures/${esc(f.img)}" alt="">` : ''}<div><b>${esc(f.name)}</b> · ${esc(fmtTime(f.at))}</div><div class="small">${esc(f.what)}</div><div class="muted small">${esc(VPRIO[f.priority] || '')}: ${esc(f.ruleText)}</div></div>`).join('')}</div></div>` : ''}
    <form class="panel card aiwbox" id="visF"><input type="text" id="visIn" dir="auto" maxlength="300" autocomplete="off" placeholder="Search the cameras and recordings, e.g. white truck at gate 2 after 10 pm" value="${esc($('#visIn')?.value || '')}"${run ? '' : ' disabled'}>
      <label class="ck small"><input type="checkbox" id="visSum"${a.textReady ? '' : ' disabled'}> Summarise</label><button class="btn pri"${run ? '' : ' disabled'}>Search</button></form>
    <div id="visRes">${AIWFind ? `<div class="panel card"><div class="muted small">“${esc(AIWFind.q)}” · ${esc(AIWFind.period)} · ${AIWFind.hits.length} found${AIWFind.model ? ' · checked by the AI model' : ''}</div>
      ${AIWFind.summary ? `<div class="aiwans" dir="auto">${esc(AIWFind.summary)}</div>` : ''}
      <div class="visgrid">${AIWFind.hits.map(h => `<div class="viscell">${h.img ? `<img src="/api/ai/vision/pictures/${esc(h.img)}" alt="">` : ''}<div><b>${esc(h.name)}</b> · ${esc(fmtTime(h.at))}</div><div class="small">${esc(h.text)}</div>${h.rec ? `<a class="small" href="#recordings">In recording, at ${Math.floor(h.offset / 60)}:${String(Math.floor(h.offset % 60)).padStart(2, '0')}</a>` : ''}</div>`).join('') || '<p class="muted" style="margin:0">Nothing matches.</p>'}</div></div>` : ''}</div>`;
}
function aiwVisionWire() {
  if ($('#visF')) $('#visF').onsubmit = async e => { e.preventDefault(); const t = $('#visIn').value.trim(); if (!t) return; const btn = $('#visF .btn'); btn.disabled = true; btn.textContent = 'Searching…';
    try { AIWFind = { q: t, ...(await api('POST', '/api/ai/vision/search', { text: t, summary: $('#visSum').checked })) }; aiwDraw(); } catch (err) { toast(err.message, 'bad'); btn.disabled = false; btn.textContent = 'Search'; } };
  if ($('#visRules')) $('#visRules').onclick = () => {
    const rules = (AIW.vision.rules || []).map(r => ({ ...r }));
    const cams = D.sources.filter(x => ['stream', 'hdmi'].includes(x.type));
    const row = (r, i) => `<div class="visrule" data-i="${i}"><input type="text" class="vrT" maxlength="200" value="${esc(r.text || '')}" placeholder="a person in the car park">
      <select class="vrS"><option value="">Every watched camera</option>${cams.map(x => `<option value="${esc(x.id)}"${(r.sources || [])[0] === x.id ? ' selected' : ''}>${esc(x.name)}</option>`).join('')}</select>
      <input type="time" class="vrF" value="${esc(r.from || '')}" title="From"><input type="time" class="vrTo" value="${esc(r.to || '')}" title="To">
      <select class="vrP">${[1, 2, 3].map(p => `<option value="${p}"${(r.priority || 2) === p ? ' selected' : ''}>${VPRIO[p]}</option>`).join('')}</select>
      <label class="ck small" title="Put the camera on the wall at once, without waiting for the operator"><input type="checkbox" class="vrW"${r.onWall ? ' checked' : ''}> On the wall at once</label><button type="button" class="btn sm vrX">Remove</button></div>`;
    modal('What the AI looks for', `<p class="muted" style="margin:0">Plain words, one thing per line. Leave the times empty for always. “On the wall at once” acts without the operator: use it only for what is always urgent.</p><div id="vrL">${rules.map(row).join('')}</div><button type="button" class="btn sm" id="vrAdd">Add</button>`,
      async () => { const list = $$('.visrule').map(el => ({ id: rules[+el.dataset.i]?.id || '', text: el.querySelector('.vrT').value, sources: el.querySelector('.vrS').value ? [el.querySelector('.vrS').value] : [], from: el.querySelector('.vrF').value, to: el.querySelector('.vrTo').value, priority: +el.querySelector('.vrP').value, onWall: el.querySelector('.vrW').checked, on: true })).filter(r => r.text.trim());
        AIW.vision = await api('PUT', '/api/ai/vision/rules', list); aiwDraw(); });
    const wire = () => $$('.vrX').forEach(b => b.onclick = () => b.closest('.visrule').remove());
    $('#vrAdd').onclick = () => { rules.push({ text: '', priority: 2 }); $('#vrL').insertAdjacentHTML('beforeend', row(rules[rules.length - 1], rules.length - 1)); wire(); }; wire();
  };
  if ($('#visSet')) $('#visSet').onclick = () => {
    const c = AIW.cfg, box = !!c.visionUrl, cams = D.sources.filter(x => ['stream', 'hdmi'].includes(x.type));
    const vm = (c.models || []).filter(m => m.kind === 'vision');
    modal('Vision AI set-up', `<label class="ck"><input type="checkbox" id="vsOn"${c.visionOn ? ' checked' : ''}> Vision AI on</label>
      <div class="f"><span>Where it runs</span><label class="ck"><input type="radio" name="vsW" value="pc"${box ? '' : ' checked'}> This controller</label><label class="ck"><input type="radio" name="vsW" value="box"${box ? ' checked' : ''}> A separate Hipersign AI computer</label></div>
      <label class="f"><span>Vision model on this controller</span><select id="vsM"><option value="">Choose</option>${vm.map(m => `<option value="${m.id}"${c.visionModel === m.id ? ' selected' : ''}>${esc(m.name)}${m.installed ? '' : ' (download it under Meeting room → Meeting AI → Models)'}</option>`).join('')}</select></label>
      <div class="g2"><label class="f"><span>AI computer address</span><input type="text" id="vsU" value="${esc(c.visionUrl || '')}" placeholder="http://192.168.1.50:8090"></label><label class="f"><span>Its key</span><input type="password" id="vsK" placeholder="${c.visionKeySet ? 'unchanged' : ''}"></label></div>
      <hr><label class="ck"><input type="checkbox" id="vsWatch"${c.watchOn ? ' checked' : ''}> Watch the cameras</label>
      <div class="g2"><label class="f"><span>Each camera about every (seconds)</span><input type="number" id="vsSec" min="10" max="3600" value="${c.watchSec || 60}"></label>
      <label class="f"><span>Describe recordings for search, a frame every (seconds)</span><input type="number" id="vsIdx" min="2" max="120" value="${c.indexEverySec || 10}"></label></div>
      <label class="ck"><input type="checkbox" id="vsRec"${c.indexRecordings ? ' checked' : ''}> Describe recordings for search</label>
      <div class="f"><span>Cameras to watch (none ticked = every camera and capture input)</span><div class="vscams">${cams.map(x => `<label class="ck small"><input type="checkbox" class="vsC" value="${esc(x.id)}"${(c.watchSources || []).includes(x.id) ? ' checked' : ''}> ${esc(x.name)}</label>`).join('')}</div></div>
      <p class="muted small">${esc(c.visionNeeds || '')}</p>`,
      async () => { const b = $$('[name=vsW]').find(r => r.checked).value === 'box';
        const body = { visionOn: $('#vsOn').checked, visionModel: $('#vsM').value, visionUrl: b ? $('#vsU').value.trim() : '', watchOn: $('#vsWatch').checked, watchSec: +$('#vsSec').value, indexRecordings: $('#vsRec').checked, indexEverySec: +$('#vsIdx').value, watchSources: $$('.vsC').filter(x => x.checked).map(x => x.value) };
        if ($('#vsK').value) body.visionKey = $('#vsK').value;
        if (b && !body.visionUrl) throw new Error('Type the AI computer\'s address.');
        await api('PUT', '/api/ai', body); aiwLoad(); });
  };
}
// 12 Dec 2026: the private AI's settings on its own page (Wall Pro), not under Meet Pro: on or off, the models,
// the graphics, shift report times, and the models and AI pack themselves. The meeting-room parts stay under Meet Pro.
let AIWSetDirty = false;
function aiwSettings(a) {
  AI = a.cfg; const H = AI.hardware || {};
  const opt = kind => `<option value="">None</option>` + AI.models.filter(m => m.kind === kind).map(m => `<option value="${m.id}"${(kind === 'speech' ? AI.speechModel : AI.textModel) === m.id ? ' selected' : ''}>${esc(m.name)}${m.installed ? '' : ' (download it below)'}${AI.recommended[kind] === m.id ? ' · recommended' : ''}</option>`).join('');
  return `<section class="panel card aiwsec" id="aiwSet"><h2>Settings</h2>
    <p class="muted small">The same private AI serves Wall Pro and Meet Pro; captions, meeting notes and the room's voice commands are set under Meet Pro → Private AI.</p>
    <div class="muted small">This PC: graphics <b>${esc(H.graphics || '')}</b>${H.kind === 'card' ? ` (${H.gpuMemGb} GB)` : ''}, memory <b>${H.memGb ?? '?'} GB</b>.</div>
    <form id="aiwSetF" style="display:grid;gap:10px">
      <label class="ck"><input type="checkbox" id="awOn"${AI.on ? ' checked' : ''}${AI.licence?.allowed || AI.on ? '' : ' disabled'}> Private AI on</label>
      <div class="g2"><label class="f"><span>Text model (free wording, Explain, summaries)</span><select id="awTx">${opt('text')}</select></label><label class="f"><span>Speech model (voice commands)</span><select id="awSp">${opt('speech')}</select></label></div>
      <label class="ck"><input type="checkbox" id="awGpu"${AI.gpu ? ' checked' : ''}> Use the graphics card (off: the processor only)</label>
      <div class="g2"><label class="f"><span>Shift changes (a handover report is written at each, e.g. 07:00, 19:00)</span><input type="text" id="awShT" value="${esc(AI.shiftTimes || '')}" placeholder="07:00, 19:00"></label>
        <label class="ck" style="align-self:end"><input type="checkbox" id="awShE"${AI.shiftEmail ? ' checked' : ''}> Email the shift reports</label></div>
      <div class="row"><button class="btn pri">Save</button><button type="button" class="btn" id="awTest">Test the AI</button><span class="muted small" id="awTestR"></span></div></form>
    <h3>Models</h3><div class="scroll" id="aiModels">${aiModels()}</div>
    <div class="row" style="align-items:flex-end;flex-wrap:wrap"><label class="f" style="flex:1;margin:0;min-width:260px"><span>No internet? Copy models from a folder or USB stick</span><input type="text" id="aiDir" placeholder="E:\\models"></label><button type="button" class="btn" id="aiImp">Copy models</button></div>
    <div class="row" style="align-items:center;flex-wrap:wrap"><span class="muted">AI pack: ${AI.runtime.installed ? `<b>${esc(AI.runtime.version || '')}</b> installed` : '<b>not installed</b>: add the .wpa file from Hipersign'}</span>
      <label class="btn">${AI.runtime.installed ? 'Update the AI pack…' : 'Add the AI pack…'}<input type="file" id="aiPack" accept=".wpa" hidden></label></div><div id="aiProg"></div></section>`;
}
function aiwSettingsWire(a) {
  if (!$('#aiwSetF')) return;
  $('#aiwSetF').oninput = $('#aiwSetF').onchange = () => AIWSetDirty = true;
  $('#aiwSetF').onsubmit = async e => { e.preventDefault();
    try { await api('PUT', '/api/ai', { on: $('#awOn').checked, textModel: $('#awTx').value, speechModel: $('#awSp').value, gpu: $('#awGpu').checked, shiftTimes: $('#awShT').value, shiftEmail: $('#awShE').checked }); AIWSetDirty = false; toast('Private AI settings saved'); aiwLoad(); } catch (err) { fail(err); } };
  $('#awTest').onclick = async () => { const r = $('#awTestR'); r.textContent = 'Testing… (the first answer can take a minute)';
    try { const j = await api('POST', '/api/ai/test'); r.innerHTML = `Speech: ${esc(j.speech)} · Text: ${esc(j.text)}`; } catch (err) { r.textContent = err.message; } };
  aiWireModels();
  $('#aiImp').onclick = async () => { const b = $('#aiImp'); b.disabled = true; b.textContent = 'Copying and checking…';
    try { const j = await api('POST', '/api/ai/import', { folder: $('#aiDir').value }); toast(j.copied.length ? 'Copied: ' + j.copied.join(', ') : 'Nothing copied', j.copied.length ? '' : 'bad'); if (j.problems.length) fail(new Error(j.problems.join(' '))); }
    catch (err) { fail(err); } finally { b.disabled = false; b.textContent = 'Copy models'; aiwLoad(); } };
  $('#aiPack').onchange = async e => { const f = e.target.files[0]; if (!f) return; const fd = new FormData(); fd.append('file', f);
    try { const j = await uploadWithProgress('/api/ai/pack', fd, $('#aiProg'), `Installing ${f.name}`); toast(`AI pack ${j.version} installed`); } catch (err) { fail(err); } finally { $('#aiProg').innerHTML = ''; aiwLoad(); } };
}
document.addEventListener('click', e => { const s = e.target.closest('[data-aiwset]'); if (!s) return; e.preventDefault(); $('#aiwSet')?.scrollIntoView({ behavior: 'smooth', block: 'start' }); });
function renderWallAi(v) {
  v.innerHTML = `<div class="pghead"><div><h1>Control Room Private AI</h1><p>Runs only on this controller (or your own Hipersign AI computer). No internet, no cloud: video, voice and data never leave your site. Every command comes back as a suggestion that you apply.</p></div>${can(3) ? '<div class="row"><a class="btn" href="#" data-aiwset>Settings</a></div>' : ''}</div><div id="aiwBody"><div class="panel card muted">Loading…</div></div>`;
  aiwLoad(); clearInterval(AIWPoll); AIWPoll = setInterval(() => { if (U.page !== 'wallai') { clearInterval(AIWPoll); return; } aiwLoad(); }, 4000);
}
function aiwDraw() {
  const b = $('#aiwBody'); if (!b) return; const a = AIW || {}, keep = $('#aiwIn')?.value || '';
  const plan = a.pending && (!AIWPlan || AIWPlan.id !== a.pending.id) ? a.pending : AIWPlan;
  const ad = a.addon || {}, adPill = { purchased: ['', 'Add-on active'], trial: ['warn', 'Add-on: trial'], ended: ['bad', 'Add-on ended'], not: ['off', 'Add-on not purchased'] }[ad.status] || ['off', 'Add-on'];
  if (!setH(b, `<div class="panel card aiwstat"><div class="aiwstat-r"><span class="pill aiwpriv">🔒 Private · works offline</span><span class="pill ${adPill[0]}">${adPill[1]}</span>
      <span class="muted small">${esc(ad.detail || '')}${ad.quote ? ' <a href="#features">Licence &amp; features</a>' : ''}</span></div>
      ${a.blocker ? `<div class="aiwstat-r"><span class="pill bad">Off</span><span class="small">${esc(a.blocker)}</span>${can(3) ? '<a class="btn sm" href="#" data-aiwset>Open settings</a>' : ''}</div>` : '<div class="aiwstat-r"><span class="pill">On</span><span class="muted small">' + (a.textReady ? 'Text model running: free wording, Explain and summaries work.' : 'Usual commands and counted answers work; free wording needs the text model (Settings).') + '</span></div>'}
      ${a.hardware?.warn ? `<div class="aiwstat-r"><span class="pill warn">Hardware</span><span class="muted small">${esc(a.hardware.warn)}</span></div>` : ''}</div>
    ${(a.incidents || []).map(i => `<div class="panel card aiwinc"><div class="row" style="justify-content:space-between;align-items:flex-start"><div><div class="aiwinch">⚠ ${esc(i.headline)}</div><div class="muted small">Since ${esc(fmtTime(i.since))}</div></div><a class="btn sm" href="#alarms">Alarms</a></div>
      <p style="margin:8px 0">${esc(i.summary)}</p>
      ${i.sources.length ? `<div class="muted small">Related sources: ${esc(i.sources.map(id => src(id)?.name || id).join(', '))}</div>` : ''}
      ${AIWWhy[i.id] ? `<div class="aiwwhy" dir="auto"><b>AI reading (a suggestion to verify):</b> ${esc(AIWWhy[i.id])}</div>` : ''}
      ${(i.sops || []).map(p => `<div class="aiwsop"><div class="row" style="justify-content:space-between"><b>Procedure: ${esc(p.name)}</b><button type="button" class="btn sm" data-sopwall="${esc(i.id)}|${esc(p.id)}">Show steps on the wall</button></div>
        ${p.steps.map((st, n) => `<label class="aiwstep"><input type="checkbox" data-step="${esc(i.id)}|${esc(p.id)}|${n}"${p.done.includes(n) ? ' checked' : ''}> <span>${n + 1}. ${esc(st)}</span></label>`).join('')}</div>`).join('')}
      <div class="row" style="margin-top:10px">${i.suggestion ? `<button class="btn pri" data-aiw="apply" data-id="${esc(i.suggestion.id)}">${esc(i.suggestion.summary)}</button>` : ''}
        ${a.textReady ? `<button class="btn" data-why="${esc(i.id)}">Explain</button>` : ''}</div></div>`).join('')}
    <section class="panel card aiwsec"><h2>Command the wall</h2><p class="muted small">Type or say what to show, in English or Arabic.</p>
    <form class="aiwbox" id="aiwF"><input type="text" id="aiwIn" dir="auto" maxlength="400" autocomplete="off" placeholder="e.g. show cameras 12 to 16 on the left half" value="${esc(keep)}"${a.blocker ? ' disabled' : ''}>
      <button class="btn pri"${a.blocker ? ' disabled' : ''}>Send</button></form>
    <div class="aiwex"><span class="muted small">Try:</span>${AIW_EX.map(x => `<button type="button" class="chip" dir="auto" data-ex="${esc(x)}">${esc(x)}</button>`).join('')}</div>
    <div id="aiwPlan">${plan ? `<div class="panel card aiwplan"><div class="muted small">${plan === a.pending ? 'Heard by voice' : 'Suggestion'}: <span dir="auto">“${esc(plan.said)}”</span></div>
      <div class="aiwsum">${esc(plan.summary)}</div><div class="row"><button class="btn pri" data-aiw="apply" data-id="${esc(plan.id)}">Apply to the wall</button><button class="btn" data-aiw="cancel" data-id="${esc(plan.id)}">Cancel</button></div></div>` : ''}</div></section>
    <section class="panel card aiwsec"><h2>Ask the control room</h2><p class="muted small">Questions about what happened: faults, alarms, who did what. Counted from the event log.</p>
    <form class="aiwbox" id="aiqF"><input type="text" id="aiqIn" dir="auto" maxlength="500" autocomplete="off" placeholder="e.g. how often did camera 7 lose signal this week?" value="${esc($('#aiqIn')?.value || '')}"${a.blocker ? ' disabled' : ''}>
      <button class="btn pri"${a.blocker ? ' disabled' : ''}>Ask</button></form>
    <div class="aiwex"><span class="muted small">Try:</span>${AIW_Q.map(x => `<button type="button" class="chip" dir="auto" data-q="${esc(x)}">${esc(x)}</button>`).join('')}</div>
    <div id="aiqAns">${AIWAns ? `<div class="panel card aiwplan"><div class="muted small" dir="auto">“${esc(AIWAns.q)}” · ${esc(AIWAns.period)}${AIWAns.model ? ' · answered by the AI model' : ' · counted from the event log'}</div>
      <div class="aiwans" dir="auto">${esc(AIWAns.answer).replace(/\n/g, '<br>')}</div>
      ${AIWAns.events?.length ? `<details><summary class="muted small">The ${AIWAns.events.length} event${AIWAns.events.length === 1 ? '' : 's'} behind this answer</summary><table class="stack" style="margin-top:6px"><tbody>${AIWAns.events.map(e => `<tr><td>${esc(fmtTime(e.at))}</td><td>${esc(e.cat)}</td><td>${esc(e.text)}</td><td>${esc(e.user)}</td></tr>`).join('')}</tbody></table></details>` : ''}</div>` : ''}</div></section>
    <h2 class="aiwh">Reports</h2>
    <div class="panel card">${can(2) ? `<div class="row" style="margin-bottom:8px"><button class="btn" id="aiwShift">Write a shift handover report now</button><span class="muted small">Counted from the event log${a.textReady ? ', with a summary by the AI model' : ''}. Automatic times are set under Settings below.</span></div>` : ''}
      ${(() => { const R = a.reports || {}, inc = R.incidents || [], sh = R.shifts || [];
        return !inc.length && !sh.length ? '<p class="muted" style="margin:0">No reports yet. An incident report is written by itself when an incident ends.</p>' :
        `<table class="stack"><tbody>${inc.map(r => `<tr><td>${r.open ? '<span class="pill warn">Open</span>' : '<span class="pill">Incident</span>'}</td><td>${esc(r.meta?.headline || r.id)}</td><td class="muted">${esc(r.id.slice(0, 10))} ${esc(r.id.slice(11, 13))}:${esc(r.id.slice(13, 15))}${r.meta ? ` · ${r.meta.minutes} min` : ''}</td><td class="acts">${r.open ? '' : `<button class="btn sm" data-rep="${esc(r.id)}">Open</button>`}</td></tr>`).join('')}
          ${sh.map(r => `<tr><td><span class="pill">Shift</span></td><td>${esc(r.first || r.id)}</td><td class="muted">${esc(r.id.replace('_', ' '))}</td><td class="acts"><button class="btn sm" data-shrep="${esc(r.id)}">Open</button></td></tr>`).join('')}</tbody></table>`; })()}</div>
    ${aiwFeatures(a)}
    ${aiwVision(a)}
    <h2 class="aiwh">Procedures (SOP)</h2>
    <div class="panel card"><p class="muted" style="margin:0 0 8px">Your standard operating procedures. When an incident's alarm or problem contains a procedure's words (or comes from an alarm it is linked to), its steps show on the incident as a checklist; each tick goes into the incident report.</p>
      ${(a.sops || []).length ? `<table class="stack"><tbody>${a.sops.map(p => `<tr><td><b>${esc(p.name)}</b></td><td class="muted">${esc([p.match, ...(p.alarms || []).map(id => (D.alarmRules || []).find(r => r.id === id)?.name).filter(Boolean)].filter(Boolean).join(', ') || '—')}</td><td>${p.steps.length} steps</td><td class="acts">${can(2) ? `<button class="btn sm" data-sope="${esc(p.id)}">Edit</button> <button class="btn sm" data-sopd="${esc(p.id)}">Delete</button>` : ''}</td></tr>`).join('')}</tbody></table>` : '<p class="muted" style="margin:0">No procedures yet.</p>'}
      ${can(2) ? '<button class="btn" id="sopAdd" style="margin-top:8px">Add a procedure</button>' : ''}</div>
    <div class="panel card"><h3>Done recently</h3>${(a.recent || []).length ? `<table class="stack"><thead><tr><th>When</th><th>Command</th><th>What was done</th><th>By</th></tr></thead><tbody>${a.recent.map(r => `<tr><td>${esc(fmtTime(r.at))}</td><td dir="auto">${esc(r.said)}</td><td>${esc(r.summary)}</td><td>${esc(r.by)}</td></tr>`).join('')}</tbody></table>` : '<p class="muted" style="margin:0">Nothing yet.</p>'}
      <p class="muted small" style="margin:10px 0 0">Placed sources go into a copy called “AI view”, so your saved layouts never change; “go back” returns to the layout before. By voice: switch on Voice commands under Meet Pro → Private AI, then say “Wall Pro, show cameras 1 to 4 on the left”, and “Wall Pro, confirm”.${a.textReady ? '' : ' Free wording needs the AI text model; the usual commands in English and Arabic work without it.'}</p></div>
    ${can(3) && a.cfg ? aiwSettings(a) : ''}`)) return;
  aiwSettingsWire(a);
  $('#aiwF').onsubmit = async e => { e.preventDefault(); const t = $('#aiwIn').value.trim(); if (!t) return;
    try { AIWPlan = await api('POST', '/api/ai/wall/ask', { text: t, wall: U.wallId || '' }); $('#aiwIn').value = ''; aiwDraw(); } catch (err) { toast(err.message, 'bad'); } };
  b.querySelectorAll('[data-ex]').forEach(x => x.onclick = () => { $('#aiwIn').value = x.dataset.ex; $('#aiwIn').focus(); });
  b.querySelectorAll('[data-why]').forEach(x => x.onclick = async () => { x.disabled = true; x.textContent = 'Thinking…';
    try { AIWWhy[x.dataset.why] = (await api('POST', `/api/ai/wall/incidents/${x.dataset.why}/explain`, { arabic: (D.settings?.lang || '').startsWith('ar') })).text; aiwDraw(); } catch (err) { toast(err.message, 'bad'); x.disabled = false; x.textContent = 'Explain'; } });
  if ($('#aiwShift')) $('#aiwShift').onclick = async () => { const x = $('#aiwShift'); x.disabled = true; x.textContent = 'Writing…';
    try { const r = await api('POST', '/api/ai/shift', {}); repView('Shift report', r.text); aiwLoad(); } catch (err) { toast(err.message, 'bad'); } x.disabled = false; x.textContent = 'Write a shift handover report now'; };
  b.querySelectorAll('[data-rep]').forEach(x => x.onclick = async () => { try { repView('Incident report', (await api('GET', '/api/ai/wall/reports/' + x.dataset.rep)).text, '/api/ai/wall/reports/' + x.dataset.rep + '/'); } catch (err) { toast(err.message, 'bad'); } });
  b.querySelectorAll('[data-shrep]').forEach(x => x.onclick = async () => repView('Shift report', await (await fetch('/api/ai/shifts/' + x.dataset.shrep)).text()));
  b.querySelectorAll('[data-step]').forEach(x => x.onchange = async () => { const [inc, sop, step] = x.dataset.step.split('|');
    try { await api('POST', `/api/ai/wall/incidents/${inc}/step`, { sop, step: +step, done: x.checked }); } catch (err) { toast(err.message, 'bad'); x.checked = !x.checked; } });
  b.querySelectorAll('[data-sopwall]').forEach(x => x.onclick = async () => { const [inc, sop] = x.dataset.sopwall.split('|');
    try { await api('POST', `/api/ai/wall/incidents/${inc}/sop-wall`, { sop }); toast('Steps on the wall for 10 minutes'); } catch (err) { toast(err.message, 'bad'); } });
  const sopSave = async list => { AIW.sops = await api('PUT', '/api/ai/sops', list); aiwDraw(); };
  const sopEdit = p => { p = p || { name: '', match: '', alarms: [], steps: [] };
    modal(p.id ? 'Edit procedure' : 'Add a procedure', `<label class="f"><span>Name</span><input type="text" id="sopN" maxlength="100" value="${esc(p.name)}" placeholder="Fire response"></label>
      <label class="f"><span>Starts when an alarm or problem contains (words, comma-separated)</span><input type="text" id="sopM" maxlength="300" value="${esc(p.match)}" placeholder="fire, smoke"></label>
      ${(D.alarmRules || []).length ? `<div class="f"><span>Or comes from these alarms</span>${D.alarmRules.map(r => `<label class="ck"><input type="checkbox" class="sopA" value="${esc(r.id)}"${(p.alarms || []).includes(r.id) ? ' checked' : ''}> ${esc(r.name)}</label>`).join('')}</div>` : ''}
      <label class="f"><span>Steps, one per line</span><textarea id="sopS" rows="8" placeholder="Confirm on the zone cameras&#10;Call the fire brigade&#10;Start the evacuation announcement">${esc(p.steps.join('\n'))}</textarea></label>`,
      async () => { const list = (AIW.sops || []).filter(x => x.id !== p.id);
        list.push({ id: p.id || '', name: $('#sopN').value, match: $('#sopM').value, alarms: $$('.sopA').filter(c => c.checked).map(c => c.value), steps: $('#sopS').value.split('\n') });
        await sopSave(list); });
  };
  if ($('#sopAdd')) $('#sopAdd').onclick = () => sopEdit();
  b.querySelectorAll('[data-sope]').forEach(x => x.onclick = () => sopEdit(AIW.sops.find(p => p.id === x.dataset.sope)));
  b.querySelectorAll('[data-sopd]').forEach(x => x.onclick = async () => { if (!(await askBox('Delete this procedure?', '', 'Delete', 'Cancel', true))) return; try { await sopSave(AIW.sops.filter(p => p.id !== x.dataset.sopd)); } catch (err) { toast(err.message, 'bad'); } });
  aiwVisionWire(); aiwFeaturesWire();
  b.querySelectorAll('[data-q]').forEach(x => x.onclick = () => { $('#aiqIn').value = x.dataset.q; $('#aiqIn').focus(); });
  $('#aiqF').onsubmit = async e => { e.preventDefault(); const t = $('#aiqIn').value.trim(); if (!t) return;
    const btn = $('#aiqF .btn'); btn.disabled = true; btn.textContent = 'Thinking…';
    try { AIWAns = { q: t, ...(await api('POST', '/api/ai/wall/question', { text: t })) }; aiwDraw(); } catch (err) { toast(err.message, 'bad'); btn.disabled = false; btn.textContent = 'Ask'; } };
  b.querySelectorAll('[data-aiw]').forEach(x => x.onclick = async () => {
    try {
      if (x.dataset.aiw === 'apply') { const r = await api('POST', '/api/ai/wall/apply', { id: x.dataset.id }); toast(r.result); }
      else await api('POST', '/api/ai/wall/cancel', { id: x.dataset.id });
    } catch (err) { toast(err.message, 'bad'); }
    AIWPlan = null; aiwLoad();
  });
}
// 12 Dec 2026: a report (Markdown from the server) shown as a page: headings, bullets, bold and the wall pictures.
function mdLite(t, imgBase) {
  return t.split('\n').map(l => {
    const img = l.match(/^!\[[^\]]*\]\(([\w\-.]+\.jpg)\)$/); if (img && imgBase) return `<img src="${esc(imgBase + img[1])}" alt="" style="max-width:100%;border-radius:8px;margin:6px 0">`;
    let h = esc(l).replace(/\*\*(.+?)\*\*/g, '<b>$1</b>').replace(/_(.+?)_$/, '<i class="muted">$1</i>');
    if (/^# /.test(l)) return `<h2 style="margin:4px 0">${h.slice(2)}</h2>`; if (/^## /.test(l)) return `<h3 style="margin:14px 0 4px">${h.slice(3)}</h3>`;
    if (/^- /.test(l)) return `<div style="padding-left:14px;text-indent:-10px">• ${h.slice(2)}</div>`;
    return l.trim() ? `<p style="margin:4px 0">${h}</p>` : '';
  }).join('');
}
function repView(title, text, imgBase) {
  modal(title, `<div style="max-height:65vh;overflow:auto" dir="auto">${mdLite(text, imgBase)}</div><div class="row" style="margin-top:8px"><button type="button" class="btn sm" id="repDl">Download</button></div>`);
  $('#repDl').onclick = () => { const a = document.createElement('a'); a.href = URL.createObjectURL(new Blob([text], { type: 'text/markdown' })); a.download = title.toLowerCase().replace(/ /g, '-') + '.md'; a.click(); };
}
function renderAlarms(v) {
  const ed = can(2), op = can(1), rules = D.alarmRules || [], act = D.alarms || [];
  const host = location.origin;
  v.innerHTML = `<div class="pghead"><div><h1>Alarms</h1><p>${act.length ? `${act.length} alarm${act.length > 1 ? 's' : ''} on now` : 'No alarms on now'} · ${rules.length} rule${rules.length === 1 ? '' : 's'}</p></div>${ed ? '<button class="btn pri" data-act="newalarm">Add alarm rule</button>' : ''}</div>
  ${act.map(a => `<div class="panel alarmcard${a.acked ? '' : ' new'}"><div><b>${esc(a.name)}</b><span class="muted"> · since ${esc(fmtTime(a.since))}${a.acked ? ` · acknowledged by ${esc(a.ackedBy)}` : ''}</span><div>${esc(a.reason)}</div></div>
    ${op ? `<div class="row">${a.acked ? '' : `<button class="btn" data-act="alarmack" data-id="${esc(a.id)}">Acknowledge</button>`}<button class="btn pri" data-act="alarmclear" data-id="${esc(a.id)}">Clear alarm</button></div>` : ''}</div>`).join('')}
  <div class="panel scroll"><table class="stack"><thead><tr><th>Alarm</th><th>Starts when</th><th>What happens</th><th>Ends</th><th></th></tr></thead><tbody>${rules.map(r => `<tr><td><b>${esc(r.name)}</b>${r.on ? '' : ' <span class="pill off">Off</span>'}${r.priority > 1 ? ` <span class="pill">Priority ${r.priority}</span>` : ''}</td>
    <td>${esc(TRIG[r.trigger] || r.trigger)}${r.source ? ': ' + esc(src(r.source)?.name || '') : ''}</td><td>${esc(alarmWhat(r))}</td>
    <td>${r.clearAfterSec ? `After ${r.clearAfterSec} s` : r.trigger === 'signal-lost' && r.clearOnBack ? 'When the signal is back' : (r.trigger === 'frozen' || r.trigger === 'black') && r.clearOnBack ? 'When the picture is back' : r.trigger === 'display-lost' && r.clearOnBack ? 'When the display is back' : 'When cleared'}</td>
    <td class="acts">${op ? `<button class="btn sm" data-act="alarmtest" data-id="${esc(r.id)}">Test</button> ` : ''}${ed ? `<button class="btn sm" data-act="editalarm" data-id="${esc(r.id)}">Edit</button> <button class="btn sm" data-act="delalarm" data-id="${esc(r.id)}">Delete</button>` : ''}</td></tr>`).join('') || `<tr><td colspan="5" class="muted">No alarm rules yet.${ed ? ' Add one to switch the wall to a camera layout when a fire panel, access control, VMS or SCADA system calls Wall Pro, or when an input loses its picture.' : ''}</td></tr>`}</tbody></table></div>
  <div class="panel card" style="margin-top:16px"><h3>Starting an alarm from another system</h3>
  <p class="muted" style="margin:0">Most fire panels, access control, VMS (Milestone, Genetec, Hikvision) and SCADA systems can call a web address when an event happens. Use the alarm's name:</p>
  <code class="blk">${esc(host)}/api/alarm/<b>Fire%20zone%203</b>?key=${can(3) ? esc(D.settings.apiKey) : '&lt;API key&gt;'}
${esc(host)}/api/alarm/<b>Fire%20zone%203</b>?key=…&amp;state=clear</code>
  <p class="muted" style="margin:0">Control systems over Telnet or RS232: <code class="k">ALARM Fire zone 3</code>, <code class="k">ALARM Fire zone 3 CLEAR</code>, <code class="k">ALARMS?</code>. An optional <code class="k">&amp;reason=…</code> shows on the alarm.</p></div>`;
}
function alarmModal(r) {
  const ed = !!r; r = r || { trigger: 'webhook', screensOn: true, notify: true, clearOnBack: true, priority: 1, on: true, highlight: [], commands: [] };
  const sources = D.sources.filter(s => !['share', 'welcome'].includes(s.type));
  modal(ed ? 'Edit ' + r.name : 'Add alarm rule', `<div class="g2"><label class="f"><span>Name (used in the web address and commands)</span><input type="text" id="arN" value="${esc(r.name || '')}" maxlength="80" placeholder="Fire zone 3"></label>
    <label class="f"><span>Starts when</span><select id="arT">${Object.entries(TRIG).map(([k, l]) => `<option value="${k}"${r.trigger === k ? ' selected' : ''}>${l}</option>`).join('')}</select></label></div>
    <label class="f" id="arSs"><span>Seconds the picture must stay frozen or black</span><input type="number" id="arSe" min="3" max="3600" value="${r.secs || 10}"></label>
    <label class="f" id="arSw"><span>Source to watch</span><select id="arS"><option value="">Choose…</option>${sources.map(s => `<option value="${esc(s.id)}"${r.source === s.id ? ' selected' : ''}>${esc(s.name)}</option>`).join('')}</select></label>
    <h3 style="margin:4px 0 0">What happens</h3>
    <label class="f"><span>Put this layout on the wall (the previous one comes back after)</span><select id="arL"><option value="">Keep the wall as it is</option>${(D.allLayouts || D.layouts).map(l => `<option value="${esc(l.id)}"${r.layout === l.id ? ' selected' : ''}>${(D.walls || []).length > 1 ? esc(wallOfLay(l)?.name || '') + ': ' : ''}${esc(l.name)}</option>`).join('')}</select></label>
    <div class="f rights"><span>Outline these sources in blinking red</span><div class="glist">${sources.map(s => `<label class="ck"><input type="checkbox" data-hl="${esc(s.id)}"${r.highlight?.includes(s.id) ? ' checked' : ''}>${esc(s.name)}</label>`).join('')}</div></div>
    <label class="f"><span>Emergency message across the wall while the alarm is on (optional)</span><input type="text" id="arM" maxlength="300" value="${esc(r.message || '')}" placeholder="Fire alarm: leave the building by the nearest exit"></label>
    <div class="g2"><label class="f"><span>Record while the alarm is on</span><select id="arR"><option value="">No</option><option value="wall"${r.record === 'wall' ? ' selected' : ''}>The wall (the wall of the alarm layout)</option><option value="source"${r.record === 'source' ? ' selected' : ''}>The watched source</option></select></label>
    <label class="f"><span>For how long</span><select id="arRm">${[[0, 'Until the alarm is cleared (at most 2 hours)'], [5, '5 minutes'], [10, '10 minutes'], [30, '30 minutes'], [60, '1 hour']].map(([m, l]) => `<option value="${m}"${(r.recordMin || 0) === m ? ' selected' : ''}>${l}</option>`).join('')}</select></label></div>
    <label class="f"><span>Control commands to run, one per line (optional)</span><textarea id="arC" rows="3" placeholder='PTZ "Gate camera" PRESET Gate&#10;AUDIO VOLUME 80'>${esc((r.commands || []).join('\n'))}</textarea></label>
    <div class="row" style="flex-wrap:wrap;gap:14px"><label class="ck"><input type="checkbox" id="arSo"${r.screensOn ? ' checked' : ''}>Switch the screens on</label><label class="ck"><input type="checkbox" id="arNo"${r.notify ? ' checked' : ''}>Send the alert email and webhook</label><label class="ck"><input type="checkbox" id="arOn"${r.on ? ' checked' : ''}>Rule switched on</label></div>
    <h3 style="margin:4px 0 0">Ends</h3>
    <div class="g2"><label class="f"><span>Clear by itself after, seconds (0 = when cleared)</span><input type="number" id="arCa" min="0" max="86400" value="${r.clearAfterSec || 0}"></label>
    <label class="f"><span>Priority (higher takes the wall)</span><input type="number" id="arP" min="1" max="9" value="${r.priority || 1}"></label></div>
    <label class="ck" id="arBw"><input type="checkbox" id="arB"${r.clearOnBack ? ' checked' : ''}>Clear by itself when the signal, picture or display is back</label>`,
    async () => {
      await api('POST', '/api/alarms', { id: r.id, name: $('#arN').value, trigger: $('#arT').value, source: $('#arS').value || null, layout: $('#arL').value || null,
        highlight: $$('[data-hl]').filter(c => c.checked).map(c => c.dataset.hl), commands: $('#arC').value.split('\n').map(x => x.trim()).filter(Boolean),
        screensOn: $('#arSo').checked, notify: $('#arNo').checked, on: $('#arOn').checked, clearAfterSec: +$('#arCa').value || 0, priority: +$('#arP').value || 1, clearOnBack: $('#arB').checked, secs: +$('#arSe').value || 10, message: $('#arM').value, record: $('#arR').value, recordMin: +$('#arRm').value || 0 });
      toast(ed ? 'Saved' : 'Alarm rule added');
    }, ed ? 'Save' : 'Add rule');
  const sync = () => { const t = $('#arT').value; const srcT = t.startsWith('signal') || t === 'frozen' || t === 'black'; $('#arR').querySelector('[value=source]').disabled = !srcT; if (!srcT && $('#arR').value === 'source') $('#arR').value = 'wall'; $('#arSw').hidden = !(t.startsWith('signal') || t === 'frozen' || t === 'black'); $('#arSs').hidden = !(t === 'frozen' || t === 'black'); $('#arBw').hidden = !(t === 'signal-lost' || t === 'frozen' || t === 'black' || t === 'display-lost'); };
  $('#arT').onchange = sync; sync();
}

// ---------- 1.3 recordings ----------
let RECS = null;
const fmtBytes = b => b == null || b < 0 ? '—' : b >= 1e12 ? (b / 1e12).toFixed(2) + ' TB' : b >= 1e9 ? (b / 1e9).toFixed(1) + ' GB' : b >= 1e6 ? Math.round(b / 1e6) + ' MB' : b === 0 ? '0 kB' : Math.max(1, Math.round(b / 1e3)) + ' kB';
const fmtLen = s => { s = Math.max(0, Math.round(s)); const h = Math.floor(s / 3600), m = Math.floor(s % 3600 / 60), x = s % 60; return (h ? h + ':' + String(m).padStart(2, '0') : m) + ':' + String(x).padStart(2, '0'); };
const recWall = id => (D.walls || []).find(w => w.id === id) || { ...D.wall, id: 'main' };
function recWhat(r) {
  if (r.kind === 'source') return 'Source: ' + (src(r.src)?.name || 'removed source');
  const w = recWall(r.wall).name;
  if (r.kind === 'wall') return 'Whole wall' + ((D.walls || []).length > 1 ? ': ' + w : '');
  return `Part of ${w}: ${Math.round(r.x * 100)}, ${Math.round(r.y * 100)} · ${Math.round(r.w * 100)} × ${Math.round(r.h * 100)} %`;
}
async function renderRecordings(v) {
  if (!$('#recB')) {
    v.innerHTML = `<div class="pghead"><div><h1>Recordings</h1><p id="recSum">&nbsp;</p></div><div class="row">
      <a class="btn" href="/api/snapshot.png${U.wallId && U.wallId !== 'main' ? '?wall=' + encodeURIComponent(U.wallId) : ''}" download title="A full-quality picture of what the wall shows now">Picture of the wall (PNG)</a>
      ${can(1) ? '<button class="btn pri" data-act="recnew" id="recNewB">Record…</button>' : ''}</div></div>
      ${proNote('Recording')}<div id="recLive"></div>
      <div class="panel scroll"><table class="stack"><thead><tr><th>Recording</th><th>What</th><th>Started</th><th>Length</th><th>Size</th><th>By</th><th></th></tr></thead><tbody id="recB"><tr><td colspan="7"><div class="spin"></div></td></tr></tbody></table></div>
      <div id="recSet"></div>`;
    clearInterval(snapTimer); snapTimer = setInterval(() => { if (U.page === 'recordings' && $('#recB')) loadRecordings(); else { clearInterval(snapTimer); snapTimer = null; } }, 2000);
  }
  await loadRecordings();
}
async function loadRecordings() {
  try { RECS = await api('GET', '/api/recordings'); } catch (e) { return; }
  if (!$('#recB')) return;
  const st = RECS.storage, list = RECS.recordings, on = list.filter(r => r.state === 'recording');
  if ($('#recNewB')) $('#recNewB').hidden = !RECS.canRecord;
  $('#recSum').textContent = `${on.length ? on.length + ' recording now · ' : ''}${list.length} recording${list.length === 1 ? '' : 's'} · ${fmtBytes(st.used)} used · ${st.free >= 0 ? fmtBytes(st.free) + ' free' : 'free space unknown'} in ${st.dir}`;
  setH($('#recLive'), on.map(r => `<div class="panel alarmcard new reccard"><div><b><span class="recdot"></span>${esc(r.name)}</b><span class="muted"> · ${esc(recWhat(r))} · ${r.width}×${r.height}, ${r.fps} fps${r.encoder ? ' · ' + esc(r.encoder) : ''}</span>
    <div>${fmtLen(r.seconds)} · ${fmtBytes(r.bytes)} · started by ${r.trigger === 'manual' ? esc(r.by) : r.trigger === 'alarm' ? 'an alarm' : 'a schedule'}${r.stopAt ? ' · stops at ' + new Date(r.stopAt).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' }) : ''}</div>
    ${r.liveFps != null && r.liveFps < r.fps * 0.8 ? `<div class="twarn">Recording at ${r.liveFps} frames a second instead of ${r.fps}: the controller is too busy. Record a smaller part, fewer frames a second, or fewer recordings at once.</div>` : ''}</div>
    ${can(1) ? `<div class="row"><button class="btn pri" data-act="recstop" data-id="${esc(r.id)}">Stop</button></div>` : ''}</div>`).join(''));
  const done = list.filter(r => r.state !== 'recording');
  setH($('#recB'), done.map(r => `<tr><td><b>${esc(r.name)}</b>${r.state === 'failed' ? ` <span class="pill bad" title="${esc(r.error || '')}">Stopped by a problem</span>` : ''}${r.files.length > 1 ? ` <span class="pill">${r.files.length} pieces</span>` : ''}${r.keep ? ' <span class="pill ok" title="Not deleted by the clean-up rules">Kept</span>' : ''}${r.hasSound ? ' <span class="pill" title="Has the sound the controller played">Sound</span>' : r.sound ? ' <span class="pill" title="No sound device could be recorded">No sound</span>' : ''}${recExportsHtml(r)}${r.trigger !== 'manual' ? ` <span class="pill">${r.trigger === 'alarm' ? 'Alarm' : 'Schedule'}</span>` : ''}</td>
    <td>${esc(recWhat(r))}</td><td>${esc(fmtTime(r.started))}</td><td>${fmtLen(r.seconds)}</td><td>${fmtBytes(r.bytes)}</td><td>${esc(r.by)}</td>
    <td class="acts">${r.saving ? '<span class="muted">Saving…</span>' : r.files.length ? `<button class="btn sm" data-act="recplay" data-id="${esc(r.id)}">Play</button> <button class="btn sm" data-act="recdl" data-id="${esc(r.id)}">Download</button> <button class="btn sm" data-act="recexp" data-id="${esc(r.id)}" title="One MP4 of the whole recording or a part of it; or show it on the wall">Export…</button>` : '<span class="muted">No video</span>'}${can(2) ? ` <button class="btn sm" data-act="reckeep" data-id="${esc(r.id)}" title="${r.keep ? 'Let the clean-up rules delete it' : 'Never delete it automatically'}">${r.keep ? 'Unkeep' : 'Keep'}</button> <button class="btn sm" data-act="recren" data-id="${esc(r.id)}">Rename</button> <button class="btn sm" data-act="recdel" data-id="${esc(r.id)}">Delete</button>` : ''}</td></tr>`).join('')
    || `<tr><td colspan="7" class="muted">${on.length ? 'Finished recordings appear here.' : 'No recordings yet.'}${can(1) && !list.length ? ' Record the whole wall, part of it or one source; the video is saved as MP4 on this controller.' : ''}</td></tr>`);
  if (can(3) && !$('#recSet').dataset.on) {
    const s = RECS.settings;
    $('#recSet').dataset.on = '1';
    $('#recSet').innerHTML = `<div class="panel card" style="margin-top:16px"><h3>Where and how recordings are saved</h3>
      <div class="g2"><label class="f"><span>Folder (empty = recordings in the Wall Pro data folder). A second drive is best.</span><input type="text" id="rsD" value="${esc(s.dir)}" placeholder="D:\\Recordings"></label>
      <label class="f"><span>Quality</span><select id="rsQ">${[['low', 'Low (smallest files)'], ['standard', 'Standard'], ['high', 'High (sharp text, larger files)']].map(([k, l]) => `<option value="${k}"${s.recordQuality === k ? ' selected' : ''}>${l}</option>`).join('')}</select></label>
      <label class="f"><span>Frames per second</span><select id="rsF">${[10, 15, 25, 30, 50, 60].map(f => `<option${s.recordFps === f ? ' selected' : ''}>${f}</option>`).join('')}</select></label>
      <label class="f"><span>Length of each file, minutes (a power cut loses at most the file being written)</span><input type="number" id="rsP" min="1" max="120" value="${s.recordPieceMin}"></label></div>
      <label class="ck"><input type="checkbox" id="rsS"${s.recordSound ? ' checked' : ''}>Record the sound the controller plays (the recorded source's speakers, or the default speakers for a wall)</label>
      <h3 style="margin:6px 0 0">Clean-up</h3>
      <div class="g2"><label class="f"><span>Delete recordings older than, days (0 = never)</span><input type="number" id="rsK" min="0" max="3650" value="${s.recordKeepDays}"></label>
      <label class="f"><span>Keep the folder under, GB (0 = no limit; the oldest go first)</span><input type="number" id="rsG" min="0" max="100000" value="${s.recordMaxGB}"></label></div>
      <label class="ck"><input type="checkbox" id="rsR"${s.recordMakeRoom ? ' checked' : ''}>When the drive is nearly full while recording, delete the oldest recordings to make room</label>
      <p class="muted" style="margin:0;font-size:12.5px">Recordings marked Keep are never deleted by these rules. If the drive still fills up, recordings stop at 500 MB free and an alert is sent.</p>
      <div class="row"><button class="btn" data-act="recset">Save</button><span class="muted" style="font-size:12.5px">About ${fmtBytes(recRate(s.recordQuality, s.recordFps) * 3600)} an hour for a 1080p recording.</span></div></div>`;
  }
}
// Exports of a recording, under its name: being made, ready (download, on the wall), failed.
function recExportsHtml(r) {
  if (!r.exports?.length) return '';
  return '<div class="recexps">' + r.exports.map(x => {
    const url = `/api/recordings/${encodeURIComponent(r.id)}/exports/${encodeURIComponent(x.id)}`;
    const st = x.state === 'working' ? '<span class="muted">being made…</span>'
      : x.state === 'failed' ? `<span class="pill bad" title="${esc(x.error || '')}">Failed</span>`
      : x.forWall ? (x.sourceId && src(x.sourceId) ? `<span class="pill ok">Source on the wall: ${esc(src(x.sourceId).name)}</span>` : '<span class="muted">source removed</span>')
      : `<a class="btn sm" href="${url}" download>Download ${fmtBytes(x.bytes)}</a>`;
    return `<div class="row"><span>${x.forWall ? 'For the wall' : 'Export'}: ${esc(x.name)}</span>${st}${can(2) && x.state !== 'working' ? ` <button class="btn sm ghost" data-act="recxdel" data-id="${esc(r.id)}|${esc(x.id)}" title="Remove this export">×</button>` : ''}</div>`;
  }).join('') + '</div>';
}
const hmsParse = v => { const p = String(v || '').trim().split(':').map(Number); if (p.some(isNaN)) return NaN; return p.reduce((a, b) => a * 60 + b, 0); };
function recExport(id) {
  const r = RECS?.recordings.find(x => x.id === id); if (!r) return;
  modal('Export ' + r.name, `<p class="muted" style="margin:0 0 8px">Makes one MP4 file (${r.files.length > 1 ? `the ${r.files.length} pieces joined, ` : ''}not re-encoded, so it is quick and keeps the full quality). The recording is ${fmtLen(r.seconds)} long.</p>
    <div class="seg" id="exK"><button type="button" data-k="all" class="on">The whole recording</button><button type="button" data-k="part">A part of it</button></div>
    <div class="g2" id="exT" hidden><label class="f"><span>From (h:mm:ss or m:ss)</span><input type="text" id="exS" value="0:00"></label><label class="f"><span>To</span><input type="text" id="exE" value="${fmtLen(r.seconds)}"></label></div>
    <label class="f"><span>Name (optional)</span><input type="text" id="exN" maxlength="80" placeholder="${esc(r.name)}"></label>
    ${can(2) ? '<label class="ck"><input type="checkbox" id="exW">Also show it on the wall: add it as a video source</label>' : ''}
    <p class="muted" style="margin:0;font-size:12.5px">A part starts and ends at the nearest key frame (within about 2 seconds).</p>`,
    async () => {
      const part = $('#exK .on').dataset.k === 'part';
      const start = part ? hmsParse($('#exS').value) : 0, end = part ? hmsParse($('#exE').value) : 0;
      if (part && (isNaN(start) || isNaN(end) || end <= start)) throw new Error('Give a start and an end after it, like 1:30 and 2:45.');
      await api('POST', `/api/recordings/${encodeURIComponent(id)}/export`, { start, end: part && end < r.seconds ? end : 0, name: $('#exN').value.trim() || null, toWall: !!$('#exW')?.checked });
      toast($('#exW')?.checked ? 'Exporting; the video source appears in Sources when it is ready' : 'Exporting; the download appears under the recording');
      loadRecordings();
    }, 'Export');
  $$('#exK button').forEach(b => b.onclick = () => { $$('#exK button').forEach(x => x.classList.toggle('on', x === b)); $('#exT').hidden = b.dataset.k !== 'part'; });
}
const recRate = (q, fps) => 1920 * 1080 * fps * ({ low: 0.05, high: 0.16 }[q] || 0.1) / 8;   // bytes a second, as the server picks the bit rate
function recModal() {
  const walls = (D.walls || []).length ? D.walls : [recWall('main')];
  const sources = D.sources.filter(s => !['share', 'welcome'].includes(s.type));
  modal('Record', `<div class="seg" id="rcK" role="radiogroup"><button type="button" data-k="wall" class="on">Whole wall</button><button type="button" data-k="region">Part of the wall</button><button type="button" data-k="source">One source</button></div>
    <div id="rcWall">${walls.length > 1 ? `<label class="f"><span>Wall</span><select id="rcW">${walls.map(w => `<option value="${esc(w.id)}"${w.id === (U.wallId || 'main') ? ' selected' : ''}>${esc(w.name)}</option>`).join('')}</select></label>` : ''}</div>
    <div id="rcReg" hidden><p class="muted" style="margin:0 0 6px">Click a display, or drag on the picture to mark the part to record.</p>
      <div class="recpick" id="rcPick"><img id="rcImg" alt=""><div class="recgrid" id="rcGrid"></div><div class="recbox" id="rcBox"></div></div>
      <div class="g4" style="margin-top:8px">${['X', 'Y', 'Width', 'Height'].map((l, i) => `<label class="f"><span>${l} %</span><input type="number" id="rc${'xywh'[i]}" min="0" max="100" value="${[0, 0, 50, 50][i]}"></label>`).join('')}</div></div>
    <label class="f" id="rcSrc" hidden><span>Source</span><select id="rcS">${sources.map(s => `<option value="${esc(s.id)}">${esc(s.name)}</option>`).join('')}</select></label>
    <label class="f"><span>Name (optional)</span><input type="text" id="rcN" maxlength="80" placeholder="Named after what is recorded"></label>
    <div class="g2"><label class="f"><span>Stop after</span><select id="rcM">${[[0, 'Until someone stops it'], [15, '15 minutes'], [30, '30 minutes'], [60, '1 hour'], [120, '2 hours'], [240, '4 hours'], [480, '8 hours'], [1440, '24 hours']].map(([m, l]) => `<option value="${m}">${l}</option>`).join('')}</select></label>
    <label class="f"><span>Quality</span><select id="rcQ">${[['low', 'Low'], ['standard', 'Standard'], ['high', 'High']].map(([k, l]) => `<option value="${k}"${(RECS?.settings.recordQuality || 'standard') === k ? ' selected' : ''}>${l}</option>`).join('')}</select></label></div>
    <label class="ck"><input type="checkbox" id="rcA"${RECS?.settings.recordSound !== false ? ' checked' : ''}>Record the sound the controller plays</label>
    <p class="muted" style="margin:0;font-size:12.5px">The recording runs on the controller, also when nobody has this page open.</p>`,
    async () => {
      const k = $('#rcK .on').dataset.k, num = id => Math.max(0, Math.min(100, +$('#' + id).value || 0)) / 100;
      const r = await api('POST', '/api/recordings', { kind: k, wall: $('#rcW')?.value || U.wallId || 'main', source: $('#rcS').value, x: num('rcx'), y: num('rcy'), w: num('rcw'), h: num('rch'), name: $('#rcN').value.trim() || null, quality: $('#rcQ').value, minutes: +$('#rcM').value || null, sound: $('#rcA').checked });
      toast('Recording: ' + r.name);
      if (U.page !== 'recordings') { location.hash = 'recordings'; }
      else loadRecordings();
    }, 'Start recording');
  const show = k => { $$('#rcK button').forEach(b => b.classList.toggle('on', b.dataset.k === k)); $('#rcWall').hidden = k === 'source'; $('#rcReg').hidden = k !== 'region'; $('#rcSrc').hidden = k !== 'source'; if (k === 'region') pickInit(); };
  $$('#rcK button').forEach(b => b.onclick = () => show(b.dataset.k));
  let inited = false;
  function pickInit() {
    const w = recWall($('#rcW')?.value || U.wallId || 'main');
    const cols = w.cols || 1, rows = w.rows || 1;
    $('#rcPick').style.aspectRatio = `${(w.cols || 1) * (w.dw || 16)} / ${(w.rows || 1) * (w.dh || 9)}`;
    $('#rcImg').src = `/api/engine/snapshot?w=640${w.id !== 'main' ? '&wall=' + encodeURIComponent(w.id) : ''}&t=${Date.now()}`;
    $('#rcGrid').style.gridTemplate = `repeat(${rows}, 1fr) / repeat(${cols}, 1fr)`;
    $('#rcGrid').innerHTML = Array.from({ length: cols * rows }, (_, i) => `<button type="button" data-c="${i % cols}" data-r="${Math.floor(i / cols)}">${i + 1}</button>`).join('');
    $$('#rcGrid button').forEach(b => b.onclick = () => setBox(+b.dataset.c / cols * 100, +b.dataset.r / rows * 100, 100 / cols, 100 / rows));
    if (!inited) { inited = true; if (cols * rows > 1) setBox(0, 0, 100 / cols, 100 / rows); else draw(); }
    let st = null;
    const at = e => { const b = $('#rcPick').getBoundingClientRect(); return [Math.max(0, Math.min(100, (e.clientX - b.left) / b.width * 100)), Math.max(0, Math.min(100, (e.clientY - b.top) / b.height * 100))]; };
    $('#rcPick').onpointerdown = e => { if (e.target.closest('button')) return; st = at(e); $('#rcPick').setPointerCapture(e.pointerId); };
    $('#rcPick').onpointermove = e => { if (!st) return; const p = at(e); setBox(Math.min(st[0], p[0]), Math.min(st[1], p[1]), Math.abs(p[0] - st[0]), Math.abs(p[1] - st[1])); };
    $('#rcPick').onpointerup = () => { st = null; };
  }
  function setBox(x, y, w, h) { [x, y, w, h].forEach((v, i) => $('#rc' + 'xywh'[i]).value = Math.round(v * 10) / 10); draw(); }
  function draw() { const v = 'xywh'.split('').map(c => +$('#rc' + c).value || 0); Object.assign($('#rcBox').style, { left: v[0] + '%', top: v[1] + '%', width: v[2] + '%', height: v[3] + '%' }); }
  'xywh'.split('').forEach(c => $('#rc' + c).oninput = draw);
  if ($('#rcW')) $('#rcW').onchange = () => { if (!$('#rcReg').hidden) pickInit(); };
}
function recPlay(id) {
  const r = RECS?.recordings.find(x => x.id === id); if (!r) return;
  const url = f => `/api/recordings/${encodeURIComponent(r.id)}/files/${encodeURIComponent(f.name)}`;
  modal(r.name, `<video id="rpV" class="recvideo" controls autoplay playsinline src="${url(r.files[0])}"></video>
    ${r.files.length > 1 ? `<div class="row recparts">${r.files.map((f, i) => `<button type="button" class="btn sm${i ? '' : ' on'}" data-rp="${i}">Part ${i + 1}</button>`).join('')}</div>` : ''}
    <p class="muted" style="margin:0;font-size:12.5px">${esc(recWhat(r))} · ${esc(fmtTime(r.started))} · ${fmtLen(r.seconds)}${r.files.length > 1 ? ' · the parts play one after another' : ''}</p>`, null, 'Close');
  let i = 0;
  const go = n => { i = n; $('#rpV').src = url(r.files[n]); $('#rpV').play().catch(() => { }); $$('[data-rp]').forEach(b => b.classList.toggle('on', +b.dataset.rp === n)); };
  $$('[data-rp]').forEach(b => b.onclick = () => go(+b.dataset.rp));
  $('#rpV').onended = () => { if (i + 1 < r.files.length) go(i + 1); };
  $('#rpV').onerror = () => { if ($('#merr')) $('#merr').textContent = 'This browser cannot play the file. Download it and play it in VLC or Windows Media Player.'; };
}
function recDownload(id) {
  const r = RECS?.recordings.find(x => x.id === id); if (!r) return;
  const url = f => `/api/recordings/${encodeURIComponent(r.id)}/files/${encodeURIComponent(f.name)}?download=true`;
  if (r.files.length === 1) { location.href = url(r.files[0]); return; }
  modal('Download ' + r.name, `<p class="muted" style="margin:0">The recording is saved in ${r.files.length} files of up to ${RECS.settings.recordPieceMin} minutes each.</p>
    <div class="fclist">${r.files.map((f, i) => `<div class="row" style="justify-content:space-between"><span>Part ${i + 1} · ${fmtBytes(f.bytes)}</span><a class="btn sm" href="${url(f)}" download>Download</a></div>`).join('')}</div>`, null, 'Close');
}

// ---------- ONVIF cameras: find and add; pan, tilt, zoom and presets ----------
async function findCameras() {
  modal('Find cameras', `<p class="muted" style="margin:0">Looking for ONVIF cameras on this network (Axis, Hikvision, Dahua, Hanwha, Bosch, Uniview, Sony and most others)…</p><div id="fcL" class="fclist"><div class="spin"></div></div>
    <details><summary>Camera on another network? Type its address</summary><div class="row" style="margin-top:8px"><input type="text" id="fcA" placeholder="192.168.10.64 or http://192.168.10.64/onvif/device_service" style="flex:1"><button type="button" class="btn" id="fcGo">Next</button></div></details>`, null, 'Close');
  const go = addr => { const x = /^https?:/i.test(addr) ? addr : `http://${addr}/onvif/device_service`; addCamera({ xaddr: x, name: '', hardware: '', ip: addr }); };
  $('#fcGo').onclick = () => { const v = $('#fcA').value.trim(); if (v) go(v); };
  let list = [];
  try { list = await api('POST', '/api/onvif/discover'); } catch (e) { if ($('#fcL')) $('#fcL').innerHTML = `<p class="muted">${esc(e.message)}</p>`; return; }
  if (!$('#fcL')) return;
  $('#fcL').innerHTML = list.length ? `<table class="stack"><thead><tr><th>Camera</th><th>Model</th><th>Address</th><th></th></tr></thead><tbody>${list.map((c, i) => `<tr><td><b>${esc(c.name || 'Camera')}</b></td><td>${esc(c.hardware)}</td><td class="addr">${esc(c.ip)}</td><td class="acts">${c.added ? '<span class="pill">Added</span> ' : ''}<button type="button" class="btn sm" data-fc="${i}">${c.added ? 'Add again' : 'Add'}</button></td></tr>`).join('')}</tbody></table>`
    : '<p class="muted" style="margin:0">No cameras answered. Check that ONVIF is switched on in the camera, and that the camera is on the same network; or type its address below.</p>';
  $$('[data-fc]').forEach(b => b.onclick = () => addCamera(list[+b.dataset.fc]));
}
function addCamera(c) {
  let info = null;
  modal('Add camera' + (c.name ? ': ' + c.name : ''), `<div class="g2"><label class="f"><span>Camera user name</span><input type="text" id="acU" value="admin" autocomplete="off"></label><label class="f"><span>Password</span><input type="password" id="acP" autocomplete="new-password"></label></div>
    <div class="row"><button type="button" class="btn" id="acChk">Sign in to the camera</button><span class="muted" id="acMsg" style="font-size:12.5px">The camera's own user (often an ONVIF user set in its web page).</span></div><div id="acInfo"></div>`,
    async () => {
      if (!info) throw new Error('Sign in to the camera first.');
      const r = await api('POST', '/api/onvif/add', { xaddr: c.xaddr, user: $('#acU').value, password: $('#acP').value, profile: $('#acPr').value, name: $('#acN').value });
      toast('Camera added: ' + r.name); U.pv = r.id;
    }, 'Add camera');
  $('#acChk').onclick = async () => {
    $('#acMsg').textContent = 'Signing in…';
    try {
      info = await api('POST', '/api/onvif/inspect', { xaddr: c.xaddr, user: $('#acU').value, password: $('#acP').value });
      $('#acMsg').textContent = `${info.manufacturer} ${info.model}${info.hasPtz ? ' · pans, tilts and zooms' : ''}`;
      const best = info.profiles.find(p => p.hasStream && p.width <= 1920) || info.profiles.find(p => p.hasStream) || info.profiles[0];
      $('#acInfo').innerHTML = `<div class="g2"><label class="f"><span>Stream</span><select id="acPr">${info.profiles.map(p => `<option value="${esc(p.token)}"${p === best ? ' selected' : ''}${p.hasStream ? '' : ' disabled'}>${esc(p.name)} · ${p.width}×${p.height} ${esc(p.encoding)}</option>`).join('')}</select></label>
        <label class="f"><span>Name on the wall</span><input type="text" id="acN" value="${esc(c.name || [info.manufacturer, info.model].join(' ').trim())}" maxlength="80"></label></div>
        <p class="muted" style="margin:0;font-size:12.5px">A 1080p stream is enough for most windows; 4K streams use much more of the graphics card.</p>`;
    } catch (e) { info = null; $('#acMsg').textContent = e.message; $('#acInfo').innerHTML = ''; }
  };
}
const PTZ = { open: false, id: null, timer: null, speed: 0.5, moving: false };
async function openPtz(id) {
  const s = src(id); if (!s) return;
  closePtz();
  const root = document.createElement('div'); root.className = 'kvm'; root.id = 'ptz';
  root.innerHTML = `<div class="kvmbar"><span class="tile sm" style="background:${TCOL[s.type]}">${TSHORT[s.type]}</span><b>${esc(s.name)}</b><span class="muted">Hold an arrow to move. Arrow keys and + / − work too.</span><button class="btn sm pri" id="ptzClose">Close</button></div>
    <div class="ptzwrap"><div class="kvmstage"><img id="ptzImg" alt="Camera picture"><div class="kvmmsg" id="ptzWait">Waiting for the camera picture…</div></div>
    <div class="ptzside panel"><div class="ptzpad" role="group" aria-label="Pan and tilt">
      <button class="btn" data-mv="0,1" aria-label="Up" style="grid-area:u">▲</button><button class="btn" data-mv="-1,0" aria-label="Left" style="grid-area:l">◀</button>
      <button class="btn" id="ptzHome" style="grid-area:c" title="Home position">⌂</button><button class="btn" data-mv="1,0" aria-label="Right" style="grid-area:r">▶</button><button class="btn" data-mv="0,-1" aria-label="Down" style="grid-area:d">▼</button></div>
      <div class="row ptzzoom"><button class="btn" data-zm="-1" aria-label="Zoom out">−</button><span>Zoom</span><button class="btn" data-zm="1" aria-label="Zoom in">+</button></div>
      <label class="f"><span>Speed</span><input type="range" id="ptzSp" min="0.1" max="1" step="0.1" value="${PTZ.speed}"></label>
      <h4 style="margin:6px 0 0">Presets</h4><div id="ptzPre" class="ptzpre"><span class="muted">Loading…</span></div>
      ${can(2) ? '<div class="row"><input type="text" id="ptzNm" placeholder="Name this position" maxlength="40" style="flex:1"><button class="btn sm" id="ptzSave">Save</button></div>' : ''}
      <p class="muted" id="ptzMsg" style="margin:0;font-size:12.5px"></p></div></div>`;
  document.body.append(root);
  Object.assign(PTZ, { open: true, id, moving: false });
  const msg = t => { const m = $('#ptzMsg'); if (m) m.textContent = t || ''; };
  const send = async b => { try { await api('POST', `/api/sources/${encodeURIComponent(id)}/ptz`, b); msg(''); } catch (e) { msg(e.message); } };
  const move = (p, t, z) => { PTZ.moving = true; send({ action: 'move', pan: p * PTZ.speed, tilt: t * PTZ.speed, zoom: z * PTZ.speed }); };
  const stop = () => { if (!PTZ.moving) return; PTZ.moving = false; send({ action: 'stop' }); };
  $$('#ptz [data-mv]').forEach(b => { b.onpointerdown = e => { e.preventDefault(); const [p, t] = b.dataset.mv.split(',').map(Number); move(p, t, 0); }; b.onpointerup = b.onpointerleave = stop; });
  $$('#ptz [data-zm]').forEach(b => { b.onpointerdown = e => { e.preventDefault(); move(0, 0, +b.dataset.zm); }; b.onpointerup = b.onpointerleave = stop; });
  $('#ptzHome').onclick = () => send({ action: 'home' });
  $('#ptzSp').oninput = e => PTZ.speed = +e.target.value;
  $('#ptzClose').onclick = closePtz;
  const keys = { ArrowUp: [0, 1, 0], ArrowDown: [0, -1, 0], ArrowLeft: [-1, 0, 0], ArrowRight: [1, 0, 0], '+': [0, 0, 1], '=': [0, 0, 1], '-': [0, 0, -1] };
  PTZ.key = e => {
    if (!PTZ.open || /input|textarea|select/i.test(document.activeElement?.tagName || '')) return;
    if (e.key === 'Escape' && e.type === 'keydown') return closePtz();
    const k = keys[e.key]; if (!k) return; e.preventDefault();
    if (e.type === 'keydown' && !e.repeat) move(...k); else if (e.type === 'keyup') stop();
  };
  window.addEventListener('keydown', PTZ.key, true); window.addEventListener('keyup', PTZ.key, true);
  const loadPre = async () => {
    try {
      const r = await api('GET', `/api/sources/${encodeURIComponent(id)}/ptz/presets`);
      $('#ptzPre').innerHTML = (r.result || []).map(p => `<button class="btn sm" data-pre="${esc(p.token)}">${esc(p.name)}</button>`).join('') || '<span class="muted">No presets yet.</span>';
      $$('#ptz [data-pre]').forEach(b => b.onclick = () => send({ action: 'preset', preset: b.dataset.pre }));
    } catch (e) { $('#ptzPre').innerHTML = `<span class="muted">${esc(e.message)}</span>`; }
  };
  loadPre();
  if ($('#ptzSave')) $('#ptzSave').onclick = async () => { const n = $('#ptzNm').value.trim(); if (!n) return msg('Type a name first.'); await send({ action: 'save', name: n }); $('#ptzNm').value = ''; toast('Preset saved'); loadPre(); };
  const pic = () => { if (!PTZ.open) return; const i = new Image(); i.onload = () => { const el = $('#ptzImg'); if (el) { el.src = i.src; $('#ptzWait')?.remove(); } PTZ.timer = setTimeout(pic, 300); }; i.onerror = () => { PTZ.timer = setTimeout(pic, 1500); }; i.src = `/api/sources/${encodeURIComponent(id)}/picture?w=960&t=${Date.now()}`; };
  pic();
}
function closePtz() {
  if (!PTZ.open) return;
  if (PTZ.moving) api('POST', `/api/sources/${encodeURIComponent(PTZ.id)}/ptz`, { action: 'stop' }).catch(() => { });
  PTZ.open = false; clearTimeout(PTZ.timer); $('#ptz')?.remove();
  window.removeEventListener('keydown', PTZ.key, true); window.removeEventListener('keyup', PTZ.key, true);
}
function setWall(id) {
  U.wallId = id; try { localStorage.setItem('wp.wall', id); } catch (e) { }
  U.sel = null;
  prep(D); U.active = D.onWall; renderTop(); renderNav(); render();
}
function closeKvm() {
  if (!KVM.open) return;
  KVM.open = false; $('#kvm')?.remove();
  window.removeEventListener('keydown', KVM.key, true); window.removeEventListener('keyup', KVM.key, true);
  if (KVM.url) URL.revokeObjectURL(KVM.url);
}

// ---------- 12 Dec 2026: Hipersign Sign Pro (phase 1) ----------
// Screens, playlists, layouts, schedule, reports and alerts. Everything shows the real screen: thumbnails from the
// players, and live previews of what a layout or playlist will play (the player page itself, in preview mode).
let dgWait = null, DG = null, dgTimer = null, dgSoonT = null, dgGroup = '', dgQ = '', dgLive = false, dgLiveT = null;
const DG_SEC = { screens: ['Screens', 'Every screen, what it is showing now, and what plays when nothing is scheduled'], playlists: ['Playlists', 'Pictures, videos, web pages and text slides, in the order they play'],
  layouts: ['Layouts', 'How a screen is divided: one picture, or a main part with a ticker, a side column, a clock'], schedule: ['Schedule', 'What plays on which screens, on which days and hours'],
  reports: ['Reports', 'Proof of play and how long each screen was online'], alerts: ['Alerts', 'Who hears about it, by email and WhatsApp, when a screen goes offline, fills up or runs hot'], approvals: ['Approvals', 'What editors publish, waiting for an approver'], ads: ['Ad sales', 'Advertisers, campaigns booked into the ad breaks, the price card, proof of play and invoices'], kiosks: ['Touch kiosks', 'Touch screens with big buttons: menus, offers, directories. Back to the loop when nobody touches'] };
const DG_DAYS = ['Sun', 'Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat'];
function dgSoon() { clearTimeout(dgSoonT); dgSoonT = setTimeout(() => dgLoad(), 400); }
async function dgLoad() {
  try { DG = await api('GET', '/api/ds'); } catch (e) { if ($('#dgBody')) $('#dgBody').innerHTML = `<div class="note warn">${esc(e.message)}</div>`; return; }
  if (U.page !== 'signage') return;
  if (!$('#modalRoot').innerHTML) return dgDraw();
  // A dialog is open: draw as soon as it closes (a save, a preview).
  if (!dgWait) { dgWait = new MutationObserver(() => { if ($('#modalRoot').innerHTML) return; dgWait.disconnect(); dgWait = null; if (U.page === 'signage') dgDraw(); }); dgWait.observe($('#modalRoot'), { childList: true }); }
}
function renderSignage(v) {
  const sec = U.dgSec || 'screens', T = DG_SEC[sec] || DG_SEC.screens;
  v.innerHTML = `<div class="pghead"><div><h1>${esc(T[0])}</h1><p>${esc(T[1])}</p></div>
    <div class="row">${can(1) ? '<button class="btn dgalertbtn" data-dg="alert" title="Show an urgent message on screens">⚠ Alert…</button>' : ''}${sec === 'screens' && can(2) ? '<button class="btn pri" data-dg="pair">Add screen</button>' : sec === 'playlists' && can(2) ? '<button class="btn" data-dg="brand">Brand kit</button><button class="btn pri" data-dg="newpl">New playlist</button>' : sec === 'layouts' && can(2) ? '<button class="btn pri" data-dg="newly">New layout</button>' : sec === 'kiosks' && can(2) ? '<button class="btn pri" data-dg="newki">New kiosk</button>' : sec === 'schedule' && can(2) ? '<button class="btn pri" data-dg="newev">Schedule content</button>' : ''}</div></div>
    <div id="dgBody">${DG ? '' : '<div class="panel card muted">Loading…</div>'}</div>`;
  v.onclick = dgClick;
  // 12 Dec 2026 (first impressions): drop a picture, video or PDF on a screen card to play it there straight away.
  const card = e => U.dgSec === 'screens' || !U.dgSec ? e.target.closest?.('.dgcard[data-pid]') : null;
  v.ondragover = e => { const c = card(e); if (!c || !can(2) || ![...(e.dataTransfer?.types || [])].includes('Files')) return; e.preventDefault(); $$('.dgcard.dropon').forEach(x => x !== c && x.classList.remove('dropon')); c.classList.add('dropon'); };
  v.ondragleave = e => { const c = card(e); if (c && !c.contains(e.relatedTarget)) c.classList.remove('dropon'); };
  v.ondrop = e => { const c = card(e); if (!c) return; e.preventDefault(); c.classList.remove('dropon'); const f = e.dataTransfer.files[0]; if (f) dgQuickSend(f, c.dataset.pid); };
  if (DG) dgDraw();
  dgLoad();
  dgLiveTick();
  clearInterval(dgTimer); dgTimer = setInterval(() => { if (U.page !== 'signage') return clearInterval(dgTimer); if (U.dgSec === 'screens' && !$('#modalRoot').innerHTML) dgLoad(); }, 15000);
}
const dgContent = c => { if (!c || !DG) return ''; if (c.startsWith('kiosk:')) { const k = (DG.kiosks || []).find(x => x.id === c.slice(6)); return k ? 'Kiosk: ' + k.name : '(deleted)'; } if (c.startsWith('layout:')) { const l = DG.layouts.find(x => x.id === c.slice(7)); return l ? 'Layout: ' + l.name : '(deleted)'; } const p = DG.playlists.find(x => x.id === c.slice(9)); return p ? 'Playlist: ' + p.name : '(deleted)'; };
const dgContentOpts = (cur, none) => `<option value="">${esc(none)}</option>${DG.layouts.length ? `<optgroup label="Layouts">${DG.layouts.map(l => `<option value="layout:${esc(l.id)}"${cur === 'layout:' + l.id ? ' selected' : ''}>${esc(l.name)}</option>`).join('')}</optgroup>` : ''}${DG.playlists.length ? `<optgroup label="Playlists (full screen)">${DG.playlists.map(p => `<option value="playlist:${esc(p.id)}"${cur === 'playlist:' + p.id ? ' selected' : ''}>${esc(p.name)}</option>`).join('')}</optgroup>` : ''}${(DG.kiosks || []).length ? `<optgroup label="Touch kiosks">${DG.kiosks.map(k => `<option value="kiosk:${esc(k.id)}"${cur === 'kiosk:' + k.id ? ' selected' : ''}>${esc(k.name)}</option>`).join('')}</optgroup>` : ''}`;
const dgAgo = iso => { if (!iso) return 'never'; const s = (Date.now() - new Date(iso)) / 1000; return s < 90 ? 'just now' : s < 3600 ? Math.round(s / 60) + ' min ago' : s < 86400 ? Math.round(s / 3600) + ' h ago' : fmtTime(iso); };
function dgDraw() {
  const b = $('#dgBody'); if (!b || !DG || DGC.drag || HSDrag.active) return;
  if (U.dgSec === 'alerts' && $('#nOn', b)) return;   // a form being filled in: not redrawn under the hands
  const sec = U.dgSec || 'screens';
  // 16 Dec 2026 (R1): the free plan, and how much of the content storage is used (Sign Pro Cloud).
  const st = DG.storage, pct = st ? Math.min(100, Math.round(st.used / st.limit * 100)) : 0, gb = n => (n / 1073741824).toFixed(n < 1073741824 ? 2 : 1);
  const planBar = DG.plan === 'free' || st ? `<div class="panel card row dgplan" style="gap:14px;align-items:center;flex-wrap:wrap">${DG.plan === 'free' ? `<span><b>Free plan</b> · 3 screens · 1 GB of content</span>` : ''}${st ? `<span class="row" style="gap:8px;align-items:center;flex:1;min-width:220px"><span class="muted small">Storage</span><span style="flex:1;height:8px;border-radius:4px;background:var(--line);overflow:hidden;max-width:260px"><i style="display:block;height:100%;width:${pct}%;background:${pct > 90 ? 'var(--bad)' : pct > 75 ? 'var(--warn)' : 'var(--acc)'}"></i></span><span class="small">${gb(st.used)} GB of ${gb(st.limit)} GB used</span></span>` : ''}${DG.plan === 'free' ? `<span class="muted small">Sync, video wall, kiosks, alerts, more users, approvals, reports and the API come with Standard and higher.</span><a class="btn sm pri" href="#features">Upgrade</a>` : ''}</div>` : '';
  const waitBar = planBar + (DG.pending && sec !== 'approvals' ? `<a class="panel card dgwait" href="#signage/approvals">⏳ ${DG.pending} change${DG.pending === 1 ? '' : 's'} waiting for approval${DG.canApprove ? ': review' : ''} →</a>` : '');
  const alerts = waitBar + (DG.alerts.length ? `<div class="panel card dgalerts">${DG.alerts.map(a => `<div class="row" style="justify-content:space-between;align-items:center"><div><span class="pill ${a.style === 'emergency' ? 'bad' : a.style === 'warning' ? 'warn' : ''}">${a.style === 'emergency' ? 'Emergency' : a.style === 'warning' ? 'Warning' : 'Notice'} on screens now</span> <b>${esc(a.text)}</b>
    <div class="muted small">${a.groups.length || a.players.length ? esc([...a.groups, ...a.players.map(id => (DG.players.find(p => p.id === id) || {}).name || id)].join(', ')) : 'Every screen'} · by ${esc(a.by)} · ${esc(fmtTime(a.since))}${a.until ? ' · until ' + esc(fmtTime(a.until)) : ''}</div></div>${can(1) ? `<button class="btn" data-dg="clear" data-id="${esc(a.id)}">Clear</button>` : ''}</div>`).join('')}</div>` : '');
  if (!setH(b, alerts + ({ screens: dgScreens, playlists: dgPlaylists, layouts: dgLayouts, kiosks: dgKiosks, schedule: dgSchedule, reports: () => '<div id="dgRep"><div class="panel card muted">Loading…</div></div>', alerts: () => '<div class="panel card muted">Loading…</div>', approvals: () => '<div class="panel card muted">Loading…</div>', ads: () => '<div class="panel card muted">Loading…</div>' }[sec] || dgScreens)())) return;
  if (sec === 'reports') dgReport();
  if (sec === 'alerts') return dgNotify();
  if (sec === 'approvals') return dgApprovals();
  if (sec === 'ads') return dgAds();
  dgHydrate(b);
  if (sec === 'schedule') dgCalWire(b);
}

// Screens
function dgStart() {
  const step = (n, done, t, d, act) => `<div class="dgstep${done ? ' done' : ''}"><b>${done ? '✓' : n}</b><div><h3>${t}</h3><p class="muted">${d}</p>${act && !done ? act : ''}</div></div>`;
  const s1 = DG.players.length > 0, s2 = DG.playlists.some(p => p.items.length), s3 = DG.def || DG.events.length || DG.players.some(p => p.default);
  if (s1 && s2 && s3) return '';
  return `<div class="panel card dgstart"><h2 style="margin:0 0 6px">Your first screen in three steps</h2><div class="dgsteps">
    ${step(1, s1, 'Add a screen', `On the screen, open <code>${esc(location.protocol + '//' + location.host)}/signage</code> in its browser, or start the Hipersign player app. It shows a 6-digit code.`, can(2) ? '<button class="btn pri sm" data-dg="pair">Add screen</button>' : '')}
    ${step(2, s2, 'Add content', 'Make a playlist from pictures, videos, web pages and text slides. Upload files to the media library first.', can(2) ? '<a class="btn sm" href="#signage/playlists">Playlists</a>' : '')}
    ${step(3, s3, 'Publish', 'Choose what every screen plays when nothing is scheduled (below), or schedule content by day and hour.', '')}</div></div>`;
}
function dgScreens() {
  const groups = DG.groups, list = DG.players.filter(p => (!dgGroup || p.groups.includes(dgGroup)) && (!dgQ || (p.name + ' ' + p.groups.join(' ') + ' ' + p.notes + ' ' + (p.ip || '')).toLowerCase().includes(dgQ.toLowerCase())) && dgStatOk(p));
  const on = DG.players.filter(p => p.online).length;
  // 14 Dec 2026: what is playing now over the schedule, with Stop.
  const pn = DG.events.filter(e => e.priority === 11 && (!e.until || new Date(e.until) > new Date()));
  const pnHTML = pn.length ? `<div class="panel card dgpn">${pn.map(e => `<div class="row" style="gap:10px;align-items:center;flex-wrap:wrap"><b>▶ ${esc(e.name)}</b><span class="muted small">${e.groups.length || e.players.length ? esc([...e.groups.map(g => 'group ' + g), ...e.players.map(id => (DG.players.find(p => p.id === id) || {}).name || id)].join(', ')) : 'every screen'} · ${e.until ? 'until ' + esc(new Date(e.until).toLocaleString([], { hour: '2-digit', minute: '2-digit', day: 'numeric', month: 'short' })) : 'until stopped'}</span><span class="sp"></span>${can(2) ? `<button class="btn sm" data-dg="pnstop" data-id="${esc(e.id)}">■ Stop</button>` : ''}</div>`).join('')}</div>` : '';
  return dgStart() + dgCounters() + pnHTML + (can(2) && DG.players.length ? dgTray() : '') + `<div class="panel card row" data-dt="group" data-id="" style="justify-content:space-between;align-items:center;flex-wrap:wrap;gap:10px">
      <div><b>${on} of ${DG.players.length}</b> screen${DG.players.length === 1 ? '' : 's'} online${DG.allowed >= 0 ? ` · licence for ${DG.allowed}` : ''}</div>
      <label class="row small" style="align-items:center;gap:8px">When nothing is scheduled, every screen plays <select data-dgdef${can(2) ? '' : ' disabled'}>${dgContentOpts(DG.def, 'nothing (a waiting screen)')}</select></label></div>
    ${DG.players.length ? `<div class="row" style="flex-wrap:wrap;gap:6px;margin:4px 0 10px;align-items:center"><input type="search" data-dgq placeholder="Search screens" value="${esc(dgQ)}" style="width:200px">${groups.length ? `<button class="chip${dgGroup ? '' : ' on'}" data-dg="grp" data-id="" data-dt="group">All</button>${groups.map(g => `<button class="chip${dgGroup === g ? ' on' : ''}" data-dg="grp" data-id="${esc(g)}" data-dt="group">${esc(g)}</button>`).join('')}` : ''}${can(2) ? '<span class="chip dknew" data-dt="newgrp">+ New group</span>' : ''}
      <select data-dgstat title="Show" style="width:auto"><option value="">All screens</option><option value="on"${dgStat === 'on' ? ' selected' : ''}>Online</option><option value="off"${dgStat === 'off' ? ' selected' : ''}>Offline</option><option value="prob"${dgStat === 'prob' ? ' selected' : ''}>Needing attention</option><option value="pn"${dgStat === 'pn' ? ' selected' : ''}>On Play now</option></select>
      ${can(2) && DG.players.some(p => p.online && dgAppOld(p)) ? `<button class="btn sm pri" data-dg="updall" title="Android boxes and Windows players with an older app">⬆ Update players (${DG.players.filter(p => p.online && dgAppOld(p)).length})</button>` : ''}
      <span class="dgvt" role="group" aria-label="View"><button class="chip${dgView === 'cards' ? ' on' : ''}" data-dg="view" data-id="cards" title="Cards with pictures">▦ Cards</button><button class="chip${dgView === 'list' ? ' on' : ''}" data-dg="view" data-id="list" title="A list, for many screens">☰ List</button></span>
      <span class="sp"></span>${dgView === 'cards' ? `<label class="ck small"><input type="checkbox" data-dglive${dgLive ? ' checked' : ''}> Live pictures (every 30 s)</label>` : ''}${can(2) ? '<button class="btn sm" data-dg="playnow" data-id="">Play now…</button><button class="btn sm" data-dg="dgwall" data-id="" title="Several separate screens playing in step, or one picture spread across them">▦ Screens in step…</button><button class="btn sm" data-dg="usb" data-id="" title="Content on a USB stick, for screens with no network">💾 USB stick…</button><button class="btn sm" data-dg="phone" data-id="" title="Screens, Play now, Alert and approvals on a phone">📱 On your phone</button>' : ''}</div>` : ''}
    ${dgView === 'list' ? dgList(list) : ''}<div class="dggrid"${dgView === 'list' ? ' hidden' : ''}>${(dgView === 'list' ? [] : list).map(p => `<article class="panel dgcard" data-pid="${esc(p.id)}" data-dt="screen"${dgDk(p)}>
      <div class="dgth${p.orientation !== 'landscape' ? ' por' : ''}">${p.shotAt && Date.now() - new Date(p.shotAt) < 120000 ? `<img src="/api/ds/players/${esc(p.id)}/shot?t=${encodeURIComponent(p.shotAt)}" alt="">` : p.online && dgNowThumb(p) ? dgNowThumb(p) : p.shotAt ? `<img src="/api/ds/players/${esc(p.id)}/shot?t=${encodeURIComponent(p.shotAt)}" alt="">` : `<span class="muted small">${p.online ? 'Waiting for the screen' : 'No picture yet'}</span>`}${can(2) ? '<span class="dgdroph">Drop a file here to play it on this screen</span>' : ''}</div>
      ${dgShapeWarn(p)}
      <div class="row" style="justify-content:space-between;align-items:center"><b>${esc(p.name)}</b><span class="pill ${p.online ? (p.asleep ? 'off' : '') : 'off'}">${p.online ? (p.asleep ? 'Off hours' : 'Online') : 'Offline'}</span></div>
      <div class="muted small">${p.online ? (p.showing ? 'Showing ' + esc(p.showing) : 'Waiting') + (p.content ? ' · ' + esc(dgContent(p.content)) : '') : 'Last seen ' + esc(dgAgo(p.lastSeen))}</div>
      <button type="button" class="dgwhy" data-dg="plan" data-id="${esc(p.id)}" title="What this screen plays, why, and what comes next">${dgWhyTxt(p)} <span class="muted">· What's playing ›</span></button>
      ${p.groups.length ? `<div class="row" style="gap:4px;flex-wrap:wrap">${p.groups.map(g => `<span class="pill off">${esc(g)}</span>`).join('')}</div>` : ''}
      ${dgStepBadge(p)}
      <div class="muted small">${dgPfIcon(p)}${esc([p.platform, p.width ? p.width + '×' + p.height : '', p.orientation !== 'landscape' ? 'portrait' : '', p.needed ? `media ${p.cached}/${p.needed} stored` : '', p.dev && p.dev.capture ? '🔴 live input: ' + p.dev.capture : ''].filter(Boolean).join(' · '))}</div>
      ${dgDevLine(p)}
      <label class="small dgplays">Plays when nothing is scheduled <select data-dgpdef="${esc(p.id)}"${can(2) ? '' : ' disabled'}>${dgContentOpts(p.default, 'the default for all screens')}</select></label>
      ${p.mark ? `<div class="small" style="color:var(--bad)">${esc(p.mark)}</div>` : ''}${p.error ? `<div class="small" style="color:var(--warn)">${esc(p.error)}</div>` : ''}
      <div class="row" style="flex-wrap:wrap;gap:6px"><button class="btn sm" data-dg="shot" data-id="${esc(p.id)}"${p.online ? '' : ' disabled'}>Screenshot</button><button class="btn sm" data-dg="ident" data-id="${esc(p.id)}"${p.online ? '' : ' disabled'}>Identify</button>
        ${can(2) ? `<button class="btn sm" data-dg="edit" data-id="${esc(p.id)}">Settings</button><button class="btn sm" data-dg="restart" data-id="${esc(p.id)}"${p.online ? '' : ' disabled'}>Restart player</button>` : ''}<button class="btn sm" data-dg="log" data-id="${esc(p.id)}"${p.online ? '' : ' disabled'}>Log</button>
 ${p.sync && can(1) ? `<button class="btn sm" data-dg="syncnow" data-id="${esc(p.id)}"${p.online ? '' : ' disabled'} title="Set the clocks of the screens in step again">Sync now</button>` : ''}${can(2) ? `<button class="btn sm" data-dg="cleanup" data-id="${esc(p.id)}"${p.online ? '' : ' disabled'} title="Remove stored files and download only what it plays now">Clean up storage</button>` : ''}
        ${p.asleep && can(1) ? `<button class="btn sm" data-dg="wake" data-id="${esc(p.id)}">Wake for an hour</button>` : ''}${can(2) && dgAppOld(p) ? `<button class="btn sm pri" data-dg="appupd" data-id="${esc(p.id)}" title="This screen has ${esc(p.dev.app)}">Update app to ${esc(dgNewApp(p))}</button>` : ''}${can(3) ? `<button class="btn sm dan" data-dg="rm" data-id="${esc(p.id)}">Remove</button>` : ''}</div></article>`).join('')}</div>
    ${!DG.players.length ? '' : `<p class="muted small">Screens report every 30 seconds; a change or an alert reaches them within 5 seconds. They keep playing from their own storage if the network or this server goes down.</p>`}`;
}

// ---------- 15 Dec 2026: Screens as a list, and what each screen plays and why ----------
let dgView = (() => { try { return localStorage.getItem('dg.view') || 'cards'; } catch (e) { return 'cards'; } })(), dgStat = '', dgSort = 'name', dgSortUp = true;
const dgSel = new Set();
// 15 Dec 2026: player apps. Android app 1.0.N, Windows player 0.9.N; the controller hands out the newest of each.
const dgNewApp = p => { const a = (p.dev && p.dev.app) || ''; return a.startsWith('1.0.') ? DG.playerApp : a.startsWith('0.9.') ? DG.playerWin : null; };
const dgAppOld = p => { const a = (p.dev && p.dev.app) || '', n = dgNewApp(p); return !!(n && a && a !== n && +a.split('.')[2] < +n.split('.')[2]); };
const dgUpd = {};   // id → when the console asked it to update (this browser)
function dgAppLine(p) {
  const a = (p.dev && p.dev.app) || ''; if (!a) return '';
  if (!dgAppOld(p)) return dgUpd[p.id] ? '✓ app ' + a + ' (updated)' : 'app ' + a;
  if (p.dev && typeof p.dev.upd === 'number') return p.dev.upd >= 100 ? 'installing the new app…' : 'downloading the new app ' + p.dev.upd + ' %';   // 18 Dec 2026 (Windows)
  const t = dgUpd[p.id]; if (!t || Date.now() - t > 15 * 60000) return 'app ' + a + ' · update available';
  return a.startsWith('1.0.') && !(p.dev && p.dev.owner) ? 'updating… press OK on the box if it asks' : 'updating… (' + a + ' → ' + dgNewApp(p) + ')';
}
const DG_SRC = { playnow: ['▶ Play now', 'pn'], schedule: ['🗓 Schedule', 'sc'], 'screen-default': ['This screen’s default', 'sd'], default: ['Default for all', 'df'], nothing: ['Nothing set', 'no'] };
const dgProb = p => !p.online || !!p.error || !!p.mark || (p.dev && ((p.dev.freeMb >= 0 && p.dev.freeMb < 1024) || p.dev.tempC >= 75 || Math.abs(p.dev.clockOffSec || 0) >= 120));
const dgStatOk = p => !dgStat || (dgStat === 'on' ? p.online : dgStat === 'off' ? !p.online : dgStat === 'prob' ? dgProb(p) : dgStat === 'pn' ? (p.why || {}).source === 'playnow' : true);
function dgWhyTxt(p) {
  const w = p.why || {}, [lab, cls] = DG_SRC[w.source] || ['', ''];
  return lab ? `<span class="dgsrc ${cls}">${lab}</span>${w.name && w.source !== 'playnow' ? ' ' + esc(w.name) : ''}` : '';
}
function dgAt(t) {   // "18:00", "tomorrow 09:00", "Mon 09:00"
  if (!t) return ''; const d = new Date(t), n = new Date(), hm = d.toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' });
  const days = Math.round((new Date(d.toDateString()) - new Date(n.toDateString())) / 864e5);
  return days === 0 ? hm : days === 1 ? 'tomorrow ' + hm : d.toLocaleDateString([], { weekday: 'short' }) + ' ' + hm;
}
// ---------- 19 Dec 2026: drag and drop in Sign Pro ----------
// Screens: drag content from the tray onto a screen, a group or "Every screen"; a menu asks what to do (Play now,
// until stopped, when nothing is scheduled, or schedule it), with Undo. Drag screens onto a group to add them.
const dgDk = p => { if (!can(2)) return ''; const many = dgSel.has(p.id) && dgSel.size > 1;
  return ` data-dk="screen" data-dk-id="${esc(p.id)}" data-dk-label="${esc(many ? dgSel.size + ' screens' : p.name)}" data-dk-thumb=".dgth>*" data-dk-icon="🖥" data-dk-hint="Drop on a group to add ${many ? 'them' : 'it'}"${many ? ` data-dk-ids="${esc([...dgSel].join(','))}"` : ''}`; };
let dkQ = '', dkMin = (() => { try { return localStorage.getItem('dk.min') === '1'; } catch (e) { return false; } })();
const dgPlThumb = p => { const f = p && p.items.find(i => i.kind === 'media' || i.kind === 'design'); return f ? (f.kind === 'design' ? dgDesThumb(f.design) : dgThumb(f.src)) : '▶'; };
function dgTray(what = ['layout', 'playlist', 'kiosk'], tip = 'Drag onto a screen, a group or every screen. A menu asks what to do.') {
  const q = dkQ.toLowerCase(), hid = n => q && !n.toLowerCase().includes(q) ? ' hidden' : '';
  const chip = (dk, id, name, th, sub, icon) => `<div class="dkchip" data-dk="${dk}" data-dk-id="${esc(id)}" data-dk-label="${esc(name)}" data-dk-thumb=".dkct>*" data-dk-icon="${icon}" data-dk-hint="Drop it on a glowing place" tabindex="0" title="${esc(name)}"${hid(name)}><span class="dkct">${th}</span><span class="dkcn"><b>${esc(name)}</b><small>${esc(sub)}</small></span></div>`;
  const parts = [];
  if (what.includes('playlist') && DG.playlists.length) parts.push('<span class="dkkind">Playlists</span>' + DG.playlists.map(p => chip('content', 'playlist:' + p.id, p.name, dgPlThumb(p), `${p.items.length} item${p.items.length === 1 ? '' : 's'} · ${dgDur(dgPlSecs(p))}`, '▶')).join(''));
  if (what.includes('layout') && DG.layouts.length) parts.push('<span class="dkkind">Layouts</span>' + DG.layouts.map(l => chip('content', 'layout:' + l.id, l.name, '<span>▦</span>', `${l.zones.length} part${l.zones.length === 1 ? '' : 's'}`, '▦')).join(''));
  if (what.includes('kiosk') && (DG.kiosks || []).length) parts.push('<span class="dkkind">Kiosks</span>' + DG.kiosks.map(k => chip('content', 'kiosk:' + k.id, k.name, '<span>👆</span>', `${k.buttons.length} buttons`, '👆')).join(''));
  if (what.includes('media')) { const M = DG.media.filter(m => ['image', 'video', 'pdf'].includes(m.type)); if (M.length) parts.push('<span class="dkkind">Media</span>' + M.map(m => chip('media', m.id, m.name, dgThumb(m.id), { image: 'Picture', video: 'Video', pdf: 'PDF' }[m.type], '🖼')).join('')); }
  if (!parts.length) return '';
  return `<div class="panel card dktray${dkMin ? ' min' : ''}"><div class="dktrayh"><b>✋ Drag and drop</b><span class="dktip">${esc(tip)}</span><span class="sp"></span>${dkMin ? '' : `<input type="search" data-dkq placeholder="Find content" value="${esc(dkQ)}">`}<button type="button" class="btn sm" data-dkmin>${dkMin ? 'Show' : 'Hide'}</button></div><div class="dkrow2">${parts.join('')}</div></div>`;
}
document.addEventListener('input', e => { if (!e.target.matches || !e.target.matches('[data-dkq]')) return; dkQ = e.target.value; const q = dkQ.toLowerCase(), tr = e.target.closest('.dktray');
  tr.querySelectorAll('.dkchip').forEach(c => c.hidden = !!q && !c.dataset.dkLabel.toLowerCase().includes(q)); });
document.addEventListener('click', e => { const b = e.target.closest && e.target.closest('[data-dkmin]'); if (!b) return; dkMin = !dkMin; try { localStorage.setItem('dk.min', dkMin ? '1' : '0'); } catch (er) { } const tr = b.closest('.dktray'); tr.classList.toggle('min', dkMin); b.textContent = dkMin ? 'Show' : 'Hide'; const q = tr.querySelector('[data-dkq]'); if (q) q.hidden = dkMin; });
// Where a drop on the Screens page goes: { pids } (one screen, or the selected ones), { group }, or { all }.
function dgWhere(t, s) {
  if (t.dataset.dt === 'screen') { const id = t.dataset.pid; const pids = dgSel.has(id) && dgSel.size > 1 ? [...dgSel] : [id];
    return { pids, text: pids.length > 1 ? `${pids.length} selected screens` : ((DG.players.find(p => p.id === id) || {}).name || 'the screen'), n: pids.length }; }
  const g = t.dataset.id; if (!g) return { all: true, text: 'every screen', n: DG.players.length };
  return { group: g, text: 'group ' + g, n: DG.players.filter(p => p.groups.includes(g)).length };
}
function dgDropMenu(c, w, x, y) {
  const name = dgContent(c).replace(/^(Layout|Kiosk|Playlist): /, '');
  const pn = async mins => { const e = await api('POST', '/api/ds/playnow', { content: c, minutes: mins, groups: w.group ? [w.group] : [], players: w.pids || [] });
    undoToast(`${name} is playing on ${w.text}`, async () => { await api('DELETE', '/api/ds/schedule/' + e.id); dgLoad(); }); dgLoad(); };
  const def = async () => {
    if (w.all) { const old = DG.def || ''; await api('PUT', '/api/ds/default', { content: c }); undoToast(`Every screen plays ${name} when nothing is scheduled`, async () => { await api('PUT', '/api/ds/default', { content: old }); dgLoad(); }); return dgLoad(); }
    const ps = w.group ? DG.players.filter(p => p.groups.includes(w.group)) : DG.players.filter(p => w.pids.includes(p.id)), old = ps.map(p => [p.id, p.default || '']);
    for (const p of ps) await api('PUT', '/api/ds/players/' + p.id, { default: c });
    undoToast(`${w.text[0].toUpperCase() + w.text.slice(1)} play${ps.length === 1 ? 's' : ''} ${name} when nothing is scheduled`, async () => { for (const [id, d] of old) await api('PUT', '/api/ds/players/' + id, { default: d }); dgLoad(); }); dgLoad(); };
  HSDrag.menu(x, y, name, `on ${w.text}${w.n > 1 && !w.text.startsWith(w.n + ' ') ? ` · ${w.n} screens` : ''}`, [
    { icon: '▶', label: 'Play now for 1 hour', sub: 'Over the schedule; then the schedule carries on', run: () => pn(60) },
    { icon: '∞', label: 'Play now until I stop it', sub: 'Stop it from the bar at the top of this page', run: () => pn(0) },
    { icon: '★', label: 'Play it when nothing is scheduled', sub: w.all ? 'For every screen without its own choice' : w.group ? `Each of the ${w.n} screen${w.n === 1 ? '' : 's'} in the group` : w.n > 1 ? 'Each selected screen' : 'This screen’s own choice', run: def },
    { icon: '🗓', label: 'Schedule it…', sub: 'Choose the days and hours', run: () => dgEvEditor(null, { content: c, players: w.pids || [], groups: w.group ? [w.group] : [] }) }]);
}
const dgName = id => (DG.players.find(p => p.id === id) || {}).name || id;
HSDrag.rule('screen', 'content', (s, t, at) => dgDropMenu(s.id, dgWhere(t, s), at.x, at.y), { label: (s, t) => '▶ ' + dgWhere(t, s).text });
HSDrag.rule('group', 'content', (s, t, at) => dgDropMenu(s.id, dgWhere(t, s), at.x, at.y), { label: (s, t) => { const w = dgWhere(t, s); return `▶ ${w.all ? 'Every screen' : w.text} · ${w.n} screen${w.n === 1 ? '' : 's'}`; } });
async function dgAddToGroup(ids, g) {
  const ps = ids.map(id => DG.players.find(p => p.id === id)).filter(p => p && !p.groups.includes(g)); if (!ps.length) return toast(`Already in group ${g}`);
  const old = ps.map(p => [p.id, p.groups.slice()]);
  for (const p of ps) await api('PUT', '/api/ds/players/' + p.id, { groups: [...p.groups, g] });
  undoToast(`${ps.length === 1 ? ps[0].name : ps.length + ' screens'} added to group ${g}`, async () => { for (const [id, gs] of old) await api('PUT', '/api/ds/players/' + id, { groups: gs }); dgLoad(); }); dgLoad();
}
HSDrag.rule('group', 'screen', (s, t) => dgAddToGroup(s.ids, t.dataset.id), { ok: (s, t) => !!t.dataset.id && s.ids.some(id => !((DG.players.find(p => p.id === id) || {}).groups || []).includes(t.dataset.id)), label: (s, t) => `+ Add to group ${t.dataset.id}` });
HSDrag.rule('newgrp', 'screen', s => modal('New group', `<label class="f"><span>Group name</span><input type="text" id="ngN" maxlength="60" placeholder="Lobby"></label><p class="muted small" style="margin:0">${esc(s.ids.length === 1 ? dgName(s.ids[0]) : s.ids.length + ' screens')} go into it.</p>`,
  async () => { const g = $('#ngN').value.trim(); if (!g) throw new Error('Type a name for the group.'); await dgAddToGroup(s.ids, g); }, 'Create'), { label: () => '+ Make a new group' });
function dgList(list) {
  const key = { name: p => p.name.toLowerCase(), status: p => (p.online ? 0 : 1) + (dgProb(p) ? 0 : 2), playing: p => dgContent((p.why || {}).content || p.content || '').toLowerCase(), why: p => (p.why || {}).source || '', seen: p => p.lastSeen || '' }[dgSort] || (p => p.name);
  const rows = list.slice().sort((a, b) => { const x = key(a), y = key(b); return (x < y ? -1 : x > y ? 1 : 0) * (dgSortUp ? 1 : -1); });
  const th = (k, t) => `<th><button type="button" class="dgsort${dgSort === k ? ' on' : ''}" data-dg="sort" data-id="${k}">${t}${dgSort === k ? (dgSortUp ? ' ▲' : ' ▼') : ''}</button></th>`;
  const sel = rows.filter(p => dgSel.has(p.id)).length, ed = can(2);
  return `${ed && dgSel.size ? `<div class="panel card dgbulk row"><b>${dgSel.size} selected</b>
      <button class="btn sm pri" data-dg="bulk" data-id="playnow">Play now…</button><button class="btn sm" data-dg="bulk" data-id="default">Set what they play…</button>
      <button class="btn sm" data-dg="bulk" data-id="tz">Time zone…</button><button class="btn sm" data-dg="bulk" data-id="group">Add to group…</button><button class="btn sm" data-dg="bulk" data-id="ungroup">Remove from group…</button>
      <button class="btn sm" data-dg="bulk" data-id="restart">Restart players</button><button class="btn sm" data-dg="bulk" data-id="update" title="Players on an older app get the newest one">Update app</button><button class="btn sm" data-dg="bulk" data-id="ident">Identify</button><button class="btn sm" data-dg="bulk" data-id="step" title="Make the chosen screens play in step">▦ Play in step</button><button class="btn sm" data-dg="bulk" data-id="syncnow" title="Set their clocks again">Sync now</button><button class="btn sm" data-dg="bulk" data-id="cleanup">Clean up storage</button><button class="btn sm ghost" data-dg="bulk" data-id="none">Clear selection</button></div>` : ''}
    <div class="panel dglist"><table class="tbl"><thead><tr>${ed ? `<th style="width:28px"><input type="checkbox" data-dgall aria-label="Select all"${rows.length && sel === rows.length ? ' checked' : ''}></th>` : ''}${th('name', 'Screen')}${th('status', 'Status')}${th('playing', 'Playing now')}${th('why', 'Why')}<th>Next change</th><th>Device</th>${th('seen', 'Last seen')}<th></th></tr></thead><tbody>
    ${rows.map(p => { const w = p.why || {}, c = w.content || p.content || '';
      return `<tr data-pid="${esc(p.id)}" data-dt="screen"${dgDk(p)}${dgSel.has(p.id) ? ' class="sel"' : ''}>${ed ? `<td><input type="checkbox" data-dgsel="${esc(p.id)}"${dgSel.has(p.id) ? ' checked' : ''} aria-label="Select ${esc(p.name)}"></td>` : ''}
        <td><b>${esc(p.name)}</b>${p.groups.length ? `<div class="small muted">${p.groups.map(esc).join(', ')}</div>` : ''}${dgStepBadge(p)}</td>
        <td><span class="pill ${p.online ? (p.asleep ? 'off' : '') : 'off'}">${p.online ? (p.asleep ? 'Off hours' : 'Online') : 'Offline'}</span>${dgProb(p) && p.online ? ' <span title="Needs attention: see the card">⚠</span>' : ''}</td>
        <td>${c ? esc(dgContent(c)) : '<span class="muted">Nothing</span>'}${p.online && p.showing ? `<div class="small muted">${esc(p.showing)}</div>` : ''}</td>
        <td>${dgWhyTxt(p)}${w.source === 'playnow' ? `<div class="small muted">${w.until ? 'until ' + esc(dgAt(w.until)) : 'until stopped'}</div>` : ''}</td>
        <td class="small">${w.next ? esc(dgAt(w.next)) : '<span class="muted">—</span>'}</td>
        <td class="small muted">${dgPfIcon(p)}${esc([p.dev && p.dev.app ? dgAppLine(p) : p.platform, p.width ? p.width + '×' + p.height : ''].filter(Boolean).join(' · '))}${p.tz ? `<div title="This screen's own time zone">🕒 ${esc(dgClock(p))} ${esc(p.tz.split('/').pop().replace(/_/g, ' '))}</div>` : ''}</td>
        <td class="small muted">${p.online ? 'now' : esc(dgAgo(p.lastSeen))}</td>
        <td class="acts"><button class="btn sm" data-dg="plan" data-id="${esc(p.id)}">What's playing</button>${ed ? `<button class="btn sm" data-dg="edit" data-id="${esc(p.id)}">Settings</button>` : ''}</td></tr>`; }).join('')}
    </tbody></table>${rows.length ? '' : '<p class="muted" style="padding:12px">No screens match.</p>'}</div>`;
}
// What a screen plays, why, every schedule entry that reaches it (with the ways to change each), its default, alerts
// on it now, and the next changes over 7 days.
async function dgPlan(id) {
  const p = DG.players.find(x => x.id === id); if (!p) return;
  modal('What’s playing: ' + p.name, '<div id="plB" class="muted">Loading…</div>', null); $('#mform').classList.add('wide');
  const draw = async () => {
    let r; try { r = await api('GET', `/api/ds/players/${id}/plan`); } catch (e) { const b = $('#plB'); if (b) b.textContent = e.message; return; }
    const b = $('#plB'); if (!b) return; const ed = can(2), pl = r.playing || {}, [lab, cls] = DG_SRC[pl.source] || ['', ''];
    const ev = x => DG.events.find(e => e.id === x.id) || { days: x.days || [], from: x.from, to: x.to, startDate: x.start, endDate: x.end, players: [], groups: [] };
    const how = x => x.how === 'screen' ? 'this screen' + (x.others ? ` and ${x.others} more` : '') : x.how.startsWith('group:') ? 'group ' + x.how.slice(6) : 'every screen';
    const st = { playing: ['Playing now', 'ok'], hidden: ['On now, under a higher entry', 'off'], waiting: ['Waiting for its time', 'off'], off: ['Switched off', 'off'] };
    b.className = ''; b.innerHTML = `
      <div class="dgplnow"><div class="dgsrc ${cls}">${lab}</div><div class="dgplc">${pl.content ? esc(dgContent(pl.content)) : 'Nothing: a waiting screen'}</div>
        <div class="small muted">🕒 ${esc(r.serverTime.slice(11))} at the screen${r.tzOwn ? ' (' + esc(r.tz.replace(/_/g, ' ')) + ')' : ''} · ${pl.source === 'playnow' ? 'Play now, over everything scheduled' : pl.source === 'schedule' ? 'A schedule entry for this time' : pl.source === 'screen-default' ? 'Nothing is scheduled now, so the screen plays its own default' : pl.source === 'default' ? 'Nothing is scheduled now, so it plays the default for every screen' : 'Nothing is scheduled and no default is set'}${r.player.online && r.player.showing ? ' · on screen: ' + esc(r.player.showing) : r.player.online ? '' : ' · the screen is offline'}</div></div>
      ${r.alerts.length ? `<h4>Alerts on this screen now</h4>${r.alerts.map(a => `<div class="row dgplrow"><span class="pill ${a.style === 'emergency' ? 'bad' : 'warn'}">${esc(a.style)}</span><span style="flex:1">${esc(a.text)}</span>${ed ? `<button class="btn sm" data-pl="clearal" data-id="${esc(a.id)}">Clear</button>` : ''}</div>`).join('')}` : ''}
      <h4>Schedule entries for this screen <span class="muted small">(highest first: the first one on now plays)</span></h4>
      ${r.entries.length ? `<table class="tbl"><thead><tr><th>Entry</th><th>Plays</th><th>When</th><th>Reaches it through</th><th>Now</th>${ed ? '<th></th>' : ''}</tr></thead><tbody>${r.entries.map(x => `<tr>
        <td><b>${esc(x.name || '(no name)')}</b>${x.playNow ? ' <span class="dgsrc pn">▶ Play now</span>' : ''}<div class="small muted">priority ${x.priority}</div></td>
        <td>${esc(dgContent(x.content))}</td>
        <td class="small">${x.playNow ? (x.until ? 'until ' + esc(dgAt(x.until)) : 'until stopped') : esc(dgEvWhen(ev(x)))}</td>
        <td class="small">${esc(how(x))}</td>
        <td><span class="pill ${st[x.state][1]}">${st[x.state][0]}</span></td>
        ${ed ? `<td class="acts">${x.how === 'screen' && x.others ? `<button class="btn sm" data-pl="unplayer" data-id="${esc(x.id)}" title="The other screens keep it">Remove this screen</button>` : ''}
          ${x.how.startsWith('group:') ? `<button class="btn sm" data-pl="ungroup" data-id="${esc(x.how.slice(6))}" title="Takes this screen out of the group; the group keeps the entry">Take screen out of group</button>` : ''}
          ${x.how === 'all' ? `<button class="btn sm" data-pl="exclude" data-id="${esc(x.id)}" title="Keeps the entry on every other screen (new screens added later will not get it)">Remove this screen</button>` : ''}
          ${!x.playNow ? `<button class="btn sm" data-pl="editev" data-id="${esc(x.id)}">Edit</button>` : ''}<button class="btn sm dan" data-pl="delev" data-id="${esc(x.id)}">${x.playNow ? 'Stop' : 'Delete'}${x.how !== 'screen' || x.others ? ' for all' : ''}</button></td>` : ''}</tr>`).join('')}</tbody></table>`
        : '<p class="muted small" style="margin:0">No schedule entries reach this screen.</p>'}
      <h4>When nothing is scheduled</h4>
      <div class="row dgplrow" style="flex-wrap:wrap"><span style="flex:1">${r.screenDefault ? 'This screen plays <b>' + esc(dgContent(r.screenDefault)) + '</b> (its own default)' : r.allDefault ? 'It plays the default for every screen: <b>' + esc(dgContent(r.allDefault)) + '</b>' : 'Nothing is set: it shows a waiting screen'}</span>
        ${ed ? `<select id="plDef">${dgContentOpts(r.screenDefault, 'the default for every screen')}</select>${r.screenDefault ? '<button class="btn sm" data-pl="cleardef">Use the default for every screen</button>' : ''}` : ''}</div>
      ${r.player.sync ? `<p class="small muted">Plays in step with the other screens of “${esc(r.player.sync)}”.</p>` : ''}
      <h4>Next changes <span class="muted small">(7 days, in the screen's time${r.tz ? ': ' + esc(r.tz.replace(/_/g, ' ')) + ' ' + dgOff(r.off) : ''})</span></h4>
      ${r.changes.length ? `<div class="dgplnext">${r.changes.map(c => `<div class="row dgplrow"><span class="nowrap" style="min-width:110px"><b>${esc(dgAt(c.at))}</b></span><span>${c.isDefault ? 'back to the default: ' + esc(dgContent(c.content) || 'nothing') : esc(c.name || '') + ': ' + esc(dgContent(c.content))}</span></div>`).join('')}</div>` : '<p class="muted small" style="margin:0">No change in the next 7 days.</p>'}
      ${ed ? `<div class="row" style="margin-top:12px;gap:6px;flex-wrap:wrap"><button class="btn sm pri" data-pl="playnow">Play now on this screen…</button><button class="btn sm" data-pl="schedule">Schedule for this screen…</button></div>` : ''}`;
    const sd = $('#plDef'); if (sd) sd.onchange = async () => { const pp = DG.players.find(x => x.id === id), old = (pp && pp.default) || '';
      if (!(await liveAsk(`Show “${sd.selectedOptions[0]?.textContent || sd.value}” on ${pp ? pp.name : 'this screen'} when nothing is scheduled?`, 'The screen changes within 30 seconds.'))) { sd.value = old; return; }
      try { await api('PUT', '/api/ds/players/' + id, { default: sd.value }); undoToast('Changed', async () => { await api('PUT', '/api/ds/players/' + id, { default: old }); await dgLoad(); draw(); }); await dgLoad(); draw(); } catch (e) { fail(e); } };
    b.onclick = async e => {
      const t = e.target.closest('[data-pl]'); if (!t) return; const a = t.dataset.pl, x = t.dataset.id;
      try {
        const E = DG.events.find(v => v.id === x);
        if (a === 'clearal') { if (!(await liveAsk('Clear this alert?', 'It comes down from the screens it is on.', 'Clear alert'))) return; await api('DELETE', '/api/ds/alerts/' + x); toast('Alert cleared'); }
        else if (a === 'delev') { if (!(await askBox(E && E.priority === 11 ? 'Stop this Play now on every screen it plays on?' : `Delete the schedule entry “${E ? E.name : ''}” for every screen it reaches?`, '', 'Stop', 'Cancel', false))) return; await api('DELETE', '/api/ds/schedule/' + x); toast(E && E.priority === 11 ? 'Stopped' : 'Deleted'); }
        else if (a === 'unplayer' && E) { if (!(await liveAsk(`Take ${p.name} out of “${E.name || 'this entry'}”?`, 'The other screens keep it. This screen changes within 30 seconds.', 'Take out'))) return; await api('PUT', '/api/ds/schedule', { ...E, players: E.players.filter(v => v !== id) }); toast('This screen is no longer in that entry'); }
        else if (a === 'exclude' && E) { if (!(await askBox('Keep this entry on every other screen and take this one out? Screens added later will not get it.', '', 'OK', 'Cancel'))) return; await api('PUT', '/api/ds/schedule', { ...E, players: DG.players.filter(v => v.id !== id).map(v => v.id), groups: [] }); toast('This screen is no longer in that entry'); }
        else if (a === 'ungroup') { if (!(await askBox(`Take ${p.name} out of the group “${x}”? It also stops getting everything else scheduled for that group.`, '', 'OK', 'Cancel'))) return; await api('PUT', '/api/ds/players/' + id, { groups: p.groups.filter(g => g !== x) }); toast('Taken out of the group'); }
        else if (a === 'cleardef') { if (!(await liveAsk(`Use the default for every screen on ${p.name}?`, 'The screen changes within 30 seconds when nothing is scheduled.'))) return; await api('PUT', '/api/ds/players/' + id, { default: '' }); toast('It now plays the default for every screen'); }
        else if (a === 'editev' && E) { return dgEvEditor(E); }
        else if (a === 'playnow') { return dgPlayNow('', id); }
        else if (a === 'schedule') { return dgEvEditor({ id: '', name: '', content: '', players: [id], groups: [], days: [], from: '', to: '', startDate: '', endDate: '', priority: 5, on: true }); }
        await dgLoad(); draw();
      } catch (er) { fail(er); }
    };
  };
  draw();
}
// 19 Dec 2026: how many screens a choice reaches (every screen, or the ticked groups and screens), for the questions.
function dgReach(some, groups, players) { const l = DG.players.filter(p => !some || players.includes(p.id) || p.groups.some(g => groups.includes(g))); return `${l.length} screen${l.length === 1 ? '' : 's'}`; }
async function dgBulk(what) {
  const ids = [...dgSel], ps = DG.players.filter(p => dgSel.has(p.id));
  if (what === 'none') { dgSel.clear(); return dgDraw(); }
  if (what === 'playnow') return dgPlayNow('', ids);
  if (what === 'tz') { modal(`Time zone of ${ids.length} screen${ids.length === 1 ? '' : 's'}`, `<label class="f"><span>Time zone</span><select id="bkZ"><option>Loading…</option></select></label>
      <p class="muted small" style="margin:0">Their schedule, on/off hours and daily restart then run in this zone: a 09:00 entry plays at 09:00 where each screen is.</p>`,
      async () => { for (const p of ps) await api('PUT', '/api/ds/players/' + p.id, { tz: $('#bkZ').value }); toast('Saved'); dgLoad(); }, 'Save');
    return dgZoneSelect($('#bkZ'), ps.length && ps.every(p => p.tz === ps[0].tz) ? ps[0].tz || '' : ''); }
  if (what === 'update') { const r = await api('POST', '/api/ds/players/update', { ids }); ps.forEach(p => { dgUpd[p.id] = Date.now(); }); dgDraw(); return toast(r.sent ? `Sent to ${r.sent} screen${r.sent === 1 ? '' : 's'}` + (r.ask ? `; ${r.ask} Android box${r.ask === 1 ? ' asks' : 'es ask'} on its screen` : '') : 'None of them is online with a player app'); }
  if (what === 'step') return dgSyncWall(ids);
  if (what === 'syncnow') { const ns = [...new Set(ps.map(p => p.sync).filter(Boolean))]; if (!ns.length) return toast('None of these screens plays in step', 'err'); for (const p of DG.players.filter(x => ns.includes(x.sync) && x.online)) await api('POST', `/api/ds/players/${p.id}/cmd`, { cmd: 'sync' }); return toast('Clocks set again'); }
  if (what === 'cleanup') { if (!(await askBox(`Clean up the storage of ${ids.length} screen${ids.length === 1 ? '' : 's'}? Old files are removed; what each screen plays now and has scheduled stays stored.`, '', 'Clean up', 'Cancel', false))) return; for (const p of ps) if (p.online) await api('POST', `/api/ds/players/${p.id}/cmd`, { cmd: 'cleanup' }); return toast('Cleaning up'); }
  if (what === 'restart' || what === 'ident') { if (what === 'restart' && !(await askBox(`Restart the player on ${ids.length} screen${ids.length === 1 ? '' : 's'}?`, '', 'Restart', 'Cancel', false))) return; for (const p of ps) if (p.online) await api('POST', `/api/ds/players/${p.id}/cmd`, { cmd: what === 'ident' ? 'identify' : 'restart' }); toast(what === 'ident' ? 'The screens show their names' : 'Restarting'); return; }
  if (what === 'default') return modal(`What ${ids.length} screen${ids.length === 1 ? '' : 's'} play when nothing is scheduled`, `<label class="f"><span>Plays</span><select id="bkD">${dgContentOpts('', 'the default for every screen')}</select></label>`,
    async () => { for (const p of ps) await api('PUT', '/api/ds/players/' + p.id, { default: $('#bkD').value }); toast('Saved'); dgLoad(); }, 'Save');
  if (what === 'group' || what === 'ungroup') {
    const opts = what === 'ungroup' ? [...new Set(ps.flatMap(p => p.groups))] : DG.groups;
    return modal(what === 'group' ? 'Add to a group' : 'Remove from a group', `<label class="f"><span>Group</span><input id="bkG" list="bkGl" maxlength="60" placeholder="e.g. Kochi"><datalist id="bkGl">${opts.map(g => `<option value="${esc(g)}">`).join('')}</datalist></label>`,
      async () => { const g = $('#bkG').value.trim(); if (!g) throw new Error('Type a group.');
        for (const p of ps) await api('PUT', '/api/ds/players/' + p.id, { groups: what === 'group' ? [...new Set([...p.groups, g])] : p.groups.filter(x => x.toLowerCase() !== g.toLowerCase()) });
        toast('Saved'); dgLoad(); }, 'Save');
  }
}

// 12 Dec 2026: what a screen plays now, drawn from its playlist item (no screenshot needed). Layouts show the main part.
function dgNowThumb(p) {
  const it = (p.now || '').split(',').filter(Boolean).map(x => { const [pl, id] = x.split(':'); return ((DG.playlists.find(q => q.id === pl) || {}).items || []).find(i => i.id === id); }).find(Boolean);
  if (!it) return '';
  return it.kind === 'design' ? dgDesThumb(it.design) : it.kind === 'media' ? dgThumb(it.src) : it.kind === 'text' ? `<span class="dgnowtxt" style="background:${esc(it.bg)};color:${esc(it.fg)}"><b>${esc(it.title || '')}</b>${esc(it.text || '')}</span>`
    : `<span class="dgnowtxt"><b>${it.kind === 'web' ? 'Web page' : 'Playlist'}</b>${esc(dgItemName(it))}</span>`;
}
// A layout drawn for one screen shape on a screen of the other shape gets squeezed: say so on the card.
function dgShapeWarn(p) {
  const c = p.content || ''; if (!c.startsWith('layout:')) return '';
  const l = DG.layouts.find(x => x.id === c.slice(7)); if (!l) return '';
  const sp = p.orientation !== 'landscape' ? 0.56 : (p.width && p.height ? p.width / p.height : 1.78), lp = (l.width || 1920) / (l.height || 1080);
  if (Math.max(sp, lp) / Math.min(sp, lp) < 1.3) return '';
  return `<div class="small dgwarn">⚠ ${esc(l.name)} is drawn for a ${lp > 1 ? 'landscape' : 'portrait'} screen; on this ${sp > 1 ? 'landscape' : 'portrait'} screen its parts are squeezed. Make a copy of the layout in this shape.</div>`;
}
// Playlists
const dgThumb = id => { const m = DG.media.find(x => x.id === id); return !m ? '<span class="dgth0">?</span>' : m.type === 'pdf' ? '<span class="dgtxt" style="background:#b42318">PDF</span>' : m.type === 'image' ? `<img src="/api/media/${esc(id)}/file" alt="" loading="lazy">` : `<video src="/api/media/${esc(id)}/file#t=1" muted preload="metadata"></video>`; };
const dgItemName = it => it.kind === 'widget' ? (it.widget?.title || it.title || (DG_WIDGETS.find(x => x[0] === it.widget?.type) || [, , 'Widget'])[2]) : it.kind === 'design' ? (it.design?.name || it.title || 'Designed slide') : it.kind === 'media' ? ((DG.media.find(x => x.id === it.src) || {}).name || '(deleted)') : it.kind === 'web' ? (/canva\.com\/design\//.test(it.url || '') ? '🎨 ' + (it.title || 'Canva design') : it.url) : it.kind === 'live' ? (it.title || 'Live input') : it.kind === 'ads' ? '📢 Ad break: the booked campaigns (Ad sales)' : it.kind === 'text' ? (it.title || it.text) : 'Playlist: ' + ((DG.playlists.find(x => x.id === it.src) || {}).name || '(deleted)');
const dgPlSecs = p => p.items.reduce((s, i) => s + (i.secs || 0), 0);
// Where a playlist or layout is used, so nobody wonders why a change shows (or does not) on a screen.
function dgUsedBy(c, plId) {
  const u = [];
  if (DG.def === c) u.push('every screen\'s default');
  const pd = DG.players.filter(p => p.default === c).length; if (pd) u.push(`default on ${pd} screen${pd === 1 ? '' : 's'}`);
  const ev = DG.events.filter(e => e.content === c).length; if (ev) u.push(`${ev} schedule entr${ev === 1 ? 'y' : 'ies'}`);
  if (plId) { const ly = DG.layouts.filter(l => l.zones.some(z => z.playlist === plId)).map(l => l.name); if (ly.length) u.push('layout ' + ly.join(', '));
    const pl = DG.playlists.filter(x => x.items.some(i => i.kind === 'playlist' && i.src === plId)).map(x => x.name); if (pl.length) u.push('inside ' + pl.join(', ')); }
  return u.length ? 'Used by ' + u.join(' · ') : 'Not used on any screen yet';
}
function dgPlaylists() {
  if (!DG.playlists.length) return `<div class="panel card"><p style="margin:0">No playlists yet. A playlist is pictures, videos, web pages and text slides that play in turn. ${can(2) ? '<button class="btn pri sm" data-dg="newpl">New playlist</button>' : ''}</p></div>`;
  return `<div class="dggrid">${DG.playlists.map(p => { const first = p.items.find(i => i.kind === 'media' || i.kind === 'design');
    return `<article class="panel dgcard"><div class="dgth">${first?.kind === 'design' ? dgDesThumb(first.design) : first ? dgThumb(first.src) : `<span class="muted small">${p.items.length ? esc(dgItemName(p.items[0])) : 'Empty'}</span>`}</div>
    <b>${esc(p.name)}</b><div class="muted small">${p.items.length} item${p.items.length === 1 ? '' : 's'} · ${dgDur(dgPlSecs(p))}${p.shuffle ? ' · shuffled' : ''} · ${esc(p.by)} ${esc(dgAgo(p.updated))}</div>
    <div class="muted small">${esc(dgUsedBy('playlist:' + p.id, p.id))}</div>
    <div class="row" style="gap:6px;flex-wrap:wrap"><button class="btn sm" data-dg="prev" data-id="playlist:${esc(p.id)}">Preview</button>${can(2) ? `<button class="btn sm" data-dg="playnow" data-id="playlist:${esc(p.id)}">Play now</button><button class="btn sm" data-dg="editpl" data-id="${esc(p.id)}">Edit</button><button class="btn sm" data-dg="copypl" data-id="${esc(p.id)}">Copy</button><button class="btn sm dan" data-dg="delpl" data-id="${esc(p.id)}">Delete</button>` : ''}</div></article>`; }).join('')}</div>`;
}
let dgPlCur = null;
HSDrag.rule('plitems', ['media', 'content'], (s, t, at) => dgPlCur && dgPlCur.put(s.id, at.index), { insert: '.dgitem', ok: s => s.kind === 'media' || s.id.startsWith('playlist:'), label: s => s.kind === 'media' ? '+ Add here' : '+ Play that playlist here' });
function dgPlEditor(p) {
  p = p ? JSON.parse(JSON.stringify(p)) : { id: '', name: '', items: [], shuffle: false };
  const mType = id => (DG.media.find(x => x.id === id) || {}).type;
  const dates = it => it.from || it.until ? `${it.from || '…'} to ${it.until || '…'}` : 'Always';
  const row = (it, n) => { const t = it.kind === 'media' ? mType(it.src) : it.kind;
    return `<div class="dgitem" data-n="${n}"><span class="dgdrag" title="Drag to reorder">⋮⋮</span>
    <div class="dgith">${it.kind === 'widget' ? `<span class="dgtxt" style="background:${esc(it.widget?.bg || '#0f2a5c')};color:${esc(it.widget?.fg || '#fff')}">${(DG_WIDGETS.find(x => x[0] === it.widget?.type) || [, '?'])[1]}</span>` : it.kind === 'design' ? dgDesThumb(it.design) : it.kind === 'media' ? dgThumb(it.src) : it.kind === 'text' ? `<span class="dgtxt" style="background:${esc(it.bg)};color:${esc(it.fg)}">Aa</span>` : it.kind === 'web' ? '<span class="dgtxt">www</span>' : '<span class="dgtxt">≡</span>'}</div>
    <div class="dgimeta"><b title="${esc(dgItemName(it))}">${esc(dgItemName(it))}</b>
      <div class="dgictl">
        <span class="pill off">${{ image: 'Picture', video: 'Video', pdf: 'PDF', text: 'Text slide', web: 'Web page', live: '🔴 Live input', ads: '📢 Ad break', playlist: 'Playlist', design: 'Designed slide', widget: (DG_WIDGETS.find(x => x[0] === it.widget?.type) || [, , 'Widget'])[2] }[t] || t}</span>
        ${it.kind === 'playlist' ? '<span class="muted small">plays its own items</span>' : `<label title="${t === 'video' ? '0 = the whole video' : t === 'pdf' ? 'Seconds per page' : 'Seconds on screen'}"><input type="number" min="0" max="86400" value="${it.secs}" data-f="secs"> ${t === 'pdf' ? 's per page' : t === 'video' && !it.secs ? 's (whole video)' : 's'}</label>`}
        <select data-f="transition" title="How it appears">${[['fade', 'Fade'], ['slide', 'Slide in from the right'], ['slide-right', 'Slide in from the left'], ['slide-up', 'Slide up'], ['slide-down', 'Slide down'], ['push', 'Push'], ['zoom', 'Zoom in'], ['zoom-out', 'Zoom out'], ['wipe', 'Wipe'], ['flip', 'Flip'], ['none', 'Cut']].map(([k, l]) => `<option value="${k}"${it.transition === k ? ' selected' : ''}>${l}</option>`).join('')}</select>
        ${(it.kind === 'media' && t !== 'pdf') || it.kind === 'live' ? `<select data-f="fit" title="How it fills the screen">${[['auto', 'Auto fit'], ['blur', 'Whole, blurred sides'], ['cover', 'Fill (crop)'], ['contain', 'Whole (black bars)'], ['stretch', 'Stretch']].map(([k, l]) => `<option value="${k}"${(it.fit || 'auto') === k ? ' selected' : ''}>${l}</option>`).join('')}</select>` : ''}
        ${t === 'video' || it.kind === 'live' ? `<label class="ck small"><input type="checkbox" data-f="sound"${it.mute === false ? ' checked' : ''}> Sound</label>` : ''}
        ${it.kind !== 'playlist' ? `<label class="ck small" title="An advertiser's item: each screen keeps a photo of it on screen, once an hour, for the proof-of-play report"><input type="checkbox" data-f="proof"${it.proof ? ' checked' : ''}> 📷 Proof photo</label>` : ''}
        <button type="button" class="btn sm dgdates${it.from || it.until ? ' on' : ''}" data-it="dates" title="Play only between dates">📅 ${esc(dates(it))}</button>
        ${it.kind !== 'playlist' ? `<button type="button" class="btn sm dgdates${it.when ? ' on' : ''}" data-it="rule" title="Smart content: play only when…">⚡ ${it.when ? esc(dgWhenText(it.when)) : 'Rule…'}</button>` : ''}
      </div>
      <div class="dgdrow" hidden><label>From <input type="date" value="${esc(it.from || '')}" data-f="from"></label><label>until <input type="date" value="${esc(it.until || '')}" data-f="until"></label><span class="muted small">Empty = always</span></div></div>
    <div class="row" style="gap:4px">${it.kind === 'text' || it.kind === 'design' || it.kind === 'widget' || it.kind === 'web' || it.kind === 'live' ? `<button type="button" class="btn sm${it.kind === 'design' ? ' pri' : ''}" data-it="edit">${it.kind === 'design' ? 'Open designer' : 'Edit'}</button>` : ''}<button type="button" class="btn sm" data-it="up" title="Earlier">↑</button><button type="button" class="btn sm" data-it="down" title="Later">↓</button><button type="button" class="btn sm dan" data-it="rm" title="Remove">✕</button></div></div>`; };
  modal(p.id ? 'Edit playlist' : 'New playlist', `<div class="g2"><label class="f"><span>Name</span><input type="text" id="plN" maxlength="80" value="${esc(p.name)}" placeholder="Weekend offers"></label>
      <label class="ck" style="align-self:end"><input type="checkbox" id="plS"${p.shuffle ? ' checked' : ''}> Shuffle (random order)</label></div>
    <div class="dgdrop" id="plDrop"><div id="plItems" class="dgitems" data-dt="plitems"></div><div class="dgdroph">Drop pictures, videos or PDFs here to upload and add them</div></div>
    <div id="plUp"></div><div id="plTray">${dgTray(['media', 'playlist'], 'Drag into the list above, where it should play (or click to add at the end)')}</div>
    <div class="row" style="flex-wrap:wrap;gap:6px;align-items:center"><label class="btn sm pri" for="plFile">⬆ Upload files</label><button type="button" class="btn sm pri" data-add="design">✎ Design a slide</button><button type="button" class="btn sm" data-add="widget">+ Widget</button><input type="file" id="plFile" accept="video/*,image/*,application/pdf,.pdf,.pptx,.ppt,.ppsx,.odp,.docx,.doc" multiple hidden>
      <button type="button" class="btn sm" data-add="media">+ From the media library</button><button type="button" class="btn sm" data-add="text">+ Text slide</button><button type="button" class="btn sm" data-add="web">+ Web page</button><button type="button" class="btn sm" data-add="canva" title="A design made in Canva">+ Canva design</button><button type="button" class="btn sm" data-add="ads" title="The slots advertisers book (Ad sales)">📢 Ad break</button><button type="button" class="btn sm" data-add="live" title="HDMI capture stick, IP camera, live stream or YouTube Live">🔴 Live input</button>${DG.playlists.filter(x => x.id !== p.id).length ? '<button type="button" class="btn sm" data-add="playlist">+ Another playlist</button>' : ''}
      <span class="sp"></span><span class="muted small" id="plTot"></span></div>
    <div class="row small" style="gap:8px;align-items:center;flex-wrap:wrap"><span class="muted">Every picture and slide:</span><input type="number" id="plAll" min="1" max="3600" value="10" style="width:70px"> s <button type="button" class="btn sm" id="plAllB">Apply</button></div>
    <div class="row small" style="gap:8px;align-items:center;flex-wrap:wrap"><span class="muted">Every picture and video:</span><select id="plFitAll" style="width:auto">${[['auto', 'Auto fit'], ['blur', 'Whole, blurred sides'], ['cover', 'Fill (crop)'], ['contain', 'Whole (black bars)'], ['stretch', 'Stretch']].map(([k, l]) => `<option value="${k}">${l}</option>`).join('')}</select> <button type="button" class="btn sm" id="plFitB">Apply</button>
      <span class="muted" style="margin-left:8px">Every item appears with:</span><select id="plTrAll" style="width:auto">${[['fade', 'Fade'], ['slide', 'Slide in from the right'], ['slide-right', 'Slide in from the left'], ['slide-up', 'Slide up'], ['slide-down', 'Slide down'], ['push', 'Push'], ['zoom', 'Zoom in'], ['zoom-out', 'Zoom out'], ['wipe', 'Wipe'], ['flip', 'Flip'], ['none', 'Cut']].map(([k, l]) => `<option value="${k}">${l}</option>`).join('')}</select> <button type="button" class="btn sm" id="plTrB">Apply</button></div>`,
    async () => { await save(); toast('Playlist saved'); dgLoad(); }, 'Save');
  $('#mform').classList.add('wide');
  // The Save button closes; "Save and preview" keeps it saved and shows it playing.
  $('#mok').insertAdjacentHTML('beforebegin', '<button type="button" class="btn" id="plPrev">Save and preview</button>');
  let checkedSig = '';
  const save = async (force) => { sync(); if (!$('#plN').value.trim()) throw new Error('Name the playlist.'); if (!p.items.length) throw new Error('Add at least one item.');
    // 13 Dec 2026: the content check. Problems are listed once; pressing Save again saves anyway.
    const sig = JSON.stringify(p.items);
    if (!force && sig !== checkedSig) { const iss = await dgCheckPlaylist(p); checkedSig = sig;
      if (iss.length) { const e = new Error(''); e.html = `<b>${iss.length} thing${iss.length === 1 ? '' : 's'} to look at before it goes to the screens</b>${dgCheckList(iss.slice(0, 12))}${iss.length > 12 ? `<p class="muted small">…and ${iss.length - 12} more.</p>` : ''}<p class="small" style="margin:4px 0 0">Fix them, or press Save again to save as it is.</p>`; throw e; } }
    // 19 Dec 2026: a playlist that is already on screens asks before the change goes out.
    if (p.id && !p._asked) { const u = dgUsedBy('playlist:' + p.id, p.id); if (!u.startsWith('Not used') && !(await liveAsk('Publish the changes to the screens?', `“${esc($('#plN').value)}” is in use (${esc(u.replace('Used by ', ''))}). The screens show the new version within 30 seconds.`, 'Publish'))) { const e = new Error('Not saved.'); throw e; } p._asked = true; setTimeout(() => { p._asked = false; }, 3000); }
    const r = await api('PUT', '/api/ds/playlists', { ...p, _asked: undefined, name: $('#plN').value, shuffle: $('#plS').checked }); p.id = r.id; p.items = r.items; return r; };
  $('#plPrev').onclick = async () => { try { await save(); await dgLoad(); dgPreview('playlist:' + p.id); } catch (e) { if (e.html) $('#merr').innerHTML = e.html; else $('#merr').textContent = e.message; } };
  const sync = () => $$('#plItems .dgitem').forEach(el => { const it = p.items[+el.dataset.n]; el.querySelectorAll('[data-f]').forEach(f => { if (f.dataset.f === 'sound') it.mute = !f.checked; else if (f.dataset.f === 'proof') it.proof = f.checked; else it[f.dataset.f] = f.type === 'number' ? +f.value : f.value; }); });
  const total = () => { const s = dgPlSecs(p), v = p.items.filter(i => i.kind === 'media' && mType(i.src) === 'video' && !i.secs).length; return p.items.length ? `${p.items.length} item${p.items.length === 1 ? '' : 's'} · ${s >= 60 ? Math.floor(s / 60) + ' min ' : ''}${s % 60} s${v ? ` + ${v} whole video${v === 1 ? '' : 's'}` : ''}` : ''; };
  const draw = () => { $('#plItems').innerHTML = p.items.length ? p.items.map(row).join('') : '<p class="muted small" style="margin:6px 0">Empty: upload files, or add from the media library, a text slide or a web page.</p>'; $('#plTot').textContent = total(); dgHydrate($('#plItems')); wire(); };
  const wire = () => $$('#plItems .dgitem').forEach(el => {
    const n = +el.dataset.n;
    el.querySelectorAll('[data-f]').forEach(f => f.onchange = () => { sync(); $('#plTot').textContent = total(); });
    el.querySelectorAll('[data-it]').forEach(bt => bt.onclick = () => { sync(); const a = bt.dataset.it;
      if (a === 'dates') { const d = el.querySelector('.dgdrow'); d.hidden = !d.hidden; return; }
      if (a === 'rule') { const it0 = p.items[n]; return dgWhenEdit(it0.when, w => { it0.when = w; draw(); }); }
      if (a === 'rm') p.items.splice(n, 1); else if (a === 'up' && n > 0) p.items.splice(n - 1, 0, p.items.splice(n, 1)[0]); else if (a === 'down' && n < p.items.length - 1) p.items.splice(n + 1, 0, p.items.splice(n, 1)[0]); else if (a === 'edit') return p.items[n].kind === 'widget' ? dgWidgetForm(p.items[n].widget, w => { p.items[n].widget = w; p.items[n].title = w.title; draw(); }) : p.items[n].kind === 'web' ? dgWebForm(p.items[n], x => { p.items[n] = x; draw(); }) : p.items[n].kind === 'live' ? dgLiveForm(p.items[n], x => { p.items[n] = x; draw(); }) : p.items[n].kind === 'design' ? dgDesigner(p.items[n].design, dd => { p.items[n].design = dd; p.items[n].title = dd.name; draw(); }) : textItem(p.items[n], draw);
      draw(); });
  });
  const addMedia = s0 => { const type = s0.type === 'media' ? 'video' : s0.type === 'document' ? 'pdf' : 'image';
    if (!DG.media.some(x => x.id === s0.id)) DG.media.push({ id: s0.id, name: s0.name, type, fmt: s0.fmt });
    p.items.push({ id: '', kind: 'media', src: s0.id, secs: type === 'video' ? 0 : 10, transition: 'fade', fit: 'auto', mute: true }); };
  const upload = async files => { sync();
    for (const f of files) { const fd = new FormData(); fd.append('file', f); fd.append('name', f.name);
      try { addMedia(await uploadWithProgress('/api/media', fd, $('#plUp'), 'Uploading ' + f.name)); draw(); } catch (e) { fail(e); } } };
  $('#plFile').onchange = e => { upload([...e.target.files]); e.target.value = ''; };
  const dz = $('#plDrop');
  dz.ondragover = e => { if (e.dataTransfer.types.includes('Files')) { e.preventDefault(); dz.classList.add('over'); } };
  dz.ondragleave = () => dz.classList.remove('over');
  dz.ondrop = e => { dz.classList.remove('over'); if (e.dataTransfer.files.length) { e.preventDefault(); upload([...e.dataTransfer.files]); } };
  // 19 Dec 2026: drag items to reorder (mouse, finger on ⋮⋮, pen), and drag media or playlists in from the tray.
  HSDrag.sortable($('#plItems'), { items: '.dgitem', handle: '.dgdrag', move: (f, t) => { sync(); p.items.splice(t, 0, p.items.splice(f, 1)[0]); draw(); } });
  const put = (id, at) => { sync(); const n0 = p.items.length;
    if (id.startsWith('playlist:')) { if (id.slice(9) === p.id) return toast('A playlist cannot play inside itself', 'err'); p.items.push({ id: '', kind: 'playlist', src: id.slice(9), secs: 0, transition: 'fade' }); }
    else { const m = DG.media.find(x => x.id === id); if (!m) return; addMedia({ id, ...m, type: { video: 'media', pdf: 'document', image: 'image' }[m.type] }); }
    if (p.items.length > n0 && at != null && at < n0) p.items.splice(at, 0, p.items.pop());
    draw(); const el = $$('#plItems .dgitem')[at != null && at < n0 ? at : p.items.length - 1]; if (el) { el.classList.add('dkland'); el.scrollIntoView({ block: 'nearest', behavior: 'smooth' }); } };
  dgPlCur = { put, id: p.id };
  $('#plTray').onclick = e => { const c = e.target.closest('.dkchip'); if (c) put(c.dataset.dkId); };
  // 16 Dec 2026: one choice for the whole playlist instead of changing each item (PDFs and widgets keep their own).
  $('#plFitB').onclick = () => { sync(); const v = $('#plFitAll').value; let n = 0; p.items.forEach(i => { if (i.kind === 'media' && mType(i.src) !== 'pdf') { i.fit = v; n++; } }); draw(); toast(n ? `${n} item${n === 1 ? '' : 's'} set to "${$('#plFitAll').selectedOptions[0].text}". Save to keep it.` : 'No pictures or videos in this playlist.'); };
  $('#plTrB').onclick = () => { sync(); const v = $('#plTrAll').value; p.items.forEach(i => { i.transition = v; }); draw(); toast('Every item set to "' + $('#plTrAll').selectedOptions[0].text + '". Save to keep it.'); };
  $('#plAllB').onclick = () => { sync(); const v = +$('#plAll').value || 10; p.items.forEach(i => { if (i.kind === 'text' || (i.kind === 'media' && mType(i.src) === 'image')) i.secs = v; }); draw(); };
  $$('[data-add]').forEach(bt => bt.onclick = () => { sync(); const k = bt.dataset.add;
    if (k === 'media') return mediaPick(ids => { ids.forEach(id => addMedia({ id, ...DG.media.find(x => x.id === id), type: { video: 'media', pdf: 'document', image: 'image' }[mType(id)] })); draw(); });
    if (k === 'text') return textItem(null, it => { p.items.push(it); draw(); });
    if (k === 'widget') return dgWidgetForm(null, w => { p.items.push({ id: '', kind: 'widget', widget: w, title: w.title, secs: ['youtube', 'counter', 'clock', 'dashboard', 'slides', 'ticker', 'rooms', 'events', 'schedule', 'prayer', 'worldclock'].includes(w.type) ? 60 : ['social', 'notices', 'people', 'menu'].includes(w.type) ? 45 : 20, transition: 'fade' }); draw(); });
    if (k === 'design') return dgTemplatePick(t => dgDesigner(t, dd => { p.items.push({ id: '', kind: 'design', design: dd, title: dd.name, secs: 10, transition: 'fade' }); draw(); }));
    if (k === 'web') return dgWebForm(null, x => { p.items.push(x); draw(); });
    if (k === 'canva') return dgCanvaForm(x => { p.items.push(x); draw(); });
    if (k === 'ads') { p.items.push({ id: '', kind: 'ads', title: 'Ad break', secs: 0, transition: 'fade' }); toast('Ad break added: the campaigns booked in Ad sales play here'); return draw(); }
    if (k === 'live') return dgLiveForm(null, x => { p.items.push(x); draw(); });
    if (k === 'playlist') return overlay('Another playlist', `<label class="f"><span>Playlist</span><select id="opP">${DG.playlists.filter(x => x.id !== p.id).map(x => `<option value="${esc(x.id)}">${esc(x.name)}</option>`).join('')}</select></label><p class="muted small">Its items play here, in its order.</p>`, ov => {
      p.items.push({ id: '', kind: 'playlist', src: ov.querySelector('#opP').value, secs: 0, transition: 'fade' }); draw(); });
  });
  draw();
  // Small dialogs on top of the playlist editor, which stays open beneath them.
  function overlay(title, body, ok, okLabel = 'Add') {
    const ov = document.createElement('div'); ov.className = 'mask dgover';
    ov.innerHTML = `<div class="modal"><h2>${esc(title)}</h2>${body}<div class="acts"><button type="button" class="btn" data-close>Cancel</button><button type="button" class="btn pri" data-ok>${esc(okLabel)}</button></div></div>`;
    document.body.appendChild(ov);
    ov.querySelector('[data-close]').onclick = () => ov.remove();
    ov.querySelector('[data-ok]').onclick = () => { if (ok(ov) !== false) ov.remove(); };
    const f = ov.querySelector('input,select,textarea'); f && f.focus();
    return ov;
  }
  function mediaPick(done) {
    const ov = overlay('Media library', `<div class="row" style="gap:8px;flex-wrap:wrap;align-items:center"><input type="search" id="mpQ" placeholder="Search" style="flex:1;min-width:160px">
        ${['all', 'image', 'video', 'pdf'].map(k => `<button type="button" class="chip${k === 'all' ? ' on' : ''}" data-mpk="${k}">${{ all: 'All', image: 'Pictures', video: 'Videos', pdf: 'PDFs' }[k]}</button>`).join('')}
        <label class="btn sm" for="mpUp">⬆ Upload</label><input type="file" id="mpUp" accept="video/*,image/*,application/pdf,.pdf,.pptx,.ppt,.ppsx,.odp,.docx,.doc" multiple hidden></div><div id="mpUpl"></div>
      <div class="dgpick" id="mpG"></div><div class="muted small" id="mpN"></div>`, o => done([...o.querySelectorAll('.dgpk input:checked')].map(x => x.value)));
    ov.querySelector('.modal').classList.add('wide');
    let kind = 'all'; const chosen = new Set();
    const grid = () => { const q = ov.querySelector('#mpQ').value.toLowerCase();
      const list = DG.media.filter(m => (kind === 'all' || m.type === kind) && (!q || m.name.toLowerCase().includes(q)));
      ov.querySelector('#mpG').innerHTML = list.length ? list.map(m => `<label class="dgpk"><input type="checkbox" value="${esc(m.id)}"${chosen.has(m.id) ? ' checked' : ''}><div class="dgth">${m.type === 'pdf' ? '<span class="dgtxt" style="background:#b42318">PDF</span>' : dgThumb(m.id)}</div><span class="small">${esc(m.name)}</span></label>`).join('') : '<p class="muted">Nothing here yet: upload pictures, videos or PDFs.</p>';
      ov.querySelectorAll('.dgpk input').forEach(c => c.onchange = () => { c.checked ? chosen.add(c.value) : chosen.delete(c.value); ov.querySelector('#mpN').textContent = chosen.size ? `${chosen.size} chosen` : ''; ov.querySelector('[data-ok]').textContent = chosen.size ? `Add ${chosen.size}` : 'Add'; }); };
    ov.querySelector('#mpQ').oninput = grid;
    ov.querySelectorAll('[data-mpk]').forEach(b => b.onclick = () => { kind = b.dataset.mpk; ov.querySelectorAll('[data-mpk]').forEach(x => x.classList.toggle('on', x === b)); grid(); });
    ov.querySelector('#mpUp').onchange = async e => { for (const f of [...e.target.files]) { const fd = new FormData(); fd.append('file', f); fd.append('name', f.name);
        try { const s0 = await uploadWithProgress('/api/media', fd, ov.querySelector('#mpUpl'), 'Uploading ' + f.name); const type = s0.type === 'media' ? 'video' : s0.type === 'document' ? 'pdf' : 'image'; DG.media.push({ id: s0.id, name: s0.name, type, fmt: s0.fmt }); chosen.add(s0.id); grid(); } catch (err) { fail(err); } }
      e.target.value = ''; ov.querySelector('#mpN').textContent = `${chosen.size} chosen`; ov.querySelector('[data-ok]').textContent = `Add ${chosen.size}`; };
    grid();
  }
  function textItem(it, done) {
    const t = it || { id: '', kind: 'text', title: '', text: '', bg: '#0f2a5c', fg: '#ffffff', secs: 10, transition: 'fade' };
    const ov = overlay('Text slide', `<label class="f"><span>Title</span><input type="text" id="tsT" maxlength="120" value="${esc(t.title)}" placeholder="Biryani 20% off"></label>
      <label class="f"><span>Text</span><textarea id="tsX" rows="3" maxlength="600" placeholder="This weekend only">${esc(t.text)}</textarea></label>
      <div class="g2"><label class="f"><span>Background</span><input type="color" id="tsB" value="${esc(t.bg)}"></label><label class="f"><span>Text colour</span><input type="color" id="tsF" value="${esc(t.fg)}"></label></div>
      <div class="row" style="gap:6px;flex-wrap:wrap">${[['#0f2a5c', '#ffffff'], ['#b42318', '#ffffff'], ['#f2a20c', '#1a1203'], ['#166534', '#ffffff'], ['#111111', '#f5c542'], ['#ffffff', '#111111']].map(([b, f]) => `<button type="button" class="dgsw" data-sw="${b}|${f}" style="background:${b};color:${f}">Aa</button>`).join('')}</div>
      <div class="dgts" id="tsP"></div>`, o => {
      t.title = o.querySelector('#tsT').value; t.text = o.querySelector('#tsX').value; t.bg = o.querySelector('#tsB').value; t.fg = o.querySelector('#tsF').value;
      if (!t.title && !t.text) { toast('Type a title or text', 'err'); return false; }
      done(t); }, it ? 'Done' : 'Add');
    const pv = () => { const d = ov.querySelector('#tsP'); d.style.background = ov.querySelector('#tsB').value; d.style.color = ov.querySelector('#tsF').value; d.innerHTML = `<b>${esc(ov.querySelector('#tsT').value)}</b><span>${esc(ov.querySelector('#tsX').value)}</span>`; };
    ov.querySelectorAll('input,textarea').forEach(x => x.oninput = pv);
    ov.querySelectorAll('[data-sw]').forEach(b => b.onclick = () => { const [bg, fg] = b.dataset.sw.split('|'); ov.querySelector('#tsB').value = bg; ov.querySelector('#tsF').value = fg; pv(); });
    pv();
  }
}

// Layouts
const dgZoneBoxes = (zones, shape) => `<div class="dglay ${shape === 'portrait' ? 'por' : ''}">${zones.map(z => `<i style="left:${z.x}%;top:${z.y}%;width:${z.w}%;height:${z.h}%" class="k-${esc(z.kind)}"><span>${esc(z.name)}</span></i>`).join('')}</div>`;
// 13 Dec 2026, Sign Pro 3 part 2: touch kiosks. A home page of big buttons; each opens a playlist, a picture or video,
// or a web page full screen, with Home and Back; nobody touching for a while: back to the attract loop.
const dgKiTarget = t => !t ? 'nothing' : t.startsWith('playlist:') ? 'playlist ' + ((DG.playlists.find(p => p.id === t.slice(9)) || {}).name || '(deleted)') : t.startsWith('media:') ? ((DG.media.find(m => m.id === t.slice(6)) || {}).name || 'a file') : t.startsWith('web:') ? t.slice(4).replace(/^https?:\/\//, '') : t;
function dgKiThumb(k) {
  return `<div class="dgki" style="background:${esc(k.bg)};color:${esc(k.fg)}"><b>${esc(k.title || k.name)}</b><div class="dgkig">${k.buttons.slice(0, 8).map(b => `<span style="background:${esc(b.color || k.accent)}">${esc(b.icon || '')} ${esc(b.label)}</span>`).join('')}</div></div>`;
}
function dgKiosks() {
  const K = DG.kiosks || [];
  return K.length ? `<div class="dggrid">${K.map(k => `<article class="panel dgcard">${dgKiThumb(k)}<b>${esc(k.name)}</b>
      <div class="muted small">${k.buttons.length} button${k.buttons.length === 1 ? '' : 's'} · ${k.attract ? 'loop: ' + esc((DG.playlists.find(p => p.id === k.attract) || {}).name || '(deleted)') : 'home page when idle'} · back after ${k.idleSecs} s</div>
      <div class="muted small">${esc(dgUsedBy('kiosk:' + k.id))}</div>
      <div class="row" style="gap:6px;flex-wrap:wrap"><button class="btn sm" data-dg="prev" data-id="kiosk:${esc(k.id)}">Try it</button>${can(2) ? `<button class="btn sm" data-dg="playnow" data-id="kiosk:${esc(k.id)}">Play now</button><button class="btn sm" data-dg="editki" data-id="${esc(k.id)}">Edit</button><button class="btn sm dan" data-dg="delki" data-id="${esc(k.id)}">Delete</button>` : ''}</div></article>`).join('')}</div>`
    : `<div class="panel card"><p style="margin:0">No touch kiosks yet. A kiosk is a touch screen with big buttons (Menu, Offers, Find a doctor, Floor plan…); each opens a playlist, a picture or a web page. When nobody touches it, it goes back to its loop. ${can(2) ? '<button class="btn pri sm" data-dg="newki">New kiosk</button>' : ''}</p></div>`;
}
let dgKiCur = null;
HSDrag.rule('kibtn', ['content', 'media'], (s, t) => dgKiCur && dgKiCur(+t.dataset.i, s.id), { ok: s => s.kind === 'media' ? ['image', 'video', 'pdf'].includes((DG.media.find(x => x.id === s.id) || {}).type) : s.id.startsWith('playlist:'), label: (s, t) => `👆 “${(t.querySelector('[data-kb=label]') || {}).value || 'This button'}” opens it` });
function dgKiEditor(k0) {
  const k = JSON.parse(JSON.stringify(k0 || { name: '', title: 'Welcome', subtitle: 'Touch to explore', bg: '#0f172a', fg: '#ffffff', accent: (DG.brand && DG.brand.colors && DG.brand.colors[0]) || '#125aa7', bgSrc: '', logo: true, attract: '', idleSecs: 60,
    buttons: [{ label: 'Menu', icon: '🍽', target: '' }, { label: 'Offers', icon: '🏷', target: '' }, { label: 'Find us', icon: '🗺', target: '' }] }));
  const media = DG.media.filter(m => m.type === 'image' || m.type === 'video' || m.type === 'pdf');
  const tgtSel = (t, i) => `<select data-kb="target" data-i="${i}" style="width:auto;max-width:220px"><option value="">Opens…</option>${DG.playlists.length ? `<optgroup label="Playlists">${DG.playlists.map(p => `<option value="playlist:${esc(p.id)}"${t === 'playlist:' + p.id ? ' selected' : ''}>${esc(p.name)}</option>`).join('')}</optgroup>` : ''}${media.length ? `<optgroup label="Pictures, videos, PDFs">${media.map(m => `<option value="media:${esc(m.id)}"${t === 'media:' + m.id ? ' selected' : ''}>${esc(m.name)}</option>`).join('')}</optgroup>` : ''}<option value="web"${t.startsWith('web:') ? ' selected' : ''}>A web page…</option></select>`;
  modal(k0 ? 'Edit kiosk' : 'New touch kiosk', `<div class="g2"><label class="f"><span>Name</span><input type="text" id="kiN" maxlength="80" value="${esc(k.name)}" placeholder="Lobby kiosk"></label>
      <label class="f"><span>When nobody touches it for <input type="number" id="kiI" min="10" max="3600" value="${k.idleSecs}" style="width:80px;display:inline-block"> s, go back to</span><div class="row" style="gap:6px;align-items:center"><select id="kiA" style="flex:1"><option value="">the home page</option>${DG.playlists.map(p => `<option value="${esc(p.id)}"${k.attract === p.id ? ' selected' : ''}>the loop: ${esc(p.name)}</option>`).join('')}</select></div></label></div>
    <div class="g2"><label class="f"><span>Title on the home page</span><input type="text" id="kiT" maxlength="80" value="${esc(k.title)}"></label><label class="f"><span>Line under it</span><input type="text" id="kiS" maxlength="160" value="${esc(k.subtitle)}"></label></div>
    <div class="row" style="gap:12px;flex-wrap:wrap;align-items:end"><label class="f"><span>Background</span><input type="color" id="kiBg" value="${esc(k.bg)}"></label><label class="f"><span>Text</span><input type="color" id="kiFg" value="${esc(k.fg)}"></label><label class="f"><span>Buttons</span><input type="color" id="kiAc" value="${esc(k.accent)}"></label>
      <label class="f" style="flex:1"><span>Background picture</span><select id="kiBs"><option value="">None</option>${DG.media.filter(m => m.type === 'image').map(m => `<option value="${esc(m.id)}"${k.bgSrc === m.id ? ' selected' : ''}>${esc(m.name)}</option>`).join('')}</select></label><label class="ck"><input type="checkbox" id="kiL"${k.logo ? ' checked' : ''}> Logo (brand kit)</label></div>
    <div class="f"><span>Buttons (up to 24; the grid fits them to the screen)</span><div id="kiB"></div><button type="button" class="btn sm" id="kiAdd">+ Add a button</button></div>
    ${dgTray(['playlist', 'media'], 'Drag onto a button to choose what it opens; drag ⋮⋮ to reorder the buttons')}
    <div id="kiPv" class="dgkipv"></div>`,
    async () => {
      sync();
      const bad = k.buttons.find(b => !b.label.trim() || !b.target || b.target === 'web' || b.target === 'web:'); if (bad) throw new Error(`Choose what “${bad.label || 'a button'}” opens.`);
      if (k0) { const u = dgUsedBy('kiosk:' + k0.id); if (!u.startsWith('Not used') && !(await liveAsk('Publish the changes to the screens?', `This kiosk is in use (${esc(u.replace('Used by ', ''))}). The screens show the new version within 30 seconds.`, 'Publish'))) return false; }
      await api('PUT', '/api/ds/kiosks', Object.assign(k, { id: k0 ? k0.id : '' })); toast('Saved'); dgLoad();
    }, 'Save');
  const sync = () => {
    Object.assign(k, { name: $('#kiN').value.trim(), title: $('#kiT').value, subtitle: $('#kiS').value, bg: $('#kiBg').value, fg: $('#kiFg').value, accent: $('#kiAc').value, bgSrc: $('#kiBs').value, logo: $('#kiL').checked, attract: $('#kiA').value, idleSecs: +$('#kiI').value || 60 });
    $$('#kiB [data-kb]').forEach(f => { const b = k.buttons[+f.dataset.i]; if (!b) return; const n = f.dataset.kb;
      if (n === 'target') { if (f.value !== 'web') b.target = f.value; else if (!(b.target || '').startsWith('web:')) b.target = 'web:'; }
      else if (n === 'url') { if ((b.target || '').startsWith('web:')) b.target = 'web:' + f.value.trim(); }
      else b[n] = f.value; });
  };
  const draw = () => {
    $('#kiB').innerHTML = k.buttons.map((b, i) => `<div class="row dgkirow" data-dt="kibtn" data-i="${i}" style="gap:6px;align-items:center;flex-wrap:wrap"><span class="dgdrag" title="Drag to reorder">⋮⋮</span><input type="text" data-kb="icon" data-i="${i}" value="${esc(b.icon || '')}" maxlength="8" placeholder="🙂" style="width:52px;text-align:center"><input type="text" data-kb="label" data-i="${i}" value="${esc(b.label)}" maxlength="40" placeholder="Label" style="width:150px"><input type="text" data-kb="sub" data-i="${i}" value="${esc(b.sub || '')}" maxlength="80" placeholder="Small line (optional)" style="flex:1;min-width:140px">
      ${tgtSel(b.target || '', i)}${(b.target || '').startsWith('web:') ? `<input type="url" data-kb="url" data-i="${i}" value="${esc(b.target.slice(4))}" placeholder="https://…" style="width:200px">` : ''}<input type="color" data-kb="color" data-i="${i}" value="${esc(b.color || k.accent)}" title="Button colour"><button type="button" class="btn sm" data-ku="${i}" title="Move up">↑</button><button type="button" class="btn sm dan" data-kx="${i}" title="Remove">✕</button></div>`).join('');
    $$('#kiB [data-kb]').forEach(f => { f.oninput = () => { sync(); pv(); }; if (f.tagName === 'SELECT') f.onchange = () => { sync(); draw(); }; });
    $$('#kiB [data-kx]').forEach(b => b.onclick = () => { sync(); k.buttons.splice(+b.dataset.kx, 1); draw(); });
    $$('#kiB [data-ku]').forEach(b => b.onclick = () => { sync(); const i = +b.dataset.ku; if (i > 0) { [k.buttons[i - 1], k.buttons[i]] = [k.buttons[i], k.buttons[i - 1]]; draw(); } });
    HSDrag.sortable($('#kiB'), { items: '.dgkirow', handle: '.dgdrag', move: (f, t) => { sync(); k.buttons.splice(t, 0, k.buttons.splice(f, 1)[0]); draw(); } });
    dgKiCur = (i, id) => { sync(); const b = k.buttons[i]; if (!b) return; b.target = id.startsWith('playlist:') ? id : 'media:' + id;
      const nm = id.startsWith('playlist:') ? (DG.playlists.find(x => x.id === id.slice(9)) || {}).name : (DG.media.find(x => x.id === id) || {}).name;
      draw(); toast(`“${b.label || 'Button ' + (i + 1)}” opens ${nm}`); const r = $$('#kiB .dgkirow')[i]; if (r) r.classList.add('dkland'); };
    pv();
  };
  const pv = () => { $('#kiPv').innerHTML = dgKiThumb(k); };
  $('#kiAdd').onclick = () => { sync(); if (k.buttons.length >= 24) return; k.buttons.push({ label: '', icon: '', target: '' }); draw(); };
  ['#kiT', '#kiS', '#kiBg', '#kiFg', '#kiAc'].forEach(x => $(x).oninput = () => { sync(); pv(); });
  draw();
}
function dgLayouts() {
  return DG.layouts.length ? `<div class="dggrid">${DG.layouts.map(l => `<article class="panel dgcard">${dgZoneBoxes(l.zones, l.shape)}<b>${esc(l.name)}</b>
      <div class="muted small">${l.zones.map(z => esc(z.name) + ': ' + (z.kind === 'playlist' ? esc((DG.playlists.find(p => p.id === z.playlist) || {}).name || 'nothing') : z.kind === 'ticker' ? 'ticker' : z.kind === 'clock' ? 'clock' : 'text')).join(' · ')}</div>
      <div class="muted small">${esc(dgUsedBy('layout:' + l.id))}</div>
      <div class="row" style="gap:6px;flex-wrap:wrap"><button class="btn sm" data-dg="prev" data-id="layout:${esc(l.id)}">Preview</button>${can(2) ? `<button class="btn sm" data-dg="playnow" data-id="layout:${esc(l.id)}">Play now</button><button class="btn sm" data-dg="copyly" data-id="${esc(l.id)}">Copy</button><button class="btn sm" data-dg="editly" data-id="${esc(l.id)}">Edit</button><button class="btn sm dan" data-dg="delly" data-id="${esc(l.id)}">Delete</button>` : ''}</div></article>`).join('')}</div>`
    : `<div class="panel card"><p style="margin:0">No layouts yet. A playlist plays full screen by itself; a layout divides the screen into parts: a main playlist with a ticker, a side column, a clock or a menu board. ${can(2) ? '<button class="btn pri sm" data-dg="newly">New layout</button>' : ''}</p></div>`;
}
const DG_SHAPES = [['1920x1080', 'Landscape 16:9 (Full HD, 4K, 8K)'], ['1080x1920', 'Portrait 9:16'], ['3840x1080', 'Two screens side by side (32:9, dual output)'], ['1080x3840', 'Two portrait screens stacked'], ['3840x2160', 'Four screens as one (2×2)'], ['custom', 'Other size (LED wall, stretched display)…']];
function dgDur(s) { s = Math.round(s); return s < 60 ? s + ' s' : s < 3600 ? Math.floor(s / 60) + ' min' + (s % 60 ? ' ' + s % 60 + ' s' : '') : Math.floor(s / 3600) + ' h ' + Math.round(s % 3600 / 60) + ' min'; }
let dgLyCur = null;
HSDrag.rule('zone', 'content', (s, t) => dgLyCur && dgLyCur(+t.dataset.n, s.id), { ok: (s, t) => t.dataset.kind === 'playlist' && s.id.startsWith('playlist:'), label: (s, t) => `▶ Plays in ${t.textContent.trim().split('\n')[0].slice(0, 30) || 'this part'}` });
function dgLyEditor(l) {
  if (!l) {
    modal('New layout: choose a starting point', `<div class="dgtpls"><button type="button" class="dgtpl" data-t=""><div class="dglay"><i style="left:0;top:0;width:100%;height:100%" class="k-playlist"><span>Draw your own</span></i></div><span>Blank: draw your own parts</span></button>${DG.templates.map(t => `<button type="button" class="dgtpl" data-t="${esc(t.id)}">${dgZoneBoxes(t.zones, t.shape)}<span>${esc(t.name)}</span></button>`).join('')}</div>`, null);
    $('#mform').classList.add('wide');
    $$('.dgtpl').forEach(b => b.onclick = () => {
      const t = DG.templates.find(x => x.id === b.dataset.t) || { id: 'custom', name: 'My layout', shape: 'landscape', zones: [{ id: 'main', name: 'Main', x: 0, y: 0, w: 100, h: 100, kind: 'playlist' }] };
      const por = t.shape === 'portrait';
      dgLyEditor({ id: '', name: t.name, template: t.id, shape: t.shape, width: por ? 1080 : 1920, height: por ? 1920 : 1080, bg: '#000000',
        zones: t.zones.map(z => ({ ...z, playlist: '', text: z.kind === 'ticker' ? 'Welcome' : z.kind === 'text' ? 'Today\'s menu' : '', bg: z.kind === 'ticker' ? '#0f2a5c' : z.kind === 'text' ? '#111111' : '#000000', fg: '#ffffff' })) });
    });
    return;
  }
  l = JSON.parse(JSON.stringify(l)); l.width = l.width || (l.shape === 'portrait' ? 1080 : 1920); l.height = l.height || (l.shape === 'portrait' ? 1920 : 1080);
  let sel = 0;
  const KIND = { playlist: 'Playlist', ticker: 'Scrolling text', clock: 'Clock', text: 'Text' };
  const shapeVal = () => DG_SHAPES.some(s => s[0] === `${l.width}x${l.height}`) ? `${l.width}x${l.height}` : 'custom';
  modal(l.id ? 'Edit layout' : 'New layout', `<div class="g2" style="grid-template-columns:2fr 2fr 1fr"><label class="f"><span>Name</span><input type="text" id="lyN" maxlength="80" value="${esc(l.name)}"></label>
      <label class="f"><span>Screen</span><select id="lyS">${DG_SHAPES.map(([k, t]) => `<option value="${k}"${shapeVal() === k ? ' selected' : ''}>${t}</option>`).join('')}</select></label>
      <label class="f"><span>Background</span><input type="color" id="lyB" value="${esc(l.bg)}"></label></div>
    <div class="row small" id="lyWH" style="gap:6px;align-items:center${shapeVal() === 'custom' ? '' : ';display:none'}">Width <input type="number" id="lyW" min="320" max="15360" value="${l.width}" style="width:90px"> × height <input type="number" id="lyH" min="180" max="15360" value="${l.height}" style="width:90px"> pixels</div>
    <div class="dglyed"><div class="dgcanvas" id="lyC"></div>
      <div class="dglyside"><div class="row" style="gap:6px;flex-wrap:wrap"><button type="button" class="btn sm pri" data-lyadd="playlist">+ Playlist part</button><button type="button" class="btn sm" data-lyadd="ticker">+ Scrolling text</button><button type="button" class="btn sm" data-lyadd="clock">+ Clock</button><button type="button" class="btn sm" data-lyadd="text">+ Text</button></div>
        <div id="lyZ"></div></div></div>
    ${dgTray(['playlist'], 'Drag a playlist onto a playlist part to choose what it plays')}
    <p class="muted small" style="margin:0">Drag a part to move it, drag its corner to resize it. Parts are kept in percent, so the layout fits any screen of this shape; the screen size is only needed for odd shapes such as LED walls.</p>`,
    async () => { sideSync(); if (!l.zones.length) throw new Error('Add at least one part.');
      if (l.id) { const u = dgUsedBy('layout:' + l.id); if (!u.startsWith('Not used') && !(await liveAsk('Publish the changes to the screens?', `This layout is in use (${esc(u.replace('Used by ', ''))}). The screens show the new version within 30 seconds.`, 'Publish'))) return false; }
      await api('PUT', '/api/ds/layouts', { ...l, name: $('#lyN').value, bg: $('#lyB').value }); toast('Layout saved'); dgLoad(); }, 'Save');
  $('#mform').classList.add('wide');
  const C = $('#lyC'), r1 = v => Math.round(v * 2) / 2;
  const sizeC = () => { const maxW = C.parentElement.clientWidth - 300, maxH = 420, k = Math.min(maxW / l.width, maxH / l.height); C.style.width = Math.max(200, l.width * k) + 'px'; C.style.height = Math.max(120, l.height * k) + 'px'; C.style.background = $('#lyB').value; };
  const drawC = () => { sizeC();
    C.innerHTML = l.zones.map((z, n) => `<div class="dgz k-${esc(z.kind)}${n === sel ? ' sel' : ''}" data-n="${n}" data-dt="zone" data-kind="${esc(z.kind)}" style="left:${z.x}%;top:${z.y}%;width:${z.w}%;height:${z.h}%;z-index:${n + 1};background:${z.kind === 'playlist' ? '' : esc(z.bg)};color:${esc(z.fg)}"><span>${esc(z.name)}<small>${KIND[z.kind]}${z.kind === 'playlist' ? ': ' + esc((DG.playlists.find(p => p.id === z.playlist) || {}).name || 'nothing yet') : ''} · ${Math.round(z.w / 100 * l.width)}×${Math.round(z.h / 100 * l.height)}</small></span><i class="dgzr"></i></div>`).join('');
    $$('.dgz', C).forEach(el => el.onpointerdown = e => {
      const n = +el.dataset.n; sideSync(); sel = n; const z = l.zones[n], rect = C.getBoundingClientRect(), resize = e.target.classList.contains('dgzr');
      const x0 = e.clientX, y0 = e.clientY, s = { ...z }; e.preventDefault(); el.setPointerCapture(e.pointerId);
      $$('.dgz', C).forEach(x => x.classList.toggle('sel', x === el)); drawSide();
      el.onpointermove = ev => { const dx = (ev.clientX - x0) / rect.width * 100, dy = (ev.clientY - y0) / rect.height * 100;
        if (resize) { z.w = Math.max(3, Math.min(100 - z.x, r1(s.w + dx))); z.h = Math.max(3, Math.min(100 - z.y, r1(s.h + dy))); }
        else { z.x = Math.max(0, Math.min(100 - z.w, r1(s.x + dx))); z.y = Math.max(0, Math.min(100 - z.h, r1(s.y + dy))); }
        Object.assign(el.style, { left: z.x + '%', top: z.y + '%', width: z.w + '%', height: z.h + '%' }); };
      el.onpointerup = () => { el.onpointermove = el.onpointerup = null; drawC(); drawSide(); };
    });
  };
  dgLyCur = (n, id) => { sideSync(); const z = l.zones[n]; if (!z) return; z.playlist = id.slice(9); sel = n; drawC(); drawSide(); toast(`${z.name || 'Part ' + (n + 1)} plays ${(DG.playlists.find(x => x.id === z.playlist) || {}).name}`); };
  const sideSync = () => { const z = l.zones[sel]; if (!z) return; $$('#lyZ [data-zf]').forEach(f => { const k = f.dataset.zf; z[k] = ['x', 'y', 'w', 'h'].includes(k) ? Math.max(0, Math.min(100, +f.value || 0)) : f.value; }); z.w = Math.max(1, Math.min(100 - z.x, z.w)); z.h = Math.max(1, Math.min(100 - z.y, z.h)); };
  const drawSide = () => { const z = l.zones[sel];
    $('#lyZ').innerHTML = `<div class="row" style="gap:4px;flex-wrap:wrap;margin:8px 0">${l.zones.map((x, n) => `<button type="button" class="chip${n === sel ? ' on' : ''}" data-lysel="${n}">${esc(x.name || 'Part ' + (n + 1))}</button>`).join('')}</div>` + (!z ? '<p class="muted small">Add a part.</p>' : `
      <label class="f"><span>Name</span><input type="text" data-zf="name" maxlength="40" value="${esc(z.name)}"></label>
      ${z.kind === 'playlist' ? `<label class="f"><span>Plays</span><select data-zf="playlist"><option value="">Nothing</option>${DG.playlists.map(p => `<option value="${esc(p.id)}"${z.playlist === p.id ? ' selected' : ''}>${esc(p.name)}</option>`).join('')}</select></label>`
        : z.kind === 'clock' ? '<p class="muted small" style="margin:0">Time and date</p>' : `<label class="f"><span>${z.kind === 'ticker' ? 'Scrolling text (one line per message)' : 'Text'}</span><textarea data-zf="text" rows="2" maxlength="1000">${esc(z.text)}</textarea></label>`}
      ${z.kind === 'playlist' ? '' : `<div class="row small" style="gap:8px;align-items:center">Colours <input type="color" data-zf="bg" value="${esc(z.bg)}"><input type="color" data-zf="fg" value="${esc(z.fg)}"></div>`}
      <div class="dgxywh">${[['x', 'Left'], ['y', 'Top'], ['w', 'Width'], ['h', 'Height']].map(([k, t]) => `<label>${t} %<input type="number" step="0.5" min="0" max="100" data-zf="${k}" value="${z[k]}"></label>`).join('')}</div>
      <div class="row" style="gap:6px;flex-wrap:wrap"><button type="button" class="btn sm" data-lya="front">To front</button><button type="button" class="btn sm" data-lya="full">Fill the screen</button><button type="button" class="btn sm" data-lya="dup">Duplicate</button><button type="button" class="btn sm dan" data-lya="rm">Delete part</button></div>`);
    $$('#lyZ [data-zf]').forEach(f => f.onchange = f.oninput = () => { sideSync(); drawC(); });
    $$('#lyZ [data-lysel]').forEach(b => b.onclick = () => { sideSync(); sel = +b.dataset.lysel; drawC(); drawSide(); });
    $$('#lyZ [data-lya]').forEach(b => b.onclick = () => { sideSync(); const a = b.dataset.lya, zz = l.zones[sel];
      if (a === 'rm') { l.zones.splice(sel, 1); sel = Math.max(0, sel - 1); }
      else if (a === 'front') { l.zones.push(l.zones.splice(sel, 1)[0]); sel = l.zones.length - 1; }
      else if (a === 'full') Object.assign(zz, { x: 0, y: 0, w: 100, h: 100 });
      else if (a === 'dup') { if (l.zones.length >= 16) return toast('16 parts at most', 'err'); l.zones.push({ ...zz, id: '', name: zz.name + ' 2', x: Math.min(100 - zz.w, zz.x + 5), y: Math.min(100 - zz.h, zz.y + 5) }); sel = l.zones.length - 1; }
      drawC(); drawSide(); });
  };
  $$('[data-lyadd]').forEach(b => b.onclick = () => { sideSync(); if (l.zones.length >= 16) return toast('16 parts at most', 'err'); const k = b.dataset.lyadd;
    const d = { playlist: [25, 25, 50, 50], ticker: [0, 90, 100, 10], clock: [80, 0, 20, 12], text: [0, 0, 100, 12] }[k];
    l.zones.push({ id: '', name: { playlist: 'Part ' + (l.zones.length + 1), ticker: 'Ticker', clock: 'Clock', text: 'Heading' }[k], kind: k, x: d[0], y: d[1], w: d[2], h: d[3], playlist: '', text: k === 'ticker' ? 'Welcome' : k === 'text' ? 'Heading' : '', bg: k === 'ticker' ? '#0f2a5c' : k === 'text' ? '#111111' : '#000000', fg: '#ffffff' });
    sel = l.zones.length - 1; drawC(); drawSide(); });
  $('#lyS').onchange = () => { const v = $('#lyS').value; $('#lyWH').style.display = v === 'custom' ? '' : 'none'; if (v !== 'custom') { [l.width, l.height] = v.split('x').map(Number); $('#lyW').value = l.width; $('#lyH').value = l.height; } drawC(); };
  $('#lyW').oninput = $('#lyH').oninput = () => { l.width = Math.max(320, +$('#lyW').value || 1920); l.height = Math.max(180, +$('#lyH').value || 1080); drawC(); };
  $('#lyB').oninput = () => C.style.background = $('#lyB').value;
  drawC(); drawSide();
}

// Schedule
function dgEvWhen(e) {
  const d = !e.days.length || e.days.length === 7 ? 'Every day' : e.days.map(x => DG_DAYS[x]).join(', ');
  const t = e.from && e.to && e.from !== e.to ? `${e.from}–${e.to}` : 'all day';
  const dt = e.startDate || e.endDate ? ` · ${e.startDate || '…'} to ${e.endDate || '…'}` : '';
  return `${d}, ${t}${dt}`;
}
const dgEvWhere = e => !e.players.length && !e.groups.length ? 'Every screen' : [...e.groups.map(g => 'group ' + g), ...e.players.map(id => (DG.players.find(p => p.id === id) || {}).name || '(removed)')].join(', ');
// 13 Dec 2026 (Sign Pro phase 2c): the schedule as a calendar. Week: drag on empty space to schedule, drag an entry to
// move it (also to another day), drag its bottom edge to change when it ends, click it to edit. Month: every day's
// entries. Shown for every screen, or for one screen or group, where what really plays (the winner) is marked and
// entries hidden behind a higher priority are faded. Entries repeat, so moving one moves it on every day it repeats.
const DGC = { view: 'week', for: '', anchor: null, drag: null };
const DG_PARTS = [['Breakfast', '07:00', '11:00'], ['Lunch', '12:00', '15:00'], ['Evening', '17:00', '20:00'], ['Dinner', '19:00', '23:00'], ['Night', '23:00', '06:00'], ['All day', '', '']];
const dgHm = s => { const m = /^(\d\d):(\d\d)$/.exec(s || ''); return m ? +m[1] * 60 + +m[2] : null; };
const dgFmtHm = m => String(Math.floor(m / 60) % 24).padStart(2, '0') + ':' + String(m % 60).padStart(2, '0');
const dgYmd = d => `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
function dgCalTarget() {
  const f = DGC.for; if (!f) return null;
  return f.startsWith('p:') ? DG.players.find(p => p.id === f.slice(2)) || null : { id: '', groups: [f.slice(2)] };
}
const dgHits = (e, P) => !P || (!e.players.length && !e.groups.length) || e.players.includes(P.id) || e.groups.some(g => (P.groups || []).includes(g));
// Pieces of one entry on one date: [{from, to}] in minutes (an evening entry crossing midnight gives a piece the next morning).
function dgPieces(e, date) {
  const ymd = dgYmd(date), day = date.getDay(), f = dgHm(e.from), t = dgHm(e.to), allDay = f == null || t == null || f === t;
  if (e.until) { const s = new Date(e.created || Date.now()), u = new Date(e.until), d0 = new Date(date); d0.setHours(0, 0, 0, 0); const d1 = new Date(d0.getTime() + 864e5);
    if (u <= d0 || s >= d1) return []; return [{ from: Math.max(0, Math.round((s - d0) / 6e4)), to: Math.min(1440, Math.round((u - d0) / 6e4)), now: true }]; }
  const inRange = d => (!e.startDate || d >= e.startDate) && (!e.endDate || d <= e.endDate);
  const dayOk = (d, wd) => inRange(d) && (!e.days.length || e.days.includes(wd));
  if (allDay) return dayOk(ymd, day) ? [{ from: 0, to: 1440, all: true }] : [];
  const out = [];
  if (f < t) { if (dayOk(ymd, day)) out.push({ from: f, to: t }); }
  else { if (dayOk(ymd, day)) out.push({ from: f, to: 1440 }); const y = new Date(date.getTime() - 864e5); if (dayOk(dgYmd(y), y.getDay())) out.push({ from: 0, to: t, tail: true }); }
  return out;
}
// Who wins at a minute of a date for the chosen screen: Play now first, then the highest priority, then the newest.
function dgWinner(list, date, min) {
  return list.filter(x => x.e.on && x.p.some(p => min >= p.from && min < p.to))
    .sort((a, b) => (b.e.until ? 1 : 0) - (a.e.until ? 1 : 0) || b.e.priority - a.e.priority || String(b.e.created || '').localeCompare(String(a.e.created || '')))[0];
}
function dgCalColor(e) { const pal = ['#3b6fd8', '#2f9e6f', '#c9761a', '#8a4fc9', '#c0405a', '#2a8fb0', '#6b7a1a', '#b0447e']; if (e.until) return '#d03a2f'; let h = 0; for (const c of e.id) h = (h * 31 + c.charCodeAt(0)) >>> 0; return pal[h % pal.length]; }
// 19 Dec 2026: drop content on the calendar: the entry box opens filled in with that day (and hour, in the week).
const dgDropMin = (t, y) => { const r = t.getBoundingClientRect(); return Math.max(0, Math.min(1380, Math.floor((y - r.top) / r.height * 96) * 15)); };
const dgDayTxt = ymd => new Date(ymd + 'T12:00').toLocaleDateString(undefined, { weekday: 'short', day: 'numeric', month: 'short' });
HSDrag.rule('calday', 'content', (s, t, at) => { const m = dgDropMin(t, at.y), T = dgCalTarget(), d = t.dataset.date;
  dgEvEditor(null, { content: s.id, days: [+t.dataset.wd], from: dgFmtHm(m), to: dgFmtHm(Math.min(1439, m + 60) % 1440), startDate: d, endDate: d, players: T && T.id ? [T.id] : [], groups: T && !T.id ? T.groups : [] }); },
  { label: (s, t) => `🗓 ${dgDayTxt(t.dataset.date)}, ${dgFmtHm(dgDropMin(t, s.y))}` });
HSDrag.rule('calmonth', 'content', (s, t) => { const T = dgCalTarget(), d = t.dataset.day; dgEvEditor(null, { content: s.id, startDate: d, endDate: d, players: T && T.id ? [T.id] : [], groups: T && !T.id ? T.groups : [] }); },
  { label: (s, t) => `🗓 ${dgDayTxt(t.dataset.day)}, all day` });
function dgSchedule() {
  if (!DGC.anchor) DGC.anchor = new Date();
  const opts = [['', 'Every screen'], ...DG.groups.map(g => ['g:' + g, 'Group ' + g]), ...DG.players.map(p => ['p:' + p.id, p.name])];
  if (!opts.some(o => o[0] === DGC.for)) DGC.for = '';
  const P = dgCalTarget(), evs = DG.events.filter(e => dgHits(e, P));
  const head = `<div class="panel card dgcalbar"><div class="row" style="gap:6px;align-items:center;flex-wrap:wrap">
      <button class="chip${DGC.view === 'week' ? ' on' : ''}" data-dgc="week">Week</button><button class="chip${DGC.view === 'month' ? ' on' : ''}" data-dgc="month">Month</button><button class="chip${DGC.view === 'list' ? ' on' : ''}" data-dgc="list">List</button>
      ${DGC.view !== 'list' ? `<span class="sp1"></span><button class="btn sm" data-dgc="prev" aria-label="Earlier">‹</button><button class="btn sm" data-dgc="today">Today</button><button class="btn sm" data-dgc="next" aria-label="Later">›</button><b class="dgcalt">${esc(dgCalTitle())}</b>` : ''}</div>
    <label class="row small" style="gap:6px;align-items:center">Show for <select data-dgcfor>${opts.map(o => `<option value="${esc(o[0])}"${o[0] === DGC.for ? ' selected' : ''}>${esc(o[1])}</option>`).join('')}</select></label></div>`;
  if (!DG.events.length && DGC.view === 'list') DGC.view = 'week';
  const body = DGC.view === 'month' ? dgMonth(evs, P) : DGC.view === 'list' ? dgSchedList() : dgWeekCal(evs, P);
  return head + (can(2) && DGC.view !== 'list' ? dgTray(['layout', 'playlist', 'kiosk'], DGC.view === 'month' ? 'Drag onto a day to schedule it for that day' : 'Drag onto a day and time to schedule it there (one hour; change it in the box)') : '') + body + dgConflicts(evs, P) + `<p class="muted small" style="margin:4px 2px">${can(2) ? 'Drag on an empty part of a day to schedule something there; drag an entry to move it, its bottom edge to change when it ends; click it to change the rest. Entries repeat, so moving one moves it on every day it repeats. ' : ''}When entries overlap, the higher priority plays (then the newest). Outside every entry a screen plays its own default or the default for all screens${DG.def ? ': ' + esc(dgContent(DG.def)) : ' (none set)'}.</p>`;
}
function dgCalTitle() {
  const a = DGC.anchor;
  if (DGC.view === 'month') return a.toLocaleDateString([], { month: 'long', year: 'numeric' });
  const s = dgWeekStart(a), e = new Date(s.getTime() + 6 * 864e5);
  return `${s.toLocaleDateString([], { day: 'numeric', month: 'short' })} – ${e.toLocaleDateString([], { day: 'numeric', month: 'short', year: 'numeric' })}`;
}
// Weeks start on Monday.
function dgWeekStart(d) { const s = new Date(d); s.setHours(0, 0, 0, 0); s.setDate(s.getDate() - ((s.getDay() + 6) % 7)); return s; }
function dgWeekCal(evs, P) {
  const s = dgWeekStart(DGC.anchor), days = Array.from({ length: 7 }, (_, i) => new Date(s.getTime() + i * 864e5 + 3600e3 * 12)).map(d => { d.setHours(0, 0, 0, 0); return d; });
  const today = dgYmd(new Date()), now = new Date(), nowMin = now.getHours() * 60 + now.getMinutes();
  const col = day => {
    const list = evs.map(e => ({ e, p: dgPieces(e, day) })).filter(x => x.p.length);
    const allDay = list.filter(x => x.p.some(p => p.all)), timed = list.filter(x => x.p.some(p => !p.all));
    // Side by side when they overlap: each piece gets a lane.
    const pcs = timed.flatMap(x => x.p.filter(p => !p.all).map(p => ({ x, p }))).sort((a, b) => a.p.from - b.p.from || b.p.to - a.p.to), lanes = [];
    pcs.forEach(o => { let l = lanes.findIndex(end => end <= o.p.from); if (l < 0) { l = lanes.length; lanes.push(0); } lanes[l] = o.p.to; o.lane = l; });
    pcs.forEach(o => { o.n = Math.max(1, ...pcs.filter(q => q.p.from < o.p.to && q.p.to > o.p.from).map(q => q.lane + 1)); });
    const win = o => { if (!P) return true; const w = dgWinner(list, day, Math.max(o.p.from, Math.min(o.p.to - 1, Math.floor((o.p.from + o.p.to) / 2)))); return w && w.e.id === o.x.e.id; };
    return { allDay, pcs, win, list };
  };
  const cols = days.map(col);
  const hours = Array.from({ length: 24 }, (_, h) => `<div class="dgch"><span>${String(h).padStart(2, '0')}:00</span></div>`).join('');
  return `<div class="panel card dgcal">
    <div class="dgcgrid dgchead"><div></div>${days.map(d => `<div class="dgcdh${dgYmd(d) === today ? ' today' : ''}"><b>${DG_DAYS[d.getDay()]}</b> ${d.getDate()}</div>`).join('')}</div>
    <div class="dgcgrid dgcall"><div class="muted small">All day</div>${cols.map((c, i) => `<div class="dgcad">${c.allDay.map(x => `<button type="button" class="dgcev all${x.e.on ? '' : ' off'}${P && dgWinner(c.list, days[i], 720)?.e.id !== x.e.id ? ' under' : ''}" style="--c:${dgCalColor(x.e)}" data-ev="${esc(x.e.id)}" title="${esc(x.e.name + ' · all day · priority ' + x.e.priority)}">${esc(x.e.name)}</button>`).join('')}</div>`).join('')}</div>
    <div class="dgcscroll" id="dgCalScroll"><div class="dgcgrid dgcbody"><div class="dgchours">${hours}</div>
      ${cols.map((c, i) => `<div class="dgcday${dgYmd(days[i]) === today ? ' today' : ''}" data-date="${dgYmd(days[i])}" data-wd="${days[i].getDay()}" data-dt="calday">
        ${dgYmd(days[i]) === today ? `<div class="dgcnow" style="top:${nowMin / 14.4}%"></div>` : ''}
        ${c.pcs.map(o => { const e = o.x.e, short = o.p.to - o.p.from < 50;
          return `<div class="dgcev${e.on ? '' : ' off'}${c.win(o) ? '' : ' under'}${o.p.now ? ' now' : ''}${short ? ' short' : ''}" style="--c:${dgCalColor(e)};top:${o.p.from / 14.4}%;height:${(o.p.to - o.p.from) / 14.4}%;left:calc(${o.lane / o.n * 100}% + 2px);width:calc(${100 / o.n}% - 4px)" data-ev="${esc(e.id)}" data-from="${o.p.from}" data-to="${o.p.to}"${o.p.tail ? ' data-tail="1"' : ''}
            title="${esc(`${e.name} · ${e.until ? 'Play now' : dgFmtHm(o.p.from) + '–' + dgFmtHm(o.p.to % 1440)} · priority ${e.priority}${e.on ? '' : ' · off'}${c.win(o) ? '' : ' · hidden here by a higher priority'}`)}">
            <b>${esc(e.name)}</b>${short ? '' : `<span>${e.until ? 'Play now' : dgFmtHm(o.p.from) + '–' + dgFmtHm(o.p.to % 1440)}</span><span class="muted">${esc(dgContent(e.content))}</span>`}${can(2) && !e.until && !o.p.tail ? '<i class="dgcrs"></i>' : ''}</div>`; }).join('')}</div>`).join('')}</div></div></div>`;
}
function dgMonth(evs, P) {
  const a = DGC.anchor, first = new Date(a.getFullYear(), a.getMonth(), 1), start = dgWeekStart(first), today = dgYmd(new Date());
  const cells = Array.from({ length: 42 }, (_, i) => { const d = new Date(start); d.setDate(start.getDate() + i); return d; });
  return `<div class="panel card"><div class="dgmon">${['Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat', 'Sun'].map(d => `<div class="dgmh">${d}</div>`).join('')}
    ${cells.map(d => { const list = evs.map(e => ({ e, p: dgPieces(e, d).filter(p => !p.tail) })).filter(x => x.p.length).sort((x, y) => x.p[0].from - y.p[0].from);
      return `<div class="dgmd${d.getMonth() !== a.getMonth() ? ' out' : ''}${dgYmd(d) === today ? ' today' : ''}" data-day="${dgYmd(d)}" data-dt="calmonth"><span class="dgmn">${d.getDate()}</span>
        ${list.slice(0, 4).map(x => `<button type="button" class="dgmev${x.e.on ? '' : ' off'}" style="--c:${dgCalColor(x.e)}" data-ev="${esc(x.e.id)}" title="${esc(x.e.name)}">${x.p[0].all ? '' : `<b>${dgFmtHm(x.p[0].from)}</b> `}${esc(x.e.name)}</button>`).join('')}${list.length > 4 ? `<span class="muted small">+${list.length - 4} more</span>` : ''}</div>`; }).join('')}</div></div>`;
}
// Entries of the same priority overlapping on the same screen: say which one plays.
function dgConflicts(evs, P) {
  const on = evs.filter(e => e.on && !e.until), out = [];
  for (let i = 0; i < on.length; i++) for (let j = i + 1; j < on.length; j++) {
    const a = on[i], b = on[j]; if (a.priority !== b.priority) continue;
    const share = (!a.players.length && !a.groups.length) || (!b.players.length && !b.groups.length) || a.players.some(x => b.players.includes(x)) || a.groups.some(x => b.groups.includes(x))
      || DG.players.some(p => dgHits(a, p) && dgHits(b, p)); if (!share) continue;
    const s = dgWeekStart(new Date()); let hit = null;
    for (let d = 0; d < 7 && !hit; d++) { const day = new Date(s.getTime() + d * 864e5); const pa = dgPieces(a, day), pb = dgPieces(b, day);
      const o = pa.flatMap(x => pb.filter(y => x.from < y.to && y.from < x.to).map(y => [Math.max(x.from, y.from), Math.min(x.to, y.to)]))[0]; if (o) hit = [day, o]; }
    if (hit) { const newer = String(a.created || '') > String(b.created || '') ? a : b; out.push(`<li><b>${esc(a.name)}</b> and <b>${esc(b.name)}</b> both have priority ${a.priority} on ${DG_DAYS[hit[0].getDay()]} ${dgFmtHm(hit[1][0])}–${dgFmtHm(hit[1][1] % 1440)}: <b>${esc(newer.name)}</b> plays (the newer one). Change a priority to decide.</li>`); }
  }
  return out.length ? `<div class="panel card dgconf"><b>⚠ Overlaps with the same priority</b><ul>${out.slice(0, 8).join('')}</ul></div>` : '';
}
function dgSchedList() {
  return DG.events.length ? `<div class="panel card"><table class="stack"><thead><tr><th>Plays</th><th>When</th><th>Where</th><th>Priority</th><th></th></tr></thead><tbody>${DG.events.map(e => `<tr${e.on ? '' : ' class="muted"'}><td data-l="Plays"><b>${esc(e.name)}</b><div class="muted small">${esc(dgContent(e.content))}</div></td>
      <td data-l="When">${esc(dgAt(e))}</td><td data-l="Where">${e.players.length || e.groups.length ? esc([...e.groups.map(g => 'Group ' + g), ...e.players.map(id => (DG.players.find(p => p.id === id) || {}).name || id)].join(', ')) : 'Every screen'}</td><td data-l="Priority">${e.until ? 'Play now' : e.priority}</td>
      <td class="acts"><button class="btn sm" data-dg="prev" data-id="${esc(e.content)}">Preview</button>${can(2) ? `<button class="btn sm" data-dg="editev" data-id="${esc(e.id)}">Edit</button><button class="btn sm dan" data-dg="delev" data-id="${esc(e.id)}">Delete</button>` : ''}</td></tr>`).join('')}</tbody></table></div>` : '';
}
function dgWhen(e) {
  if (e.until) return 'Play now, until ' + fmtTime(e.until);
  const days = !e.days.length || e.days.length === 7 ? 'Every day' : e.days.length === 5 && [1, 2, 3, 4, 5].every(d => e.days.includes(d)) ? 'Weekdays' : e.days.length === 2 && e.days.includes(0) && e.days.includes(6) ? 'Weekends' : e.days.map(d => DG_DAYS[d]).join(' ');
  return `${days}, ${e.from && e.to && e.from !== e.to ? e.from + '–' + e.to : 'all day'}${e.startDate || e.endDate ? `, ${e.startDate || '…'} to ${e.endDate || '…'}` : ''}`;
}
function dgCalWire(b) {
  const sc = $('#dgCalScroll', b); if (sc && !sc.dataset.wired) { sc.dataset.wired = 1; sc.scrollTop = DGC.scroll ?? sc.scrollHeight * 7 / 24; sc.onscroll = () => DGC.scroll = sc.scrollTop; }
  $$('[data-dgc]', b).forEach(x => x.onclick = () => { const a = x.dataset.dgc, d = DGC.anchor;
    if (['week', 'month', 'list'].includes(a)) DGC.view = a;
    else if (a === 'today') DGC.anchor = new Date();
    else { const k = a === 'next' ? 1 : -1; DGC.anchor = DGC.view === 'month' ? new Date(d.getFullYear(), d.getMonth() + k, 1) : new Date(d.getTime() + k * 7 * 864e5); }
    dgDraw(); });
  const fs = $('[data-dgcfor]', b); if (fs) fs.onchange = () => { DGC.for = fs.value; dgDraw(); };
  $$('.dgmd', b).forEach(c => c.onclick = e => { if (e.target.closest('[data-ev]')) return; DGC.anchor = new Date(c.dataset.day + 'T12:00'); DGC.view = 'week'; dgDraw(); });
  $$('[data-ev]', b).forEach(x => { if (!x.classList.contains('dgcev') || x.classList.contains('all')) x.onclick = () => { const e = DG.events.find(y => y.id === x.dataset.ev); if (e && can(2)) dgEvEditor(e); }; });
  if (!can(2)) return;
  const snap = m => Math.round(m / 15) * 15;
  $$('.dgcday', b).forEach(col => col.onpointerdown = ev => {
    if (ev.button !== 0) return; const r = col.getBoundingClientRect(), minAt = y => Math.max(0, Math.min(1440, (y - r.top) / r.height * 1440));
    const box = ev.target.closest('.dgcev'), resize = ev.target.classList.contains('dgcrs');
    const e = box && DG.events.find(y => y.id === box.dataset.ev);
    if (box && (!e || e.until || box.dataset.tail)) return box && e && (box.onclick = () => dgEvEditor(e));
    ev.preventDefault(); col.setPointerCapture(ev.pointerId); DGC.drag = true;
    const y0 = ev.clientY, x0 = ev.clientX, m0 = snap(minAt(ev.clientY)); let moved = false, ghost = null, target = col;
    const cols = $$('.dgcday', b);
    col.onpointermove = m => { if (!moved && Math.abs(m.clientY - y0) + Math.abs(m.clientX - x0) < 4) return; moved = true;
      if (!box) { const a = Math.min(m0, snap(minAt(m.clientY))), z = Math.max(m0 + 15, snap(minAt(m.clientY)));
        if (!ghost) { ghost = document.createElement('div'); ghost.className = 'dgcghost'; col.appendChild(ghost); }
        Object.assign(ghost.style, { top: a / 14.4 + '%', height: (Math.max(15, z - a)) / 14.4 + '%' }); ghost.textContent = dgFmtHm(a) + '–' + dgFmtHm(z % 1440); ghost.dataset.a = a; ghost.dataset.z = z; return; }
      const f = +box.dataset.from, t = +box.dataset.to, d = snap((m.clientY - y0) / r.height * 1440);
      if (resize) { const nt = Math.max(f + 15, Math.min(1440, t + d)); box.style.height = (nt - f) / 14.4 + '%'; box.dataset.nf = f; box.dataset.nt = nt; }
      else { const len = t - f, nf = Math.max(0, Math.min(1440 - len, f + d)); box.style.top = nf / 14.4 + '%'; box.dataset.nf = nf; box.dataset.nt = nf + len;
        target = cols.find(c => { const q = c.getBoundingClientRect(); return m.clientX >= q.left && m.clientX < q.right; }) || col;
        box.style.transform = `translateX(${target.getBoundingClientRect().left - r.left}px)`; }
      box.classList.add('dragging'); const lab = box.querySelector('span'); if (lab) lab.textContent = dgFmtHm(+box.dataset.nf) + '–' + dgFmtHm(+box.dataset.nt % 1440); };
    col.onpointerup = async m => { col.onpointermove = col.onpointerup = null; DGC.drag = false;
      if (!box) { if (!moved) return; const a = +ghost.dataset.a, z = +ghost.dataset.z; ghost.remove();
        const t = dgCalTarget(); return dgEvEditor(null, { days: [+col.dataset.wd], from: dgFmtHm(a), to: dgFmtHm(z % 1440), players: t && t.id ? [t.id] : [], groups: t && !t.id ? t.groups : [] }); }
      if (!moved) return dgEvEditor(e);
      const nf = +box.dataset.nf, nt = +box.dataset.nt, wd0 = +col.dataset.wd, wd1 = +target.dataset.wd, n = JSON.parse(JSON.stringify(e));
      if (dgHm(e.from) == null) { dgDraw(); return toast('All-day entries are changed with Edit', 'err'); }
      n.from = dgFmtHm(nf); n.to = dgFmtHm(nt % 1440);
      if (wd1 !== wd0 && n.days.length) n.days = [...new Set(n.days.map(d => d === wd0 ? wd1 : d))].sort();
      try { await api('PUT', '/api/ds/schedule', n); toast(`${e.name}: ${n.from}–${n.to}${wd1 !== wd0 && e.days.length ? ', ' + DG_DAYS[wd1] : ''}`); } catch (er) { fail(er); } dgLoad(); };
  });
}
function dgEvEditor(e, pre) {
  e = e ? JSON.parse(JSON.stringify(e)) : Object.assign({ id: '', name: '', content: '', players: [], groups: [], days: [], from: '', to: '', startDate: '', endDate: '', priority: 1, on: true }, pre || {});
  modal(e.id ? 'Edit schedule entry' : 'Schedule content', `<label class="f"><span>Play</span><select id="evC">${dgContentOpts(e.content, 'Choose a layout or playlist')}</select></label>
    <label class="f"><span>Name (optional)</span><input type="text" id="evN" maxlength="80" value="${esc(e.name)}" placeholder="Lunch menu"></label>
    <div class="f"><span>On</span><div class="row" style="flex-wrap:wrap;gap:6px"><label class="ck"><input type="radio" name="evW" value="all"${!e.players.length && !e.groups.length ? ' checked' : ''}> Every screen</label><label class="ck"><input type="radio" name="evW" value="some"${e.players.length || e.groups.length ? ' checked' : ''}> Chosen screens and groups</label></div>
      <div id="evSome" class="dgpicklist">${DG.groups.map(g => `<label class="ck small"><input type="checkbox" class="evG" value="${esc(g)}"${e.groups.includes(g) ? ' checked' : ''}> Group ${esc(g)}</label>`).join('')}${DG.players.map(p => `<label class="ck small"><input type="checkbox" class="evP" value="${esc(p.id)}"${e.players.includes(p.id) ? ' checked' : ''}> ${esc(p.name)}</label>`).join('')}</div></div>
    <div class="f"><span>Days (none ticked = every day)</span><div class="row" style="gap:4px;flex-wrap:wrap">${DG_DAYS.map((d, i) => `<label class="ck small"><input type="checkbox" class="evD" value="${i}"${e.days.includes(i) ? ' checked' : ''}> ${d}</label>`).join('')}</div></div>
    <div class="row small" style="gap:4px;flex-wrap:wrap;align-items:center"><span class="muted">Quick:</span>${DG_PARTS.map(([n, f, t]) => `<button type="button" class="chip" data-part="${f}|${t}">${n}${f ? ` ${f}–${t}` : ''}</button>`).join('')}<button type="button" class="chip" data-wdays="1,2,3,4,5">Weekdays</button><button type="button" class="chip" data-wdays="0,6">Weekend</button><button type="button" class="chip" data-wdays="">Every day</button></div>
    <div class="g2"><label class="f"><span title="Each screen plays it at this time in its own time zone">From (empty = all day; each screen's own time)</span><input type="time" id="evF" value="${esc(e.from)}"></label><label class="f"><span>To</span><input type="time" id="evT" value="${esc(e.to)}"></label>
      <label class="f"><span>First day (optional)</span><input type="date" id="evS" value="${esc(e.startDate)}"></label><label class="f"><span>Last day (optional)</span><input type="date" id="evE" value="${esc(e.endDate)}"></label>
      <label class="f"><span>Priority (higher wins)</span><select id="evPr">${[1, 2, 3, 4, 5, 6, 7, 8, 9, 10].map(n => `<option${e.priority === n ? ' selected' : ''}>${n}</option>`).join('')}</select></label><label class="ck" style="align-self:end"><input type="checkbox" id="evOn"${e.on ? ' checked' : ''}> On</label></div>`,
    async () => {
      const some = $$('[name=evW]').find(r => r.checked).value === 'some';
      const body = { ...e, content: $('#evC').value, name: $('#evN').value, players: some ? $$('.evP').filter(x => x.checked).map(x => x.value) : [], groups: some ? $$('.evG').filter(x => x.checked).map(x => x.value) : [],
        days: $$('.evD').filter(x => x.checked).map(x => +x.value), from: $('#evF').value, to: $('#evT').value, startDate: $('#evS').value, endDate: $('#evE').value, priority: +$('#evPr').value, on: $('#evOn').checked };
      if (!body.content) throw new Error('Choose what to play.');
      if (some && !body.players.length && !body.groups.length) throw new Error('Tick at least one screen or group.');
      if (!!body.from !== !!body.to) throw new Error('Set both times, or neither for all day.');
      if (body.on && !(await liveAsk(`${e.id ? 'Save the changes to' : 'Add'} “${body.name || $('#evC').selectedOptions[0]?.textContent || 'this entry'}” for ${some ? dgReach(true, body.groups, body.players) : 'every screen'}?`, 'Screens it reaches change at its times; if it is on now, within 30 seconds.', 'Save'))) return false;
      await api('PUT', '/api/ds/schedule', body); toast('Scheduled'); dgLoad();
    }, 'Save');
  const tog = () => $('#evSome').style.display = $$('[name=evW]').find(r => r.checked).value === 'some' ? '' : 'none';
  $$('[name=evW]').forEach(r => r.onchange = tog); tog();
  // 14 Dec 2026: delete from the editor too (the calendar opens it when an entry is clicked).
  if (e.id && can(2)) { const d = document.createElement('button'); d.type = 'button'; d.className = 'btn dan'; d.textContent = 'Delete'; d.style.marginRight = 'auto';
    d.onclick = async () => { if (!(await askBox('Delete this schedule entry?', '', 'Delete', 'Cancel', true))) return; try { await api('DELETE', '/api/ds/schedule/' + e.id); $('#modalRoot').innerHTML = ''; toast('Deleted'); dgLoad(); } catch (er) { fail(er); } };
    $('#mform .acts').prepend(d); }
  $$('[data-part]').forEach(b => b.onclick = () => { const [f, t] = b.dataset.part.split('|'); $('#evF').value = f; $('#evT').value = t; if (!$('#evN').value && f) $('#evN').placeholder = b.textContent.split(' ')[0]; });
  $$('[data-wdays]').forEach(b => b.onclick = () => { const ds = b.dataset.wdays ? b.dataset.wdays.split(',').map(Number) : []; $$('.evD').forEach(c => c.checked = ds.includes(+c.value)); });
}

// Reports — 13 Dec 2026 (Sign Pro 2c): advertiser reports. Filters (period, screens, content, campaign tag), plays
// per day and per hour, which item played on which screen, proof-of-play photos, CSV, a printable PDF and a weekly email.
const DGR = { days: 7, from: '', to: '', scope: '', q: '', tag: '' };
const dgLd = x => `${x.getFullYear()}-${String(x.getMonth() + 1).padStart(2, '0')}-${String(x.getDate()).padStart(2, '0')}`;
function dgRepRange() {
  if (DGR.days === 0 && DGR.from && DGR.to) return [DGR.from, DGR.to];
  const to = new Date(), from = new Date(Date.now() - (Math.max(1, DGR.days) - 1) * 864e5); return [dgLd(from), dgLd(to)];
}
function dgRepQuery() {
  const [f, t] = dgRepRange(), q = new URLSearchParams({ from: f, to: t });
  if (DGR.scope.startsWith('p:')) q.set('player', DGR.scope.slice(2)); else if (DGR.scope.startsWith('g:')) q.set('group', DGR.scope.slice(2));
  if (DGR.q) q.set('q', DGR.q); if (DGR.tag) q.set('tag', DGR.tag); return q.toString();
}
const dgRepHm = s => s >= 3600 ? Math.round(s / 360) / 10 + ' h' : Math.round(s / 60) + ' min';
function dgRepTags() {
  const all = [...(DG.media || []), ...((D && (D.allSources || D.sources)) || [])].flatMap(x => x.tags || []);
  return [...new Set(all.map(x => String(x)))].sort((a, b) => a.localeCompare(b));
}
function dgRepScopeName() { return DGR.scope.startsWith('p:') ? (DG.players.find(p => p.id === DGR.scope.slice(2)) || {}).name || 'One screen' : DGR.scope.startsWith('g:') ? 'Group ' + DGR.scope.slice(2) : 'All screens'; }
let dgRepLast = null;
async function dgReport() {
  const box = $('#dgRep'); if (!box) return;
  const qs = dgRepQuery(); let R, P = [];
  try { [R, P] = await Promise.all([api('GET', '/api/ds/reports?' + qs), api('GET', '/api/ds/pops?' + qs).catch(() => [])]); }
  catch (e) { box.innerHTML = `<div class="note warn">${esc(e.message)}</div>`; return; }
  dgRepLast = { R, P };
  const tags = dgRepTags(), total = R.items.reduce((a, x) => a + x.plays, 0), secs = R.items.reduce((a, x) => a + x.secs, 0);
  // 13 Dec 2026: the audience counter's numbers, per item (views, seconds looked) when screens count viewers.
  const AU = R.audience || { items: [], players: [], views: 0, lookSecs: 0 }, au = Object.fromEntries((AU.items || []).map(x => [x.item, x])), hasAu = AU.views > 0 || AU.lookSecs > 0;
  const onScreens = R.players.filter(x => x.plays > 0).length, up = R.players.length ? Math.round(R.players.reduce((a, x) => a + x.uptimePct, 0) / R.players.length) : 0;
  const maxD = Math.max(1, ...R.perDay.map(x => x.plays)), maxH = Math.max(1, ...(R.perHour || []));
  const pname = id => (R.players.find(p => p.id === id) || DG.players.find(p => p.id === id) || {}).name || id;
  // Items × screens: the 25 items most played, on the screens they played on (up to 12 columns; more as a list).
  const top = R.items.slice(0, 25), cols = R.players.filter(x => x.plays > 0).slice(0, 12), cell = {};
  (R.cells || []).forEach(c => cell[c.item + '|' + c.player] = c);
  const matrix = !top.length || !cols.length ? '' : `<div class="panel card"><h3>Which screen showed what</h3><p class="muted small" style="margin:0 0 8px">Plays of each item on each screen${R.players.filter(x => x.plays > 0).length > 12 ? ' (the 12 busiest screens; the CSV has all of them)' : ''}.</p>
    <div class="dgmx"><table><thead><tr><th>Content</th>${cols.map(p => `<th title="${esc(p.name)}">${esc(p.name)}</th>`).join('')}<th>Total</th></tr></thead><tbody>${top.map(x => `<tr><td title="${esc(x.name || x.item)}">${esc(x.name || x.item)}</td>${cols.map(p => { const c = cell[x.item + '|' + p.id]; return `<td class="${c ? 'n' : 'z'}" title="${c ? dgRepHm(c.secs) + ' on screen' : ''}">${c ? c.plays : '·'}</td>`; }).join('')}<td class="n"><b>${x.plays}</b></td></tr>`).join('')}</tbody></table></div></div>`;
  const [f, t] = dgRepRange();
  box.innerHTML = `<div class="panel card dgrepf">
      <div class="row" style="gap:6px;flex-wrap:wrap">${[[1, 'Today'], [7, 'Last 7 days'], [30, 'Last 30 days'], [90, 'Last 90 days'], [0, 'Choose dates']].map(([n, l]) => `<button class="chip${DGR.days === n ? ' on' : ''}" data-dg="days" data-id="${n}">${l}</button>`).join('')}
        ${DGR.days === 0 ? `<input type="date" id="rpF" value="${esc(f)}"> to <input type="date" id="rpT" value="${esc(t)}">` : ''}</div>
      <div class="row" style="gap:8px;flex-wrap:wrap;margin-top:8px">
        <select id="rpS" title="Screens"><option value="">All screens</option>${DG.groups.length ? `<optgroup label="Groups">${DG.groups.map(g => `<option value="g:${esc(g)}"${DGR.scope === 'g:' + g ? ' selected' : ''}>${esc(g)}</option>`).join('')}</optgroup>` : ''}<optgroup label="Screens">${DG.players.map(p => `<option value="p:${esc(p.id)}"${DGR.scope === 'p:' + p.id ? ' selected' : ''}>${esc(p.name)}</option>`).join('')}</optgroup></select>
        <input type="search" id="rpQ" placeholder="Content name has…" value="${esc(DGR.q)}" style="min-width:180px">
        ${tags.length ? `<select id="rpG" title="Campaign or advertiser (a media tag)"><option value="">Every campaign</option>${tags.map(x => `<option${DGR.tag === x ? ' selected' : ''}>${esc(x)}</option>`).join('')}</select>` : ''}
        <span style="flex:1"></span>
        <a class="btn sm" id="dgCsv">CSV</a><button class="btn sm" id="dgPdf">Print / save as PDF</button>${can(2) ? '<button class="btn sm" id="dgMail">✉ Weekly email</button>' : ''}</div></div>
    <div class="dgkpis"><div class="panel card"><b>${total.toLocaleString()}</b><span>plays</span></div><div class="panel card"><b>${dgRepHm(secs)}</b><span>on screen</span></div><div class="panel card"><b>${onScreens}</b><span>screen${onScreens === 1 ? '' : 's'} played it</span></div><div class="panel card"><b>${up}%</b><span>screens online</span></div><div class="panel card"><b>${P.length}</b><span>proof photo${P.length === 1 ? '' : 's'}</span></div>${hasAu ? `<div class="panel card"><b>${AU.views.toLocaleString()}</b><span>people looked (👀 ${dgRepHm(AU.lookSecs)})</span></div>` : ''}</div>
    <div class="dg2col">${R.perDay.length ? `<div class="panel card"><h3>Plays per day</h3><div class="dgbars">${R.perDay.map(x => `<div title="${x.day}: ${x.plays}"><i style="height:${Math.max(2, x.plays / maxD * 100)}%"></i><span>${x.day.slice(5)}</span></div>`).join('')}</div></div>` : ''}
      ${total ? `<div class="panel card"><h3>Plays by hour of the day</h3><div class="dgbars hours">${(R.perHour || []).map((n, h) => `<div title="${String(h).padStart(2, '0')}:00–${String(h + 1).padStart(2, '0')}:00: ${n}"><i style="height:${Math.max(n ? 2 : 0, n / maxH * 100)}%"></i><span>${h % 3 ? '' : h}</span></div>`).join('')}</div></div>` : ''}</div>
    <div class="panel card"><h3>What played</h3>${R.items.length ? `<table class="stack"><thead><tr><th>Content</th><th>Kind</th><th>Plays</th><th>Share</th><th>On screen</th>${hasAu ? '<th title="People who started looking while it showed">Views 👀</th><th title="Average time each viewer looked">Avg look</th>' : ''}</tr></thead><tbody>${R.items.map(x => { const a = au[x.item]; return `<tr><td data-l="Content">${esc(x.name || x.item)}</td><td data-l="Kind">${esc(x.kind)}</td><td data-l="Plays">${x.plays}</td><td data-l="Share">${total ? Math.round(x.plays / total * 1000) / 10 : 0}%</td><td data-l="On screen">${dgRepHm(x.secs)}</td>${hasAu ? `<td data-l="Views">${a ? a.views : 0}</td><td data-l="Avg look">${a && a.views ? Math.round(a.lookSecs / a.views) + ' s' : '–'}</td>` : ''}</tr>`; }).join('')}</tbody></table>` : `<p class="muted" style="margin:0">Nothing played${DGR.q || DGR.tag ? ' that matches' : ''} in this period.</p>`}</div>
    ${matrix}
    <div class="panel card"><h3>Proof-of-play photos</h3>${P.length ? `<div class="dgpops">${P.slice(0, 60).map(x => `<a href="${esc(x.url)}" target="_blank" rel="noopener"><img loading="lazy" src="${esc(x.url)}" alt=""><span><b>${esc(x.name)}</b>${esc(x.player)} · ${esc(new Date(x.t).toLocaleString([], { day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit' }))}</span></a>`).join('')}</div>${P.length > 60 ? `<p class="muted small">${P.length - 60} more in this period.</p>` : ''}`
      : '<p class="muted" style="margin:0">None in this period. In a playlist, tick <b>Proof photo</b> on an advertiser\'s item: each screen then keeps a photo of it on screen, once an hour, for 120 days.</p>'}</div>
    <div class="panel card"><h3>Screens</h3><table class="stack"><thead><tr><th>Screen</th><th>Plays</th><th>Online</th></tr></thead><tbody>${R.players.map(x => `<tr><td data-l="Screen">${esc(x.name)}</td><td data-l="Plays">${x.plays}</td><td data-l="Online">${x.uptimePct}% (${dgRepHm(x.onlineMin * 60)})</td></tr>`).join('')}</tbody></table></div>`;
  const iname = Object.fromEntries(R.items.map(x => [x.item, x.name || x.item]));
  const csv = [[`Proof of play ${R.from} to ${R.to}`, dgRepScopeName(), DGR.tag ? 'Campaign ' + DGR.tag : '', DGR.q ? 'Content has ' + DGR.q : ''], [],
    ['Content', 'Kind', 'Plays', 'Seconds on screen', 'Views', 'Seconds looked'], ...R.items.map(x => [x.name || x.item, x.kind, x.plays, x.secs, (au[x.item] || {}).views || 0, (au[x.item] || {}).lookSecs || 0]), [],
    ['Content', 'Screen', 'Plays', 'Seconds on screen'], ...(R.cells || []).map(c => [iname[c.item] || c.item, pname(c.player), c.plays, c.secs]), [],
    ['Hour', 'Plays'], ...(R.perHour || []).map((n, h) => [String(h).padStart(2, '0') + ':00', n]), [],
    ['Screen', 'Plays', 'Online minutes', 'Online %'], ...R.players.map(x => [x.name, x.plays, x.onlineMin, x.uptimePct])]
    .map(r => r.map(c => `"${String(c ?? '').replace(/"/g, '""')}"`).join(',')).join('\r\n');
  const a = $('#dgCsv'); a.href = URL.createObjectURL(new Blob(['﻿' + csv], { type: 'text/csv' })); a.download = `proof-of-play-${R.from}-to-${R.to}.csv`;
  const apply = () => dgReport();
  $('#rpS').onchange = e => { DGR.scope = e.target.value; apply(); };
  $('#rpQ').onchange = e => { DGR.q = e.target.value.trim(); apply(); };
  if ($('#rpG')) $('#rpG').onchange = e => { DGR.tag = e.target.value; apply(); };
  if ($('#rpF')) [$('#rpF'), $('#rpT')].forEach(x => x.onchange = () => { DGR.from = $('#rpF').value; DGR.to = $('#rpT').value; if (DGR.from && DGR.to && DGR.from <= DGR.to) apply(); });
  $('#dgPdf').onclick = () => dgRepPrint();
  if ($('#dgMail')) $('#dgMail').onclick = () => dgRepMail();
}
// A printable page with the brand's logo: the browser's print dialog saves it as a PDF.
function dgRepPrint() {
  if (!dgRepLast) return; const { R, P } = dgRepLast;
  const B = window.I18N?.brand, logo = B?.logo || '/brand/hipersign-mark-192.png', brand = B?.name || 'Hipersign Sign Pro';
  const total = R.items.reduce((a, x) => a + x.plays, 0), secs = R.items.reduce((a, x) => a + x.secs, 0), maxH = Math.max(1, ...(R.perHour || []));
  const AU = R.audience || { items: [], views: 0, lookSecs: 0 }, au = Object.fromEntries((AU.items || []).map(x => [x.item, x])), hasAu = AU.views > 0 || AU.lookSecs > 0;
  const fd = s => new Date(s + 'T00:00').toLocaleDateString([], { day: 'numeric', month: 'long', year: 'numeric' });
  const w = open('', '_blank'); if (!w) return toast('Allow pop-ups to print the report', 'err');
  w.document.write(`<!doctype html><html><head><meta charset="utf-8"><title>Proof of play ${R.from} to ${R.to}</title><style>
    body{font:13px/1.45 system-ui,sans-serif;color:#111;margin:28px}header{display:flex;align-items:center;gap:14px;border-bottom:2px solid #0f2a5c;padding-bottom:12px;margin-bottom:16px}
    header img{height:48px}h1{font-size:20px;margin:0}h2{font-size:15px;margin:22px 0 8px;color:#0f2a5c}.m{color:#555}
    .k{display:flex;gap:10px;margin:12px 0}.k div{flex:1;border:1px solid #ccd;border-radius:8px;padding:8px 12px}.k b{display:block;font-size:20px}
    table{border-collapse:collapse;width:100%}th,td{border-bottom:1px solid #dde;padding:5px 6px;text-align:left}th{background:#f1f4fa}td.n,th.n{text-align:right}
    .h{display:flex;align-items:flex-end;gap:2px;height:80px}.h div{flex:1;background:#3d6dff;min-height:1px}.hl{display:flex;gap:2px;font-size:9px;color:#666}.hl span{flex:1;text-align:center}
    .p{display:grid;grid-template-columns:repeat(4,1fr);gap:8px}.p figure{margin:0;break-inside:avoid}.p img{width:100%;border:1px solid #ccd}.p figcaption{font-size:10px;color:#444}
    @media print{button{display:none}body{margin:12mm}}</style></head><body>
    <header><img src="${esc(new URL(logo, location.href).href)}" alt=""><div><h1>Proof of play</h1><div class="m">${esc(fd(R.from))} to ${esc(fd(R.to))} · ${esc(dgRepScopeName())}${DGR.tag ? ' · Campaign ' + esc(DGR.tag) : ''}${DGR.q ? ' · Content “' + esc(DGR.q) + '”' : ''}</div></div><span style="flex:1"></span><button onclick="print()">Print / save as PDF</button></header>
    <div class="k"><div><b>${total.toLocaleString()}</b>plays</div><div><b>${dgRepHm(secs)}</b>on screen</div><div><b>${R.players.filter(x => x.plays > 0).length}</b>screens</div><div><b>${P.length}</b>proof photos</div>${hasAu ? `<div><b>${AU.views.toLocaleString()}</b>people looked</div>` : ''}</div>
    <h2>What played</h2><table><tr><th>Content</th><th>Kind</th><th class="n">Plays</th><th class="n">On screen</th>${hasAu ? '<th class="n">Views</th><th class="n">Avg look</th>' : ''}</tr>${R.items.map(x => { const a = au[x.item]; return `<tr><td>${esc(x.name || x.item)}</td><td>${esc(x.kind)}</td><td class="n">${x.plays}</td><td class="n">${dgRepHm(x.secs)}</td>${hasAu ? `<td class="n">${a ? a.views : 0}</td><td class="n">${a && a.views ? Math.round(a.lookSecs / a.views) + ' s' : '–'}</td>` : ''}</tr>`; }).join('') || '<tr><td colspan="4">Nothing played in this period.</td></tr>'}</table>
    ${total ? `<h2>Plays by hour of the day</h2><div class="h">${(R.perHour || []).map(n => `<div style="height:${n / maxH * 100}%"></div>`).join('')}</div><div class="hl">${(R.perHour || []).map((n, h) => `<span>${h % 3 ? '' : h}</span>`).join('')}</div>` : ''}
    <h2>Screens</h2><table><tr><th>Screen</th><th class="n">Plays</th><th class="n">Online</th></tr>${R.players.map(x => `<tr><td>${esc(x.name)}</td><td class="n">${x.plays}</td><td class="n">${x.uptimePct}%</td></tr>`).join('')}</table>
    ${P.length ? `<h2>Proof-of-play photos</h2><div class="p">${P.slice(0, 24).map(x => `<figure><img src="${esc(new URL(x.url, location.href).href)}"><figcaption>${esc(x.name)} · ${esc(x.player)} · ${esc(new Date(x.t).toLocaleString([], { day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit' }))}</figcaption></figure>`).join('')}</div>` : ''}
    <p class="m" style="margin-top:24px">${esc(brand)} · made ${esc(new Date().toLocaleString())}</p></body></html>`);
  w.document.close();
}
async function dgRepMail() {
  let r; try { r = await api('GET', '/api/ds/reportmail'); } catch (e) { return fail(e); }
  const m = r.m, days = ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday'], tags = dgRepTags();
  modal('Weekly proof-of-play email', `${r.mail ? '' : '<div class="note warn">Set up email first (System → Email), or the report cannot be sent.</div>'}
    <label class="ck"><input type="checkbox" id="rmOn"${m.on ? ' checked' : ''}> Email the report every week</label>
    <div class="g2"><label class="f"><span>On</span><select id="rmD">${days.map((d, i) => `<option value="${i}"${m.day === i ? ' selected' : ''}>${d} morning</option>`).join('')}</select></label>
      <label class="f"><span>To</span><input type="email" id="rmTo" multiple value="${esc(m.to)}" placeholder="client@example.com, sales@example.com"></label></div>
    <div class="g2"><label class="f"><span>Only content named</span><input type="text" id="rmQ" maxlength="80" value="${esc(m.q)}" placeholder="Everything"></label>
      <label class="f"><span>Only campaign (media tag)</span><select id="rmT"><option value="">Every campaign</option>${tags.map(x => `<option${m.tag === x ? ' selected' : ''}>${esc(x)}</option>`).join('')}</select></label></div>
    ${DG.groups.length ? `<div class="f"><span>Only screens in</span><div class="row" style="gap:8px;flex-wrap:wrap">${DG.groups.map(g => `<label class="ck small"><input type="checkbox" class="rmG" value="${esc(g)}"${m.groups.includes(g) ? ' checked' : ''}> ${esc(g)}</label>`).join('')}</div></div>` : ''}
    <p class="muted small" style="margin:4px 0 0">It covers the seven days before, with a CSV of every item and screen. One report per advertiser: use their campaign tag or a word in their content's name.${m.lastSent ? ' Last sent ' + esc(m.lastSent) + '.' : ''}</p>
    <button type="button" class="btn sm" id="rmNow" style="margin-top:8px">Save and send now</button>`,
    async () => { await api('PUT', '/api/ds/reportmail', rmBody()); toast('Saved'); });
  const rmBody = () => ({ on: $('#rmOn').checked, day: +$('#rmD').value, to: $('#rmTo').value, q: $('#rmQ').value, tag: $('#rmT').value, groups: $$('.rmG').filter(x => x.checked).map(x => x.value) });
  $('#rmNow').onclick = async () => { try { await api('PUT', '/api/ds/reportmail', rmBody()); const x = await api('POST', '/api/ds/reportmail/send'); toast(x.result, /sent/.test(x.result) ? 'info' : 'err'); } catch (e) { fail(e); } };
}

// Actions
function dgPreview(c) {
  // The player itself, at the layout's own screen size (1920×1080 for playlists), scaled into the dialog.
  const l = c.startsWith('layout:') ? DG.layouts.find(x => x.id === c.slice(7)) : null, W = l?.width || 1920, H = l?.height || 1080;
  modal('Preview: ' + dgContent(c), `<div class="dgprevw"><div class="dgprev" style="position:relative;aspect-ratio:auto;margin:0 auto"><iframe src="/signage?preview=${encodeURIComponent(c)}" title="Preview" style="position:absolute;left:0;top:0;width:${W}px;height:${H}px"></iframe></div></div><p class="muted small" style="margin:6px 0 0">This is the player itself, playing ${esc(dgContent(c))} as a ${W}×${H} screen would.</p>`, null);
  $('#mform').classList.add('wide');
  const fit = () => { const wrap = $('.dgprevw'), box = $('.dgprev'); if (!box) return; const k = Math.min(wrap.clientWidth / W, innerHeight * 0.62 / H); box.style.width = W * k + 'px'; box.style.height = H * k + 'px'; box.querySelector('iframe').style.transform = `scale(${k})`; }; requestAnimationFrame(fit);
}
async function dgQuickSend(f, pid) {
  if (!/^(image|video)\//.test(f.type) && !/\.(pdf|pptx?|ppsx|odp|docx?)$/i.test(f.name)) return toast('Drop a picture, video, PDF or PowerPoint file', 'err');
  let box = $('#uplFloat'); if (!box) { box = document.createElement('div'); box.id = 'uplFloat'; document.body.appendChild(box); }
  try {
    const fd = new FormData(); fd.append('file', f); fd.append('name', f.name);
    const s0 = await uploadWithProgress('/api/media', fd, box, 'Uploading ' + f.name);
    const pl = await api('PUT', '/api/ds/playlists', { name: f.name.replace(/\.[^.]+$/, ''), items: [{ kind: 'media', src: s0.id, secs: /^video/.test(f.type) ? 0 : 10, transition: 'fade', fit: 'auto', mute: true }] });
    await dgLoad(); dgPlayNow('playlist:' + pl.id, pid);
  } catch (e) { fail(e); }
}
function dgPlayNow(c, pid) {
  modal('Play now', `<p class="muted" style="margin:0">Plays over everything scheduled on the chosen screens, then the schedule carries on by itself.</p>
    <label class="f"><span>Play</span><select id="pnC">${dgContentOpts(c, 'Choose a layout or playlist')}</select></label>
    <label class="f"><span>For</span><select id="pnM">${[[15, '15 minutes'], [30, '30 minutes'], [60, '1 hour'], [120, '2 hours'], [240, '4 hours'], [480, '8 hours'], [1440, '24 hours'], [0, 'Until I stop it'], ['always', 'Always: make it what these screens play']].map(([m, l]) => `<option value="${m}"${m === 60 ? ' selected' : ''}>${l}</option>`).join('')}</select></label>
    <div class="f"><span>Screens</span><div class="row" style="gap:6px;flex-wrap:wrap"><label class="ck"><input type="radio" name="pnW" value="all" checked> Every screen</label><label class="ck"><input type="radio" name="pnW" value="some"> Chosen</label></div>
      <div id="pnSome" class="dgpicklist" style="display:none">${DG.groups.map(g => `<label class="ck small"><input type="checkbox" class="pnG" value="${esc(g)}"> Group ${esc(g)}</label>`).join('')}${DG.players.map(p => `<label class="ck small"><input type="checkbox" class="pnP" value="${esc(p.id)}"> ${esc(p.name)}</label>`).join('')}</div></div>`,
    async () => { const some = $$('[name=pnW]').find(r => r.checked).value === 'some';
      const body = { content: $('#pnC').value, minutes: +$('#pnM').value, groups: some ? $$('.pnG').filter(x => x.checked).map(x => x.value) : [], players: some ? $$('.pnP').filter(x => x.checked).map(x => x.value) : [] };
      if (!body.content) throw new Error('Choose what to play.'); if (some && !body.groups.length && !body.players.length) throw new Error('Tick at least one screen or group.');
      { const what = $('#pnC').selectedOptions[0]?.textContent || body.content, where = some ? dgReach(true, body.groups, body.players) : 'every screen', always = $('#pnM').value === 'always';
        if (!(await liveAsk(always ? `Show “${what}” on ${where} when nothing is scheduled?` : `Play “${what}” now on ${where}?`, always ? 'The screens change within 30 seconds.' : `${body.minutes ? 'For ' + $('#pnM').selectedOptions[0].textContent.toLowerCase() + '. ' : 'Until you stop it. '}It goes over what they show now within 5 seconds.`, always ? 'Change' : 'Play now'))) return false; }
      // 14 Dec 2026: "Always" sets what the screens play when nothing is scheduled (their default), not a Play now.
      if ($('#pnM').value === 'always') {
        if (!some) await api('PUT', '/api/ds/default', { content: body.content });
        for (const p of DG.players.filter(p => !some || body.players.includes(p.id) || p.groups.some(g => body.groups.includes(g)))) await api('PUT', '/api/ds/players/' + p.id, { default: body.content });
        toast(some ? 'Set as what these screens play' : 'Set as what every screen plays'); return dgLoad();
      }
      body.minutes = +$('#pnM').value;
      await api('POST', '/api/ds/playnow', body); toast(body.minutes ? 'Playing now' : 'Playing now, until you stop it'); dgLoad(); }, 'Play now');
  $$('[name=pnW]').forEach(r => r.onchange = () => { $('#pnSome').style.display = $$('[name=pnW]').find(x => x.checked).value === 'some' ? '' : 'none'; });
  const pids = Array.isArray(pid) ? pid : pid ? [pid] : [];   // 15 Dec 2026: several screens from the list view
  if (pids.length) { $$('[name=pnW]').find(x => x.value === 'some').checked = true; $('#pnSome').style.display = ''; $$('.pnP').forEach(x => { if (pids.includes(x.value)) x.checked = true; }); }
}
const DG_ALERTS = [['Fire alarm: please leave the building by the nearest exit.', 'emergency'], ['Evacuate now. Do not use the lifts.', 'emergency'], ['Fire drill in progress. Please follow the wardens.', 'warning'], ['Severe weather warning: stay indoors.', 'warning'], ['The building closes in 15 minutes.', 'info']];
function dgAlert() {
  modal('Alert on the screens', `<p class="muted" style="margin:0">Shown over everything on the chosen screens within 5 seconds, until you clear it.${can(2) ? ' <a href="#" id="alFeeds">Automatic alerts from official feeds (CAP)…</a>' : ''}</p>
    <div class="row" style="gap:6px;flex-wrap:wrap">${DG_ALERTS.map(([t, k], i) => `<button type="button" class="chip" data-alp="${i}">${esc(t.split(/[:.]/)[0])}</button>`).join('')}</div>
    <label class="f"><span>Message</span><textarea id="alT" rows="2" maxlength="300" placeholder="Fire drill. Please leave by the nearest exit."></textarea></label>
    <div class="g2"><label class="f"><span>Kind</span><select id="alS"><option value="emergency">Emergency (red, blinking)</option><option value="warning">Warning (amber)</option><option value="info">Notice (blue)</option></select></label>
      <label class="f"><span>Where on the screen</span><select id="alP"><option value="full">The whole screen</option><option value="band">A band at the bottom (content keeps playing)</option></select></label>
      <label class="f"><span>Take it down after, minutes (0 = when cleared)</span><input type="number" id="alM" min="0" max="10080" value="0"></label></div>
    <div class="f"><span>Screens</span><div class="row" style="gap:6px;flex-wrap:wrap"><label class="ck"><input type="radio" name="alW" value="all" checked> Every screen</label><label class="ck"><input type="radio" name="alW" value="some"> Chosen</label></div>
      <div id="alSome" class="dgpicklist" style="display:none">${DG.groups.map(g => `<label class="ck small"><input type="checkbox" class="alG" value="${esc(g)}"> Group ${esc(g)}</label>`).join('')}${DG.players.map(p => `<label class="ck small"><input type="checkbox" class="alPl" value="${esc(p.id)}"> ${esc(p.name)}</label>`).join('')}</div></div>`,
    async () => {
      const some = $$('[name=alW]').find(r => r.checked).value === 'some';
      const body = { text: $('#alT').value, style: $('#alS').value, pos: $('#alP').value, minutes: +$('#alM').value || 0, groups: some ? $$('.alG').filter(x => x.checked).map(x => x.value) : [], players: some ? $$('.alPl').filter(x => x.checked).map(x => x.value) : [] };
      if (some && !body.groups.length && !body.players.length) throw new Error('Tick at least one screen or group.');
      if (!(await liveAsk(`Send this alert to ${some ? dgReach(true, body.groups, body.players) : 'every screen'}?`, `“${esc(body.text.slice(0, 120))}” goes over everything on them within 5 seconds.`, 'Send alert', body.style === 'emergency'))) return false;
      await api('POST', '/api/ds/alerts', body); toast('Alert sent'); dgLoad();
    }, 'Send alert');
  $$('[name=alW]').forEach(r => r.onchange = () => { $('#alSome').style.display = $$('[name=alW]').find(x => x.checked).value === 'some' ? '' : 'none'; });
  $$('[data-alp]').forEach(b => b.onclick = () => { const [t, k] = DG_ALERTS[+b.dataset.alp]; $('#alT').value = t; $('#alS').value = k; });
  if ($('#alFeeds')) $('#alFeeds').onclick = e => { e.preventDefault(); ($('#modalRoot').innerHTML = ''); dgAlertFeeds(); };
}
// 16 Dec 2026 (R1): emergency alert feeds. Official CAP feeds put alerts on the screens by themselves.
const DG_CAP = [['India: SACHET (NDMA) national alerts', 'https://sachet.ndma.gov.in/cap_public_website/rss/rss_india.xml'], ['USA: National Weather Service', 'https://api.weather.gov/alerts/active.atom'], ['Any CAP 1.2, RSS or Atom alert feed', '']];
async function dgAlertFeeds() {
  let list = []; try { list = await api('GET', '/api/ds/alertfeeds'); } catch (e) { return toast(e.message, 'bad'); }
  const sev = { Extreme: 'Extreme only', Severe: 'Severe and Extreme', Moderate: 'Moderate and above', Minor: 'Every alert' };
  modal('Automatic alerts from feeds', `<p class="muted" style="margin:0">Each feed is read every minute. Its alerts that match go on the chosen screens by themselves (red for Severe and Extreme, amber for Moderate) and come down when the feed cancels them or they expire. Clearing one by hand keeps it down.</p>
    <div id="afL">${list.length ? list.map(f => `<div class="row dgplrow" style="align-items:center"><span class="pill ${f.error ? 'bad' : f.on ? 'ok' : ''}">${f.error ? 'Error' : f.on ? (f.active ? f.active + ' alert' + (f.active > 1 ? 's' : '') + ' on' : 'Watching') : 'Off'}</span><span style="flex:1"><b>${esc(f.name)}</b><br><span class="muted small">${esc(sev[f.minSeverity] || f.minSeverity)}${f.area ? ' · area: ' + esc(f.area) : ''}${f.checked ? ' · checked ' + new Date(f.checked).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' }) : ''}${f.error ? ' · ' + esc(f.error) : ''}</span></span><button class="btn sm" data-af="${esc(f.id)}">Edit</button></div>`).join('') : '<p class="muted">No feeds yet.</p>'}</div>
    <button class="btn" id="afAdd">Add a feed</button>`, null);
  $('#afAdd').onclick = () => { ($('#modalRoot').innerHTML = ''); dgAlertFeed(null); };
  $$('[data-af]').forEach(b => b.onclick = () => { ($('#modalRoot').innerHTML = ''); dgAlertFeed(list.find(f => f.id === b.dataset.af)); });
}
function dgAlertFeed(f0) {
  const f = Object.assign({ name: '', url: '', on: true, minSeverity: 'Severe', area: '', tests: false, pos: 'full', groups: [], players: [] }, f0 || {});
  const some = f.groups.length || f.players.length;
  modal(f0 ? 'Alert feed' : 'Add an alert feed', `<div class="row" style="gap:6px;flex-wrap:wrap">${DG_CAP.map(([n, u], i) => `<button type="button" class="chip" data-cap="${i}">${esc(n)}</button>`).join('')}</div>
    <label class="f"><span>Name</span><input type="text" id="afN" maxlength="80" value="${esc(f.name)}"></label>
    <label class="f"><span>Feed address (CAP 1.2, RSS or Atom)</span><input type="url" id="afU" value="${esc(f.url)}" placeholder="https://…"></label>
    <div class="g2"><label class="f"><span>Show</span><select id="afS">${['Extreme', 'Severe', 'Moderate', 'Minor'].map(k => `<option value="${k}"${f.minSeverity === k ? ' selected' : ''}>${k === 'Extreme' ? 'Extreme only' : k === 'Severe' ? 'Severe and Extreme' : k === 'Moderate' ? 'Moderate and above' : 'Every alert'}</option>`).join('')}</select></label>
      <label class="f"><span>Where on the screen</span><select id="afP"><option value="full">The whole screen</option><option value="band"${f.pos === 'band' ? ' selected' : ''}>A band at the bottom</option></select></label></div>
    <label class="f"><span>Only for these areas (words, comma between; empty = any)</span><input type="text" id="afA" maxlength="300" value="${esc(f.area)}" placeholder="Ernakulam, Kochi, Kerala"></label>
    <div class="f"><span>Screens</span><div class="row" style="gap:6px;flex-wrap:wrap"><label class="ck"><input type="radio" name="afW" value="all"${some ? '' : ' checked'}> Every screen</label><label class="ck"><input type="radio" name="afW" value="some"${some ? ' checked' : ''}> Chosen</label></div>
      <div id="afSome" class="dgpicklist" style="${some ? '' : 'display:none'}">${DG.groups.map(g => `<label class="ck small"><input type="checkbox" class="afG" value="${esc(g)}"${f.groups.includes(g) ? ' checked' : ''}> Group ${esc(g)}</label>`).join('')}${DG.players.map(p => `<label class="ck small"><input type="checkbox" class="afPl" value="${esc(p.id)}"${f.players.includes(p.id) ? ' checked' : ''}> ${esc(p.name)}</label>`).join('')}</div></div>
    <div class="row" style="gap:14px;flex-wrap:wrap"><label class="ck"><input type="checkbox" id="afO"${f.on ? ' checked' : ''}> On</label><label class="ck small"><input type="checkbox" id="afT"${f.tests ? ' checked' : ''}> Also test and exercise messages (to try the set-up)</label></div>
    <div class="row" style="gap:8px"><button type="button" class="btn" id="afTest">Test the feed now</button>${f0 ? '<button type="button" class="btn danger" id="afDel">Remove</button>' : ''}</div><div id="afR" class="small"></div>`,
    async () => {
      const sm = $$('[name=afW]').find(r => r.checked).value === 'some';
      const body = { id: f.id || '', name: $('#afN').value, url: $('#afU').value.trim(), minSeverity: $('#afS').value, pos: $('#afP').value, area: $('#afA').value, on: $('#afO').checked, tests: $('#afT').checked,
        groups: sm ? $$('.afG').filter(x => x.checked).map(x => x.value) : [], players: sm ? $$('.afPl').filter(x => x.checked).map(x => x.value) : [] };
      if (sm && !body.groups.length && !body.players.length) throw new Error('Tick at least one screen or group.');
      await api('PUT', '/api/ds/alertfeeds', body); toast('Alert feed saved'); setTimeout(dgAlertFeeds, 50);
    }, 'Save');
  $$('[name=afW]').forEach(r => r.onchange = () => { $('#afSome').style.display = $$('[name=afW]').find(x => x.checked).value === 'some' ? '' : 'none'; });
  $$('[data-cap]').forEach(b => b.onclick = () => { const [n, u] = DG_CAP[+b.dataset.cap]; $('#afN').value = n.split(':')[0] === 'Any CAP 1.2, RSS or Atom alert feed' ? '' : n; if (u) $('#afU').value = u; else $('#afU').focus(); });
  $('#afTest').onclick = async () => { $('#afR').innerHTML = '<span class="muted">Reading the feed…</span>';
    try { const r = await api('POST', '/api/ds/alertfeeds/test', { url: $('#afU').value.trim(), minSeverity: $('#afS').value, area: $('#afA').value, tests: $('#afT').checked });
      const on = r.alerts.filter(x => x.show);
      $('#afR').innerHTML = `<p style="margin:6px 0"><b>The feed works.</b> ${r.count} message${r.count === 1 ? '' : 's'} in it; <b>${on.length}</b> would be on the screens now with these settings.</p>${r.alerts.slice(0, 8).map(x => `<div class="row" style="gap:6px;align-items:baseline"><span class="pill ${x.show ? (x.severity === 'Extreme' || x.severity === 'Severe' ? 'bad' : 'warn') : ''}">${esc(x.severity || '–')}</span><span>${esc(x.text)}${x.area ? ` <span class="muted">(${esc(x.area.slice(0, 80))})</span>` : ''}</span></div>`).join('')}`; }
    catch (e) { $('#afR').innerHTML = `<span style="color:var(--bad)">${esc(e.message)}</span>`; } };
  if ($('#afDel')) $('#afDel').onclick = async () => { if (!(await askBox('Remove this alert feed? Its alerts come down from the screens.', '', 'Remove', 'Cancel', true))) return; await api('DELETE', '/api/ds/alertfeeds/' + f.id); ($('#modalRoot').innerHTML = ''); toast('Alert feed removed'); dgAlertFeeds(); };
}
// 18 Dec 2026 (R2): every kind of screen Sign Pro plays on, with its own steps in "Add a screen".
const DG_PLATFORMS = [['android', 'HS-Media Box or another Android box'], ['windows', 'Windows PC'], ['linux', 'Linux PC or Raspberry Pi'], ['samsung', 'Samsung professional display (Tizen)'],
  ['lg', 'LG professional display (webOS)'], ['brightsign', 'BrightSign player'], ['firetv', 'Fire TV or Google TV stick'], ['browser', 'Smart TV or any browser']];
// A small mark for the kind of player on the screen cards (18 Dec 2026, R2).
function dgPfIcon(p) { const t = ((p.dev && p.dev.os) || '') + ' ' + (p.platform || '');
  const k = /brightsign/i.test(t) ? ['BrightSign', '🅑'] : /tizen|samsung/i.test(t) ? ['Samsung', '🅢'] : /webos|\bLG\b/i.test(t) ? ['LG', '🅛'] : /linux|raspberry/i.test(t) ? ['Linux', '🐧'] : /windows/i.test(t) ? ['Windows', '🪟'] : /android/i.test(t) ? ['Android', '🤖'] : /./.test(p.platform || '') ? ['Browser', '🌐'] : null;
  return k ? `<span title="${k[0]} player" style="margin-right:4px">${k[1]}</span>` : ''; }
function dgPlatformSteps(k, base, addr, inf) {
  const b = esc(base), a = esc(addr), cmd = `curl -fsSL ${base}/app/sign-player-linux.sh | sudo bash`;
  const row = (t, d) => `<div><b>${t}</b><span class="muted small">${d}</span></div>`;
  if (k === 'android') return row('HS-Media Box or another Android box', `Install the <a href="${b}/app/sign-player.apk">Sign Pro player app</a>, open it and type <b>${a}</b>. It starts by itself when the box powers on.`);
  if (k === 'windows') return row('Windows PC', `Install the <a href="${b}/app/sign-player.exe">Sign Pro player for Windows</a> on it: it already knows this address, opens full screen and starts with Windows. (Or, with nothing to install, Windows 10/11 Pro's own kiosk: <i>Settings → Accounts → Other users → Set up a kiosk → Microsoft Edge → As a digital sign</i>, address <b>${b}/signage?platform=Windows-PC</b>.)`);
  if (k === 'linux') return inf.linux === false ? row('Linux PC or Raspberry Pi', 'The Linux player is not on this controller yet (it comes with the next update). Meanwhile open <b>' + b + '/signage</b> in Chromium full screen.')
    : row('Linux PC or Raspberry Pi', `Debian, Ubuntu or Raspberry Pi OS (64-bit; Raspberry Pi 4 or 5). Open a terminal on it and run:<br><code class="dgcmd">${esc(cmd)}</code><button type="button" class="btn sm" data-copy="${esc(cmd)}">Copy command</button> Then restart it: it signs in by itself, opens the player full screen, comes back if closed and updates itself from this controller.`);
  if (k === 'samsung') return inf.samsung ? row('Samsung display (SSSP / Tizen)', `On the display: <i>Home → URL Launcher → Settings → Install web app</i>, address <b>${b}/app/tizen</b>. The Sign Pro app installs, asks once for this address (<b>${a}</b>), and updates itself when the display restarts. Screenshots, screen off outside screen hours, volume and restart work from this console.`)
    : row('Samsung display (SSSP / Tizen)', `On the display: <i>Home → URL Launcher → Settings → Install web app</i>, address <b>${b}/signage?platform=Samsung</b>. It plays everything; screenshots and power control come with the Samsung app (not on this controller yet).`);
  if (k === 'lg') return inf.lg ? row('LG display (webOS Signage)', `Install <b>${b}/app/sign-player-lg.ipk</b> from the display's <i>Settings → Ez Settings → Server</i> (or a USB stick), open it and type <b>${a}</b>. Screenshots, screen off outside screen hours, volume and restart work from this console.`)
    : row('LG display (webOS Signage)', `On the display: <i>Settings → Ez Settings → Server / SI Server → URL</i>, address <b>${b}/signage?platform=LG</b>. It plays everything; screenshots and power control come with the LG app (not on this controller yet).`);
  if (k === 'brightsign') return inf.brightsign ? row('BrightSign player (Series 4 or 5)', `Download the <a href="${b}/app/sign-player-brightsign.zip">BrightSign card files</a> and copy everything in the zip to the root of an SD card. Add a file <b>hipersign.txt</b> with one line <code>server=${a}</code> (or type the address on the screen with a USB keyboard). Put the card in the player and switch it on.`)
    : row('BrightSign player (Series 4 or 5)', `The BrightSign files are not on this controller yet (they come with the next update). Meanwhile, in BrightAuthor:connected, make an HTML5 presentation with the address <b>${b}/signage?platform=BrightSign</b>.`);
  if (k === 'firetv') return row('Fire TV or Google TV stick', `Install the Android player: on Fire TV use the free <i>Downloader</i> app with the address <b>${b}/app/sign-player.apk</b> (allow apps from unknown sources for Downloader); on Google TV open the same address in a browser app. Open the player and type <b>${a}</b>.`);
  return row('Smart TV or any browser', `Open <b>${b}/signage</b>, then click, tap or press OK once: it goes full screen (on a PC also F11). On Android Chrome, <i>Add to Home screen</i> opens it full screen every time. For a screen that must start by itself, use one of the player apps.`);
}
function dgPair() {
  // The address the screens use: this page's own, unless it was opened on the server itself (localhost); then the
  // server's network address(es).
  const local = /^(localhost|127\.|\[::1\])/.test(location.hostname);
  const hosts = local && DG.addrs.length ? DG.addrs : [location.host];
  // 18 Dec 2026: https when the console itself is on https (Sign Pro Cloud, a company domain), so downloads are not
  // flagged "insecure" by the browser.
  const addr = hosts[0], base = `${location.protocol === 'https:' && !local ? 'https' : 'http'}://${addr}`;
  const qr = (txt, cls) => { try { const q = qrcode(0, 'M'); q.addData(txt); q.make(); return `<div class="${cls}">${q.createSvgTag({ cellSize: 4, margin: 0, scalable: true })}</div>`; } catch (e) { return ''; } };
  // 12 Dec 2026: two columns, so the code and name are in view without scrolling; how to start a player at the side.
  modal('Add a screen', `<div class="dgpairg"><div class="dgpairf">
      <label class="f"><span>Code shown on the screen</span><input type="text" id="pcC" inputmode="numeric" maxlength="7" placeholder="123 456" style="font-size:24px;letter-spacing:.15em" autocomplete="off"></label>
      <label class="f"><span>Name</span><input type="text" id="pcN" maxlength="60" placeholder="Reception, Kochi"></label>
      <label class="f"><span>Groups (comma-separated, optional)</span><input type="text" id="pcG" maxlength="200" placeholder="Kochi, Menu boards" list="dgGroups"></label><datalist id="dgGroups">${DG.groups.map(g => `<option value="${esc(g)}">`).join('')}</datalist>
      <label class="f"><span>Screen mounted</span><select id="pcO"><option value="landscape">Landscape</option><option value="portrait">Portrait (turned clockwise)</option><option value="portrait-left">Portrait (turned anticlockwise)</option></select></label>
      <label class="ck small"><input type="checkbox" id="pcMore"> Add another screen after this one</label></div>
    <div class="dgpairi"><div class="dgaddr"><div class="dgqrb">${qr(base + '/signage', 'dgqr')}<span class="muted small dgqrl">Scan to open the player on a tablet or phone</span></div><div class="dginfo"><span class="muted small">Server address for the screens</span><b class="dgaddrv">${esc(addr)}</b>
      ${hosts.length > 1 ? `<span class="muted small">Also: ${hosts.slice(1).map(esc).join(' · ')}</span>` : ''}<button type="button" class="btn sm" id="pcCopy">Copy address</button></div></div>
      <p class="muted small" style="margin:2px 0">Start the player on the screen; it shows a 6-digit code:</p>
      <label class="f" style="margin:0"><span>What is the screen?</span><select id="pcPf" data-nodirty>${DG_PLATFORMS.map(([k, l]) => `<option value="${k}">${l}</option>`).join('')}</select></label>
      <div class="dgplayers" id="pcSteps"></div></div></div></div></div>`,
    async () => { const more = $('#pcMore').checked; const p = await api('POST', '/api/ds/players/pair', { code: $('#pcC').value, name: $('#pcN').value, groups: $('#pcG').value.split(',').map(x => x.trim()).filter(Boolean), orientation: $('#pcO').value }); toast(p.name + ' added'); await dgLoad(); if (more) setTimeout(dgPair, 50); }, 'Add screen');
  // 18 Dec 2026 (R2): the steps for the kind of screen chosen (remembered for next time).
  let inf = {};
  const steps = () => { const k = $('#pcPf').value; try { localStorage.setItem('dgPf', k); } catch (e) { } $('#pcSteps').innerHTML = dgPlatformSteps(k, base, addr, inf);
    const cp = $('#pcSteps').querySelector('[data-copy]'); if (cp) cp.onclick = () => { navigator.clipboard && navigator.clipboard.writeText(cp.dataset.copy); toast('Copied'); }; };
  try { const k = localStorage.getItem('dgPf'); if (k && DG_PLATFORMS.some(x => x[0] === k)) $('#pcPf').value = k; } catch (e) { }
  $('#pcPf').onchange = steps; steps();
  api('GET', '/app/sign-player/info').then(x => { inf = x || {}; steps(); }).catch(() => { });
  $('#mform').classList.add('wide');
  $('#pcCopy').onclick = async () => { try { await navigator.clipboard.writeText(addr); toast('Copied ' + addr); } catch (e) { toast(addr); } };
}
function dgEdit(p) {
  modal('Screen: ' + p.name, `<label class="f"><span>Name</span><input type="text" id="peN" maxlength="60" value="${esc(p.name)}"></label>
    <label class="f"><span>Groups (comma-separated)</span><input type="text" id="peG" maxlength="200" value="${esc(p.groups.join(', '))}" list="dgGroups"></label><datalist id="dgGroups">${DG.groups.map(g => `<option value="${esc(g)}">`).join('')}</datalist>
    <label class="f"><span>Screen mounted</span><select id="peO">${[['landscape', 'Landscape'], ['portrait', 'Portrait (turned clockwise)'], ['portrait-left', 'Portrait (turned anticlockwise)']].map(([k, l]) => `<option value="${k}"${p.orientation === k ? ' selected' : ''}>${l}</option>`).join('')}</select></label>
    <label class="f"><span>When nothing is scheduled, play</span><select id="peD">${dgContentOpts(p.default, 'the default for all screens')}</select></label>
    <label class="f"><span>Notes</span><input type="text" id="peNo" maxlength="300" value="${esc(p.notes)}" placeholder="Above the counter, HS-Media Box"></label>
    <label class="f"><span>Time zone (its schedule, hours and daily restart follow it)</span><select id="peTz"><option value="">${esc(p.tz || 'Loading…')}</option></select></label>
    <div class="f"><span>Screen hours (outside them the screen goes black; none = always on)</span><div id="peH"></div><div class="row" style="gap:6px;flex-wrap:wrap"><button type="button" class="btn sm" id="peHa">+ Add hours</button><button type="button" class="btn sm" data-hp="08:00|22:00|">Every day 08–22</button><button type="button" class="btn sm" data-hp="09:00|18:00|1,2,3,4,5">Office hours</button></div></div>
    <div class="g2"><label class="f"><span>Sound <b id="peVv">${p.volume}%</b></span><input type="range" id="peV" min="0" max="100" value="${p.volume}"></label>
      <label class="f"><span>Restart the player every day at (optional)</span><input type="time" id="peR" value="${esc(p.restartAt || '')}"></label>
      <label class="f"><span>If the player app is closed, bring it back after</span><select id="peWd">${[[30, '30 seconds'], [60, '1 minute'], [120, '2 minutes'], [300, '5 minutes'], [0, 'Never (for service work)']].map(([v, l]) => `<option value="${v}"${(p.watchdog ?? 60) === v ? ' selected' : ''}>${l}</option>`).join('')}</select></label></div>
    <p class="muted small" style="margin:0">On HDMI a TV stays switched on during off hours and shows black; use the TV's own timer to switch it off.</p>
    <div class="g2" style="margin-top:8px"><label class="f"><span>Play in step with (sync name)</span><input type="text" id="peSy" maxlength="40" list="peSyl" value="${esc(p.sync || '')}" placeholder="None"><datalist id="peSyl">${[...new Set(DG.players.map(x => x.sync).filter(Boolean))].map(x => `<option value="${esc(x)}">`).join('')}</datalist></label>
      <div class="f"><span>Part of one big picture (columns × rows, this screen's place)</span><div class="row" style="gap:4px;align-items:center;flex-wrap:wrap">${['cols', 'rows', 'col', 'row'].map((k, i) => `${i === 2 ? '<span class="muted small">at column</span>' : i === 3 ? '<span class="muted small">row</span>' : i === 1 ? '×' : ''}<input type="number" id="peS${k}" min="1" max="8" value="${(p.span || {})[k] || 1}" style="width:58px">`).join('')}</div></div></div>
    <p class="muted small" style="margin:0">Screens with the same sync name start each item at the same moment and keep videos to the frame. For one picture across several TVs, use <b>▦ Screens in step…</b> on the Screens page.</p>
    <label class="ck" style="margin-top:8px"><input type="checkbox" id="peA"${p.audience ? ' checked' : ''}> 👀 Count people watching (Private AI)</label>
    <p class="muted small" style="margin:0 0 6px 24px">A USB camera at the screen (on the HS-Media Box, or the PC). The controller counts the faces looking at the screen and keeps only the numbers, never a picture; the reports show views and seconds looked per item, and rules can play an advert when someone watches. Put up a small notice that the screen counts viewers.</p>
    <p class="muted small" style="margin:0">${esc([p.platform, p.version && 'player ' + p.version, p.ip, p.width ? p.width + '×' + p.height : '', 'added ' + fmtTime(p.paired)].filter(Boolean).join(' · '))}</p>`,
    async () => { syncH(); await api('PUT', '/api/ds/players/' + p.id, { name: $('#peN').value, groups: $('#peG').value.split(',').map(x => x.trim()).filter(Boolean), orientation: $('#peO').value, default: $('#peD').value, notes: $('#peNo').value,
      hours: H, volume: +$('#peV').value, restartAt: $('#peR').value, watchdog: +$('#peWd').value, audience: $('#peA').checked, sync: $('#peSy').value.trim(), tz: $('#peTz').value,
      span: { cols: +$('#peScols').value, rows: +$('#peSrows').value, col: +$('#peScol').value, row: +$('#peSrow').value, bezel: (p.span || {}).bezel || 0 } }); toast('Saved'); dgLoad(); }, 'Save');
  const H = JSON.parse(JSON.stringify(p.hours || []));
  const syncH = () => $$('#peH .peh').forEach((r, i) => { H[i].on = r.querySelector('[data-h=on]').value; H[i].off = r.querySelector('[data-h=off]').value; H[i].days = [...r.querySelectorAll('[data-h=d]:checked')].map(c => +c.value); });
  const drawH = () => { $('#peH').innerHTML = H.map((h, i) => `<div class="row peh" style="gap:6px;align-items:center;flex-wrap:wrap;margin:3px 0"><input type="time" data-h="on" value="${esc(h.on)}"> to <input type="time" data-h="off" value="${esc(h.off)}">
      <span class="row" style="gap:2px">${DG_DAYS.map((d, k) => `<label class="ck small" title="${d}"><input type="checkbox" data-h="d" value="${k}"${h.days.includes(k) ? ' checked' : ''}>${d[0]}</label>`).join('')}</span><button type="button" class="btn sm" data-hrm="${i}">✕</button></div>`).join('') || '<span class="muted small">Always on</span>';
    $$('#peH [data-hrm]').forEach(b => b.onclick = () => { syncH(); H.splice(+b.dataset.hrm, 1); drawH(); }); };
  drawH();
  $('#peHa').onclick = () => { syncH(); H.push({ on: '08:00', off: '22:00', days: [] }); drawH(); };
  $$('[data-hp]').forEach(b => b.onclick = () => { syncH(); const [on, off, d] = b.dataset.hp.split('|'); H.push({ on, off, days: d ? d.split(',').map(Number) : [] }); drawH(); });
  $('#peV').oninput = () => $('#peVv').textContent = $('#peV').value + '%';
  dgZoneSelect($('#peTz'), p.tz || '');
}
// 15 Dec 2026: time zones. "" = the account's zone (this server's); a screen in another country gets its own.
let dgZonesP = null;
const dgZones = () => dgZonesP || (dgZonesP = api('GET', '/api/ds/timezones').catch(e => { dgZonesP = null; throw e; }));
const dgOff = m => `UTC${m < 0 ? '−' : '+'}${String(Math.floor(Math.abs(m) / 60)).padStart(2, '0')}:${String(Math.abs(m) % 60).padStart(2, '0')}`;
async function dgZoneSelect(sel, cur) {
  try { const z = await dgZones(); if (!sel.isConnected) return;
    sel.innerHTML = `<option value="">The account's time zone: ${esc(z.account.replace(/_/g, ' '))} (${dgOff(z.accountOff)})</option>` + z.zones.map(x => `<option value="${esc(x.id)}"${x.id === cur ? ' selected' : ''}>${esc(x.label)}</option>`).join('');
  } catch (e) { sel.innerHTML = `<option value="${esc(cur)}">${esc(cur || 'The account\u2019s time zone')}</option>`; }
}
// 18 Dec 2026 (Adipoly): screens playing in step are shown clearly, with how close their clocks are.
function dgStepBadge(p) {
  if (!p.sync) return '';
  const m = DG.players.filter(x => x.sync === p.sync), how = p.chase >= 0 ? `moving across, screen ${p.chase + 1}` : p.span ? `one picture, column ${p.span.col} row ${p.span.row}` : 'same content';
  const ms = p.dev && p.dev.stepMs, bad = ms > 100;
  return `<div class="small"><span class="pill" style="background:${bad ? 'var(--warn)' : 'var(--acc)'};color:#fff">▦ In step: ${esc(p.sync)}</span> <span class="${bad ? 'dgwarn' : 'muted'}">${m.length} screens · ${esc(how)}${ms != null ? ` · clock ±${ms} ms${bad ? ' (out of step: press Sync now)' : ''}` : ''}${p.nudge ? ` · nudged ${p.nudge > 0 ? '+' : ''}${p.nudge} ms` : ''}</span></div>`;
}
// The screen's clock now, as "14:05", from its zone offset (sent with why).
function dgClock(p) { const w = p.why || {}; if (w.off == null) return ''; const t = new Date(Date.now() + w.off * 60000); return String(t.getUTCHours()).padStart(2, '0') + ':' + String(t.getUTCMinutes()).padStart(2, '0'); }
// 13 Dec 2026: what the box says about itself.
function dgDevLine(p) {
  const d = p.dev; if (!d || !p.online) return '';
  const bits = [d.device, d.app ? dgAppLine(p) : '', d.freeMb >= 0 && d.totalMb > 0 ? `${(d.freeMb / 1024).toFixed(1)} of ${(d.totalMb / 1024).toFixed(0)} GB free` : d.freeMb >= 0 ? `${(d.freeMb / 1024).toFixed(1)} GB free` : '',
    d.tempC > 0 ? `${Math.round(d.tempC)} °C` : '', d.upMin ? 'up ' + (d.upMin >= 1440 ? Math.floor(d.upMin / 1440) + ' d' : d.upMin >= 60 ? Math.floor(d.upMin / 60) + ' h' : d.upMin + ' min') : '',
    d.heapMb > 0 ? `page ${d.heapMb} MB` : ''].filter(Boolean);   // 19 Dec 2026: the player page's memory (it starts fresh over 600 MB)
  if (p.audience) bits.push(p.watching != null ? `👀 ${p.watching} watching` : '👀 counting');
  // 15 Dec 2026: an Android box where the player may not reopen itself after an app update.

  // 14 Dec 2026: the browser engine the box draws with (Android System WebView); very old ones are flagged.
  const bv = parseInt(d.browser || '', 10); if (bv) bits.push('web view ' + bv);
  // 19 Dec 2026: from 30 s the card says the box's clock is off; the player already uses the controller's time.
  const co = Math.abs(d.clockOffSec || 0), coTxt = co >= 30 ? `box clock ${co >= 86400 ? (co / 86400).toFixed(1) + ' days' : co >= 3600 ? (co / 3600).toFixed(1) + ' h' : co >= 60 ? Math.round(co / 60) + ' min' : co + ' s'} off (corrected)` : '';
  const oldWv = bv > 0 && bv < 90;
  const warn = (d.freeMb >= 0 && d.freeMb < 1024) || d.tempC >= 75 || oldWv || co >= 120;
  return `<div class="small ${warn ? 'dgwarn' : 'muted'}">${warn ? '⚠ ' : ''}${esc(bits.join(' · '))}${d.freeMb >= 0 && d.freeMb < 1024 ? ' · storage nearly full' : ''}${d.tempC >= 75 ? ' · running hot' : ''}${oldWv ? ' · old built-in browser: update “Android System WebView” on this box if you can' : ''}${coTxt ? ' · ' + coTxt + ': set the box’s date, time and time zone (automatic time)' : ''}</div>`;
}
async function dgShowLog(p) {
  modal('Log: ' + p.name, '<div id="plogB" class="muted">Asking the screen…</div>', null); $('#mform').classList.add('wide');
  const before = p.logAt || ''; await api('POST', `/api/ds/players/${p.id}/cmd`, { cmd: 'log' });
  for (let i = 0; i < 16; i++) { await new Promise(r => setTimeout(r, 1000)); const r = await api('GET', `/api/ds/players/${p.id}/log`); if (r.at && r.at !== before) {
    const b = $('#plogB'); if (b) b.outerHTML = `<pre class="dglog">${esc(r.lines.slice().reverse().join('\n')) || 'Nothing logged yet.'}</pre><p class="muted small" style="margin:4px 0 0">Newest first · ${esc(fmtTime(r.at))}</p>`; return; } }
  const b = $('#plogB'); if (b) b.textContent = 'The screen did not answer. It reports every 30 seconds; try again in a moment.';
}
async function dgClick(ev) {
  const b = ev.target.closest('[data-dg]'); if (!b) return;
  const id = b.dataset.id, a = b.dataset.dg;
  try {
    if (a === 'pair') return dgPair();
    if (a === 'alert') return dgAlert();
    if (a === 'brand') return dgBrandKit();
    if (a === 'ctr') { let v = null; if (b.dataset.v === 'set') { v = prompt(`New value for ${id}`, (DG.counters || {})[id] || ''); if (v == null) return; }
      const r = await api('POST', '/api/ds/counter', v == null ? { name: id, step: b.dataset.v } : { name: id, value: v }); DG.counters = { ...(DG.counters || {}), [id]: r.value }; toast(`${id}: ${r.value}`); return dgDraw(); }
    if (a === 'clear') { await api('DELETE', '/api/ds/alerts/' + id); toast('Alert cleared'); return dgLoad(); }
    if (a === 'grp') { dgGroup = id; return dgDraw(); }
    if (a === 'view') { dgView = id; try { localStorage.setItem('dg.view', id); } catch (e) { } return dgDraw(); }
    if (a === 'sort') { if (dgSort === id) dgSortUp = !dgSortUp; else { dgSort = id; dgSortUp = true; } return dgDraw(); }
    if (a === 'plan') return dgPlan(id);
    if (a === 'bulk') return dgBulk(id);
    if (a === 'days') { DGR.days = +id; return dgReport(); }
    if (a === 'edit') return dgEdit(DG.players.find(p => p.id === id));
    if (a === 'shot') { await api('POST', `/api/ds/players/${id}/cmd`, { cmd: 'shot' }); toast('Asking the screen for a screenshot…'); setTimeout(dgLoad, 4000); setTimeout(dgLoad, 9000); return; }
    if (a === 'ident') { await api('POST', `/api/ds/players/${id}/cmd`, { cmd: 'identify' }); return toast('The screen shows its name for 10 seconds'); }
    if (a === 'reload') { await api('POST', `/api/ds/players/${id}/cmd`, { cmd: 'reload' }); return toast('The screen restarts its player'); }
    if (a === 'restart') { if (!(await askBox('Restart the player on this screen? It is black for a few seconds.', '', 'Restart', 'Cancel', false))) return; await api('POST', `/api/ds/players/${id}/cmd`, { cmd: 'restart' }); return toast('The player starts again within 30 seconds'); }
    if (a === 'syncnow') { const p = DG.players.find(x => x.id === id); for (const x of DG.players.filter(x => x.sync && x.sync === p.sync && x.online)) await api('POST', `/api/ds/players/${x.id}/cmd`, { cmd: 'sync' }); return toast(`The screens of “${p.sync}” set their clocks again`); }
    if (a === 'cleanup') { const p = DG.players.find(x => x.id === id); if (!(await askBox(`Clean up the storage of ${p.name}? Old files are removed; what it plays now and has scheduled stays stored, so nothing downloads again.`, '', 'Clean up', 'Cancel', false))) return; await api('POST', `/api/ds/players/${id}/cmd`, { cmd: 'cleanup' }); return toast('Cleaning up: the result shows in its Log and storage within a minute'); }
    if (a === 'wake') { await api('POST', `/api/ds/players/${id}/cmd`, { cmd: 'wake' }); return toast('The screen plays for the next hour'); }
    if (a === 'log') return dgShowLog(DG.players.find(p => p.id === id));
    if (a === 'appupd') { const r = await api('POST', '/api/ds/players/update', { ids: [id] }); dgUpd[id] = Date.now(); dgDraw(); return toast(r.ask ? 'The box downloads the new app and asks once on its screen: press OK there' : 'The screen downloads the new app and installs it by itself'); }
    if (a === 'updall') { if (!(await askBox('Update the player app on every screen that has an older one? Screens go dark for up to a minute while it installs.', '', 'Update', 'Cancel', false))) return;
      const r = await api('POST', '/api/ds/players/update', {}); DG.players.filter(p => p.online && dgAppOld(p)).forEach(p => { dgUpd[p.id] = Date.now(); }); dgDraw();
      return toast(`Sent to ${r.sent} screen${r.sent === 1 ? '' : 's'}` + (r.ask ? `; ${r.ask} Android box${r.ask === 1 ? ' asks' : 'es ask'} once on its screen (press OK there)` : '')); }
    if (a === 'rm') { const p = DG.players.find(x => x.id === id); if (!(await askBox(`Remove ${p.name}? It stops playing and shows a new code to pair again.`, '', 'Remove', 'Cancel', true))) return; await api('DELETE', '/api/ds/players/' + id); toast('Removed'); return dgLoad(); }
    if (a === 'newpl') return dgPlEditor(null);
    if (a === 'editpl') return dgPlEditor(DG.playlists.find(p => p.id === id));
    if (a === 'copypl') { const p = DG.playlists.find(x => x.id === id); return dgPlEditor({ ...JSON.parse(JSON.stringify(p)), id: '', name: p.name + ' (copy)', items: p.items.map(i => ({ ...i, id: '' })) }); }
    if (a === 'delpl') { if (!(await askBox('Delete this playlist?', '', 'Delete', 'Cancel', true))) return; await api('DELETE', '/api/ds/playlists/' + id); toast('Deleted'); return dgLoad(); }
    if (a === 'newly') return dgLyEditor(null);
    if (a === 'newki') return dgKiEditor(null);
    if (a === 'editki') return dgKiEditor(DG.kiosks.find(k => k.id === id));
    if (a === 'delki') { if (!(await askBox('Delete this kiosk?', '', 'Delete', 'Cancel', true))) return; await api('DELETE', '/api/ds/kiosks/' + id); toast('Deleted'); return dgLoad(); }
    if (a === 'editly') return dgLyEditor(DG.layouts.find(l => l.id === id));
    if (a === 'delly') { if (!(await askBox('Delete this layout?', '', 'Delete', 'Cancel', true))) return; await api('DELETE', '/api/ds/layouts/' + id); toast('Deleted'); return dgLoad(); }
    if (a === 'newev') { if (!DG.layouts.length && !DG.playlists.length) return toast('Make a playlist or layout first', 'err'); return dgEvEditor(null); }
    if (a === 'editev') return dgEvEditor(DG.events.find(e => e.id === id));
    if (a === 'delev') { if (!(await askBox('Delete this schedule entry?', '', 'Delete', 'Cancel', true))) return; await api('DELETE', '/api/ds/schedule/' + id); toast('Deleted'); return dgLoad(); }
    if (a === 'prev') return dgPreview(id);
    if (a === 'playnow') return dgPlayNow(id);
    if (a === 'pnstop') { const e = DG.events.find(x => x.id === id); if (!(await liveAsk(`Stop “${e ? e.name : 'this Play now'}”?`, 'The screens go back to their schedule within 5 seconds.', 'Stop'))) return; await api('DELETE', '/api/ds/schedule/' + id); toast('Stopped: the screens go back to their schedule'); return dgLoad(); }
    if (a === 'dgwall') return dgSyncWall();
    if (a === 'usb') return dgUsb(id);
    if (a === 'phone') {
      // 13 Dec 2026: the phone page (/m), by QR code: this page's address, or the server's when opened on the server itself.
      const local = /^(localhost|127\.|\[::1\])/.test(location.hostname), url = `${location.protocol}//${local && DG.addrs.length ? DG.addrs[0] : location.host}/m`;
      let qr = ''; try { const q = qrcode(0, 'M'); q.addData(url); q.make(); qr = q.createSvgTag({ cellSize: 5, margin: 2, scalable: true }); } catch (e) { }
      return modal('Sign Pro on your phone', `<div style="display:flex;gap:18px;align-items:center;flex-wrap:wrap"><div style="width:180px;background:#fff;border-radius:8px">${qr}</div><div style="flex:1;min-width:220px"><p style="margin-top:0">Scan with the phone's camera, sign in, then <b>Add to Home screen</b>. Screens online and offline, Play now, Alert, wake / restart / screenshot and approvals, with the same sign-in and rights as here.</p><p class="muted small"><a href="${esc(url)}" target="_blank" rel="noopener">${esc(url)}</a><br>${cloudMode() ? 'Works on any phone with internet.' : 'The phone must be on the same network as the controller (or reach it through your VPN).'}</p></div></div>`, null);
    }
    if (a === 'copyly') { const l = DG.layouts.find(x => x.id === id); return dgLyEditor({ ...JSON.parse(JSON.stringify(l)), id: '', name: l.name + ' (copy)' }); }
  } catch (e) { fail(e); }
}
document.addEventListener('change', async ev => {
  const t = ev.target;
  // 19 Dec 2026: what plays when nothing is scheduled changes live screens, so it asks first (and can be undone).
  if (t.matches('[data-dgdef]')) { const old = DG.def || '', what = t.selectedOptions[0]?.textContent || t.value, n = DG.players.filter(p => !p.default).length;
    if (!(await liveAsk(`Show “${what}” when nothing is scheduled?`, `On every screen without its own choice (${n} screen${n === 1 ? '' : 's'}). They change within 30 seconds.`))) { t.value = old; return; }
    try { await api('PUT', '/api/ds/default', { content: t.value }); undoToast('Changed for all screens', async () => { await api('PUT', '/api/ds/default', { content: old }); dgLoad(); }); dgLoad(); } catch (e) { t.value = old; fail(e); } }
  if (t.matches('[data-dgpdef]')) { const p = DG.players.find(x => x.id === t.dataset.dgpdef), old = (p && p.default) || '', what = t.selectedOptions[0]?.textContent || t.value;
    if (!(await liveAsk(`Show “${what}” on ${p ? p.name : 'this screen'} when nothing is scheduled?`, 'The screen changes within 30 seconds.'))) { t.value = old; return; }
    try { await api('PUT', '/api/ds/players/' + t.dataset.dgpdef, { default: t.value }); undoToast(`Changed on ${p ? p.name : 'the screen'}`, async () => { await api('PUT', '/api/ds/players/' + t.dataset.dgpdef, { default: old }); dgLoad(); }); dgLoad(); } catch (e) { t.value = old; fail(e); } }
  if (t.matches('[data-dglive]')) { dgLive = t.checked; dgLiveTick(); }
  if (t.matches('[data-dgstat]')) { dgStat = t.value; dgDraw(); }
  if (t.matches('[data-dgsel]')) { t.checked ? dgSel.add(t.dataset.dgsel) : dgSel.delete(t.dataset.dgsel); dgDraw(); }
  if (t.matches('[data-dgall]')) { $$('[data-dgsel]').forEach(x => t.checked ? dgSel.add(x.dataset.dgsel) : dgSel.delete(x.dataset.dgsel)); dgDraw(); }
});
document.addEventListener('input', ev => { if (ev.target.matches('[data-dgq]')) { dgQ = ev.target.value; const pos = ev.target.selectionStart; dgDraw(); const q = $('[data-dgq]'); if (q) { q.focus(); q.setSelectionRange(pos, pos); } } });
// Live pictures: while the Screens page is open and the box ticked, every online screen sends a screenshot every 30 s.
function dgLiveTick() {
  clearTimeout(dgLiveT);
  if (!dgLive || U.page !== 'signage' || (U.dgSec || 'screens') !== 'screens' || !DG) return;
  DG.players.filter(p => p.online).forEach(p => api('POST', `/api/ds/players/${p.id}/cmd`, { cmd: 'shot' }).catch(() => { }));
  setTimeout(dgLoad, 5000);
  dgLiveT = setTimeout(dgLiveTick, 30000);
}

// ---------- 12 Dec 2026: Sign Pro slide designer (phase 2b) ----------
// Draws with HSDesign (design.js, the same code the screens use); this part is only the editing around it.
function dgOverlay(html, cls = '') {
  const ov = document.createElement('div'); ov.className = 'mask dgover ' + cls; ov.innerHTML = html; document.body.appendChild(ov); return ov;
}
// Pictures from the media library, with upload; cb(id) with the chosen one.
function dgPickImage(cb, title = 'Choose a picture') {
  const imgs = () => DG.media.filter(m => m.type === 'image');
  const ov = dgOverlay(`<div class="modal wide"><h2>${esc(title)}</h2><div class="row" style="gap:8px;align-items:center"><input type="search" id="piQ" placeholder="Search" style="flex:1"><label class="btn sm pri" for="piUp">⬆ Upload a picture</label><input type="file" id="piUp" accept="image/*" hidden></div><div id="piUpl"></div>
    <div class="dgpick" id="piG"></div><div class="acts"><button type="button" class="btn" data-close>Cancel</button></div></div>`);
  const draw = () => { const q = ov.querySelector('#piQ').value.toLowerCase(), l = imgs().filter(m => !q || m.name.toLowerCase().includes(q));
    ov.querySelector('#piG').innerHTML = l.length ? l.map(m => `<button type="button" class="dgpk dgpkb" data-id="${esc(m.id)}"><span class="dgth"><img src="/api/media/${esc(m.id)}/file" alt="" loading="lazy"></span><span class="small">${esc(m.name)}</span></button>`).join('') : '<p class="muted">No pictures yet: upload one.</p>';
    ov.querySelectorAll('[data-id]').forEach(b => b.onclick = () => { ov.remove(); cb(b.dataset.id); }); };
  ov.querySelector('[data-close]').onclick = () => ov.remove();
  ov.querySelector('#piQ').oninput = draw;
  ov.querySelector('#piUp').onchange = async e => { const f = e.target.files[0]; if (!f) return; const fd = new FormData(); fd.append('file', f); fd.append('name', f.name);
    try { const s0 = await uploadWithProgress('/api/media', fd, ov.querySelector('#piUpl'), 'Uploading ' + f.name); DG.media.push({ id: s0.id, name: s0.name, type: 'image' }); ov.remove(); cb(s0.id); } catch (er) { fail(er); } };
  draw();
}
function dgBrandKit(done) {
  const b = JSON.parse(JSON.stringify(DG.brand || HSDesign.BRAND0)), names = ['Main colour', 'Second colour', 'Highlight', 'Dark', 'Light'];
  const ov = dgOverlay(`<div class="modal"><h2>Brand kit</h2><p class="muted small" style="margin:0">Templates are made in these colours and font, and every Logo block shows this logo.</p>
    <div class="row" style="gap:14px;align-items:center;margin:10px 0"><div class="dgbklogo" id="bkL"></div><div class="row" style="gap:6px"><button type="button" class="btn sm" id="bkLc">Choose logo…</button><button type="button" class="btn sm" id="bkLx">No logo</button></div></div>
    <div class="dgbkcols">${b.colors.map((c, i) => `<label><input type="color" data-bk="${i}" value="${esc(c)}"><span class="small">${names[i]}</span></label>`).join('')}</div>
    <label class="f"><span>Font</span><select id="bkF">${Object.entries(HSDesign.FONTS).map(([k, f]) => `<option value="${k}"${b.font === k ? ' selected' : ''}>${esc(f.name)}</option>`).join('')}</select></label>
    <p class="muted small" style="margin:0">Malayalam, Tamil, Hindi and Arabic text is shown with matching Noto fonts, stored on this controller.</p>
    <p class="err" id="bkE"></p><div class="acts"><button type="button" class="btn" data-close>Cancel</button><button type="button" class="btn pri" id="bkS">Save brand kit</button></div></div>`);
  const logo = () => ov.querySelector('#bkL').innerHTML = b.logo ? `<img src="/api/media/${esc(b.logo)}/file" alt="">` : '<span class="muted small">No logo</span>';
  logo();
  ov.querySelector('#bkLc').onclick = () => dgPickImage(id => { b.logo = id; logo(); }, 'Choose the logo');
  ov.querySelector('#bkLx').onclick = () => { b.logo = ''; logo(); };
  ov.querySelector('[data-close]').onclick = () => ov.remove();
  ov.querySelector('#bkS').onclick = async () => { ov.querySelectorAll('[data-bk]').forEach(x => b.colors[+x.dataset.bk] = x.value); b.font = ov.querySelector('#bkF').value;
    try { DG.brand = await api('PUT', '/api/ds/brand', b); toast('Brand kit saved'); ov.remove(); done && done(DG.brand); } catch (e) { ov.querySelector('#bkE').textContent = e.message; } };
}
// Pick a ready-made slide; cb(design).
function dgTemplatePick(cb, lang, cat) {
  // 16 Dec 2026 (R1): 40 more slides by kind of place, in English, Malayalam, Hindi, Tamil or Arabic.
  try { lang = lang || localStorage.getItem('hsTplLang') || 'en'; } catch (e) { lang = lang || 'en'; } cat = cat || 'all';
  const T = HSDesign.templates(DG.brand, lang).filter(t => (lang === 'en' || t.lang !== 'en' || /^blank/.test(t.id)) && (cat === 'all' || t.cat === cat || t.cat === 'any' && /^blank/.test(t.id)));
  const ov = dgOverlay(`<div class="modal wide"><h2>New slide: choose a starting point</h2>
    <div class="dgai" id="tpAi"><div class="row" style="gap:8px;align-items:center"><b>✨ Write my slide</b><span class="muted small" id="tpAiN">Private AI</span></div>
      <div class="row" style="gap:6px;flex-wrap:wrap;margin-top:6px"><input type="text" id="tpP" maxlength="600" placeholder="Biryani offer 20% off today, red colours" style="flex:1;min-width:240px">
        <select id="tpL" title="Language"><option value="en">English</option><option value="ml">മലയാളം Malayalam</option><option value="ta">தமிழ் Tamil</option><option value="hi">हिन्दी Hindi</option><option value="ar">العربية Arabic</option></select>
        <select id="tpS" title="Screen"><option value="landscape">Landscape</option><option value="portrait">Portrait</option></select>
        <button type="button" class="btn pri" id="tpW">Write it</button></div>
      <div class="muted small" style="margin-top:4px">Say what it is for: an offer, a menu with prices, a welcome, a notice, events with times, a birthday, a holiday… and colours if you like.</div></div>
    <div class="row" style="justify-content:space-between;align-items:center;margin:10px 0 6px"><span class="muted small">Or start from a ready-made slide, in your brand kit's colours and font. Everything can be changed.</span><button type="button" class="btn sm" id="tpBk">Brand kit…</button></div>
    <div class="row" style="gap:6px;flex-wrap:wrap;align-items:center;margin-bottom:8px"><select id="tpLg" title="Language of the slides">${Object.entries(HSDesign.LANGS || { en: 'English' }).map(([k, v]) => `<option value="${k}"${k === lang ? ' selected' : ''}>${v}</option>`).join('')}</select>
      ${[['all', 'All']].concat(Object.entries(HSDesign.CATS || {})).map(([k, v]) => `<button type="button" class="chip${k === cat ? ' on' : ''}" data-tcat="${k}">${esc(v)}</button>`).join('')}</div>
    <div class="dgtpgrid">${T.map((t, i) => `<button type="button" class="dgtpc" data-i="${i}"><span class="dgtpth" style="aspect-ratio:${t.d.w}/${t.d.h}"></span><span class="small">${esc(t.name)}</span></button>`).join('')}</div>
    <div class="acts"><button type="button" class="btn" data-close>Cancel</button></div></div>`);
  ov.querySelectorAll('.dgtpc').forEach(b => { const t = T[+b.dataset.i]; HSDesign.render(b.querySelector('.dgtpth'), t.d, { brand: DG.brand, edit: true });
    b.onclick = () => { ov.remove(); cb(Object.assign(JSON.parse(JSON.stringify(t.d)), { name: t.name })); }; });
  ov.querySelector('[data-close]').onclick = () => ov.remove();
  ov.querySelector('#tpBk').onclick = () => dgBrandKit(() => { ov.remove(); dgTemplatePick(cb, lang, cat); });
  ov.querySelector('#tpLg').onchange = e => { try { localStorage.setItem('hsTplLang', e.target.value); } catch (x) { } ov.remove(); dgTemplatePick(cb, e.target.value, cat); };
  ov.querySelectorAll('[data-tcat]').forEach(b => b.onclick = () => { ov.remove(); dgTemplatePick(cb, lang, b.dataset.tcat); });
  api('GET', '/api/ds/ai').then(st => { const n = ov.querySelector('#tpAiN'); if (!n) return;
    if (!st.allowed) { ov.querySelector('#tpAi').classList.add('off'); n.innerHTML = '🔒 ' + esc(st.message); ['#tpP', '#tpL', '#tpS', '#tpW'].forEach(k => ov.querySelector(k).disabled = true); }
    else n.textContent = st.model ? 'Written by the AI on this controller' : 'Quick writer (English only): the AI model is not running'; }).catch(() => { });
  const go = async () => {
    const prompt = ov.querySelector('#tpP').value.trim(); if (prompt.length < 3) return ov.querySelector('#tpP').focus();
    const btn = ov.querySelector('#tpW'); btn.disabled = true; btn.textContent = 'Writing…';
    try {
      const r = await api('POST', '/api/ds/ai/write', { prompt, lang: ov.querySelector('#tpL').value, shape: ov.querySelector('#tpS').value });
      const d = dgAiFill(r); if (!d) throw new Error('The AI chose a slide this console does not know. Try again.');
      if (r.note) toast(r.note, 'info'); ov.remove(); cb(d);
    } catch (e) { fail(e); btn.disabled = false; btn.textContent = 'Write it'; }
  };
  ov.querySelector('#tpW').onclick = go; ov.querySelector('#tpP').onkeydown = e => { if (e.key === 'Enter') { e.preventDefault(); go(); } };
  setTimeout(() => { const x = ov.querySelector('#tpP'); if (x && !x.disabled) x.focus(); }, 50);
}
// 13 Dec 2026 (Sign Pro AI): a ready-made slide with the words the AI wrote: texts into its text blocks in order, rows
// into its price lists (shared out between them), in the colours asked for or the brand kit's.
function dgAiFill(r) {
  // Colours asked for ("red") become the slide's background: the offer is drawn on the accent colour, and some slides
  // on the dark one, so the palette is turned round for them.
  let cols = r.colors; if (cols) { const [P, S, A, K, L] = cols; cols = r.template === 'offer' ? [A, S, P, K, L] : ['menu3', 'token', 'closed'].includes(r.template) ? [K, S, A, P, L] : cols; }
  const T = HSDesign.templates(cols ? Object.assign({}, DG.brand, { colors: cols }) : DG.brand), t = T.find(x => x.id === r.template); if (!t) return null;
  const d = Object.assign(JSON.parse(JSON.stringify(t.d)), { name: r.texts.filter(x => x).slice(0, 2).join(' · ').slice(0, 60) || t.name });
  const tx = d.els.filter(e => e.type === 'text'); r.texts.forEach((v, i) => { if (tx[i] && v) tx[i].text = v; });
  if (r.colors && r.template === 'offer') [0, 2].forEach(i => { if (tx[i]) tx[i].color = r.colors[2]; });   // light words on the coloured background
  const pe = d.els.filter(e => e.type === 'prices');
  if (pe.length && r.rows.length) { const per = Math.ceil(r.rows.length / pe.length); pe.forEach((e, i) => e.rows = r.rows.slice(i * per, (i + 1) * per).map(x => ({ name: x.name, price: x.price, note: x.note || '' }))); }
  if (r.lang === 'ar') d.els.forEach(e => { if ((e.type === 'text' || e.type === 'prices') && (e.align || 'left') === 'left') e.align = 'right'; });
  return d;
}
// The words of a slide in another language (the AI model is needed); the slide's layout stays.
async function dgAiTranslate(d, lang) {
  const tx = d.els.filter(e => e.type === 'text' && (e.text || '').trim()), pe = d.els.filter(e => e.type === 'prices');
  const rows = pe.flatMap(e => e.rows || []);
  const r = await api('POST', '/api/ds/ai/translate', { lang, texts: tx.map(e => e.text), rows });
  tx.forEach((e, i) => { if (r.texts[i]) e.text = r.texts[i]; });
  let k = 0; pe.forEach(e => (e.rows || []).forEach(row => { const x = r.rows[k++]; if (x) Object.assign(row, { name: x.name, price: x.price, note: x.note || '' }); }));
  d.els.forEach(e => { if (e.type === 'text' || e.type === 'prices') { if (lang === 'ar' && (e.align || 'left') === 'left') e.align = 'right'; } });
}
function dgDesigner(design, done) {
  const d = JSON.parse(JSON.stringify(design)); d.els = d.els || [];
  let sel = d.els.length ? null : null, hist = [], fut = [];
  const KIND = { text: 'Text', prices: 'Price list', image: 'Picture', logo: 'Logo', qr: 'QR code', shape: 'Shape' };
  const brandCols = () => (DG.brand || HSDesign.BRAND0).colors;
  const ov = dgOverlay(`<div class="dgdes">
    <div class="dgdtop"><input type="text" id="dsN" maxlength="120" value="${esc(d.name || '')}" placeholder="Slide name" style="width:220px">
      <select id="dsSz">${[['1920x1080', 'Landscape 16:9'], ['1080x1920', 'Portrait 9:16'], ['3840x1080', 'Wide 32:9'], ['1080x1080', 'Square']].map(([k, l]) => `<option value="${k}"${`${d.w}x${d.h}` === k ? ' selected' : ''}>${l}</option>`).join('')}</select>
      <label class="small row" style="gap:4px;align-items:center">Background <input type="color" id="dsBg" value="${esc(d.bg)}"></label>
      <button type="button" class="btn sm" id="dsBgP">Background picture…</button><span id="dsBgX"></span>
      <span class="sp"></span><button type="button" class="btn sm" id="dsUndo" title="Undo (Ctrl+Z)">↶</button><button type="button" class="btn sm" id="dsRedo" title="Redo">↷</button>
      <select id="dsTr" title="Private AI: the words of this slide in another language" style="width:auto"><option value="">🌐 Translate…</option><option value="en">English</option><option value="ml">മലയാളം Malayalam</option><option value="ta">தமிழ் Tamil</option><option value="hi">हिन्दी Hindi</option><option value="ar">العربية Arabic</option></select><button type="button" class="btn sm" id="dsChk" title="Check the slide before it goes to the screens">✓ Check</button><button type="button" class="btn sm" id="dsBk">Brand kit…</button><button type="button" class="btn" id="dsCancel">Cancel</button><button type="button" class="btn pri" id="dsDone">Done</button></div>
    <div class="dgdmain"><div class="dgdtools">${[['text', 'T', 'Text'], ['heading', 'H', 'Heading'], ['prices', '₹', 'Price list'], ['image', '🖼', 'Picture'], ['logo', '★', 'Logo'], ['qr', '▦', 'QR code'], ['shape', '■', 'Shape']].map(([k, i, l]) => `<button type="button" class="dgdtool" data-add="${k}"><b>${i}</b><span>${l}</span></button>`).join('')}</div>
      <div class="dgdstage" id="dsStage"><div class="dgdcanvas" id="dsC"></div></div>
      <div class="dgdprops" id="dsP"></div></div></div>`, 'dgdesov');
  const C = ov.querySelector('#dsC'), P = ov.querySelector('#dsP'), $o = s => ov.querySelector(s), $$o = s => [...ov.querySelectorAll(s)];
  const snap = () => { hist.push(JSON.stringify(d)); if (hist.length > 60) hist.shift(); fut = []; };
  const cur = () => d.els.find(e => e.id === sel);
  const sizeC = () => { const st = $o('#dsStage'), k = Math.min((st.clientWidth - 30) / d.w, (st.clientHeight - 30) / d.h); C.style.width = d.w * k + 'px'; C.style.height = d.h * k + 'px'; };
  let R = null;
  const draw = () => { sizeC(); if (R) R.stop(); C.innerHTML = ''; R = HSDesign.render(C, d, { brand: DG.brand, edit: true });
    const hdl = document.createElement('div'); hdl.className = 'dgdhandles'; C.appendChild(hdl);
    hdl.innerHTML = d.els.map(e => `<div class="dgdh${e.id === sel ? ' sel' : ''}" data-id="${esc(e.id)}" style="left:${e.x}%;top:${e.y}%;width:${e.w}%;height:${e.h}%">${e.id === sel ? '<i class="dgdr" data-r="se"></i><i class="dgdr" data-r="e"></i><i class="dgdr" data-r="s"></i>' : ''}</div>`).join('');
    hdl.querySelectorAll('.dgdh').forEach(h => h.onpointerdown = ev => drag(ev, h));
    hdl.onpointerdown = ev => { if (ev.target === hdl) { sel = null; draw(); props(); } };
    $o('#dsBgX').innerHTML = d.bgSrc ? `<label class="small row" style="gap:4px;align-items:center">darken <input type="range" min="0" max="80" value="${d.bgDim || 0}" id="dsDim" style="width:80px"></label> <button type="button" class="btn sm" id="dsBgR">✕</button>` : '';
    if ($o('#dsDim')) { $o('#dsDim').onchange = e => { snap(); d.bgDim = +e.target.value; draw(); }; $o('#dsBgR').onclick = () => { snap(); d.bgSrc = ''; d.bgDim = 0; draw(); }; }
  };
  const drag = (ev, h) => {
    const e = d.els.find(x => x.id === h.dataset.id); if (!e) return;
    if (sel !== e.id) { sel = e.id; draw(); props(); const nh = C.querySelector(`.dgdh[data-id="${CSS.escape(e.id)}"]`); return nh && drag(ev, nh); }
    ev.preventDefault(); const r = C.getBoundingClientRect(), x0 = ev.clientX, y0 = ev.clientY, s = { ...e }, mode = ev.target.dataset.r || 'move'; let moved = false;
    h.setPointerCapture(ev.pointerId);
    const g = v => Math.round(v * 4) / 4;
    h.onpointermove = m => { const dx = (m.clientX - x0) / r.width * 100, dy = (m.clientY - y0) / r.height * 100; if (!moved && Math.abs(dx) + Math.abs(dy) < .3) return; if (!moved) { snap(); moved = true; }
      if (mode === 'move') { e.x = g(s.x + dx); e.y = g(s.y + dy); }
      if (mode === 'se' || mode === 'e') e.w = Math.max(1, g(s.w + dx));
      if (mode === 'se' || mode === 's') e.h = Math.max(1, g(s.h + dy));
      Object.assign(h.style, { left: e.x + '%', top: e.y + '%', width: e.w + '%', height: e.h + '%' });
      const el = C.querySelector(`.hsd-el[data-id="${CSS.escape(e.id)}"]`); if (el) { Object.assign(el.style, { left: e.x + '%', top: e.y + '%', width: e.w + '%', height: e.h + '%' }); el._fit && el._fit(); } };
    h.onpointerup = () => { h.onpointermove = h.onpointerup = null; if (moved) { draw(); props(); } };
  };
  const colorField = (k, label, v, allowNone) => `<div class="dgdcf"><span class="small">${label}</span><div class="row" style="gap:3px;align-items:center;flex-wrap:wrap">${allowNone ? `<button type="button" class="dgsw0${!v ? ' on' : ''}" data-cnone="${k}" title="None">∅</button>` : ''}${brandCols().map(c => `<button type="button" class="dgsw1" style="background:${esc(c)}" data-cset="${k}" data-c="${esc(c)}" title="${esc(c)}"></button>`).join('')}<input type="color" data-p="${k}" value="${esc(v || '#ffffff')}"></div></div>`;
  const props = () => {
    const e = cur();
    if (!e) { P.innerHTML = `<h3>Slide</h3><p class="muted small">Click a block to change it, drag it to move it, drag its corner to resize it. Add blocks with the buttons on the left.</p>
      <p class="muted small">Text gets smaller by itself when it does not fit its box.</p><div class="dgdlayers">${d.els.slice().reverse().map(x => `<button type="button" class="dgdly" data-sel="${esc(x.id)}">${esc(KIND[x.type])}: ${esc((x.text || (x.rows || []).map(r => r.name).join(', ') || x.url || '').slice(0, 30))}</button>`).join('')}</div>`;
      P.querySelectorAll('[data-sel]').forEach(b => b.onclick = () => { sel = b.dataset.sel; draw(); props(); }); return; }
    const fontSel = `<label class="f"><span>Font</span><select data-p="font">${[['brand', 'Brand kit font'], ...Object.entries(HSDesign.FONTS).map(([k, f]) => [k, f.name])].map(([k, l]) => `<option value="${k}"${e.font === k ? ' selected' : ''}>${esc(l)}</option>`).join('')}</select></label>`;
    const sizeF = `<label class="f"><span>Text size</span><input type="range" min="1" max="${e.type === 'prices' ? 15 : 40}" step=".1" data-p="size" value="${e.size}"></label>`;
    const weightF = `<label class="f"><span>Weight</span><select data-p="weight">${[[400, 'Regular'], [600, 'Semi-bold'], [700, 'Bold'], [800, 'Extra bold']].map(([k, l]) => `<option value="${k}"${+e.weight === k ? ' selected' : ''}>${l}</option>`).join('')}</select></label>`;
    let body = '';
    if (e.type === 'text') body = `<label class="f"><span>Text</span><textarea data-p="text" rows="4">${esc(e.text)}</textarea></label>${fontSel}${sizeF}<div class="g2">${weightF}
        <label class="f"><span>Align</span><select data-p="align">${['left', 'center', 'right'].map(k => `<option${e.align === k ? ' selected' : ''}>${k}</option>`).join('')}</select></label></div>
        <label class="f"><span>Up / down in its box</span><select data-p="valign">${['top', 'middle', 'bottom'].map(k => `<option${(e.valign || 'middle') === k ? ' selected' : ''}>${k}</option>`).join('')}</select></label>
        ${colorField('color', 'Colour', e.color)}${colorField('fill', 'Box colour', e.fill, true)}<label class="ck small"><input type="checkbox" data-p="shadow"${e.shadow ? ' checked' : ''}> Shadow (for text on pictures)</label>`;
    else if (e.type === 'prices') body = `<div class="dgdrows">${(e.rows || []).map((r, i) => `<div class="dgdrow2"><input type="text" data-row="${i}" data-rk="name" value="${esc(r.name)}" placeholder="Item"><input type="text" data-row="${i}" data-rk="price" value="${esc(r.price)}" placeholder="₹" style="width:70px"><button type="button" class="btn sm" data-rowrm="${i}">✕</button><input type="text" data-row="${i}" data-rk="note" value="${esc(r.note)}" placeholder="Note (optional)" class="dgdnote"></div>`).join('')}</div>
        <button type="button" class="btn sm" id="dsRowAdd">+ Add a line</button>${fontSel}${sizeF}${weightF}${colorField('color', 'Text colour', e.color)}${colorField('accent', 'Price colour', e.accent)}${colorField('fill', 'Box colour', e.fill, true)}`;
    else if (e.type === 'image') body = `<div class="row" style="gap:6px"><button type="button" class="btn sm pri" id="dsPic">${e.src ? 'Change picture…' : 'Choose picture…'}</button></div>
        <label class="f"><span>Fit</span><select data-p="fit"><option value="cover"${e.fit !== 'contain' ? ' selected' : ''}>Fill the box (crop)</option><option value="contain"${e.fit === 'contain' ? ' selected' : ''}>Whole picture</option></select></label>`;
    else if (e.type === 'logo') body = `<p class="muted small">Shows the brand kit's logo${DG.brand?.logo ? '' : ' (none chosen yet)'}.</p><button type="button" class="btn sm" id="dsBk2">Brand kit…</button>`;
    else if (e.type === 'qr') body = `<label class="f"><span>Link or text in the code</span><input type="text" data-p="url" value="${esc(e.url)}" placeholder="https://…"></label>${colorField('color', 'Code colour', e.color || '#000000')}${colorField('fill', 'Background', e.fill || '#ffffff')}`;
    else if (e.type === 'shape') body = colorField('fill', 'Colour', e.fill || e.color);
    P.innerHTML = `<h3>${esc(KIND[e.type])}</h3>${body}
      ${e.type !== 'qr' ? `<label class="f"><span>Rounded corners</span><input type="range" min="0" max="20" step=".5" data-p="radius" value="${e.radius || 0}"></label>` : ''}
      <label class="f"><span>Opacity</span><input type="range" min="10" max="100" data-p="opacity" value="${e.opacity ?? 100}"></label>
      <div class="dgxywh">${[['x', 'Left'], ['y', 'Top'], ['w', 'Width'], ['h', 'Height']].map(([k, t]) => `<label>${t} %<input type="number" step=".5" data-p="${k}" value="${e[k]}"></label>`).join('')}</div>
      <div class="row" style="gap:4px;flex-wrap:wrap"><button type="button" class="btn sm" data-act="front">To front</button><button type="button" class="btn sm" data-act="back">To back</button><button type="button" class="btn sm" data-act="dup">Duplicate</button><button type="button" class="btn sm" data-act="center">Centre</button><button type="button" class="btn sm dan" data-act="rm">Delete</button></div>`;
    P.querySelectorAll('[data-p]').forEach(f => { const k = f.dataset.p; f.onfocus = () => snap();
      f.oninput = f.onchange = () => { e[k] = f.type === 'checkbox' ? f.checked : f.type === 'number' || f.type === 'range' || k === 'weight' ? +f.value : f.value; draw(); }; });
    P.querySelectorAll('[data-cset]').forEach(b => b.onclick = () => { snap(); e[b.dataset.cset] = b.dataset.c; draw(); props(); });
    P.querySelectorAll('[data-cnone]').forEach(b => b.onclick = () => { snap(); e[b.dataset.cnone] = ''; draw(); props(); });
    P.querySelectorAll('[data-row]').forEach(f => { f.onfocus = () => snap(); f.oninput = () => { e.rows[+f.dataset.row][f.dataset.rk] = f.value; draw(); }; });
    P.querySelectorAll('[data-rowrm]').forEach(b => b.onclick = () => { snap(); e.rows.splice(+b.dataset.rowrm, 1); draw(); props(); });
    if ($o('#dsRowAdd')) $o('#dsRowAdd').onclick = () => { snap(); e.rows.push({ name: 'New item', price: '₹0', note: '' }); draw(); props(); };
    if ($o('#dsPic')) $o('#dsPic').onclick = () => dgPickImage(id => { snap(); e.src = id; draw(); props(); });
    if ($o('#dsBk2')) $o('#dsBk2').onclick = () => dgBrandKit(() => { draw(); props(); });
    P.querySelectorAll('[data-act]').forEach(b => b.onclick = () => { snap(); const a = b.dataset.act, i = d.els.indexOf(e);
      if (a === 'rm') { d.els.splice(i, 1); sel = null; }
      else if (a === 'front') d.els.push(d.els.splice(i, 1)[0]);
      else if (a === 'back') d.els.unshift(d.els.splice(i, 1)[0]);
      else if (a === 'dup') { const c = { ...JSON.parse(JSON.stringify(e)), id: HSDesign.newId(), x: e.x + 2, y: e.y + 2 }; d.els.push(c); sel = c.id; }
      else if (a === 'center') e.x = Math.round((100 - e.w) / 2 * 4) / 4;
      draw(); props(); });
  };
  $$o('[data-add]').forEach(b => b.onclick = () => { snap(); const k = b.dataset.add, [P0, S0, A0, K0, L0] = brandCols(), dark = /^#(0|1|2)/.test(d.bg);
    const fg = dark ? L0 : K0, port = d.h > d.w, id = HSDesign.newId();
    const base = { id, x: 10, y: 10, w: 40, h: 12, radius: 0, opacity: 100, font: 'brand' };
    const e = { text: { ...base, type: 'text', text: 'Your text here', size: 5, weight: 400, color: fg, align: 'left' }, heading: { ...base, type: 'text', text: 'Heading', w: 60, h: 14, size: 10, weight: 800, color: fg },
      prices: { ...base, type: 'prices', w: 45, h: 40, size: 4.5, weight: 600, color: fg, accent: A0, rows: [{ name: 'Item one', price: '₹100', note: '' }, { name: 'Item two', price: '₹150', note: '' }] },
      image: { ...base, type: 'image', w: port ? 60 : 30, h: port ? 25 : 40, fit: 'cover' }, logo: { ...base, type: 'logo', w: port ? 25 : 14, h: port ? 8 : 14 },
      qr: { ...base, type: 'qr', w: port ? 20 : 12, h: (port ? 20 : 12) * d.w / d.h, url: 'https://', color: '#000000', fill: '#ffffff' }, shape: { ...base, type: 'shape', w: 30, h: 20, fill: P0 } }[k];
    d.els.push(e); sel = id; draw(); props(); });
  $o('#dsSz').onchange = e => { snap(); [d.w, d.h] = e.target.value.split('x').map(Number); draw(); };
  $o('#dsBg').oninput = e => { d.bg = e.target.value; draw(); }; $o('#dsBg').onfocus = snap;
  $o('#dsBgP').onclick = () => dgPickImage(id => { snap(); d.bgSrc = id; draw(); }, 'Background picture');
  $o('#dsBk').onclick = () => dgBrandKit(() => { draw(); props(); });
  $o('#dsTr').onchange = async e => { const lang = e.target.value; if (!lang) return; e.target.disabled = true; const bk = JSON.stringify(d);
    try { snap(); await dgAiTranslate(d, lang); draw(); props(); toast('Translated: check the words before publishing', 'info'); } catch (er) { Object.assign(d, JSON.parse(bk)); fail(er); }
    e.target.value = ''; e.target.disabled = false; };
  const undo = () => { if (!hist.length) return; fut.push(JSON.stringify(d)); Object.assign(d, JSON.parse(hist.pop())); if (!d.els.some(e => e.id === sel)) sel = null; draw(); props(); };
  const redo = () => { if (!fut.length) return; hist.push(JSON.stringify(d)); Object.assign(d, JSON.parse(fut.pop())); draw(); props(); };
  $o('#dsUndo').onclick = undo; $o('#dsRedo').onclick = redo;
  const close = () => { document.removeEventListener('keydown', key); removeEventListener('resize', draw); if (R) R.stop(); ov.remove(); };
  const key = ev => { if (!document.body.contains(ov) || document.querySelector('.dgover:not(.dgdesov)')) return; const typing = ev.target.closest('input,textarea,select');
    if ((ev.ctrlKey || ev.metaKey) && ev.key.toLowerCase() === 'z' && !typing) { ev.preventDefault(); ev.shiftKey ? redo() : undo(); return; }
    const e = cur(); if (!e || typing) return;
    if (ev.key === 'Delete' || ev.key === 'Backspace') { ev.preventDefault(); snap(); d.els = d.els.filter(x => x !== e); sel = null; draw(); props(); return; }
    const st = ev.shiftKey ? 2 : .5, mv = { ArrowLeft: [-st, 0], ArrowRight: [st, 0], ArrowUp: [0, -st], ArrowDown: [0, st] }[ev.key];
    if (mv) { ev.preventDefault(); snap(); e.x += mv[0]; e.y += mv[1]; draw(); props(); } };
  document.addEventListener('keydown', key); addEventListener('resize', draw);
  $o('#dsCancel').onclick = () => { if (hist.length && !confirm('Close the designer without keeping the changes?')) return; close(); };
  // 13 Dec 2026: the content check. Done checks first; problems are listed, each opens its block.
  const showCheck = (issues, spell, onAnyway) => {
    const sp = spell ? (spell.model ? (spell.issues.length ? `<h3 style="margin:12px 0 4px">Spelling</h3><ul class="dgchk">${spell.issues.map(x => `<li class="warn">✎ “${esc(x.text)}” → <b>${esc(x.fix)}</b>${x.why ? ` <span class="muted small">(${esc(x.why)})</span>` : ''} <button type="button" class="btn sm" data-fix="${esc(x.text)}" data-to="${esc(x.fix)}">Use it</button></li>`).join('')}</ul>` : '<p class="dgchkok">✓ No spelling mistakes found.</p>')
      : `<p class="muted small">Spelling is checked by the Private AI when its model runs${spell.error ? ' (' + esc(spell.error) + ')' : ''}.</p>`) : '';
    const ov = dgOverlay(`<div class="modal"><h2>${onAnyway ? 'Before it goes to the screens' : 'Check'}</h2>${dgCheckList(issues)}${sp}
      <div class="acts">${onAnyway ? '<button type="button" class="btn" id="ckAny">Done anyway</button><button type="button" class="btn pri" data-close>Go back and fix</button>' : '<button type="button" class="btn pri" data-close>Close</button>'}</div></div>`);
    ov.querySelector('[data-close]').onclick = () => ov.remove();
    if (onAnyway) ov.querySelector('#ckAny').onclick = () => { ov.remove(); onAnyway(); };
    ov.querySelectorAll('[data-chk]').forEach(li => li.onclick = () => { ov.remove(); sel = li.dataset.chk; draw(); props(); });
    ov.querySelectorAll('[data-fix]').forEach(b => b.onclick = () => { snap(); d.els.forEach(e => { if (e.type === 'text' && e.text) e.text = e.text.split(b.dataset.fix).join(b.dataset.to); (e.rows || []).forEach(r => { ['name', 'note'].forEach(k => { if (r[k]) r[k] = r[k].split(b.dataset.fix).join(b.dataset.to); }); }); }); b.closest('li').remove(); draw(); props(); });
  };
  $o('#dsChk').onclick = async () => { const b = $o('#dsChk'); b.disabled = true; b.textContent = 'Checking…'; try { const [i, sp] = await Promise.all([dgCheckDesign(d, 0), dgCheckSpelling(d)]); showCheck(i, sp); } finally { b.disabled = false; b.textContent = '✓ Check'; } };
  const finish = () => { d.name = $o('#dsN').value.trim() || d.name || 'Designed slide'; close(); done(d); };
  $o('#dsDone').onclick = async () => { const issues = await dgCheckDesign(d, 0); if (!issues.length) return finish(); showCheck(issues, null, finish); };
  requestAnimationFrame(() => { draw(); props(); });
}
// 13 Dec 2026, Sign Pro 3 part 3: content on a USB stick, for screens with no network (Android player). A zip with
// the folder hipersign-signage: copy the folder to the stick, plug it into the box; it copies and plays it.
function dgUsb(pid) {
  const ov = dgOverlay(`<div class="modal"><h2>💾 Content on a USB stick</h2>
    <p class="muted small" style="margin-top:0">For screens with no network: the HS-Media Box (Sign Pro player app) copies the content from the stick and plays it from its own storage. To change it, make a new stick.</p>
    <label class="ck"><input type="radio" name="usM" value="c" checked> Play this:</label>
    <div class="g2" style="margin:4px 0 8px 24px"><select id="usC">${dgContentOpts('', 'Choose…')}</select><select id="usO"><option value="landscape">Landscape screen</option><option value="portrait">Portrait screen</option><option value="portrait-left">Portrait (turned left)</option></select></div>
    <label class="ck"><input type="radio" name="usM" value="p"> Everything one screen plays (its schedule too):</label>
    <div style="margin:4px 0 8px 24px"><select id="usP">${DG.players.map(p => `<option value="${esc(p.id)}"${p.id === pid ? ' selected' : ''}>${esc(p.name)}</option>`).join('')}</select></div>
    <ol class="small" style="margin:6px 0;padding-left:20px;line-height:1.5"><li>Download the zip and open it.</li><li>Copy the folder <b>hipersign-signage</b> to the top of a USB stick (FAT32 or exFAT).</li><li>Plug the stick into the box. It copies the content and plays it; then the stick can be taken out. On newer Android boxes choose the folder once from the player's setup (MENU key).</li></ol>
    <p class="err" id="usE"></p>
    <div class="acts"><button type="button" class="btn" data-close>Close</button><button type="button" class="btn pri" id="usGo">Download the zip</button></div></div>`);
  const q = x => ov.querySelector(x);
  if (pid) ov.querySelector('[name=usM][value=p]').checked = true;
  q('[data-close]').onclick = () => ov.remove();
  q('#usGo').onclick = () => {
    const byP = ov.querySelector('[name=usM][value=p]').checked;
    if (!byP && !q('#usC').value) return q('#usE').textContent = 'Choose what the screens play.';
    const url = '/api/ds/usb?' + (byP ? 'player=' + encodeURIComponent(q('#usP').value) : 'content=' + encodeURIComponent(q('#usC').value) + '&orientation=' + q('#usO').value);
    const a = document.createElement('a'); a.href = url; a.download = 'hipersign-signage-usb.zip'; document.body.appendChild(a); a.click(); a.remove();
    toast('Making the zip: large videos take a moment', 'info');
  };
}

// 13 Dec 2026, Sign Pro 3 part 1: screens in step. Choose separate screens, how they hang (columns × rows) and which
// screen is where; they get one sync name and their place, and play the same content: one picture spread across them
// (a menu wall of 3 TVs), or the same items at the same moment on each ("Each shows the whole picture").
// 18 Dec 2026 (Adipoly): a third way, "moving across" (a picture on screen 1 goes to screen 2, then 3); stretch or fill
// one picture across the whole wall; a timing nudge per screen; and it opens with the screens chosen in the list.
function dgSyncWall(pre) {
  const P = DG.players.slice().sort((a, b) => a.name.localeCompare(b.name));
  if (P.length < 2) return toast('Add at least two screens first', 'err');
  const names = [...new Set(P.map(x => x.sync).filter(Boolean))];
  let name = names[0] || 'Wall 1', cols = 3, rows = 1, bezel = 0, spread = true, cells = {}, mode = '1', wfit = '', nudge = {};
  const load = nm => { const m = P.filter(x => x.sync === nm); cells = {}; nudge = {}; m.forEach(x => { if (x.nudge) nudge[x.id] = x.nudge; }); spread = m.some(x => x.span); mode = m.some(x => x.chase >= 0) ? '2' : spread ? '1' : '0'; wfit = (m.find(x => x.span) || { span: {} }).span.fit || ''; if (m.length) { const s0 = m.find(x => x.span); if (s0) { cols = s0.span.cols; rows = s0.span.rows; bezel = s0.span.bezel || 0; } else { cols = m.length; rows = 1; } m.forEach((x, i) => { const k = x.span ? `${x.span.col},${x.span.row}` : `${i % cols + 1},${Math.floor(i / cols) + 1}`; cells[k] = x.id; }); } };
  load(name);
  if (pre && pre.length >= 2) { const used = new Set(names); name = 'Wall ' + (names.length + 1); while (used.has(name)) name += '+'; cells = {}; nudge = {}; cols = pre.length; rows = 1; mode = '1'; spread = true; pre.forEach((id, i) => { cells[`${i + 1},1`] = id; }); }
  const ov = dgOverlay(`<div class="modal wide"><h2>▦ Screens in step</h2>
    <div class="g2"><label class="f"><span>Name</span><input type="text" id="swN" maxlength="40" list="swNl" value="${esc(name)}"><datalist id="swNl">${names.map(x => `<option value="${esc(x)}">`).join('')}</datalist></label>
      <div class="f"><span>How they hang</span><div class="row" style="gap:6px;align-items:center"><input type="number" id="swC" min="1" max="8" style="width:64px"> columns × <input type="number" id="swR" min="1" max="8" style="width:64px"> rows</div></div></div>
    <div class="row" style="gap:16px;flex-wrap:wrap;margin:4px 0 8px"><label class="ck"><input type="radio" name="swM" value="1"> One picture across all of them</label><label class="ck"><input type="radio" name="swM" value="0"> Each shows the whole picture, in step</label><label class="ck"><input type="radio" name="swM" value="2"> Moving across: screen 1, then 2, then 3…</label>
      <label class="f" id="swBz" style="margin:0"><span>Gap between pictures (bezel, % of a screen's width)</span><input type="number" id="swB" min="0" max="20" step="0.1" style="width:90px"></label>
      <label class="f" id="swFz" style="margin:0"><span>Pictures and videos on the wall</span><select id="swF"><option value="">As each item is set</option><option value="stretch">Stretch to use the whole wall</option><option value="cover">Fill the whole wall (edges may be cut)</option></select></label></div>
    <div id="swG" class="swgrid"></div>
    <label class="f"><span>They play</span><select id="swD"><option value="">(keep what each screen plays)</option>${DG.playlists.map(x => `<option value="playlist:${esc(x.id)}">Playlist: ${esc(x.name)}</option>`).join('')}${DG.layouts.map(x => `<option value="layout:${esc(x.id)}">Layout: ${esc(x.name)}</option>`).join('')}</select></label>
    <p class="muted small">For one picture across them, make the content in the whole wall's shape: 3 landscape TVs side by side = 48:9 (5760×1080). Screens must show the same playlist; their clocks are matched to the controller to a few milliseconds.</p>
    <p class="err" id="swE"></p>
    <div class="acts">${names.length ? '<button type="button" class="btn dan" id="swX" style="margin-right:auto">Stop playing in step</button>' : ''}<button type="button" class="btn" data-close>Cancel</button><button type="button" class="btn pri" id="swOk">Save</button></div></div>`);
  const q = x => ov.querySelector(x);
  const grid = () => {
    q('#swC').value = cols; q('#swR').value = rows; q('#swB').value = bezel; q('#swBz').style.display = q('#swFz').style.display = spread ? '' : 'none'; q('#swF').value = wfit;
    ov.querySelectorAll('[name=swM]').forEach(r => r.checked = r.value === mode);
    let h = `<div style="display:grid;grid-template-columns:repeat(${cols},minmax(0,1fr));gap:8px">`;
    for (let r = 1; r <= rows; r++) for (let c = 1; c <= cols; c++) { const k = `${c},${r}`; h += `<label class="swcell"><span class="muted small">${spread ? `Column ${c}, row ${r}` : mode === '2' ? 'Screen ' + ((r - 1) * cols + c) + (((r - 1) * cols + c) === 1 ? ' (first)' : '') : 'Screen ' + ((r - 1) * cols + c)}</span><select data-cell="${k}"><option value="">(none)</option>${P.map(x => `<option value="${esc(x.id)}"${cells[k] === x.id ? ' selected' : ''}>${esc(x.name)}${x.online ? '' : ' (offline)'}</option>`).join('')}</select></label>`; }
    // 18 Dec 2026: a timing nudge for each chosen screen (ms; + plays later), for one that looks early or late.
    h += '</div>' + (Object.keys(cells).length ? `<div class="row small" style="gap:10px;flex-wrap:wrap;margin-top:8px;align-items:center"><span class="muted">Timing nudge (ms, + = later):</span>${Object.values(cells).map(id => { const x = P.find(y => y.id === id); return x ? `<label class="row" style="gap:4px;align-items:center">${esc(x.name)} <input type="number" data-nudge="${esc(id)}" min="-3000" max="3000" step="10" value="${nudge[id] || 0}" style="width:80px"></label>` : ''; }).join('')}</div>` : '');
    q('#swG').innerHTML = h + '</div>';
    ov.querySelectorAll('[data-nudge]').forEach(i => i.onchange = () => { nudge[i.dataset.nudge] = Math.max(-3000, Math.min(3000, +i.value || 0)); });
    ov.querySelectorAll('[data-cell]').forEach(sel => sel.onchange = () => { Object.keys(cells).forEach(k => { if (cells[k] === sel.value && k !== sel.dataset.cell) delete cells[k]; }); if (sel.value) cells[sel.dataset.cell] = sel.value; else delete cells[sel.dataset.cell]; grid(); });
  };
  grid();
  q('#swN').onchange = () => { const v = q('#swN').value.trim(); if (names.includes(v)) { name = v; load(v); grid(); } };
  q('#swC').onchange = () => { cols = Math.max(1, Math.min(8, +q('#swC').value || 1)); grid(); };
  q('#swR').onchange = () => { rows = Math.max(1, Math.min(8, +q('#swR').value || 1)); grid(); };
  q('#swB').onchange = () => { bezel = Math.max(0, Math.min(20, +q('#swB').value || 0)); };
  ov.querySelectorAll('[name=swM]').forEach(r => r.onchange = () => { if (r.checked) { mode = r.value; spread = mode === '1'; } grid(); });
  q('#swF').onchange = () => { wfit = q('#swF').value; };
  q('[data-close]').onclick = () => ov.remove();
  const members = nm => P.filter(x => x.sync === nm);
  if (q('#swX')) q('#swX').onclick = async () => { const nm = q('#swN').value.trim(); try { for (const x of members(nm)) await api('PUT', '/api/ds/players/' + x.id, { sync: '', span: null, chase: -1, nudge: 0 }); toast('Stopped: they play on their own again'); ov.remove(); dgLoad(); } catch (e) { fail(e); } };
  q('#swOk').onclick = async () => {
    const nm = q('#swN').value.trim(), chosen = Object.entries(cells).filter(([k]) => { const [c, r] = k.split(',').map(Number); return c <= cols && r <= rows; });
    if (!nm) return q('#swE').textContent = 'Name the screens in step.';
    if (chosen.length < 2) return q('#swE').textContent = 'Choose at least two screens.';
    const content = q('#swD').value;
    try {
      for (const x of members(nm)) if (!chosen.some(([, id]) => id === x.id)) await api('PUT', '/api/ds/players/' + x.id, { sync: '', span: null, chase: -1, nudge: 0 });
      for (const [k, id] of chosen) { const [c, r] = k.split(',').map(Number);
        const body = { sync: nm, span: spread ? { cols, rows, col: c, row: r, bezel, fit: wfit } : null, chase: mode === '2' ? (r - 1) * cols + c - 1 : -1, nudge: nudge[id] || 0 }; if (content) body.default = content;
        await api('PUT', '/api/ds/players/' + id, body); }
      toast(`${chosen.length} screens play in step`); ov.remove(); dgLoad();
    } catch (e) { q('#swE').textContent = e.message; }
  };
}

// 13 Dec 2026, Sign Pro 2d part 3: smart content. A rule on a playlist item: the screen plays it only while the rule
// holds (the weather where the screens are, the temperature, a time of day, a counter such as the queue, the people
// watching that screen). Simple rules anyone can read, not a black box. In every plan since 18 Dec 2026; only audience rules need the Private AI add-on.
const DG_SKY = { rain: 'raining', clear: 'clear / sunny', cloudy: 'cloudy', storm: 'a thunderstorm', fog: 'foggy', snow: 'snowing' };
const DG_WD = ['Sun', 'Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat'];
function dgWhenText(w) {
  if (!w) return 'Always';
  const one = w => {
    const op = w.op === 'below' ? 'below' : 'above', sym = w.op === 'below' ? '<' : '>';
    const tx = w.op === 'isnot' ? ` is not "${w.text}"` : w.op === 'is' ? ` is "${w.text}"` : null;
    return { weather: `${DG_SKY[w.is] || w.is}`, temp: `${op} ${w.value}°C`, aqi: `air quality ${sym} ${w.value}`, counter: tx ? w.name + tx : `${w.name} ${sym} ${w.value}`,
      sheet: tx ? `cell ${w.cell}${tx}` : `cell ${w.cell} ${sym} ${w.value}`,
      audience: w.op !== 'below' && !w.value ? 'people watch' : `${op === 'above' ? 'more' : 'fewer'} than ${w.value} watch`,
      time: `${w.from}–${w.to}${w.days && w.days.length && w.days.length < 7 ? ' ' + w.days.map(d => DG_WD[d]).join(',') : ''}` }[w.kind] || 'rule';
  };
  const t = [w].concat(w.also || []).map(one).join(' and ');
  return w.kind === 'time' && !(w.also || []).length ? t : 'When ' + t;
}
// 18 Dec 2026 (R3): rules ("show this when…") can wait for air quality, a word in a value set by a sensor or webhook,
// a cell of a published sheet, and combine up to four conditions (all must hold).
const DG_RULES = [['weather', 'The weather is…'], ['temp', 'The temperature is…'], ['aqi', 'The air quality is…'], ['time', 'The time is…'], ['counter', 'A counter or value (queue, sensor, webhook) is…'], ['sheet', 'A cell of a Google Sheet is…'], ['audience', 'People are watching this screen (Private AI add-on)']];
async function dgWhenEdit(w0, cb) {
  let st = { allowed: true }, pl = { place: {} }, hook = { url: '' };
  try { [st, pl, hook] = await Promise.all([api('GET', '/api/ds/ai'), api('GET', '/api/ds/place'), api('GET', '/api/ds/hook').catch(() => ({ url: '' }))]); } catch (e) { }
  const counters = Object.keys(DG.counters || {});
  const conds = w0 ? [w0].concat(w0.also || []).map(x => Object.assign({}, x, { also: undefined })) : [{ kind: '' }];
  const ov = dgOverlay(`<div class="modal" style="max-width:640px;max-height:92vh;overflow:auto"><h2>⚡ Play this item only when…</h2>
    ${st.allowed ? '' : `<div class="note">Rules are in every plan. Only "People are watching" needs the Private AI add-on (the camera counter): without it, that part of a rule is left out.</div>`}
    <div id="wnL"></div><div class="row"><button type="button" class="btn sm" id="wnAdd">+ And also…</button></div><p class="err" id="wnE"></p>
    <div class="acts"><button type="button" class="btn" data-close>Cancel</button><button type="button" class="btn pri" id="wnOk">Done</button></div></div>`);
  const q = x => ov.querySelector(x);
  const placeRow = () => `<div class="f" style="margin-top:8px"><span>Where the screens are</span><div class="row" style="gap:6px;align-items:center;flex-wrap:wrap"><b class="wnPl">${esc(pl.place && pl.place.name ? pl.place.name : 'Not set')}</b><input type="text" class="wnQ" placeholder="City" style="width:160px"><button type="button" class="btn sm wnQb">Find</button></div><div class="wnQr row" style="gap:4px;flex-wrap:wrap;margin-top:4px"></div><div class="wnNow muted small"></div></div>`;
  const opSel = (w, opts) => `<select class="wnO" style="width:auto">${opts.map(([v, l]) => `<option value="${v}"${(w.op || 'above') === v ? ' selected' : ''}>${l}</option>`).join('')}</select>`;
  const numOrText = (w, dv) => `${opSel(w, [['above', 'above'], ['below', 'below'], ['is', 'is'], ['isnot', 'is not']])}<input type="number" class="wnV" value="${w.value ?? dv}" style="width:90px"${w.op === 'is' || w.op === 'isnot' ? ' hidden' : ''}><input type="text" class="wnT" value="${esc(w.text || '')}" placeholder="word, e.g. Open" style="width:140px"${w.op === 'is' || w.op === 'isnot' ? '' : ' hidden'}>`;
  function fields(box, w) {
    const k = box.querySelector('.wnK').value, F = box.querySelector('.wnF'); let h = '';
    if (k === 'weather') h = `<label class="f"><span>The sky is</span><select class="wnI">${Object.entries(DG_SKY).map(([x, l]) => `<option value="${x}"${w.is === x ? ' selected' : ''}>${l[0].toUpperCase() + l.slice(1)}</option>`).join('')}</select></label>${placeRow()}<p class="muted small">E.g. umbrellas and hot soup when it rains, cold drinks when it is sunny.</p>`;
    if (k === 'temp') h = `<div class="f"><span>Temperature</span><div class="row" style="gap:6px;align-items:center">${opSel(w, [['above', 'above'], ['below', 'below']])}<input type="number" class="wnV" value="${w.kind === 'temp' ? w.value : 30}" style="width:90px"> °C</div></div>${placeRow()}`;
    if (k === 'aqi') h = `<div class="f"><span>Air quality (US AQI: 0–50 good, 101–150 unhealthy for some, over 150 unhealthy)</span><div class="row" style="gap:6px;align-items:center">${opSel(w, [['above', 'above'], ['below', 'below']])}<input type="number" class="wnV" min="0" max="500" value="${w.kind === 'aqi' ? w.value : 100}" style="width:90px"></div></div>${placeRow()}<p class="muted small">E.g. "Masks at the counter" or the indoor offer when the air is bad.</p>`;
    if (k === 'time') h = `<div class="g2"><label class="f"><span>From</span><input type="time" class="wnFr" value="${esc(w.from || '07:00')}"></label><label class="f"><span>Until</span><input type="time" class="wnTo" value="${esc(w.to || '11:00')}"></label></div>
      <div class="f"><span>Days</span><div class="row" style="gap:6px;flex-wrap:wrap">${[1, 2, 3, 4, 5, 6, 0].map(d => `<label class="ck small"><input type="checkbox" class="wnD" value="${d}"${!(w.days || []).length || w.days.includes(d) ? ' checked' : ''}> ${DG_WD[d]}</label>`).join('')}</div></div><p class="muted small">E.g. the breakfast menu 07:00–11:00. Over midnight works (22:00–02:00).</p>`;
    if (k === 'counter') h = `<div class="f"><span>Counter or value</span><div class="row" style="gap:6px;align-items:center;flex-wrap:wrap"><input type="text" class="wnN" list="wnNl" value="${esc(w.name || counters[0] || 'Queue')}" style="width:160px"><datalist id="wnNl">${counters.map(c => `<option value="${esc(c)}">`).join('')}</datalist>${numOrText(w, 10)}</div></div>
      <p class="muted small">Set by the token machine, the till, a sensor or a button: API or Telnet <code>COUNTER Queue SET 12</code>${hook.url ? `, or this webhook (IFTTT, Zapier, Power Automate, a sensor): <code>${esc(hook.url)}<b>Queue</b>?value=12</code>` : ''}${can(3) ? ` <button type="button" class="btn sm wnHook">${hook.url ? 'New webhook address' : 'Make a webhook address'}</button>` : ''}</p>`;
    if (k === 'sheet') h = `<label class="f"><span>Google Sheet link (shared with "Anyone with the link", or published to the web)</span><input type="url" class="wnU" value="${esc(w.url || '')}" placeholder="https://docs.google.com/spreadsheets/d/…"></label>
      <div class="f"><span>Cell</span><div class="row" style="gap:6px;align-items:center;flex-wrap:wrap"><input type="text" class="wnC" value="${esc(w.cell || 'B2')}" maxlength="4" style="width:70px;text-transform:uppercase">${numOrText(w, 0)}</div></div>
      <p class="muted small">Read every 2 minutes. E.g. show "Sold out" when B2 is "0", the sale banner when the stock in C5 is above 100.</p>`;
    if (k === 'audience') h = `<div class="f"><span>People watching</span><div class="row" style="gap:6px;align-items:center">${opSel(w, [['above', 'more than'], ['below', 'fewer than']])}<input type="number" class="wnV" min="0" value="${w.kind === 'audience' ? w.value : 0}" style="width:90px"></div></div><p class="muted small">Needs the audience counter (a camera at the screen). More than 0 = someone is looking: play the advert then, the menu otherwise.</p>`;
    F.innerHTML = h;
    const o = F.querySelector('.wnO'); if (o && F.querySelector('.wnT')) o.onchange = () => { const t = o.value === 'is' || o.value === 'isnot'; F.querySelector('.wnV').hidden = t; F.querySelector('.wnT').hidden = !t; };
    const hb = F.querySelector('.wnHook'); if (hb) hb.onclick = async () => { if (hook.url && !confirm('Make a new webhook address? The old address stops working.')) return; try { hook = await api('POST', '/api/ds/hook'); fields(box, w); } catch (e) { fail(e); } };
    const qb = F.querySelector('.wnQb');
    if (qb) {
      const now = async () => { try { const f = await api('GET', '/api/ds/facts'); F.querySelector('.wnNow').textContent = f.weather ? `Now there: ${DG_SKY[f.weather.sky] || f.weather.sky}, ${Math.round(f.weather.tempC)}°C` : ''; } catch (e) { } };
      const go = async () => { const qr = F.querySelector('.wnQr'); qr.innerHTML = '<span class="muted small">Searching…</span>'; try { const r = await api('GET', '/api/ds/geocode?q=' + encodeURIComponent(F.querySelector('.wnQ').value));
        qr.innerHTML = r.length ? r.map((x, i) => `<button type="button" class="chip" data-g="${i}">${esc([x.name, x.region, x.country].filter(Boolean).join(', '))}</button>`).join('') : '<span class="muted small">Nothing found</span>';
        qr.querySelectorAll('[data-g]').forEach(b => b.onclick = async () => { const x = r[+b.dataset.g]; try { pl = await api('PUT', '/api/ds/place', { name: x.name, lat: x.lat, lon: x.lon }); ov.querySelectorAll('.wnPl').forEach(e => e.textContent = x.name); qr.innerHTML = ''; now(); } catch (e) { fail(e); } }); }
        catch (e) { qr.innerHTML = `<span class="small" style="color:var(--bad)">${esc(e.message)}</span>`; } };
      qb.onclick = go; F.querySelector('.wnQ').onkeydown = e => { if (e.key === 'Enter') { e.preventDefault(); go(); } };
      if (pl.place && pl.place.name) now();
    }
  }
  function draw() {
    const L = q('#wnL'); L.innerHTML = conds.map((w, i) => `<div class="wncond" data-i="${i}">${i ? '<div class="wnand">and</div>' : ''}<div class="row" style="gap:6px;align-items:end"><label class="f" style="flex:1"><span>${i ? 'Also' : 'Rule'}</span><select class="wnK">${(i ? [] : [['', 'Always (no rule)']]).concat(DG_RULES).map(([k, l]) => `<option value="${k}"${w.kind === k ? ' selected' : ''}>${l}</option>`).join('')}</select></label>${i ? '<button type="button" class="btn sm wnDel" aria-label="Remove this condition">✕</button>' : ''}</div><div class="wnF"></div></div>`).join('');
    L.querySelectorAll('.wncond').forEach(box => { const i = +box.dataset.i; box.querySelector('.wnK').onchange = () => { conds[i] = read(box) || { kind: box.querySelector('.wnK').value }; conds[i].kind = box.querySelector('.wnK').value; fields(box, conds[i]); q('#wnAdd').hidden = !conds[0].kind || conds.length >= 4; }; fields(box, conds[i]);
      const d = box.querySelector('.wnDel'); if (d) d.onclick = () => { sync(); conds.splice(i, 1); draw(); }; });
    q('#wnAdd').hidden = !conds[0].kind || conds.length >= 4;
  }
  // One condition from its box; a string is a message for the person.
  function read(box) {
    const k = box.querySelector('.wnK').value; if (!k) return null;
    const g = c => box.querySelector(c), r = { kind: k }, v = g('.wnV'), o = g('.wnO');
    if (k === 'weather') r.is = g('.wnI').value;
    if (o) r.op = o.value;
    if (r.op === 'is' || r.op === 'isnot') { r.text = g('.wnT').value.trim(); if (!r.text && r.op === 'is') return 'Type the word to look for.'; }
    else if (v) { r.value = +v.value; if (v.value === '' || !isFinite(r.value)) return 'Type a number.'; }
    if (k === 'counter') { r.name = g('.wnN').value.trim(); if (!r.name) return 'Name the counter or value.'; }
    if (k === 'sheet') { r.url = g('.wnU').value.trim(); r.cell = g('.wnC').value.trim().toUpperCase(); if (!/^https?:\/\//.test(r.url)) return 'Paste the Google Sheet link.'; if (!/^[A-L][1-9]\d{0,2}$/.test(r.cell)) return 'Type the cell, for example B2.'; }
    if (k === 'time') { r.from = g('.wnFr').value; r.to = g('.wnTo').value; if (!r.from || !r.to || r.from === r.to) return 'Choose from and until (different times).'; const ds = [...box.querySelectorAll('.wnD')].filter(x => x.checked).map(x => +x.value); if (!ds.length) return 'Choose at least one day.'; r.days = ds.length === 7 ? [] : ds; }
    if ((k === 'weather' || k === 'temp' || k === 'aqi') && !(pl.place && (pl.place.lat || pl.place.lon))) return 'Choose where the screens are (find the city).';
    return r;
  }
  function sync() { q('#wnL').querySelectorAll('.wncond').forEach(box => { const r = read(box); if (r && typeof r === 'object') conds[+box.dataset.i] = r; }); }
  q('#wnAdd').onclick = () => { sync(); conds.push({ kind: 'time' }); draw(); };
  draw();
  q('[data-close]').onclick = () => ov.remove();
  q('#wnOk').onclick = () => {
    const out = []; for (const box of q('#wnL').querySelectorAll('.wncond')) { const r = read(box); if (typeof r === 'string') return q('#wnE').textContent = r; if (r) out.push(r); }
    ov.remove(); if (!out.length) return cb(null);
    const top = out[0]; if (out.length > 1) top.also = out.slice(1); cb(top);
  };
}

// 13 Dec 2026, Sign Pro 2d part 2: content check before publishing. A slide is drawn off screen at its real size and
// looked at as a viewer would: text too small to read from a few metres, text squeezed into its box, colours too close
// to read, words over a picture, dates on the slide that have passed, more words than its seconds allow, empty
// picture and logo blocks. Spelling is checked by the AI model when it runs (dgCheckSpelling).
function dgLum(c) {
  const m = /^#?([0-9a-f]{3}|[0-9a-f]{6})$/i.exec(String(c || '').trim()); if (!m) return null;
  let h = m[1]; if (h.length === 3) h = h.split('').map(x => x + x).join('');
  const v = [0, 2, 4].map(i => parseInt(h.slice(i, i + 2), 16) / 255).map(x => x <= .03928 ? x / 12.92 : Math.pow((x + .055) / 1.055, 2.4));
  return .2126 * v[0] + .7152 * v[1] + .0722 * v[2];
}
function dgContrast(a, b) { const x = dgLum(a), y = dgLum(b); if (x == null || y == null) return null; return (Math.max(x, y) + .05) / (Math.min(x, y) + .05); }
const DG_MON = ['jan', 'feb', 'mar', 'apr', 'may', 'jun', 'jul', 'aug', 'sep', 'oct', 'nov', 'dec'];
function dgDatesPassed(text, today = new Date()) {
  const t0 = new Date(today.getFullYear(), today.getMonth(), today.getDate()), out = [];
  const add = (raw, d, m, y) => { if (m < 0 || m > 11 || d < 1 || d > 31) return; let yr = y ? (y < 100 ? 2000 + y : y) : t0.getFullYear(); let dt = new Date(yr, m, d);
    // Without a year, a date more than ten months back is next year's (a Christmas notice made in January).
    if (!y && t0 - dt > 300 * 864e5) dt = new Date(yr + 1, m, d);
    if (dt < t0) out.push(raw.trim()); };
  const mon = '(jan(?:uary)?|feb(?:ruary)?|mar(?:ch)?|apr(?:il)?|may|june?|july?|aug(?:ust)?|sep(?:t(?:ember)?)?|oct(?:ober)?|nov(?:ember)?|dec(?:ember)?)';
  const s = String(text || '');
  for (const m of s.matchAll(new RegExp(`\\b(\\d{1,2})(?:st|nd|rd|th)?\\s+(?:of\\s+)?${mon}\\b\\.?(?:,?\\s+(\\d{4}))?`, 'gi'))) add(m[0], +m[1], DG_MON.indexOf(m[2].slice(0, 3).toLowerCase()), m[3] ? +m[3] : 0);
  for (const m of s.matchAll(new RegExp(`\\b${mon}\\.?\\s+(\\d{1,2})(?:st|nd|rd|th)?\\b(?:,?\\s+(\\d{4}))?`, 'gi'))) add(m[0], +m[2], DG_MON.indexOf(m[1].slice(0, 3).toLowerCase()), m[3] ? +m[3] : 0);
  for (const m of s.matchAll(/\b(\d{1,2})[\/.\-](\d{1,2})[\/.\-](\d{2}|\d{4})\b/g)) add(m[0], +m[1], +m[2] - 1, +m[3]);
  return [...new Set(out)];
}
async function dgCheckDesign(d, secs) {
  const issues = [], H = 1080, W = Math.round(H * (d.w || 1920) / (d.h || 1080));
  const host = document.createElement('div'); host.style.cssText = `position:fixed;left:-${W + 100}px;top:0;width:${W}px;height:${H}px;visibility:hidden;pointer-events:none`;
  document.body.appendChild(host); const R = HSDesign.render(host, d, { brand: DG.brand, edit: false });
  try { if (document.fonts) await document.fonts.ready; } catch (e) { }
  R.fit(); await new Promise(r => requestAnimationFrame(() => r()));
  const name = e => e.type === 'prices' ? 'Price list' : '“' + String(e.text || '').replace(/\s+/g, ' ').slice(0, 30) + (String(e.text || '').length > 30 ? '…' : '') + '”';
  const inside = (a, b) => b.x <= a.x + a.w / 2 && a.x + a.w / 2 <= b.x + b.w && b.y <= a.y + a.h / 2 && a.y + a.h / 2 <= b.y + b.h;
  let words = 0;
  (d.els || []).forEach((e, i) => {
    if (e.type === 'text' || e.type === 'prices') {
      const txt = e.type === 'text' ? String(e.text || '') : (e.rows || []).map(r => [r.name, r.price, r.note].join(' ')).join(' ');
      if (!txt.trim()) return;
      words += txt.trim().split(/\s+/).length;
      const el = host.querySelector(`.hsd-el[data-id="${CSS.escape(e.id || '')}"]`), t = el && el.firstElementChild;
      if (t) {
        const px = parseFloat(getComputedStyle(t).fontSize) || 0, pct = px / H * 100, base = (e.size || (e.type === 'prices' ? 4.5 : 6));
        if (pct < 2.2) issues.push({ id: e.id, level: 'warn', text: `${name(e)}: text is small (${Math.round(px)} px on a 1080 screen); hard to read beyond 2 metres. Make it bigger or shorter.` });
        if (pct < base * .62) issues.push({ id: e.id, level: 'warn', text: `${name(e)}: too much text for its box, so it was made ${Math.round(100 - pct / base * 100)}% smaller. Shorten it or make the box bigger.` });
      }
      // What is behind the words: its own box, a shape or picture under it, or the slide.
      let back = e.fill || null, overPic = false;
      if (!back) for (let j = i - 1; j >= 0; j--) { const u = d.els[j]; if (!inside(e, u)) continue; if (u.type === 'image' && u.src) { overPic = true; break; } if (u.type === 'shape' || u.fill) { back = u.fill || u.color; break; } }
      if (!back && !overPic) { if (d.bgSrc) overPic = true; else back = d.bg; }
      if (overPic && !e.shadow && !e.fill) issues.push({ id: e.id, level: 'warn', text: `${name(e)}: words on a picture can be hard to read. Turn on Shadow or give the text a box colour.` });
      const cr = back ? Math.min(dgContrast(e.color || '#ffffff', back) ?? 21, e.type === 'prices' && e.accent ? (dgContrast(e.accent, back) ?? 21) : 21) : null;
      // A shadow under the words (the offer's big text) reads at less contrast than flat text.
      if (cr != null && cr < (e.shadow ? 2 : 3)) issues.push({ id: e.id, level: cr < 2 ? 'err' : 'warn', text: `${name(e)}: colours too close (contrast ${cr.toFixed(1)}:1; 3:1 or more reads well on a screen). Pick a lighter or darker colour.` });
      dgDatesPassed(txt).forEach(x => issues.push({ id: e.id, level: 'err', text: `${name(e)}: “${x}” has already passed.` }));
    }
    if (e.type === 'image' && !e.src) issues.push({ id: e.id, level: 'warn', text: 'A picture block is empty: it shows nothing on the screens. Choose a picture or remove the block.' });
    if (e.type === 'logo' && !e.src && !(DG.brand && DG.brand.logo)) issues.push({ id: e.id, level: 'warn', text: 'The logo block is empty: add your logo in the Brand kit, or remove the block.' });
    if (e.x < -1 || e.y < -1 || e.x + e.w > 101 || e.y + e.h > 101) issues.push({ id: e.id, level: 'warn', text: `${e.type === 'text' || e.type === 'prices' ? name(e) : 'A ' + e.type + ' block'}: runs off the edge of the slide.` });
  });
  // About two and a half words a second, after a second to look.
  if (secs > 0 && words > Math.max(6, (secs - 1) * 2.5)) issues.push({ id: '', level: 'warn', text: `${words} words for ${secs} seconds on screen: too much to read. Show it for ${Math.ceil(words / 2.5 + 1)} s or cut words.` });
  R.stop(); host.remove();
  return issues;
}
// Spelling and grammar by the AI model (when it runs); [] otherwise.
async function dgCheckSpelling(d) {
  const texts = (d.els || []).flatMap(e => e.type === 'text' ? [e.text || ''] : e.type === 'prices' ? (e.rows || []).flatMap(r => [r.name, r.note]) : []).filter(x => x && x.trim());
  if (!texts.length) return { model: false, issues: [] };
  try { return await api('POST', '/api/ds/ai/check', { texts }); } catch (e) { return { model: false, issues: [], error: e.message }; }
}
function dgCheckList(issues) {
  return issues.length ? `<ul class="dgchk">${issues.map((x, i) => `<li class="${x.level}"${x.id ? ` data-chk="${esc(x.id)}"` : ''}>${x.level === 'err' ? '⛔' : '⚠'} ${esc(x.text)}</li>`).join('')}</ul>` : '<p class="dgchkok">✓ Nothing to fix: readable sizes and colours, no dates passed, no empty blocks.</p>';
}
// Everything in a playlist that would go to the screens: designed slides, text slides, dates.
async function dgCheckPlaylist(p) {
  const out = [], today = dgLd(new Date());
  for (const it of p.items) {
    const nm = dgItemName(it);
    if (it.until && it.until < today) out.push({ level: 'err', text: `${nm}: its “until” date (${it.until}) has passed, so it will not play.` });
    if (it.kind === 'design' && it.design) (await dgCheckDesign(it.design, it.secs || 10)).forEach(x => out.push({ level: x.level, text: `${nm}: ${x.text}` }));
    if (it.kind === 'text') { const cr = dgContrast(it.fg, it.bg); if (cr != null && cr < 3) out.push({ level: 'warn', text: `${nm}: colours too close (contrast ${cr.toFixed(1)}:1).` }); dgDatesPassed((it.title || '') + ' ' + (it.text || '')).forEach(x => out.push({ level: 'err', text: `${nm}: “${x}” has already passed.` })); }
    if (it.kind === 'media') { const m = DG.media.find(x => x.id === it.src); if (m && m.expires && m.expires < today) out.push({ level: 'err', text: `${nm}: the file expired on ${m.expires} and is skipped on the screens.` }); }
  }
  return out;
}

window.HSCheck = { design: (d, secs) => dgCheckDesign(d, secs), dates: dgDatesPassed };   // for the UI tests
// Designed slides drawn small inside the console (thumbnails).
function dgDesThumb(design) { return `<span class="dgdesth" data-design="${esc(JSON.stringify(design))}" style="aspect-ratio:${design.w || 1920}/${design.h || 1080}"></span>`; }
function dgHydrate(root = document) {
  root.querySelectorAll('.dgdesth[data-design]').forEach(el => { if (el.querySelector('.hsd-root')) return; try { HSDesign.render(el, JSON.parse(el.dataset.design), { brand: DG && DG.brand }); } catch (e) { } });
}

// ---------- 12 Dec 2026: Sign Pro widgets (phase 2b) ----------
const DG_WIDGETS = [['clock', '🕐', 'Clock and date', 'Big time and date, in this controller\'s time zone'], ['countdown', '⏳', 'Countdown', 'Days, hours, minutes to an opening, a sale or an event'],
  ['weather', '⛅', 'Weather', 'Now and the next 3 days for a city (needs internet on the controller)'], ['rss', '📰', 'News feed', 'Headlines from any RSS or Atom feed'],
  ['sheet', '▦', 'Table from Google Sheets', 'A price board or timetable that staff edit in a Google Sheet (or any CSV link)'], ['youtube', '▶', 'YouTube video', 'Full size, on a loop; sound on or off'],
  ['qr', '▣', 'QR code', 'A big QR code with a line of text'], ['counter', '#', 'Now serving', 'A token number that operators move on from the console, Telnet or the API'],
  // 16 Dec 2026 (R1): 15 more.
  ['dashboard', '📊', 'Business dashboard', 'Power BI, Looker Studio, Grafana, Tableau or any web dashboard, kept fresh'], ['ticker', '➜', 'Scrolling ticker', 'Messages, headlines or a Google Sheet (e.g. stock prices with GOOGLEFINANCE) scrolling across'],
  ['prayer', '🕌', 'Prayer times', 'The five prayers and sunrise for a city, worked out on the screen (no internet needed)'], ['dates', '📅', 'Date in several calendars', 'Today in Gregorian, Hijri and Indian calendars, or in Malayalam, Tamil, Hindi, Arabic'],
  ['rates', '💱', 'Currency and gold rates', 'Exchange rates and today\'s gold price per gram (and per pavan)'], ['events', '🗓', 'Calendar events', 'Today\'s or this week\'s events from a Google or Outlook calendar'],
  ['rooms', '🚪', 'Meeting rooms (Book Pro)', 'Which rooms are free, in use or starting soon'], ['slides', '🖼', 'Google Slides or PowerPoint', 'A published presentation, playing on its own in a loop'],
  ['social', '📱', 'Social media posts', 'Instagram, Facebook or X posts, one after another'], ['people', '🎂', 'Birthdays and welcomes', 'Today\'s birthdays, work anniversaries and new joiners'],
  ['menu', '🍽', 'Menu board', 'Items and prices by category from a Google Sheet; sold-out items shown'], ['worldclock', '🌍', 'World clocks', 'The time in up to 8 cities'],
  ['safety', '🦺', 'Days without an accident', 'A big safety counter that adds a day every day'], ['notices', '📌', 'Notice board', 'Announcements one after another, big and clear'],
  ['schedule', '⏱', 'Today\'s schedule', 'An event, class or shift timetable with now and next highlighted'],
  // 18 Dec 2026 (R2): 17 more, 40 in all.
  ['forecast', '🌦', 'Weather forecast', 'The next 3, 5 or 7 days for a city'], ['aqi', '🌫', 'Air quality', 'The air quality index now, with PM2.5 and PM10'],
  ['sun', '🌅', 'Sunrise, sunset and moon', 'Today\'s sunrise, sunset, daylight and moon phase (no internet needed)'], ['map', '🗺', 'Map', 'A map of your place with a pin (OpenStreetMap)'],
  ['quote', '💬', 'Quote of the day', 'A thought or quote from your list, a new one each day'], ['wifi', '📶', 'Guest Wi-Fi', 'The network and password with a QR code to join'],
  ['review', '⭐', 'Review us', 'A QR code to your Google, Tripadvisor or Zomato review page'], ['progress', '🎯', 'Goal progress', 'Done against target as a big bar (sales, donations, steps)'],
  ['kpi', '📈', 'KPI tiles', 'Up to 6 key numbers with their change, from a Google Sheet'], ['leaderboard', '🏆', 'Leaderboard', 'Top 3, 5 or 10 from a Google Sheet (sales team, contest)'],
  ['snapshot', '📷', 'Camera picture', 'A live still picture from an IP camera, refreshed every few seconds'], ['hours', '🕘', 'Opening hours', 'Your hours for the week with "Open now" or "Closed now"'],
  ['monthcal', '🗓', 'Month calendar', 'This month with today and your marked days'], ['analog', '🕰', 'Analog clock', 'A classic clock face with the date'],
  ['queueboard', '🔢', 'Queue board', 'Several Now serving counters on one screen'], ['announce', '📢', 'Big announcement', 'A few big lines, still, pulsing or scrolling'],
  ['value', '🌡', 'Live number', 'A number sent by a sensor, a script or the API (temperature, visitors, units made)'],
  // 18 Dec 2026 (R4): 20 more (60 in all).
  ['digital', '🔢', 'Digital clock', 'A big digital clock with blinking colon, seconds if you like'], ['since', '📆', 'Days since', 'Days (or years, months, days) since a date: opening, last accident'],
  ['nextup', '⏭', 'Next departure', 'The next time from a list (buses, shows, ferries) with minutes to go'], ['rating', '⭐', 'Our rating', 'Your star rating and number of reviews'],
  ['daymenu', '🍲', 'Today\'s special', 'One line per weekday; shows today\'s and tomorrow\'s'], ['html', '</>', 'Custom HTML', 'Your own HTML and script, in a safe box'],
  ['holiday', '🏖', 'Next holiday', 'The next holiday from your list, with days to go'], ['onduty', '🩺', 'On duty now', 'Who is on duty now (doctor, pharmacist, manager) and who is next'],
  ['occupancy', '🚦', 'Room for more?', 'Green "Come in" or red "Please wait" from the number of people inside'], ['vcard', '👤', 'Contact card', 'A name, phone and e-mail with a QR code that saves the contact'],
  ['upi', '₹', 'UPI payment QR', 'Pay with GPay, PhonePe, Paytm or BHIM, with or without an amount'], ['scoreboard', '🏆', 'Scoreboard', 'Two teams and their scores, set from the console, API or webhook'],
  ['wayfinding', '🧭', 'Directions', 'Big arrows to toilets, lifts, food court'], ['gauge', '⏲', 'Gauge', 'A dial for a live value (power, temperature, tank level)'],
  ['spotlight', '🌟', 'Spotlight', 'A photo with a name and a line: employee of the month, welcome'], ['testimonial', '💬', 'Customer reviews', 'What customers said, with stars, one after another'],
  ['status', '🟢', 'Status light', 'A value shown as a big coloured status: Open, Closed, Busy'], ['deadlines', '📌', 'Deadlines', 'Days left to several dates'],
  ['pricetag', '🏷', 'Price tag', 'A product with old and new price and % off'], ['greet', '👋', 'Welcome in many languages', 'Welcome, സ്വാഗതം, स्वागत है, أهلاً… one after another']];
const wLines0 = s => String(s || '').split('\n').map(x => x.trim()).filter(Boolean);
const DG_ZONES = [['Asia/Kolkata', 'India'], ['Asia/Dubai', 'Dubai'], ['Asia/Riyadh', 'Riyadh'], ['Asia/Qatar', 'Doha'], ['Asia/Kuwait', 'Kuwait'], ['Asia/Muscat', 'Muscat'], ['Asia/Bahrain', 'Bahrain'], ['Europe/London', 'London'], ['Europe/Paris', 'Paris'], ['Europe/Berlin', 'Berlin'],
  ['America/New_York', 'New York'], ['America/Chicago', 'Chicago'], ['America/Los_Angeles', 'Los Angeles'], ['America/Toronto', 'Toronto'], ['Asia/Singapore', 'Singapore'], ['Asia/Kuala_Lumpur', 'Kuala Lumpur'], ['Asia/Tokyo', 'Tokyo'], ['Asia/Shanghai', 'Shanghai'], ['Asia/Hong_Kong', 'Hong Kong'],
  ['Australia/Sydney', 'Sydney'], ['Asia/Colombo', 'Colombo'], ['Asia/Dhaka', 'Dhaka'], ['Asia/Kathmandu', 'Kathmandu'], ['Asia/Karachi', 'Karachi'], ['Africa/Johannesburg', 'Johannesburg'], ['Africa/Cairo', 'Cairo'], ['Africa/Nairobi', 'Nairobi'], ['UTC', 'UTC']];
const DG_CUR = ['INR', 'AED', 'SAR', 'QAR', 'KWD', 'OMR', 'BHD', 'USD', 'EUR', 'GBP', 'SGD', 'MYR', 'AUD', 'CAD', 'JPY', 'CNY', 'CHF', 'LKR', 'BDT', 'NPR', 'PKR', 'ZAR', 'NZD', 'HKD', 'THB'];
// 18 Dec 2026 (R2): the place search used by the weather, forecast, air, sun and map widgets.
const dgPlace = w => `<div class="row" style="gap:6px"><input type="search" id="wQ" placeholder="City or place, e.g. Kochi" value="${esc(w.place || '')}" style="flex:1"><button type="button" class="btn sm" id="wQb">Search</button></div><div id="wQr" class="dgwq"></div><input type="hidden" id="wLat" value="${w.lat || ''}"><input type="hidden" id="wLon" value="${w.lon || ''}"><input type="hidden" id="wPl" value="${esc(w.place || '')}"><div class="muted small" id="wSel">${w.place ? 'Chosen: ' + esc(w.place) : ''}</div>`;
function dgWidgetForm(w0, done) {
  const pick = t => { const w = Object.assign({ type: t, title: '', bg: (DG.brand || HSDesign.BRAND0).colors[0], fg: '#ffffff', accent: (DG.brand || HSDesign.BRAND0).colors[2], h24: false }, w0 && w0.type === t ? w0 : {});
    const meta = DG_WIDGETS.find(x => x[0] === t);
    const f = { clock: `<label class="ck"><input type="checkbox" id="wH24"${w.h24 ? ' checked' : ''}> 24-hour time</label><label class="f"><span>Line under the time (optional)</span><input type="text" id="wCap" maxlength="200" value="${esc(w.caption || '')}"></label>`,
      countdown: `<div class="g2"><label class="f"><span>Counts down to</span><input type="datetime-local" id="wTo" value="${esc(w.to || '')}"></label><label class="f"><span>When it is reached, show</span><input type="text" id="wDone" maxlength="200" value="${esc(w.doneText || 'We are open!')}"></label></div><label class="f"><span>Line under it (optional)</span><input type="text" id="wCap" maxlength="200" value="${esc(w.caption || '')}"></label>`,
      weather: `<div class="row" style="gap:6px"><input type="search" id="wQ" placeholder="City, e.g. Kochi" value="${esc(w.place || '')}" style="flex:1"><button type="button" class="btn sm" id="wQb">Search</button></div><div id="wQr" class="dgwq"></div><input type="hidden" id="wLat" value="${w.lat || ''}"><input type="hidden" id="wLon" value="${w.lon || ''}"><input type="hidden" id="wPl" value="${esc(w.place || '')}"><div class="muted small" id="wSel">${w.place ? 'Chosen: ' + esc(w.place) : ''}</div>`,
      rss: `<label class="f"><span>Feed address</span><input type="url" id="wU" placeholder="https://…/rss" value="${esc(w.url || '')}"></label>`,
      sheet: `<label class="f"><span>Google Sheet link (shared with "Anyone with the link") or a CSV address</span><input type="url" id="wU" placeholder="https://docs.google.com/spreadsheets/d/…" value="${esc(w.url || '')}"></label><p class="muted small" style="margin:0">The first row is the heading. Long tables turn pages by themselves. Changes in the sheet show within about 2 minutes.</p>`,
      youtube: `<label class="f"><span>YouTube link (a video, Short or live stream)</span><input type="url" id="wU" placeholder="https://www.youtube.com/watch?v=…" value="${esc(w.url || '')}"></label><label class="ck small"><input type="checkbox" id="wSnd"${w.sound ? ' checked' : ''}> Play with sound (Hipersign player apps; a plain browser starts it muted)</label><p class="muted small" style="margin:0">Plays full size in its part of the screen, on a loop, without captions. The screen needs internet for YouTube. Set how long it plays with the seconds in the playlist.</p>`,
      qr: `<label class="f"><span>Link or text in the code</span><input type="text" id="wU" placeholder="https://…" value="${esc(w.url || '')}"></label><label class="f"><span>Line under the code</span><input type="text" id="wCap" maxlength="200" value="${esc(w.caption || 'Scan to order')}"></label>`,
      dashboard: `<label class="f"><span>Dashboard link</span><input type="url" id="wU" placeholder="https://app.powerbi.com/view?r=… · lookerstudio.google.com/… · grafana/d/…" value="${esc(w.url || '')}"></label>
        <div class="g2"><label class="f"><span>Reload every (minutes, 0 = never)</span><input type="number" id="wRf" min="0" max="1440" value="${w.refresh ?? 5}"></label><label class="f"><span>Zoom %</span><input type="number" id="wZm" min="25" max="400" value="${w.zoom || 100}"></label>
        <label class="f"><span>Move down (pixels)</span><input type="number" id="wSc" min="0" max="20000" value="${w.scroll || 0}"></label><label class="f"><span>Move right (pixels)</span><input type="number" id="wLf" min="0" max="20000" value="${w.left || 0}"></label></div>
        <p class="muted small" style="margin:0">Power BI: File → Embed report → Publish to web (public) or a secure embed link. Looker Studio: Share → Embed report. Grafana: a dashboard link (it opens in kiosk mode). Tableau Public: the view's link. When the internet is down the last view stays, marked "Last updated".</p>`,
      ticker: `<div class="g2"><label class="f"><span>What scrolls</span><select id="wMd">${[['text', 'Messages I type'], ['rss', 'Headlines from a news feed (RSS)'], ['sheet', 'Rows of a Google Sheet']].map(([k, l]) => `<option value="${k}"${(w.mode || 'text') === k ? ' selected' : ''}>${l}</option>`).join('')}</select></label><label class="f"><span>Speed (1 slow – 20 fast)</span><input type="number" id="wEv" min="1" max="20" value="${w.every || 6}"></label></div>
        <label class="f" id="wTxL"><span>Messages (one per line)</span><textarea id="wTx" rows="4" maxlength="15000">${esc(w.text || '')}</textarea></label><label class="f" id="wUL"><span>Feed or Google Sheet link</span><input type="url" id="wU" placeholder="https://…" value="${esc(w.url || '')}"></label>
        <p class="muted small" style="margin:0">Best in a thin part of a layout (the bottom bar). The title, if any, shows in a coloured box on the left. Stock prices: a Google Sheet with =GOOGLEFINANCE("NSE:TCS") in a column.</p>`,
      prayer: `<div class="row" style="gap:6px"><input type="search" id="wQ" placeholder="City, e.g. Kochi" value="${esc(w.place || '')}" style="flex:1"><button type="button" class="btn sm" id="wQb">Search</button></div><div id="wQr" class="dgwq"></div><input type="hidden" id="wLat" value="${w.lat || ''}"><input type="hidden" id="wLon" value="${w.lon || ''}"><input type="hidden" id="wPl" value="${esc(w.place || '')}"><div class="muted small" id="wSel">${w.place ? 'Chosen: ' + esc(w.place) : ''}</div><div class="g2"><label class="f"><span>Calculation method</span><select id="wMd">${[['karachi', 'Karachi (India, Pakistan)'], ['makkah', 'Umm al-Qura (Saudi Arabia)'], ['dubai', 'Dubai (UAE)'], ['qatar', 'Qatar'], ['kuwait', 'Kuwait'], ['mwl', 'Muslim World League'], ['egypt', 'Egypt'], ['isna', 'ISNA (North America)']].map(([k, l]) => `<option value="${k}"${(w.mode || 'karachi') === k ? ' selected' : ''}>${l}</option>`).join('')}</select></label>
        <label class="f"><span>Asr</span><select id="wOp"><option value="shafi">Standard (Shafi'i, Maliki, Hanbali)</option><option value="hanafi"${w.opt === 'hanafi' ? ' selected' : ''}>Hanafi</option></select></label></div>
        <label class="f"><span>Minutes to add to each (Fajr Sunrise Dhuhr Asr Maghrib Isha), to match the local mosque (optional)</span><input type="text" id="wTx" placeholder="0 0 2 0 3 0" value="${esc(w.text || '')}"></label><label class="ck"><input type="checkbox" id="wH24"${w.h24 ? ' checked' : ''}> 24-hour time</label>`,
      dates: `<div class="f"><span>Show</span><div class="row" style="gap:10px;flex-wrap:wrap">${[['gregorian', 'Date (English)'], ['hijri', 'Hijri'], ['indian', 'Indian national (Saka)'], ['malayalam', 'In Malayalam'], ['tamil', 'In Tamil'], ['hindi', 'In Hindi'], ['arabic', 'In Arabic']].map(([k, l]) => `<label class="ck small"><input type="checkbox" class="wCal" value="${k}"${(w.opt || 'gregorian,hijri,indian').split(',').includes(k) ? ' checked' : ''}> ${l}</label>`).join('')}</div></div><label class="ck"><input type="checkbox" id="wH24"${w.h24 ? ' checked' : ''}> 24-hour time</label><label class="f"><span>Line under it (optional)</span><input type="text" id="wCap" maxlength="200" value="${esc(w.caption || '')}"></label>`,
      rates: `<div class="g2"><label class="f"><span>Prices in</span><select id="wBs">${DG_CUR.map(c => `<option${(w.base || 'INR') === c ? ' selected' : ''}>${c}</option>`).join('')}</select></label><label class="f"><span>Gold</span><select id="wOp"><option value="">No gold</option><option value="gold"${w.opt === 'gold' ? ' selected' : ''}>Gold and currencies</option><option value="gold-only"${w.opt === 'gold-only' ? ' selected' : ''}>Gold only</option></select></label></div>
        <div class="f"><span>Currencies</span><div class="row" style="gap:8px;flex-wrap:wrap">${DG_CUR.map(c => `<label class="ck small"><input type="checkbox" class="wCur" value="${c}"${(w.text ?? 'USD,AED,SAR,EUR,GBP').split(',').includes(c) ? ' checked' : ''}> ${c}</label>`).join('')}</div></div>
        <label class="f"><span>Line under it (optional)</span><input type="text" id="wCap" maxlength="200" value="${esc(w.caption || '')}"></label><p class="muted small" style="margin:0">Indicative rates: currencies update daily, gold every 30 minutes (international price, without local taxes or making charges). For your own board rates, use a Table or Menu board from a Google Sheet.</p>`,
      events: `<label class="f"><span>Calendar address (ICS)</span><input type="url" id="wU" placeholder="https://calendar.google.com/calendar/ical/…/basic.ics" value="${esc(w.url || '')}"></label><div class="g2"><label class="f"><span>Show</span><select id="wMd"><option value="today">Today</option><option value="week"${w.mode === 'week' ? ' selected' : ''}>The next 7 days</option></select></label><label class="ck" style="align-self:end"><input type="checkbox" id="wH24"${w.h24 ? ' checked' : ''}> 24-hour time</label></div>
        <p class="muted small" style="margin:0">Google Calendar: Settings → the calendar → "Secret address in iCal format". Outlook: Settings → Calendar → Shared calendars → Publish a calendar → ICS link. Changes show within about 5 minutes.</p>`,
      rooms: `<label class="f"><span>Only rooms on this site (optional)</span><input type="text" id="wTx" maxlength="60" value="${esc(w.text || '')}" placeholder="All sites"></label><label class="ck"><input type="checkbox" id="wH24"${w.h24 ? ' checked' : ''}> 24-hour time</label><p class="muted small" style="margin:0">The rooms of Book Pro (Meeting rooms), with their calendars. Updated every 30 seconds.</p>`,
      slides: `<label class="f"><span>Presentation link</span><input type="url" id="wU" placeholder="https://docs.google.com/presentation/d/e/…/pub" value="${esc(w.url || '')}"></label><label class="f"><span>Seconds per slide</span><input type="number" id="wEv" min="3" max="600" value="${w.every || 10}"></label>
        <p class="muted small" style="margin:0">Google Slides: File → Share → Publish to web → copy the link. PowerPoint for the web: File → Share → Embed → copy the link from the code. For files without internet, upload the PDF to Media instead.</p>`,
      social: `<label class="f"><span>Post links (one per line)</span><textarea id="wTx" rows="5" maxlength="15000" placeholder="https://www.instagram.com/p/…&#10;https://www.facebook.com/…/posts/…&#10;https://x.com/…/status/…">${esc(w.text || '')}</textarea></label><label class="f"><span>Seconds per post</span><input type="number" id="wEv" min="5" max="600" value="${w.every || 15}"></label>
        <p class="muted small" style="margin:0">Public posts only, shown with the networks' own embed (no account or key needed). The screen needs internet.</p>`,
      people: `<div class="g2"><label class="f"><span>From</span><select id="wMd"><option value="text">A list I type</option><option value="sheet"${w.mode === 'sheet' ? ' selected' : ''}>A Google Sheet</option></select></label><label class="f"><span>Show</span><select id="wOp"><option value="today">Today</option><option value="week"${w.opt === 'week' ? ' selected' : ''}>The next 7 days</option></select></label></div>
        <label class="f" id="wTxL"><span>One person per line: name, date (day-month or day-month-year), birthday / anniversary / welcome, department</span><textarea id="wTx" rows="5" maxlength="20000" placeholder="Anjali Nair, 17-12, birthday, Accounts&#10;Rahul K, 16-12-2019, anniversary, Sales&#10;Fatima S, 16-12, welcome, Design">${esc(w.text || '')}</textarea></label>
        <label class="f" id="wUL"><span>Google Sheet link (columns: Name, Date, Type, Department)</span><input type="url" id="wU" value="${esc(w.url || '')}"></label><label class="f"><span>When there is nobody, show</span><input type="text" id="wCap" maxlength="200" value="${esc(w.caption || 'No celebrations today')}"></label>`,
      menu: `<label class="f"><span>Google Sheet link (columns: Category, Item, Price, Note, Available)</span><input type="url" id="wU" placeholder="https://docs.google.com/spreadsheets/d/…" value="${esc(w.url || '')}"></label><div class="g2"><label class="f"><span>Price sign</span><input type="text" id="wBs" maxlength="4" value="${esc(w.base || '₹')}"></label><label class="f"><span>Seconds per page</span><input type="number" id="wEv" min="3" max="120" value="${w.every || 12}"></label></div>
        <p class="muted small" style="margin:0">Type "no" in Available to show an item as sold out. Note is for "veg", "spicy" or a size. Changes show within about 2 minutes.</p>`,
      worldclock: `<div class="f"><span>Cities (up to 8)</span><div class="row" style="gap:8px;flex-wrap:wrap">${DG_ZONES.map(([z, n]) => `<label class="ck small"><input type="checkbox" class="wZn" value="${z}=${n}"${wLines0(w.text).some(l => l.split('=')[0] === z) ? ' checked' : ''}> ${n}</label>`).join('')}</div></div><label class="ck"><input type="checkbox" id="wH24"${w.h24 ? ' checked' : ''}> 24-hour time</label>`,
      safety: `<div class="g2"><label class="f"><span>Last accident (or start of counting)</span><input type="date" id="wTo" value="${esc(w.to || '')}"></label><label class="f"><span>Best record in days (optional)</span><input type="number" id="wTx" min="0" value="${esc(w.text || '')}"></label></div><label class="f"><span>Line under it (optional)</span><input type="text" id="wCap" maxlength="200" value="${esc(w.caption || 'Safety first: wear your helmet and shoes')}"></label><p class="muted small" style="margin:0">To start again after an accident, edit the widget and change the date.</p>`,
      notices: `<label class="f"><span>Notices: the first line is the heading; leave a blank line between notices</span><textarea id="wTx" rows="8" maxlength="20000" placeholder="Fire drill on Friday&#10;Assemble at the car park at 11:00.&#10;&#10;Canteen closed on Sunday">${esc(w.text || '')}</textarea></label><label class="f"><span>Seconds per notice</span><input type="number" id="wEv" min="3" max="600" value="${w.every || 10}"></label>`,
      schedule: `<label class="f"><span>One session per line: start-end and what</span><textarea id="wTx" rows="8" maxlength="20000" placeholder="09:00-09:30 Registration and tea&#10;09:30-10:30 Welcome and keynote&#10;10:30-11:00 Break">${esc(w.text || '')}</textarea></label><label class="ck"><input type="checkbox" id="wH24"${w.h24 ? ' checked' : ''}> 24-hour time</label>`,
      forecast: `${dgPlace(w)}<label class="f"><span>Days</span><select id="wOp">${['3', '5', '7'].map(n => `<option${(w.opt || '5') === n ? ' selected' : ''}>${n}</option>`).join('')}</select></label>`,
      aqi: `${dgPlace(w)}<p class="muted small" style="margin:0">US air quality index from Open-Meteo, updated every 30 minutes (needs internet on the controller).</p>`,
      sun: `${dgPlace(w)}<label class="ck"><input type="checkbox" id="wH24"${w.h24 ? ' checked' : ''}> 24-hour time</label>`,
      map: `${dgPlace(w)}<label class="f"><span>Zoom (3 = country, 15 = street, 19 = building)</span><input type="number" id="wZm" min="3" max="19" value="${w.zoom && w.zoom !== 100 ? w.zoom : 15}"></label><p class="muted small" style="margin:0">The title shows as a label on the map. The screen needs internet.</p>`,
      quote: `<label class="f"><span>Quotes, one per line (add " — author" at the end if you like)</span><textarea id="wTx" rows="6" maxlength="20000" placeholder="Quality is not an act, it is a habit. — Aristotle">${esc(w.text || '')}</textarea></label><div class="g2"><label class="f"><span>Show</span><select id="wMd"><option value="daily">A new one each day</option><option value="rotate"${w.mode === 'rotate' ? ' selected' : ''}>One after another</option></select></label><label class="f"><span>Seconds each (one after another)</span><input type="number" id="wEv" min="5" max="600" value="${w.every || 20}"></label></div>`,
      wifi: `<div class="g2"><label class="f"><span>Network name (SSID)</span><input type="text" id="wN" maxlength="32" value="${esc(w.name || '')}"></label><label class="f"><span>Security</span><select id="wOp"><option value="WPA">WPA / WPA2 / WPA3</option><option value="WEP"${w.opt === 'WEP' ? ' selected' : ''}>WEP</option><option value="nopass"${w.opt === 'nopass' ? ' selected' : ''}>No password</option></select></label>
        <label class="f"><span>Password</span><input type="text" id="wTx" maxlength="63" value="${esc(w.text || '')}" autocomplete="off"></label><label class="f"><span>Password in writing</span><select id="wMd"><option value="show">Show it</option><option value="hide"${w.mode === 'hide' ? ' selected' : ''}>Only in the QR code</option></select></label></div><label class="f"><span>Line under it (optional)</span><input type="text" id="wCap" maxlength="200" value="${esc(w.caption || '')}" placeholder="Scan with your phone camera to join"></label>`,
      review: `<label class="f"><span>Review page link</span><input type="url" id="wU" placeholder="https://g.page/r/…/review" value="${esc(w.url || '')}"></label><div class="g2"><label class="f"><span>Site</span><select id="wMd">${[['google', 'Google'], ['tripadvisor', 'Tripadvisor'], ['facebook', 'Facebook'], ['zomato', 'Zomato'], ['justdial', 'Justdial'], ['other', 'Other']].map(([k, l]) => `<option value="${k}"${(w.mode || 'google') === k ? ' selected' : ''}>${l}</option>`).join('')}</select></label><label class="f"><span>Line under it (optional)</span><input type="text" id="wCap" maxlength="200" value="${esc(w.caption || '')}" placeholder="Scan to rate us"></label></div><p class="muted small" style="margin:0">Google: Business Profile → Ask for reviews → copy the link.</p>`,
      progress: `<div class="g2"><label class="f"><span>Figures from</span><select id="wMd"><option value="text">I type them</option><option value="sheet"${w.mode === 'sheet' ? ' selected' : ''}>A Google Sheet (A2 done, B2 target)</option></select></label><label class="f"><span>Sign before numbers (optional)</span><input type="text" id="wBs" maxlength="4" value="${esc(w.base || '')}" placeholder="₹"></label></div>
        <label class="f" id="wTxL"><span>Done / target</span><input type="text" id="wTx" placeholder="64000 / 100000" value="${esc((w.text || '').replace('/', ' / '))}"></label><label class="f" id="wUL"><span>Google Sheet link</span><input type="url" id="wU" value="${esc(w.url || '')}"></label><label class="f"><span>Line under it (optional)</span><input type="text" id="wCap" maxlength="200" value="${esc(w.caption || '')}" placeholder="December sales target"></label>`,
      kpi: `<label class="f"><span>Google Sheet link (columns: Label, Value, Change)</span><input type="url" id="wU" placeholder="https://docs.google.com/spreadsheets/d/…" value="${esc(w.url || '')}"></label><label class="f"><span>Sign before values (optional)</span><input type="text" id="wBs" maxlength="4" value="${esc(w.base || '')}"></label><p class="muted small" style="margin:0">Up to 6 rows. Change like "+12%" shows green ▲, "-3%" red ▼. Changes show within about 2 minutes.</p>`,
      leaderboard: `<label class="f"><span>Google Sheet link (columns: Name, Score)</span><input type="url" id="wU" value="${esc(w.url || '')}"></label><div class="g2"><label class="f"><span>Show the top</span><select id="wOp">${['3', '5', '10'].map(n => `<option${(w.opt || '5') === n ? ' selected' : ''}>${n}</option>`).join('')}</select></label><label class="f"><span>Who wins</span><select id="wMd"><option value="high">The highest score</option><option value="low"${w.mode === 'low' ? ' selected' : ''}>The lowest (times)</option></select></label><label class="f"><span>Sign before scores (optional)</span><input type="text" id="wBs" maxlength="4" value="${esc(w.base || '')}"></label></div>`,
      snapshot: `<label class="f"><span>Camera picture address (snapshot / JPEG link)</span><input type="url" id="wU" placeholder="http://192.168.1.64/ISAPI/Streaming/channels/101/picture" value="${esc(w.url || '')}"></label><div class="g2"><label class="f"><span>New picture every (seconds)</span><input type="number" id="wEv" min="2" max="600" value="${w.every || 10}"></label><label class="f"><span>Picture</span><select id="wZm"><option value="0">Whole picture</option><option value="1"${w.zoom === 1 ? ' selected' : ''}>Fill the area (cropped)</option></select></label></div>
        <p class="muted small" style="margin:0">The controller fetches the picture, so the screens need no access to the camera. A camera that asks for a password: put it in the link if the camera allows (http://user:password@…), or use a snapshot link without a password. For live video use the Live input (coming).</p>`,
      hours: `<label class="f"><span>Opening hours, one line per day or days</span><textarea id="wTx" rows="5" maxlength="1200" placeholder="Mon-Fri 09:00-18:00&#10;Sat 10:00-13:00, 16:00-20:00&#10;Sun closed">${esc(w.text || '')}</textarea></label><label class="ck"><input type="checkbox" id="wH24"${w.h24 ? ' checked' : ''}> 24-hour time</label>`,
      monthcal: `<label class="f"><span>Marked days (optional), one per line: day-month and what</span><textarea id="wTx" rows="4" maxlength="5000" placeholder="25-12 Christmas&#10;31-12 Year-end stock count">${esc(w.text || '')}</textarea></label><label class="f"><span>Week starts on</span><select id="wOp"><option value="monday">Monday</option><option value="sunday"${w.opt === 'sunday' ? ' selected' : ''}>Sunday</option></select></label>`,
      analog: `<label class="f"><span>Face</span><select id="wOp"><option value="numbers">With numbers</option><option value="plain"${w.opt === 'plain' ? ' selected' : ''}>Plain</option></select></label><label class="f"><span>Line under it (optional)</span><input type="text" id="wCap" maxlength="200" value="${esc(w.caption || '')}"></label>`,
      queueboard: `<label class="f"><span>Counters to show, one per line (up to 12)</span><textarea id="wTx" rows="4" maxlength="600" placeholder="Counter 1&#10;Counter 2&#10;Pharmacy">${esc(w.text || Object.keys(DG.counters || {}).join('\n'))}</textarea></label><label class="f"><span>Line under it (optional)</span><input type="text" id="wCap" maxlength="200" value="${esc(w.caption || '')}"></label><p class="muted small" style="margin:0">Operators move the numbers on from the Screens page, Telnet or the API, as for Now serving.</p>`,
      announce: `<label class="f"><span>Up to 4 lines (the first is the biggest)</span><textarea id="wTx" rows="4" maxlength="700">${esc(w.text || '')}</textarea></label><label class="f"><span>Style</span><select id="wMd"><option value="still">Still</option><option value="pulse"${w.mode === 'pulse' ? ' selected' : ''}>First line pulses</option><option value="scroll"${w.mode === 'scroll' ? ' selected' : ''}>Scrolling across</option></select></label>`,
      value: `<div class="g2"><label class="f"><span>Name of the value</span><input type="text" id="wN" maxlength="40" value="${esc(w.name || '')}" placeholder="Temperature"></label><label class="f"><span>Unit (optional)</span><input type="text" id="wBs" maxlength="8" value="${esc(w.base || '')}" placeholder="°C"></label></div><label class="f"><span>Line under it (optional)</span><input type="text" id="wCap" maxlength="200" value="${esc(w.caption || '')}"></label>
        <p class="muted small" style="margin:0">Send the value from a sensor or script with the API: <code>POST /api/ds/counter</code> with <code>{"name": "Temperature", "value": "24.5"}</code> and an API key (as for Now serving), or from Telnet.</p>`,
      // 18 Dec 2026 (R4)
      digital: `<div class="g2"><label class="ck"><input type="checkbox" id="wH24"${w.h24 ? ' checked' : ''}> 24-hour time</label><label class="f"><span>Seconds</span><select id="wOp"><option value="">No seconds</option><option value="seconds"${w.opt === 'seconds' ? ' selected' : ''}>With seconds</option></select></label></div><label class="f"><span>Line under it (optional)</span><input type="text" id="wCap" maxlength="200" value="${esc(w.caption || '')}"></label>`,
      since: `<div class="g2"><label class="f"><span>Count from</span><input type="date" id="wTo" value="${esc(w.to || '')}"></label><label class="f"><span>Show</span><select id="wMd"><option value="days">Days</option><option value="full"${w.mode === 'full' ? ' selected' : ''}>Years, months and days</option></select></label></div><label class="f"><span>Line under it</span><input type="text" id="wCap" maxlength="200" value="${esc(w.caption || 'days since we opened')}"></label>`,
      nextup: `<label class="f"><span>One time per line: time and what</span><textarea id="wTx" rows="6" maxlength="5000" placeholder="07:15 Bus to Kochi&#10;07:45 Bus to Thrissur&#10;08:15 Bus to Kochi">${esc(w.text || '')}</textarea></label><label class="ck"><input type="checkbox" id="wH24"${w.h24 ? ' checked' : ''}> 24-hour time</label>`,
      rating: `<div class="g2"><label class="f"><span>Rating (0 to 5)</span><input type="text" id="wTx" value="${esc(w.text || '4.8')}"></label><label class="f"><span>Number of reviews (optional)</span><input type="text" id="wBs" maxlength="20" value="${esc(w.base || '')}" placeholder="1,250"></label>
        <label class="f"><span>On</span><select id="wMd">${[['google', 'Google'], ['tripadvisor', 'Tripadvisor'], ['zomato', 'Zomato'], ['swiggy', 'Swiggy'], ['justdial', 'Justdial'], ['facebook', 'Facebook'], ['other', '(none)']].map(([k, l]) => `<option value="${k}"${(w.mode || 'google') === k ? ' selected' : ''}>${l}</option>`).join('')}</select></label><label class="f"><span>Line under it (optional)</span><input type="text" id="wCap" maxlength="200" value="${esc(w.caption || '')}"></label></div>`,
      daymenu: `<label class="f"><span>One line per weekday</span><textarea id="wTx" rows="7" maxlength="2500" placeholder="Mon: Veg biryani&#10;Tue: Fish curry meals&#10;Wed: Chapati and paneer">${esc(w.text || '')}</textarea></label>`,
      html: `<label class="f"><span>HTML (with style and script if you like)</span><textarea id="wTx" rows="8" maxlength="30000" spellcheck="false" style="font-family:ui-monospace,monospace;font-size:12px">${esc(w.text || '')}</textarea></label><label class="f"><span>Reload every (minutes, 0 = never)</span><input type="number" id="wEv" min="0" max="1440" value="${w.every || 0}"></label><p class="muted small" style="margin:0">It runs in a closed box: it cannot reach the console or the player.</p>`,
      holiday: `<label class="f"><span>Holidays, one per line: day-month-year and name</span><textarea id="wTx" rows="6" maxlength="5000" placeholder="26-01-2027 Republic Day&#10;14-04-2027 Vishu">${esc(w.text || '')}</textarea></label>`,
      onduty: `<label class="f"><span>One shift per line: days, hours and who</span><textarea id="wTx" rows="6" maxlength="5000" placeholder="Mon-Fri 09:00-17:00 Dr. Rao (Room 4)&#10;Sat 09:00-13:00 Dr. Meera&#10;Daily 20:00-08:00 Night pharmacist">${esc(w.text || '')}</textarea></label><label class="ck"><input type="checkbox" id="wH24"${w.h24 ? ' checked' : ''}> 24-hour time</label>`,
      occupancy: `<div class="g2"><label class="f"><span>Counter with the number of people inside</span><input type="text" id="wN" maxlength="40" value="${esc(w.name || 'Inside')}" list="wNl"><datalist id="wNl">${Object.keys(DG.counters || {}).map(k => `<option value="${esc(k)}">`).join('')}</datalist></label><label class="f"><span>People allowed inside</span><input type="number" id="wEv" min="1" value="${w.every || 20}"></label></div>
        <label class="f"><span>When it is full, show</span><input type="text" id="wCap" maxlength="200" value="${esc(w.caption || 'Please wait')}"></label><p class="muted small" style="margin:0">The title shows when there is room ("Please come in"). A door counter sends the number with the API, Telnet or the webhook address (Rules).</p>`,
      vcard: `<label class="f"><span>Name</span><input type="text" id="wN" maxlength="80" value="${esc(w.name || '')}"></label><label class="f"><span>One per line: phone, e-mail, company, website, job title, address</span><textarea id="wTx" rows="5" maxlength="800" placeholder="+91 98470 00000&#10;sales@company.com&#10;Company name">${esc(w.text || '')}</textarea></label><label class="f"><span>Line under it</span><input type="text" id="wCap" maxlength="200" value="${esc(w.caption || 'Scan to save the contact')}"></label>`,
      upi: `<div class="g2"><label class="f"><span>UPI ID</span><input type="text" id="wU" maxlength="80" value="${esc(w.url || '')}" placeholder="shopname@okaxis"></label><label class="f"><span>Name shown when paying</span><input type="text" id="wN" maxlength="60" value="${esc(w.name || '')}"></label>
        <label class="f"><span>Amount in ₹ (optional)</span><input type="text" id="wBs" maxlength="12" value="${esc(w.base || '')}"></label><label class="f"><span>Line under it (optional)</span><input type="text" id="wCap" maxlength="200" value="${esc(w.caption || '')}"></label></div>`,
      scoreboard: `<label class="f"><span>The two teams, one per line</span><textarea id="wTx" rows="2" maxlength="100" placeholder="Home&#10;Away">${esc(w.text || '')}</textarea></label><label class="f"><span>Line under it (optional)</span><input type="text" id="wCap" maxlength="120" value="${esc(w.caption || '')}"></label><p class="muted small" style="margin:0">Each team's score is the value with its name: set it on Screens → Now serving, with the API, Telnet (<code>COUNTER Home SET 3</code>) or the webhook address.</p>`,
      wayfinding: `<label class="f"><span>Up to 8 lines: the way (left, right, ahead, back, upstairs, downstairs, lift) and the place</span><textarea id="wTx" rows="5" maxlength="600" placeholder="left Toilets&#10;right Lifts&#10;ahead Food court">${esc(w.text || '')}</textarea></label>`,
      gauge: `<div class="g2"><label class="f"><span>Value to show</span><input type="text" id="wN" maxlength="40" value="${esc(w.name || '')}" placeholder="Solar power"></label><label class="f"><span>Unit</span><input type="text" id="wBs" maxlength="8" value="${esc(w.base || '')}" placeholder="kW"></label>
        <label class="f"><span>Range</span><input type="text" id="wTx" value="${esc(w.text || '0 - 100')}"></label><label class="f"><span>Line under it (optional)</span><input type="text" id="wCap" maxlength="200" value="${esc(w.caption || '')}"></label></div>`,
      spotlight: `<label class="f"><span>Photo (from the media library)</span><select id="wN">${DG.media.filter(m => m.type === 'image').map(m => `<option value="${esc(m.id)}"${w.name === m.id ? ' selected' : ''}>${esc(m.name)}</option>`).join('') || '<option value="">Upload a photo to the media library first</option>'}</select></label>
        <label class="f"><span>Name, then up to 3 lines</span><textarea id="wTx" rows="4" maxlength="800" placeholder="Anjali Nair&#10;Employee of the month&#10;Accounts · 5 years with us">${esc(w.text || '')}</textarea></label>`,
      testimonial: `<label class="f"><span>One review per line, with " — name" at the end</span><textarea id="wTx" rows="6" maxlength="15000" placeholder="Best service in town! — Ramesh K.">${esc(w.text || '')}</textarea></label><label class="f"><span>Seconds each</span><input type="number" id="wEv" min="4" max="600" value="${w.every || 12}"></label>`,
      status: `<label class="f"><span>Value that holds the status</span><input type="text" id="wN" maxlength="40" value="${esc(w.name || 'Shop')}"></label><label class="f"><span>States, one per line: value = colour (green, amber, red, blue, grey), and what to say</span><textarea id="wTx" rows="4" maxlength="900" placeholder="Open = green, Come in!&#10;Busy = amber, Short wait&#10;Closed = red, Back at 2 pm">${esc(w.text || '')}</textarea></label>`,
      deadlines: `<label class="f"><span>One per line: year-month-day and what</span><textarea id="wTx" rows="6" maxlength="1200" placeholder="2027-01-31 GST return&#10;2027-03-31 Year-end close">${esc(w.text || '')}</textarea></label>`,
      pricetag: `<label class="f"><span>Product</span><input type="text" id="wTx" maxlength="80" value="${esc(w.text || '')}"></label><div class="g2"><label class="f"><span>Price now</span><input type="text" id="wTo" maxlength="20" value="${esc(w.to || '')}"></label><label class="f"><span>Old price (optional)</span><input type="text" id="wDone" maxlength="20" value="${esc(w.doneText || '')}"></label>
        <label class="f"><span>Currency sign</span><input type="text" id="wBs" maxlength="4" value="${esc(w.base || '₹')}"></label><label class="f"><span>Picture (optional)</span><select id="wN"><option value="">No picture</option>${DG.media.filter(m => m.type === 'image').map(m => `<option value="${esc(m.id)}"${w.name === m.id ? ' selected' : ''}>${esc(m.name)}</option>`).join('')}</select></label></div><label class="f"><span>Line under it (optional)</span><input type="text" id="wCap" maxlength="200" value="${esc(w.caption || '')}"></label>`,
      greet: `<label class="f"><span>Words, one per line (empty = Welcome in 9 languages)</span><textarea id="wTx" rows="5" maxlength="1200">${esc(w.text || '')}</textarea></label><div class="g2"><label class="f"><span>Seconds each</span><input type="number" id="wEv" min="2" max="60" value="${w.every || 3}"></label><label class="f"><span>Line under it (optional)</span><input type="text" id="wCap" maxlength="200" value="${esc(w.caption || '')}"></label></div>`,
      counter: `<label class="f"><span>Counter name</span><input type="text" id="wN" maxlength="40" value="${esc(w.name || 'Counter 1')}" list="wNl"><datalist id="wNl">${Object.keys(DG.counters || {}).map(k => `<option value="${esc(k)}">`).join('')}</datalist></label><label class="f"><span>Line under the number (optional)</span><input type="text" id="wCap" maxlength="200" value="${esc(w.caption || 'Please go to counter 1')}"></label><p class="muted small" style="margin:0">Move it on from Sign Pro → Screens (Now serving), Telnet <code>COUNTER "Counter 1" NEXT</code> or the API. Screens show the new number within 5 seconds.</p>` }[t];
    const ov = dgOverlay(`<div class="modal"><h2>${esc(meta[2])}</h2><label class="f"><span>Title${t === 'clock' ? ' (not shown)' : ''}</span><input type="text" id="wT" maxlength="120" value="${esc(w.title || '')}" placeholder="${esc(meta[2])}"></label>${f}
      <div class="row small" style="gap:10px;align-items:center;flex-wrap:wrap">Colours <label class="row" style="gap:4px;align-items:center">background <input type="color" id="wBg" value="${esc(w.bg)}"></label><label class="row" style="gap:4px;align-items:center">text <input type="color" id="wFg" value="${esc(w.fg)}"></label><label class="row" style="gap:4px;align-items:center">highlight <input type="color" id="wAc" value="${esc(w.accent)}"></label></div>
      <p class="err" id="wE"></p><div class="acts"><button type="button" class="btn" data-close>Cancel</button><button type="button" class="btn pri" id="wOk">${w0 ? 'Save' : 'Add'}</button></div></div>`);
    const q = s => ov.querySelector(s);
    q('[data-close]').onclick = () => ov.remove();
    // 16 Dec 2026 (R1): parts of a form that depend on a choice.
    if (q('#wMd') && q('#wTxL') && q('#wUL')) { const sw = () => { const m = q('#wMd').value; q('#wTxL').style.display = m === 'text' ? '' : 'none'; q('#wUL').style.display = m === 'text' ? 'none' : ''; }; q('#wMd').onchange = sw; sw(); }
    if (q('#wQb')) { const go = async () => { q('#wQr').innerHTML = '<span class="muted small">Searching…</span>'; try { const r = await api('GET', '/api/ds/geocode?q=' + encodeURIComponent(q('#wQ').value));
        q('#wQr').innerHTML = r.length ? r.map((x, i) => `<button type="button" class="chip" data-g="${i}">${esc([x.name, x.region, x.country].filter(Boolean).join(', '))}</button>`).join('') : '<span class="muted small">Nothing found</span>';
        q('#wQr').querySelectorAll('[data-g]').forEach(b => b.onclick = () => { const x = r[+b.dataset.g]; q('#wLat').value = x.lat; q('#wLon').value = x.lon; q('#wPl').value = x.name; q('#wSel').textContent = 'Chosen: ' + b.textContent; }); }
      catch (e) { q('#wQr').innerHTML = `<span class="small" style="color:var(--bad)">${esc(e.message)}</span>`; } };
      q('#wQb').onclick = go; q('#wQ').onkeydown = e => { if (e.key === 'Enter') { e.preventDefault(); go(); } }; }
    q('#wOk').onclick = () => { const v = id => q(id) ? q(id).value : undefined;
      const out = { type: t, title: v('#wT').trim(), bg: v('#wBg'), fg: v('#wFg'), accent: v('#wAc'), h24: q('#wH24') ? q('#wH24').checked : false, sound: q('#wSnd') ? q('#wSnd').checked : undefined, caption: v('#wCap') || '', url: (v('#wU') || '').trim(), to: v('#wTo') || '', doneText: v('#wDone') || '', name: (v('#wN') || '').trim(), lat: +v('#wLat') || 0, lon: +v('#wLon') || 0, place: v('#wPl') || '' };
      Object.assign(out, { text: v('#wTx') ?? '', mode: v('#wMd') || '', opt: v('#wOp') || '', base: v('#wBs') || '', refresh: q('#wRf') ? +v('#wRf') : 0, zoom: +v('#wZm') || 100, scroll: +v('#wSc') || 0, left: +v('#wLf') || 0, every: +v('#wEv') || 0 });
      if (t === 'dates') out.opt = [...ov.querySelectorAll('.wCal:checked')].map(x => x.value).join(',');
      if (t === 'rates') out.text = [...ov.querySelectorAll('.wCur:checked')].map(x => x.value).join(',');
      if (t === 'worldclock') { out.text = [...ov.querySelectorAll('.wZn:checked')].map(x => x.value).slice(0, 8).join('\n'); if (!out.text) return q('#wE').textContent = 'Choose at least one city.'; }
      if (t === 'prayer' && !out.lat) return q('#wE').textContent = 'Search for the city and choose it.';
      if (['dashboard', 'events', 'slides', 'menu'].includes(t) && !/^https?:\/\//.test(out.url)) return q('#wE').textContent = 'Paste the whole link, starting with https://';
      if (t === 'safety' && !out.to) return q('#wE').textContent = 'Choose the date.';
      if (t === 'weather' && !out.lat) return q('#wE').textContent = 'Search for the city and choose it.';
      if (['forecast', 'aqi', 'sun', 'map'].includes(t) && !out.lat) return q('#wE').textContent = 'Search for the place and choose it.';
      if (['review', 'kpi', 'leaderboard', 'snapshot'].includes(t) && !/^https?:\/\//.test(out.url)) return q('#wE').textContent = 'Paste the whole link, starting with http:// or https://';
      if (t === 'snapshot' || t === 'map') out.zoom = +v('#wZm') || 0;
      if (['wifi', 'value'].includes(t) && !out.name) return q('#wE').textContent = t === 'wifi' ? 'Type the network name.' : 'Name the value.';
      if (t === 'countdown' && !out.to) return q('#wE').textContent = 'Choose the date and time.';
      if (['rss', 'sheet', 'youtube'].includes(t) && !/^https?:\/\//.test(out.url)) return q('#wE').textContent = 'Type the whole address, starting with https://';
      if (t === 'qr' && !out.url) return q('#wE').textContent = 'Type the link or text.';
      if (t === 'counter' && !out.name) return q('#wE').textContent = 'Name the counter.';
      ov.remove(); done(out); };
  };
  if (w0) return pick(w0.type);
  const ov = dgOverlay(`<div class="modal wide"><h2>Add a widget</h2><div class="dgwgrid">${DG_WIDGETS.map(([k, i, n, d]) => `<button type="button" class="dgwc" data-w="${k}"><b>${i}</b><span><strong>${esc(n)}</strong><span class="muted small">${esc(d)}</span></span></button>`).join('')}</div><div class="acts"><button type="button" class="btn" data-close>Cancel</button></div></div>`);
  ov.querySelector('[data-close]').onclick = () => ov.remove();
  ov.querySelectorAll('[data-w]').forEach(b => b.onclick = () => { ov.remove(); pick(b.dataset.w); });
}
// 18 Dec 2026 (R3): live input: an HDMI capture stick on the player, a live stream, an IP camera or YouTube Live.
function dgLiveForm(it0, done) {
  const it = Object.assign({ text: 'capture', url: '', title: '', secs: 0, mute: true, fit: 'contain' }, it0 || {});
  const ov = dgOverlay(`<div class="modal"><h2>🔴 Live input</h2>
    <label class="f"><span>From</span><select id="lvM">${[['capture', 'HDMI capture stick on the player (USB)'], ['hls', 'Live stream (HLS .m3u8 from an encoder or a service)'], ['rtsp', 'IP camera (RTSP, through this controller)'], ['youtube', 'YouTube Live']].map(([k, l]) => `<option value="${k}"${it.text === k ? ' selected' : ''}>${l}</option>`).join('')}</select></label>
    <label class="f"><span>Name</span><input type="text" id="lvT" maxlength="120" value="${esc(it.title)}" placeholder="Set-top box / Lobby camera / Live match"></label>
    <label class="f" id="lvUL"><span id="lvUT"></span><input type="text" id="lvU" value="${esc(it.url)}"></label>
    <div class="g2"><label class="f"><span>Seconds on screen (0 = until the next change)</span><input type="number" id="lvS" min="0" max="86400" value="${it.secs || 0}"></label><label class="ck" style="align-self:end"><input type="checkbox" id="lvA"${it.mute === false ? ' checked' : ''}> Sound</label></div>
    <p class="muted small" id="lvH" style="margin:0"></p>
    <p class="muted small" style="margin:0">Protected content (most pay-TV boxes, Netflix and Blu-ray, which use HDCP) shows black through a capture stick: that is by design. Showing TV channels to the public can need a licence from the broadcaster or a collecting society; that is the screen owner's responsibility.</p><p class="err" id="lvE"></p>
    <div class="acts"><button type="button" class="btn" data-close>Cancel</button><button type="button" class="btn pri" id="lvOk">${it0 ? 'Save' : 'Add'}</button></div></div>`);
  const q = s => ov.querySelector(s);
  const mode = () => { const m = q('#lvM').value;
    q('#lvUT').textContent = { capture: 'Capture device (optional: part of its name, e.g. "USB Video"; empty = the capture stick found)', hls: 'Stream address (.m3u8)', rtsp: 'Camera stream address (rtsp://user:password@192.168.1.64:554/…)', youtube: 'YouTube Live link' }[m];
    q('#lvU').placeholder = { capture: 'USB Video', hls: 'https://…/live/index.m3u8', rtsp: 'rtsp://192.168.1.64:554/Streaming/Channels/101', youtube: 'https://www.youtube.com/live/…' }[m];
    q('#lvH').textContent = { capture: 'A USB HDMI capture stick (UVC, "USB video") on the Android box, Windows PC or Linux player. The first time, the player asks once to use it. Expect a short delay (about 0.1 to 0.25 s).', hls: 'Plays on every player; a few seconds behind live.', rtsp: 'This controller turns the camera\'s stream into one the screens can play (needs ffmpeg, which comes with Wall Pro on Windows). H.264 cameras work best.', youtube: 'A public or unlisted live broadcast. The screen needs internet.' }[m]; };
  q('#lvM').onchange = mode; mode();
  if (q('#lvM').value === 'rtsp') api('GET', '/api/ds/live/ffmpeg').then(r => { if (!r.ffmpeg) q('#lvE').textContent = 'This controller has no ffmpeg yet, so cameras (RTSP) cannot be turned into a stream here.'; }).catch(() => { });
  q('[data-close]').onclick = () => ov.remove();
  q('#lvOk').onclick = () => { const m = q('#lvM').value, u = q('#lvU').value.trim();
    if (m === 'hls' && !/^https?:\/\/\S+$/.test(u)) return q('#lvE').textContent = 'Paste the stream address, starting with https://';
    if (m === 'rtsp' && !/^rtsps?:\/\/\S+$/.test(u)) return q('#lvE').textContent = 'Paste the camera address, starting with rtsp://';
    if (m === 'youtube' && !/(youtube\.com|youtu\.be)\//.test(u)) return q('#lvE').textContent = 'Paste the YouTube Live link.';
    ov.remove(); done({ ...it, id: it.id || '', kind: 'live', text: m, url: u, title: q('#lvT').value.trim(), secs: +q('#lvS').value || 0, mute: !q('#lvA').checked, fit: it.fit || 'contain', transition: it.transition || 'fade' }); };
}
function dgWebForm(it0, done) {
  const it = Object.assign({ url: '', secs: 30, refresh: 0, zoom: 100, scroll: 0 }, it0 || {});
  const ov = dgOverlay(`<div class="modal"><h2>Web page</h2><label class="f"><span>Address</span><input type="url" id="wbU" placeholder="https://…" value="${esc(it.url)}"></label>
    <div class="g2"><label class="f"><span>Seconds on screen</span><input type="number" id="wbS" min="5" max="86400" value="${it.secs}"></label><label class="f"><span>Reload every (minutes, 0 = never)</span><input type="number" id="wbR" min="0" max="1440" value="${it.refresh || 0}"></label>
    <label class="f"><span>Zoom %</span><input type="number" id="wbZ" min="25" max="400" value="${it.zoom || 100}"></label><label class="f"><span>Scroll down (pixels)</span><input type="number" id="wbC" min="0" max="20000" value="${it.scroll || 0}"></label></div>
    <p class="muted small" style="margin:0">Some sites do not allow being shown inside another page; preview to check.</p><p class="err" id="wbE"></p>
    <div class="acts"><button type="button" class="btn" data-close>Cancel</button><button type="button" class="btn pri" id="wbOk">${it0 ? 'Save' : 'Add'}</button></div></div>`);
  const q = s => ov.querySelector(s);
  q('[data-close]').onclick = () => ov.remove();
  q('#wbOk').onclick = () => { const u = q('#wbU').value.trim(); if (!/^https?:\/\/\S+$/.test(u)) return q('#wbE').textContent = 'Type the whole address, starting with https://';
    ov.remove(); done({ ...it, id: it.id || '', kind: 'web', url: u, secs: +q('#wbS').value || 30, refresh: +q('#wbR').value || 0, zoom: +q('#wbZ').value || 100, scroll: +q('#wbC').value || 0, transition: it.transition || 'fade' }); };
}
// 18 Dec 2026 (R3): Canva import. The share link plays the design through Canva's player (needs the internet at the
// screen); for screens without internet, download from Canva as MP4, PNG or PDF and add it from the media library.
function dgCanvaForm(done) {
  const ov = dgOverlay(`<div class="modal"><h2>Canva design</h2>
    <ol class="small" style="margin:0 0 8px 18px;padding:0;line-height:1.6"><li>In Canva, open the design and choose <b>Share</b> → <b>More</b> → <b>Embed</b> (or <b>Public view link</b>).</li><li>Copy the link and paste it here.</li></ol>
    <label class="f"><span>Canva link</span><input type="url" id="cvU" placeholder="https://www.canva.com/design/…/view"></label>
    <div class="g2"><label class="f"><span>Seconds on screen</span><input type="number" id="cvS" min="5" max="86400" value="15"></label><label class="f"><span>Name (optional)</span><input type="text" id="cvN" maxlength="100" placeholder="Canva design"></label></div>
    <p class="muted small" style="margin:0">Animated and video designs play as made. The screen needs the internet for this. For a screen without internet: in Canva choose <b>Share</b> → <b>Download</b> as MP4 video, PNG or PDF, then upload it to the media library.</p><p class="err" id="cvE"></p>
    <div class="acts"><button type="button" class="btn" data-close>Cancel</button><button type="button" class="btn pri" id="cvOk">Add</button></div></div>`);
  const q = s => ov.querySelector(s);
  q('[data-close]').onclick = () => ov.remove();
  q('#cvOk').onclick = async () => {
    try { const r = await api('POST', '/api/ds/canva', { url: q('#cvU').value.trim() });
      ov.remove(); done({ id: '', kind: 'web', url: r.url, title: q('#cvN').value.trim() || 'Canva design', secs: +q('#cvS').value || 15, refresh: 0, zoom: 100, scroll: 0, transition: 'fade' }); }
    catch (e) { q('#cvE').textContent = e.message; }
  };
  setTimeout(() => q('#cvU').focus(), 50);
}
// "Now serving" counters on the Screens page.
function dgCounters() {
  const names = [...new Set([...Object.keys(DG.counters || {}), ...DG.playlists.flatMap(p => p.items.filter(i => i.kind === 'widget' && i.widget?.type === 'counter').map(i => i.widget.name))])];
  if (!names.length) return '';
  return `<div class="panel card"><b>Now serving</b><div class="dgctrs">${names.map(n => `<div class="dgctr"><span class="muted small">${esc(n)}</span><b>${esc((DG.counters || {})[n] || '–')}</b>
    <div class="row" style="gap:4px"><button class="btn sm" data-dg="ctr" data-id="${esc(n)}" data-v="prev">−</button><button class="btn sm pri" data-dg="ctr" data-id="${esc(n)}" data-v="next">Next ›</button><button class="btn sm" data-dg="ctr" data-id="${esc(n)}" data-v="set">Set…</button></div></div>`).join('')}</div></div>`;
}

// ---------- 13 Dec 2026: Sign Pro alerts to the people in charge ----------
let DGN = null;
async function dgNotify() {
  const b = $('#dgBody'); if (!b) return;
  try { DGN = await api('GET', '/api/ds/notify'); } catch (e) { b.innerHTML = `<div class="note warn">${esc(e.message)}</div>`; return; }
  const n = DGN, ed = can(3), C = JSON.parse(JSON.stringify(n.contacts));
  const row = (c, i) => `<tr data-ci="${i}"><td><input type="text" data-c="name" value="${esc(c.name)}" placeholder="Name" maxlength="60"${ed ? '' : ' disabled'}></td><td><input type="email" data-c="email" value="${esc(c.email)}" placeholder="name@company.com"${ed ? '' : ' disabled'}></td>
    <td><input type="tel" data-c="whatsApp" value="${esc(c.whatsApp)}" placeholder="98470 12345"${ed ? '' : ' disabled'}></td><td><input type="text" data-c="groups" value="${esc((c.groups || []).join(', '))}" placeholder="every screen" list="dgGroupsN"${ed ? '' : ' disabled'}></td>
    <td class="acts">${ed ? `<button type="button" class="btn sm" data-ntest="${i}">Test</button><button type="button" class="btn sm dan" data-nrm="${i}">✕</button>` : ''}</td></tr>`;
  b.innerHTML = `<div class="panel card"><label class="ck"><input type="checkbox" id="nOn"${n.on ? ' checked' : ''}${ed ? '' : ' disabled'}> <b>Tell the people below when a screen needs attention</b></label>
    <div class="g2" style="margin-top:10px"><label class="f"><span>A screen is offline for more than (minutes)</span><input type="number" id="nOff" min="2" max="1440" value="${n.offlineMin}"${ed ? '' : ' disabled'}></label>
      <label class="ck" style="align-self:end"><input type="checkbox" id="nBack"${n.back ? ' checked' : ''}${ed ? '' : ' disabled'}> Also when it is back online</label>
      <label class="f"><span>Storage left is below (MB)</span><input type="number" id="nSt" min="0" value="${n.storageMb}"${ed ? '' : ' disabled'}></label>
      <label class="f"><span>The box is hotter than (°C, 0 = never)</span><input type="number" id="nT" min="0" max="150" value="${n.tempC}"${ed ? '' : ' disabled'}></label></div>
    <p class="muted small" style="margin:4px 0 0">A screen outside its screen hours is not reported as offline. Storage and heat are reported at most twice a day per screen.</p></div>
  <div class="panel card"><h3 style="margin-top:0">Who hears about it</h3><datalist id="dgGroupsN">${DG.groups.map(g => `<option value="${esc(g)}">`).join('')}</datalist>
    <table class="dgntab"><thead><tr><th>Name</th><th>Email</th><th>WhatsApp</th><th>Screen groups (empty = all)</th><th></th></tr></thead><tbody id="nC">${C.map(row).join('')}</tbody></table>
    ${ed ? '<button type="button" class="btn sm" id="nAdd">+ Add a person</button>' : ''}
    <p class="muted small" style="margin:8px 0 0">${n.mail ? 'Email goes through the mail server set under System → Alerts.' : '⚠ Email needs a mail server: set it under System → Alerts.'} A branch manager can be given only the screens of their group.</p></div>
  <div class="panel card"><h3 style="margin-top:0">WhatsApp gateway</h3><p class="muted small" style="margin:0 0 8px">Sign Pro sends WhatsApp messages through your WhatsApp provider (for example Interakt, AiSensy, Wati, Gupshup or the Meta Cloud API). Paste the send address your provider gives you, with <code>{to}</code> where the number goes and <code>{text}</code> where the message goes.</p>
    <label class="f"><span>Send address${n.waSet ? ` (set: ${esc(n.waShown)}; leave empty to keep it)` : ''}</span><input type="text" id="nWa" placeholder="https://api.provider.com/send?apikey=YOUR_KEY&to={to}&text={text}"${ed ? '' : ' disabled'}></label>
    <div class="g2"><label class="f"><span>Method</span><select id="nWm"${ed ? '' : ' disabled'}><option${n.waMethod === 'GET' ? ' selected' : ''}>GET</option><option${n.waMethod === 'POST' ? ' selected' : ''}>POST</option></select></label>
      <label class="f"><span>Country code for local numbers</span><input type="text" id="nCc" maxlength="4" value="${esc(n.country)}"${ed ? '' : ' disabled'}></label></div>
    <label class="f" id="nWbL"${n.waMethod === 'POST' ? '' : ' style="display:none"'}><span>Body for POST (JSON, with {to} and {text})</span><textarea id="nWb" rows="3"${ed ? '' : ' disabled'} placeholder='{"phone":"{to}","message":"{text}"}'>${esc(n.waBody)}</textarea></label>
    ${n.waSet && ed ? '<label class="ck small"><input type="checkbox" id="nWaX"> Remove the WhatsApp gateway</label>' : ''}</div>
  ${ed ? '<div class="row" style="gap:8px;margin-bottom:12px"><button class="btn pri" id="nSave">Save alerts</button></div>' : ''}
  <div class="panel card"><h3 style="margin-top:0">Recent alerts</h3>${n.recent.length ? `<table class="stack"><tbody>${n.recent.map(r => `<tr><td class="muted small" style="white-space:nowrap">${esc(fmtTime(r.at))}</td><td>${esc(r.text)}<div class="muted small">${esc(r.result || 'no one to tell')}</div></td></tr>`).join('')}</tbody></table>` : '<p class="muted" style="margin:0">None yet.</p>'}</div>`;
  if (!ed) return;
  const sync = () => $$('#nC tr').forEach(tr => { const c = C[+tr.dataset.ci]; tr.querySelectorAll('[data-c]').forEach(f => c[f.dataset.c] = f.dataset.c === 'groups' ? f.value.split(',').map(x => x.trim()).filter(Boolean) : f.value.trim()); });
  const redraw = () => { $('#nC').innerHTML = C.map(row).join(''); wire(); };
  const wire = () => { $$('[data-nrm]').forEach(x => x.onclick = () => { sync(); C.splice(+x.dataset.nrm, 1); redraw(); });
    $$('[data-ntest]').forEach(x => x.onclick = async () => { sync(); const c = C[+x.dataset.ntest]; x.disabled = true; try { const r = await api('POST', '/api/ds/notify/test', c); toast(r.result || 'Nothing to send'); } catch (e) { fail(e); } x.disabled = false; }); };
  wire();
  $('#nAdd').onclick = () => { sync(); C.push({ name: '', email: '', whatsApp: '', groups: [] }); redraw(); };
  $('#nWm').onchange = () => $('#nWbL').style.display = $('#nWm').value === 'POST' ? '' : 'none';
  $('#nSave').onclick = async () => { sync();
    const body = { on: $('#nOn').checked, offlineMin: +$('#nOff').value, back: $('#nBack').checked, storageMb: +$('#nSt').value, tempC: +$('#nT').value, contacts: C, waMethod: $('#nWm').value, waBody: $('#nWb').value, country: $('#nCc').value };
    if ($('#nWa').value.trim()) body.waUrl = $('#nWa').value.trim(); if ($('#nWaX') && $('#nWaX').checked) body.waUrl = '';
    try { await api('PUT', '/api/ds/notify', body); toast('Alerts saved'); dgNotify(); } catch (e) { fail(e); } };
}

// ---------- 13 Dec 2026: Sign Pro approvals ----------
// ---------- 18 Dec 2026 (Sign Pro R4): ad sales ----------
// Advertisers book slots in the "ad break" (a playlist item) on screen groups for some days, at the price card's rate.
// Full breaks are sold out; bookings by editors wait for an approver; each campaign has its proof-of-play report and
// an invoice that exports to the ERP.
const AD_ST = { draft: ['Draft', 'off'], pending: ['Waiting for approval', 'warn'], approved: ['Approved', ''], rejected: ['Turned down', 'bad'] };
async function dgAds() {
  const b = $('#dgBody'); if (!b) return;
  let A; try { A = await api('GET', '/api/ds/ads'); } catch (e) { b.innerHTML = `<div class="note warn">${esc(e.message)}</div>`; return; }
  DG.ads = A; const tab = U.adTab || 'campaigns', cur = A.settings.currency, money = n => `${esc(cur)} ${(+n || 0).toLocaleString(undefined, { maximumFractionDigits: 2 })}`;
  const advName = id => (A.advertisers.find(x => x.id === id) || {}).name || '';
  const tabs = [['campaigns', 'Campaigns'], ['calendar', 'Booking calendar'], ['advertisers', 'Advertisers'], ...(A.invoices ? [['invoices', 'Invoices']] : []), ...(can(3) ? [['card', 'Ad break and prices']] : [])];
  const head = `<div class="row" style="gap:6px;flex-wrap:wrap;margin-bottom:10px">${tabs.map(([k, l]) => `<button class="chip${k === tab ? ' on' : ''}" data-adt="${k}">${l}</button>`).join('')}<span class="sp"></span>
    ${A.canEdit ? `<button class="btn" data-ad="adv">Add advertiser</button><button class="btn pri" data-ad="new">Book a campaign</button>` : ''}</div>
    <div class="panel card" style="margin-bottom:10px"><p class="muted small" style="margin:0">Put an <b>📢 Ad break</b> in the playlists that carry adverts. Each break has <b>${A.settings.slots} slots</b>; a campaign books some of them on some screens for some days. When all slots are booked, those screens are sold out for those days.</p></div>`;
  let body = '';
  if (tab === 'campaigns') {
    const pend = A.campaigns.filter(c => c.status === 'pending');
    body = (pend.length && A.canApprove ? `<div class="panel card dgwait">⏳ ${pend.length} campaign${pend.length > 1 ? 's' : ''} waiting for your approval</div>` : '') +
      (A.campaigns.length ? `<div class="panel scroll"><table class="stack"><thead><tr><th>Campaign</th><th>Days</th><th>Slots</th><th>Screens</th><th>Price</th><th>Status</th><th></th></tr></thead><tbody>${A.campaigns.map(c => `<tr>
        <td><b>${esc(c.name)}</b><div class="muted small">${esc(c.advertiserName)}${c.running ? ' · <span style="color:var(--ok,#2f8f5b)">● on air</span>' : c.ended ? ' · ended' : ''}</div></td>
        <td class="small">${esc(c.from)} → ${esc(c.until)}<div class="muted">${c.days} day${c.days > 1 ? 's' : ''}</div></td><td>${c.slots} of ${A.settings.slots}</td>
        <td class="small">${c.screens}<div class="muted">${esc(c.groups.length ? c.groups.join(', ') : c.players.length ? c.players.length + ' chosen' : 'every screen')}</div></td>
        <td class="small">${money(c.price)}${c.discount ? `<div class="muted">${c.discount}% off</div>` : ''}</td>
        <td><span class="pill ${AD_ST[c.status][1]}">${AD_ST[c.status][0]}</span>${c.invoice ? '<div class="muted small">invoiced</div>' : ''}</td>
        <td class="acts">${c.status === 'pending' && A.canApprove ? `<button class="btn sm pri" data-ad="approve" data-id="${esc(c.id)}">Approve</button><button class="btn sm" data-ad="reject" data-id="${esc(c.id)}">Turn down</button>` : ''}
          ${A.canEdit ? `<button class="btn sm" data-ad="edit" data-id="${esc(c.id)}">Edit</button>` : ''}<button class="btn sm" data-ad="report" data-id="${esc(c.id)}">Proof of play</button>
          ${A.canEdit && c.status === 'approved' ? `<button class="btn sm" data-ad="send" data-id="${esc(c.id)}" title="E-mail the report to the advertiser">Send report</button>${!c.invoice && A.invoices ? `<button class="btn sm" data-ad="invoice" data-id="${esc(c.id)}">Invoice</button>` : ''}<button class="btn sm" data-ad="stop" data-id="${esc(c.id)}">Stop</button>` : ''}
          ${A.canEdit && !c.invoice ? `<button class="btn sm" data-ad="del" data-id="${esc(c.id)}">Delete</button>` : ''}</td></tr>`).join('')}</tbody></table></div>`
        : `<div class="panel card"><p style="margin:0">No campaigns yet. Add an advertiser, then <b>Book a campaign</b>.</p></div>`);
  }
  if (tab === 'advertisers') body = A.advertisers.length ? `<div class="panel scroll"><table class="stack"><thead><tr><th>Advertiser</th><th>Contact</th><th>E-mail</th><th>Tax ID</th><th>Campaigns</th><th></th></tr></thead><tbody>${A.advertisers.map(a => `<tr><td><b>${esc(a.name)}</b>${a.erpCustomer ? `<div class="muted small">ERP: ${esc(a.erpCustomer)}</div>` : ''}</td><td>${esc(a.contact)}<div class="muted small">${esc(a.phone)}</div></td><td class="small">${esc(a.email)}</td><td class="small">${esc(a.taxId)}</td><td>${A.campaigns.filter(c => c.advertiser === a.id).length}</td>
      <td class="acts">${A.canEdit ? `<button class="btn sm" data-ad="advedit" data-id="${esc(a.id)}">Edit</button><button class="btn sm" data-ad="advdel" data-id="${esc(a.id)}">Delete</button>` : ''}</td></tr>`).join('')}</tbody></table></div>` : '<div class="panel card muted">No advertisers yet.</div>';
  if (tab === 'invoices') body = `<div class="panel card row" style="gap:8px;flex-wrap:wrap;align-items:center"><b>Export to the ERP</b><span class="muted small">CSV for any accounts package, or Sales Invoices for ERPNext (Data Import or the API).</span><span class="sp"></span>
      <a class="btn sm" href="/api/ds/ads/invoices.csv?new=1" download>CSV (not exported yet)</a><a class="btn sm" href="/api/ds/ads/invoices.erpnext.json?new=1" download="ad-invoices-erpnext.json">ERPNext JSON (not exported yet)</a><a class="btn sm" href="/api/ds/ads/invoices.csv" download>CSV (all)</a>
      ${A.invoices.some(i => !i.exported) ? '<button class="btn sm" data-ad="exported">Mark all as exported</button>' : ''}</div>` +
    (A.invoices.length ? `<div class="panel scroll"><table class="stack"><thead><tr><th>Invoice</th><th>Date</th><th>Advertiser</th><th>For</th><th>Net</th><th>Tax</th><th>Total</th><th></th></tr></thead><tbody>${A.invoices.map(i => `<tr><td><b>${esc(i.no)}</b>${i.exported ? ' <span class="pill off">exported</span>' : ''}</td><td>${esc(i.date)}</td><td>${esc(advName(i.advertiser))}</td><td class="small">${esc(i.text)}</td><td>${money(i.net)}</td><td>${money(i.tax)}</td><td><b>${money(i.total)}</b></td>
      <td class="acts"><a class="btn sm" href="/api/ds/ads/invoices/${esc(i.id)}" target="_blank">Print</a></td></tr>`).join('')}</tbody></table></div>` : '<div class="panel card muted">No invoices yet. Approved campaigns get an <b>Invoice</b> button.</div>');
  if (tab === 'card') body = `<form class="panel card" id="adCard"><h3 style="margin-top:0">Ad break</h3>
      <div class="g2"><label class="f"><span>Slots in each ad break</span><input type="number" id="acS" min="1" max="60" value="${A.settings.slots}"></label><label class="f"><span>Currency</span><input type="text" id="acC" maxlength="3" value="${esc(cur)}"></label></div>
      <label class="ck"><input type="checkbox" id="acA"${A.settings.approval ? ' checked' : ''}> Campaigns booked by editors wait for an approver</label>
      <h3>Price card</h3><p class="muted small" style="margin:0">Price of one slot on one screen for one day. A screen in several groups takes its dearest group's price; other screens take the default.</p>
      <div id="acR">${A.settings.rates.map(r => `<div class="row acr" style="gap:6px;margin-top:6px"><input type="text" class="acG" value="${esc(r.group)}" placeholder="Default (every other screen)"${r.group ? '' : ' readonly'} list="acGl" style="flex:1"><input type="number" class="acP" min="0" step="0.01" value="${r.perSlotDay}" style="width:130px">${r.group ? '<button type="button" class="btn sm acX">✕</button>' : ''}</div>`).join('')}</div>
      <datalist id="acGl">${[...new Set(DG.players.flatMap(p => p.groups || []))].map(g => `<option value="${esc(g)}">`).join('')}</datalist>
      <div class="row" style="margin-top:6px"><button type="button" class="btn sm" id="acAdd">+ Price for a screen group</button></div>
      <h3>Invoices</h3><div class="g2"><label class="f"><span>Tax name</span><input type="text" id="acTn" value="${esc(A.settings.taxName)}"></label><label class="f"><span>Tax %</span><input type="number" id="acT" min="0" max="50" step="0.01" value="${A.settings.taxPct}"></label>
        <label class="f"><span>Invoice number starts with</span><input type="text" id="acIp" value="${esc(A.settings.invoicePrefix)}"></label><label class="f"><span>ERP item code</span><input type="text" id="acEi" value="${esc(A.settings.erpItem)}"></label></div>
      <label class="f"><span>Seller (on invoices and reports)</span><input type="text" id="acSe" value="${esc(A.settings.seller)}" placeholder="Your company name, address and tax number"></label>
      <p class="err" id="acE"></p><div class="row"><button class="btn pri">Save</button></div></form>`;
  if (tab === 'calendar') body = '<div id="adCal"><div class="panel card muted">Loading…</div></div>';
  b.innerHTML = head + body;
  b.querySelectorAll('[data-adt]').forEach(x => x.onclick = () => { U.adTab = x.dataset.adt; dgAds(); });
  if (tab === 'calendar') adCalendar(U.adFrom || new Date().toISOString().slice(0, 10));
  if (tab === 'card') {
    const f = $('#adCard');
    $('#acAdd').onclick = () => { $('#acR').insertAdjacentHTML('beforeend', `<div class="row acr" style="gap:6px;margin-top:6px"><input type="text" class="acG" list="acGl" placeholder="Screen group" style="flex:1"><input type="number" class="acP" min="0" step="0.01" value="0" style="width:130px"><button type="button" class="btn sm acX">✕</button></div>`); wireX(); };
    const wireX = () => f.querySelectorAll('.acX').forEach(x => x.onclick = () => x.closest('.acr').remove()); wireX();
    f.onsubmit = async e => { e.preventDefault();
      try { const r = await api('PUT', '/api/ds/ads/settings', { slots: +$('#acS').value, currency: $('#acC').value.trim(), approval: $('#acA').checked, taxName: $('#acTn').value.trim(), taxPct: +$('#acT').value, invoicePrefix: $('#acIp').value.trim(), erpItem: $('#acEi').value.trim(), seller: $('#acSe').value.trim(),
          rates: [...f.querySelectorAll('.acr')].map(x => ({ group: x.querySelector('.acG').value.trim(), perSlotDay: +x.querySelector('.acP').value })).filter((x, i) => i === 0 || x.group) });
        toast(r.warn || 'Saved', r.warn ? 'warn' : undefined); dgAds(); } catch (err) { $('#acE').textContent = err.message; } };
  }
  b.querySelectorAll('[data-ad]').forEach(x => x.onclick = async () => {
    const k = x.dataset.ad, id = x.dataset.id, c = A.campaigns.find(y => y.id === id);
    try {
      if (k === 'new' || k === 'edit') return adCampaign(c, A);
      if (k === 'adv' || k === 'advedit') return adAdvertiser(A.advertisers.find(y => y.id === id), () => dgAds());
      if (k === 'advdel') { if (!confirm('Delete this advertiser?')) return; await api('DELETE', '/api/ds/ads/advertisers/' + id); return dgAds(); }
      if (k === 'approve') { const c = (A.campaigns || []).find(x => x.id === id); if (!(await liveAsk(`Approve ${c ? '“' + c.name + '”' : 'this campaign'}?`, 'It goes into the ad breaks on its screens straight away (from its start date).', 'Approve'))) return; await api('POST', `/api/ds/ads/campaigns/${id}/approve`); toast('Approved: it plays on the screens now'); return dgAds(); }
      if (k === 'reject') { const note = prompt('Why is it turned down? (the booker sees this)', ''); if (note === null) return; await api('POST', `/api/ds/ads/campaigns/${id}/reject`, { note }); return dgAds(); }
      if (k === 'stop') { if (!confirm(`Stop ${c.name}? It goes back to draft and leaves the screens.`)) return; await api('POST', `/api/ds/ads/campaigns/${id}/stop`); return dgAds(); }
      if (k === 'del') { if (!confirm(`Delete ${c.name}?`)) return; await api('DELETE', '/api/ds/ads/campaigns/' + id); return dgAds(); }
      if (k === 'report') return window.open(`/api/ds/ads/campaigns/${id}/report`, '_blank');
      if (k === 'send') { const r = await api('POST', `/api/ds/ads/campaigns/${id}/send`); toast('Report: ' + r.result); return dgAds(); }
      if (k === 'invoice') { const i = await api('POST', `/api/ds/ads/campaigns/${id}/invoice`); toast(`Invoice ${i.no}: ${money(i.total)}`); return dgAds(); }
      if (k === 'exported') { await api('POST', '/api/ds/ads/invoices/exported', { ids: A.invoices.filter(i => !i.exported).map(i => i.id) }); return dgAds(); }
    } catch (e) { fail(e); }
  });
}
// 19 Dec 2026: drop an advert on the booking calendar: a new campaign opens for that group, from that day, for a week.
HSDrag.rule('adcell', 'media', (s, t) => { const d = new Date(t.dataset.day + 'T12:00'); d.setDate(d.getDate() + 6); const g = t.dataset.group, gs = new Set(DG.players.flatMap(p => p.groups || []));
  adCampaign({ from: t.dataset.day, until: d.toISOString().slice(0, 10), groups: gs.has(g) ? [g] : [], media: [s.id], name: (DG.media.find(m => m.id === s.id) || {}).name || '' }, DG.ads); },
  { ok: s => ['image', 'video'].includes((DG.media.find(m => m.id === s.id) || {}).type), label: (s, t) => `📢 ${t.dataset.group}, from ${dgDayTxt(t.dataset.day)}` });
async function adCalendar(from) {
  const box = $('#adCal'); if (!box) return;
  let C; try { C = await api('GET', `/api/ds/ads/calendar?from=${from}&days=28`); } catch (e) { box.innerHTML = `<div class="note warn">${esc(e.message)}</div>`; return; }
  const camp = id => (DG.ads.campaigns.find(c => c.id === id) || {}).name || id;
  const day = s => { const d = new Date(s + 'T00:00'); return `<span class="muted">${DG_DAYS[d.getDay()][0]}</span><br>${d.getDate()}`; };
  const shift = n => { const d = new Date(from + 'T00:00'); d.setDate(d.getDate() + n); return d.toISOString().slice(0, 10); };
  box.innerHTML = (can(2) && C.rows.length ? dgTray(['media'], 'Drag a picture or video onto a screen group and day to book a week from that day') : '') + `<div class="panel card"><div class="row" style="gap:6px;align-items:center;margin-bottom:8px"><button class="btn sm" data-cs="-28">←</button><b>${esc(from)} – ${esc(shift(27))}</b><button class="btn sm" data-cs="28">→</button><span class="sp"></span>
      <span class="small"><i class="adc" style="background:#e7f6ec"></i> free <i class="adc" style="background:#fdf0c7"></i> filling <i class="adc" style="background:#f9d7d3"></i> sold out · number = slots booked of ${C.slots}</span></div>
    ${C.rows.length ? `<div class="scroll"><table class="adcal"><thead><tr><th>Screen group</th>${C.rows[0].cells.map(x => `<th>${day(x.day)}</th>`).join('')}</tr></thead><tbody>${C.rows.map(r => `<tr><th>${esc(r.group)}<div class="muted small">${r.screens} screen${r.screens > 1 ? 's' : ''}</div></th>${r.cells.map(x => {
      const f = x.booked / C.slots, bg = x.booked >= C.slots ? '#f9d7d3' : f >= .5 ? '#fdf0c7' : '#e7f6ec';
      return `<td style="background:${bg}"${can(2) ? ` data-dt="adcell" data-day="${esc(x.day)}" data-group="${esc(r.group)}"` : ''} title="${esc(x.day)}: ${x.booked} of ${C.slots} slots${x.pending ? ` (${x.pending} waiting for approval)` : ''}${x.campaigns.length ? '\n' + x.campaigns.map(camp).join('\n') : ''}">${x.booked || ''}${x.pending ? '<sup>⏳</sup>' : ''}</td>`; }).join('')}</tr>`).join('')}</tbody></table></div>` : '<p class="muted">Pair screens first.</p>'}</div>`;
  box.querySelectorAll('[data-cs]').forEach(x => x.onclick = () => { U.adFrom = shift(+x.dataset.cs); adCalendar(U.adFrom); });
}
function adAdvertiser(a, done) {
  modal(a ? 'Edit ' + a.name : 'Add advertiser', `<div class="g2"><label class="f"><span>Name</span><input type="text" id="avN" value="${esc(a?.name || '')}"></label><label class="f"><span>Contact person</span><input type="text" id="avC" value="${esc(a?.contact || '')}"></label>
      <label class="f"><span>E-mail (reports go here)</span><input type="email" id="avE" value="${esc(a?.email || '')}"></label><label class="f"><span>Phone</span><input type="tel" id="avP" value="${esc(a?.phone || '')}"></label>
      <label class="f"><span>Tax ID (GSTIN, TRN…)</span><input type="text" id="avT" value="${esc(a?.taxId || '')}"></label><label class="f"><span>Customer name in the ERP (if different)</span><input type="text" id="avR" value="${esc(a?.erpCustomer || '')}"></label></div>
      <label class="f"><span>Address</span><input type="text" id="avA" value="${esc(a?.address || '')}"></label>`,
    async () => { await api('POST', '/api/ds/ads/advertisers', { id: a?.id, name: $('#avN').value.trim(), contact: $('#avC').value.trim(), email: $('#avE').value.trim(), phone: $('#avP').value.trim(), taxId: $('#avT').value.trim(), erpCustomer: $('#avR').value.trim(), address: $('#avA').value.trim() }); toast('Saved'); done(); }, a ? 'Save' : 'Add');
}
function adCampaign(c, A) {
  if (!A.advertisers.length) return adAdvertiser(null, () => dgAds().then(() => adCampaign(null, DG.ads)));
  const t = new Date(), iso = d => d.toISOString().slice(0, 10), wk = new Date(t.getTime() + 6 * 864e5);
  const x = Object.assign({ advertiser: A.advertisers[0].id, name: '', media: [], secs: 10, slots: 1, from: iso(t), until: iso(wk), groups: [], players: [], discount: 0, report: true, note: '' }, c || {});
  const groups = [...new Set(DG.players.flatMap(p => p.groups || []))].sort(), media = DG.media.filter(m => m.type === 'image' || m.type === 'video');
  const ov = dgOverlay(`<div class="modal wide" style="max-height:92vh;overflow:auto"><h2>${c && c.id ? 'Edit campaign' : 'Book a campaign'}</h2>
    ${c && c.status === 'rejected' && c.note ? `<div class="note warn">Turned down: ${esc(c.note)}</div>` : ''}
    <div class="g2"><label class="f"><span>Advertiser</span><select id="cpA">${A.advertisers.map(a => `<option value="${esc(a.id)}"${a.id === x.advertiser ? ' selected' : ''}>${esc(a.name)}</option>`).join('')}</select></label><label class="f"><span>Campaign name</span><input type="text" id="cpN" value="${esc(x.name)}" placeholder="Diwali offer"></label>
      <label class="f"><span>First day</span><input type="date" id="cpF" value="${esc(x.from)}"></label><label class="f"><span>Last day</span><input type="date" id="cpU" value="${esc(x.until)}"></label>
      <label class="f"><span>Slots in each break (of ${A.settings.slots})</span><input type="number" id="cpS" min="1" max="${A.settings.slots}" value="${x.slots}"></label><label class="f"><span>Seconds for a picture (videos play to the end)</span><input type="number" id="cpT" min="3" max="300" value="${x.secs}"></label></div>
    <div class="f"><span>Screens</span><div class="row" style="gap:6px;flex-wrap:wrap">${groups.map(g => `<label class="ck small"><input type="checkbox" class="cpG" value="${esc(g)}"${x.groups.includes(g) ? ' checked' : ''}> ${esc(g)}</label>`).join('') || '<span class="muted small">No screen groups yet</span>'}</div><div class="muted small">None ticked = every screen.</div></div>
    <div class="f"><span>The advert (pictures and videos from the media library; one per slot, in turn)</span><div class="dgpick" id="cpM" style="max-height:220px;overflow:auto">${media.map(m => `<label class="dgpk"><input type="checkbox" value="${esc(m.id)}"${x.media.includes(m.id) ? ' checked' : ''}><div class="dgth">${dgThumb(m.id)}</div><span class="small">${esc(m.name)}</span></label>`).join('') || '<span class="muted small">Upload the advert to the media library first.</span>'}</div></div>
    <div class="g2"><label class="f"><span>Discount %</span><input type="number" id="cpD" min="0" max="100" step="0.5" value="${x.discount}"></label><label class="f"><span>Note</span><input type="text" id="cpO" value="${esc(x.note)}"></label></div>
    <label class="ck"><input type="checkbox" id="cpR"${x.report ? ' checked' : ''}> E-mail the proof-of-play report to the advertiser every Monday and when it ends</label>
    <div class="panel card" id="cpQ" style="margin:8px 0"><span class="muted small">The price shows here.</span></div><p class="err" id="cpE"></p>
    <div class="acts"><button type="button" class="btn" data-close>Cancel</button><button type="button" class="btn" id="cpSave">Save as draft</button><button type="button" class="btn pri" id="cpBook">${A.canApprove || !A.settings.approval ? 'Book it' : 'Send for approval'}</button></div></div>`);
  const q = s => ov.querySelector(s);
  const val = () => ({ id: c?.id, advertiser: q('#cpA').value, name: q('#cpN').value.trim(), from: q('#cpF').value, until: q('#cpU').value, slots: +q('#cpS').value, secs: +q('#cpT').value, discount: +q('#cpD').value, note: q('#cpO').value.trim(), report: q('#cpR').checked,
    groups: [...ov.querySelectorAll('.cpG:checked')].map(e => e.value), players: [], media: [...ov.querySelectorAll('#cpM input:checked')].map(e => e.value) });
  let qt = null;
  const quote = () => { clearTimeout(qt); qt = setTimeout(async () => {
    const v = val(); if (!v.name) v.name = '…';
    try { const r = await api('POST', '/api/ds/ads/quote', v);
      q('#cpQ').innerHTML = `<div class="row" style="gap:18px;flex-wrap:wrap;align-items:baseline"><span><b style="font-size:20px">${esc(r.currency)} ${r.price.toLocaleString()}</b> + ${esc(A.settings.taxName)} ${esc(r.currency)} ${r.tax.toLocaleString()}</span><span class="muted small">${v.slots} slot${v.slots > 1 ? 's' : ''} × ${r.screens} screen${r.screens > 1 ? 's' : ''} × ${r.days} day${r.days > 1 ? 's' : ''}${v.discount ? `, ${v.discount}% off` : ''}</span>
        <span class="small">${r.soldOut ? `<b style="color:var(--bad)">⛔ ${esc(r.soldOut)}</b>` : `✅ ${r.free} slot${r.free === 1 ? '' : 's'} free at the busiest screen and day`}</span></div>`; }
    catch (e) { q('#cpQ').innerHTML = `<span class="muted small">${esc(e.message)}</span>`; } }, 250); };
  ov.querySelectorAll('input,select').forEach(e => { e.addEventListener('change', quote); e.addEventListener('input', quote); }); quote();
  q('[data-close]').onclick = () => ov.remove();
  const go = async action => { try { await api('POST', '/api/ds/ads/campaigns', Object.assign(val(), { action })); ov.remove(); toast(action === 'save' ? 'Saved as draft' : A.canApprove || !A.settings.approval ? 'Booked: it plays from its first day' : 'Sent for approval'); dgAds(); } catch (e) { q('#cpE').textContent = e.message; } };
  q('#cpSave').onclick = () => go('save'); q('#cpBook').onclick = () => go('submit');
}
async function dgApprovals() {
  const b = $('#dgBody'); if (!b) return;
  let R; try { R = await api('GET', '/api/ds/changes'); } catch (e) { b.innerHTML = `<div class="note warn">${esc(e.message)}</div>`; return; }
  const ago = t => esc(fmtTime(t));
  const pill = s => `<span class="pill ${s === 'approved' ? '' : s === 'rejected' || s === 'failed' ? 'bad' : 'off'}">${esc({ approved: 'Approved', rejected: 'Turned down', withdrawn: 'Withdrawn', failed: 'Could not apply' }[s] || s)}</span>`;
  b.innerHTML = `${can(3) ? `<div class="panel card"><label class="ck"><input type="checkbox" id="apOn"${R.approval ? ' checked' : ''}> <b>What editors publish waits for approval</b></label>
      <p class="muted small" style="margin:6px 0 0">With this on, schedule entries, Play now, what screens play when nothing is scheduled, and changes to playlists and layouts that are on screens wait here until an administrator or an approver (Users &amp; access → Sign Pro: may approve) approves them. New playlists and layouts, drafts and emergency alerts never wait.</p></div>`
      : `<div class="panel card"><p style="margin:0">${R.approval ? (R.canApprove ? 'You approve what editors publish.' : 'What you publish waits for an approver; you see it here until it is approved.') : 'Approval is off: what you publish goes to the screens straight away.'}</p></div>`}
    <div class="panel card"><h3 style="margin-top:0">Waiting${R.pending.length ? ` (${R.pending.length})` : ''}</h3>${R.pending.length ? R.pending.map(c => `<div class="dgchg"><div><b>${esc(c.summary)}</b><div class="muted small">asked by ${esc(c.by)} · ${ago(c.at)}</div></div>
      <div class="row" style="gap:6px;flex-wrap:wrap">${c.content ? `<button class="btn sm" data-dg="prev" data-id="${esc(c.content)}">Preview</button>` : ''}${R.canApprove ? `<button class="btn sm pri" data-apr="approve" data-id="${esc(c.id)}">Approve</button><button class="btn sm" data-apr="reject" data-id="${esc(c.id)}">Turn down…</button>` : ''}${c.byId === D.me.id ? `<button class="btn sm" data-apr="withdraw" data-id="${esc(c.id)}">Withdraw</button>` : ''}</div></div>`).join('') : '<p class="muted" style="margin:0">Nothing is waiting.</p>'}</div>
    <div class="panel card"><h3 style="margin-top:0">Decided</h3>${R.recent.length ? `<table class="stack"><tbody>${R.recent.map(c => `<tr><td>${pill(c.status)}</td><td>${esc(c.summary)}<div class="muted small">asked by ${esc(c.by)} · ${c.decider ? esc(c.decider) + ' · ' : ''}${ago(c.decided || c.at)}${c.note ? ' · ' + esc(c.note) : ''}</div></td></tr>`).join('')}</tbody></table>` : '<p class="muted" style="margin:0">Nothing yet.</p>'}</div>`;
  if ($('#apOn')) $('#apOn').onchange = async e => { try { await api('PUT', '/api/ds/approval', { on: e.target.checked }); toast(e.target.checked ? 'Approval is on' : 'Approval is off'); dgLoad(); } catch (er) { fail(er); } };
  $$('[data-apr]', b).forEach(x => x.onclick = async () => { const a = x.dataset.apr; let note = '';
    if (a === 'reject') { note = prompt('Why? (optional; the person sees it)', ''); if (note === null) return; }
    x.disabled = true; try { await api('POST', `/api/ds/changes/${x.dataset.id}/${a}`, { note }); toast({ approve: 'Approved: it is on the screens now', reject: 'Turned down', withdraw: 'Withdrawn' }[a]); } catch (e) { fail(e); } dgLoad(); dgApprovals(); });
}

// ---------- 12 Dec 2026: LED processors (NovaStar) ----------
let LED = null, ledT = null;
async function ledLoad() { try { LED = await api('GET', '/api/led'); ledDraw(); } catch (e) { const b = $('#ledBody'); if (b) b.innerHTML = `<div class="panel card">${esc(e.message)}</div>`; } }
const ledSoon = () => { clearTimeout(ledT); ledT = setTimeout(ledLoad, 250); };
function renderLed(v) {
  v.innerHTML = `<div class="pghead"><div><h1>LED processors</h1><p>Brightness, blackout, presets and inputs of the NovaStar processors behind your LED walls, with a day and night brightness schedule</p></div>
    <div class="row">${can(3) ? '<button class="btn pri" data-led="add">Add processor</button>' : ''}</div></div><div id="ledBody">${LED ? '' : '<div class="panel card muted">Loading…</div>'}</div>`;
  v.onclick = ledClick; v.onchange = ledChange;
  if (LED) ledDraw(); ledLoad();
}
const ledDays = ['Sun', 'Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat'];
function ledDraw() {
  const b = $('#ledBody'); if (!b || !LED) return;
  if (document.activeElement?.matches?.('#ledBody input[type=range]')) return;   // not under a finger on the slider
  const list = LED.procs;
  setH(b, !list.length ? `<div class="panel card"><h3 style="margin-top:0">No LED processor yet</h3><p class="muted" style="margin:0 0 8px">Add the NovaStar processor or sending box that drives your LED wall: its IP address on this network and its model. Wall Pro then controls brightness, blackout, freeze, presets and inputs, from here, the operator tablet, Telnet (<code>LED &lt;name&gt; BRIGHTNESS 40</code>) and the API, and dims the LED at night by itself.</p>
      <p class="muted small" style="margin:0">Set the LED up once with NovaLCT (receiving cards, mapping, calibration); Wall Pro runs it every day after that.</p>${can(3) ? '<p style="margin:10px 0 0"><button class="btn pri" data-led="add">Add processor</button></p>' : ''}</div>`
    : `<div class="ledgrid">${list.map(p => `<article class="panel ledcard" data-id="${esc(p.id)}">
      <div class="row" style="justify-content:space-between;align-items:flex-start;gap:8px"><div><b style="font-size:16px">${esc(p.name)}</b><div class="muted small">${esc(p.modelName)}${p.seen ? ' · says ' + esc(p.seen) : ''} · ${esc(p.host)}:${p.port}</div></div>
        <span class="pill ${p.online ? '' : 'off'}">${p.online ? 'Online' : 'Offline'}</span></div>
      ${p.error ? `<div class="small dgwarn">${esc(p.error)}</div>` : ''}
      ${p.display && p.display !== 'normal' ? `<div class="small ledstate ${esc(p.display)}">${p.display === 'black' ? '■ Blacked out' : '❚❚ Frozen'}</div>` : ''}
      <div class="ledrow"><span class="small muted">Brightness</span><input type="range" min="0" max="100" step="1" value="${p.brightness ?? 0}" data-ledb="${esc(p.id)}"${can(1) ? '' : ' disabled'}><b class="ledpct">${p.brightness ?? '–'}%</b></div>
      <div class="row" style="gap:4px;flex-wrap:wrap">${[10, 30, 50, 80, 100].map(x => `<button class="chip${p.brightness === x ? ' on' : ''}" data-led="bq" data-id="${esc(p.id)}" data-v="${x}"${can(1) ? '' : ' disabled'}>${x}%</button>`).join('')}</div>
      <div class="ledrow"><span class="small muted">Picture</span><div class="row" style="gap:6px;flex-wrap:wrap">${[['normal', 'Normal'], ['freeze', 'Freeze'], ['black', 'Black']].map(([m, l]) => `<button class="btn sm${(p.display || 'normal') === m ? ' on' : ''}${m === 'black' ? ' dan' : ''}" data-led="disp" data-id="${esc(p.id)}" data-v="${m}"${can(1) ? '' : ' disabled'}>${l}</button>`).join('')}</div></div>
      ${p.presets ? `<div class="ledrow"><span class="small muted">Presets</span><div class="row" style="gap:4px;flex-wrap:wrap">${Array.from({ length: p.presets }, (_, i) => `<button class="chip" data-led="pre" data-id="${esc(p.id)}" data-v="${i + 1}"${can(1) ? '' : ' disabled'}>${i + 1}</button>`).join('')}</div></div>` : ''}
      ${p.inputs.length ? `<div class="ledrow"><span class="small muted">Input</span><div class="row" style="gap:6px">${p.layers ? `<select data-ledlayer="${esc(p.id)}"><option value="1">Layer 1</option><option value="2">Layer 2</option></select>` : ''}<select data-ledin="${esc(p.id)}"${can(1) ? '' : ' disabled'}><option value="">Choose…</option>${p.inputs.map((x, i) => `<option value="${i + 1}">${esc(x)}</option>`).join('')}</select></div></div>` : ''}
      <div class="ledrow"><span class="small muted">Schedule</span><span class="small">${p.scheduleOn && p.schedule.length ? p.schedule.map(s => `${esc(s.at)} → ${s.pct}%${s.days.length ? ' (' + s.days.map(d => ledDays[d]).join(' ') + ')' : ''}`).join(' · ') + (p.stepNow ? ` <span class="muted">· now ${p.stepNow.pct}%</span>` : '') : '<span class="muted">off</span>'}</span></div>
      <div class="row" style="gap:6px;flex-wrap:wrap"><button class="btn sm" data-led="check" data-id="${esc(p.id)}">Test connection</button>${can(3) ? `<button class="btn sm" data-led="edit" data-id="${esc(p.id)}">Edit &amp; schedule</button><button class="btn sm dan" data-led="rm" data-id="${esc(p.id)}">Remove</button>` : ''}</div>
      ${p.lastSeen ? `<div class="muted small">Last answer ${esc(fmtTime(p.lastSeen))}</div>` : ''}</article>`).join('')}</div>
    <p class="muted small">Wall Pro checks each processor every 30 seconds. Every change is in the event log with who made it. Commands follow NovaStar's network control protocol (port 15200 on VX Pro, 5200 on the others); receiving cards, mapping and calibration stay in NovaLCT.</p>`);
}
async function ledCmd(id, what, body, okMsg) {
  try { const p = await api('POST', `/api/led/${id}/${what}`, body); const i = LED.procs.findIndex(x => x.id === id); if (i >= 0) LED.procs[i] = p; ledDraw(); if (okMsg) toast(okMsg); }
  catch (e) { fail(e); ledLoad(); }
}
async function ledClick(e) {
  const t = e.target.closest('[data-led]'); if (!t) return; const id = t.dataset.id, p = LED?.procs.find(x => x.id === id), a = t.dataset.led;
  if (a === 'add') return ledEdit(null);
  if (!p) return;
  if (a === 'bq') return ledCmd(id, 'brightness', { pct: +t.dataset.v }, `${p.name}: ${t.dataset.v}%`);
  if (a === 'disp') { if (t.dataset.v === 'black' && !confirm(`Black out ${p.name}? The LED goes black for everyone until someone presses Normal.`)) return; return ledCmd(id, 'display', { mode: t.dataset.v }, `${p.name}: ${t.textContent}`); }
  if (a === 'pre') return ledCmd(id, 'preset', { n: +t.dataset.v }, `${p.name}: preset ${t.dataset.v}`);
  if (a === 'check') { t.disabled = true; try { const r = await api('POST', `/api/led/${id}/check`); toast(r.online ? `${r.name} answers${r.seen ? ': ' + r.seen : ''}` : `${r.name}: ${r.error}`, r.online ? '' : 'err'); ledLoad(); } catch (er) { fail(er); } return; }
  if (a === 'edit') return ledEdit(p);
  if (a === 'rm') { if (!confirm(`Remove ${p.name} from Wall Pro? The LED itself is not changed.`)) return; try { await api('DELETE', '/api/led/' + id); toast('Removed'); ledLoad(); } catch (er) { fail(er); } }
}
function ledChange(e) {
  const t = e.target;
  if (t.matches('[data-ledb]')) { const p = LED.procs.find(x => x.id === t.dataset.ledb); t.blur(); return ledCmd(p.id, 'brightness', { pct: +t.value }, `${p.name}: ${t.value}%`); }
  if (t.matches('[data-ledin]') && t.value) { const id = t.dataset.ledin, p = LED.procs.find(x => x.id === id), ly = $(`[data-ledlayer="${id}"]`), layer = ly ? +ly.value : 1;
    return ledCmd(id, 'input', { layer, input: +t.value }, `${p.name}: ${p.layers ? 'layer ' + layer + ' → ' : ''}${t.selectedOptions[0].text}`); }
}
document.addEventListener('input', e => { if (e.target.matches?.('[data-ledb]')) { const b = e.target.parentElement.querySelector('.ledpct'); if (b) b.textContent = e.target.value + '%'; } });
function ledEdit(p) {
  const x = p ? JSON.parse(JSON.stringify(p)) : { id: '', name: '', model: 'vxpro', host: '', port: 0, scheduleOn: false, schedule: [{ at: '07:00', pct: 80, days: [] }, { at: '19:00', pct: 30, days: [] }], notes: '' };
  const steps = () => x.schedule.map((s, i) => `<div class="row ledstep" style="gap:6px;align-items:center;flex-wrap:wrap"><input type="time" data-st="at" data-i="${i}" value="${esc(s.at)}"><input type="number" min="0" max="100" data-st="pct" data-i="${i}" value="${s.pct}" style="width:70px">%
      <span class="row" style="gap:2px">${ledDays.map((d, k) => `<label class="ck small" title="${d}"><input type="checkbox" data-st="day" data-i="${i}" value="${k}"${s.days.includes(k) ? ' checked' : ''}>${d[0]}</label>`).join('')}</span><button type="button" class="btn sm" data-strm="${i}">✕</button></div>`).join('');
  modal(p ? 'Edit ' + p.name : 'Add LED processor', `<div class="g2"><label class="f"><span>Name</span><input type="text" id="lpN" maxlength="60" value="${esc(x.name)}" placeholder="Lobby LED"></label>
      <label class="f"><span>Model</span><select id="lpM">${LED.models.map(m => `<option value="${esc(m.id)}"${x.model === m.id ? ' selected' : ''}>${esc(m.name)}</option>`).join('')}</select></label>
      <label class="f"><span>IP address</span><input type="text" id="lpH" maxlength="120" value="${esc(x.host)}" placeholder="192.168.0.10"></label>
      <label class="f"><span>Port (empty = the model's usual one)</span><input type="number" id="lpP" min="1" max="65535" value="${x.port && x.port !== (LED.models.find(m => m.id === x.model) || {}).port ? x.port : ''}" placeholder="${(LED.models.find(m => m.id === x.model) || {}).port || ''}"></label></div>
    <div class="f"><span>Brightness schedule</span><label class="ck"><input type="checkbox" id="lpS"${x.scheduleOn ? ' checked' : ''}> Change the brightness by itself at these times (no days ticked = every day)</label><div id="lpSt">${steps()}</div>
      <div><button type="button" class="btn sm" id="lpAdd">+ Add a time</button></div></div>
    <label class="f"><span>Notes</span><input type="text" id="lpNo" maxlength="500" value="${esc(x.notes)}" placeholder="Where it is, who installed it"></label>`,
    async () => { sync(); const body = { id: x.id, name: $('#lpN').value, model: $('#lpM').value, host: $('#lpH').value, port: +$('#lpP').value || 0, scheduleOn: $('#lpS').checked, schedule: x.schedule, notes: $('#lpNo').value };
      const r = await api('PUT', '/api/led', body); toast(r.online ? `${r.name} saved and answering` : `${r.name} saved`); ledLoad(); }, p ? 'Save' : 'Add');
  $('#mform').classList.add('wide');
  const sync = () => $$('#lpSt [data-st]').forEach(f => { const s = x.schedule[+f.dataset.i]; if (!s) return; if (f.dataset.st === 'at') s.at = f.value; else if (f.dataset.st === 'pct') s.pct = Math.max(0, Math.min(100, +f.value || 0)); });
  const syncDays = () => x.schedule.forEach((s, i) => s.days = $$(`#lpSt [data-st=day][data-i="${i}"]`).filter(c => c.checked).map(c => +c.value));
  const redraw = () => { $('#lpSt').innerHTML = steps(); $$('#lpSt [data-strm]').forEach(b => b.onclick = () => { sync(); syncDays(); x.schedule.splice(+b.dataset.strm, 1); redraw(); }); $$('#lpSt [data-st=day]').forEach(c => c.onchange = syncDays); };
  redraw();
  $('#lpAdd').onclick = () => { sync(); syncDays(); if (x.schedule.length >= 24) return; x.schedule.push({ at: '12:00', pct: 60, days: [] }); redraw(); };
  $('#lpM').onchange = () => { $('#lpP').placeholder = (LED.models.find(m => m.id === $('#lpM').value) || {}).port || ''; };
}

// ---------- start ----------
addEventListener('hashchange', () => { const p = location.hash.slice(1) || 'wall'; if (D && p !== U.nav) go(p); });
addEventListener('resize', () => { if (U.page === 'wall') fitWall(); });
// QA: ask first whether this browser is signed in, so a fresh visit does not log a 401 error in the browser.
fetch('/api/session', { credentials: 'same-origin' }).then(r => r.json()).then(j => j.signedIn ? start() : showLogin()).catch(() => start().catch(() => showLogin()));

// ---------- 14 Dec 2026: customise the menu (each person), and the menu for a role (administrators) ----------
// role = null: my own menu. role = 'Operator'…: the menu everyone with that role starts from.
function menuEditor(role, tab) {
  const lvl = role ? ({ Administrator: 3, Editor: 2, Operator: 1, 'API client': 1 }[role] ?? 1) : D.me.level;
  const okFor = n => n && n[2] <= lvl && (n[0] !== 'sites' || (D.server && D.server.centralOn)) && soleNav(n[0]);
  const start = role ? (D.me.roleMenus || {})[role] : menuPref();
  const order = [...((start && start.order) || [])], hidden = new Set((start && start.hidden) || []);
  const prods = PRODUCTS.filter(p => prodOn(p.id) && !soleRole() || soleRole() === p.id);
  const tabs = [...(prods.length > 1 ? [['prods', 'Products']] : []), ...prods.map(p => [p.id, p.name]), ['shared', 'Settings']];
  const sec = {   // each list in its arranged order (ids, prefix, label)
    prods: { pre: 'p:', ids: menuArrange(prods.map(p => p.id), start, 'p:').all, name: id => PRODUCTS.find(p => p.id === id).name },
    shared: { pre: '', ids: menuArrange(SHARED.filter(id => okFor(NAV.find(x => x[0] === id))), start).all, name: id => NAV.find(x => x[0] === id)[1] } };
  for (const p of prods) sec[p.id] = { pre: '', ids: menuArrange(p.nav.filter(id => okFor(NAV.find(x => x[0] === id))), start).all, name: id => NAV.find(x => x[0] === id)[1] };
  let cur = tabs.some(t => t[0] === tab) ? tab : tabs.find(t => t[0] === curProduct())?.[0] || tabs[0][0], drag = null;
  const draw = () => {
    const S = sec[cur];
    $('#meTabs').innerHTML = tabs.map(t => `<button type="button" class="btn sm${t[0] === cur ? ' pri' : ''}" data-mt="${t[0]}">${esc(t[1])}</button>`).join('');
    $('#meList').innerHTML = S.ids.map((id, i) => { const key = S.pre + id, off = hidden.has(key), fixed = id === 'system';
      return `<div class="meit${off ? ' off' : ''}" draggable="true" data-i="${i}"><span class="megrip" aria-hidden="true">⋮⋮</span><b>${esc(S.name(id))}</b>${fixed ? '<span class="muted small">always shown</span>' : ''}
      <button type="button" class="btn sm" data-up="${i}"${i ? '' : ' disabled'} title="Move up" aria-label="Move up">▲</button><button type="button" class="btn sm" data-dn="${i}"${i < S.ids.length - 1 ? '' : ' disabled'} title="Move down" aria-label="Move down">▼</button>
      <button type="button" class="btn sm meeye" data-eye="${i}"${fixed ? ' disabled' : ''} title="${off ? 'Show' : 'Hide'}">${off ? 'Hidden' : 'Shown'}</button></div>`; }).join('');
  };
  const move = (a, b) => { const L = sec[cur].ids; if (b < 0 || b >= L.length) return; L.splice(b, 0, L.splice(a, 1)[0]); draw(); };
  const result = () => ({ order: [...sec.prods ? sec.prods.ids.map(i => 'p:' + i) : [], ...prods.flatMap(p => sec[p.id].ids), ...sec.shared.ids].filter((x, i, a) => a.indexOf(x) === i), hidden: [...hidden].filter(h => h !== 'system') });
  const who = role ? `everyone with the ${role} role` : 'you';
  modal(role ? `Menu for the ${role} role` : 'Customise menu', `<p class="muted small" style="margin:0">Move the pages ${who} use most to the top, and hide the ones ${role ? 'they do' : 'you do'} not need. ${role ? 'Each person can still change their own menu; Reset takes them back to this one.' : 'It is saved with your account, so it is the same on every computer.'} Hiding only tidies the menu: hidden pages still open from the search (Ctrl+K), and user rights still decide what can be opened.</p>
    <div class="row" id="meTabs" style="flex-wrap:wrap;gap:6px"></div><div class="melist" id="meList"></div>
    <div class="row"><button type="button" class="btn" id="meReset">${role ? 'Reset to the usual menu' : D.me.roleMenu ? 'Reset to my role’s menu' : 'Reset menu'}</button></div>`,
    async () => { const r = await api('PUT', role ? '/api/menus/' + encodeURIComponent(role) : '/api/me/menu', result()); menuSaved(role, r); toast(role ? `Menu saved for the ${role} role` : 'Menu saved'); });
  draw();
  const box = $('#mform');
  box.addEventListener('click', e => {
    const t = e.target.closest('button'); if (!t) return;
    if (t.dataset.mt) { cur = t.dataset.mt; draw(); }
    else if (t.dataset.up) move(+t.dataset.up, +t.dataset.up - 1);
    else if (t.dataset.dn) move(+t.dataset.dn, +t.dataset.dn + 1);
    else if (t.dataset.eye) { const k = sec[cur].pre + sec[cur].ids[+t.dataset.eye]; hidden.has(k) ? hidden.delete(k) : hidden.add(k);
      if (cur !== 'prods' && cur !== 'shared' && sec[cur].ids.every(id => hidden.has(id))) { hidden.delete(k); toast('At least one page has to stay in each menu', 'bad'); } draw(); }
    else if (t.id === 'meReset') (async () => { try { const r = await api('PUT', role ? '/api/menus/' + encodeURIComponent(role) : '/api/me/menu', { reset: true }); menuSaved(role, r); $('#modalRoot').innerHTML = ''; toast(role ? `The ${role} role has the usual menu again` : 'Menu reset'); } catch (err) { fail(err); } })();
  });
  const ls = $('#meList');
  ls.addEventListener('dragstart', e => { const it = e.target.closest('.meit'); if (it) { drag = +it.dataset.i; e.dataTransfer.effectAllowed = 'move'; } });
  ls.addEventListener('dragover', e => { if (drag != null) e.preventDefault(); });
  ls.addEventListener('drop', e => { e.preventDefault(); const it = e.target.closest('.meit'); if (it && drag != null) move(drag, +it.dataset.i); drag = null; });
}
function menuSaved(role, r) {
  if (role) D.me.roleMenus = r.roleMenus; else { D.me.menu = r.menu; D.me.roleMenu = r.roleMenu; }
  if (role && role === D.me.role) D.me.roleMenu = r.roleMenus[role];
  renderNav(); if (U.page === 'users' && $('#roleMenus')) $('#roleMenus').innerHTML = roleMenusHTML();
}
function roleMenusHTML() {
  const rm = D.me.roleMenus || {};
  return `<h3>Menus for roles</h3><p class="muted small" style="margin-top:0">The menu each role starts with: the order of the pages and the ones hidden. People can still arrange their own; Reset takes them back to their role's menu. This does not change what a role may open.</p>
  ${['Operator', 'Editor', 'Administrator'].map(r => `<div class="row" style="justify-content:space-between"><span><b>${r}</b> <span class="muted small">${rm[r] ? `${(rm[r].hidden || []).length} hidden, own order` : 'the usual menu'}</span></span><button type="button" class="btn sm" data-rmenu="${r}">Set the menu</button></div>`).join('')}`;
}
document.addEventListener('click', e => { const b = e.target.closest('[data-rmenu]'); if (b) menuEditor(b.dataset.rmenu); });

// ---------- 14 Dec 2026: main search (Ctrl+K or /) ----------
// Searches only the product in use (Wall Pro finds Wall Pro things, Sign Pro finds Sign Pro things) plus the shared
// settings, and only what this user may open: pages, features and settings, and the things on this server (layouts,
// sources, screens, playlists, rooms…). Enter opens the first result.
// [products ('*' = every product), title, other words, page, heading to show (or '#id'), action]
const GS_FEAT = [
  ['videowall rooms', 'Maintenance mode', 'black slide cleaning technician pause wall', 'system', '#mtCard'],
  ['videowall rooms', 'Stop the wall engine', 'maintenance desktop windows display settings driver pause', 'system', '#mtCard'],
  ['videowall rooms', 'Restart the wall engine', 'engine reload frozen stuck', 'system', '#engineCard'],
  ['videowall rooms', 'Hardware check', 'gpu graphics card temperature test', 'system', '#engineCard', 'hwcheck'],
  ['*', 'Diagnose', 'problem issue support troubleshoot fix file zip send hipersign log', 'system', '#diagCard'],
  ['*', 'Updates', 'update upgrade wpu package install version rollback', 'system', '#updCard'],
  ['*', 'Branding', 'logo white label partner hwb colours', 'system', '#brandCard'],
  ['*', 'Language', 'arabic english translation', 'system', '#langCard'],
  ['*', 'Support & updates plan', 'support plan renew renewal updates subscription amc maintenance contract days left', 'system', '#licCard'],
  ['*', 'Licence key', 'licence license activation trial machine id key buy', 'features'],
  ['*', 'Users and roles', 'user password operator admin role access account', 'users'],
  ['*', 'Two-factor sign-in', '2fa authenticator code otp totp security', 'users'],
  ['*', 'Event log', 'log history audit who changed', 'logs'],
  ['*', 'API keys and control', 'api key rest crestron amx extron tcp http developer sdk', 'api'],
  ['*', 'Backup and restore', 'backup export import restore settings', 'system', 'Backup and restore'],
  ['*', 'Security and certificate', 'https certificate tls lock unlock', 'system', 'Security'],
  ['videowall', 'Central management', 'central sites fleet many controllers', 'system', '#centralCard'],
  ['videowall rooms', 'Message on the wall', 'emergency text ticker banner announcement', 'wall'],
  ['videowall', 'Watermark', 'logo overlay corner', 'wall'],
  ['videowall', 'Wall setup', 'rows columns grid bezel size displays', 'displays', 'Wall setup'],
  ['videowall rooms', 'EDID', 'resolution hdmi capture input timing', 'displays'],
  ['videowall rooms', 'Screen power', 'tv on off rs232 samsung lg pjlink wake', 'displays', 'Screens'],
  ['videowall', 'Network displays (display nodes)', 'node display pc network remote', 'displays'],
  ['videowall', 'Routing', 'matrix input output route switch', 'routing'],
  ['videowall', 'LED processors', 'novastar colorlight led brightness input preset', 'led'],
  ['videowall rooms', 'Audio', 'sound volume speaker mixer mute', 'audio'],
  ['videowall', 'Alarms', 'alarm trigger fire event external', 'alarms'],
  ['videowall', 'Recordings', 'record capture save video', 'recordings'],
  ['videowall', 'Schedules', 'schedule time day timer automatic layout', 'layouts'],
  ['videowall', 'Private AI', 'ai assistant vision detect shift report', 'wallai'],
  ['videowall rooms', 'Add a source', 'camera rtsp hdmi web page vnc rdp youtube stream input', 'sources'],
  ['rooms', 'Wireless sharing', 'share laptop phone airplay miracast cast code', 'room/settings'],
  ['rooms', 'Bring your own meeting', 'byom teams zoom usb camera', 'room/byom'],
  ['rooms', 'Touch panels', 'panel tablet control', 'room/devices'],
  ['rooms', 'Room calendar', 'calendar booking exchange google outlook', 'room/calendar'],
  ['rooms', 'Idle screen', 'welcome signage when nobody shares', 'room/idle'],
  ['booking', 'Door panels', 'panel tablet door room book', 'booking'],
  ['booking', 'Calendars', 'exchange google outlook microsoft 365 calendar', 'booking/calendars'],
  ['booking', 'Signage on panels', 'idle pictures panel', 'booking/signage'],
  ['booking', 'Booking reports', 'usage report no-show', 'booking/reports'],
  ['signage', 'Add a screen', 'pair code tv player android smart qr', 'signage'],
  ['signage', 'Play now', 'play immediately takeover until stopped always', 'signage'],
  ['signage', 'Screens as a list', 'list view table many screens bulk select sort filter offline', 'signage'],
  ['signage', 'What\u2019s playing on a screen', 'why now playing schedule remove delete entry next change default', 'signage'],
  ['signage', 'Playlists', 'playlist slides order duration', 'signage/playlists'],
  ['signage', 'Layouts', 'zones ticker template design', 'signage/layouts'],
  ['signage', 'Touch kiosks', 'kiosk touch buttons menu', 'signage/kiosks'],
  ['signage', 'Schedule', 'schedule days hours dayparting', 'signage/schedule'],
  ['signage', 'Upload media', 'picture video pdf upload library file', 'signage:media'],
  ['signage', 'Proof of play reports', 'report proof play weekly email audience', 'signage/reports'],
  ['signage', 'Screen alerts', 'offline alert email whatsapp hot storage', 'signage/alerts'],
  ['signage', 'Approvals', 'approve review publish editor', 'signage/approvals'],
  ['signage', 'Ad sales', 'advertiser advert ads campaign booking slot price invoice sold out', 'signage/ads'],
  ['signage', 'Screens in step (video wall)', 'sync span wall together', 'signage'],
  ['signage', 'Play from a USB stick', 'usb offline stick zip', 'signage'],
  ['signage', 'Phone page', 'phone mobile qr app', 'signage'],
  // 14 Dec 2026 (live test): every card on every page can be found, not only the main features.
  ['*', 'Health', 'processor cpu memory ram disk temperature gpu running for uptime', 'system', 'Health'],
  ['*', 'Control server', 'ports http https address telnet url from other pcs not secure', 'system', 'Control server'],
  ['*', 'Control systems', 'api key telnet rs232 serial com baud crestron amx extron q-sys', 'system', 'Control systems'],
  ['videowall', 'Control room', 'take control release hand over operator ownership idle wall owner', 'system', 'Control room'],
  ['videowall', 'Operator PCs', 'operator app operator node send screen seats', 'system', 'Operator PCs'],
  ['*', 'Email alerts', 'alerts alert email smtp notify notification engine offline source lost', 'system', 'Alerts'],
  ['*', 'SNMP monitoring', 'snmp mib trap traps prtg zabbix nagios monitoring oid community', 'system', 'SNMP monitoring'],
  ['*', 'Menus for roles', 'menu customise customize order hide pages role operator editor', 'users', 'Menus for roles'],
  ['*', 'Customise menu', 'menu order hide show pages reset sidebar', 'users', null, 'menucust'],
  ['*', 'Sign-in rules', 'password length expiry lock wrong passwords idle sign out session', 'users', 'Sign-in'],
  ['*', 'Directory groups', 'active directory ldap ad groups domain', 'users', 'Directory groups'],
  ['*', 'Roles and rights', 'roles permissions administrator editor operator api client rights', 'users', 'Roles'],
  ['*', 'Plus tier and add-ons', 'plus tier add-ons addons buy upgrade enterprise standard', 'features', 'Add-ons'],
  ['videowall rooms', 'Display outputs', 'outputs monitors resolution position graphics', 'displays', 'Outputs'],
  ['videowall rooms', 'Capture inputs', 'capture card magewell hdmi inputs signal', 'displays', 'Capture inputs'],
  ['videowall rooms', 'Wall sound output', 'audio output speaker device', 'audio', 'Wall output'],
  ['videowall rooms', 'Sound from windows', 'audio window volume mute', 'audio', 'Sound from windows'],
  ['videowall rooms', 'Sound for HDMI inputs', 'audio hdmi input line in', 'audio', 'Sound for HDMI inputs'],
  ['videowall', 'Start an alarm from another system', 'alarm api http trigger external fire scada', 'alarms', 'Starting an alarm'],
  ['videowall', 'Command the wall (AI)', 'voice command ai wall layout', 'wallai', 'Command the wall'],
  ['videowall', 'Ask the control room (AI)', 'ask question ai log alarms', 'wallai', 'Ask the control room'],
  ['videowall', 'Shift and incident reports (AI)', 'reports shift handover incident ai', 'wallai', 'Reports'],
  ['videowall', 'Vision: watching the cameras (AI)', 'vision cameras detect people vehicles ai', 'wallai', 'Vision'],
  ['videowall', 'Procedures (SOP)', 'sop procedure steps ai alarm', 'wallai', 'Procedures'],
  ['videowall rooms', 'AI models', 'models whisper qwen llama ai pack download', 'wallai', 'Models'],
  ['videowall rooms', 'Where recordings are saved', 'recordings folder path disk format', 'recordings', 'Where and how'],
  ['videowall rooms', 'Recording clean-up', 'recordings delete old days space', 'recordings', 'Clean-up'],
  ['videowall', 'Layout tour', 'tour cycle rotate layouts seconds', 'layouts', 'Layout tour'],
  ['rooms', 'Sharing now', 'sharing presenters share code', 'room', 'Sharing now'],
  ['rooms', 'Room screens', 'room screens displays', 'room', 'Room screens'],
  ['rooms', 'Room controls', 'lights blinds ac aircon projector relay control', 'room/devices', 'Room controls'],
  ['booking', 'Setting up a door panel', 'door panel tablet setup install app', 'booking', 'Setting up a door panel'],
  ['booking', 'Booked at the door', 'report bookings door per day', 'booking/reports', 'Booked at the door'],
  ['signage', 'Plays per day', 'report plays day chart', 'signage/reports', 'Plays per day'],
  ['signage', 'Plays by hour of the day', 'report hour chart', 'signage/reports', 'Plays by hour'],
  ['signage', 'Which screen showed what', 'report screen proof', 'signage/reports', 'Which screen showed what'],
  ['signage', 'Proof-of-play photos', 'photo proof camera picture', 'signage/reports', 'Proof-of-play photos'],
  ['signage', 'Who hears about screen alerts', 'email whatsapp people alerts offline', 'signage/alerts', 'Who hears about it'],
  ['signage', 'WhatsApp gateway', 'whatsapp gateway api token messages', 'signage/alerts', 'WhatsApp gateway'],
  ['signage', 'Recent alerts', 'alerts history offline hot storage', 'signage/alerts', 'Recent alerts'],
  ['signage', 'Changes waiting for approval', 'approve approval waiting pending decided reject', 'signage/approvals', 'Waiting'],
  ['signage', 'Emergency alert on screens', 'emergency alert fire evacuation message band full screen', 'signage', null, null],
  ['signage', 'Screens in sync (same content at the same time)', 'sync synchronised synchronized same time together step video wall span one picture', 'signage']];
let GS = null;
function gsProdName() { return PRODUCTS.find(x => x.id === curProduct())?.name || ''; }
async function gsIndex() {
  const pr = curProduct(), P = PRODUCTS.find(x => x.id === pr), out = [];
  const okPage = p => { const n = NAV.find(x => x[0] === p); return n && navOk(n); };
  for (const id of [...P.nav, ...SHARED]) { const n = NAV.find(x => x[0] === id); if (n && navOk(n)) out.push({ k: 'Page', t: n[1], w: '', page: id }); }
  for (const f of GS_FEAT) if ((f[0] === '*' || f[0].split(' ').includes(pr)) && okPage(f[3]) && !(soleRole() && f[0] !== '*' && !f[0].split(' ').includes(soleRole()))) out.push({ k: 'Feature', t: f[1], w: f[2], page: f[3], h: f[4], act: f[5] });
  if (pr === 'videowall' || pr === 'rooms') {
    const pre = pr === 'rooms' ? 'rooms:' : '';
    for (const l of D.layouts || []) out.push({ k: 'Layout', t: l.name, w: l.desc || '', page: pre + 'layouts', h: l.name, recall: l.id });
    for (const s of D.sources || []) out.push({ k: 'Source', t: s.name, w: (s.type || '') + ' ' + (s.addr || ''), page: pre + 'sources', h: s.name });
    for (const s of D.screens || []) if (okPage(pre + 'displays')) out.push({ k: 'Screen', t: s.name, w: (s.protocol || '') + ' ' + (s.host || ''), page: pre + 'displays', h: s.name });
    if (pr === 'videowall') for (const w of D.walls || []) out.push({ k: 'Wall', t: w.name, w: 'wall', page: 'wall', wall: w.id });
  }
  if (pr === 'signage') {
    if (!DG) { try { DG = await api('GET', '/api/ds'); } catch (e) { } }
    if (DG) {
      for (const p of DG.players || []) out.push({ k: 'Screen', t: p.name, w: (p.groups || []).join(' '), page: 'signage', dgq: p.name });
      for (const p of DG.playlists || []) out.push({ k: 'Playlist', t: p.name, w: '', page: 'signage/playlists', open: () => dgPlEditor(DG.playlists.find(x => x.id === p.id)) });
      for (const l of DG.layouts || []) out.push({ k: 'Layout', t: l.name, w: '', page: 'signage/layouts', open: () => dgLyEditor(DG.layouts.find(x => x.id === l.id)) });
      for (const k of DG.kiosks || []) out.push({ k: 'Kiosk', t: k.name, w: '', page: 'signage/kiosks', open: () => dgKiEditor(DG.kiosks.find(x => x.id === k.id)) });
      for (const g of DG.groups || []) out.push({ k: 'Group', t: g, w: 'group', page: 'signage', dgq: g });
    }
  }
  if (pr === 'booking') {
    if (!RB) { try { RB = await api('GET', '/api/spaces'); } catch (e) { } }
    for (const s of RB?.spaces || []) out.push({ k: 'Room', t: s.name, w: (s.site || '') + ' ' + (s.email || ''), page: 'booking', h: s.name });
  }
  if (can(3)) for (const u of D.users || []) out.push({ k: 'User', t: u.name || u.username, w: (u.username || '') + ' ' + (u.role || ''), page: 'users', h: u.name || u.username });
  return out;
}
function gsScore(it, q) {
  const t = it.t.toLowerCase(), all = t + ' ' + (it.w || '').toLowerCase() + ' ' + it.k.toLowerCase();
  const ws = q.split(/\s+/).filter(Boolean); if (!ws.length) return it.k === 'Page' ? 1 : 0;
  let s = 0;
  // A short word matches the start of a word only ("lay" finds Layouts, not Displays); four letters or more anywhere.
  const has = (x, w) => (' ' + x).includes(' ' + w) || w.length >= 4 && x.includes(w);
  for (const w of ws) { if (!has(all, w)) return 0; s += t.startsWith(w) ? 6 : (' ' + t).includes(' ' + w) ? 4 : t.includes(w) ? 3 : (' ' + all).includes(' ' + w) ? 2 : 1; }
  return s + (t === q ? 10 : 0) + (it.k === 'Page' ? 1 : it.k === 'Feature' ? 0.5 : 0);
}
function gsFlash(h) {
  if (!h) return;
  const find = () => h.startsWith('#') ? $(h) : [...$$('#view h1, #view h2, #view h3, #view h4, #view b, #view strong, #view td, #view .nm, #view .lname, #view .sname, #view span')]
    .find(e => e.children.length < 3 && e.textContent.trim().replace(/\s+/g, ' ').toLowerCase().startsWith(h.toLowerCase()));
  let n = 0; const t = setInterval(() => {
    const el = find(); if (!el && ++n < 20) return; clearInterval(t); if (!el) return;
    const box = el.closest('.card, .panel, tr, li, .tile') || el; box.scrollIntoView({ block: 'center', behavior: 'smooth' });
    box.classList.remove('gsflash'); void box.offsetWidth; box.classList.add('gsflash'); setTimeout(() => box.classList.remove('gsflash'), 2200);
  }, 150);
}
async function gsRun(it, quick) {
  gsClose();
  if (quick && it.recall) { try { await api('POST', '/api/recall', { id: it.recall }); toast(it.t + ' is on the wall'); } catch (e) { fail(e); } return; }
  if (it.wall) { setWall(it.wall); go('wall'); return; }
  if (it.dgq != null) { dgQ = it.dgq; dgGroup = ''; }
  if ((U.nav || U.page) !== it.page) go(it.page); else if (it.dgq != null && DG) dgDraw();
  if (it.open) { let n = 0; const t = setInterval(() => { if (DG && U.page === 'signage' && $('#dgBody') || ++n > 20) { clearInterval(t); it.open(); } }, 150); return; }
  if (it.act && ACT[it.act]) setTimeout(() => ACT[it.act](), 300);
  gsFlash(it.h);
}
function gsClose() { const o = $('#gsPop'); if (o) o.remove(); }
async function gsOpen(q0 = '') {
  if (!D || $('#gsPop')) return;
  const pop = document.createElement('div'); pop.id = 'gsPop'; pop.className = 'gspop';
  pop.innerHTML = `<div class="gsbox panel" role="dialog" aria-label="Search"><div class="gsin">${ic('search')}<input id="gsQ" type="search" autocomplete="off" placeholder="Search ${esc(gsProdName())}: pages, settings, layouts, screens…" value="${esc(q0)}"><kbd>Esc</kbd></div>
    <div class="gslist" id="gsList" role="listbox"><div class="muted small" style="padding:12px">Loading…</div></div>
    <div class="gsfoot muted small">Only ${esc(gsProdName())} and the shared settings · ↑↓ to choose · Enter to open${curProduct() === 'videowall' || curProduct() === 'rooms' ? ' · Shift+Enter puts a layout on the wall' : ''}</div></div>`;
  document.body.append(pop);
  const inp = $('#gsQ'); inp.focus();
  GS = await gsIndex(); let sel = 0, res = [];
  const draw = () => {
    const q = inp.value.trim().toLowerCase();
    res = GS.map(it => [gsScore(it, q), it]).filter(x => x[0] > 0).sort((a, b) => b[0] - a[0]).slice(0, 12).map(x => x[1]);
    sel = Math.min(sel, Math.max(0, res.length - 1));
    $('#gsList').innerHTML = res.length ? res.map((it, i) => `<div class="gsi${i === sel ? ' on' : ''}" role="option" data-i="${i}"><span class="gsk">${esc(it.k)}</span><b>${esc(it.t)}</b>${it.recall && can(0) ? `<button class="btn sm" data-q="${i}" title="Put on the wall">Put on the wall</button>` : ''}</div>`).join('')
      : `<div class="muted small" style="padding:12px">Nothing in ${esc(gsProdName())} matches “${esc(inp.value)}”. Other products are searched from their own menu.</div>`;
  };
  draw();
  inp.oninput = () => { sel = 0; draw(); };
  inp.onkeydown = e => {
    if (e.key === 'ArrowDown') { sel = Math.min(sel + 1, res.length - 1); draw(); e.preventDefault(); }
    else if (e.key === 'ArrowUp') { sel = Math.max(sel - 1, 0); draw(); e.preventDefault(); }
    else if (e.key === 'Enter' && res[sel]) { e.preventDefault(); gsRun(res[sel], e.shiftKey); }
    else if (e.key === 'Escape') gsClose();
  };
  pop.onclick = e => {
    const qb = e.target.closest('[data-q]'); if (qb) { gsRun(res[+qb.dataset.q], true); return; }
    const r = e.target.closest('[data-i]'); if (r) { gsRun(res[+r.dataset.i]); return; }
    if (!e.target.closest('.gsbox')) gsClose();
  };
}
document.addEventListener('keydown', e => {
  if ((e.ctrlKey || e.metaKey) && (e.key === 'k' || e.key === 'K')) { e.preventDefault(); gsOpen(); return; }
  if (e.key === '/' && !e.target.closest('input, textarea, select, [contenteditable]') && !$('#modalRoot').innerHTML) { e.preventDefault(); gsOpen(); }
});
document.addEventListener('click', e => { if (e.target.closest('#gsBtn')) gsOpen(); });
// 18 Dec 2026: Help asks the Hipersign assistant (Claude, through Hipersign's support service; licensed controllers only).
const HELP = { msgs: [] };
function helpOpen() {
  const draw = () => { const l = $('#hlog'); if (!l) return;
    l.innerHTML = HELP.msgs.map(m => `<div class="panel" style="margin:6px 0;padding:8px 10px;${m.role === 'user' ? 'background:var(--soft,rgba(76,141,255,.10))' : ''}"><div class="small muted">${m.role === 'user' ? 'You' : 'Hipersign assistant (AI)'}</div><div style="white-space:pre-wrap">${esc(m.text)}</div>${m.req ? '<div class="small" style="margin-top:4px">✓ Sent to the Hipersign team as a request.</div>' : ''}</div>`).join('')
      || '<p class="muted small">Ask in any language how to do something in Sign Pro, Wall Pro, Meet Pro or Book Pro, or what to do about a problem. The assistant is an AI; it guides you and cannot change anything here. Problems it cannot solve go to the Hipersign team.</p>';
    l.scrollTop = l.scrollHeight; };
  modal('Help', `<div id="hlog" style="max-height:50vh;overflow:auto;min-width:min(560px,80vw)"></div><div class="row" style="gap:6px;margin-top:8px"><textarea id="hq" rows="2" maxlength="2000" style="flex:1" placeholder="Your question…"></textarea></div><div class="small muted" id="hw"></div>`, async () => {
    const q = $('#hq').value.trim(); if (!q) return false;
    HELP.msgs.push({ role: 'user', text: q }); $('#hq').value = ''; draw(); $('#hw').textContent = 'The assistant is thinking…';
    try { const r = await api('POST', '/api/support/ask', { messages: HELP.msgs.slice(-20).map(m => ({ role: m.role, text: m.text })) }); HELP.msgs.push({ role: 'assistant', text: r.reply, req: !!r.request }); $('#hw').textContent = ''; }
    catch (e) { HELP.msgs.pop(); $('#hw').textContent = e.message; $('#hq').value = q; }
    draw(); return false; }, 'Ask');
  draw(); const t = $('#hq'); t && t.focus();
  t && t.addEventListener('keydown', e => { if (e.key === 'Enter' && !e.shiftKey) { e.preventDefault(); $('#mok').click(); } });
}
document.addEventListener('click', e => { if (e.target.closest('#helpBtn')) helpOpen(); });
(() => { const g = document.getElementById('gsBtn'); if (g && !document.getElementById('helpBtn')) { const h = document.createElement('button'); h.type = 'button'; h.id = 'helpBtn'; h.className = 'btn sm'; h.title = 'Ask the Hipersign assistant'; h.textContent = '? Help'; h.style.marginRight = '6px'; g.before(h); } })();
window.HSCheck = Object.assign(window.HSCheck || {}, { gsIndex, gsScore });

}

// 1.4: language for this browser (the server's default is set in System → Language).
(async () => { try { await window.I18N?.ready; } catch (e) { } const sel = document.getElementById('langSel'); if (!sel) return;
  sel.value = window.I18N?.lang || 'en'; sel.onchange = () => window.I18N.set(sel.value); })();