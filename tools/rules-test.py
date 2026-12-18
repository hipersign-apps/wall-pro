# 18 Dec 2026 (Sign Pro R3): rules ("show this when…"). Air quality, a word in a value, a cell of a sheet, up to four
# conditions together; the webhook that sets values without signing in; the player's decision for each rule.
# Needs a fresh server on --base (admin/admin) started with WALLPRO_OPENMETEO and WALLPRO_AIR at http://127.0.0.1:8198.
import argparse, http.cookiejar, http.server, json, sys, threading, urllib.request, urllib.parse
ap = argparse.ArgumentParser(); ap.add_argument('--base', default='http://127.0.0.1:8096'); A = ap.parse_args(); B = A.base
fails = 0
def ok(c, what, extra=None):
    global fails
    print(("ok   " if c else "FAIL ") + what + ("" if c else f"  {extra}")); fails += 0 if c else 1
CSV = 'Item,Stock,Status\nBiryani,0,Sold out\nDosa,140,Open\n'
class H(http.server.BaseHTTPRequestHandler):
    def log_message(self, *a): pass
    def do_GET(self):
        if self.path.startswith('/v1/air-quality'): b, ct = json.dumps({'current': {'us_aqi': 156, 'pm2_5': 61.5}}), 'application/json'
        elif self.path.startswith('/v1/forecast'): b, ct = json.dumps({'current': {'temperature_2m': 31.5, 'weather_code': 61, 'is_day': 1}, 'daily': {}}), 'application/json'
        elif self.path.startswith('/s.csv'): b, ct = CSV, 'text/csv'
        else: self.send_response(404); self.end_headers(); return
        d = b.encode(); self.send_response(200); self.send_header('Content-Type', ct); self.send_header('Content-Length', str(len(d))); self.end_headers(); self.wfile.write(d)
srv = http.server.ThreadingHTTPServer(('127.0.0.1', 8198), H); threading.Thread(target=srv.serve_forever, daemon=True).start()
SHEET = 'http://127.0.0.1:8198/s.csv'

op = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
def r(m, p, b=None, jar=True, raw=None, ctype='application/json'):
    o = op if jar else urllib.request.build_opener()
    data = raw if raw is not None else (None if b is None else json.dumps(b).encode())
    try:
        x = o.open(urllib.request.Request(B + p, data=data, method=m, headers={'Content-Type': ctype})); t = x.read()
        return x.status, (json.loads(t) if t else None)
    except urllib.error.HTTPError as e:
        t = e.read()
        try: return e.code, json.loads(t)
        except Exception: return e.code, t[:200]
r('POST', '/api/login', {'username': 'admin', 'password': 'admin'})
r('PUT', '/api/ds/place', {'name': 'Kochi', 'lat': 9.93, 'lon': 76.27})

items = [
 {'kind': 'text', 'title': 'Masks', 'secs': 5, 'when': {'kind': 'aqi', 'op': 'above', 'value': 150}},
 {'kind': 'text', 'title': 'Fire drill', 'secs': 5, 'when': {'kind': 'counter', 'name': 'Status', 'op': 'is', 'text': 'Fire drill'}},
 {'kind': 'text', 'title': 'Biryani sold out', 'secs': 5, 'when': {'kind': 'sheet', 'url': SHEET, 'cell': 'b2', 'op': 'below', 'value': 1}},
 {'kind': 'text', 'title': 'Rainy breakfast', 'secs': 5, 'when': {'kind': 'time', 'from': '00:00', 'to': '23:59', 'also': [{'kind': 'weather', 'is': 'rain'}, {'kind': 'counter', 'name': 'Queue', 'op': 'above', 'value': 5}]}},
 {'kind': 'text', 'title': 'Too many', 'secs': 5, 'when': {'kind': 'temp', 'op': 'above', 'value': 20, 'also': [{'kind': 'temp', 'op': 'above', 'value': i} for i in range(5)]}},
 {'kind': 'text', 'title': 'Open', 'secs': 5, 'when': {'kind': 'sheet', 'url': 'https://docs.google.com/spreadsheets/d/abcDEF123/edit#gid=7', 'cell': 'C3', 'op': 'isnot', 'text': 'Closed'}},
]
s, pl = r('PUT', '/api/ds/playlists', {'name': 'Rules R3', 'items': items}); its = pl['items'] if s == 200 else []
ok(s == 200, 'a playlist with the new rules is saved', pl)
if s == 200:
    ok(its[0]['when']['kind'] == 'aqi' and its[0]['when']['value'] == 150, 'air quality rule kept')
    ok(its[1]['when']['op'] == 'is' and its[1]['when']['text'] == 'Fire drill', 'a word in a value: kept', its[1]['when'])
    ok(its[2]['when']['cell'] == 'B2' and its[2]['when']['url'] == SHEET, 'sheet rule: the cell is written in capitals', its[2]['when'])
    ok([w['kind'] for w in its[3]['when']['also']] == ['weather', 'counter'], 'conditions together (and)', its[3]['when'])
    ok(len(its[4]['when']['also']) == 3, 'at most four conditions', len(its[4]['when']['also']))
    ok(its[5]['when']['url'] == 'https://docs.google.com/spreadsheets/d/abcDEF123/export?format=csv&gid=7', 'a Google Sheet link as copied becomes its CSV address', its[5]['when']['url'])
