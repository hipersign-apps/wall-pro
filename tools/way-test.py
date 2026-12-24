# 24 Dec 2026: Way Pro on a fresh server (admin/admin) at http://127.0.0.1:8096: roles, saving, two people editing one
# map, publishing and going back, kiosk pairing, live closures, evacuation (also by API key), live lists from a web
# address, phone maps, visit counts, pictures, backup; then the manager, a kiosk and a phone in a real browser.
import json, sys, time, threading, urllib.request, http.cookiejar, http.server, zlib, struct, os
from playwright.sync_api import sync_playwright
B = 'http://127.0.0.1:8096'; fails = 0; SHOT = os.environ.get('WAY_SHOTS')
def ok(c, what, extra=''):
    global fails
    print(("ok   " if c else "FAIL ") + what + ("" if c else f"  {str(extra)[:600]}"), flush=True); fails += 0 if c else 1
class U:
    def __init__(s, user=None, pw=None):
        s.o = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
        if user: assert s('POST', '/api/login', {'username': user, 'password': pw})[0] == 200, user
    def __call__(s, m, p, b=None, h={}, raw=None):
        q = urllib.request.Request(B + p, data=raw if raw is not None else json.dumps(b).encode() if b is not None else None, method=m, headers={'Content-Type': 'application/json', **h})
        try: x = s.o.open(q, timeout=30); st = x.status
        except urllib.error.HTTPError as e: x = e; st = e.code
        t = x.read()
        try: return st, json.loads(t)
        except Exception: return st, t
adm, nob = U('admin', 'admin'), U()
for u, role in (('ed', 'Editor'), ('op', 'Operator')): adm('POST', '/api/users', {'username': u, 'name': u.title(), 'role': role, 'password': 'Test-pass-2026!'})
ed, op = (U(u, 'Test-pass-2026!') for u in ('ed', 'op')); vi = op
W = '/api/way'
def png(w=40, h=20, c=(20, 90, 200)):
    k = lambda t, d: struct.pack('>I', len(d)) + t + d + struct.pack('>I', zlib.crc32(t + d))
    return b'\x89PNG\r\n\x1a\n' + k(b'IHDR', struct.pack('>IIBBBBB', w, h, 8, 2, 0, 0, 0)) + k(b'IDAT', zlib.compress((b'\0' + bytes(c) * w) * h)) + k(b'IEND', b'')
# ---------- roles ----------
ok(nob('GET', W)[0] == 401 and nob('POST', W + '/venues', {'venue': {'floors': []}})[0] == 401, 'nothing opens without signing in')
R = lambda x, z, w, d: [[x, z], [x + w, z], [x + w, z + d], [x, z + d]]
V = {'name': {'en': 'Test Tower', 'ar': 'برج الاختبار', 'zh': '测试大厦'}, 'icon': 'case', 'langs': ['en', 'ar', 'zh'], 'cats': [{'id': 'o', 'color': '#56b6f7', 'icon': 'desk', 'name': {'en': 'Offices', 'ar': 'مكاتب', 'zh': '办公室'}}],
     'places': [{'id': 'a', 'cat': 'o', 'name': {'en': 'Accounts', 'ar': 'الحسابات', 'zh': '财务'}, 'kw': 'invoice', 'ref': 'R-1'}, {'id': 'b', 'cat': 'o', 'name': {'en': 'Board room', 'ar': 'قاعة المجلس', 'zh': '董事会议室'}}, {'id': 'x', 'cat': 'o', 'name': {'en': 'Main door', 'ar': 'الباب الرئيسي', 'zh': '大门'}, 'minor': True}],
     'floors': [{'id': 'g', 'code': 'G', 'name': {'en': 'Ground floor', 'ar': 'الأرضي', 'zh': '首层'}, 'out': R(0, 0, 40, 24), 'units': [{'id': 'u1', 'kind': 'office', 'place': 'a', 'poly': R(0, 0, 14, 9)}, {'id': 'u9', 'kind': 'entry', 'place': 'x', 'exit': True, 'poly': R(16, 21, 8, 3)}, {'id': 'l1', 'kind': 'lift', 'link': 'L1', 'poly': R(34, 10, 3, 3)}, {'id': 's1', 'kind': 'stairs', 'link': 'S1', 'poly': R(2, 18, 5, 4)}]},
                {'id': 'f1', 'code': '1', 'name': {'en': 'Level 1', 'ar': 'الأول', 'zh': '1 层'}, 'out': R(0, 0, 40, 24), 'units': [{'id': 'u2', 'kind': 'meet', 'place': 'b', 'poly': R(24, 0, 16, 8)}, {'id': 'l2', 'kind': 'lift', 'link': 'L1', 'poly': R(34, 10, 3, 3)}, {'id': 's2', 'kind': 'stairs', 'link': 'S1', 'poly': R(2, 18, 5, 4)}], 'plan': {'url': '/way/files/secretplan.png', 'x': 0, 'z': 0, 'w': 40, 'h': 24}}],
     'kiosks': [{'id': 'k1', 'name': 'Lobby', 'type': 'kiosk', 'f': 0, 'x': 20, 'z': 15, 'face': 0}, {'id': 'q1', 'name': 'Lift sticker', 'type': 'qr', 'f': 1, 'x': 32, 'z': 14}], 'list': [], 'tours': [{'id': 't1', 'name': {'en': 'Short walk', 'ar': 'جولة', 'zh': '短线'}, 'stops': ['a', 'b']}]}
