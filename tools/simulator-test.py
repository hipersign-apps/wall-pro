# 24 Dec 2026 (Adipoly: a simulator inside the software, every product tried with no hardware, not disturbing current
# setups). On a fresh server (admin/admin) at http://127.0.0.1:8096 with the engine port 5251 free:
# - only administrators get the simulator; the console's account menu offers it to them;
# - the virtual wall: the page becomes the wall engine, draws the scene, answers the console's wall pictures; demo
#   sources and layouts; passwords of real sources never reach the browser; a real engine takes over at once and
#   the simulator then stays out; when the real engine goes, the virtual wall comes back;
# - Sign Pro: virtual screens pair at once, come online, show what Sign Pro sends them, switch off, turn;
# - Book Pro: a virtual door panel on the demo room with today's meetings; Book now from the panel works;
# - Meet Pro: the room code, the meeting layout on the room's screen;
# - "Remove everything the simulator made" removes only what it made.
import json, socket, sys, time, urllib.request, http.cookiejar
from playwright.sync_api import sync_playwright
B = 'http://127.0.0.1:8096'; fails = 0
def ok(c, what, extra=''):
    global fails
    print(("ok   " if c else "FAIL ") + what + ("" if c else f"  {extra}")); fails += 0 if c else 1
cj = http.cookiejar.CookieJar(); O = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(cj))
def r(m, p, b=None, jar=True):
    q = urllib.request.Request(B + p, data=json.dumps(b).encode() if b is not None else None, method=m, headers={'Content-Type': 'application/json'})
    try: x = (O if jar else urllib.request.build_opener()).open(q); t = x.read(); return x.status, (json.loads(t) if t and t[:1] in b'{[' else t)
    except urllib.error.HTTPError as e: return e.code, e.read().decode()[:300]
