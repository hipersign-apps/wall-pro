# 16 Dec 2026 (Sign Pro R1): the 15 newer widgets on a fresh server (admin/admin): checks of the forms' data, the feeds
# they read through the controller (rates, calendar, rooms), and each one drawn by the player page (Playwright), with a
# picture of each in --shots. Fake internet services run here: start the server with
#   WALLPRO_FX=http://127.0.0.1:8199 WALLPRO_GOLD=http://127.0.0.1:8199
import urllib.parse, json, sys, argparse, threading, urllib.request, http.cookiejar, http.server, datetime as dt, os
ap = argparse.ArgumentParser(); ap.add_argument('--base', default='http://127.0.0.1:8096'); ap.add_argument('--shots', default='/tmp/r1shots'); A = ap.parse_args(); B = A.base
os.makedirs(A.shots, exist_ok=True)
now = dt.datetime.now(dt.timezone.utc)
ICS = ("BEGIN:VCALENDAR\r\nVERSION:2.0\r\n" +
       "".join(f"BEGIN:VEVENT\r\nUID:e{i}\r\nSUMMARY:{t}\r\nDTSTART:{(now + dt.timedelta(hours=h)).strftime('%Y%m%dT%H%M%SZ')}\r\nDTEND:{(now + dt.timedelta(hours=h + 1)).strftime('%Y%m%dT%H%M%SZ')}\r\nEND:VEVENT\r\n" for i, (t, h) in enumerate([('Board meeting', -0.5), ('Lunch with Gulf partners', 2), ('Product demo', 26)])) +
       "END:VCALENDAR\r\n")
SHEET = "Category,Item,Price,Note,Available\r\nStarters,Chicken 65,180,spicy,yes\r\nStarters,Gobi Manchurian,140,veg,yes\r\nMains,Kerala Biryani,240,,yes\r\nMains,Appam and Stew,160,veg,no\r\nDrinks,Fresh Lime,60,,yes\r\n"
PEOPLE = "Name,Date,Type,Department\r\n" + f"Anjali Nair,{now.day}-{now.month},birthday,Accounts\r\nRahul K,{now.day}-{now.month}-2019,anniversary,Sales\r\n"
class H(http.server.BaseHTTPRequestHandler):
    def log_message(self, *a): pass
    def do_GET(self):
        p = self.path
        if p.startswith('/v6/latest/USD'): b = json.dumps({'result': 'success', 'time_last_update_utc': 'Wed, 16 Dec 2026 00:02:31 +0000', 'rates': {'USD': 1, 'INR': 85.0, 'AED': 3.6725, 'SAR': 3.75, 'EUR': 0.92, 'GBP': 0.79}}); ct = 'application/json'
        elif p.startswith('/price/XAU'): b = json.dumps({'name': 'Gold', 'price': 2650.0, 'symbol': 'XAU', 'updatedAt': '2026-12-16T10:00:00Z'}); ct = 'application/json'
        elif p.startswith('/cal.ics'): b = ICS; ct = 'text/calendar'
        elif p.startswith('/menu.csv'): b = SHEET; ct = 'text/csv'
        elif p.startswith('/people.csv'): b = PEOPLE; ct = 'text/csv'
        elif p.startswith('/dash'): b = '<html><body style="margin:0;background:#eef"><h1 style="font:64px sans-serif">Sales today ₹ 4,52,000</h1></body></html>'; ct = 'text/html'
        else: self.send_response(404); self.end_headers(); return
        d = b.encode(); self.send_response(200); self.send_header('Content-Type', ct + '; charset=utf-8'); self.send_header('Content-Length', str(len(d))); self.end_headers(); self.wfile.write(d)
srv = http.server.ThreadingHTTPServer(('127.0.0.1', 8199), H); threading.Thread(target=srv.serve_forever, daemon=True).start()
F = 'http://127.0.0.1:8199'

op = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
def r(m, p, b=None, jar=True):
    o = op if jar else urllib.request.build_opener()
    try:
        x = o.open(urllib.request.Request(B + p, data=None if b is None else json.dumps(b).encode(), method=m, headers={'Content-Type': 'application/json'}))
        t = x.read(); return x.status, (json.loads(t) if t else None)
    except urllib.error.HTTPError as e:
        t = e.read()
        try: return e.code, json.loads(t)
        except Exception: return e.code, t[:200]