ok(op('POST', W + '/venues', {'venue': V})[0] == 403, 'an operator cannot make a venue')
s, v = ed('POST', W + '/venues', {'venue': V}); vid = v.get('id'); ok(s == 200 and vid and v['rev'] == 1, 'an editor can', (s, v)); ok(ed('POST', W + '/venues', {'venue': {'floors': 'x'}})[1].get('error') == 'e_venue', 'a broken venue is refused')
ok(vi('GET', f'{W}/venues/{vid}')[1]['venue']['name']['zh'] == '测试大厦', 'an operator can look')
# ---------- two people, one map ----------
a = ed('GET', f'{W}/venues/{vid}')[1]['venue']; b = json.loads(json.dumps(a)); a['places'][0]['kw'] = 'invoice salary'; s, r = ed('PUT', f'{W}/venues/{vid}', a); ok(s == 200 and r['rev'] == 2, 'saving')
b['name']['en'] = 'Lost?'; s, r = adm('PUT', f'{W}/venues/{vid}', b); ok(s == 409 and r['error'] == 'e_changed' and r['by'], 'the second person is told, and nothing is overwritten', (s, r))
ok(adm('GET', f'{W}/venues/{vid}')[1]['venue']['places'][0]['kw'] == 'invoice salary', 'the first change is still there')
# ---------- pictures ----------
s, f = ed('POST', W + '/files', raw=png()); ok(s == 200 and f['url'].endswith('.png') and nob('GET', f['url'])[0] == 200, 'a picture goes in and is served'); ok(ed('POST', W + '/files', raw=b'<svg onload=alert(1)>' + b' ' * 50)[1].get('error') == 'e_picture', 'something that is no picture is refused'); ok(vi('POST', W + '/files', raw=png())[0] == 403, 'an operator cannot upload'); ok(nob('GET', '/way/files/..%2f..%2fway.db')[0] == 404, 'no other file can be read')
# ---------- pairing ----------
s, p = nob('POST', W + '/pair'); ok(s == 200 and len(p['code']) == 6, 'a screen shows a code'); ok(nob('POST', W + '/pair/check', {'code': p['code'], 'secret': 'guess'})[0] == 404 and nob('POST', W + '/pair/check', p)[1].get('waiting'), 'only that screen can ask for its key')
ok(op('POST', W + '/kiosks', {'code': p['code'], 'venue': vid})[0] == 403 and ed('POST', W + '/kiosks', {'code': '000000', 'venue': vid})[1].get('error') == 'e_code', 'a wrong code, or an operator, pairs nothing')
s, k = ed('POST', W + '/kiosks', {'code': p['code'][:3] + ' ' + p['code'][3:], 'venue': vid, 'at': 'k1', 'name': 'Lobby screen'}); ok(s == 200 and 'hash' not in k and 'key' not in k, 'the editor pairs it', k)
key = nob('POST', W + '/pair/check', p)[1].get('key'); H = {'X-Way-Key': key or ''}; ok(key and nob('POST', W + '/pair/check', p)[0] == 404, 'the key is given once')
ok(nob('GET', W + '/k/bundle')[0] == 401 and nob('GET', W + '/k/bundle', h=H)[1]['venue'] is None, 'before publishing the kiosk has no map')
# ---------- publishing ----------
ok(op('POST', f'{W}/venues/{vid}/publish', {})[0] == 403, 'an operator cannot publish'); s, r = ed('POST', f'{W}/venues/{vid}/publish', {'note': 'first'}); ok(r.get('n') == 1, 'published')
bu = nob('GET', W + '/k/bundle', h=H)[1]; ok(bu['v'] == 1 and bu['venue']['places'][0]['kw'] == 'invoice salary' and bu['kiosk']['at'] == 'k1', 'the kiosk has the map'); ok(not any(k in json.dumps(bu) for k in ('secretplan', '"feeds"', '"token"', '"by"')), 'without the floor plan picture, live-list addresses or names of staff')
a = ed('GET', f'{W}/venues/{vid}')[1]['venue']; a['name']['en'] = 'Test Tower 2'; ed('PUT', f'{W}/venues/{vid}', a); ok(nob('GET', W + '/k/bundle', h=H)[1]['venue']['name']['en'] == 'Test Tower', 'a draft does not reach the kiosk'); ed('POST', f'{W}/venues/{vid}/publish', {}); ok(nob('POST', W + '/k/beat', {'v': 1}, h=H)[1]['v'] == 2, 'publishing does')
s, r = ed('POST', f'{W}/venues/{vid}/versions/1/restore'); ok(r.get('n') == 3 and nob('GET', W + '/k/bundle', h=H)[1]['venue']['name']['en'] == 'Test Tower' and ed('GET', f'{W}/venues/{vid}')[1]['venue']['floors'][1].get('plan'), 'an earlier version comes back as version 3; the draft keeps its floor plan'); ok(len(ed('GET', f'{W}/venues/{vid}/versions')[1]) == 3, 'three versions are listed')
# ---------- live ----------
iso = lambda d: time.strftime('%Y-%m-%dT%H:%M:%SZ', time.gmtime(time.time() + d)); beat = lambda le='': nob('POST', W + '/k/beat', {'v': 3, 'le': le}, h=H)[1]
le = beat()['le']; ok('live' not in beat(le), 'nothing is sent when nothing changed'); ok(nob('POST', f'{W}/venues/{vid}/live', {'closed': []})[0] == 401, 'nobody closes a lift without signing in')
s, r = op('POST', f'{W}/venues/{vid}/live', {'closed': [{'id': 'L1', 'from': iso(-60), 'to': iso(3600)}, {'id': 'S1', 'from': iso(3600), 'to': ''}], 'shut': ['a'], 'notice': {'en': 'Fire drill at 3'}}); lv = beat(le).get('live'); ok(s == 200 and lv and lv['closed'] == ['L1'] and lv['shut'] == ['a'] and lv['notice']['en'], 'an operator closes a lift now (and the stairs in an hour): the kiosk has it at the next beat', lv)
op('POST', f'{W}/venues/{vid}/live', {'closed': [], 'shut': [], 'notice': None})
# ---------- evacuation ----------
ak = adm('GET', '/api/state')[1]; ak = ak.get('apiKey') or ak.get('settings', {}).get('apiKey') or (adm('GET', '/api/key')[1] if isinstance(adm('GET', '/api/key')[1], dict) else {}).get('key')
ok(nob('POST', W + '/evac', {'venue': vid, 'on': True})[0] == 401 and nob('GET', f'{W}/evac/{vid}/on')[0] in (401, 403) and op('GET', f'{W}/evac/{vid}/on')[0] in (401, 403), 'evacuation: not without signing in or a key, not by a link in a signed-in browser')
op('POST', W + '/evac', {'venue': vid, 'on': True}); ok(beat()['live']['evac'] is True, 'an operator starts it: on the kiosk at the next beat'); op('POST', W + '/evac', {'venue': vid, 'on': False}); ok(not beat()['live']['evac'], 'and ends it')
if ak: ok(nob('GET', f'{W}/evac/all/on?key={ak}')[0] == 200 and beat()['live']['evac'] is True and nob('POST', f'{W}/evac/{vid}/off?key={ak}')[0] == 200 and not beat()['live']['evac'], 'a fire panel starts and ends it with the API key')
else: ok(False, 'the API key could not be read for the test', '')
# ---------- live lists ----------
seen = []
class F(http.server.BaseHTTPRequestHandler):
    def do_GET(s): seen.append((s.path, s.headers.get('X-Token'))); d = {'data': {'rows': [{'t': '10:00', 'room': 'R-1', 'title': 'Audit <b>review</b>', 'zh': '审计'}, {'t': '11:00', 'room': 'board room', 'title': 'Board meeting'}, {'t': '12:00', 'room': '?', 'title': 'Unknown'}]}}; c = json.dumps(d).encode() if 'json' in s.path else 'when,place,text,text_ar\n09:30,Accounts,"Pay, day",يوم الدفع\n'.encode() if 'csv' in s.path else b''; s.send_response(200 if c else 500); s.end_headers(); s.wfile.write(c)
    def log_message(s, *a): pass
