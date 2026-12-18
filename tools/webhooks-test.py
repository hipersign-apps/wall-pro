# 18 Dec 2026 (Sign Pro R3): outgoing webhooks against a receiver on 127.0.0.1:8193 that checks every signature.
# Screens offline and back, alerts starting and ending, a playlist saved, yesterday's proof of play, a test call,
# retries after a failure, the secret shown once, the API page and Canva links. Needs a fresh server on --base (admin/admin)
# started with WALLPRO_DSWATCH_FAST=1 (offline "minutes" count as seconds, watch every second).
import argparse, hashlib, hmac, http.cookiejar, http.server, json, sys, threading, time, urllib.request
ap = argparse.ArgumentParser(); ap.add_argument('--base', default='http://127.0.0.1:8096'); A = ap.parse_args(); B = A.base
fails = 0
def ok(c, what, extra=None):
    global fails
    print(("ok   " if c else "FAIL ") + what + ("" if c else f"  {extra}")); fails += 0 if c else 1
GOT = []; SECRET = {'v': ''}; FAIL_NEXT = {'n': 0}
class H(http.server.BaseHTTPRequestHandler):
    def log_message(self, *a): pass
    def do_POST(self):
        body = self.rfile.read(int(self.headers['Content-Length']))
        if FAIL_NEXT['n'] > 0: FAIL_NEXT['n'] -= 1; self.send_response(503); self.end_headers(); return
        sig = dict(p.split('=', 1) for p in self.headers.get('X-Hipersign-Signature', '').split(','))
        good = hmac.compare_digest(hmac.new(SECRET['v'].encode(), sig.get('t', '').encode() + b'.' + body, hashlib.sha256).hexdigest(), sig.get('v1', '')) and abs(time.time() - int(sig.get('t', 0))) < 300
        j = json.loads(body); GOT.append((self.headers['X-Hipersign-Event'], j, good, self.headers['X-Hipersign-Delivery'], self.path))
        self.send_response(204); self.end_headers()
srv = http.server.ThreadingHTTPServer(('127.0.0.1', 8193), H); threading.Thread(target=srv.serve_forever, daemon=True).start()
op = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
def r(m, p, b=None, jar=True):
    o = op if jar else urllib.request.build_opener()
    try:
        x = o.open(urllib.request.Request(B + p, data=None if b is None else json.dumps(b).encode(), method=m, headers={'Content-Type': 'application/json'})); t = x.read()
        return x.status, (json.loads(t) if t else None)
    except urllib.error.HTTPError as e:
        t = e.read()
        try: return e.code, json.loads(t)
        except Exception: return e.code, t[:200]
def wait(ev, n=1, secs=8, path=None):
    end = time.time() + secs
    while time.time() < end:
        g = [x for x in GOT if x[0] == ev and (path is None or x[4] == path)]
        if len(g) >= n: return g
        time.sleep(0.2)
    return [x for x in GOT if x[0] == ev and (path is None or x[4] == path)]
r('POST', '/api/login', {'username': 'admin', 'password': 'admin'})
s, x = r('POST', '/api/webhooks', {'url': 'ftp://x', 'events': ['screen.offline']}); ok(s == 400, 'an address without http(s) is refused', x)
s, x = r('POST', '/api/webhooks', {'url': 'http://127.0.0.1:8193/a', 'events': []}); ok(s == 400, 'no events: refused', x)
s, x = r('POST', '/api/webhooks', {'name': 'Helpdesk', 'url': 'http://127.0.0.1:8193/a', 'events': ['*']})
ok(s == 200 and x['secret'].startswith('whsec_') and len(x['secret']) == 54, 'a webhook is added and its secret shown once', x)
SECRET['v'] = x['secret']; hid = x['hook']['id']
s, l = r('GET', '/api/webhooks'); ok(s == 200 and l['hooks'][0]['hasSecret'] and 'secret' not in json.dumps(l['hooks']) and SECRET['v'] not in json.dumps(l), 'the list never shows the secret', l['hooks'])
ok(set(l['events']) >= {'screen.offline', 'screen.online', 'alert.started', 'alert.ended', 'proof_of_play.ready', 'content.published'}, 'the events on offer', l['events'])

