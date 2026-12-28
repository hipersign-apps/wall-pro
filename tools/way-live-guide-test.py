# 28 Dec 2026: the Way Pro live guide (/guide/way/live.html), on a fresh server (admin/admin) at http://127.0.0.1:8096.
# Every lesson in English (and some in Arabic and Chinese) is done with "Show me" and must reach its end, checked on the
# real kiosk page or on the server; the 3D mall's kiosk and phone are the real kiosk page and phone map of the guide's own
# venue; "Tidy up" removes the guide's venue and kiosk, and leaves the site's own venue alone; the certificate comes after
# all lessons; without WebGL the kiosk and phone show flat.   Usage: python3 tools/way-live-guide-test.py [lesson ids]
import json, sys, time, subprocess, urllib.request, http.cookiejar
from playwright.sync_api import sync_playwright
B = 'http://127.0.0.1:8096'; fails = []
def ok(c, m, x=None):
    print(('ok   ' if c else 'FAIL ') + m + ('' if c else f'  {x}'), flush=True); c or fails.append(m)
cj = http.cookiejar.CookieJar(); O = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(cj))
def r(m, p, b=None):
    q = urllib.request.Request(B + p, data=json.dumps(b).encode() if b is not None else None, method=m, headers={'Content-Type': 'application/json'})
    with O.open(q) as x: t = x.read(); return json.loads(t) if t[:1] in (b'{', b'[') else t
r('POST', '/api/login', {'username': 'admin', 'password': 'admin'})
ALL = ['find', 'nearest', 'stepfree', 'language', 'tour', 'newplace', 'words', 'route', 'offer', 'publish', 'notice', 'lift', 'evac', 'insights', 'restore']
EN = sys.argv[1:] or ALL
OTHER = {'ar': ['find', 'tour', 'newplace', 'offer', 'notice'], 'zh': ['stepfree', 'language', 'words', 'lift', 'restore']} if not sys.argv[1:] else {}

def run(pg, lid, lang):
    pg.goto(B + f'/guide/way/live.html?lesson={lid}&lang={lang}'); pg.wait_for_function('window.LIVE_READY', timeout=20000); pg.wait_for_timeout(1200)
    pg.click('#go'); t0 = time.time(); last = None; stuck = 0
    while time.time() - t0 < 150:
        v = pg.evaluate("() => [LIVE.view, LIVE.step]")
        if v[0] == 'done': break
        if v[0] == 'lesson':
            if last == v[1]: stuck += 1
            else: stuck, last = 0, v[1]
            if stuck == 6 or (stuck > 6 and stuck % 14 == 0):
                for bid in ('#show', '#manual'):
                    try:
                        if pg.locator(bid).count(): pg.click(bid, timeout=3000); break
                    except Exception: pass
            if stuck > 60: break
        pg.wait_for_timeout(500)
    v = pg.evaluate("() => [LIVE.view, LIVE.step, document.querySelector('#sayBox')?.textContent || '']")
    if v[0] == 'done':
        pg.locator('#quiz button[data-i="0"]').click(); pg.wait_for_timeout(300)
    if v[0] != 'done': print('DEBUG', pg.evaluate("() => { const C = LIVE.C, K = C.K(); return [!!K, K && K.S.view, !!C.q('.attract'), K && K.o && K.o.bundle && K.o.bundle.v, C.pub, document.querySelector('#console').src, document.querySelector('#gate').style.display] }"))
    ok(v[0] == 'done', f'{lang}: lesson “{lid}” done with Show me, checked on the server', v)