fails = 0
def ok(c, what, extra=None):
    global fails
    print(("ok   " if c else "FAIL ") + what + ("" if c else f"  {extra}")); fails += 0 if c else 1
r('POST', '/api/login', {'username': 'admin', 'password': 'admin'})

W = {
 'dashboard': {'title': 'Sales', 'url': F + '/dash', 'refresh': 1, 'zoom': 100},
 'ticker': {'title': 'NEWS', 'mode': 'text', 'text': 'Kerala Biryani 20% off today\nOpen 9 am to 11 pm\nOrder on the app', 'every': 6},
 'prayer': {'title': '', 'lat': 9.9312, 'lon': 76.2673, 'place': 'Kochi', 'mode': 'karachi', 'opt': 'shafi'},
 'dates': {'opt': 'gregorian,hijri,indian,malayalam,arabic'},
 'rates': {'title': 'Today\'s rates', 'base': 'INR', 'text': 'USD,AED,SAR,EUR,GBP', 'opt': 'gold'},
 'events': {'title': 'Today', 'url': F + '/cal.ics', 'mode': 'today'},
 'rooms': {'title': 'Meeting rooms'},
 'slides': {'url': 'https://docs.google.com/presentation/d/e/2PACX-abc/pub?start=false', 'every': 8},
 'social': {'title': 'Follow us', 'text': 'https://www.instagram.com/p/C1234567890/\nhttps://x.com/hipersign/status/1234567890123'},
 'people': {'title': 'Celebrations', 'mode': 'sheet', 'url': F + '/people.csv'},
 'menu': {'title': 'Menu', 'url': F + '/menu.csv', 'base': '₹'},
 'worldclock': {'title': 'Our offices', 'text': 'Asia/Kolkata=Kochi\nAsia/Dubai=Dubai\nEurope/London=London\nAmerica/New_York=New York'},
 'safety': {'title': 'Days without an accident', 'to': (now - dt.timedelta(days=128)).strftime('%Y-%m-%d'), 'text': '211', 'caption': 'Wear your helmet'},
 'notices': {'title': 'Notices', 'text': 'Fire drill on Friday\nAssemble at the car park at 11:00.\n\nCanteen closed on Sunday', 'every': 5},
 'schedule': {'title': 'Today', 'text': '09:00-09:30 Registration\n09:30-10:30 Keynote\n10:30-11:00 Break\n11:00-12:30 Workshops\n12:30-13:30 Lunch\n13:30-17:00 Demos'},
}
# Checks of what a form sends.
bad = [('dashboard', {'url': 'nope'}), ('prayer', {}), ('rates', {'text': '', 'opt': ''}), ('ticker', {'mode': 'text', 'text': ''}), ('events', {'url': 'x'}), ('social', {'text': 'https://example.com/a'}),
       ('worldclock', {'text': 'Mars/Base'}), ('safety', {'to': 'yesterday'}), ('notices', {'text': ''}), ('schedule', {'text': 'Lunch at noon'}), ('menu', {'url': ''}), ('people', {'mode': 'text', 'text': ''})]
for t, w in bad:
    s, x = r('PUT', '/api/ds/playlists', {'name': 'Bad ' + t, 'items': [{'kind': 'widget', 'widget': dict(w, type=t)}]}); ok(s == 400, f'{t}: wrong details are refused ({x.get("error") if isinstance(x, dict) else x})')
