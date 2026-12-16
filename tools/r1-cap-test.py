# 16 Dec 2026 (Sign Pro R1): emergency alerts from a CAP feed, on a fresh server (admin/admin) started with
# WALLPRO_CAP_SECS=3. A fake agency here publishes an RSS feed of CAP files: a Severe flood warning for Ernakulam, a
# Moderate one elsewhere, a test message; then cancels the flood warning.
import json, sys, time, threading, urllib.request, urllib.parse, http.cookiejar, http.server, datetime as dt
B = 'http://127.0.0.1:8096'; F = 'http://127.0.0.1:8198'
exp = (dt.datetime.now(dt.timezone.utc) + dt.timedelta(hours=3)).strftime('%Y-%m-%dT%H:%M:%S+00:00')
def cap(i, sev, area, head, status='Actual', mt='Alert', refs=''):
    return f'''<?xml version="1.0"?><alert xmlns="urn:oasis:names:tc:emergency:cap:1.2"><identifier>{i}</identifier><sender>ndma</sender><sent>2026-12-16T10:00:00+05:30</sent><status>{status}</status><msgType>{mt}</msgType><scope>Public</scope>{f"<references>{refs}</references>" if refs else ""}
<info><language>en-IN</language><category>Met</category><event>Flood</event><urgency>Immediate</urgency><severity>{sev}</severity><certainty>Likely</certainty><expires>{exp}</expires><headline>{head}</headline><instruction>Move to higher ground.</instruction><area><areaDesc>{area}</areaDesc></area></info></alert>'''
FILES = {'/c1.xml': cap('IN-1', 'Severe', 'Ernakulam, Kerala', 'Flood warning for Ernakulam'), '/c2.xml': cap('IN-2', 'Moderate', 'Thrissur, Kerala', 'Heavy rain in Thrissur'),
         '/c3.xml': cap('IN-3', 'Extreme', 'Ernakulam', 'Test message', status='Test')}
ITEMS = ['/c1.xml', '/c2.xml', '/c3.xml']
def rss(): return '<?xml version="1.0"?><rss version="2.0"><channel><title>SACHET</title>' + ''.join(f'<item><title>x</title><link>{F}{p}</link></item>' for p in ITEMS) + '</channel></rss>'
class H(http.server.BaseHTTPRequestHandler):
    def log_message(self, *a): pass
    def do_GET(self):
        b = rss() if self.path == '/rss.xml' else FILES.get(self.path)
        if b is None: self.send_response(404); self.end_headers(); return
        d = b.encode(); self.send_response(200); self.send_header('Content-Type', 'application/xml'); self.send_header('Content-Length', str(len(d))); self.end_headers(); self.wfile.write(d)
srv = http.server.ThreadingHTTPServer(('127.0.0.1', 8198), H); threading.Thread(target=srv.serve_forever, daemon=True).start()
op = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
def r(m, p, b=None, jar=True):
    o = op if jar else urllib.request.build_opener()
    try:
        x = o.open(urllib.request.Request(B + p, data=None if b is None else json.dumps(b).encode(), method=m, headers={'Content-Type': 'application/json'})); t = x.read(); return x.status, (json.loads(t) if t else None)
    except urllib.error.HTTPError as e:
        t = e.read()
        try: return e.code, json.loads(t)
        except Exception: return e.code, t[:200]
fails = 0
def ok(c, what, extra=None):
    global fails
    print(("ok   " if c else "FAIL ") + what + ("" if c else f"  {extra}")); fails += 0 if c else 1
r('POST', '/api/login', {'username': 'admin', 'password': 'admin'})
s, pr = r('POST', '/signage/api/pair', {}, jar=False); s, p = r('POST', '/api/ds/players/pair', {'code': pr['code'], 'name': 'Lobby', 'groups': ['Kochi']}); s, pp = r('GET', f"/signage/api/pair/{pr['id']}", jar=False); K = pp['key']
def alerts(): s, b = r('GET', '/signage/api/bundle?k=' + K, jar=False); return b.get('alerts', [])
s, t = r('POST', '/api/ds/alertfeeds/test', {'url': F + '/rss.xml', 'minSeverity': 'Severe', 'area': 'Ernakulam'})
ok(s == 200 and t['count'] == 3 and [a['show'] for a in t['alerts']] == [True, False, False], 'test: 3 messages read through their links, 1 would show (Severe, Ernakulam, not a test)', t)
s, x = r('PUT', '/api/ds/alertfeeds', {'url': 'nope'}); ok(s == 400, 'a wrong address is refused')
s, f = r('PUT', '/api/ds/alertfeeds', {'name': 'SACHET', 'url': F + '/rss.xml', 'minSeverity': 'Severe', 'area': 'Ernakulam', 'groups': ['Kochi']}); ok(s == 200, 'feed saved', f)
for _ in range(30):
    a = alerts()
    if a: break
    time.sleep(1)
ok(len(a) == 1 and a[0]['text'].startswith('Flood warning for Ernakulam') and a[0]['style'] == 'emergency' and a[0]['id'].startswith('cap'), 'the Severe flood warning is on the screen by itself, in red', a)
s, fl = r('GET', '/api/ds/alertfeeds'); ok(fl[0]['active'] == 1 and not fl[0]['error'], 'the feed shows 1 alert on', fl)
# The agency cancels it.
FILES['/c4.xml'] = cap('IN-4', 'Severe', 'Ernakulam', 'Cancelled', mt='Cancel', refs='ndma,IN-1,2026-12-16T10:00:00+05:30'); ITEMS.append('/c4.xml')
for _ in range(30):
    a = alerts()
    if not a: break
    time.sleep(1)
ok(not a, 'the cancel message takes it down', a)
# A new one, cleared by hand, stays down.
FILES['/c5.xml'] = cap('IN-5', 'Extreme', 'Ernakulam', 'Dam gates opening'); ITEMS.append('/c5.xml')
for _ in range(30):
    a = alerts()
    if a: break
    time.sleep(1)
ok(len(a) == 1 and 'Dam gates' in a[0]['text'], 'a new Extreme alert goes up', a)
s, x = r('DELETE', '/api/ds/alerts/' + a[0]['id']); time.sleep(8); a = alerts(); ok(not a, 'cleared by hand, the feed does not put it back', a)
s, x = r('DELETE', '/api/ds/alertfeeds/' + f['id']); ok(s == 200, 'feed removed')
print('FAILS', fails); sys.exit(1 if fails else 0)
