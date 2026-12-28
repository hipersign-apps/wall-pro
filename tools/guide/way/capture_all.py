# 28 Dec 2026: takes the pictures of the Way Pro user guide (console/guide/way/) from the demo venue made by seed.py
# ("Lumen Mall", one of Way Pro's ready-made sample buildings, with two kiosks and a fortnight of invented visits). The
# manager pages are Way Pro's own pages (/way, the same pages the console shows); the visitor pictures are the real kiosk
# page, opened as a paired kiosk, and the real phone map. Each picture records where its numbered call-outs are
# (meta.json); a call-out that no longer finds its button fails the check.
# Usage (from capture.sh): GUIDE_PRODUCT=way GUIDE_LANG=en python3 tools/guide/way/capture_all.py [picture names]
import sys, os, json
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
sys.path.insert(0, os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'book'))
import cap
from cap import *
from shots import SCRUB, S, clip_shot, page_shot, tall_shot, api
K = json.load(open(os.path.join(WORK, 'way-keys.json'))); V = K['venue']
GL = ['--no-sandbox', '--use-gl=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist']
WAIT3D = 6500   # the 3D map needs a moment to draw
def wgo(pg, h, wait=2600):
    pg.set_viewport_size({'width': 1440, 'height': 900})   # a window picture before may have made it taller
    pg.goto(B + '/way#' + (f'v-{V}-{h}' if h in ('map', 'places', 'list', 'tours', 'kiosks', 'look', 'insights', 'versions') else h)); pg.reload(); pg.wait_for_timeout(wait); pg.mouse.move(2, 2)
def wtall(pg, name, sels, h=1400):   # as tall as the page, so nothing is cut and no empty space is left below
    h = pg.evaluate("() => { const m = document.querySelector('main.page, main, .split'); return m ? Math.ceil(m.getBoundingClientRect().top + m.scrollHeight + 24) : 0 }") or h
    pg.set_viewport_size({'width': 1440, 'height': max(900, min(h, 2600))}); pg.wait_for_timeout(700); S(pg); shot(pg, name, sels); pg.set_viewport_size({'width': 1440, 'height': 900})
def dlg_shot(pg, name, sels, sel='#dlg .card, #dlg > div > div, #dlg > *'):
    S(pg); pg.add_style_tag(content='#dlg::before,#dlg .back,#dlg>.bg{background:#eef1f8!important}'); pg.wait_for_timeout(200)
    box = pg.evaluate("""() => { const d = document.querySelector('#dlg'); let best = null, a = 0;
      for (const e of d.querySelectorAll('*')) { const r = e.getBoundingClientRect(); if (r.width < 1300 && r.width * r.height > a && getComputedStyle(e).position !== 'fixed') { a = r.width * r.height; best = e; } }
      if (!best) return null; const r = best.getBoundingClientRect(); return { x: r.x, y: r.y, width: r.width, height: Math.max(r.height, best.scrollHeight) }; }""")
    if box and box['height'] + 80 > pg.viewport_size['height']:
        pg.set_viewport_size({'width': 1440, 'height': int(box['height'] + 160)}); pg.wait_for_timeout(500); return dlg_shot(pg, name, sels, sel)
    clip_shot(pg, name, Box(box['x'], box['y'], box['width'], box['height']) if box else pg.locator('#dlg'), sels, pad=14)
from shots import Box
def kiosk_lang(q):   # a visitor touches their language: a kiosk always starts in the venue's first language
    if LANG != 'en': q.click(f'[data-l={LANG}]'); q.wait_for_timeout(1500)
def kiosk_page(b, at, w, h, scale, lang=None, phone=False):
    ctx = b.new_context(viewport={'width': w, 'height': h}, device_scale_factor=scale); q = ctx.new_page(); q.set_default_timeout(8000); q.errs = []
    q.on('pageerror', lambda e: q.errs.append(str(e)))
    k = K['kiosks'][at]; nid = 'g' + at
    if phone: q.goto(B + f"/way/m/{K['token']}?l={lang or LANG}&f={at}&t=cinema")
    else:
        q.goto(B + f'/way/kiosk?id={nid}'); q.evaluate("([n, k]) => localStorage.setItem('way.k.' + n + '.key', k)", [nid, k['key']])
        q.goto(B + f'/way/kiosk?id={nid}&l={lang or LANG}')
    q.wait_for_timeout(WAIT3D); return ctx, q