for bad in [{'kind': 'sheet', 'url': SHEET, 'cell': 'Z9'}, {'kind': 'sheet', 'url': 'ftp://x/y', 'cell': 'A1'}, {'kind': 'sheet', 'url': SHEET, 'cell': ''},
            {'kind': 'time', 'from': '07:00', 'to': '09:00', 'also': [{'kind': 'magic'}]}, {'kind': 'counter', 'name': '', 'op': 'is', 'text': 'x'}]:
    s, x = r('PUT', '/api/ds/playlists', {'name': 'Bad', 'items': [{'kind': 'text', 'title': 'x', 'when': bad}]}); ok(s == 400, 'refused: ' + json.dumps(bad), x)

# The webhook.
s, h = r('GET', '/api/ds/hook'); ok(s == 200 and h['url'] == '', 'no webhook address until one is made', h)
s, h = r('POST', '/api/ds/hook'); url = h.get('url', ''); ok(s == 200 and url.startswith(B + '/signage/hook/') and len(url.split('/')[-2]) == 32, 'a webhook address is made', h)
path = url[len(B):]
s, x = r('GET', path + 'Status?value=' + urllib.parse.quote('Fire drill'), jar=False); ok(s == 200 and x['value'] == 'Fire drill', 'GET sets a word', x)
s, x = r('POST', path + 'Queue', {'value': 7}, jar=False); ok(s == 200 and x['value'] == '7', 'POST with JSON sets a number', x)
s, x = r('POST', path + 'Queue?step=next', raw=b'', jar=False); ok(s == 200 and x['value'] == '8', 'step adds one', x)
s, x = r('POST', path + 'Visitors', raw=b'value=42', ctype='application/x-www-form-urlencoded', jar=False); ok(s == 200 and x['value'] == '42', 'a form post sets a value', x)
s, x = r('GET', '/signage/hook/' + '0' * 32 + '/Queue?value=1', jar=False); ok(s == 404, 'a wrong key is refused', x)
old = path; s, h2 = r('POST', '/api/ds/hook'); s, x = r('GET', old + 'Queue?value=1', jar=False); ok(s == 404, 'a new address ends the old one', x)
path = h2['url'][len(B):]; r('GET', path + 'Queue?value=8', jar=False)
s, d = r('GET', '/api/ds'); ok((d.get('counters') or {}).get('Status') == 'Fire drill', 'the console sees the values', d.get('counters'))

# A screen: sheets read for rules, facts with air quality.
s, pr = r('POST', '/signage/api/pair', {}, jar=False); s, pp = r('POST', '/api/ds/players/pair', {'code': pr['code'], 'name': 'Rules'}); s, poll = r('GET', '/signage/api/pair/' + pr['id'], jar=False); K = poll['key']
r('PUT', '/api/ds/default', {'content': 'playlist:' + pl['id']})
s, f = r('GET', '/signage/api/feed?k=' + K + '&u=' + urllib.parse.quote(SHEET), jar=False); ok(s == 200 and f['rows'][1][1] == '0', 'a sheet used only by a rule can be read by the screen', f)
s, f = r('GET', '/signage/api/feed?k=' + K + '&u=' + urllib.parse.quote('http://127.0.0.1:8198/other.csv'), jar=False); ok(s == 403, 'another address cannot', f)
s, f = r('GET', '/signage/api/facts?k=' + K + '&air=1', jar=False); ok(s == 200 and f['air']['aqi'] == 156 and f['weather']['sky'] == 'rain', 'facts: air quality 156, raining', f)
s, bd = r('GET', '/signage/api/bundle?k=' + K, jar=False); bit = bd['playlists'][pl['id']]['items']
ok(bit[3]['when']['also'][1]['name'] == 'Queue' and bd['counters']['Queue'] == '8', 'the screen gets the rules and values', bit[3]['when'])

