# 12 Dec 2026: control-room AI phase 2 (vision) on a fresh Wall Pro :8096 with data in $WPDATA: an AI box that answers
# like llama-server, the requirements notice, watch rules, and plain-word search over descriptions.
import json, urllib.request, http.cookiejar, os, time, threading, datetime as dt
from http.server import BaseHTTPRequestHandler, HTTPServer
B = 'http://127.0.0.1:8096'; DATA = os.environ.get('WPDATA', '/tmp/wpl')
class Box(BaseHTTPRequestHandler):
    def log_message(self, *a): pass
    def do_GET(self):
        ok = self.headers.get('Authorization') == 'Bearer box-key'
        self.send_response(200 if ok else 401); self.end_headers(); self.wfile.write(b'{"status":"ok"}')
    def do_POST(self):
        n = int(self.headers.get('Content-Length', 0)); self.rfile.read(n)
        self.send_response(200); self.send_header('Content-Type', 'application/json'); self.end_headers()
        self.wfile.write(json.dumps({'choices': [{'message': {'content': '{"caption":"a white truck at the gate","found":[]}'}}]}).encode())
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
ids = {}
for n in ['Gate 2', 'Car park', 'Lobby']:
    s, x = r('POST', '/api/sources', {'name': n, 'type': 'stream', 'addr': 'rtsp://10.0.0.5/' + n.replace(' ', '')}); ids[n] = x['id']
s, v = r('GET', '/api/ai/vision'); ok(s == 200 and 'Vision is switched off' in v['status'] and '12 GB' in v['needs'] and 'Hipersign AI computer' in v['needs'], 'off by default; the requirements are shown', v)
ok(v['capacity']['warn'] and 'AI computer' in v['capacity']['warn'], 'this PC is too weak: says so, suggests an AI computer', v['capacity'])
s, x = r('PUT', '/api/ai', {'visionOn': True, 'visionUrl': 'not a url'}); ok(s == 400, 'a wrong AI box address is refused')
r('PUT', '/api/ai', {'visionOn': True, 'visionUrl': 'http://127.0.0.1:8099', 'visionKey': 'box-key', 'watchOn': True, 'watchSec': 30})
for _ in range(15):
    s, v = r('GET', '/api/ai/vision')
    if v['status'] == 'running': break
    time.sleep(2)
ok(v['status'] == 'running' and v['where'] == 'AI box http://127.0.0.1:8099' and v['capacity'].get('warn') is None, 'the AI box answers: vision runs there, no hardware warning', v)
ok(v['defaults'] and any('fire' in x['text'] for x in v['rules']), 'default things to look for: fire, person down, fights, crashes, flooding')
s, v = r('PUT', '/api/ai/vision/rules', [{'text': 'a person in the car park', 'sources': [ids['Car park']], 'from': '22:00', 'to': '06:00', 'priority': 2}, {'text': 'smoke or fire', 'priority': 3, 'onWall': True}])
ok(s == 200 and len(v['rules']) == 2 and v['rules'][0]['from'] == '22:00' and not v['defaults'], 'own rules saved (with hours and cameras)', v)
s, x = r('PUT', '/api/ai/vision/rules', [{'text': ''}]); ok(s == 400, 'an empty rule is refused')
# Descriptions as the watcher writes them (the engine is not running on this test PC).
os.makedirs(DATA + '/ai/vision', exist_ok=True)
now = dt.datetime.now()
def at(**k): return (now - dt.timedelta(**k)).isoformat()
caps = [
  {'at': at(hours=2), 'src': ids['Gate 2'], 'name': 'Gate 2', 'text': 'A white truck waits at the barrier; one man walks beside it.', 'img': None},
  {'at': at(hours=3), 'src': ids['Gate 2'], 'name': 'Gate 2', 'text': 'A red car passes the gate.', 'img': None},
  {'at': at(hours=1), 'src': ids['Car park'], 'name': 'Car park', 'text': 'Two people stand next to a white van in the car park.', 'img': None},
  {'at': at(minutes=20), 'src': ids['Lobby'], 'name': 'Lobby', 'text': 'The lobby is empty.', 'img': None},
]
with open(DATA + f'/ai/vision/{now:%Y-%m-%d}.jsonl', 'a') as f:
    for c in caps: f.write(json.dumps(c) + '\n')
s, x = r('POST', '/api/ai/vision/search', {'text': 'white truck at gate 2'})
ok(s == 200 and len(x['hits']) >= 1 and x['hits'][0]['name'] == 'Gate 2' and 'truck' in x['hits'][0]['text'], 'white truck at gate 2 -> the Gate 2 description', x)
s, x = r('POST', '/api/ai/vision/search', {'text': 'white van'}); ok(s == 200 and x['hits'] and x['hits'][0]['name'] == 'Car park', 'white van -> the car park', x)
s, x = r('POST', '/api/ai/vision/search', {'text': 'people in the car park today'}); ok(s == 200 and x['hits'] and all(h['name'] == 'Car park' for h in x['hits']), 'people in the car park -> only that camera', x)
s, x = r('POST', '/api/ai/vision/search', {'text': 'elephant'}); ok(s == 200 and x['hits'] == [], 'nothing matches -> no results')
s, x = r('POST', '/api/ai/vision/search', {'text': 'شاحنة بيضاء'}); ok(s == 200 and x['hits'] and 'truck' in x['hits'][0]['text'], 'Arabic: white truck', x)
r('PUT', '/api/ai', {'visionOn': False})
srv.shutdown(); print('fails', fails)
