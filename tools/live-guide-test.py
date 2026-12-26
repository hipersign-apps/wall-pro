# 26 Dec 2026: the Sign Pro live guide (console/guide/live.html), on the guide test's server (admin/admin) at
# http://127.0.0.1:8096. Signed out, it asks to sign in. Signed in: all twelve lessons in English, and one lesson of
# each place in Arabic and in Chinese, each done step by step with "Show me" in the real console, until the lesson
# says it is done (every step is checked on the server: Play now, everyday content, alerts, playlists, schedules,
# groups). The page and the console are in the lesson's language, the quiz counts towards the certificate, the
# certificate opens once all twelve are done, "Tidy up" removes every screen, playlist and picture the guide made,
# and without WebGL the rooms are a flat row of the same screens.
import sys, time
from playwright.sync_api import sync_playwright
B = 'http://127.0.0.1:8096'; fails = []
def ok(c, m, x=None):
    print(('ok   ' if c else 'FAIL ') + m + ('' if c else f'  {x}'), flush=True); c or fails.append(m)
LOGIN = "() => fetch('/api/login',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({username:'admin',password:'admin'})})"
J = lambda pg, u: pg.evaluate(f"() => fetch('{u}').then(r => r.json())")
ALL = ['lobby1', 'lobby2', 'lobby3', 'rest1', 'rest2', 'rest3', 'retail1', 'retail2', 'retail3', 'office1', 'office2', 'office3']
RUNS = [(l, 'en') for l in ALL] + [('lobby3', 'ar'), ('rest1', 'ar'), ('retail2', 'ar'), ('office1', 'ar'), ('lobby1', 'zh'), ('rest2', 'zh'), ('retail3', 'zh'), ('office2', 'zh')]

def lesson(pg, lid, lang):
    pg.goto(B + f'/guide/live.html?lang={lang}&lesson={lid}'); pg.wait_for_function('window.LIVE_READY === true', timeout=20000); pg.wait_for_timeout(500)
    pg.click('#go'); pg.wait_for_function("() => window.LIVE.view === 'lesson'", timeout=60000)
    t0, last, same, seen = time.time(), -1, 0, []
    while time.time() - t0 < 150:
        if pg.evaluate('() => window.LIVE.view') == 'done': return True, seen
        st = pg.evaluate('() => window.LIVE.step')
        if st != last: last, same = st, 0; seen.append(st)
        else: same += 1
        if same == 1 or same % 4 == 0:
            if pg.locator('#manual').count(): pg.click('#manual')
            elif pg.locator('#show').count(): pg.click('#show')
        pg.wait_for_timeout(2000)
        if same > 18: return False, seen
    return False, seen

with sync_playwright() as p:
    b = p.chromium.launch(executable_path='/usr/bin/google-chrome', args=['--no-sandbox', '--use-gl=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'])
    pg = b.new_page(viewport={'width': 1440, 'height': 900})
    pg.goto(B + '/guide/live.html'); pg.wait_for_function('window.LIVE_READY === true', timeout=20000); pg.wait_for_timeout(800)
    ok(pg.locator('#gate').is_visible(), 'signed out, the live guide asks to sign in first')
    g = b.new_page(); g.goto(B + '/guide/'); g.wait_for_timeout(800); ok(g.locator('a[href="live.html"]').count() == 1, 'the user guide links to the live guide'); g.close()

    ctx = b.new_context(viewport={'width': 1440, 'height': 900}); pg = ctx.new_page(); errs = []
    pg.on('pageerror', lambda e: errs.append(str(e)))
    pg.goto(B + '/'); pg.evaluate(LOGIN)
    pg.goto(B + '/guide/live.html'); pg.wait_for_function('window.LIVE_READY === true', timeout=20000)
    ok(pg.locator('.venue').count() == 4 and pg.locator('.lcard').count() == 3, 'four places, three lessons in each')
    for lid, lang in RUNS:
        done, seen = lesson(pg, lid, lang)
        ok(done, f'{lang} {lid}: every step done with "Show me", checked on the server', (seen, pg.inner_text('#lesson h1')))
        if lid == RUNS[0][0] or lang != 'en':
            ok(pg.evaluate('() => document.documentElement.dir') == ('rtl' if lang == 'ar' else 'ltr'), f'{lang} {lid}: the page reads in the right direction')
            fl = pg.frame_locator('#console').locator('html').get_attribute('lang') or ''
            ok(fl.startswith(lang), f'{lang} {lid}: the console beside the lesson is in the same language', fl)
        if done:
            if lid == 'lobby1': pg.locator('#quiz button').nth(1).click(); pg.wait_for_timeout(200); ok(pg.locator('#quiz button.wrong').count() == 1, f'{lang} {lid}: a wrong answer is marked')
            pg.locator('#quiz button').nth(0).click(); pg.wait_for_timeout(500)
            ok(pg.evaluate(f"() => !!JSON.parse(localStorage.getItem('hsLiveDone') || '{{}}')['{lid}']"), f'{lang} {lid}: the right answer counts towards the certificate')
    # Every screen the lessons used is one of the guide's own virtual screens.
    reg = pg.evaluate("() => JSON.parse(localStorage.getItem('hsLiveGuide2'))"); sims = J(pg, '/api/sim')['screens']
    ok(len(reg['screens']) == 9 and all(any(s['id'] == r['id'] for s in sims) for r in reg['screens'].values()), 'the lessons used nine virtual screens of their own', reg['screens'])
    # The certificate.
    pg.goto(B + '/guide/live.html?lang=en'); pg.wait_for_function('window.LIVE_READY === true')
    ok(pg.locator('#certGo').count() == 1, 'with all twelve done, the certificate is offered')
    if pg.locator('#certGo').count():
        pg.click('#certGo'); pg.fill('#cn', 'Test Learner'); pg.click('#cmk'); pg.wait_for_timeout(300)
        ok('Test Learner' in pg.inner_text('.paper') and 'twelve' in pg.inner_text('.paper'), 'the certificate shows the name and the course')
        pg.click('#ccl')
    # Tidy up.
    pg.click('#tidy'); pg.wait_for_function("() => document.querySelector('#tidyMsg').textContent.length > 0", timeout=60000)
    sims = J(pg, '/api/sim')['screens']; ds = J(pg, '/api/ds'); ids = [r['id'] for r in reg['screens'].values()]
    ok(not any(s['id'] in ids for s in sims), '"Tidy up" removed the guide\'s virtual screens')
    ok(not any(x['id'] in reg['playlists'].values() or x['id'] in reg['made'] for x in ds['playlists']), '"Tidy up" removed the guide\'s playlists, the one made in a lesson too')
    st = pg.evaluate(f"() => fetch('/api/sources/{reg['media']['welcome']}', {{method: 'DELETE'}}).then(r => r.status)"); ok(st == 404, '"Tidy up" removed the guide\'s picture', st)
    ok(not errs, 'no script errors', errs[:3])
    # Without WebGL: a flat row of the same screens.
    c2 = b.new_context(); q = c2.new_page(); q.add_init_script("HTMLCanvasElement.prototype.getContext = function () { return null; }")
    q.goto(B + '/'); q.evaluate(LOGIN); q.goto(B + '/guide/live.html?lang=en'); q.wait_for_function('window.LIVE_READY === true', timeout=20000); q.click('.venue[data-v="restaurant"]'); q.wait_for_timeout(800)
    ok(q.locator('#scene .flat .tv iframe').count() == 3, 'without WebGL, the room is a flat row of the same screens')
    b.close()
print('ALL OK' if not fails else f'FAILED {len(fails)}'); sys.exit(1 if fails else 0)
