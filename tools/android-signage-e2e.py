#!/usr/bin/env python3
"""
30 Dec 2026: end-to-end test of the Sign Pro player app's own video player, run by CI in an Android 11 emulator (the
Android and page engine of the Rockchip boxes): the app pairs, stores two videos itself over a line that breaks, plays
them behind the page without a gap, keeps text over the picture, the console's picture shows the video, a broken file
is played by the page or passed over, and the standard way still works from the same files.
Usage: android-signage-e2e.py <signage.apk>   (adb on PATH, emulator running, server built; writes e2e-sign-*.png)
"""
import base64, http.cookiejar, io, json, os, re, subprocess, sys, tempfile, threading, time, urllib.request, urllib.error
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from PIL import Image
APK = sys.argv[1]; DATA = tempfile.mkdtemp(); PORT = 8080; LINE = 8090; BASE = f'http://127.0.0.1:{PORT}'; PKG = 'com.hipersign.signage'
fails = 0
def ok(c, what, extra=None):
    global fails; print(('ok   ' if c else 'FAIL ') + what + ('' if c else f'  {str(extra)[:900]}'), flush=True); fails += 0 if c else 1
def adb(*a): return subprocess.run(['adb', *a], capture_output=True, text=True).stdout
op = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
def r(m, p, b=None, raw=None, ct='application/json', plain=False):
    try: t = op.open(urllib.request.Request(BASE + p, data=raw if raw is not None else (None if b is None else json.dumps(b).encode()), method=m, headers={'Content-Type': ct}), timeout=30).read(); return t if plain else json.loads(t) if t else None
    except urllib.error.HTTPError as e: return {'error': e.code, 'body': e.read()[:200]}
codes = []; cuts = {'n': 0, 'ranges': []}
class Line(BaseHTTPRequestHandler):
    protocol_version = 'HTTP/1.1'
    def log_message(self, *a): pass
    def go(self):
        body = self.rfile.read(int(self.headers.get('Content-Length') or 0)) or None
        q = urllib.request.Request(BASE + self.path, data=body, method=self.command, headers={k: v for k, v in self.headers.items() if k.lower() not in ('host', 'connection', 'content-length', 'accept-encoding')})
        try: x = urllib.request.urlopen(q, timeout=60); st = x.status
        except urllib.error.HTTPError as e: x, st = e, e.code
        except Exception: self.send_error(502); return
        d = x.read(); stop = None
        if self.path.startswith('/signage/api/pair') and self.command == 'POST': codes.append(json.loads(d)['code'])
        if self.path.startswith('/signage/media/') and len(d) > 3000000:
            cuts['ranges'].append(self.headers.get('Range')); cuts['n'] += 1
            if cuts['n'] <= 2: stop = len(d) // 2      # the line breaks twice in the middle of a large file
        self.send_response(st)
        for k, v in x.headers.items():
            if k.lower() not in ('transfer-encoding', 'connection', 'content-length'): self.send_header(k, v)
        self.send_header('Content-Length', str(len(d))); self.end_headers()
        try:
            if stop: self.wfile.write(d[:stop]); self.close_connection = True; self.connection.close()
            else: self.wfile.write(d)
        except Exception: pass
    do_GET = do_POST = do_PUT = do_HEAD = go
def shot(name=None):
    b = subprocess.run(['adb', 'exec-out', 'screencap', '-p'], capture_output=True).stdout
    if name: open(f'e2e-sign-{name}.png', 'wb').write(b)
    try: return Image.open(io.BytesIO(b)).convert('RGB')
    except Exception: return Image.new('RGB', (100, 100))
def hue(im, x=.5, y=.35):
    p = im.getpixel((int(im.width * x), int(im.height * y)))
    return 'red' if p[0] > 120 and p[1] < 90 and p[2] < 90 else 'green' if p[1] > 90 and p[0] < 90 and p[2] < 90 else 'white' if min(p) > 200 else 'black' if max(p) < 25 else str(p)