fs = http.server.ThreadingHTTPServer(('127.0.0.1', 8071), F); threading.Thread(target=fs.serve_forever, daemon=True).start()
fd = {'id': 'fd1', 'kind': 'web', 'url': 'http://127.0.0.1:8071/list.json', 'path': 'data.rows', 'map': {'when': 't', 'place': 'room', 'text': 'title', 'zh': 'zh'}, 'header': 'X-Token', 'secret': 's3cret-Token', 'mins': 1}
s, r = adm('POST', f'{W}/venues/{vid}/feedtest', fd); ok(s == 200 and [x['place'] for x in r['rows']] == ['a', 'b', None] and r['rows'][0]['text'] == {'en': 'Audit review', 'zh': '审计'}, 'a live list (JSON) is read; rooms found by their own number or name; no HTML', r); ok(adm('POST', f'{W}/venues/{vid}/feedtest', {'id': 'c', 'url': 'http://127.0.0.1:8071/l.csv'})[1]['rows'][0]['text'] == {'en': 'Pay, day', 'ar': 'يوم الدفع'}, 'and a CSV'); ok(ed('POST', f'{W}/venues/{vid}/feedtest', fd)[0] == 403, 'only an administrator chooses the address')
a = ed('GET', f'{W}/venues/{vid}')[1]['venue']; a['feeds'] = [fd]; ed('PUT', f'{W}/venues/{vid}', a); ok(not ed('GET', f'{W}/venues/{vid}')[1]['venue'].get('feeds'), "an editor's address is not taken"); a = adm('GET', f'{W}/venues/{vid}')[1]['venue']; a['feeds'] = [fd]; a['phone'] = True; s, r = adm('PUT', f'{W}/venues/{vid}', a); g = adm('GET', f'{W}/venues/{vid}'); ok(s == 200 and 's3cret' not in json.dumps(g[1]) and g[1]['venue']['feeds'][0]['hasSecret'], "an administrator's is, and its key never comes back out", g[1]['venue'].get('feeds'))
for _ in range(45):
    lst = (beat()['live'] or {}).get('list') or []
    if lst: break
    time.sleep(1)
