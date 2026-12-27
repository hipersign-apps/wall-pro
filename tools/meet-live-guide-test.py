# 27 Dec 2026: the Meet Pro live guide (/guide/meet/live.html), on a fresh server (admin/admin) at http://127.0.0.1:8096
# with the engine port free. Every lesson in English (and some in Arabic and Chinese) is done with "Show me" and must
# reach its end, checked on the server; the 3D meeting room's screens are the Simulator's virtual wall; "Tidy up" puts
# the room settings back and removes what the lessons made; the certificate comes after all lessons; no WebGL = flat.
# Usage: python3 tools/meet-live-guide-test.py [lesson ids]
import json, sys, time, urllib.request, http.cookiejar
from playwright.sync_api import sync_playwright
B = 'http://127.0.0.1:8096'; fails = []
def ok(c, m, x=None):
    print(('ok   ' if c else 'FAIL ') + m + ('' if c else f'  {x}'), flush=True); c or fails.append(m)
cj = http.cookiejar.CookieJar(); O = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(cj))
def r(m, p, b=None):
    q = urllib.request.Request(B + p, data=json.dumps(b).encode() if b is not None else None, method=m, headers={'Content-Type': 'application/json'})
    with O.open(q) as x: t = x.read(); return json.loads(t) if t[:1] in (b'{', b'[') else t
r('POST', '/api/login', {'username': 'admin', 'password': 'admin'})
ALL = ['code', 'start', 'layout', 'camera', 'welcome', 'end', 'message', 'approve', 'button', 'idle', 'screen', 'schedule', 'users', 'licence', 'eventlog', 'api']
EN = sys.argv[1:] or ALL
OTHER = {'ar': ['code', 'end', 'message', 'button', 'api'], 'zh': ['layout', 'approve', 'idle', 'schedule', 'users']} if not sys.argv[1:] else {}

def run(pg, lid, lang):
    pg.goto(B + f'/guide/meet/live.html?lesson={lid}&lang={lang}'); pg.wait_for_function('window.LIVE_READY', timeout=20000); pg.wait_for_timeout(1200)
    pg.click('#go'); t0 = time.time(); last = None; stuck = 0
    while time.time() - t0 < 150:
        v = pg.evaluate("() => [LIVE.view, LIVE.step]")
        if v[0] == 'done': break
        if v[0] == 'lesson':
            if last == v[1]: stuck += 1
            else: stuck, last = 0, v[1]
            if stuck == 6:
                for bid in ('#show', '#manual'):
                    try:
                        if pg.locator(bid).count(): pg.click(bid, timeout=3000); break
                    except Exception: pass
            if stuck > 60: break
        pg.wait_for_timeout(500)
    v = pg.evaluate("() => [LIVE.view, LIVE.step, document.querySelector('#sayBox')?.textContent || '']")
    if v[0] == 'done':
        pg.locator('#quiz button[data-i="0"]').click(); pg.wait_for_timeout(300)
    ok(v[0] == 'done', f'{lang}: lesson “{lid}” done with Show me, checked on the server', v)

