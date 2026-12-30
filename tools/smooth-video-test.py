#!/usr/bin/env python3
# 30 Dec 2026: videos on a slow line and on weak boxes. A screen behind a slow connection that keeps breaking stores a
# large video in pieces (going on where it stopped), plays the small one meanwhile and never streams the large one; its
# stored copy is the original, byte for byte; the lighter copy is made only for a screen set to it, the original kept.
# Needs ffmpeg (libvpx, libx265 or libx264) and Playwright's Chromium.
import argparse, hashlib, http.cookiejar, json, os, re, subprocess, sys, tempfile, threading, time, urllib.request, urllib.error
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from playwright.sync_api import sync_playwright
ap = argparse.ArgumentParser(); ap.add_argument('--base', default='http://127.0.0.1:8096'); ap.add_argument('--chrome'); A = ap.parse_args(); B = A.base
op = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
def r(m, p, b=None, raw=None, ct='application/json'):
    try:
        x = op.open(urllib.request.Request(B + p, data=raw if raw is not None else (None if b is None else json.dumps(b).encode()), method=m, headers={'Content-Type': ct})); t = x.read()
        try: return x.status, (json.loads(t) if t else None)
        except Exception: return x.status, t
    except urllib.error.HTTPError as e:
        t = e.read()
        try: return e.code, json.loads(t)
        except Exception: return e.code, t[:200]
fails = 0
def ok(c, what, extra=None):
    global fails; print(('ok   ' if c else 'FAIL ') + what + ('' if c else f'  {extra}'), flush=True); fails += 0 if c else 1
tmp = tempfile.mkdtemp(); ff = lambda *a: subprocess.run(['ffmpeg', '-v', 'error', '-y', *a], check=True)
small, big, uhd = (os.path.join(tmp, f) for f in ('small.webm', 'big.webm', 'uhd.mp4'))
ff('-f', 'lavfi', '-i', 'testsrc=s=320x180:r=25:d=3', '-c:v', 'libvpx', '-b:v', '300k', small)
ff('-f', 'lavfi', '-i', 'testsrc=s=640x360:r=25:d=6', '-c:v', 'libvpx', '-b:v', '1M', big)
d = open(big, 'rb').read(); n = 17 * 1048576 - len(d); big_bytes = d + b'\xec' + (0x0100000000000000 | (n - 9)).to_bytes(8, 'big') + os.urandom(n - 9)   # a WebM "Void" part makes it 17 MB
ff('-f', 'lavfi', '-i', 'testsrc2=s=3840x2160:r=60:d=2', '-f', 'lavfi', '-i', 'sine=d=2', '-c:v', 'libx264', '-preset', 'ultrafast', '-pix_fmt', 'yuv420p', '-c:a', 'aac', uhd)
r('POST', '/api/login', {'username': 'admin', 'password': 'admin'})
def up(name, data):
    bnd = 'Xy7'; s, x = r('POST', '/api/media', raw=(f'--{bnd}\r\nContent-Disposition: form-data; name="file"; filename="{name}"\r\nContent-Type: application/octet-stream\r\n\r\n').encode() + data + f'\r\n--{bnd}--\r\n'.encode(), ct='multipart/form-data; boundary=' + bnd); assert s == 200, x; return x['id']
S, G, U = up('small.webm', open(small, 'rb').read()), up('big.webm', big_bytes), up('uhd.mp4', open(uhd, 'rb').read())
s, pl = r('PUT', '/api/ds/playlists', {'name': 'Loop', 'items': [{'kind': 'media', 'src': G}, {'kind': 'media', 'src': S}]})
s, pu = r('PUT', '/api/ds/playlists', {'name': 'UHD', 'items': [{'kind': 'media', 'src': U}]})
def screen(name, content):
    s, pr = r('POST', '/signage/api/pair', {}); s, p = r('POST', '/api/ds/players/pair', {'code': pr['code'], 'name': name}); s, k = r('GET', '/signage/api/pair/' + pr['id'])
    r('PUT', '/api/ds/players/' + p['id'], {'default': content}); return p['id'], k['key']