# The player decides.
from playwright.sync_api import sync_playwright
with sync_playwright() as p:
    br = p.chromium.launch(executable_path='/usr/bin/google-chrome'); pg = br.new_page(); errs = []; pg.on('pageerror', lambda e: errs.append(str(e)))
    pg.goto(B + '/signage?preview=1'); pg.wait_for_timeout(800)
    def dec(w, facts, counters, sheets):
        return pg.evaluate('([w, f, c, s]) => { B = { counters: c }; FACTS = f; SHEETS = s; return whenOk(w); }', [w, facts, counters, sheets])
    rows = [['Item', 'Stock', 'Status'], ['Biryani', '0', 'Sold out'], ['Dosa', '140', 'Open']]
    F = {'weather': {'sky': 'rain', 'rain': True, 'tempC': 31}, 'air': {'aqi': 156}}
    S = {SHEET: {'rows': rows, 'at': 0}}
    C = {'Status': 'Fire drill', 'Queue': '8'}
    cases = [
     ('air 156 > 150', {'kind': 'aqi', 'op': 'above', 'value': 150}, F, True),
     ('air 156 not < 100', {'kind': 'aqi', 'op': 'below', 'value': 100}, F, False),
     ('no air known: waits', {'kind': 'aqi', 'op': 'above', 'value': 0}, {'weather': F['weather']}, False),
     ('Status is "fire drill" (any case)', {'kind': 'counter', 'name': 'Status', 'op': 'is', 'text': 'fire DRILL'}, F, True),
     ('Status is not "Open"', {'kind': 'counter', 'name': 'Status', 'op': 'isnot', 'text': 'Open'}, F, True),
     ('Missing value is "x": no', {'kind': 'counter', 'name': 'Nope', 'op': 'is', 'text': 'x'}, F, False),
     ('Queue 8 > 5', {'kind': 'counter', 'name': 'Queue', 'op': 'above', 'value': 5}, F, True),
     ('sheet B2 (0) < 1', {'kind': 'sheet', 'url': SHEET, 'cell': 'B2', 'op': 'below', 'value': 1}, F, True),
     ('sheet B3 (140) > 100', {'kind': 'sheet', 'url': SHEET, 'cell': 'B3', 'op': 'above', 'value': 100}, F, True),
     ('sheet C2 is "Sold out"', {'kind': 'sheet', 'url': SHEET, 'cell': 'C2', 'op': 'is', 'text': 'sold out'}, F, True),
     ('sheet cell out of the table: no', {'kind': 'sheet', 'url': SHEET, 'cell': 'C9', 'op': 'is', 'text': 'x'}, F, False),
     ('sheet not read yet: waits', {'kind': 'sheet', 'url': 'http://other', 'cell': 'A1', 'op': 'above', 'value': -1}, F, False),
     ('all day AND raining AND queue > 5', {'kind': 'time', 'from': '00:00', 'to': '23:59', 'also': [{'kind': 'weather', 'is': 'rain'}, {'kind': 'counter', 'name': 'Queue', 'op': 'above', 'value': 5}]}, F, True),
     ('… AND queue > 10: no', {'kind': 'time', 'from': '00:00', 'to': '23:59', 'also': [{'kind': 'weather', 'is': 'rain'}, {'kind': 'counter', 'name': 'Queue', 'op': 'above', 'value': 10}]}, F, False),
    ]
    for what, w, f, want in cases:
        got = dec(w, f, C, S); ok(got is want, 'player: ' + what, got)
    need = pg.evaluate("() => { B = { playlists: { a: { items: [{ when: { kind: 'time', from: '01:00', to: '02:00', also: [{ kind: 'aqi', op: 'above', value: 1 }, { kind: 'sheet', url: 'u1', cell: 'A1' }] } }] } } }; return rulesNeed(); }")
    ok(need['air'] and need['weather'] and need['sheets'] == ['u1'], 'the player knows to fetch air quality and the sheet', need)
    ok(not errs, 'no script errors on the player page', errs)
    # The console's rule editor: two conditions.
    ctx = br.new_context(viewport={'width': 1280, 'height': 900}); cp = ctx.new_page(); cerr = []; cp.on('pageerror', lambda e: cerr.append(str(e)))
    cp.goto(B + '/'); cp.evaluate("fetch('/api/login',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({username:'admin',password:'admin'})})"); cp.wait_for_timeout(600)
    cp.goto(B + '/#signage'); cp.wait_for_timeout(2500)
    import pathlib, re
    js = pathlib.Path(__file__).resolve().parent.parent.joinpath('console', 'app.js').read_text()
    src = js[js.index('const DG_SKY ='):js.index('const DG_RULES =')]   # app.js is a module: its functions are not global
    got = cp.evaluate("(src) => (new Function(src + '; return dgWhenText;'))()({kind:'time',from:'07:00',to:'11:00',also:[{kind:'weather',is:'rain'},{kind:'sheet',cell:'B2',op:'is',text:'0'}]})", src)
    ok(got == 'When 07:00–11:00 and raining and cell B2 is "0"', 'the rule reads as a sentence', got)
    ok(not cerr, 'no script errors on the console', cerr)
    br.close()
print('PASS' if fails == 0 else f'{fails} FAILED'); sys.exit(1 if fails else 0)
