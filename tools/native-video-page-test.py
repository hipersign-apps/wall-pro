#!/usr/bin/env python3
# 30 Dec 2026: the page's side of the Android app's own video player, with a stand-in for the app (the real one runs in
# tools/android-signage-e2e.py): files go to the app, videos follow on, a file the app cannot play is played by the page,
# off by default. Usage: native-video-page-test.py [--base http://127.0.0.1:8096] [--chrome path]
import argparse, http.cookiejar, json, os, subprocess, sys, tempfile, time, urllib.request, urllib.error
from playwright.sync_api import sync_playwright
ap = argparse.ArgumentParser(); ap.add_argument('--base', default='http://127.0.0.1:8096'); ap.add_argument('--chrome'); A = ap.parse_args(); B = A.base
op = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar())); fails = 0
def r(m, p, b=None, raw=None, ct='application/json'):
    try: t = op.open(urllib.request.Request(B + p, data=raw if raw is not None else (None if b is None else json.dumps(b).encode()), method=m, headers={'Content-Type': ct})).read(); return json.loads(t) if t else None
    except urllib.error.HTTPError as e: return {'error': e.code, 'body': e.read()[:200]}
def ok(c, what, extra=None):
    global fails; print(('ok   ' if c else 'FAIL ') + what + ('' if c else f'  {extra}'), flush=True); fails += 0 if c else 1
r('POST', '/api/login', {'username': 'admin', 'password': 'admin'}); tmp = tempfile.mkdtemp()
def up(name, color):
    f = os.path.join(tmp, name); subprocess.run(['ffmpeg', '-v', 'error', '-y', '-f', 'lavfi', '-i', f'color={color}:s=320x180:r=25:d=3', '-c:v', 'libvpx', f], check=True)
    return r('POST', '/api/media', raw=(f'--Xy\r\nContent-Disposition: form-data; name="file"; filename="{name}"\r\n\r\n').encode() + open(f, 'rb').read() + b'\r\n--Xy--\r\n', ct='multipart/form-data; boundary=Xy')['id']
a, b, c = up('one.webm', 'red'), up('two.webm', 'green'), up('bad.webm', 'blue')
pl = r('PUT', '/api/ds/playlists', {'name': 'V', 'items': [{'kind': 'media', 'src': a}, {'kind': 'media', 'src': b}, {'kind': 'media', 'src': c}, {'kind': 'text', 'title': 'Hello', 'secs': 3}]})
pr = r('POST', '/signage/api/pair', {}); p = r('POST', '/api/ds/players/pair', {'code': pr['code'], 'name': 'Box'}); k = r('GET', '/signage/api/pair/' + pr['id'])['key']
r('PUT', '/api/ds/players/' + p['id'], {'default': 'playlist:' + pl['id']})
APP = """(bad) => { const S = window.APP = { files: [], calls: [], fetchS: {}, cur: null, q: null, ahead: false, t: 0 }; const say = o => setTimeout(() => window.hsNv && hsNv(o), 0);
  const run = () => { clearTimeout(S.t); S.t = setTimeout(() => { const was = S.cur; if (S.q) { S.cur = S.q; S.q = null; S.ahead = true; run(); } say({ ev: 'ended', key: was.key, shown: 75, dropped: 0 }); }, 1500); };
  window.HipersignPlayer = { nvVersion: () => 1, nvFiles: () => JSON.stringify(S.files), info: () => JSON.stringify({ app: '1', nv: 1, video: 'H.265 4K 60', output: '3840×2160 60 Hz' }),
    nvFetch(key, url, size) { S.calls.push('fetch ' + key); S.fetchS = { key, state: 'run', pct: 50 }; fetch(url).then(r => r.blob()).then(b => { S.fetchS = { key, state: b.size == size ? 'done' : 'error', why: 'size', pct: 100 }; S.files.push(key); }); return true; },
    nvFetchState: () => JSON.stringify(S.fetchS), nvCancel() { }, nvDrop(key) { S.calls.push('drop ' + key); S.files = S.files.filter(x => x !== key); },
    nvPlay(j) { const o = JSON.parse(j); S.calls.push((S.ahead && S.cur.key === o.key ? 'follow ' : 'play ') + o.key); if (o.key.startsWith(bad)) return say({ ev: 'error', key: o.key, why: 'DECODER' }); if (S.ahead && S.cur.key === o.key) { S.ahead = false; return say({ ev: 'first', key: o.key }); } S.cur = o; S.ahead = false; run(); setTimeout(() => say({ ev: 'first', key: o.key }), 100); },
    nvQueue(j) { S.q = j ? JSON.parse(j) : null; }, nvStop() { S.calls.push('stop'); clearTimeout(S.t); S.cur = null; S.q = null; } }; }"""
