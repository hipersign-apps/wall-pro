# 18 Dec 2026 (Sign Pro R4, Private AI): pictures made by an image model on site, against a fake model on 127.0.0.1:8192
# that speaks both interfaces (OpenAI-style /v1/images/generations and AUTOMATIC1111 /sdapi/v1/txt2img). The picture
# lands in the media library; the key is sent and never shown; failures say so. Needs a fresh server on --base.
import argparse, base64, http.cookiejar, http.server, io, json, sys, threading, urllib.request
from PIL import Image
ap = argparse.ArgumentParser(); ap.add_argument('--base', default='http://127.0.0.1:8096'); A = ap.parse_args(); B = A.base
fails = 0
def ok(c, what, extra=None):
    global fails
    print(("ok   " if c else "FAIL ") + what + ("" if c else f"  {extra}")); fails += 0 if c else 1
def png(w, h):
    b = io.BytesIO(); Image.new('RGB', (w, h), (200, 120, 40)).save(b, 'PNG'); return base64.b64encode(b.getvalue()).decode()
SEEN = []; MODE = {'v': 'ok'}
class H(http.server.BaseHTTPRequestHandler):
    def log_message(self, *a): pass
    def do_POST(self):
        body = json.loads(self.rfile.read(int(self.headers['Content-Length']))); SEEN.append((self.path, body, self.headers.get('Authorization')))
        if MODE['v'] == 'busy': self.send_response(503); self.end_headers(); self.wfile.write(b'{"error":"GPU busy"}'); return
        if self.path == '/v1/images/generations':
            w, h = map(int, body['size'].split('x')); data = {'data': [{'b64_json': png(w // 16, h // 16) if MODE['v'] == 'ok' else base64.b64encode(b'not a picture').decode()}]}
        elif self.path == '/sdapi/v1/txt2img': data = {'images': [png(body['width'] // 16, body['height'] // 16)]}
        else: self.send_response(404); self.end_headers(); return
        d = json.dumps(data).encode(); self.send_response(200); self.send_header('Content-Type', 'application/json'); self.send_header('Content-Length', str(len(d))); self.end_headers(); self.wfile.write(d)
srv = http.server.ThreadingHTTPServer(('127.0.0.1', 8192), H); threading.Thread(target=srv.serve_forever, daemon=True).start()
op = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
def r(m, p, b=None):
    try:
        x = op.open(urllib.request.Request(B + p, data=None if b is None else json.dumps(b).encode(), method=m, headers={'Content-Type': 'application/json'})); t = x.read(); return x.status, (json.loads(t) if t else None)
    except urllib.error.HTTPError as e:
        t = e.read()
        try: return e.code, json.loads(t)
        except Exception: return e.code, t[:200]
r('POST', '/api/login', {'username': 'admin', 'password': 'admin'})
s, st = r('GET', '/api/ds/ai/image'); ok(s == 200 and st['allowed'] and not st['ready'], 'no image model yet', st)
s, x = r('POST', '/api/ds/ai/image', {'prompt': 'biryani'}); ok(s == 400 and 'set up' in x['error'], 'asking without a model says how to set one up', x)
s, x = r('PUT', '/api/ds/ai/image', {'kind': 'openai', 'url': 'ftp://x'}); ok(s == 400, 'a wrong address is refused')
s, st = r('PUT', '/api/ds/ai/image', {'kind': 'openai', 'url': 'http://127.0.0.1:8192/', 'key': 'box-key-123'}); ok(s == 200 and st['ready'] and st['hasKey'] and 'box-key-123' not in json.dumps(st), 'the model is set up; the key is kept, not shown', st)
s, x = r('POST', '/api/ds/ai/image', {'prompt': 'A plate of Kerala biryani on a banana leaf', 'style': 'food', 'shape': 'landscape'})
p, body, auth = SEEN[-1]
ok(s == 200 and x['id'] and x['w'] == 84 and x['h'] == 48, 'a landscape picture is made and saved', x)
ok(p == '/v1/images/generations' and body['size'] == '1344x768' and 'banana leaf' in body['prompt'] and 'food photography' in body['prompt'] and 'no text' in body['prompt'] and auth == 'Bearer box-key-123', 'the model is asked with the style, the size, "no text" and the key', body)
s, srcs = r('GET', '/api/state'); m = [y for y in srcs['sources'] if y['id'] == x['id']]
ok(m and m[0]['type'] == 'image' and m[0].get('folder') == 'AI pictures' and m[0]['name'].startswith('AI · A plate of Kerala'), 'it is in the media library, folder "AI pictures"', m)
f = op.open(B + f"/api/media/{x['id']}/file").read(); ok(f[:4] == b'\x89PNG', 'the file is the picture')
s, st = r('PUT', '/api/ds/ai/image', {'kind': 'a1111', 'url': 'http://127.0.0.1:8192'})
s, x = r('POST', '/api/ds/ai/image', {'prompt': 'Diwali lamps', 'style': 'festive', 'shape': 'portrait'}); p, body, auth = SEEN[-1]
ok(s == 200 and p == '/sdapi/v1/txt2img' and body['width'] == 768 and body['height'] == 1344 and 'text' in body['negative_prompt'] and x['h'] == 84, 'AUTOMATIC1111: a portrait picture', (x, body))
MODE['v'] = 'busy'; s, x = r('POST', '/api/ds/ai/image', {'prompt': 'anything at all'}); ok(s == 502 and '503' in x['error'], 'a busy model: the answer says so', x)
r('PUT', '/api/ds/ai/image', {'kind': 'openai', 'url': 'http://127.0.0.1:8192'}); MODE['v'] = 'junk'
s, x = r('POST', '/api/ds/ai/image', {'prompt': 'anything at all'}); ok(s == 502 and 'not a picture' in x['error'], 'not a picture: refused', x)
s, x = r('POST', '/api/ds/ai/image', {'prompt': 'x'}); ok(s == 400, 'too short a request is refused')
# the console dialog opens without errors
from playwright.sync_api import sync_playwright
with sync_playwright() as pw:
    br = pw.chromium.launch(executable_path='/usr/bin/google-chrome'); pg = br.new_page(viewport={'width': 1280, 'height': 900}); errs = []; pg.on('pageerror', lambda e: errs.append(str(e)))
    pg.goto(B + '/'); pg.evaluate("() => fetch('/api/login',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({username:'admin',password:'admin'})})")
    pg.goto(B + '/#signage:media'); pg.reload(); pg.wait_for_timeout(2500)
    MODE['v'] = 'ok'
    pg.click('#mAi'); pg.wait_for_timeout(800); pg.fill('#aiP', 'Fresh orange juice in a glass'); pg.click('#aiGo'); pg.wait_for_timeout(2500)
    ok('Saved in the media library' in pg.inner_text('#aiOut'), 'the console dialog makes a picture', pg.inner_text('.modal'))
    pg.screenshot(path='/tmp/ai-image.png')
    ok(not errs, 'no script errors', errs); br.close()
print('PASS' if fails == 0 else f'{fails} FAILED'); srv.shutdown(); sys.exit(1 if fails else 0)
