# 24 Dec 2026: the Sign Pro user guide inside the console, on a fresh server (admin/admin) at http://127.0.0.1:8096.
# /guide/ and its PDFs open without signing in; every chapter and picture loads; the print view (the PDF's layout) has
# every chapter; a partner's console shows the partner's name and logo; the console links to it: Help, the account
# menu, the menu, a Guide link on each Sign Pro page and in the windows it explains, and search; the PDFs are up to date.
# 26 Dec 2026: the Wall Pro guide (/guide/?p=wall) the same way, in English, Arabic and Chinese. 27 Dec 2026: and the Meet Pro guide (/guide/?p=meet).
import json, subprocess, sys, urllib.request
from playwright.sync_api import sync_playwright
B = 'http://127.0.0.1:8096'; fails = []
def ok(c, m, x=None):
    print(('ok   ' if c else 'FAIL ') + m + ('' if c else f'  {x}')); c or fails.append(m)
def get(p):
    try:
        with urllib.request.urlopen(B + p) as r: return r.status, r.headers.get('Content-Type', ''), r.read()
    except urllib.error.HTTPError as e: return e.code, '', b''
s, ct, body = get('/guide/'); ok(s == 200 and 'text/html' in ct and b'GUIDE' in body or b'content.js' in body, '/guide/ opens without signing in', (s, ct))
for f in ('/guide/pdf/Sign-Pro-User-Guide-A4.pdf', '/guide/pdf/Sign-Pro-User-Guide-Letter.pdf'):
    s, ct, body = get(f); ok(s == 200 and body[:4] == b'%PDF' and len(body) > 500_000, f'{f.rsplit("/", 1)[1]} downloads without signing in', (s, len(body)))
for l in ('ar', 'zh'):
    for z in ('A4', 'Letter'):
        f = f'/guide/pdf/Sign-Pro-User-Guide-{z}-{l}.pdf'; s, ct, body = get(f); ok(s == 200 and body[:4] == b'%PDF' and len(body) > 500_000, f'{f.rsplit("/", 1)[1]} downloads without signing in', (s, len(body)))
r = subprocess.run([sys.executable, 'tools/guide/make-content.py', '--check'], capture_output=True, text=True); ok(r.returncode == 0, 'the Arabic and Chinese guide use the console\'s own labels, all translated', r.stdout + r.stderr)
r = subprocess.run([sys.executable, 'tools/guide/make-pdf.py', '--check'], capture_output=True, text=True); ok(r.returncode == 0, 'the PDFs were made from the current guide', r.stdout + r.stderr)