with sync_playwright() as p:
    b = p.chromium.launch(executable_path='/usr/bin/google-chrome', args=['--no-sandbox', '--use-gl=swiftshader', '--enable-unsafe-swiftshader'])
    ctx = b.new_context(viewport={'width': 1500, 'height': 1000}); pg = ctx.new_page(); errs = []
    pg.on('pageerror', lambda e: errs.append(str(e)))
    pg.goto(B + '/'); pg.evaluate("() => fetch('/api/login',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({username:'admin',password:'admin'})})")
    pg.goto(B + '/guide/way/live.html?lang=en'); pg.wait_for_function('window.LIVE_READY', timeout=20000); pg.wait_for_timeout(4000)
    ok(pg.locator('#venues .venue').count() == 3 and pg.evaluate("() => LIVE.LESSONS.length") == 15, 'three places, 15 lessons')
    # the site's own venue, which the guide must leave alone
    demo = json.loads(subprocess.check_output(['node', '-e', "process.stdout.write(JSON.stringify(require(process.argv[1]).find(d => d.id === 'hospital')))", __import__('os').path.abspath('console/way/demos.js')]))
    for k in ('id', 'icon', 'type', 'sell'): demo.pop(k, None)
    own = r('POST', '/api/way/venues', {'venue': demo})
    for lid in EN: run(pg, lid, 'en')
    for lang, ids in OTHER.items():
        for lid in ids: run(pg, lid, lang)
    if not sys.argv[1:]:
        pg.goto(B + '/guide/way/live.html?lang=en'); pg.wait_for_function('window.LIVE_READY', timeout=20000); pg.wait_for_timeout(1000)
        ok(pg.locator('#certGo').count() == 1, 'all lessons done: the certificate is offered')
        pg.click('#certGo'); pg.fill('#cn', 'Test Operator'); pg.click('#cmk'); pg.wait_for_timeout(500)
        ok('Test Operator' in pg.locator('.paper').inner_text() and 'Way Pro' in pg.locator('.paper').inner_text(), 'the certificate shows the name and the course')
        pg.locator('#ccl').click()
        isg = lambda v: any((n or '').startswith('🧪 ') for n in (v.get('name') or {}).values())
        D = r('GET', '/api/way')
        ok(sum(1 for v in D['venues'] if isg(v)) == 1 and sum(1 for k in D['kiosks'] if any(v['id'] == k['venue'] and isg(v) for v in D['venues'])) == 1, 'the lessons use one guide venue with one kiosk (no copies)', [v.get('name') for v in D['venues']])
        g = next(v for v in D['venues'] if isg(v)); gv = r('GET', '/api/way/venues/' + g['id'])['venue']
        ov = r('GET', '/api/way/venues/' + own['id']); ok(ov['venue'].get('rev') == own.get('rev') and not ov.get('published'), 'the site\'s own venue was not changed or published by the lessons', (own.get('rev'), ov['venue'].get('rev')))
        sc = pg.locator('#scene iframe[src*="/way/"]').count(); ok(sc == 2, 'the 3D mall shows the kiosk and the phone (the real pages)', sc)
        pg.click('#tidy'); pg.wait_for_timeout(6000)
        D = r('GET', '/api/way')
        left = [v.get('name') for v in D['venues'] if isg(v)] + [k['name'] for k in D['kiosks'] if not any(v['id'] == k['venue'] for v in D['venues'])]
        ok(not left, 'Tidy up removes the guide\'s venue and kiosk', left)
        ok(any(v['id'] == own['id'] for v in D['venues']), 'the site\'s own venue is left alone', own.get('id'))
    ok(not errs, 'no script errors', errs[:4])
    # Without WebGL: the three door panels, flat.
    nb = p.chromium.launch(executable_path='/usr/bin/google-chrome', args=['--no-sandbox', '--disable-gpu', '--disable-webgl', '--disable-3d-apis'])
    q = nb.new_context(viewport={'width': 1300, 'height': 900}).new_page(); q.goto(B + '/'); q.evaluate("() => fetch('/api/login',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({username:'admin',password:'admin'})})")
    q.goto(B + '/guide/way/live.html?lesson=find&lang=en'); q.wait_for_function('window.LIVE_READY', timeout=20000); q.click('#go'); q.wait_for_timeout(6000)
    ok(q.locator('#scene .flat iframe[src*="/way/"]').count() == 2, 'without WebGL the kiosk and the phone show flat')
    nb.close(); b.close()
print('ALL OK' if not fails else f'FAILED {len(fails)}'); sys.exit(1 if fails else 0)