P1, K1 = screen('Slow line', 'playlist:' + pl['id']); P2, K2 = screen('Weak box', 'playlist:' + pu['id']); P3, K3 = screen('4K screen', 'playlist:' + pu['id'])

# The slow line: 3 MB/s, and it breaks in the middle of every third piece of the large file.
seen = []; cut = {'n': 0, 'slow': True}
class Line(BaseHTTPRequestHandler):
    protocol_version = 'HTTP/1.1'
    def log_message(self, *a): pass
    def go(self):
        body = self.rfile.read(int(self.headers.get('Content-Length') or 0)) or None; rng = self.headers.get('Range')
        q = urllib.request.Request(B + self.path, data=body, method=self.command, headers={k: v for k, v in self.headers.items() if k.lower() in ('content-type', 'range', 'accept')})
        try: x = urllib.request.urlopen(q); st = x.status
        except urllib.error.HTTPError as e: x, st = e, e.code
        data = x.read(); media = '/signage/media/' + G in self.path; stop = None
        if media:
            seen.append([rng, 'cut', self.headers.get('Sec-Fetch-Dest')]); cut['n'] += 1
            if cut['n'] % 3 == 0: stop = len(data) // 2
        self.send_response(st)
        for k, v in x.headers.items():
            if k.lower() not in ('transfer-encoding', 'connection', 'content-length'): self.send_header(k, v)
        self.send_header('Content-Length', str(len(data))); self.end_headers()
        try:
            for i in range(0, len(data), 65536):
                if stop is not None and i >= stop: self.close_connection = True; self.connection.close(); return
                self.wfile.write(data[i:i + 65536]); time.sleep(0.02 if media else 0)
            if media: seen[-1][1] = 'whole'
        except Exception: pass
    do_GET = do_POST = do_PUT = do_HEAD = go
line = ThreadingHTTPServer(('127.0.0.1', 0), Line); line.daemon_threads = True; threading.Thread(target=line.serve_forever, daemon=True).start(); L = f'http://127.0.0.1:{line.server_port}'

