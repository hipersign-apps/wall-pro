# 26 Dec 2026: the Sign Pro live guide (console/guide/live.html), on the guide test's server (admin/admin) at
# http://127.0.0.1:8096. Signed out, it asks to sign in. Signed in: all 22 lessons in English, and a few in Arabic
# and in Chinese, each done step by step with "Show me" in the real console, until the lesson says it is done (every
# step is checked on the server: Play now, everyday content, alerts, playlists, schedules, groups, touch kiosks (the
# kiosk in the room is touched and goes home again), layouts, designed slides, an uploaded picture, adding a new
# screen by its code, widgets, screen hours, reports). The page and the console are in the lesson's language, the
# quiz counts towards the certificate, the certificate opens once all are done, "Tidy up" removes every screen,
# playlist, layout, kiosk, picture and added screen the guide made, and without WebGL the rooms are a flat row of the
# same screens.
import sys, time
from playwright.sync_api import sync_playwright
B = 'http://127.0.0.1:8096'; fails = []
def ok(c, m, x=None):
    print(('ok   ' if c else 'FAIL ') + m + ('' if c else f'  {x}'), flush=True); c or fails.append(m)
LOGIN = "() => fetch('/api/login',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({username:'admin',password:'admin'})})"
J = lambda pg, u: pg.evaluate(f"() => fetch('{u}').then(r => r.json())")
ALL = ['lobby1', 'lobby2', 'lobby3', 'lobby4', 'rest1', 'rest2', 'rest3', 'rest4', 'rest5', 'rest6', 'retail1', 'retail2', 'retail3', 'retail4', 'retail5',
       'office1', 'office2', 'office3', 'office4', 'office5', 'office6', 'office7', 'admin1', 'admin2', 'admin3', 'admin4', 'admin5', 'admin6', 'admin7']
RUNS = [(l, 'en') for l in ALL] + [('lobby3', 'ar'), ('rest4', 'ar'), ('office4', 'ar'), ('admin2', 'ar'), ('rest2', 'zh'), ('retail4', 'zh'), ('office6', 'zh'), ('admin3', 'zh')]