ok(len(lst) == 3 and ('/list.json', 's3cret-Token') in seen, 'the list reaches the kiosk by itself', lst)
a = adm('GET', f'{W}/venues/{vid}')[1]['venue']; a['feeds'][0]['url'] = 'http://127.0.0.1:8071/other.json'; adm('PUT', f'{W}/venues/{vid}', a); seen.clear(); adm('POST', f'{W}/venues/{vid}/feedtest', adm('GET', f'{W}/venues/{vid}')[1]['venue']['feeds'][0]); ok(seen and all(x[1] is None for x in seen), 'a stored key is not sent to a changed address', seen)
# ---------- phones ----------
tok = adm('GET', f'{W}/venues/{vid}')[1]['venue']['token']; s, r = nob('GET', f'{W}/p/{tok}/bundle'); ok(s == 200 and r['v'] == 3 and 's3cret' not in json.dumps(r) and '8071' not in json.dumps(r), 'the phone map opens with its address'); ok(nob('GET', f'{W}/p/wrong-token-xyz/bundle')[0] == 404, 'a wrong address opens nothing')
s, r = ed('POST', f'{W}/venues/{vid}/token'); ok(s == 403, 'an editor cannot change the phone address'); s, r = adm('POST', f'{W}/venues/{vid}/token'); ok(nob('GET', f'{W}/p/{tok}/bundle')[0] == 404 and nob('GET', f"{W}/p/{r['token']}/bundle")[0] == 200, 'a new address: the old one stops'); tok = r['token']
bad = sum(nob('GET', f'{W}/p/{tok}/live')[0] != 200 for _ in range(300)); ok(bad == 0, '300 phone requests a minute from one guest Wi-Fi address are served', bad)
# ---------- counting ----------
now = iso(0); nob('POST', W + '/k/beat', {'v': 3, 'ev': [{'t': 'touch', 'l': 'ar', 'at': now}, {'t': 'route', 'k': 'a', 'free': True, 'at': now}, {'t': 'search', 'k': 'Pharmacy', 'ok': False, 'at': now}, {'t': 'hack', 'k': 'x'}]}, h=H); nob('POST', f'{W}/p/{tok}/ev', {'ev': [{'t': 'open', 'l': 'en'}, {'t': 'route', 'k': 'b'}]})
s, st = vi('GET', f'{W}/venues/{vid}/stats?days=7'); ok((st['visits'], st['routes'], st['phone'], st['free']) == (2, 2, 1, 1) and st['nores'][0]['k'] == 'pharmacy', 'visits, routes, phones, step-free and words not found are counted', st)
s, c = vi('GET', f'{W}/venues/{vid}/stats.csv?days=7'); ok(s == 200 and b'pharmacy' in c, 'and come out as CSV')
s, r = adm('GET', W); ok(r['kiosks'][0]['online'] and 'hash' not in json.dumps(r), 'the kiosk is shown online')
# ---------- backup ----------
s, bk = adm('GET', '/api/backup'); ok(s == 200 and bk.get('way', {}).get('venues'), 'Way Pro is in the backup', s if s != 200 else list(bk)[:30] if isinstance(bk, dict) else bk[:100])
# ---------- in the browser ----------
errs = []
with sync_playwright() as pw:
    br = pw.chromium.launch(executable_path='/usr/bin/google-chrome', args=['--no-sandbox', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'])
    def shot(p, n):
        if SHOT: p.screenshot(path=f'{SHOT}/{n}.png')
    def page(c, n): p = c.new_page(); p.on('pageerror', lambda e: errs.append(f'{n}: {str(e)[:300]}')); return p
    c = br.new_context(viewport={'width': 1440, 'height': 900}, accept_downloads=True); c.request.post(B + '/api/login', data={'username': 'admin', 'password': 'admin'}); m = page(c, 'manager'); m.goto(B + f'/way#v-{vid}-map'); m.wait_for_selector('.u')
    V_ = lambda: m.evaluate('() => window.__way.V'); saved = lambda: (m.evaluate('() => window.__way.flush()'), m.wait_for_timeout(150))
    def world(x, z): q = m.evaluate('([x,z]) => { const e = __way.ed, r = e.svg.getBoundingClientRect(); return [r.left + e.S.x + x * e.S.k, r.top + e.S.y + z * e.S.k]; }', [x, z]); return q
    def drag(a, b2, steps=6): p0, p1 = world(*a), world(*b2); m.mouse.move(*p0); m.mouse.down(); m.mouse.move(*p1, steps=steps); m.mouse.up(); m.wait_for_timeout(80)
    n0 = len(V_()['floors'][0]['units']); m.click('[data-tool=rect]'); drag((18, 0), (28, 8)); u = V_()['floors'][0]['units'][-1]; ok(len(V_()['floors'][0]['units']) == n0 + 1 and abs(u['poly'][2][0] - 28) < .2, 'a room is drawn by dragging', u)
    m.fill('[data-u=place]', 'Canteen'); m.press('[data-u=place]', 'Tab'); m.wait_for_timeout(150); ok(any(p['name'].get('en') == 'Canteen' for p in V_()['places']) and V_()['floors'][0]['units'][-1].get('place'), 'typing its name makes the place'); shot(m, 'e1')
    m.click('[data-tool=room]'); [m.mouse.click(*world(*q)) for q in ((29, 0), (39.9, 0.1), (40, 6), (29.1, 6))]; m.keyboard.press('Enter'); m.wait_for_timeout(100); u = V_()['floors'][0]['units'][-1]; ok(len(u['poly']) == 4 and [40, 0] in u['poly'], 'a room is drawn corner by corner, and corners snap', u['poly'])
    m.click('[data-tool=select]'); m.mouse.click(*world(35, 3)); drag((40, 6), (40, 8)); u = V_()['floors'][0]['units'][-1]; ok(max(q[1] for q in u['poly']) >= 7.9, 'a corner is moved', u['poly'])
    d0 = m.evaluate('() => { const e = __way.ed, r = e.M.byId[e.sel[0].id]; return [r.door.x, r.door.z]; }'); drag(tuple(d0), (31, 6.2)); ok('door' in V_()['floors'][0]['units'][-1], 'its door is moved by hand', V_()['floors'][0]['units'][-1])
    nu = len(V_()['floors'][0]['units']); m.keyboard.press('Delete'); ok(len(V_()['floors'][0]['units']) == nu - 1, 'Delete removes it'); m.keyboard.press('Control+z'); m.wait_for_timeout(100); ok(len(V_()['floors'][0]['units']) == nu, 'and Undo brings it back'); saved(); ok(len(ed('GET', f'{W}/venues/{vid}')[1]['venue']['floors'][0]['units']) == nu, 'everything is saved by itself')
    m.click('[data-tool=lift]'); m.mouse.click(*world(12, 15)); m.wait_for_timeout(100); u = V_()['floors'][0]['units'][-1]; m.click('[data-lf="1"]'); ok(u['kind'] == 'lift' and u['link'] == 'L2' and any(q.get('link') == 'L2' for q in V_()['floors'][1]['units']), 'a lift is placed with one click and set to stop at level 1', u)
    m.click('[data-tool=kiosk]'); m.mouse.click(*world(24, 17)); m.wait_for_timeout(100); ok(V_()['kiosks'][-1]['type'] == 'kiosk', 'a kiosk is placed'); m.click('[data-tool=obj]'); m.click('[data-ob=tree]'); m.mouse.click(*world(18, 18)); ok(V_()['floors'][0]['objs'][-1]['t'] == 'tree', 'and a tree')
    m.click('[data-tool=route]'); m.select_option('[data-r=to]', label='Board room (1)'); m.wait_for_timeout(200); ok('metres' in m.inner_text('.insp') or ' m' in m.inner_text('.insp'), 'the way is tried in the editor', m.inner_text('.insp')); shot(m, 'e2'); m.click('[data-tool=select]')
    m.click('[data-a=v3]'); m.wait_for_timeout(2500); shot(m, 'e3'); ok(m.locator('.v3 canvas').count() == 1, 'the 3D map stands beside the plan'); m.click('[data-a=v3]')
    # a floor plan picture: rooms are found on it
    m.click('[data-a=addfloor]'); m.wait_for_timeout(200); m.evaluate('''async () => { const c = document.createElement('canvas'); c.width = 840; c.height = 520; const x = c.getContext('2d'); x.fillStyle = '#fff'; x.fillRect(0, 0, 840, 520); x.strokeStyle = '#111'; x.lineWidth = 5; const L = (...p) => { x.beginPath(); for (let i = 0; i < p.length; i += 2) x[i ? 'lineTo' : 'moveTo'](p[i] * 20 + 20, p[i + 1] * 20 + 20); x.stroke(); }; L(0, 10.5, 0, 0, 40, 0, 40, 24, 0, 24, 0, 13.5); for (const y of [10, 14]) for (const i of [0, 1, 2]) { L(i * 40 / 3, y, i * 40 / 3 + 5, y); L(i * 40 / 3 + 6, y, i * 40 / 3 + 40 / 3, y); } for (const i of [1, 2]) { L(i * 40 / 3, 0, i * 40 / 3, 10); L(i * 40 / 3, 14, i * 40 / 3, 24); } x.fillStyle = '#111'; x.font = '18px sans-serif'; x.fillText('Office 1', 60, 110); const b = await new Promise(r => c.toBlob(r, 'image/png')); await __way.ed.readPlan(new File([b], 'plan.png')); }'''); m.wait_for_timeout(300)
    pl = V_()['floors'][2]['plan']; drag((pl['x'] + pl['w'] / 42, pl['z'] + pl['h'] / 26), (pl['x'] + pl['w'] * 41 / 42, pl['z'] + pl['h'] / 26)); m.fill('#scN', '40'); m.click('[data-1]'); m.wait_for_timeout(300); pl = V_()['floors'][2]['plan']; ok(abs(pl['w'] - 42) < .6, 'the plan is set to its real size with one measured line', pl)
    n2 = len(V_()['floors'][2]['units']); m.click('[data-a=find]'); m.wait_for_timeout(1500); ok(len(V_()['floors'][2]['units']) - n2 == 6, 'and six rooms are found on it', len(V_()['floors'][2]['units']) - n2); shot(m, 'e4')
    m.click('[data-tool=select]'); m.evaluate("() => { const e = __way.ed, u = e.F.units.slice(-6), M = e.M, a = u.find(x => M.byId[x.id].x < e.F.plan.x + 14 && M.byId[x.id].z < e.F.plan.z + 12), b = u.find(x => x !== a && Math.abs(M.byId[x.id].z - M.byId[a.id].z) < 2 && M.byId[x.id].x < e.F.plan.x + 28); e.sel = [{ k: 'unit', id: a.id }, { k: 'unit', id: b.id }]; e.inspect(); }"); m.click('[data-a=join]'); m.wait_for_timeout(300); us = V_()['floors'][2]['units']; ok(len(us) - n2 == 5 and max(len(x['poly']) for x in us) <= 6, 'two rooms are joined into one clean room', [len(x['poly']) for x in us])
    # directory
    m.click('[data-tab=places]'); m.click('[data-np]'); m.fill('[data-ml=name][data-l=en]', 'Reception'); m.press('[data-ml=name][data-l=en]', 'Tab'); m.fill('[data-pf=hours]', 'nine to five'); m.press('[data-pf=hours]', 'Tab'); m.wait_for_timeout(150); ok(not [p for p in V_()['places'] if p['name'].get('en') == 'Reception'][0].get('hours'), 'opening hours that cannot be read are refused'); m.fill('[data-pf=hours]', '09:00-17:00'); m.press('[data-pf=hours]', 'Tab'); m.click('[data-hx]'); m.wait_for_timeout(100); m.fill('[data-hd=su]', ''); m.press('[data-hd=su]', 'Tab'); m.wait_for_timeout(100); h = [p for p in V_()['places'] if p['name'].get('en') == 'Reception'][0]['hours']; ok(h['mo'] == '09:00-17:00' and h['su'] == '', 'hours for each day', h); shot(m, 'p1')
    with m.expect_download() as dl: m.click('[data-csv]')
    t = open(dl.value.path(), encoding='utf-8-sig').read(); ok('Reception' in t and 'name_ar' in t, 'the directory goes out as CSV'); open('/tmp/way-in.csv', 'w', encoding='utf8').write('name,name_ar,category,hours\nLibrary,المكتبة,Services,08:00-20:00\nReception,الاستقبال,,\n'); m.click('[data-csvi]'); m.set_input_files('#csvF', '/tmp/way-in.csv'); m.wait_for_timeout(300); ps = {p['name'].get('en'): p for p in V_()['places']}; ok(ps['Library']['name']['ar'] == 'المكتبة' and ps['Reception']['name'].get('ar') == 'الاستقبال' and any(c['name'].get('en') == 'Services' for c in V_()['cats']), 'and a CSV adds a place, a category and a missing language')
    m.click('[data-tab=list]'); m.click('[data-n]'); m.fill('[data-i="0"] [data-ml=text][data-l=en]', 'Open day'); m.press('[data-i="0"] [data-ml=text][data-l=en]', 'Tab'); ok(V_()['list'][0]['text']['en'] == 'Open day', 'a line on the live list')
    m.click('[data-tab=tours]'); m.click('[data-n]'); m.wait_for_timeout(80); m.locator('[data-as]').last.click(); ok(len(V_()['tours']) == 2 and len(V_()['tours'][1]['stops']) == 1, 'a tour'); m.locator('[data-x]').last.click()
    m.click('[data-tab=look]'); m.click('[data-lg=fr]'); ok('fr' in V_()['langs'], 'French is added'); m.click('[data-lg=fr]')
    for x in ('kiosks', 'insights', 'versions'): m.click(f'[data-tab={x}]'); m.wait_for_timeout(500); shot(m, 't_' + x)
    with m.expect_download() as dl: m.click('[data-ex]')
    vf = dl.value.path(); j = json.load(open(vf, encoding='utf8')); ok(j['way'] == 'venue' and j['files'] and 'feeds' not in j['venue'] and 'token' not in j['venue'], 'the venue file carries its pictures, and no addresses or keys')
    m.click('[data-pub]'); m.wait_for_timeout(200); shot(m, 'pub'); m.click('#dlg [data-1]'); m.wait_for_timeout(700); n = nob('GET', W + '/k/bundle', h=H)[1]['v']; ok(n == 4, 'published from the manager', n)
    os.replace(vf, '/tmp/way-in.way.json') if False else open('/tmp/way-in.json', 'w', encoding='utf8').write(open(vf, encoding='utf8').read()); m.click('[data-home] >> nth=0'); m.click('[data-new] >> nth=0'); m.set_input_files('#vfile', '/tmp/way-in.json'); m.wait_for_selector('.u'); ok(V_()['id'] != vid and len(V_()['floors']) == 3, 'the venue file opens as a new venue'); v2 = V_()['id']; m.click('[data-tab=versions]'); m.click('[data-dv]'); m.fill('#dvN', V_()['name']['en']); m.click('#dlg [data-1]'); m.wait_for_selector('.vcard'); ok(ed('GET', f'{W}/venues/{v2}')[0] == 404, 'and is deleted after its name is typed')
    # ---------- a kiosk, paired by hand ----------
    kc = br.new_context(viewport={'width': 1280, 'height': 720}); kp = page(kc, 'kiosk'); kp.goto(B + '/way/kiosk'); kp.wait_for_selector('#msg b'); code = kp.inner_text('#msg b'); shot(kp, 'k0'); m.click('[data-hm=screens]'); m.click('[data-pair]'); m.fill('#kC', code); m.fill('#kN', 'Browser kiosk'); m.wait_for_timeout(400); shot(m, 'pair'); m.click('#dlg [data-1]'); kp.wait_for_function('() => window.__wk && __wk.S', timeout=90000); kp.wait_for_timeout(1500); m.wait_for_function("() => document.querySelector('#ks')?.innerText.includes('Browser kiosk')", timeout=60000); shot(kp, 'k1'); ok('Browser kiosk' in m.inner_text('#ks'), 'the code pairs the screen, and it shows the map')
    kst = lambda: kp.evaluate('() => ({ view: __wk.S.view, lang: __wk.S.lang, evac: !!__wk.S.evac })')
    kp.mouse.click(640, 360); kp.wait_for_timeout(500); kp.evaluate("() => { const b = __wk.M.units.find(u => u.p && u.p.id === 'b'); __wk.go('b'); }"); kp.wait_for_timeout(1500); shot(kp, 'k2'); t = kp.inner_text('#box'); ok('Board room' in t and 'Level 1' in t, 'a route to another floor in words', t[:300])
    op('POST', f'{W}/venues/{vid}/live', {'closed': [{'id': 'L1'}, {'id': 'L2'}]}); kp.wait_for_timeout(5500); t2 = kp.inner_text('#box'); ok('tairs' in t2, 'both lifts closed: the route changes to the stairs while the visitor looks', t2[:400]); shot(kp, 'k3'); op('POST', f'{W}/venues/{vid}/live', {'closed': []})
    op('POST', W + '/evac', {'venue': vid, 'on': True}); kp.wait_for_timeout(5500); shot(kp, 'k4'); ok(kst()['evac'], 'evacuation takes the screen over', kst()); op('POST', W + '/evac', {'venue': vid, 'on': False}); kp.wait_for_timeout(5500); ok(not kst()['evac'], 'and gives it back')
    kp.mouse.click(640, 360); kp.wait_for_timeout(500)
    for l in ('ar', 'zh'): kp.locator(f'[data-l={l}]').first.click(); kp.evaluate("() => __wk.go('b')"); kp.wait_for_timeout(1200); shot(kp, 'k_' + l)
    kc.set_offline(True); kp.wait_for_timeout(500)
    try: kp.reload(timeout=60000); kp.wait_for_function('() => window.__wk && __wk.S', timeout=60000); off = True
    except Exception as e: off = str(e)
    ok(off is True, 'with the network gone, the kiosk restarts and still shows the map', off); kp.evaluate("() => __wk.go('a')"); kc.set_offline(False); kp.wait_for_timeout(6000); s, r = adm('GET', W); bk_ = [x for x in r['kiosks'] if x['name'] == 'Browser kiosk'][0]; ok(bk_['online'], 'and comes back by itself')
    adm('DELETE', f"{W}/kiosks/{bk_['id']}"); kp.wait_for_selector('#msg b', timeout=60000); ok(True, 'a removed kiosk shows a new code')
    # ---------- a phone ----------
    ph = br.new_context(viewport={'width': 390, 'height': 844}, is_mobile=True, has_touch=True, device_scale_factor=2); pp = page(ph, 'phone'); pp.goto(f'{B}/way/m/{tok}?f=q1&t=a'); pp.wait_for_function('() => window.__wk && __wk.S', timeout=60000); pp.wait_for_timeout(2000); shot(pp, 'ph'); t = pp.inner_text('#box'); ok('Accounts' in t, 'a phone opened from a sticker shows the way to the place in its link', t[:300])
    ph2 = page(ph, 'phone2'); ph2.goto(B + '/way/m/not-a-real-token'); ph2.wait_for_timeout(1500); ok(ph2.locator('#msg h1').is_visible(), 'a wrong phone address says so')
    # ---------- languages and roles of the manager ----------
    for l in ('ar', 'zh'):
        x = br.new_context(viewport={'width': 1440, 'height': 900}); x.request.post(B + '/api/login', data={'username': 'admin', 'password': 'admin'}); x.add_init_script(f"localStorage.setItem('wp-lang','{l}')"); q = page(x, 'manager ' + l); left = set()
        for tb in ('map', 'places', 'list', 'tours', 'kiosks', 'look', 'insights', 'versions'):
            q.goto(f'{B}/way#v-{vid}-{tb}'); q.reload(); q.wait_for_selector('.tabs .on'); q.wait_for_timeout(700); shot(q, f'm_{l}_{tb}')
            left |= set(q.evaluate(r"""() => { const o = []; const w = document.createTreeWalker(document.querySelector('#app'), 4); while (w.nextNode()) { const n = w.currentNode; if (n.parentElement.closest('svg,select.lang,option,code')) continue; const t = n.data.trim(); if (/[A-Za-z]{4,}/.test(t)) o.push(t); } for (const e of document.querySelectorAll('#app [title],#app [aria-label],#app [placeholder]')) for (const a of ['title', 'aria-label', 'placeholder']) { const t = e.getAttribute(a); if (t && /[A-Za-z]{4,}/.test(t)) o.push(t); } return o; }"""))
        KEEP = {'place', 'when', 'text', 'pharmacy', 'Español', 'Français', 'Kiosk 2', 'Reception', 'English', 'Way Pro', 'Language', 'Lobby', 'Lift sticker', 'Kiosk 3', 'Lobby screen', 'Admin', 'Administrator', 'admin', 'Editor', 'text_ar', 'text_zh', 'Authorization', 'first', 'Hipersign'}; left = {t for t in left if t not in KEEP and not any(t.endswith(e) for e in ('· English', '· Français', '· Español')) and not any(w in t for w in ('JSON', 'WebP', 'Hipersign', 'Library', 'Canteen', 'Services', 'http', 'Short walk', 'Ed ', '· Ed', 'dmin'))}; ok(not left, f'the manager has no English left over in {l}', left)
        ok(q.evaluate('() => document.documentElement.dir') == ('rtl' if l == 'ar' else 'ltr'), 'and reads the right way'); x.close()
    x = br.new_context(viewport={'width': 1440, 'height': 900}); x.request.post(B + '/api/login', data={'username': 'op', 'password': 'Test-pass-2026!'}); q = page(x, 'viewer'); q.goto(f'{B}/way#v-{vid}-map'); q.wait_for_selector('.u'); ok(q.locator('[data-pub]').count() == 0 and q.locator('[data-tool=rect]').is_disabled(), 'an operator sees the map but cannot change it'); x.close()
    x = br.new_context(viewport={'width': 390, 'height': 844}); x.request.post(B + '/api/login', data={'username': 'admin', 'password': 'admin'}); q = page(x, 'small'); w = []
    for tb in ('map', 'places', 'list', 'kiosks', 'look', 'insights'):
        q.goto(f'{B}/way#v-{vid}-{tb}'); q.reload(); q.wait_for_timeout(1200); shot(q, 's_' + tb)
        if q.evaluate('() => document.documentElement.scrollWidth > innerWidth + 1'): w.append(tb)
    ok(not w, 'the manager fits a phone', w); x.close()
    # ---------- inside the console ----------
    k_ = page(c, 'console'); k_.goto(B + '/#way'); k_.wait_for_timeout(2500); fr = [f for f in k_.frames if '/way?embed' in f.url]; ok(fr and fr[0].locator('.vcard').count() >= 1 and 'Way Pro' in k_.inner_text('#prodSw'), 'the console has Way Pro as a product, with its pages inside', k_.url); shot(k_, 'console'); k_.click('#prodSw button'); k_.wait_for_timeout(300); shot(k_, 'console2')
    ok(not errs, 'no script errors anywhere', errs); br.close()
s, r = adm('POST', '/api/restore', bk) if isinstance(bk, dict) else (0, ''); ok(s == 200, 'the backup goes back in', (s, r)); time.sleep(1); adm = U('admin', 'admin'); s, r = adm('GET', f'{W}/venues/{vid}'); ok(s == 200 and r['venue']['name']['en'] == 'Test Tower' and nob('GET', W + '/k/bundle', h=H)[1]['v'] == 3, 'with the venue as it was, and the paired kiosk still paired', (s, str(r)[:200]))
s, r = adm('DELETE', f'{W}/venues/{vid}'); ok(s == 200 and nob('GET', W + '/k/bundle', h=H)[1]['venue'] is None, 'a deleted venue leaves the kiosk')
print(f'{fails} FAILED' if fails else 'ALL OK'); sys.exit(1 if fails else 0)
