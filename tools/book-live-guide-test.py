# 27 Dec 2026: the Book Pro live guide (/guide/book/live.html), on a fresh server (admin/admin) at http://127.0.0.1:8096.
# Every lesson in English (and some in Arabic and Chinese) is done with "Show me" and must reach its end, checked on the
# server; the 3D corridor's door panels are the real door page of the guide's virtual panels; "Tidy up" removes the guide's
# rooms, panels and what the lessons made, and leaves the site's own room alone; the certificate comes after all lessons;
# without WebGL the panels show flat.   Usage: python3 tools/book-live-guide-test.py [lesson ids]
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
ALL = ['read', 'book', 'extend', 'end', 'checkin', 'addroom', 'drag', 'pair', 'split', 'signage', 'checkinset', 'calendars', 'reports', 'users', 'licence', 'eventlog']
EN = sys.argv[1:] or ALL
OTHER = {'ar': ['book', 'end', 'addroom', 'signage', 'reports'], 'zh': ['checkin', 'drag', 'split', 'checkinset', 'users']} if not sys.argv[1:] else {}

def run(pg, lid, lang):
    pg.goto(B + f'/guide/book/live.html?lesson={lid}&lang={lang}'); pg.wait_for_function('window.LIVE_READY', timeout=20000); pg.wait_for_timeout(1200)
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
    pg.goto(B + '/guide/book/live.html?lang=en'); pg.wait_for_function('window.LIVE_READY', timeout=20000); pg.wait_for_timeout(4000)
    ok(pg.locator('#venues .venue').count() == 3 and pg.evaluate("() => LIVE.LESSONS.length") == 16, 'three places, 16 lessons')
    # the site's own room, which the guide must leave alone
    own = r('POST', '/api/spaces', {'name': 'Our real boardroom', 'site': 'HQ', 'capacity': 8, 'source': 'local'})
    for lid in EN: run(pg, lid, 'en')
    for lang, ids in OTHER.items():
        for lid in ids: run(pg, lid, lang)
    if not sys.argv[1:]:
        pg.goto(B + '/guide/book/live.html?lang=en'); pg.wait_for_function('window.LIVE_READY', timeout=20000); pg.wait_for_timeout(1000)
        ok(pg.locator('#certGo').count() == 1, 'all lessons done: the certificate is offered')
        pg.click('#certGo'); pg.fill('#cn', 'Test Operator'); pg.click('#cmk'); pg.wait_for_timeout(500)
        ok('Test Operator' in pg.locator('.paper').inner_text() and 'Book Pro' in pg.locator('.paper').inner_text(), 'the certificate shows the name and the course')
        pg.locator('#ccl').click()
        sp = r('GET', '/api/spaces')['spaces']; st = r('GET', '/api/state'); ds = r('GET', '/api/booking/signage')['items']
        ok(sum(1 for x in sp if x['name'].startswith('🧪 ')) >= 3 and any(p['name'] in ('Guide · Second door', 'الدليل · الباب الثاني', '向导 · 第二扇门') for x in sp for p in x['panels']) and any((i.get('title') or '').startswith(('Guide ·', 'الدليل ·', '向导 ·')) for i in ds)
           and any(u['username'].startswith('guide.booker') for u in st['users']), 'the lessons made the guide\'s rooms, a paired panel, a signage slide and a user')
        sc = pg.locator('#scene iframe[src*="/door?"]').count(); ok(sc == 3, 'the 3D corridor shows the three door panels (the real door page)', sc)
        pg.click('#tidy'); pg.wait_for_timeout(6000)
        sp = r('GET', '/api/spaces')['spaces']; st = r('GET', '/api/state'); ds = r('GET', '/api/booking/signage')['items']; pn = r('GET', '/api/panels')
        left = [x['name'] for x in sp if x['name'] != 'Our real boardroom'] + [p['name'] for p in pn if p.get('name', '').startswith(('🧪', 'Guide', 'الدليل', '向导'))] + \
               [i.get('title') for i in ds if (i.get('title') or '').startswith(('Guide', 'الدليل', '向导'))] + [u['username'] for u in st['users'] if u['username'].startswith('guide.booker')]
        ok(not left, 'Tidy up removes the guide\'s rooms, panels, slide and user', left)
        ok(any(x['id'] == own['id'] for x in sp), 'the site\'s own room is left alone')
    ok(not errs, 'no script errors', errs[:4])
    # Without WebGL: the three door panels, flat.
    nb = p.chromium.launch(executable_path='/usr/bin/google-chrome', args=['--no-sandbox', '--disable-gpu', '--disable-webgl', '--disable-3d-apis'])
    q = nb.new_context(viewport={'width': 1300, 'height': 900}).new_page(); q.goto(B + '/'); q.evaluate("() => fetch('/api/login',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({username:'admin',password:'admin'})})")
    q.goto(B + '/guide/book/live.html?lesson=read&lang=en'); q.wait_for_function('window.LIVE_READY', timeout=20000); q.click('#go'); q.wait_for_timeout(6000)
    ok(q.locator('#scene .flat iframe[src*="/door?"]').count() == 3, 'without WebGL the door panels show flat')
    nb.close(); b.close()
print('ALL OK' if not fails else f'FAILED {len(fails)}'); sys.exit(1 if fails else 0)
