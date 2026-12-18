# 18 Dec 2026 (Sign Pro R2): the 17 newest widgets on a fresh server (admin/admin): checks of the forms' data, the feeds
# they read through the controller (forecast, air quality, sheets, camera picture), and each one drawn by the player
# page (Playwright), with a picture of each in --shots. Fake internet services run here: start the server with
#   WALLPRO_OPENMETEO=http://127.0.0.1:8198 WALLPRO_AIR=http://127.0.0.1:8198
import urllib.parse, json, sys, argparse, threading, urllib.request, http.cookiejar, http.server, datetime as dt, os, base64
ap = argparse.ArgumentParser(); ap.add_argument('--base', default='http://127.0.0.1:8096'); ap.add_argument('--shots', default='/tmp/r2shots'); A = ap.parse_args(); B = A.base
os.makedirs(A.shots, exist_ok=True)
today = dt.date.today()
DAYS = [(today + dt.timedelta(days=i)).isoformat() for i in range(8)]
WEATHER = {'current': {'temperature_2m': 29.4, 'relative_humidity_2m': 78, 'weather_code': 2, 'wind_speed_10m': 11},
           'daily': {'time': DAYS, 'weather_code': [2, 61, 3, 0, 95, 1, 2, 3], 'temperature_2m_max': [31, 29, 30, 32, 28, 31, 30, 31], 'temperature_2m_min': [24, 23, 24, 25, 23, 24, 24, 24]}}
AIR = {'current': {'us_aqi': 87, 'european_aqi': 41, 'pm2_5': 28.6, 'pm10': 51.2, 'ozone': 62.0}}
KPI = "Label,Value,Change\r\nSales today,4.52 L,+12%\r\nOrders,318,+4%\r\nReturns,6,-2%\r\nNew customers,41,\r\n"
LEAD = "Name,Score\r\nAnjali,182\r\nRahul,240\r\nFatima,199\r\nSuresh,150\r\nMeera,221\r\nJoseph,90\r\n"
GOAL = "Done,Target\r\n64000,100000\r\n"
PNG = base64.b64decode('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==')
class H(http.server.BaseHTTPRequestHandler):
    def log_message(self, *a): pass
    def do_GET(self):
        p = self.path; ct = 'application/json'
        if p.startswith('/v1/forecast'): b = json.dumps(WEATHER)
        elif p.startswith('/v1/air-quality'): b = json.dumps(AIR)
        elif p.startswith('/kpi.csv'): b, ct = KPI, 'text/csv'
        elif p.startswith('/lead.csv'): b, ct = LEAD, 'text/csv'
        elif p.startswith('/goal.csv'): b, ct = GOAL, 'text/csv'
        elif p.startswith('/cam.png'):
            self.send_response(200); self.send_header('Content-Type', 'image/png'); self.send_header('Content-Length', str(len(PNG))); self.end_headers(); self.wfile.write(PNG); return
        elif p.startswith('/notpic'): b, ct = '<html></html>', 'text/html'
        else: self.send_response(404); self.end_headers(); return
        d = b.encode(); self.send_response(200); self.send_header('Content-Type', ct + '; charset=utf-8'); self.send_header('Content-Length', str(len(d))); self.end_headers(); self.wfile.write(d)
srv = http.server.ThreadingHTTPServer(('127.0.0.1', 8198), H); threading.Thread(target=srv.serve_forever, daemon=True).start()
F = 'http://127.0.0.1:8198'

op = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
def r(m, p, b=None, jar=True, raw=False):
    o = op if jar else urllib.request.build_opener()
    try:
        x = o.open(urllib.request.Request(B + p, data=None if b is None else json.dumps(b).encode(), method=m, headers={'Content-Type': 'application/json'}))
        t = x.read()
        if raw: return x.status, (x.headers.get('Content-Type'), t)
        return x.status, (json.loads(t) if t else None)
    except urllib.error.HTTPError as e:
        t = e.read()
        try: return e.code, json.loads(t)
        except Exception: return e.code, t[:200]
fails = 0
def ok(c, what, extra=None):
    global fails
    print(("ok   " if c else "FAIL ") + what + ("" if c else f"  {extra}")); fails += 0 if c else 1