r('POST', f'/api/webhooks/{hid}/test'); g = wait('test')
ok(g and g[0][2] and g[0][1]['data']['message'].startswith('A test') and g[0][1]['id'] == g[0][3], 'a test call arrives, signed', g[:1])
# content.published
s, pl = r('PUT', '/api/ds/playlists', {'name': 'Webhook demo', 'items': [{'kind': 'text', 'title': 'Hello', 'secs': 5}]}); g = wait('content.published')
ok(g and g[-1][2] and g[-1][1]['data']['playlist']['name'] == 'Webhook demo', 'saving a playlist: content.published', g[-1:] if g else GOT[-3:])
# alerts
s, al = r('POST', '/api/ds/alerts', {'text': 'Fire drill at 11', 'style': 'warning', 'pos': 'band', 'minutes': 0}); g = wait('alert.started')
ok(g and g[-1][2] and g[-1][1]['data']['alert']['text'] == 'Fire drill at 11', 'an alert on the screens: alert.started', g[-1:] if g else None)
r('DELETE', '/api/ds/alerts/' + al['id']); g = wait('alert.ended')
ok(g and g[-1][1]['data']['alert']['id'] == al['id'], 'cleared: alert.ended', g[-1:] if g else None)
# screens offline and back
r('PUT', '/api/ds/notify', {'offlineMin': 2})
s, pr = r('POST', '/signage/api/pair', {}, jar=False); s, pp = r('POST', '/api/ds/players/pair', {'code': pr['code'], 'name': 'Lobby', 'groups': ['Kochi']}); s, poll = r('GET', '/signage/api/pair/' + pr['id'], jar=False); K = poll['key']
def report(): r('POST', '/signage/api/report?k=' + K, {'showing': 'Breakfast'}, jar=False)
report(); time.sleep(1.5); report()
g = wait('screen.offline', secs=10)
ok(g and g[-1][2] and g[-1][1]['data']['screen']['name'] == 'Lobby' and g[-1][1]['data']['showing'] == 'Breakfast', 'a screen goes quiet: screen.offline', g[-1:] if g else None)
report(); g = wait('screen.online', secs=6)
ok(g and g[-1][1]['data']['screen']['groups'] == ['Kochi'], 'it checks in again: screen.online', g[-1:] if g else None)
# proof of play
s, x = r('POST', '/api/webhooks/proof-of-play', {}); g = wait('proof_of_play.ready')
ok(s == 200 and x['sent'] == 1 and g and 'report' in g[-1][1]['data'] and g[-1][1]['data']['link'].startswith('/api/ds/reports?from='), 'yesterday\'s proof of play', g[-1:] if g else x)
# only the chosen events; off means off
s, x = r('POST', '/api/webhooks', {'name': 'Only alerts', 'url': 'http://127.0.0.1:8193/b', 'events': ['alert.started']}); sec2 = x['secret']
r('POST', '/api/webhooks', {'id': hid, 'on': False})
n0 = len(GOT); r('PUT', '/api/ds/playlists', {'id': pl['id'], 'name': 'Webhook demo', 'items': [{'kind': 'text', 'title': 'Hi', 'secs': 5}]}); time.sleep(2)
ok(len(GOT) == n0, 'a webhook that is off, or not asked for that event, gets nothing', GOT[n0:])
SECRET['v'] = sec2
s, al = r('POST', '/api/ds/alerts', {'text': 'Second', 'minutes': 0}); g = wait('alert.started', path='/b')
ok(g and g[-1][2], 'the second webhook has its own secret', g[-1:] if g else None)
r('DELETE', '/api/ds/alerts/' + al['id'])
# retries
FAIL_NEXT['n'] = 1; s, al = r('POST', '/api/ds/alerts', {'text': 'Third', 'minutes': 0}); g = wait('alert.started', n=2, path='/b', secs=10)
time.sleep(1); s, l = r('GET', '/api/webhooks'); d = [x for x in l['recent'] if x['event'] == 'alert.started' and x['tries'] == 2]
ok(len(g) >= 2 and d and d[0]['result'] == 'delivered', 'a failed call is tried again and delivered', l['recent'][:3])
r('DELETE', '/api/ds/alerts/' + al['id'])
s, x = r('DELETE', '/api/webhooks/' + hid); s, l = r('GET', '/api/webhooks'); ok(len(l['hooks']) == 1, 'a webhook is deleted')
s, x = r('GET', '/api/webhooks', jar=False); ok(s in (401, 403), 'signed out: no webhooks')

