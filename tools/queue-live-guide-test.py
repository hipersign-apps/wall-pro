# 28 Dec 2026: the Queue Pro live guide (/guide/queue/live.html), on a fresh server (admin/admin) at http://127.0.0.1:8096.
# Every lesson in English (and some in Arabic and Chinese) is done with "Show me" and must reach its end, checked on the
# server; the 3D waiting room's kiosk, TV and counter display are the real visitor screens of the guide's own devices;
# "Tidy up" removes the guide's practice branch and devices, and leaves the site's own branch alone; the certificate comes
# after all lessons; without WebGL the screens show flat.   Usage: python3 tools/queue-live-guide-test.py [lesson ids]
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
ALL = ['call', 'serve', 'noshow', 'hold', 'pick', 'add', 'change', 'checkin', 'occupancy', 'search', 'open', 'ask', 'ticker', 'alert', 'rules', 'reports']
EN = sys.argv[1:] or ALL
OTHER = {'ar': ['call', 'hold', 'add', 'ticker', 'reports'], 'zh': ['noshow', 'pick', 'change', 'alert', 'rules']} if not sys.argv[1:] else {}

def run(pg, lid, lang):
    pg.goto(B + f'/guide/queue/live.html?lesson={lid}&lang={lang}'); pg.wait_for_function('window.LIVE_READY', timeout=20000); pg.wait_for_timeout(1200)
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
    pg.goto(B + '/guide/queue/live.html?lang=en'); pg.wait_for_function('window.LIVE_READY', timeout=20000); pg.wait_for_timeout(4000)
    ok(pg.locator('#venues .venue').count() == 3 and pg.evaluate("() => LIVE.LESSONS.length") == 16, 'three rooms, 16 lessons')
    # the site's own branch, which the guide must leave alone
    own = r('POST', '/api/queue/branches', {'kind': 'bank', 'name': 'Our real branch', 'demo': True})
    for lid in EN: run(pg, lid, 'en')
    for lang, ids in OTHER.items():
        for lid in ids: run(pg, lid, lang)
    if not sys.argv[1:]:
        pg.goto(B + '/guide/queue/live.html?lang=en'); pg.wait_for_function('window.LIVE_READY', timeout=20000); pg.wait_for_timeout(1000)
        ok(pg.locator('#certGo').count() == 1, 'all lessons done: the certificate is offered')
        pg.click('#certGo'); pg.fill('#cn', 'Test Operator'); pg.click('#cmk'); pg.wait_for_timeout(500)
        ok('Test Operator' in pg.locator('.paper').inner_text() and 'Queue Pro' in pg.locator('.paper').inner_text(), 'the certificate shows the name and the course')
        pg.locator('#ccl').click()
        GN = ('Guide', 'الدليل', '指南')
        isg = lambda x: any((n or '').startswith('🧪 ') for n in x.get('n', []))
        br = r('GET', '/api/queue')['branches']; dv = r('GET', '/api/queue/devices')
        ok(sum(1 for x in br if isg(x)) == 1 and sum(1 for d in dv if (d.get('name') or '').startswith(GN)) == 3, 'the lessons use one guide branch with its kiosk, TV and counter display (no copies)', [x.get('n') for x in br])
        sc = pg.locator('#scene iframe[src*="/queue/"]').count(); ok(sc == 3, 'the 3D waiting room shows the kiosk, TV and display (the real visitor screens)', sc)
        pg.click('#tidy'); pg.wait_for_timeout(6000)
        br = r('GET', '/api/queue')['branches']; dv = r('GET', '/api/queue/devices')
        left = [x.get('n') for x in br if isg(x)] + [d.get('name') for d in dv if (d.get('name') or '').startswith(GN)]
        ok(not left, 'Tidy up removes the guide\'s branch and screens', left)
        oid = own.get('id') or (own.get('branch') or {}).get('id')
        ok(any(x['id'] == oid for x in br), 'the site\'s own branch is left alone', own)
    ok(not errs, 'no script errors', errs[:4])
    # Without WebGL: the three door panels, flat.
    nb = p.chromium.launch(executable_path='/usr/bin/google-chrome', args=['--no-sandbox', '--disable-gpu', '--disable-webgl', '--disable-3d-apis'])
    q = nb.new_context(viewport={'width': 1300, 'height': 900}).new_page(); q.goto(B + '/'); q.evaluate("() => fetch('/api/login',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({username:'admin',password:'admin'})})")
    q.goto(B + '/guide/queue/live.html?lesson=call&lang=en'); q.wait_for_function('window.LIVE_READY', timeout=20000); q.click('#go'); q.wait_for_timeout(6000)
    ok(q.locator('#scene .flat iframe[src*="/queue/"]').count() == 3, 'without WebGL the kiosk, TV and display show flat')
    nb.close(); b.close()
print('ALL OK' if not fails else f'FAILED {len(fails)}'); sys.exit(1 if fails else 0)