with sync_playwright() as pw:
    br = pw.chromium.launch(executable_path=A.chrome, args=['--autoplay-policy=no-user-gesture-required']); cx = br.new_context(viewport={'width': 960, 'height': 540}); pg = cx.new_page()
    errs = []; pg.on('pageerror', lambda e: errs.append(str(e)))
    pg.goto(L + '/signage'); pg.evaluate("k => { localStorage.clear(); LS.set('key', k); }", K1); pg.goto(L + '/signage?platform=Android-Test')
    t0 = time.time(); early = set(); srcs = set(); small_seen = False
    while time.time() - t0 < 120:
        x = pg.evaluate("() => ({ now: Object.values(showing)[0] || '', src: [...document.querySelectorAll('video')].map(v => v.currentSrc || v.src), big: STORED.size, parts: PARTS.size, dl })")
        if x['big'] >= 2: break
        early.add(x['now']); srcs |= set(x['src']); small_seen = small_seen or x['now'] == 'small.webm'; time.sleep(.3)
    ok(x['big'] == 2, 'the large video is stored although the line keeps breaking', x)
    ok(small_seen and 'big.webm' not in early, 'meanwhile the small video plays and the large one waits', early)
    ok(all(u.startswith('blob:') or '/' + S in u for u in srcs), 'the large video is never streamed', srcs)
    whole = [a[0] for a in seen if a[1] == 'whole']; ok(len(whole) == len(set(whole)) == 5 and any(a[1] == 'cut' for a in seen), 'each piece that arrived is fetched once only (it goes on where it stopped)', seen)
    h = pg.evaluate("async id => { const b = await readStored(storedKey(id)); const d = await b.arrayBuffer(); return [d.byteLength, new TextDecoder('latin1').decode(new Uint8Array(d).subarray(0, 64)).length, await (async () => { let h = 0; for (const x of new Uint8Array(d)) h = (Math.imul(h, 31) + x) | 0; return h; })()]; }", G)
    e = 0
    for x in big_bytes: e = (e * 31 + x) & 0xffffffff
    e = e - (1 << 32) if e >= 1 << 31 else e; ok(h[0] == len(big_bytes) and h[2] == e, 'the stored copy is the original, byte for byte', (h, len(big_bytes), e))
    def until(js, secs, arg=None):
        t = time.time()
        while time.time() - t < secs:
            if pg.evaluate(js, arg): return True
            time.sleep(.3)
        return False
    ok(until("() => { const v = [...document.querySelectorAll('video')].pop(); return Object.values(showing)[0] === 'big.webm' && v && v.src.startsWith('blob:') && v.currentTime > 0; }", 20), 'then the large video plays, from the box')
    k0 = len(seen); line.shutdown(); line.server_close()
    ok(until("() => Object.values(showing)[0] === 'small.webm'", 15) and until("() => Object.values(showing)[0] === 'big.webm'", 15), 'with the network gone both keep playing')
    ok(not errs, 'no errors on the page', errs)
    # The console's own lines on the card.
    s, z = r('POST', '/signage/api/report?k=' + K3, {'platform': 'Test', 'w': 3840, 'h': 2160, 'dl': {'name': 'uhd.mp4', 'pct': 40}, 'smooth': [{'id': U, 'name': 'uhd.mp4', 'why': 'box', 'pct': 38}]})
    c2 = br.new_context(viewport={'width': 1400, 'height': 900}); p2 = c2.new_page(); p2.goto(B); p2.evaluate("() => fetch('/api/login', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ username: 'admin', password: 'admin' }) })")
    s, v = r('GET', '/api/ds'); q = [x for x in v['players'] if x['id'] == P3][0]
    ok(q['quality'] == '' and q['dl'] == {'name': 'uhd.mp4', 'pct': 40} and q['slow'][0]['why'] == 'box', 'the console gets the download and the video that is not smooth', q)
    # The original stays the default; the lighter copy only for the screen set to it.
    size = os.path.getsize(uhd); get = lambda k: r('GET', '/signage/api/bundle?k=' + k)[1]['media'][U]
    ok(get(K2)['size'] == size and get(K3)['size'] == size, '4K files go out as they are')
    s, x = r('PUT', '/api/ds/players/' + P2, {'quality': 'hd'}); ok(s == 200 and get(K2)['size'] == size, 'a screen set to lighter copies keeps the original until the copy is ready', x)
    t = time.time()
    while time.time() - t < 180 and get(K2)['size'] == size: time.sleep(1)
    m = get(K2); ok(m['size'] != size and get(K3)['size'] == size, 'then it gets the copy; the other screen keeps the 4K original', m)
    f = os.path.join(tmp, 'light.mp4'); open(f, 'wb').write(op.open(B + m['url']).read()); i = subprocess.run(['ffmpeg', '-hide_banner', '-i', f], capture_output=True, text=True).stderr
    ok('h264' in i and '1920x1080' in i and ' 30 fps' in i and 'Audio: aac' in i, 'the copy: H.264, Full HD, 30 pictures a second, with sound', i[-600:])
    o = op.open(B + get(K3)['url']).read(); ok(hashlib.sha256(o).digest() == hashlib.sha256(open(uhd, 'rb').read()).digest(), 'the original file is untouched')
    s, x = r('PUT', '/api/ds/players/' + P2, {'quality': ''}); ok(get(K2)['size'] == size, 'back to the originals at once')
    s, x = r('PUT', '/api/ds/players/' + P2, {'quality': 'x'}); ok(s == 400, 'another quality is refused', x)
    s, st = r('GET', '/api/state'); ok([x for x in st['sources'] if x['id'] == U][0]['light']['state'] == 'ready', 'the media library says the copy is ready')
    br.close()
print('ALL PASSED' if not fails else f'{fails} FAILED'); sys.exit(1 if fails else 0)