def lesson(pg, lid, lang):
    pg.goto(B + f'/guide/live.html?lang={lang}&lesson={lid}'); pg.wait_for_function('window.LIVE_READY === true', timeout=20000); pg.wait_for_timeout(500)
    pg.click('#go'); pg.wait_for_function("() => window.LIVE.view === 'lesson'", timeout=60000)
    t0, last, same, seen = time.time(), -1, 0, []
    while time.time() - t0 < 200:
        if pg.evaluate('() => window.LIVE.view') == 'done': return True, seen
        st = pg.evaluate('() => window.LIVE.step')
        if st != last: last, same = st, 0; seen.append(st)
        else: same += 1
        if same == 1 or same % 4 == 0:
            try:   # the panel redraws when a step is done: a button may go between finding it and pressing it
                if pg.locator('#manual').count(): pg.click('#manual', timeout=3000)
                elif pg.locator('#show').count(): pg.click('#show', timeout=3000)
            except Exception: pass
        pg.wait_for_timeout(2000)
        if same > 24: return False, seen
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
    ok(pg.locator('.venue').count() == 5 and pg.locator('.lcard').count() == 4, 'five places (the head office for administrators); the hotel lobby has four lessons')
    for lid, lang in RUNS:
        done, seen = lesson(pg, lid, lang)
        ok(done, f'{lang} {lid}: every step done with "Show me", checked on the server', (seen, pg.inner_text('#lesson h1')))
        if lid == RUNS[0][0] or lang != 'en':
            ok(pg.evaluate('() => document.documentElement.dir') == ('rtl' if lang == 'ar' else 'ltr'), f'{lang} {lid}: the page reads in the right direction')
            fl = pg.frame_locator('#console').locator('html').get_attribute('lang') or ''
            ok(fl.startswith(lang), f'{lang} {lid}: the console beside the lesson is in the same language', fl)
        if done and lid in ('rest4', 'office4', 'rest5', 'retail5', 'admin1', 'admin3') and lang == 'en':
            m = pg.evaluate("() => JSON.parse(localStorage.getItem('hsLiveGuide2')).made")
            kind = {'rest4': 'kiosk', 'office4': 'player', 'rest5': 'layout', 'retail5': 'media', 'admin1': 'user', 'admin3': 'campaign'}[lid]
            ok(len(m[kind]) > 0, f'{lang} {lid}: what the lesson made ({kind}) is noted, so "Tidy up" can remove it', m)
        if done and lid == 'admin2':
            ch = J(pg, '/api/ds/changes'); ok(ch['approval'] is False, f'{lang} admin2: approval is back as it was (off)', ch['approval'])
            ok(any(x['status'] == 'approved' for x in ch['recent']), f'{lang} admin2: the editor\'s request was approved')
        if done:
            if lid == 'lobby1': pg.locator('#quiz button').nth(1).click(); pg.wait_for_timeout(200); ok(pg.locator('#quiz button.wrong').count() == 1, f'{lang} {lid}: a wrong answer is marked')
            pg.locator('#quiz button').nth(0).click(); pg.wait_for_timeout(500)
            ok(pg.evaluate(f"() => !!JSON.parse(localStorage.getItem('hsLiveDone') || '{{}}')['{lid}']"), f'{lang} {lid}: the right answer counts towards the certificate')
    # Every screen the lessons used is one of the guide's own virtual screens.
    reg = pg.evaluate("() => JSON.parse(localStorage.getItem('hsLiveGuide2'))"); sims = J(pg, '/api/sim')['screens']
    ok(0 < len(reg['screens']) <= 4 and all(any(s['id'] == r['id'] for s in sims) for r in reg['screens'].values()), 'only the last place\'s virtual screens are kept (the Simulator holds 12)', reg['screens'])
    ok(len(sims) <= 4, 'no virtual screens left over from the other places', len(sims))
    # The certificate.
    pg.goto(B + '/guide/live.html?lang=en'); pg.wait_for_function('window.LIVE_READY === true')
    ok(pg.locator('#certGo').count() == 1, 'with all twelve done, the certificate is offered')
    if pg.locator('#certGo').count():
        pg.click('#certGo'); pg.fill('#cn', 'Test Learner'); pg.click('#cmk'); pg.wait_for_timeout(300)
        ok('Test Learner' in pg.inner_text('.paper') and 'live guide' in pg.inner_text('.paper') and 'touch kiosks' in pg.inner_text('.paper'), 'the certificate shows the name, the course and the skills')
        pg.click('#ccl')
    # Tidy up.
    pg.click('#tidy'); pg.wait_for_function("() => document.querySelector('#tidyMsg').textContent.length > 0", timeout=60000)
    sims = J(pg, '/api/sim')['screens']; ds = J(pg, '/api/ds'); ids = [r['id'] for r in reg['screens'].values()]
    ok(not any(s['id'] in ids for s in sims), '"Tidy up" removed the guide\'s virtual screens')
    made = reg['made']; ok(not any(x['id'] in reg['playlists'].values() or x['id'] in made['playlist'] for x in ds['playlists']), '"Tidy up" removed the guide\'s playlists, the one made in a lesson too')
    ok(not any(x['id'] in made['layout'] for x in ds['layouts']) and not any(x['id'] in made['kiosk'] for x in ds['kiosks']), '"Tidy up" removed the layout and the kiosks made in lessons')
    ok(not any(x['id'] in made['player'] for x in ds['players']) and not any(x['id'] in made['media'] for x in ds['media']), '"Tidy up" removed the added screen and the uploaded pictures')
    users = J(pg, '/api/state')['users']; ok(not any(u['username'] == 'guide.editor' for u in users), '"Tidy up" removed the guide\'s editor account')
    ok(J(pg, '/api/ds/changes')['approval'] is False, 'approval is off, as it was before the lessons')
    st = pg.evaluate(f"() => fetch('/api/sources/{reg['media']['welcome']}', {{method: 'DELETE'}}).then(r => r.status)"); ok(st == 404, '"Tidy up" removed the guide\'s picture', st)
    ok(not errs, 'no script errors', errs[:3])
    # Without WebGL: a flat row of the same screens.
    c2 = b.new_context(); q = c2.new_page(); q.add_init_script("HTMLCanvasElement.prototype.getContext = function () { return null; }")
    q.goto(B + '/'); q.evaluate(LOGIN); q.goto(B + '/guide/live.html?lang=en'); q.wait_for_function('window.LIVE_READY === true', timeout=20000); q.click('.venue[data-v="restaurant"]'); q.wait_for_timeout(800)
    ok(q.locator('#scene .flat .tv iframe').count() == 4, 'without WebGL, the room is a flat row of the same screens (the kiosk too)')
    # 30 Dec 2026: a learner who chose "Classic look" in the console. Beside the lesson the console is still in the new
    # look (the lessons point at its buttons), the Classic/New look switch is not offered there, and the saved choice is
    # kept. In the console itself the Classic screen card has "Play now" too.
    c3 = b.new_context(viewport={'width': 1440, 'height': 900}); k = c3.new_page()
    k.goto(B + '/'); k.evaluate(LOGIN); k.evaluate("() => localStorage.setItem('wp.look', 'classic')")
    done, seen = lesson(k, 'lobby1', 'en'); ok(done, 'Classic look saved: lesson 1 (Play now on the Lobby TV) is still done with "Show me"', seen)
    fr = k.frame_locator('#console')
    ok('look-calm' in (fr.locator('html').get_attribute('class') or ''), 'Classic look saved: the console beside the lesson is in the new look')
    ok(fr.locator('#lookBtn').count() == 1 and not fr.locator('#lookBtn').is_visible(), 'the look switch is not offered beside a lesson')
    ok(k.evaluate("() => localStorage.getItem('wp.look')") == 'classic', 'the learner\'s saved Classic look is kept')
    k.goto(B + '/#signage'); k.wait_for_selector('.dgcard, article', timeout=15000); k.wait_for_timeout(1500)
    ok('look-calm' not in (k.locator('html').get_attribute('class') or ''), 'the console itself still opens in the Classic look')
    ok(k.locator('[data-dg="pnscreen"]').count() >= 1 and k.locator('[data-dg="pnscreen"]').first.is_visible(), 'Classic look: every screen card has "Play now" as well')
    b.close()
print('ALL OK' if not fails else f'FAILED {len(fails)}'); sys.exit(1 if fails else 0)
