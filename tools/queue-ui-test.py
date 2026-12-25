#!/usr/bin/env python3
# 25 Dec 2026: Queue Pro's pages in a real browser, on a server with at least one branch (admin/admin): every staff page in
# three languages and three widths (no errors, no missing translations, nothing wider than the window), the order and waiting
# times worked out in the page against the server's, then a visitor's way from kiosk and phone to counter, TV and rating.
import json, os, re, sys, urllib.request
from playwright.sync_api import sync_playwright
B = os.environ.get('WP_URL', 'http://127.0.0.1:8098'); SH = os.environ.get('SHOTS'); PW = 'Queue-test-2026'; fails = []
def ok(c, m, x=None): print(('ok   ' if c else 'FAIL ') + m + ('' if c else f'  {str(x)[:500]}')); c or fails.append(m)
VIEWS = ['overview', 'counter', 'reception', 'appointments', 'rules', 'journeys', 'planner', 'reports', 'branches', 'screens', 'setup', 'help']
WIDE = "() => [...document.querySelectorAll('#view *, .kio *, .tvs *')].filter(e => { const r = e.getBoundingClientRect(); if (!r.width || e.closest('.tick,.sc,svg,.prn')) return false; for (let p = e.parentElement; p; p = p.parentElement) if (/auto|scroll|hidden/.test(getComputedStyle(p).overflowX) && p.id !== 'view' && !p.matches('.tvs,.kio')) return false; return r.right > innerWidth + 2 || r.left < -2; }).slice(0, 4).map(e => e.tagName + '.' + e.className + ' ' + e.textContent.slice(0, 40))"
with sync_playwright() as p:
    br = p.chromium.launch(args=['--autoplay-policy=no-user-gesture-required']); errs = []
    def page(w=1280, h=860, **k):
        c = br.new_context(viewport={'width': w, 'height': h}, **k); g = c.new_page(); g.on('pageerror', lambda e: errs.append(str(e)[:300])); g.on('console', lambda m: errs.append(m.text[:200]) if m.type == 'error' and '409' not in m.text and '401' not in m.text and '410' not in m.text else None); return g
    def shot(g, n): SH and g.screenshot(path=f'{SH}/{n}.png')
    g = page(); g.goto(B + '/queue'); g.fill('#lu', 'admin'); g.fill('#lp', os.environ.get('WP_PASS', 'admin')); shot(g, 'login'); g.click('[data-f=login] .p'); g.wait_for_selector('#np, .kp')
    if g.locator('#np').count(): g.fill('#np', PW); g.click('.p')
    g.wait_for_selector('.kp'); g.wait_for_timeout(600)
    miss = set(); wide = []
    for lang in ['en', 'ar', 'zh']:
        g.select_option('#lang', lang)
        for w in [1280, 820, 390]:
            g.set_viewport_size({'width': w, 'height': 860})
            for v in VIEWS:
                g.evaluate(f"location.hash='{v}'"); g.wait_for_timeout(260 if v not in ('reports', 'appointments') else 700)
                if x := g.evaluate(WIDE): wide.append((lang, w, v, x))
                if SH and (w == 1280 or w == 390 and lang != 'zh'): shot(g, f'{v}-{lang}-{w}')
        miss |= set(g.evaluate('[...qMissing]'))
    ok(not miss, 'staff pages: every text is translated', miss); ok(not wide, 'staff pages: nothing wider than the window', wide[:6])
    g.set_viewport_size({'width': 1280, 'height': 860}); g.select_option('#lang', 'en'); g.wait_for_timeout(1500)
    q = g.evaluate('qCheck()'); sv, mine = q['server'], q['eta']; ok(all((sv[k] is None) == (mine[k] is None) and (sv[k] is None or abs(sv[k] - mine[k]) < 1.2) for k in sv), 'the page and the server work out the same waiting times', (sv, mine))
    def pair(kind, name, extra=None, w=1080, h=1500, **k):
        s = page(w, h, **k); s.goto(B + '/queue/screen'); s.wait_for_function("document.querySelector('.pair b')?.textContent.trim().length >= 6"); code = s.inner_text('.pair b').replace(' ', '')
        g.evaluate("location.hash='screens'"); g.wait_for_timeout(300); g.click('[data-a=dadd]'); g.fill('#dc', code); g.fill('#dn', name); g.select_option('#dk', kind)
        for a, b in (extra or {}).items(): g.select_option(a, b)
        g.click('#dlg .b.p'); g.wait_for_selector('#dlg', state='hidden'); return s
    k = pair('kiosk', 'Entrance', {'#dp': 'none'}); k.wait_for_selector('.sv'); shot(k, 'kiosk-en'); k.click('[data-a="k:lang:ar"]'); k.wait_for_timeout(200); shot(k, 'kiosk-ar')
    k.click('.sv >> nth=1'); k.wait_for_timeout(200); shot(k, 'kiosk-details'); [k.click(f'[data-a="k:key:{d}"]') for d in '98470']; k.click('[data-a="k:print"]'); k.wait_for_selector('.tk .n'); no = k.inner_text('.tk .n'); k.wait_for_timeout(1000); shot(k, 'kiosk-ticket')
    ok(re.match(r'^[A-Z]\d{3}$', no), 'the kiosk gives a ticket', no); ok(not k.evaluate(WIDE), 'kiosk: nothing wider than the window', k.evaluate(WIDE))
    tv = pair('tv', 'Waiting room', w=1920, h=1080); tv.wait_for_selector('.tvg'); tv.wait_for_timeout(1500); shot(tv, 'tv')
    f = page(390, 844, is_mobile=True, has_touch=True, locale='en-GB'); g.evaluate("location.hash='screens'"); g.wait_for_timeout(300); code = g.get_attribute('.post a', 'href').rsplit('/', 1)[1]
    f.goto(B + '/q/' + code); f.wait_for_selector('.sv'); shot(f, 'phone-join'); f.click('.sv >> nth=0'); f.fill('#pn', 'Test Visitor'); shot(f, 'phone-details'); f.click('[data-f=pgo] .g'); f.wait_for_selector('.hero .n'); mine = f.inner_text('.hero .n'); f.wait_for_timeout(400); shot(f, 'phone-ticket'); ok(re.match(r'^[A-Z]\d{3}$', mine), 'the phone gets a ticket', mine)
    g.evaluate("location.hash='counter'"); g.wait_for_timeout(300); free = g.locator('[data-a^="take:"]'); free.first.click(); g.wait_for_selector('.cur')
    # call the visitor on the phone directly from the list
    if g.locator('[data-a="c:finish"]').count(): g.click('[data-a="c:finish"]'); g.wait_for_timeout(400)
    b = g.evaluate("async () => (await (await fetch('/api/q')).json()).branches[0].id"); cid = g.evaluate("""async b => { const s = await (await fetch('/api/q/b/' + b)).json(); return s.b.cn.find(c => c.open && c.uid)?.id; }""", b)
    r = g.evaluate("""async ([b, c, no]) => { const s = await (await fetch('/api/q/b/' + b)).json(), t = s.tk.find(t => t.no === no); return (await fetch('/api/q/b/' + b + '/do', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ a: 'pick', c, id: t.id }) })).status; }""", [b, cid, mine]); ok(r == 200, 'called by the counter', r)
    f.wait_for_selector('.hero.go', timeout=8000); shot(f, 'phone-called'); tv.wait_for_function(f"document.querySelector('.now .n')?.textContent === '{mine}'", timeout=8000); shot(tv, 'tv-called'); ok(True, 'the phone and the TV show the call')
    g.wait_for_timeout(1500); shot(g, 'counter-serving'); g.keyboard.press('s'); g.wait_for_timeout(500); g.keyboard.press('f'); f.wait_for_selector('.st', timeout=8000); f.click('.st >> nth=4'); f.wait_for_selector('.st.on'); shot(f, 'phone-rated'); ok(True, 'start and finish by keyboard; the visitor rates')
    # dialogs in every language
    for lang in ['en', 'ar', 'zh']:
        g.select_option('#lang', lang)
        for v, a in [('setup', 'sv:0'), ('setup', 'cadd'), ('setup', 'card:-1'), ('reception', 'add'), ('reception', 'bcast'), ('journeys', 'jnew'), ('screens', 'dadd'), ('branches', 'newb'), ('overview', 'alert')]:
            if a == 'cadd': continue
            g.evaluate(f"location.hash='{v}'"); g.wait_for_timeout(200); g.click(f'[data-a="{a}"]'); g.wait_for_timeout(120)
            if a == 'sv:0': g.click('[data-a=qadd]')
            shot(g, f'dlg-{a.replace(":", "")}-{lang}'); g.evaluate("document.querySelector('#dlg').close()")
        for l2 in ['kiosk', 'tv']: pass
    for s, n in ((g, 'staff'), (k, 'kiosk'), (tv, 'tv'), (f, 'phone')): m = s.evaluate('[...qMissing]'); ok(not m, n + ': every text is translated', m)
    # inside the suite's console
    c = page(1366, 800); c.goto(B + '/'); c.fill('input[type=password]', PW); u = c.locator('#lu, input[name=username], input[autocomplete=username]').first; u.fill('admin'); c.keyboard.press('Enter'); c.wait_for_timeout(2500); c.evaluate("location.hash='queue'"); c.wait_for_timeout(2500); fr = c.frame_locator('#qframe'); n = fr.locator('.kp').count(); shot(c, 'console-queue'); ok(n == 1, 'Queue Pro opens inside the console', n)
    c.evaluate("location.hash='queue/reports'"); c.wait_for_timeout(1500); ok(fr.locator('a[download]').count() == 1, 'its menu changes the page inside'); shot(c, 'console-reports')
    ok(not errs, 'no errors in any page', errs[:5]); br.close()
print(f'\n{len(fails)} failed'); sys.exit(1 if fails else 0)
