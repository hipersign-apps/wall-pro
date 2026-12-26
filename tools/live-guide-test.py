# 26 Dec 2026: the Sign Pro live guide (console/guide/live.html), on the guide test's server (admin/admin) at
# http://127.0.0.1:8096. Signed out, it asks to sign in. Signed in, lesson 1 in English, Arabic and Chinese: "Show me"
# does every step in the real console, the server's plan for the lesson's virtual screen says Play now is on with the
# lesson's playlist, the 3D (or flat) TV shows the player, the console and the lesson are in the lesson's language,
# the quiz counts towards the certificate, and "Tidy up" removes the lesson's screen, playlist and picture again.
import sys
from playwright.sync_api import sync_playwright
B = 'http://127.0.0.1:8096'; fails = []
def ok(c, m, x=None):
    print(('ok   ' if c else 'FAIL ') + m + ('' if c else f'  {x}')); c or fails.append(m)
LOGIN = "() => fetch('/api/login',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({username:'admin',password:'admin'})})"
J = lambda pg, u: pg.evaluate(f"() => fetch('{u}').then(r => r.json())")

with sync_playwright() as p:
    b = p.chromium.launch(executable_path='/usr/bin/google-chrome', args=['--no-sandbox', '--use-gl=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'])
    pg = b.new_page(viewport={'width': 1440, 'height': 900})
    pg.goto(B + '/guide/live.html'); pg.wait_for_function('window.LIVE_READY === true', timeout=20000); pg.wait_for_timeout(800)
    ok(pg.locator('#gate').is_visible(), 'signed out, the live guide asks to sign in first')
    g = b.new_page(); g.goto(B + '/guide/'); g.wait_for_timeout(800); ok(g.locator('a[href="live.html"]').count() == 1, 'the user guide links to the live guide'); g.close()
    for lang, title, done in (('en', 'Put your first picture on the lobby TV', 'Well done!'), ('ar', 'اعرض أول صورة لك على شاشة الردهة', 'أحسنت!'), ('zh', '在大堂电视上播放第一张图片', '做得好！')):
        ctx = b.new_context(viewport={'width': 1440, 'height': 900}); pg = ctx.new_page(); errs = []
        pg.on('pageerror', lambda e: errs.append(str(e)))
        pg.goto(B + '/'); pg.evaluate(LOGIN)
        pg.goto(B + f'/guide/live.html?lang={lang}'); pg.wait_for_function('window.LIVE_READY === true', timeout=20000); pg.wait_for_timeout(800)
        ok(not pg.locator('#gate').is_visible() and pg.inner_text('#lesson h1') == title, f'{lang}: signed in, lesson 1 is ready', pg.inner_text('#lesson h1'))
        ok(pg.evaluate("() => document.documentElement.dir") == ('rtl' if lang == 'ar' else 'ltr'), f'{lang}: the page reads in the right direction')
        pg.click('#go'); pg.wait_for_function("() => document.querySelector('.steps li.now')", timeout=20000); pg.wait_for_timeout(2500)
        S = pg.evaluate("() => JSON.parse(localStorage.getItem('hsLiveGuide1'))")
        ok(S and S.get('screen') and S.get('playlist') and S.get('media'), f'{lang}: the lesson made its own virtual screen, playlist and picture', S)
        ok(pg.frame_locator('#console').locator('html').get_attribute('lang') in (lang, 'zh-CN' if lang == 'zh' else lang), f'{lang}: the console beside the lesson is in the same language')
        ok(pg.locator('#spot').is_visible(), f'{lang}: the spotlight shows the first button')
        seen = []
        for i in range(6):
            if pg.locator('#show').count() == 0: break
            seen.append(pg.inner_text('.steps li.now')); pg.click('#show'); pg.wait_for_timeout(3200)
        ok(len(seen) == 4, f'{lang}: "Show me" did the four steps in the console', seen)
        plan = J(pg, f"/api/ds/players/{S['screen']}/plan")
        ok(plan['playing']['source'] == 'playnow' and plan['playing']['content'] == 'playlist:' + S['playlist'], f'{lang}: the server plays the lesson\'s playlist on the lesson\'s screen with Play now', plan['playing'])
        pg.wait_for_function(f"() => document.querySelector('#lesson h1').innerText === {done!r}", timeout=40000)
        ok(True, f'{lang}: the lesson ends once the TV shows the picture')
        tv = pg.evaluate("() => { const f = document.querySelector('#scene iframe'); return f && f.src }")
        ok(tv and 'simkey=' in tv, f'{lang}: the TV in the room is the lesson\'s screen', tv)
        pg.locator('#quiz button').nth(1).click(); pg.wait_for_timeout(300); ok(pg.locator('#quiz button.wrong').count() == 1, f'{lang}: a wrong answer is marked')
        pg.locator('#quiz button').nth(0).click(); pg.wait_for_timeout(2000)
        ok(pg.evaluate("() => JSON.parse(localStorage.getItem('hsLiveDone') || '{}').lobby1") is True, f'{lang}: the right answer counts towards the certificate')
        pg.click('#tidy'); pg.wait_for_timeout(2500)
        sims = J(pg, '/api/sim')['screens']; ds = J(pg, '/api/ds')
        ok(not any(s['id'] == S['screen'] for s in sims) and not any(x['id'] == S['playlist'] for x in ds['playlists']), f'{lang}: "Tidy up" removed the lesson\'s screen and playlist')
        st = pg.evaluate(f"() => fetch('/api/sources/{S['media']}', {{method: 'DELETE'}}).then(r => r.status)")
        ok(st == 404, f'{lang}: "Tidy up" removed the lesson\'s picture too', st)
        ok(not errs, f'{lang}: no script errors', errs[:3])
        ctx.close()
    # Without WebGL: a flat lobby with the same TV.
    ctx = b.new_context(); pg = ctx.new_page(); pg.add_init_script("HTMLCanvasElement.prototype.getContext = function () { return null; }")
    pg.goto(B + '/'); pg.evaluate(LOGIN); pg.goto(B + '/guide/live.html?lang=en'); pg.wait_for_function('window.LIVE_READY === true', timeout=20000)
    ok(pg.locator('#scene .flat .tv iframe').count() == 1, 'without WebGL, the lobby is a flat picture with the same TV')
    b.close()
print('ALL OK' if not fails else f'FAILED {len(fails)}'); sys.exit(1 if fails else 0)