with sync_playwright() as p:
    b = p.chromium.launch(executable_path='/usr/bin/google-chrome', args=['--no-sandbox', '--use-gl=swiftshader', '--enable-unsafe-swiftshader'])
    ctx = b.new_context(viewport={'width': 1500, 'height': 1000}); pg = ctx.new_page(); errs = []
    pg.on('pageerror', lambda e: errs.append(str(e)))
    pg.goto(B + '/'); pg.evaluate("() => fetch('/api/login',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({username:'admin',password:'admin'})})")
    pg.goto(B + '/guide/meet/live.html?lang=en'); pg.wait_for_function('window.LIVE_READY', timeout=20000); pg.wait_for_timeout(4000)
    ok(pg.locator('#venues .venue').count() == 3 and pg.evaluate("() => LIVE.LESSONS.length") == 16, 'three rooms, 16 lessons')
    ok(pg.locator('#scene canvas').count() == 1 and pg.locator('#scene iframe[src*="simulator.html?view=wall"]').count() == 1, 'a 3D meeting room whose screens are the Simulator\'s virtual wall')
    for _ in range(20):
        if r('GET', '/api/sim').get('virtualEngine'): break
        time.sleep(1)
    ok(r('GET', '/api/sim').get('virtualEngine') is True, 'the room\'s screens are the wall engine (the server sees the virtual engine)')
    R0 = r('GET', '/api/room'); R0 = {k: R0.get(k) for k in ('message', 'approve')}
    for lid in EN: run(pg, lid, 'en')
    for lang, ids in OTHER.items():
        for lid in ids: run(pg, lid, lang)
    if not sys.argv[1:]:
        pg.goto(B + '/guide/meet/live.html?lang=en'); pg.wait_for_function('window.LIVE_READY', timeout=20000); pg.wait_for_timeout(1000)
        ok(pg.locator('#certGo').count() == 1, 'all lessons done: the certificate is offered')
        pg.click('#certGo'); pg.fill('#cn', 'Test Operator'); pg.click('#cmk'); pg.wait_for_timeout(500)
        ok('Test Operator' in pg.locator('.paper').inner_text() and 'Meet Pro' in pg.locator('.paper').inner_text(), 'the certificate shows the name and the course')
        pg.locator('#ccl').click()
        st = r('GET', '/api/state'); R = r('GET', '/api/room')
        ok(any(l['name'].startswith(('Guide ·', '向导 ·', 'الدليل ·')) for l in st['layouts']) and any(u['username'].startswith('guide.host') for u in st['users']) and any(b['label'] in ('Guide · Lights on', 'الدليل · تشغيل الإضاءة', '向导 · 开灯') for b in R.get('buttons') or []) and any(i.get('title') in ('Guide · Welcome to the meeting room', 'الدليل · مرحباً بكم في قاعة الاجتماعات', '向导 · 欢迎来到会议室') for i in (R.get('signage') or {}).get('items') or []), 'the lessons made layouts, a user, a room button and an idle slide')
        pg.click('#tidy'); pg.wait_for_timeout(5000)
        st = r('GET', '/api/state'); R = r('GET', '/api/room')
        left = [l['name'] for l in st['layouts'] if l.get('folder') in ('Guide', '🧪 Simulator') or l['name'].startswith(('Guide ·', '向导 ·', 'الدليل ·'))] + \
               [x['name'] for x in st['sources'] if x['id'].startswith('sim-')] + [u['username'] for u in st['users'] if u['username'].startswith('guide.host')] + \
               [b['label'] for b in R.get('buttons') or [] if 'Guide' in b['label'] or '向导' in b['label'] or 'الدليل' in b['label']] + \
               [i.get('title') for i in (R.get('signage') or {}).get('items') or [] if 'Guide' in (i.get('title') or '') or '向导' in (i.get('title') or '') or 'الدليل' in (i.get('title') or '')] + \
               [s_.get('name') or s_.get('id') for s_ in st.get('schedules') or [] if any(s_.get('layout') == l['id'] for l in st['layouts'] if l['name'].startswith('Guide'))]
        ok(not left, 'Tidy up removes the guide\'s layouts, demo sources, user, room button and idle slide', left)
        ok({k: R.get(k) for k in R0} == R0 and not R.get('cameraOn'), 'Tidy up puts the room message and host approval back, camera off', [R0, {k: R.get(k) for k in R0}])
    ok(not errs, 'no script errors', errs[:4])
    # Without WebGL: the wall, flat, still the virtual wall.
    nb = p.chromium.launch(executable_path='/usr/bin/google-chrome', args=['--no-sandbox', '--disable-gpu', '--disable-webgl', '--disable-3d-apis'])
    q = nb.new_context(viewport={'width': 1300, 'height': 900}).new_page(); q.goto(B + '/'); q.evaluate("() => fetch('/api/login',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({username:'admin',password:'admin'})})")
    q.goto(B + '/guide/meet/live.html?lang=en'); q.wait_for_function('window.LIVE_READY', timeout=20000); q.wait_for_timeout(2500)
    ok(q.locator('#scene .flat iframe[src*="simulator.html?view=wall"]').count() == 1, 'without WebGL the wall shows flat')
    nb.close(); b.close()
print('ALL OK' if not fails else f'FAILED {len(fails)}'); sys.exit(1 if fails else 0)