with sync_playwright() as p:
    b = p.chromium.launch(executable_path='/usr/bin/google-chrome', args=['--no-sandbox'])
    pg = b.new_page(viewport={'width': 1440, 'height': 900}); errs = []; pg.on('pageerror', lambda e: errs.append(str(e)))
    pg.goto(B + '/guide/'); pg.wait_for_timeout(1200)
    ids = pg.evaluate("() => ALL.map(t => t.id)"); ok(len(ids) >= 29, 'the guide has every chapter', len(ids))
    broken = []
    for i in ids:
        pg.goto(B + '/guide/#' + i); pg.wait_for_timeout(150); pg.evaluate("() => document.querySelectorAll('img').forEach(i => i.loading = 'eager')"); pg.wait_for_timeout(250)
        broken += pg.evaluate("() => [...document.querySelectorAll('main img')].filter(i => i.complete && i.naturalWidth === 0).map(i => i.getAttribute('src'))")
        if pg.locator('main h1').count() != 1: broken.append('no title: ' + i)
    ok(not broken, 'every chapter and picture opens', broken[:5])
    ok(pg.locator('#pdfA4').get_attribute('href').endswith('A4.pdf') and pg.locator('#pdfLt').get_attribute('href').endswith('Letter.pdf'), 'Download PDF offers A4 and Letter')
    ok(pg.locator('#back').get_attribute('href') == '/', 'a link back to the console')
    pg.keyboard.press('Control+k'); pg.keyboard.type('group'); pg.wait_for_timeout(300); ok(pg.locator('.sr').count() >= 1 and 'group' in pg.locator('.sr').first.inner_text().lower(), 'the guide\'s own search finds a chapter')
    pg.keyboard.press('Escape')
    pv = b.new_page(); pv.goto(B + '/guide/print.html?size=Letter'); pv.wait_for_function('window.GUIDE_READY === true', timeout=30000)
    ok(pv.locator('section.tp').count() == len(ids) and pv.locator('.toc a').count() == len(ids), 'the print view (the PDF) has every chapter and the contents', (pv.locator('section.tp').count(), len(ids)))
    # A partner's console: its name and logo, and the PDF made in its name from the print view.
    bp = b.new_context().new_page()
    bp.route('**/api/brand', lambda r: r.fulfill(status=200, content_type='application/json', body=json.dumps({'active': True, 'company': 'Acme Vision', 'product': 'Acme Signage', 'logo': '/guide/img/mark.png?partner'})))
    bp.goto(B + '/guide/#screens'); bp.wait_for_timeout(1200)
    ok('Hipersign' not in bp.locator('main').inner_text() and bp.locator('.logo img').get_attribute('src').endswith('?partner'), 'a partner\'s console: its name and logo in the guide', bp.locator('main').inner_text()[:120])
    ok(bp.locator('#pdfA4').get_attribute('href') == 'print.html?size=A4', 'a partner\'s PDF comes from the print view, in its name')
    bp.goto(B + '/guide/print.html?size=A4'); bp.wait_for_function('window.GUIDE_READY === true', timeout=30000)
    ok('Acme Vision' in bp.locator('.cover').inner_text() and 'Hipersign' not in bp.locator('#doc').inner_text(), 'the partner\'s print view: its name on the cover, no Hipersign')
    # In Arabic and Chinese: the guide's own words, its chapters, pictures of the console in that language, right to left for Arabic, the PDFs.
    import re as _re
    for l, word in (('ar', 'الشاشات'), ('zh', '屏幕')):
        lp = b.new_context().new_page(); lerr = []; lp.on('pageerror', lambda e: lerr.append(str(e)))
        lp.goto(B + '/guide/?lang=' + l + '#screens'); lp.wait_for_timeout(1500)
        d = lp.evaluate("() => [document.documentElement.lang, document.documentElement.dir]")
        ok(d == [l, 'rtl' if l == 'ar' else 'ltr'], f'{l}: the guide opens in that language' + (', right to left' if l == 'ar' else ''), d)
        txt = lp.locator('body').inner_text(); eng = [w for w in ('Home', 'Search the guide', 'Back to Sign Pro', 'Step by step', 'Mark this page as read', 'Previous', 'Next →', 'most countries') if w in txt]
        ok(word in lp.locator('main h1').inner_text() and not eng, f'{l}: chapter text and the guide\'s own words are in that language', (lp.locator('main h1').inner_text(), eng))
        lat = [x for x in _re.findall(r'[A-Za-z][A-Za-z ]{12,}', lp.locator('main').inner_text()) if not _re.search(r'Sign Pro|Hipersign|Lumen|Downtown|Marina|Window|Menu board|Airport|Winter offers|Summer drinks|PowerPoint|Google|Raspberry|BrightSign|Fire TV', x)]
        ok(not lat, f'{l}: no English sentences left in the chapter', lat[:5])
        srcs = lp.evaluate("() => [...document.querySelectorAll('main img')].map(i => i.getAttribute('src'))")
        ok(srcs and all(f'img/{l}/' in x for x in srcs), f'{l}: the pictures show the console in that language', srcs[:3])
        broken = []
        for i in ids:
            lp.goto(B + f'/guide/?lang={l}#' + i); lp.wait_for_timeout(120); lp.evaluate("() => document.querySelectorAll('img').forEach(i => i.loading = 'eager')"); lp.wait_for_timeout(250)
            broken += lp.evaluate("() => [...document.querySelectorAll('main img')].filter(i => i.complete && i.naturalWidth === 0).map(i => i.getAttribute('src'))")
        ok(not broken, f'{l}: every chapter and picture opens', broken[:5])
        ok(lp.locator('#pdfA4').get_attribute('href').endswith(f'A4-{l}.pdf') and lp.locator('#pdfLt').get_attribute('href').endswith(f'Letter-{l}.pdf'), f'{l}: Download PDF gives the {l} PDFs')
        ok(lp.locator('#lng option').count() == 3, f'{l}: a language switch with English, Arabic and Chinese')
        lp.goto(B + f'/guide/print.html?size=A4&lang={l}'); lp.wait_for_function('window.GUIDE_READY === true', timeout=30000)
        ok(lp.locator('section.tp').count() == len(ids) and lp.evaluate("() => document.documentElement.dir") == ('rtl' if l == 'ar' else 'ltr') and 'Contents' not in lp.locator('.toc').inner_text(), f'{l}: the print view (the PDF) has every chapter, in that language')
        ok(not lerr, f'{l}: no script errors', lerr[:3]); lp.context.close()
    sw = b.new_context().new_page(); sw.goto(B + '/guide/'); sw.wait_for_timeout(1000); sw.select_option('#lng', 'zh'); sw.wait_for_timeout(1500)
    ok(sw.evaluate("() => [document.documentElement.lang, localStorage.getItem('wp-lang')]") == ['zh', 'zh'], 'the language switch changes the guide (and the console\'s language with it)'); sw.context.close()
    # The console links to it.
    pg.goto(B + '/'); pg.evaluate("() => fetch('/api/login',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({username:'admin',password:'admin'})})")
    pg.evaluate("() => { localStorage.setItem('wp.look','calm'); localStorage.setItem('wp.product','signage'); }"); pg.reload(); pg.wait_for_timeout(1500)
    want = {'signage': 'screens', 'signage/playlists': 'playlists', 'signage/schedule': 'schedule', 'signage/reports': 'reports', 'users': 'users', 'system': 'system'}
    miss = []
    for h, t in want.items():
        pg.evaluate("h => location.hash = h", h); pg.wait_for_timeout(1300)
        l = pg.locator('.pghead h1 .guidelnk'); href = l.first.get_attribute('href') if l.count() else None
        if href != '/guide/#' + t: miss.append((h, href))
    ok(not miss, 'each Sign Pro page has a Guide link to its chapter', miss)
    pg.evaluate("() => location.hash = 'signage'"); pg.wait_for_timeout(1200)
    pg.locator('button', has_text='Add screen').first.click(); pg.wait_for_timeout(500)
    ok(pg.locator('#mform h2 .guidelnk').get_attribute('href') == '/guide/#add-screen', 'the Add a screen window links to its chapter'); pg.click('#mcancel')
    ok(pg.locator('.navguide').get_attribute('href') == '/guide/', 'the menu has User guide')
    ok(pg.locator('#guideMi').get_attribute('href') == '/guide/' and not pg.locator('#guideMi').get_attribute('hidden'), 'the account menu has User guide')
    pg.click('#helpBtn'); pg.wait_for_timeout(400); ok(pg.locator('.helpguide a').count() == 4, 'Help has the guide, both PDFs and the live guide'); ok(pg.locator('.helpguide a[href="/guide/live.html"]').count() == 1, 'Help links to the live guide'); pg.click('#mcancel')
    zc = b.new_context().new_page(); zc.goto(B + '/'); zc.evaluate("() => fetch('/api/login',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({username:'admin',password:'admin'})})")
    zc.evaluate("() => { localStorage.setItem('wp.look','calm'); localStorage.setItem('wp.product','signage'); localStorage.setItem('wp-lang','ar'); }"); zc.reload(); zc.wait_for_timeout(1800)
    zc.click('#helpBtn'); zc.wait_for_timeout(400); hr = zc.evaluate("() => [...document.querySelectorAll('.helpguide a')].map(a => a.getAttribute('href'))")
    ok(any(x.endswith('A4-ar.pdf') for x in hr) and any(x.endswith('Letter-ar.pdf') for x in hr), 'an Arabic console\'s Help gives the Arabic PDFs', hr); zc.context.close()
    pg.keyboard.press('Control+k'); pg.keyboard.type('display groups', delay=20); pg.wait_for_timeout(1500)
    ok('Display groups' in pg.locator('#gsList').inner_text() and 'Guide' in pg.locator('#gsList').inner_text().title(), 'the console search lists guide chapters', pg.locator('#gsList').inner_text()[:200])
    pg.keyboard.press('Escape')
    # 26 Dec 2026: Wall Pro has its own guide (/guide/?p=wall): its links, not Sign Pro's.
    pg.evaluate("() => { localStorage.setItem('wp.product','videowall'); }"); pg.goto(B + '/#wall'); pg.reload(); pg.wait_for_timeout(1500)
    wmiss = []
    for h, t in {'wall': 'wall', 'sources': 'sources', 'layouts': 'layouts'}.items():
        pg.evaluate("h => location.hash = h", h); pg.wait_for_timeout(1300)
        l = pg.locator('.pghead h1 .guidelnk'); href = l.first.get_attribute('href') if l.count() else None
        if href not in ('/guide/?p=wall#' + t, None if h == 'wall' else '-'): wmiss.append((h, href))
    ok(not wmiss, 'the Wall Pro pages link to their Wall Pro guide chapters', wmiss)
    pg.evaluate("() => location.hash = 'system'"); pg.wait_for_timeout(1200)
    ok(pg.locator('.pghead h1 .guidelnk').count() == 0 and pg.locator('.navguide').get_attribute('href') == '/guide/?p=wall', 'Wall Pro: no Sign Pro guide links; the menu opens the Wall Pro guide')
    pg.evaluate("() => location.hash = 'sources'"); pg.wait_for_timeout(1200); pg.locator('[data-act=addsrcm]').click(); pg.wait_for_timeout(500)
    ok(pg.locator('#mform h2 .guidelnk').get_attribute('href') == '/guide/?p=wall#add-source', 'the Add source window links to its Wall Pro chapter'); pg.click('#mcancel'); pg.wait_for_timeout(300)
    if pg.locator('#mcancel').count(): pg.click('#mcancel')
    pg.click('#helpBtn'); pg.wait_for_timeout(400)
    ok(pg.evaluate("() => [...document.querySelectorAll('.helpguide a')].map(a => a.getAttribute('href'))") == ['/guide/?p=wall', '/guide/wall/live.html', '/guide/wall/pdf/Wall-Pro-User-Guide-A4.pdf', '/guide/wall/pdf/Wall-Pro-User-Guide-Letter.pdf'], 'Wall Pro Help: the Wall Pro guide, its live guide and its PDFs'); pg.click('#mcancel')
    pg.keyboard.press('Control+k'); pg.keyboard.type('quick layouts', delay=20); pg.wait_for_timeout(1500)
    ok('Quick layouts and grids' in pg.locator('#gsList').inner_text(), 'the console search lists Wall Pro guide chapters', pg.locator('#gsList').inner_text()[:200]); pg.keyboard.press('Escape')
    # The Wall Pro guide itself, in each language.
    for l in ('en', 'ar', 'zh'):
        wp = b.new_context().new_page(); werr = []; wp.on('pageerror', lambda e: werr.append(str(e)))
        wp.goto(B + f'/guide/?p=wall&lang={l}'); wp.wait_for_timeout(1500)
        wids = wp.evaluate("() => ALL.map(t => t.id)"); broken = []
        for i in wids:
            wp.goto(B + f'/guide/?p=wall&lang={l}#' + i); wp.wait_for_timeout(120); wp.evaluate("() => document.querySelectorAll('img').forEach(i => i.loading = 'eager')"); wp.wait_for_timeout(250)
            broken += wp.evaluate("() => [...document.querySelectorAll('main img')].filter(i => i.complete && i.naturalWidth === 0).map(i => i.getAttribute('src'))")
            srcs = wp.evaluate("() => [...document.querySelectorAll('main img')].map(i => i.getAttribute('src'))")
            broken += [x for x in srcs if not x.startswith('wall/img/' + ('' if l == 'en' else l + '/'))]
        ok(len(wids) >= 14 and not broken, f'Wall Pro guide ({l}): every chapter and picture opens, pictures in that language', (len(wids), broken[:4]))
        ok(wp.locator('.logo span').inner_text().startswith('Wall Pro') and wp.locator('#back').get_attribute('href') == '/#wall' and wp.locator('#pdfA4').get_attribute('href').startswith('wall/pdf/Wall-Pro-User-Guide-A4'), f'Wall Pro guide ({l}): its own name, back link and PDFs')
        if l != 'en':
            txt = wp.locator('body').inner_text(); eng = [w for w in ('Sign Pro', 'Lumen', 'Back to', 'Step by step', 'Search the guide') if w in txt]
            ok(not eng, f'Wall Pro guide ({l}): no Sign Pro or English words', eng)
        wp.goto(B + f'/guide/print.html?size=A4&lang={l}&p=wall'); wp.wait_for_function('window.GUIDE_READY === true', timeout=30000)
        ok(wp.locator('section.tp').count() == len(wids) and 'Wall Pro' in wp.locator('.cover').inner_text(), f'Wall Pro guide ({l}): the print view has every chapter and the Wall Pro cover')
        ok(not werr, f'Wall Pro guide ({l}): no script errors', werr[:3]); wp.context.close()
    for l in ('', '-ar', '-zh'):
        for z in ('A4', 'Letter'):
            f = f'/guide/wall/pdf/Wall-Pro-User-Guide-{z}{l}.pdf'; s, ct, body = get(f); ok(s == 200 and body[:4] == b'%PDF' and len(body) > 300_000, f'{f.rsplit("/", 1)[1]} downloads without signing in', (s, len(body)))
    r = subprocess.run([sys.executable, 'tools/guide/make-pdf.py', '--check', '--product', 'wall'], capture_output=True, text=True); ok(r.returncode == 0, 'the Wall Pro PDFs were made from the current guide', r.stdout + r.stderr)
    # 27 Dec 2026: Meet Pro has its own guide (/guide/?p=meet), the same way.
    pg.evaluate("() => { localStorage.setItem('wp.product','rooms'); }"); pg.goto(B + '/#room'); pg.reload(); pg.wait_for_timeout(1500)
    mmiss = []
    for h, t in {'room': 'room', 'room/settings': 'room-settings', 'room/devices': 'panels', 'room/calendar': 'calendar', 'room/idle': 'idle', 'rooms:sources': 'sources', 'rooms:layouts': 'layouts', 'rooms:displays': 'displays'}.items():
        pg.evaluate("h => location.hash = h", h); pg.wait_for_timeout(1300)
        l = pg.locator('.pghead h1 .guidelnk'); href = l.first.get_attribute('href') if l.count() else None
        if href != '/guide/?p=meet#' + t: mmiss.append((h, href))
    ok(not mmiss, 'the Meet Pro pages link to their Meet Pro guide chapters', mmiss)
    ok(pg.locator('.navguide').get_attribute('href') == '/guide/?p=meet', 'Meet Pro: the menu opens the Meet Pro guide')
    pg.evaluate("() => location.hash = 'room/devices'"); pg.wait_for_timeout(1300); pg.locator('[data-act=panelpair]').click(); pg.wait_for_timeout(500)
    ok(pg.locator('#mform h2 .guidelnk').get_attribute('href') == '/guide/?p=meet#panels', 'the Pair a touch panel window links to its Meet Pro chapter'); pg.click('#mcancel'); pg.wait_for_timeout(300)
    pg.click('#helpBtn'); pg.wait_for_timeout(400)
    ok(pg.evaluate("() => [...document.querySelectorAll('.helpguide a')].map(a => a.getAttribute('href'))") == ['/guide/?p=meet', '/guide/meet/live.html', '/guide/meet/pdf/Meet-Pro-User-Guide-A4.pdf', '/guide/meet/pdf/Meet-Pro-User-Guide-Letter.pdf'], 'Meet Pro Help: the Meet Pro guide, its live guide and its PDFs')
    pg.keyboard.press('Escape'); pg.keyboard.press('Control+k'); pg.keyboard.type('whiteboard', delay=20); pg.wait_for_timeout(1500)
    ok('Draw and whiteboard' in pg.locator('#gsList').inner_text(), 'the console search lists Meet Pro guide chapters', pg.locator('#gsList').inner_text()[:200]); pg.keyboard.press('Escape')
    for l in ('en', 'ar', 'zh'):
        wp = b.new_context().new_page(); werr = []; wp.on('pageerror', lambda e: werr.append(str(e)))
        wp.goto(B + f'/guide/?p=meet&lang={l}'); wp.wait_for_timeout(1500)
        wids = wp.evaluate("() => ALL.map(t => t.id)"); broken = []
        for i in wids:
            wp.goto(B + f'/guide/?p=meet&lang={l}#' + i); wp.wait_for_timeout(120); wp.evaluate("() => document.querySelectorAll('img').forEach(i => i.loading = 'eager')"); wp.wait_for_timeout(250)
            broken += wp.evaluate("() => [...document.querySelectorAll('main img')].filter(i => i.complete && i.naturalWidth === 0).map(i => i.getAttribute('src'))")
            srcs = wp.evaluate("() => [...document.querySelectorAll('main img')].map(i => i.getAttribute('src'))")
            broken += [x for x in srcs if not x.startswith('meet/img/' + ('' if l == 'en' else l + '/'))]
        ok(len(wids) >= 20 and not broken, f'Meet Pro guide ({l}): every chapter and picture opens, pictures in that language', (len(wids), broken[:4]))
        ok(wp.locator('.logo span').inner_text().startswith('Meet Pro') and wp.locator('#back').get_attribute('href') == '/#room' and wp.locator('#pdfA4').get_attribute('href').startswith('meet/pdf/Meet-Pro-User-Guide-A4'), f'Meet Pro guide ({l}): its own name, back link and PDFs')
        if l != 'en':
            txt = wp.locator('body').inner_text(); eng = [w for w in ('Sign Pro', 'Wall Pro user', 'Back to', 'Step by step', 'Search the guide') if w in txt]
            ok(not eng, f'Meet Pro guide ({l}): no other product\'s or English words', eng)
        wp.goto(B + f'/guide/print.html?size=A4&lang={l}&p=meet'); wp.wait_for_function('window.GUIDE_READY === true', timeout=30000)
        ok(wp.locator('section.tp').count() == len(wids) and 'Meet Pro' in wp.locator('.cover').inner_text(), f'Meet Pro guide ({l}): the print view has every chapter and the Meet Pro cover')
        ok(not werr, f'Meet Pro guide ({l}): no script errors', werr[:3]); wp.context.close()
    for l in ('', '-ar', '-zh'):
        for z in ('A4', 'Letter'):
            f = f'/guide/meet/pdf/Meet-Pro-User-Guide-{z}{l}.pdf'; s, ct, body = get(f); ok(s == 200 and body[:4] == b'%PDF' and len(body) > 300_000, f'{f.rsplit("/", 1)[1]} downloads without signing in', (s, len(body)))
    r = subprocess.run([sys.executable, 'tools/guide/make-pdf.py', '--check', '--product', 'meet'], capture_output=True, text=True); ok(r.returncode == 0, 'the Meet Pro PDFs were made from the current guide', r.stdout + r.stderr)
    # 27 Dec 2026: Book Pro has its own guide (/guide/?p=book), the same way.
    pg.evaluate("() => { localStorage.setItem('wp.product','booking'); }"); pg.goto(B + '/#booking'); pg.reload(); pg.wait_for_timeout(1500)
    bmiss = []
    for h, t in {'booking': 'rooms', 'booking/calendars': 'calendars', 'booking/signage': 'door-signage', 'booking:media': 'media', 'booking/reports': 'reports'}.items():
        pg.evaluate("h => location.hash = h", h); pg.wait_for_timeout(1300)
        l = pg.locator('.pghead h1 .guidelnk'); href = l.first.get_attribute('href') if l.count() else None
        if href != '/guide/?p=book#' + t: bmiss.append((h, href))
    ok(not bmiss, 'the Book Pro pages link to their Book Pro guide chapters', bmiss)
    ok(pg.locator('.navguide').get_attribute('href') == '/guide/?p=book', 'Book Pro: the menu opens the Book Pro guide')
    pg.evaluate("() => location.hash = 'booking'"); pg.wait_for_timeout(1300); pg.locator('[data-rb=add]').click(); pg.wait_for_timeout(500)
    ok(pg.locator('#mform h2 .guidelnk').get_attribute('href') == '/guide/?p=book#add-room', 'the Add a room window links to its Book Pro chapter'); pg.click('#mcancel'); pg.wait_for_timeout(300)
    pg.click('#helpBtn'); pg.wait_for_timeout(400)
    ok(pg.evaluate("() => [...document.querySelectorAll('.helpguide a')].map(a => a.getAttribute('href'))") == ['/guide/?p=book', '/guide/book/live.html', '/guide/book/pdf/Book-Pro-User-Guide-A4.pdf', '/guide/book/pdf/Book-Pro-User-Guide-Letter.pdf'], 'Book Pro Help: the Book Pro guide, its live guide and its PDFs')
    pg.keyboard.press('Escape'); pg.keyboard.press('Control+k'); pg.keyboard.type('check-in', delay=20); pg.wait_for_timeout(1500)
    ok('Check-in and no-shows' in pg.locator('#gsList').inner_text(), 'the console search lists Book Pro guide chapters', pg.locator('#gsList').inner_text()[:200]); pg.keyboard.press('Escape')
    for l in ('en', 'ar', 'zh'):
        wp = b.new_context().new_page(); werr = []; wp.on('pageerror', lambda e: werr.append(str(e)))
        wp.goto(B + f'/guide/?p=book&lang={l}'); wp.wait_for_timeout(1500)
        wids = wp.evaluate("() => ALL.map(t => t.id)"); broken = []
        for i in wids:
            wp.goto(B + f'/guide/?p=book&lang={l}#' + i); wp.wait_for_timeout(120); wp.evaluate("() => document.querySelectorAll('img').forEach(i => i.loading = 'eager')"); wp.wait_for_timeout(250)
            broken += wp.evaluate("() => [...document.querySelectorAll('main img')].filter(i => i.complete && i.naturalWidth === 0).map(i => i.getAttribute('src'))")
            srcs = wp.evaluate("() => [...document.querySelectorAll('main img')].map(i => i.getAttribute('src'))")
            broken += [x for x in srcs if not x.startswith('book/img/' + ('' if l == 'en' else l + '/'))]
        ok(len(wids) >= 20 and not broken, f'Book Pro guide ({l}): every chapter and picture opens, pictures in that language', (len(wids), broken[:4]))
        ok(wp.locator('.logo span').inner_text().startswith('Book Pro') and wp.locator('#back').get_attribute('href') == '/#booking' and wp.locator('#pdfA4').get_attribute('href').startswith('book/pdf/Book-Pro-User-Guide-A4'), f'Book Pro guide ({l}): its own name, back link and PDFs')
        if l != 'en':
            txt = wp.locator('body').inner_text(); eng = [w for w in ('Sign Pro', 'Wall Pro user', 'Back to', 'Step by step', 'Search the guide') if w in txt]
            ok(not eng, f'Book Pro guide ({l}): no other product\'s or English words', eng)
        wp.goto(B + f'/guide/print.html?size=A4&lang={l}&p=book'); wp.wait_for_function('window.GUIDE_READY === true', timeout=30000)
        ok(wp.locator('section.tp').count() == len(wids) and 'Book Pro' in wp.locator('.cover').inner_text(), f'Book Pro guide ({l}): the print view has every chapter and the Book Pro cover')
        ok(not werr, f'Book Pro guide ({l}): no script errors', werr[:3]); wp.context.close()
    for l in ('', '-ar', '-zh'):
        for z in ('A4', 'Letter'):
            f = f'/guide/book/pdf/Book-Pro-User-Guide-{z}{l}.pdf'; s, ct, body = get(f); ok(s == 200 and body[:4] == b'%PDF' and len(body) > 300_000, f'{f.rsplit("/", 1)[1]} downloads without signing in', (s, len(body)))
    r = subprocess.run([sys.executable, 'tools/guide/make-pdf.py', '--check', '--product', 'book'], capture_output=True, text=True); ok(r.returncode == 0, 'the Book Pro PDFs were made from the current guide', r.stdout + r.stderr)
    # 28 Dec 2026: Queue Pro has its own guide (/guide/?p=queue), the same way.
    pg.evaluate("() => { localStorage.setItem('wp.product','queue'); }"); pg.goto(B + '/#queue'); pg.reload(); pg.wait_for_timeout(1500)
    ok(pg.locator('.navguide').get_attribute('href') == '/guide/?p=queue', 'Queue Pro: the menu opens the Queue Pro guide')
    qf = pg.frame_locator('iframe.qpro'); pg.evaluate("() => location.hash = 'queue/counter'"); pg.wait_for_timeout(2500)
    ok((qf.locator('#nav a[href^="/guide/?p=queue"]').get_attribute('href') or '').endswith('#counter'), 'Queue Pro\'s own Guide link opens the chapter of the page')
    pg.click('#helpBtn'); pg.wait_for_timeout(400)
    ok(pg.evaluate("() => [...document.querySelectorAll('.helpguide a')].map(a => a.getAttribute('href'))") == ['/guide/?p=queue', '/guide/queue/live.html', '/guide/queue/pdf/Queue-Pro-User-Guide-A4.pdf', '/guide/queue/pdf/Queue-Pro-User-Guide-Letter.pdf'], 'Queue Pro Help: the Queue Pro guide and its PDFs')
    pg.keyboard.press('Escape'); pg.keyboard.press('Control+k'); pg.keyboard.type('kiosk', delay=20); pg.wait_for_timeout(1500)
    ok('The ticket kiosk' in pg.locator('#gsList').inner_text(), 'the console search lists Queue Pro guide chapters', pg.locator('#gsList').inner_text()[:200]); pg.keyboard.press('Escape')
    for l in ('en', 'ar', 'zh'):
        wp = b.new_context().new_page(); werr = []; wp.on('pageerror', lambda e: werr.append(str(e)))
        wp.goto(B + f'/guide/?p=queue&lang={l}'); wp.wait_for_timeout(1500)
        wids = wp.evaluate("() => ALL.map(t => t.id)"); broken = []
        for i in wids:
            wp.goto(B + f'/guide/?p=queue&lang={l}#' + i); wp.wait_for_timeout(120); wp.evaluate("() => document.querySelectorAll('img').forEach(i => i.loading = 'eager')"); wp.wait_for_timeout(250)
            broken += wp.evaluate("() => [...document.querySelectorAll('main img')].filter(i => i.complete && i.naturalWidth === 0).map(i => i.getAttribute('src'))")
            srcs = wp.evaluate("() => [...document.querySelectorAll('main img')].map(i => i.getAttribute('src'))")
            broken += [x for x in srcs if not x.startswith('queue/img/' + ('' if l == 'en' else l + '/'))]
        ok(len(wids) >= 20 and not broken, f'Queue Pro guide ({l}): every chapter and picture opens, pictures in that language', (len(wids), broken[:4]))
        ok(wp.locator('.logo span').inner_text().startswith('Queue Pro') and wp.locator('#back').get_attribute('href') == '/#queue' and wp.locator('#pdfA4').get_attribute('href').startswith('queue/pdf/Queue-Pro-User-Guide-A4'), f'Queue Pro guide ({l}): its own name, back link and PDFs')
        if l != 'en':
            txt = wp.locator('body').inner_text(); eng = [w for w in ('Sign Pro', 'Wall Pro user', 'Back to', 'Step by step', 'Search the guide') if w in txt]
            ok(not eng, f'Queue Pro guide ({l}): no other product\'s or English words', eng)
        wp.goto(B + f'/guide/print.html?size=A4&lang={l}&p=queue'); wp.wait_for_function('window.GUIDE_READY === true', timeout=30000)
        ok(wp.locator('section.tp').count() == len(wids) and 'Queue Pro' in wp.locator('.cover').inner_text(), f'Queue Pro guide ({l}): the print view has every chapter and the Queue Pro cover')
        ok(not werr, f'Queue Pro guide ({l}): no script errors', werr[:3]); wp.context.close()
    for l in ('', '-ar', '-zh'):
        for z in ('A4', 'Letter'):
            f = f'/guide/queue/pdf/Queue-Pro-User-Guide-{z}{l}.pdf'; s, ct, body = get(f); ok(s == 200 and body[:4] == b'%PDF' and len(body) > 300_000, f'{f.rsplit("/", 1)[1]} downloads without signing in', (s, len(body)))
    r = subprocess.run([sys.executable, 'tools/guide/make-pdf.py', '--check', '--product', 'queue'], capture_output=True, text=True); ok(r.returncode == 0, 'the Queue Pro PDFs were made from the current guide', r.stdout + r.stderr)
    # 28 Dec 2026: Way Pro has its own guide (/guide/?p=way), the same way.
    pg.evaluate("() => { localStorage.setItem('wp.product','wayfinding'); }"); pg.goto(B + '/#way'); pg.reload(); pg.wait_for_timeout(1500)
    ok(pg.locator('.navguide').get_attribute('href') == '/guide/?p=way', 'Way Pro: the menu opens the Way Pro guide')
    wf = pg.frame_locator('iframe.wayfr'); pg.wait_for_timeout(2500)
    with pg.expect_popup() as pop: wf.locator('[data-guide]').click()
    ok('/guide/?p=way' in pop.value.url and pop.value.url.endswith('#venues'), 'Way Pro\'s own Guide button opens the chapter of the page', pop.value.url); pop.value.close()
    pg.click('#helpBtn'); pg.wait_for_timeout(400)
    ok(pg.evaluate("() => [...document.querySelectorAll('.helpguide a')].map(a => a.getAttribute('href'))") == ['/guide/?p=way', '/guide/way/live.html', '/guide/way/pdf/Way-Pro-User-Guide-A4.pdf', '/guide/way/pdf/Way-Pro-User-Guide-Letter.pdf'], 'Way Pro Help: the Way Pro guide and its PDFs')
    pg.keyboard.press('Escape'); pg.keyboard.press('Control+k'); pg.keyboard.type('evacuation', delay=20); pg.wait_for_timeout(1500)
    ok('Live control and evacuation' in pg.locator('#gsList').inner_text(), 'the console search lists Way Pro guide chapters', pg.locator('#gsList').inner_text()[:200]); pg.keyboard.press('Escape')
    for l in ('en', 'ar', 'zh'):
        wp = b.new_context().new_page(); werr = []; wp.on('pageerror', lambda e: werr.append(str(e)))
        wp.goto(B + f'/guide/?p=way&lang={l}'); wp.wait_for_timeout(1500)
        wids = wp.evaluate("() => ALL.map(t => t.id)"); broken = []
        for i in wids:
            wp.goto(B + f'/guide/?p=way&lang={l}#' + i); wp.wait_for_timeout(120); wp.evaluate("() => document.querySelectorAll('img').forEach(i => i.loading = 'eager')"); wp.wait_for_timeout(250)
            broken += wp.evaluate("() => [...document.querySelectorAll('main img')].filter(i => i.complete && i.naturalWidth === 0).map(i => i.getAttribute('src'))")
            srcs = wp.evaluate("() => [...document.querySelectorAll('main img')].map(i => i.getAttribute('src'))")
            broken += [x for x in srcs if not x.startswith('way/img/' + ('' if l == 'en' else l + '/'))]
        ok(len(wids) >= 20 and not broken, f'Way Pro guide ({l}): every chapter and picture opens, pictures in that language', (len(wids), broken[:4]))
        ok(wp.locator('.logo span').inner_text().startswith('Way Pro') and wp.locator('#back').get_attribute('href') == '/#way' and wp.locator('#pdfA4').get_attribute('href').startswith('way/pdf/Way-Pro-User-Guide-A4'), f'Way Pro guide ({l}): its own name, back link and PDFs')
        if l != 'en':
            txt = wp.locator('body').inner_text(); eng = [w for w in ('Sign Pro', 'Wall Pro user', 'Back to', 'Step by step', 'Search the guide') if w in txt]
            ok(not eng, f'Way Pro guide ({l}): no other product\'s or English words', eng)
        wp.goto(B + f'/guide/print.html?size=A4&lang={l}&p=way'); wp.wait_for_function('window.GUIDE_READY === true', timeout=30000)
        ok(wp.locator('section.tp').count() == len(wids) and 'Way Pro' in wp.locator('.cover').inner_text(), f'Way Pro guide ({l}): the print view has every chapter and the Way Pro cover')
        ok(not werr, f'Way Pro guide ({l}): no script errors', werr[:3]); wp.context.close()
    for l in ('', '-ar', '-zh'):
        for z in ('A4', 'Letter'):
            f = f'/guide/way/pdf/Way-Pro-User-Guide-{z}{l}.pdf'; s, ct, body = get(f); ok(s == 200 and body[:4] == b'%PDF' and len(body) > 300_000, f'{f.rsplit("/", 1)[1]} downloads without signing in', (s, len(body)))
    r = subprocess.run([sys.executable, 'tools/guide/make-pdf.py', '--check', '--product', 'way'], capture_output=True, text=True); ok(r.returncode == 0, 'the Way Pro PDFs were made from the current guide', r.stdout + r.stderr)
    # 28 Dec 2026: Net Pro (a program of its own) has its guide here too (/guide/?p=net), and a copy inside Net Pro
    # (tools/guide/net/export-to-netpro.py). Its live guide runs only inside Net Pro: here it says so.
    for l in ('en', 'ar', 'zh'):
        wp = b.new_context().new_page(); werr = []; wp.on('pageerror', lambda e: werr.append(str(e)))
        wp.goto(B + f'/guide/?p=net&lang={l}'); wp.wait_for_timeout(1500)
        nids = wp.evaluate("() => ALL.map(t => t.id)"); broken = []
        for i in nids:
            wp.goto(B + f'/guide/?p=net&lang={l}#' + i); wp.wait_for_timeout(120); wp.evaluate("() => document.querySelectorAll('img').forEach(i => i.loading = 'eager')"); wp.wait_for_timeout(250)
            broken += wp.evaluate("() => [...document.querySelectorAll('main img')].filter(i => i.complete && i.naturalWidth === 0).map(i => i.getAttribute('src'))")
            srcs = wp.evaluate("() => [...document.querySelectorAll('main img')].map(i => i.getAttribute('src'))")
            broken += [x for x in srcs if not x.startswith('net/img/' + ('' if l == 'en' else l + '/'))]
        ok(len(nids) >= 30 and not broken, f'Net Pro guide ({l}): every chapter and picture opens, pictures in that language', (len(nids), broken[:4]))
        ok(wp.locator('.logo span').inner_text().startswith('Net Pro') and wp.locator('#pdfA4').get_attribute('href').startswith('net/pdf/Net-Pro-User-Guide-A4'), f'Net Pro guide ({l}): its own name and PDFs')
        if l != 'en':
            txt = wp.locator('body').inner_text(); eng = [w for w in ('Sign Pro', 'Way Pro', 'Back to', 'Step by step', 'Search the guide') if w in txt]
            ok(not eng, f'Net Pro guide ({l}): no other product\'s or English words', eng)
        wp.goto(B + f'/guide/print.html?size=A4&lang={l}&p=net'); wp.wait_for_function('window.GUIDE_READY === true', timeout=30000)
        ok(wp.locator('section.tp').count() == len(nids) and 'Net Pro' in wp.locator('.cover').inner_text(), f'Net Pro guide ({l}): the print view has every chapter and the Net Pro cover')
        wp.goto(B + f'/guide/net/live.html?lang={l}'); wp.wait_for_timeout(2500)
        ok(wp.locator('#gate').is_visible() and 'Net Pro' in wp.locator('#gT').inner_text(), f'Net Pro live guide ({l}): on this server it says it runs inside Net Pro', wp.locator('#gT').inner_text())
        ok(not werr, f'Net Pro guide ({l}): no script errors', werr[:3]); wp.context.close()
    r = subprocess.run([sys.executable, 'tools/guide/make-pdf.py', '--check', '--product', 'net'], capture_output=True, text=True); ok(r.returncode == 0, 'the Net Pro PDFs were made from the current guide', r.stdout + r.stderr)
    ok(not errs, 'no script errors', errs)
    b.close()
print('ALL OK' if not fails else f'FAILED {len(fails)}'); sys.exit(1 if fails else 0)