only = sys.argv[1:]
def want(n): return not only or n in only
with sync_playwright() as p:
    b = p.chromium.launch(executable_path='/usr/bin/google-chrome', args=GL)
    ctx = b.new_context(viewport={'width': 1440, 'height': 900}); pg = ctx.new_page(); pg.set_default_timeout(8000); pg.errs = []; pg.on('pageerror', lambda e: pg.errs.append(str(e)))
    pg.goto(B + '/'); pg.evaluate("pw => fetch('/api/login',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({username:'admin',password:pw})})", PW)
    pg.evaluate(f"() => {{ localStorage.setItem('wp.look','calm'); localStorage.setItem('wp-lang','{LANG}'); localStorage.setItem('wp.product','wayfinding'); }}"); pg.reload(); pg.wait_for_timeout(1500)
    # ---- what visitors see (first, so the kiosks show online on the Kiosks page) ----
    if want('kiosk-idle'):
        c, q = kiosk_page(b, 'k1', 1080, 1920, 0.5); S(q); shot(q, 'kiosk-idle', [('Touch anywhere', 'h1, #box h1'), ('Floors', 'button.lb.fl >> nth=1'), ('Today\'s offers', '.attract .offer')]); c.close()
    if want('kiosk-home'):
        c, q = kiosk_page(b, 'k1', 1080, 1920, 0.5); q.mouse.click(540, 900); q.wait_for_timeout(3000); kiosk_lang(q); S(q)
        shot(q, 'kiosk-home', [('Search', 'input'), ('Nearest to you', '[data-g=wc]'), ('Today\'s offers', '.row[data-g] >> nth=0'), ('Tours', '[data-tour] >> nth=0'), ('Categories', '[data-c=shop]'),
            ('Languages', '[data-l=en]'), ('Larger text, step-free', '[data-a=big]'), ('Floors', '[data-f="1"]'), ('2D or 3D, turn, zoom', '[data-m="3"]')]); c.close()
    if want('kiosk-route'):
        c, q = kiosk_page(b, 'k1', 1080, 1920, 0.5); q.mouse.click(540, 900); q.wait_for_timeout(2500); kiosk_lang(q); q.click('[data-p=cinema]'); q.wait_for_timeout(2500); q.click('[data-a=go]'); q.wait_for_timeout(WAIT3D); S(q)
        shot(q, 'kiosk-route', [('The route on the map', 'button.lb.nx'), ('Walk the route', '[data-a=walk]'), ('Read aloud', '[data-a=hear]'), ('Step-free route', '.sec[data-a=free]'), ('The steps', '[data-s="0"]'), ('Start over', '[data-a=home]')]); c.close()
    if want('phone'):
        c, q = kiosk_page(b, 'k1', 400, 860, 1.5, phone=True); S(q); shot(q, 'phone', [('The route', 'button.lb.nx'), ('Walk the route', '[data-a=walk]'), ('Step-free route', '.sec[data-a=free]'), ('Language and access', '[data-l]')]); c.close()
    if want('console'):
        pg.goto(B + '/#way'); pg.wait_for_timeout(5000); pg.mouse.move(2, 2)
        page_shot(pg, 'console', [('Product switcher', '.prodsw'), ('Status', '#stats'), ('Help', '#helpBtn'), ('Search', '#gsBtn'), ('Language', '#langSel'), ('Your account', '.userchip'), ('Way Pro', '#view iframe.wayfr')])
    if want('signin'):
        c2 = b.new_context(viewport={'width': 1440, 'height': 900}); q = c2.new_page()
        q.goto(B + '/'); q.evaluate(f"() => localStorage.setItem('wp-lang','{LANG}')"); q.reload(); q.wait_for_timeout(1500)
        S(q); clip_shot(q, 'signin', q.locator('#loginForm'), [('User', '#lu'), ('Password', '#lp'), ('Sign in', '#lbtn'), ('Forgot password?', '#forgotLink')], pad=40); c2.close()
    if want('venues'):
        wgo(pg, 'venues'); page_shot(pg, 'venues', [('Venues, kiosk screens, settings', '[data-hm=venues]'), ('New venue', '[data-new]'), ('A venue', '.vcard[data-v]'), ('Guide and language', 'select.lang')])
    if want('new-venue'):
        wgo(pg, 'venues'); pg.click('[data-new]'); pg.wait_for_timeout(1000)
        dlg_shot(pg, 'new-venue', [('Empty floor', '[data-s="-1"]'), ('From a venue file', 'label.vcard'), ('A ready-made building', '[data-s="0"]')])
    if want('map'):
        wgo(pg, 'map', 3500); page_shot(pg, 'map', [('Drawing tools', '[data-tool=select]'), ('Floors', '[data-fl="1"]'), ('Add a floor', '[data-a=addfloor]'), ('Checks', '[data-a=checks]'), ('Snap, fit, 3D beside', '[data-a=v3]'),
            ('The floor', '[data-f=code]'), ('Floor plan under the map', '.insp label.btn'), ('Undo, redo, saved', '[data-undo="-1"]'), ('Live control, preview, publish', '[data-pub]')])
    if want('map-room'):
        wgo(pg, 'places'); pg.click('[data-p=volt]'); pg.wait_for_timeout(500); pg.click('[data-sm]'); pg.wait_for_timeout(2500); pg.mouse.move(2, 2)
        page_shot(pg, 'map-room', [('Which place is this?', '[data-u=place]'), ('Category', '[data-u=cat]'), ('Edit this place', '[data-goplace]'), ('What it looks like inside', '[data-u=kind]'),
            ('A way out', '[data-u=exit]'), ('Door', '[data-a=autodoor]'), ('Straighten, turn, duplicate, delete', '[data-a=square]')])
    if want('map-route'):
        wgo(pg, 'map', 3000); pg.click('[data-tool=route]'); pg.wait_for_timeout(800)
        try: pg.select_option('[data-r=to]', 'p:cinema')
        except Exception:
            v = pg.evaluate("() => [...document.querySelectorAll('[data-r=to] option')].find(o => /Cinema|سينما|影院/.test(o.textContent))?.value"); pg.select_option('[data-r=to]', v)
        pg.wait_for_timeout(1500); pg.click('[data-a=v3]'); pg.wait_for_timeout(4000); pg.mouse.move(2, 2)
        page_shot(pg, 'map-route', [('Test a route', '[data-tool=route]'), ('From', '[data-r=from]'), ('To', '[data-r=to]'), ('Step-free', '[data-r=sf]'), ('3D beside', '[data-a=v3]')])
    if want('places'):
        wgo(pg, 'places'); pg.click('[data-p=volt]'); pg.wait_for_timeout(800)
        wtall(pg, 'places', [('Search', '#pq'), ('New place', '[data-np]'), ('Categories', '[data-cats]'), ('CSV', '[data-csv]'), ('A place', '[data-p=volt]'), ('Name in each language', '[data-ml=name] >> nth=0'), ('Category', '[data-pf=cat]'),
            ('Search words', '[data-pf=kw]'), ('Everyday, featured, hidden', '[data-pf=minor]'), ('Description', '[data-ml=desc] >> nth=0'), ('Hours, phone, number', '[data-pf=hours]'), ('Picture', 'label.btn:has(input[type=file])'), ('People here', '[data-aq]')], h=1250)
    if want('categories'):
        wgo(pg, 'places'); pg.click('[data-cats]'); pg.wait_for_timeout(1000)
        page_shot(pg, 'categories', [('Colour', '.split .r label:has(input[type=color]) >> nth=0'), ('Name in each language', '.split .r [data-ml=cat] >> nth=0'), ('Icon', '.split .r button.on[data-ic] >> nth=0'), ('Delete', 'button.bad >> nth=0')])
    if want('list'):
        wgo(pg, 'list'); wtall(pg, 'list', [('Heading on the kiosk', '[data-ml] >> nth=0'), ('When', '[data-k=when] >> nth=0'), ('Leads to', '[data-k=place] >> nth=0'), ('Text', '[data-k=when] >> nth=0 >> xpath=ancestor::*[contains(@class,"card")][1]//input[@dir="auto"][1]'),
            ('Show from, until', '[data-k=from] >> nth=0'), ('New line', 'main [data-n]'), ('From another system', '[data-nf]')], h=2000)
    if want('tours'):
        wgo(pg, 'tours'); page_shot(pg, 'tours', [('New tour', '[data-n]'), ('A tour', '[data-i="0"] [data-ml=name] >> nth=0'), ('Stops', '[data-i="0"] [data-st] >> nth=0'), ('Move, remove a stop', '[data-i="0"] [data-xs] >> nth=0'), ('Add a stop', '[data-i="0"] [data-as]')])
    if want('publish'):
        wgo(pg, 'map'); pg.click('[data-pub]'); pg.wait_for_timeout(1000); pg.fill('#pbN', {'en': 'Weekend offers', 'ar': 'عروض نهاية الأسبوع', 'zh': '周末优惠'}[LANG])
        dlg_shot(pg, 'publish', [('Note', '#pbN'), ('Publish', '#dlg [data-1]')])
    if want('preview'):
        def langs_first(l):   # the draft only: Preview shows the kiosk starting in the picture's language
            v = json.loads(api(pg, 'GET', f'/api/way/venues/{V}'))['venue']; v['langs'] = [l] + [x for x in v['langs'] if x != l]; api(pg, 'PUT', f'/api/way/venues/{V}', v)
        if LANG != 'en': langs_first(LANG)
        wgo(pg, 'map'); pg.click('[data-prev]'); pg.wait_for_timeout(WAIT3D); S(pg)
        pg.mouse.move(2, 2); shot(pg, 'preview', [('Screen shape', '.pv [data-sh=full]'), ('Close', '.pv [data-c]'), ('The kiosk as visitors see it', '.pv h1')])
        pg.keyboard.press('Escape')
        if LANG != 'en': langs_first('en')
    if want('control'):
        wgo(pg, 'map'); pg.click('[data-control]'); pg.wait_for_timeout(1000)
        pg.check('[data-cl] >> nth=2'); pg.wait_for_timeout(300)
        dlg_shot(pg, 'control', [('Start evacuation', '[data-ev]'), ('Notice on the kiosks', '[data-ml=notice] >> nth=0'), ('Closed lifts, stairs, escalators', '[data-cl] >> nth=0'), ('Closed from, until', '[data-fr] >> nth=2'), ('Places closed today', '[data-sp] >> nth=0'), ('Apply now', '#dlg [data-1]')])
    if want('kiosks'):
        for at, k in K['kiosks'].items():   # the kiosks were just on: say so
            c, q = kiosk_page(b, at, 540, 960, 1); q.wait_for_timeout(1500); c.close()
        wgo(pg, 'kiosks'); page_shot(pg, 'kiosks', [('Pair a screen', '[data-pair]'), ('A kiosk screen', '[data-ke] >> nth=0'), ('Edit, reload, remove', '[data-kr] >> nth=0'), ('Positions on the map', '[data-kp] >> nth=0'), ('Print QR stickers', '[data-stk]'), ('Add on the map', '[data-tomap]')])
    if want('pair'):
        wgo(pg, 'kiosks'); pg.click('[data-pair]'); pg.wait_for_timeout(1000)
        dlg_shot(pg, 'pair', [('Address to open on the kiosk', '#dlg input[readonly]'), ('Six-digit code', '#kC'), ('Name', '#kN'), ('Venue', '#kV'), ('Where it stands', '#kP'), ('Pair', '#dlg [data-1]')])
    if want('stickers'):
        wgo(pg, 'kiosks'); pg.click('[data-stk]'); pg.wait_for_timeout(1500)
        dlg_shot(pg, 'stickers', [('Print', '#prn'), ('A sticker', '#dlg .stk > div >> nth=0')])
    if want('look'):
        wgo(pg, 'look'); wtall(pg, 'look', [('Languages', '[data-lg=en]'), ('Name of the venue', 'main [data-ml=name] >> nth=0'), ('Colours', 'label.f:has([data-th=bg])'), ('Logo', 'main label.btn.sm'),
            ('How the kiosk behaves', '[data-op=start2d]'), ('Map on visitors\' phones', '#adP, [data-phone], input[type=checkbox] >> nth=-1')], h=1500)
    if want('insights'):
        wgo(pg, 'insights', 3500); wtall(pg, 'insights', [('7, 30 or 90 days, CSV', '[data-d="30"]'), ('Totals', '#ix .kpi'), ('Visitors by day', '#ix .card >> nth=0'), ('Busiest hours', '#ix .card >> nth=1'),
            ('Most wanted places', '#ix .card >> nth=2'), ('Searched but not found', '#ix .card >> nth=3'), ('What visitors type', '#ix .card >> nth=4'), ('Languages used', '#ix .card >> nth=5')], h=1450)
    if want('versions'):
        wgo(pg, 'versions'); page_shot(pg, 'versions', [('Live now', 'main .pill.ok'), ('Put this version back', '[data-rs] >> nth=0'), ('Download the venue file', '[data-ex]'), ('Delete this venue', '[data-dv]')])
    if want('settings'):
        wgo(pg, 'settings'); page_shot(pg, 'settings', [('Public address', '#adr'), ('Save', '#adrS'), ('Licence', 'main .card >> nth=1')])
    if want('users') or want('licence'): pg.goto(B + '/#way'); pg.wait_for_timeout(2500)
    if want('users'):
        go(pg, 'users', 2500); page_shot(pg, 'users', [('Add user', '[data-act=adduser]'), ('The accounts', '#view table.stack >> nth=0'), ('Sign-in', '#secf'), ('Security', '#secx')])
    if want('licence'):
        go(pg, 'features', 2500); page_shot(pg, 'licence', [('Customer and Machine ID', '.ftmeta'), ('Way Pro', '#view section.ftsec:has(h2:text-matches("Way Pro$"))'), ('Print / PDF', '#ftPrint')])
    errs = [e for e in pg.errs if 'ResizeObserver' not in e]
    if errs: print('page errors:', errs[:5])
    save_meta(); b.close()
