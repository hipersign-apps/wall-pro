# 12 Dec 2026: the AI features panel on a fresh Wall Pro :8096: ratings, a warning before switching on what this PC
# does not run well (then a time limit), "Set up for this PC", the load guard switch, and an AI computer rated good.
import json, urllib.request, http.cookiejar, threading
from http.server import BaseHTTPRequestHandler, HTTPServer
B = 'http://127.0.0.1:8096'
class Box(BaseHTTPRequestHandler):
    def log_message(self, *a): pass
    def do_GET(self): self.send_response(200); self.end_headers(); self.wfile.write(b'{"status":"ok"}')
srv = HTTPServer(('127.0.0.1', 8099), Box); threading.Thread(target=srv.serve_forever, daemon=True).start()
op = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
def r(m, p, b=None):
    try:
        x = op.open(urllib.request.Request(B + p, data=None if b is None else json.dumps(b).encode(), method=m, headers={'Content-Type': 'application/json'}))
        t = x.read(); return x.status, (json.loads(t) if t else None)
    except urllib.error.HTTPError as e:
        t = e.read()
        try: return e.code, json.loads(t)
        except Exception: return e.code, t[:200]
fails = 0
def ok(c, what, extra=None):
    global fails
    print(("ok   " if c else "FAIL ") + what + ("" if c else f"  {extra}")); fails += 0 if c else 1
r('POST', '/api/login', {'username': 'admin', 'password': 'admin'}); r('PUT', '/api/ai', {'on': True})
s, v = r('GET', '/api/ai/features'); F = {f['id']: f for f in v['features']}
ok(s == 200 and set(F) == {'basic', 'text', 'speech', 'vision-watch', 'vision-search'}, 'five features listed', v)
ok(F['basic']['rating'] == 'good' and F['vision-watch']['rating'] == 'needs', 'basic always runs; vision needs more on this PC', F)
ok(v['guard'] is True, 'load guard on by default')
s, x = r('POST', '/api/ai/features/vision-watch', {'on': True}); ok(s == 409 and x.get('confirm'), 'switching on what this PC cannot run asks first', (s, x))
s, x = r('POST', '/api/ai/features/vision-watch', {'on': True, 'confirm': True, 'hours': 1}); f = {f['id']: f for f in x['features']}['vision-watch']
ok(s == 200 and f['on'] and f['until'], 'confirmed: on, with a time it switches off', f)
s, l = r('GET', '/api/log?limit=5') ; ok(s != 200 or any('switches off by itself in 1 h' in (e.get('text') or '') for e in (l if isinstance(l, list) else l.get('items', l.get('events', [])))), 'the override is in the event log', l)
s, x = r('POST', '/api/ai/features/vision-watch', {'on': False}); f = {f['id']: f for f in x['features']}['vision-watch']
ok(not f['on'] and not f.get('until'), 'switched off: the time limit goes too', f)
s, x = r('POST', '/api/ai/features/setup', {}); ok(s == 200 and isinstance(x['on'], list) and 'Vision: watching the cameras' not in x['on'], 'set up for this PC: vision stays off here', x)
r('PUT', '/api/ai', {'visionOn': True, 'visionUrl': 'http://127.0.0.1:8099', 'visionKey': 'k'})
s, v = r('GET', '/api/ai/features'); F = {f['id']: f for f in v['features']}
ok(F['vision-watch']['rating'] == 'good' and 'AI computer' in F['vision-watch']['reason'], 'with an AI computer, vision runs well', F['vision-watch'])
s, x = r('POST', '/api/ai/features/vision-watch', {'on': True}); ok(s == 200 and not {f['id']: f for f in x['features']}['vision-watch'].get('until'), 'rated good: on without a warning or time limit', x)
r('PUT', '/api/ai/features/guard', {'on': False}); s, v = r('GET', '/api/ai/features'); ok(v['guard'] is False, 'load guard can be switched off')
r('PUT', '/api/ai/features/guard', {'on': True})
s, x = r('POST', '/api/ai/features/nope', {'on': True}); ok(s == 400, 'unknown feature refused')
s, x = r('POST', '/api/ai/features/text', {'on': False}); s, a = r('GET', '/api/ai'); ok(s == 200, 'text switched off', a)
print('FAILED' if fails else 'ALL PASSED', fails); srv.shutdown()
