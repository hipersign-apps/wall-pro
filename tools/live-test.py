# 18 Dec 2026 (Sign Pro R3): live input. A fresh server (admin/admin) on --base. Checks the items (capture stick, HLS,
# IP camera through the controller, YouTube Live), the camera restream's refusals, and in Chrome: a capture device
# (Chrome's fake camera stands in for an HDMI stick) and an HLS stream made here with ffmpeg actually play, "No signal"
# shows when a stream is not there, and the screen reports its capture device.
import json, sys, os, subprocess, tempfile, threading, http.server, functools, urllib.request, urllib.parse, http.cookiejar, argparse, shutil, time
ap = argparse.ArgumentParser(); ap.add_argument('--base', default='http://127.0.0.1:8096'); A = ap.parse_args(); B = A.base
fails = 0
def ok(c, w, x=None):
    global fails
    print(('ok   ' if c else 'FAIL ') + w + ('' if c else '  ' + str(x)[:400])); fails += 0 if c else 1
op = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
def r(m, p, b=None, jar=True):
    o = op if jar else urllib.request.build_opener()
    try:
        x = o.open(urllib.request.Request(B + p, data=None if b is None else json.dumps(b).encode(), method=m, headers={'Content-Type': 'application/json'})); t = x.read(); return x.status, (json.loads(t) if t else None)
    except urllib.error.HTTPError as e:
        t = e.read()
        try: return e.code, json.loads(t)
        except Exception: return e.code, t[:200]
r('POST', '/api/login', {'username': 'admin', 'password': 'admin'})
# An HLS stream made here (2 s segments of a test picture), served on 8195.
hd = tempfile.mkdtemp()
ff = subprocess.Popen(['ffmpeg', '-hide_banner', '-loglevel', 'error', '-re', '-f', 'lavfi', '-i', 'testsrc=size=640x360:rate=25', '-c:v', 'libx264', '-preset', 'ultrafast', '-g', '50', '-f', 'hls', '-hls_time', '2', '-hls_list_size', '5', '-hls_flags', 'delete_segments', os.path.join(hd, 'index.m3u8')])
class Q(http.server.SimpleHTTPRequestHandler):
    def log_message(self, *a): pass
    def end_headers(self): self.send_header('Access-Control-Allow-Origin', '*'); super().end_headers()
import atexit; atexit.register(lambda: ff.kill())
srv = http.server.ThreadingHTTPServer(('127.0.0.1', 8195), functools.partial(Q, directory=hd)); threading.Thread(target=srv.serve_forever, daemon=True).start()
HLS = 'http://127.0.0.1:8195/index.m3u8'
bad = [({'text': 'hls', 'url': 'ftp://x'}, 'https://'), ({'text': 'rtsp', 'url': 'http://cam'}, 'rtsp://'), ({'text': 'youtube', 'url': 'https://vimeo.com/1'}, 'YouTube')]
for it, word in bad:
    s, x = r('PUT', '/api/ds/playlists', {'name': 'Bad live', 'items': [dict(it, kind='live')]}); ok(s == 400 and word in x['error'], f"wrong {it['text']} address refused ({x.get('error') if isinstance(x, dict) else x})")
items = [{'kind': 'live', 'text': 'capture', 'url': '', 'title': 'Set-top box', 'secs': 0, 'mute': True, 'fit': 'contain'},
         {'kind': 'live', 'text': 'hls', 'url': HLS, 'secs': 0}, {'kind': 'live', 'text': 'rtsp', 'url': 'rtsp://127.0.0.1:1/none', 'secs': 30},
         {'kind': 'live', 'text': 'youtube', 'url': 'https://www.youtube.com/live/dQw4w9WgXcQ', 'secs': 0}, {'kind': 'live', 'text': 'weird'}]