# Canva links
for link, good in [('https://www.canva.com/design/DAF1234567/AbCdEf1234/view', True), ('https://www.canva.com/design/DAF1234567/AbCdEf1234/view?utm_content=x&utm_source=sharebutton', True),
                   ('https://www.canva.com/design/DAF1234567/AbCdEf1234/watch', True), ('https://www.canva.com/design/DAF1234567/edit', False), ('https://canva.link/abc', False), ('https://example.com/x', False)]:
    s, x = r('POST', '/api/ds/canva', {'url': link})
    ok((s == 200 and x['url'] == 'https://www.canva.com/design/DAF1234567/AbCdEf1234/view?embed') if good else s == 400, ('Canva link taken: ' if good else 'Canva link refused: ') + link, x)
s, pl2 = r('PUT', '/api/ds/playlists', {'name': 'Canva', 'items': [{'kind': 'web', 'url': 'https://www.canva.com/design/DAF1234567/AbCdEf1234/view', 'title': 'Menu', 'secs': 15}]})
ok(s == 200 and pl2['items'][0]['url'].endswith('/view?embed'), 'a Canva item in a playlist plays the embed address', pl2)
s, x = r('PUT', '/api/ds/playlists', {'name': 'Canva bad', 'items': [{'kind': 'web', 'url': 'https://www.canva.com/design/DAF1234567/edit', 'secs': 15}]}); ok(s == 400 and 'sign-in' in x['error'], 'a Canva edit link in a playlist is refused with the way to fix it', x)

# The API page and the OpenAPI file.
s, spec = r('GET', '/api/openapi.json', jar=False)
ok(s == 200 and '/api/webhooks' in spec['paths'] and '/signage/hook/{key}/{name}' in spec['paths'] and '/auth/sso/start' in spec['paths'], 'the OpenAPI file lists Sign Pro, webhooks and single sign-on', list(spec['paths'])[-6:])
from playwright.sync_api import sync_playwright
with sync_playwright() as p:
    br = p.chromium.launch(executable_path='/usr/bin/google-chrome'); pg = br.new_page(); errs = []; pg.on('pageerror', lambda e: errs.append(str(e)))
    pg.goto(B + '/api.html'); pg.wait_for_timeout(1500)
    t = pg.inner_text('main')
    ok('Receiving webhooks' in t and 'X-Hipersign-Signature' in t and 'Set a value from a webhook address' in t, 'the API page explains webhooks and the Sign Pro calls')
    # The Python sample on the page checks a real call.
    code = pg.inner_text('#whv-curl')
    ns = {}; exec(code, ns)
    b = b'{"a":1}'; tt = str(int(time.time())); mac = hmac.new(b'whsec_x', tt.encode() + b'.' + b, hashlib.sha256).hexdigest()
    ok(ns['verify']('whsec_x', b, f't={tt},v1={mac}') and not ns['verify']('whsec_y', b, f't={tt},v1={mac}'), 'the Python sample on the page checks signatures')
    ok(not errs, 'no script errors on the API page', errs)
    # 100 more ready-made slides (150 in total), each drawn once.
    pg.goto(B + '/signage?preview=1'); pg.wait_for_timeout(500)
    res = pg.evaluate('''async () => { for (const s of ['/design-templates.js', '/design-templates-r3.js', '/design-templates-r4.js']) await new Promise(r => { const e = document.createElement('script'); e.src = s; e.onload = r; document.head.append(e); });
      const all = HSDesign.templates(null, 'en'), x = all.filter(t => t.id.startsWith('x-')), y = all.filter(t => t.id.startsWith('y-')); let bad = [];
      for (const t of x.concat(y)) { const c = document.createElement('div'); c.style.cssText = 'width:320px;height:180px;position:relative'; document.body.append(c);
        try { HSDesign.render(c, t.d, { brand: HSDesign.BRAND0, edit: true }); if (!c.textContent.trim()) bad.push(t.id); } catch (e) { bad.push(t.id + ': ' + e.message); } c.remove(); }
      return { total: all.length, r3: x.length, r4: y.length, ids: new Set(x.concat(y).map(t => t.id)).size, cats: Object.keys(HSDesign.CATS).length, bad }; }''')
    ok(res['r3'] == 100 and res['r4'] == 150 and res['ids'] == 250 and res['total'] >= 300 and not res['bad'], f"250 more slides in R3 and R4 ({res['total']} in English in all), each draws", res)
    br.close()
print('PASS' if fails == 0 else f'{fails} FAILED'); srv.shutdown(); sys.exit(1 if fails else 0)