s, pl = r('PUT', '/api/ds/playlists', {'name': 'R1 widgets', 'items': [{'kind': 'widget', 'widget': dict(w, type=t), 'secs': 20} for t, w in W.items()]})
ok(s == 200 and len(pl['items']) == 15, 'a playlist with all 15 newer widgets', pl)
it = {i['widget']['type']: i['widget'] for i in pl['items']}
ok(it['slides']['url'].startswith('https://docs.google.com/presentation/d/e/2PACX-abc/embed?start=true&loop=true&delayms=8000'), 'a Google Slides link plays on its own', it['slides']['url'])
s, x = r('PUT', '/api/ds/playlists', {'name': 'Looker', 'items': [{'kind': 'widget', 'widget': {'type': 'dashboard', 'url': 'https://lookerstudio.google.com/reporting/abc-123/page/p_1'}}]})
ok(s == 200 and x['items'][0]['widget']['url'] == 'https://lookerstudio.google.com/embed/reporting/abc-123/page/p_1', 'a Looker Studio link becomes its embed link', x)
s, x = r('PUT', '/api/ds/playlists', {'name': 'Grafana', 'items': [{'kind': 'widget', 'widget': {'type': 'dashboard', 'url': 'https://grafana.example.com/d/abCD12/plant?orgId=1'}}]})
ok(s == 200 and x['items'][0]['widget']['url'].endswith('&kiosk'), 'a Grafana dashboard opens in kiosk mode', x)
# A screen and the feeds.
s, pr = r('POST', '/signage/api/pair', {}, jar=False); s, p = r('POST', '/api/ds/players/pair', {'code': pr['code'], 'name': 'R1'}); s, pp = r('GET', f"/signage/api/pair/{pr['id']}", jar=False); K = pp['key']
s, x = r('GET', '/signage/api/rates?b=INR&k=' + K, jar=False)
ok(s == 200 and abs(x['rates']['USD'] - 85.0) < 0.01 and abs(x['rates']['AED'] - 85 / 3.6725) < 0.01 and x['gold'] and abs(x['gold']['k24'] - 2650 / 31.1035 * 85) < 1, 'rates in rupees, and gold per gram', x)
s, x = r('GET', '/signage/api/rates?b=AED&k=' + K, jar=False); ok(s == 403, 'only for a currency a widget uses')
s, x = r('GET', '/signage/api/rates?b=INR&k=bad', jar=False); ok(s == 401, 'not for strangers')
s, x = r('GET', '/signage/api/events?u=' + urllib.parse.quote(F + '/cal.ics') + '&k=' + K, jar=False)
ok(s == 200 and [e['title'] for e in x['events']][:3] == ['Board meeting', 'Lunch with Gulf partners', 'Product demo'], 'the calendar\'s events, in order', x)
s, x = r('GET', '/signage/api/events?u=' + urllib.parse.quote(F + '/other.ics') + '&k=' + K, jar=False); ok(s == 403, 'only calendars in a widget (not an open proxy)')
s, x = r('GET', '/signage/api/feed?u=' + urllib.parse.quote(F + '/menu.csv') + '&k=' + K, jar=False); ok(s == 200 and x['rows'][1][1] == 'Chicken 65', 'the menu sheet is read', x)
s, x = r('GET', '/signage/api/feed?u=' + urllib.parse.quote(F + '/people.csv') + '&k=' + K, jar=False); ok(s == 200 and len(x['rows']) == 3, 'the people sheet is read', x)
s, sp = r('POST', '/api/spaces', {'name': 'Board room', 'site': 'Kochi', 'source': 'local', 'capacity': 12})
s, x = r('GET', '/signage/api/rooms?k=' + K, jar=False); ok(s == 200 and any(m['name'] == 'Board room' for m in x['rooms']), 'Book Pro rooms for the rooms widget', x)
s, b = r('GET', '/signage/api/bundle?k=' + K, jar=False); ok(s == 200, 'the bundle has the widgets')

# Each widget drawn by the player page.
try:
    from playwright.sync_api import sync_playwright
except Exception:
    print('(Playwright not installed: drawing not checked)'); sys.exit(1 if fails else 0)
expect = {'dashboard': None, 'ticker': 'Biryani', 'prayer': 'Maghrib', 'dates': 'Hijri', 'rates': 'Gold 22K', 'events': 'Board meeting', 'rooms': 'Board room', 'slides': None, 'social': None,
          'people': 'Anjali Nair', 'menu': 'Kerala Biryani', 'worldclock': 'Dubai', 'safety': '128', 'notices': 'Fire drill', 'schedule': 'Keynote'}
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
        else: ok(pg.evaluate("!!document.querySelector('.wdg iframe')"), f'{t} is drawn (a frame with the page)')
    ok(not errs, 'no script errors on the player page', errs)
    br.close()
print('FAILS', fails); sys.exit(1 if fails else 0)