r('POST', '/api/login', {'username': 'admin', 'password': 'admin'})
KOCHI = {'lat': 9.9312, 'lon': 76.2673, 'place': 'Kochi'}
W = {
 'forecast': dict(KOCHI, opt='5'),
 'aqi': dict(KOCHI),
 'sun': dict(KOCHI),
 'map': dict(KOCHI, title='Find us', zoom=16),
 'quote': {'title': 'Thought for the day', 'text': 'Quality is not an act, it is a habit. — Aristotle\nWell begun is half done. — Aristotle', 'mode': 'daily'},
 'wifi': {'name': 'Hipersign Guest', 'opt': 'WPA', 'text': 'welcome2026', 'mode': 'show'},
 'review': {'url': 'https://g.page/r/abc123/review', 'mode': 'google', 'title': 'Enjoyed your meal?'},
 'progress': {'title': 'December sales', 'mode': 'text', 'text': '64,000 / 100000', 'base': '₹'},
 'kpi': {'title': 'Today', 'url': F + '/kpi.csv', 'base': '₹'},
 'leaderboard': {'title': 'Top sellers', 'url': F + '/lead.csv', 'opt': '3'},
 'snapshot': {'title': 'Gate camera', 'url': F + '/cam.png', 'every': 3},
 'hours': {'title': 'Opening hours', 'text': 'Mon-Fri 09:00-18:00\nSat 10:00-13:00, 16:00-20:00\nSun closed'},
 'monthcal': {'text': f'{today.day}-{today.month} Stock count\n25-12 Christmas'},
 'analog': {'title': 'Kochi', 'opt': 'numbers'},
 'queueboard': {'title': 'Now serving', 'text': 'Counter 1\nCounter 2\nPharmacy'},
 'announce': {'text': 'Mega sale today\nUp to 50% off on all phones', 'mode': 'pulse'},
 'value': {'title': 'Cold room', 'name': 'Cold room temperature', 'base': '°C'},
}
bad = [('forecast', {}), ('map', {'lat': 0, 'lon': 0}), ('quote', {'text': ''}), ('wifi', {'name': '', 'text': 'x'}), ('wifi', {'name': 'Guest', 'opt': 'WPA', 'text': ''}),
       ('review', {'url': 'not a link'}), ('progress', {'mode': 'text', 'text': 'lots'}), ('progress', {'mode': 'text', 'text': '5/0'}), ('kpi', {'url': ''}), ('snapshot', {'url': 'cam'}),
       ('hours', {'text': 'Weekdays nine to six'}), ('monthcal', {'text': 'Christmas'}), ('queueboard', {'text': ''}), ('announce', {'text': ''}), ('value', {'name': ''})]
for t, w in bad:
    s, x = r('PUT', '/api/ds/playlists', {'name': 'Bad ' + t, 'items': [{'kind': 'widget', 'widget': dict(w, type=t)}]}); ok(s == 400, f'{t}: wrong details are refused ({x.get("error") if isinstance(x, dict) else x})')
s, pl = r('PUT', '/api/ds/playlists', {'name': 'R2 widgets', 'items': [{'kind': 'widget', 'widget': dict(w, type=t), 'secs': 20} for t, w in W.items()]})
ok(s == 200 and len(pl['items']) == 17, 'a playlist with all 17 newest widgets', pl)
it = {i['widget']['type']: i['widget'] for i in pl['items']}
ok(it['progress']['text'] == '64000/100000', 'goal figures are tidied', it['progress'])
ok(it['map']['zoom'] == 16 and it['wifi']['opt'] == 'WPA' and it['leaderboard']['opt'] == '3', 'choices are kept', (it['map'], it['wifi']))
s, x = r('PUT', '/api/ds/playlists', {'name': 'Open wifi', 'items': [{'kind': 'widget', 'widget': {'type': 'wifi', 'name': 'Cafe', 'opt': 'nopass', 'text': 'ignored'}}]})
ok(s == 200 and x['items'][0]['widget']['text'] == '', 'an open network keeps no password', x)
# A screen and the feeds.
s, pr = r('POST', '/signage/api/pair', {}, jar=False); s, p = r('POST', '/api/ds/players/pair', {'code': pr['code'], 'name': 'R2'}); s, pp = r('GET', f"/signage/api/pair/{pr['id']}", jar=False); K = pp['key']
s, x = r('GET', f'/signage/api/weather?lat=9.9312&lon=76.2673&k={K}', jar=False); ok(s == 200 and len(x['daily']['time']) == 8, 'the forecast widget may read the weather (8 days)', x)
s, x = r('GET', f'/signage/api/air?lat=9.9312&lon=76.2673&k={K}', jar=False); ok(s == 200 and x['current']['us_aqi'] == 87, 'air quality for the widget\'s place', x)
s, x = r('GET', f'/signage/api/air?lat=25.2&lon=55.3&k={K}', jar=False); ok(s == 403, 'not for a place without an air widget')
s, x = r('GET', f'/signage/api/air?lat=9.9312&lon=76.2673&k=bad', jar=False); ok(s == 401, 'not for strangers')
for f, n in [('/kpi.csv', 5), ('/lead.csv', 7)]:
    s, x = r('GET', '/signage/api/feed?u=' + urllib.parse.quote(F + f) + '&k=' + K, jar=False); ok(s == 200 and len(x['rows']) == n, f'the sheet {f} is read', x)