srv = subprocess.Popen([os.environ.get('DOTNET', 'dotnet'), 'bin/Release/net8.0/WallPro.Server.dll', '--Urls', f'http://0.0.0.0:{PORT}'], cwd=os.path.abspath('server'), env=dict(os.environ, WALLPRO_DATA=DATA, ConsolePath=os.path.abspath('console')), stdout=open('e2e-sign-server.log', 'w'), stderr=subprocess.STDOUT)
try:
    for _ in range(60):
        try:
            if 'error' not in (r('POST', '/api/login', {'username': 'admin', 'password': 'admin'}) or {}): break
        except Exception: time.sleep(1)
    line = ThreadingHTTPServer(('0.0.0.0', LINE), Line); line.daemon_threads = True; threading.Thread(target=line.serve_forever, daemon=True).start()
    def up(name, color, big=False):
        f = os.path.join(DATA, name)
        subprocess.run(['ffmpeg', '-v', 'error', '-y', '-f', 'lavfi', '-i', f'color={color}:s=1280x720:r=25:d=4', '-c:v', 'libx264', '-preset', 'ultrafast', '-pix_fmt', 'yuv420p', '-movflags', '+faststart', f], check=True)
        d = open(f, 'rb').read()
        if big: n = 8 * 1048576; d += (n + 8).to_bytes(4, 'big') + b'free' + os.urandom(n)
        return r('POST', '/api/media', raw=(f'--Xy\r\nContent-Disposition: form-data; name="file"; filename="{name}"\r\n\r\n').encode() + d + b'\r\n--Xy--\r\n', ct='multipart/form-data; boundary=Xy')['id']
    red, green = up('red.mp4', 'red', True), up('green.mp4', 'green')
    bad = r('POST', '/api/media', raw=b'--Xy\r\nContent-Disposition: form-data; name="file"; filename="bad.mp4"\r\n\r\n' + os.urandom(200000) + b'\r\n--Xy--\r\n', ct='multipart/form-data; boundary=Xy')
    vid = lambda i: {'kind': 'media', 'src': i}
    pl = r('PUT', '/api/ds/playlists', {'name': 'Videos', 'items': [vid(red), vid(green)]})
    lay = r('PUT', '/api/ds/layouts', {'name': 'With text', 'bg': '#000000', 'width': 1920, 'height': 1080, 'zones': [{'id': 'v', 'name': 'V', 'x': 0, 'y': 0, 'w': 100, 'h': 100, 'kind': 'playlist', 'playlist': pl['id']}, {'id': 't', 'name': 'T', 'x': 0, 'y': 80, 'w': 100, 'h': 20, 'kind': 'text', 'text': '.', 'bg': '#ffffff', 'fg': '#ffffff'}]})
    print(adb('install', '-r', APK).strip()); adb('shell', 'settings put global policy_control immersive.full=*'); adb('shell', 'settings put system user_rotation 1'); adb('shell', 'settings put system accelerometer_rotation 0')
    adb('shell', f'pm grant {PKG} android.permission.READ_EXTERNAL_STORAGE'); adb('logcat', '-c'); adb('shell', f'am start -n {PKG}/.MainActivity --es server 10.0.2.2:{LINE}')
    for _ in range(90):
        if codes: break
        time.sleep(1)
    ok(codes, 'the app starts and asks to be paired'); shot('1-code')
    p = r('POST', '/api/ds/players/pair', {'code': codes[-1], 'name': 'Android box'}); P = '/api/ds/players/' + p['id']
    r('PUT', P, {'default': 'layout:' + lay['id'], 'player': 'native'} if 'id' in (lay or {}) else {'default': 'playlist:' + pl['id'], 'player': 'native'})
    me = lambda: [x for x in r('GET', '/api/ds')['players'] if x['id'] == p['id']][0]
    log = lambda: (r('POST', P + '/cmd', {'cmd': 'log'}), time.sleep(8), '\n'.join((r('GET', P + '/log') or {}).get('lines') or []))[2]
    t = time.time(); m = {}
    while time.time() - t < 150:
        m = me()
        if (m.get('needed') or 0) >= 2 and m.get('cached') == m.get('needed'): break
        time.sleep(3)
    ok(m.get('needed') == 2 == m.get('cached'), 'both videos are stored', {k: m.get(k) for k in ('needed', 'cached', 'dl', 'error', 'dev')})
    ok(cuts['n'] >= 2 and any((x or '').startswith('bytes=') and x != 'bytes=0-' for x in cuts['ranges']), 'the large one went on where the line broke', cuts)
    dv = m.get('dev') or {}; print('     box:', dv.get('os'), '| web view', dv.get('browser'), '| video', dv.get('video'), '| output', dv.get('output'))
    ok(dv.get('nv') == 1 and dv.get('output'), 'the console knows the app has the player', dv)
    time.sleep(12); seen = []; under = []
    for n in range(26): im = shot('2-native' if n == 6 else None); seen.append(hue(im)); under.append(hue(im, .5, .9))
    ok({'red', 'green'} <= set(seen) and 'black' not in seen, 'both videos show, one after the other, never black between them', seen)
    ok(set(under) == {'white'}, 'the text of the layout stays over the video', under)
    f = adb('shell', 'dumpsys SurfaceFlinger --list'); ok('SurfaceView' in f and PKG in f, 'the picture is on a layer of its own (the app’s player, not the page)', f[-600:])
    r('POST', P + '/cmd', {'cmd': 'shot'}); time.sleep(12); b = r('GET', P + '/shot', plain=True)
    try: im = Image.open(io.BytesIO(b)).convert('RGB'); im.save('e2e-sign-3-console.png'); ok(hue(im) in ('red', 'green') and hue(im, .5, .9) == 'white', 'the console’s picture shows the video and the text', (hue(im), hue(im, .5, .9)))
    except Exception as e: ok(False, 'the console’s picture shows the video and the text', (e, b if isinstance(b, dict) else len(b)))
    lg = log(); ok('could not play' not in lg, 'nothing in the log about files that did not play', lg[-900:])
    # A broken file: tried by the app, then by the page, and the rest goes on.
    if 'id' in bad:
        z = r('PUT', '/api/ds/playlists', {'id': pl['id'], 'name': 'Videos', 'items': [vid(red), vid(bad['id']), vid(green)]}); ok(z.get('id') == pl['id'] and len(z['items']) == 3, 'a broken file is put between them', z); time.sleep(60)
        seen = [hue(shot()) for _ in range(30)]; lg = log(); m = me(); print('     log:', lg.replace(chr(10), ' | ')[-1800:]); print('    ', {k: m.get(k) for k in ('needed', 'cached', 'dl', 'error', 'slow', 'online')}, cuts['ranges'], seen); print('     player:', [l[-230:] for l in adb('logcat', '-d').split(chr(10)) if 'ExoPlayer' in l or 'chromium' in l][-12:]); ok({'red', 'green'} <= set(seen), 'a broken file does not stop the others', (seen, lg[-500:]))
        ok('bad.mp4' in lg and "video player could not play it" in lg, 'the log says which file the app could not play', lg[-900:]); ok(lg and 'red.mp4: the app' not in lg and 'green.mp4: the app' not in lg, 'the good files are not blamed', lg[-900:])
        r('PUT', '/api/ds/playlists', {'id': pl['id'], 'name': 'Videos', 'items': [vid(red), vid(green)]}); time.sleep(10)
    n = len(cuts['ranges']); r('PUT', P, {'player': ''}); time.sleep(25); seen = [hue(shot('4-page' if i == 3 else None)) for i in range(20)]
    ok({'red', 'green'} <= set(seen), 'switched off: the page plays the same files', seen); ok(len(cuts['ranges']) == n, 'without downloading them again', cuts['ranges'][n:])
    # The app restarted: it comes back to the show by itself, the network gone.
    r('PUT', P, {'player': 'native'}); time.sleep(12); adb('shell', f'am force-stop {PKG}'); line.shutdown(); line.server_close(); time.sleep(1); adb('shell', f'am start -n {PKG}/.MainActivity'); time.sleep(40)
    seen = [hue(shot('5-offline' if i == 3 else None)) for i in range(20)]; ok({'red', 'green'} <= set(seen), 'started again with no network: the videos play from the box', seen)
    cr = adb('logcat', '-d', '-b', 'crash'); ok(PKG not in cr, 'the app never crashed', cr[-1500:])
finally:
    open('e2e-sign-logcat.txt', 'w').write(adb('logcat', '-d')[-400000:]); srv.kill()
print('ALL PASSED' if not fails else f'{fails} FAILED'); sys.exit(1 if fails else 0)