s, _ = r('GET', '/api/sim', jar=False); ok(s in (401, 403), 'the simulator is not open without signing in', s)
r('POST', '/api/login', {'username': 'admin', 'password': 'admin'})
r('POST', '/api/users', {'username': 'ed', 'name': 'Ed', 'role': 'Editor', 'password': 'Editor-pass-2026!'})
# A real source with a password, on the wall: its password must never reach the simulator page.
s, real = r('POST', '/api/sources', {'name': 'Real NVR', 'type': 'vnc', 'addr': '10.1.2.3:5900', 'user': 'boss', 'secret': 'Very-Secret-Pw-42'})
s, lay = r('POST', '/api/layouts', {'name': 'Real layout', 'wins': [{'id': 'w1', 'src': real['id'], 'x': 0, 'y': 0, 'w': 1920, 'h': 1080, 'z': 1}]}) if isinstance(real, dict) else (0, None)
with sync_playwright() as p:
    b = p.chromium.launch(executable_path='/usr/bin/google-chrome', args=['--no-sandbox', '--autoplay-policy=no-user-gesture-required'])
    ctx = b.new_context(viewport={'width': 1500, 'height': 950}); errs = []
    ed = b.new_context().new_page(); ed.goto(B + '/'); ed.evaluate("() => fetch('/api/login',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({username:'ed',password:'Editor-pass-2026!'})})")
    ok(ed.evaluate("() => fetch('/api/sim').then(r => r.status)") == 403, 'an editor cannot use the simulator (administrators only)')
    pg = ctx.new_page(); pg.on('pageerror', lambda e: errs.append('sim: ' + str(e)))
    pg.goto(B + '/'); pg.evaluate("() => fetch('/api/login',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({username:'admin',password:'admin'})})")
    pg.evaluate("() => localStorage.setItem('wp.look','calm')"); pg.reload(); pg.wait_for_timeout(1500)
    ok(pg.locator('#simMi').get_attribute('href') == '/simulator.html' and not pg.locator('#simMi').get_attribute('hidden'), 'the account menu offers the Simulator to an administrator')
    pg.goto(B + '/simulator.html#wall'); pg.wait_for_timeout(3000)
    s, st = r('GET', '/api/state')
    ok('drawing the wall' in pg.inner_text('#wSt') and st['engine']['version'] == 'simulator-1', 'the page is the wall engine (the server sees it as its engine)', (pg.inner_text('#wSt'), st.get('engine', {}).get('version')))
    if lay: r('POST', '/api/recall', {'id': lay['id']}); pg.wait_for_timeout(1500)
    sc = pg.evaluate("() => JSON.stringify(scene)")
    ok('Real NVR' in sc and 'Very-Secret-Pw-42' not in sc and '"boss"' not in sc, 'a real source with a password: drawn, but its password and user name never reach the browser', sc[:200])
    pg.click('#wDemo'); pg.wait_for_timeout(3500)
    s, sim = r('GET', '/api/sim'); sc = pg.evaluate("() => scene")
    ok(len(sim['sources']) == 8 and len(sim['layouts']) == 2 and sc['layout'] == '🧪 Control room demo' and len(sc['windows']) == 7, 'demo cameras, a laptop and PCs, two demo layouts; the control room is on the wall', (len(sim['sources']), sc.get('layout')))
    px = pg.evaluate("() => { const c = document.querySelector('#wCv'), x = c.getContext('2d'); const d = x.getImageData(c.width * .8, c.height * .2, 40, 40).data; let s = 0; for (let i = 0; i < d.length; i += 4) s += d[i] + d[i+1] + d[i+2]; return s / (d.length / 4) }")
    ok(px > 40, 'the wall is drawn (a simulated camera where its window is)', px)
    req = urllib.request.Request(B + '/api/engine/snapshot?w=640'); [req.add_header('Cookie', f'{c.name}={c.value}') for c in cj]
    try: snap = urllib.request.urlopen(req).read()
    except Exception as e: snap = b''
    ok(snap[:2] == b'\xff\xd8' and len(snap) > 5000, 'the console’s picture of the wall comes from the virtual wall', len(snap))
    # A real engine connects: it takes over at once; the simulator says so and stays out.
    eng = socket.create_connection(('127.0.0.1', 5251)); eng.sendall(b'{"type":"hello","version":"real-engine-test"}\n'); time.sleep(2.5)
    s, st = r('GET', '/api/state')
    ok(st['engine']['version'] == 'real-engine-test', 'a real wall engine takes over from the simulator at once', st['engine'].get('version'))
    pg.wait_for_timeout(4000); ok('real wall engine' in pg.inner_text('#wSt'), 'the simulator says a real engine has the wall and does not take it back', pg.inner_text('#wSt'))
    eng.close(); time.sleep(1)
    for _ in range(30):
        pg.wait_for_timeout(1000)
        if 'drawing the wall' in pg.inner_text('#wSt'): break
    ok('drawing the wall' in pg.inner_text('#wSt'), 'when the real engine goes, the virtual wall comes back', pg.inner_text('#wSt'))
    # Sign Pro: virtual screens.
    pg.click('#tabs [data-t=sign]'); pg.locator('#sAdd [data-k=tv]').click(); pg.wait_for_timeout(600); pg.locator('#sAdd [data-k=kiosk]').click()
    for _ in range(20):
        pg.wait_for_timeout(1000); s, sim = r('GET', '/api/sim')
        if len(sim['screens']) == 2 and all(x['online'] for x in sim['screens']): break
    ok(len(sim['screens']) == 2 and all(x['online'] for x in sim['screens']), 'two virtual screens, paired at once, online', sim['screens'])
    s, ds = r('GET', '/api/ds'); simp = [x for x in ds['players'] if x.get('sim')]
    ok(len(simp) == 2 and all('Simulator' in x['groups'] for x in simp), 'they are normal screens in Sign Pro, marked simulated, in the group “Simulator”', [x['name'] for x in simp])
    s, pl = r('PUT', '/api/ds/playlists', {'name': 'Sim hello', 'items': [{'kind': 'text', 'title': 'Hello from the simulator', 'secs': 30}]})
    tv = [x for x in sim['screens'] if 'Lobby TV' in x['name']][0]
    r('PUT', '/api/ds/players/' + tv['id'], {'default': 'playlist:' + pl['id']})
    fr = None
    for _ in range(25):
        pg.wait_for_timeout(1000); fr = next((f for f in pg.frames if 'simkey=' + tv['key'] in f.url), None)
        if fr and 'Hello from the simulator' in (fr.evaluate("() => document.body.innerText") or ''): break
    ok(fr and 'Hello from the simulator' in fr.evaluate("() => document.body.innerText"), 'the virtual TV shows what Sign Pro sends it')
    d = pg.locator(f'.dev[data-id="{tv["id"]}"]'); d.locator('[data-a=power]').click(); pg.wait_for_timeout(500)
    ok(d.locator('.off').count() == 1 and 'Switched off' in d.locator('.pill').inner_text(), 'a virtual screen switches off (and back on)')
    d.locator('[data-a=power]').click(); pg.wait_for_timeout(300)
    d.locator('[data-a=turn]').click(); pg.wait_for_timeout(1500); s, sim = r('GET', '/api/sim')
    ok([x for x in sim['screens'] if x['id'] == tv['id']][0]['orientation'] == 'portrait', 'Turn makes it a portrait screen')
    # 30 Dec 2026: an upright screen is not turned once more: a kiosk stands up, and a touch lands on its button.
    s, kp = r('PUT', '/api/ds/kiosks', {'name': 'Upright', 'title': 'Welcome', 'bg': '#111827', 'fg': '#ffffff', 'accent': '#dc2626', 'idleSecs': 60, 'buttons': [{'label': 'Menu', 'icon': '🍽', 'target': 'web:' + B + '/signage?preview=none'}, {'label': 'Offers', 'icon': '🏷', 'target': 'web:' + B + '/signage?preview=none'}, {'label': 'Find us', 'icon': '🗺', 'target': 'web:' + B + '/signage?preview=none'}], 'design': {'shape': 'portrait', 'columns': 1}})
    r('PUT', '/api/ds/players/' + tv['id'], {'default': 'kiosk:' + kp['id']} if s == 200 else {})
    UP = "() => { const b = [...document.querySelectorAll('.kbtn')].map(x => x.getBoundingClientRect()), f = document.querySelector('.kframe')?.getBoundingClientRect(); return b.length < 3 ? null : { stacked: b[0].top + b[0].height / 2 < b[1].top && b[1].top + b[1].height / 2 < b[2].top && Math.abs(b[0].left + b[0].width / 2 - b[2].left - b[2].width / 2) < 3, w: Math.round(f.width), h: Math.round(f.height), W: innerWidth, H: innerHeight }; }"
    def upright(fr, secs=25):
        for _ in range(secs * 2):
            x = fr.evaluate(UP) if fr else None
            if x: fr.wait_for_timeout(900); return fr.evaluate(UP)
            pg.wait_for_timeout(500)
    fr = next((f for f in pg.frames if 'simkey=' + tv['key'] in f.url), None); x = upright(fr)
    ok(x and x['stacked'] and x['w'] == 1080 and x['h'] == 1920, 'a kiosk on a portrait screen stands upright and fills it', (kp if s != 200 else '', x))
    if x: fr.locator('.kbtn').first.click(timeout=5000); pg.wait_for_timeout(700)
    ok(x and fr.locator('.khome-btn').count() == 1, 'a touch on its first button opens that button')
    for size, extra, want in (((1080, 1920), '', 'up'), ((1920, 1080), '', 'side'), ((1920, 1080), '&upright=1', 'up')):
        c3 = b.new_context(viewport={'width': size[0], 'height': size[1]}); p3 = c3.new_page(); p3.goto(B + '/signage?simkey=' + tv['key'] + extra); x = upright(p3)
        ok(x and (x['stacked'] if want == 'up' else not x['stacked'] and x['w'] == 1920), {'up': 'upright', 'side': 'turned for a landscape panel hung on its side'}[want] + f' in a {size[0]} × {size[1]} window{" (Full size)" if extra else ""}', x); c3.close()
    # Book Pro: a virtual door panel on the demo room.
    pg.click('#tabs [data-t=book]'); pg.wait_for_timeout(800); pg.locator('[data-b=demo]').click(); pg.wait_for_timeout(5000)
    s, sim = r('GET', '/api/sim'); pn = sim['panels'][0] if sim['panels'] else None
    df = next((f for f in pg.frames if pn and 'simkey=' + pn['key'] in f.url), None)
    txt = df.evaluate("() => document.body.innerText") if df else ''
    ok(pn and len(sim['spaces']) == 1 and 'Boardroom' in txt and 'Weekly sales review' in txt, 'a virtual door panel shows the demo room and today’s meetings', txt[:200])
    sid = sim['spaces'][0]['id'] if sim['spaces'] else ''
    if df:
        try: df.locator('[data-a=book]').first.click(timeout=4000); df.wait_for_timeout(700); df.locator('[data-x=go]').click(timeout=4000); df.wait_for_timeout(2500)
        except Exception as e: print('   (book):', str(e)[:120])
    q = urllib.request.Request(B + '/api/door', headers={'X-Panel-Key': pn['key'] if pn else ''})
    try: dst = json.loads(urllib.request.urlopen(q).read())
    except Exception as e: dst = {}
    ok(dst.get('state') not in (None, 'free'), 'Book now on the virtual panel books the room', dst.get('state'))
    # Meet Pro.
    pg.click('#tabs [data-t=meet]'); pg.wait_for_timeout(1200)
    s, room = r('GET', '/api/room'); ok(room.get('code') and room['code'] in pg.inner_text('#mCards'), 'the meeting room’s share code is shown', room.get('code'))
    pg.locator('[data-m=demo]').click(); pg.wait_for_timeout(2000)
    ok(pg.evaluate("() => scene.layout") == '🧪 Meeting room demo', 'a meeting in progress on the room’s screen')
    # Remove everything: only what the simulator made.
    pg.on('dialog', lambda dg: dg.accept()); pg.click('#rmAll'); pg.wait_for_timeout(2500)
    s, sim = r('GET', '/api/sim'); s, st = r('GET', '/api/state'); s, ds = r('GET', '/api/ds')
    left = (len(sim['screens']), len(sim['sources']), len(sim['layouts']), len(sim['panels']), len(sim['spaces']))
    ok(left == (0, 0, 0, 0, 0) and any(x['id'] == real['id'] for x in st['sources']) and any(l['name'] == 'Real layout' for l in st['layouts']) and any(x['name'] == 'Sim hello' for x in ds['playlists']),
       'Remove everything: all the simulator made goes; the real source, layout and playlist stay', left)
    ok(not errs, 'no script errors', errs[:4])
    b.close()
print('ALL OK' if not fails else f'{fails} FAILED'); sys.exit(1 if fails else 0)
