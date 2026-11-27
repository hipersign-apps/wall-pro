// Hipersign Wall Pro control API client for JavaScript: Node.js 18+ (ES module or require) and browsers.
//
//   import { WallPro } from './wallpro.js';
//   const wall = new WallPro('http://192.168.1.50:8080', { apiKey: 'paste the key from System > Control' });
//   console.log(await wall.status());
//   await wall.recall('Morning shift');
//   await wall.command('SCREENS ON ALL');
//
// Or sign in as a person: const wall = new WallPro(url); await wall.login('operator', '…');
// Errors throw WallProError with the controller's message. API description: <controller>/api/openapi.json
// Node and https: the controller's certificate is self-signed; use http://…:8080 on the local network.

export class WallProError extends Error {
  constructor(status, message) { super(`${status}: ${message}`); this.status = status; this.reason = message; }
}

export class WallPro {
  constructor(base, { apiKey, token, timeoutMs = 15000 } = {}) {
    this.base = /^https?:/.test(base) ? base.replace(/\/$/, '') : `http://${base}:8080`;
    this.apiKey = apiKey; this.token = token; this.timeoutMs = timeoutMs;
  }

  async request(method, path, body, raw = false) {
    const headers = { Accept: 'application/json' };
    if (this.apiKey) headers['X-Api-Key'] = this.apiKey;
    if (this.token) headers.Authorization = 'Bearer ' + this.token;
    if (body !== undefined) headers['Content-Type'] = 'application/json';
    const ctl = new AbortController(); const t = setTimeout(() => ctl.abort(), this.timeoutMs);
    try {
      const r = await fetch(this.base + path, { method, headers, body: body === undefined ? undefined : JSON.stringify(body), signal: ctl.signal });
      if (!r.ok) { let m = r.statusText; try { m = (await r.json()).error || m; } catch { } throw new WallProError(r.status, m); }
      if (raw) return new Uint8Array(await r.arrayBuffer());
      const text = await r.text(); return text ? JSON.parse(text) : null;
    } finally { clearTimeout(t); }
  }

  async login(username, password, code) {
    let r = await this.request('POST', '/api/login', { username, password });
    if (r.needCode) {
      if (!code) throw new WallProError(401, 'This account uses two-step sign-in: pass the code');
      r = await this.request('POST', '/api/login/code', { ticket: r.ticket, code });
    }
    this.token = r.token; return r;
  }

  // status
  status() { return this.request('GET', '/api/status'); }
  health() { return this.request('GET', '/api/health'); }
  state() { return this.request('GET', '/api/state'); }
  async layouts() { return (await this.state()).layouts; }
  async sources() { return (await this.state()).sources; }
  logs({ q, cat, limit = 100 } = {}) { const p = new URLSearchParams(Object.entries({ q, cat, limit }).filter(([, v]) => v != null)); return this.request('GET', '/api/logs?' + p); }
  snapshot(width = 1280) { return this.request('GET', `/api/engine/snapshot?w=${width | 0}`, undefined, true); }
  sourcePicture(id, width = 1280) { return this.request('GET', `/api/sources/${encodeURIComponent(id)}/picture?w=${width | 0}`, undefined, true); }

  // control
  async command(line) { return (await this.request('POST', '/api/command', { cmd: line })).reply; }
  recall(layout) { return this.request('POST', '/api/recall', { layout, id: layout }); }
  tour(on, layouts, sec) { return this.request('PUT', '/api/tour', { on, ...(layouts ? { layouts } : {}), ...(sec ? { sec } : {}) }); }
  audio({ volume, mute } = {}) { return this.request('PUT', '/api/audio', { ...(volume != null ? { volume } : {}), ...(mute != null ? { mute } : {}) }); }
  async screens(on, ids) { return (await this.request('POST', '/api/screens/power', { on, ...(ids ? { ids } : {}) })).results; }
  pdfPage(id, { page, delta = 0 } = {}) { return this.request('POST', `/api/sources/${encodeURIComponent(id)}/page`, { delta, ...(page != null ? { page } : {}) }); }

  // layouts and sources
  createLayout(name, wins, desc = '') { return this.request('POST', '/api/layouts', { name, desc, wins }); }
  saveLayout(layout) { return this.request('PUT', `/api/layouts/${encodeURIComponent(layout.id)}`, layout); }
  deleteLayout(id) { return this.request('DELETE', `/api/layouts/${encodeURIComponent(id)}`); }
  addSource(source) { return this.request('POST', '/api/sources', source); }
  deleteSource(id) { return this.request('DELETE', `/api/sources/${encodeURIComponent(id)}`); }

  // meeting room
  room() { return this.request('GET', '/api/room'); }
  endMeeting() { return this.request('POST', '/api/room/end'); }
  newCode() { return this.request('POST', '/api/room/code'); }
  stopShare(slot = -1) { return this.request('POST', '/api/room/stop', { slot }); }
  approve(id, ok = true) { return this.request('POST', '/api/room/approve', { id, ok }); }
}

export default WallPro;