s, pl = r('PUT', '/api/ds/playlists', {'name': 'Live', 'items': items}); its = pl['items'] if s == 200 else []
ok(s == 200 and [i['text'] for i in its] == ['capture', 'hls', 'rtsp', 'youtube', 'capture'] and its[0]['secs'] == 0 and its[2]['secs'] == 30, 'live items saved; 0 s = until the next change', pl)
ok([i['title'] for i in its] == ['Set-top box', 'Live stream', 'Camera', 'YouTube Live', 'Live input'], 'default names', [i.get('title') for i in its])
s, lay = r('GET', '/api/ds'); ok(any(t['id'] == 'tv-lbar' for t in lay.get('templates', [])), 'the "TV + L-bar" layout is offered')
# The camera restream: paired screens only, live RTSP items only, a clear reason when the camera does not answer.
s, pr = r('POST', '/signage/api/pair', {}, jar=False); s, p = r('POST', '/api/ds/players/pair', {'code': pr['code'], 'name': 'Live'}); s, pp = r('GET', f"/signage/api/pair/{pr['id']}", jar=False); K = pp['key']
rid = its[2]['id']
s, x = r('GET', f'/signage/live/{rid}/index.m3u8', jar=False); ok(s == 401, 'the camera stream needs a paired screen')
s, x = r('GET', f"/signage/live/{its[1]['id']}/index.m3u8?k={K}", jar=False); ok(s == 404, 'only IP camera items are restreamed (not an open proxy)')
s, x = r('GET', f'/signage/live/{rid}/secrets.txt?k={K}', jar=False); ok(s == 503 and 'bad file' in str(x), 'only the stream\'s own files')
t0 = time.time(); s, x = r('GET', f'/signage/live/{rid}/index.m3u8?k={K}', jar=False)
ok(s == 503 and 'camera' in x['error'].lower() and time.time() - t0 < 15, f"a camera that does not answer gives a reason ({x.get('error') if isinstance(x, dict) else x})")
s, x = r('GET', '/api/ds/live/ffmpeg'); ok(s == 200 and x['ffmpeg'], 'the console knows ffmpeg is here')
from playwright.sync_api import sync_playwright
with sync_playwright() as pw:
    br = pw.chromium.launch(executable_path='/usr/bin/google-chrome', args=['--no-sandbox', '--use-fake-device-for-media-stream', '--use-fake-ui-for-media-stream', '--autoplay-policy=no-user-gesture-required'])
    ctx = br.new_context(viewport={'width': 1280, 'height': 720}); ctx.grant_permissions(['camera', 'microphone'], origin=B)
    pg = ctx.new_page(); errs = []; pg.on('pageerror', lambda e: errs.append(str(e)))
    pg.goto(B + '/'); pg.evaluate("fetch('/api/login',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({username:'admin',password:'admin'})})"); pg.wait_for_timeout(600)
    def one(it, name, wait=6000):
        s, x = r('PUT', '/api/ds/playlists', {'name': name, 'items': [it]})
        pg.goto(B + '/signage?preview=' + urllib.parse.quote('playlist:' + x['id'])); pg.wait_for_timeout(wait)
        return pg.evaluate("(() => { const v = document.querySelector('.layer video'); const n = document.querySelector('.nosig'); return { t: v ? v.currentTime : -1, w: v ? v.videoWidth : 0, src: v ? !!(v.srcObject || v.src) : false, nosig: n ? getComputedStyle(n).display !== 'none' : null, ifr: (document.querySelector('.layer iframe') || {}).src || '' }; })()")
    a = one(items[0], 'Cap'); pg.screenshot(path='/tmp/live-capture.png'); ok(a['t'] > 0.5 and a['w'] > 0 and a['nosig'] is False, 'a capture device plays full screen', a)
    ok(pg.evaluate("liveDev") != '', 'the player knows which capture device it uses: ' + str(pg.evaluate("liveDev")))
    b = one(items[1], 'Hls', 9000); pg.screenshot(path='/tmp/live-hls.png'); ok(b['t'] > 0.5 and b['w'] == 640 and b['nosig'] is False, 'an HLS stream plays (hls.js)', b)
    c = one({'kind': 'live', 'text': 'hls', 'url': 'http://127.0.0.1:8195/missing.m3u8', 'title': 'Gone'}, 'Gone', 7000); ok(c['nosig'] is True, '"No signal" when a stream is not there', c)
    d = one(items[3], 'Yt', 2000); ok('youtube-nocookie.com/embed/dQw4w9WgXcQ' in d['ifr'], 'YouTube Live plays in its player', d)
    ok(not errs, 'no script errors', errs)
    br.close()
ff.terminate(); srv.shutdown(); shutil.rmtree(hd, ignore_errors=True)
print('FAILS', fails); sys.exit(1 if fails else 0)