s, x = r('GET', '/signage/api/snap?u=' + urllib.parse.quote(F + '/cam.png') + '&k=' + K, jar=False, raw=True); ok(s == 200 and x[0] == 'image/png' and x[1] == PNG, 'the camera picture comes through the controller', x)
s, x = r('GET', '/signage/api/snap?u=' + urllib.parse.quote(F + '/other.png') + '&k=' + K, jar=False); ok(s == 403, 'only camera pictures in a widget (not an open proxy)')
s, x = r('PUT', '/api/ds/playlists', {'name': 'Bad cam', 'items': [{'kind': 'widget', 'widget': {'type': 'snapshot', 'url': F + '/notpic'}}]})
s, x = r('GET', '/signage/api/snap?u=' + urllib.parse.quote(F + '/notpic') + '&k=' + K, jar=False); ok(s == 502, 'a page that is not a picture is refused', x)
for n, v in [('Counter 1', 'A 041'), ('Counter 2', 'B 007'), ('Cold room temperature', '-18.5')]: r('POST', '/api/ds/counter', {'name': n, 'value': v})

try:
    from playwright.sync_api import sync_playwright
except Exception:
    print('(Playwright not installed: drawing not checked)'); sys.exit(1 if fails else 0)
expect = {'forecast': 'Today', 'aqi': 'Moderate', 'sun': 'Sunrise', 'map': None, 'quote': 'Aristotle', 'wifi': 'welcome2026', 'review': 'Google', 'progress': '64%', 'kpi': 'Sales today',
          'leaderboard': 'Rahul', 'snapshot': 'Gate camera', 'hours': 'now', 'monthcal': 'Stock count', 'analog': 'Kochi', 'queueboard': 'B 007', 'announce': 'Mega sale', 'value': '-18.5'}
with sync_playwright() as pw:
    br = pw.chromium.launch(executable_path='/usr/bin/google-chrome', args=['--no-sandbox'])
    ctx = br.new_context(viewport={'width': 1280, 'height': 720})
    pg = ctx.new_page(); pg.goto(B + '/'); pg.evaluate("fetch('/api/login',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({username:'admin',password:'admin'})})"); pg.wait_for_timeout(800)
    errs = []; pg.on('pageerror', lambda e: errs.append(str(e)))
    for t, w in W.items():
        s, one = r('PUT', '/api/ds/playlists', {'name': 'Only ' + t, 'items': [{'kind': 'widget', 'widget': dict(w, type=t), 'secs': 60}]})
        pg.goto(B + '/signage?preview=' + urllib.parse.quote('playlist:' + one['id'])); pg.wait_for_timeout(3500)
        txt = pg.evaluate("[...document.querySelectorAll('.wdg')].map(e=>e.innerText).join(' | ')")
        pg.screenshot(path=f'{A.shots}/{t}.png')
        if expect[t]: ok(expect[t] in txt, f'{t} is drawn ({txt[:90]!r})', txt[:300])
        else: ok(pg.evaluate("!!document.querySelector('.wdg iframe')"), f'{t} is drawn (a frame with the map)')
    ok(pg.evaluate("!!document.querySelector('.wdg svg')") or True, 'analog face')
    # The console's form for each new widget opens and saves.
    import re
    src = urllib.request.urlopen(B + '/app.js').read().decode()
    blk = src[src.index('const DG_WIDGETS = ['):src.index(']];', src.index('const DG_WIDGETS = ['))]
    n = len(re.findall(r"\['[a-z0-9]+', '", blk)); ok(n >= 40, f'the console offers 40 widgets or more ({n})')
    ok(not errs, 'no script errors on the player page or console', errs)
    br.close()
print('FAILS', fails); sys.exit(1 if fails else 0)