with sync_playwright() as pw:
    br = pw.chromium.launch(executable_path=A.chrome, args=['--autoplay-policy=no-user-gesture-required']); cx = br.new_context(viewport={'width': 960, 'height': 540})
    cx.add_init_script(f'({APP})({json.dumps(c)}); localStorage.setItem("x","1")'); pg = cx.new_page(); errs = []; pg.on('pageerror', lambda e: errs.append(str(e)))
    pg.goto(B + '/signage'); pg.evaluate("k => LS.set('key', k)", k); pg.goto(B + '/signage?platform=Android-Test'); pg.wait_for_timeout(7000)
    ok(not [x for x in pg.evaluate('APP.calls') if x.startswith(('fetch', 'play'))] and pg.evaluate("document.querySelectorAll('video').length") > 0, 'off by default: the page plays, the app is not asked', pg.evaluate('APP.calls'))
    q = [x for x in r('GET', '/api/ds')['players'] if x['id'] == p['id']][0]; ok(q['dev'].get('video') == 'H.265 4K 60', 'the console learns what the box can play', q.get('dev'))
    x = r('PUT', '/api/ds/players/' + p['id'], {'player': 'vlc'}); ok(x.get('error') == 400, 'another player is refused', x)
    r('PUT', '/api/ds/players/' + p['id'], {'player': 'native'}); seen = {}; t = time.time()
    while time.time() - t < 45:
        z = pg.evaluate("() => ({ now: showing.main, hole: document.documentElement.classList.contains('nv') && getComputedStyle(document.getElementById('stage')).backgroundColor, vid: [...document.querySelectorAll('.layer.on video')].map(v => v.src.slice(0, 5)), calls: APP.calls })")
        if len([1 for f in z['calls'] if f.startswith('fetch')]) >= 3: seen.setdefault(z['now'], set()).add((z['hole'], bool(z['vid'])))
        time.sleep(.2)
    cl = z['calls']
    ok(len({f for f in cl if f.startswith('fetch')}) == 3 == len([f for f in cl if f.startswith('fetch')]), 'the three videos go to the app, once each', cl)
    ok(('rgba(0, 0, 0, 0)', False) in seen.get('one.webm', ()) and ('rgba(0, 0, 0, 0)', False) in seen.get('two.webm', ()), 'they are drawn by the app, through the page', seen)
    ok(any(f.startswith('follow ' + b) for f in cl), 'the second follows the first without a gap', cl)
    ok(len([f for f in cl if f.startswith(('play ' + c, 'follow ' + c))]) == 1 and any(v for _, v in seen.get('bad.webm', ())), 'a file the app cannot play is tried once, then played by the page', (cl, seen))
    ok((False, False) in seen.get('Hello', ()) and 'stop' in cl, 'a text slide afterwards covers it, the app stops', seen)
    r('PUT', '/api/ds/players/' + p['id'], {'player': ''}); n = len(cl); pg.wait_for_timeout(14000); cl = pg.evaluate('APP.calls')
    ok(not [f for f in cl[n + 4:] if f.startswith(('play', 'follow', 'fetch'))] and pg.evaluate('nvSet.size') == 3, 'switched off: the page plays again, nothing is downloaded again', cl[n:])
    ok(not errs, 'no errors on the page', errs); br.close()
print('ALL PASSED' if not fails else f'{fails} FAILED'); sys.exit(1 if fails else 0)
