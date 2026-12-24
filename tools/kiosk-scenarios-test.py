# 24 Dec 2026 (Adipoly: improve the touch kiosks, real scenario demos, portrait and landscape must work properly).
# On a fresh server (admin/admin) at http://127.0.0.1:8096:
# - the five ready-made demo kiosks (restaurant, mall, hotel, hospital, showroom) save, with their pages and cards;
# - wrong pages, empty cards and empty pages are refused; old kiosks (no pages) still save as before;
# - on the screen, every demo, on a landscape and a portrait screen, in its own shape and in "fits any screen":
#   every button inside the page, no label cut off, nothing over the Back/Home buttons; every page and every
#   information card opens (title, text, price, QR code), Back goes one step back, Home goes home;
# - "Still there?" counts down and goes back; a touch keeps it; within reach puts the buttons in the lower half;
#   the remote works (arrows, OK, Back); each touch is counted for proof of play;
# - the console: New kiosk offers the demos, the editor edits every page and an information card, the live preview
#   opens pages, Save keeps everything, the card shows the pages. No script errors (English and Arabic console).
import json, sys, urllib.request, http.cookiejar
from playwright.sync_api import sync_playwright
B = 'http://127.0.0.1:8096'; fails = 0
def ok(c, what, extra=''):
    global fails
    print(("ok   " if c else "FAIL ") + what + ("" if c else f"  {extra}")); fails += 0 if c else 1
cj = http.cookiejar.CookieJar(); O = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(cj))
def r(m, p, b=None):
    q = urllib.request.Request(B + p, data=json.dumps(b).encode() if b is not None else None, method=m, headers={'Content-Type': 'application/json'})
    try: x = O.open(q); t = x.read(); return x.status, json.loads(t) if t else None
    except urllib.error.HTTPError as e: return e.code, e.read().decode()[:300]
r('POST', '/api/login', {'username': 'admin', 'password': 'admin'})
s, pl = r('PUT', '/api/ds/playlists', {'name': 'Loop', 'items': [{'kind': 'text', 'title': 'Welcome', 'secs': 6}]})

# Layout checks, run in the player page: everything inside the frame, no label cut off, the grid clear of the nav.
CHECK = r"""() => {
  const f = document.querySelector('.kframe'); if (!f) return { err: 'no kiosk' };
  const F = f.getBoundingClientRect(), bad = [];
  const inside = (r, n) => { if (r.left < F.left - 1 || r.top < F.top - 1 || r.right > F.right + 1 || r.bottom > F.bottom + 1) bad.push('outside: ' + n); };
  for (const b of f.querySelectorAll('.kbtn')) { const r = b.getBoundingClientRect(), n = (b.querySelector('b') || {}).textContent;
    inside(r, n); if (r.height < 30 || r.width < 60) bad.push('too small: ' + n + ' ' + Math.round(r.width) + 'x' + Math.round(r.height));
    const lb = b.querySelector('b'); if (lb) { const fs = parseFloat(getComputedStyle(lb).fontSize); if (fs < 13) bad.push('tiny text: ' + n + ' ' + fs);
      if (b.scrollHeight > b.clientHeight + 3) bad.push('cut off: ' + n); if (lb.scrollWidth > lb.clientWidth + 3 && !b.closest('.ks-list')) bad.push('too wide: ' + n); } }
  const nav = f.querySelector('.knav'), g = f.querySelector('.kgrid');
  if (nav) { const nr = nav.getBoundingClientRect(); inside(nr, 'nav');
    if (g) { const gr = g.getBoundingClientRect(); if (gr.bottom > nr.top + 1 && gr.top < nr.bottom - 1) bad.push('grid under the Back/Home buttons'); } }
  const ft = f.querySelector('.kfoot'); if (ft && g) { const a = g.getBoundingClientRect(), c = ft.getBoundingClientRect(); if (a.bottom > c.top + 1) bad.push('grid over the bottom line'); inside(c, 'footer'); }
  const h = f.querySelector('.khead'); if (h) inside(h.getBoundingClientRect(), 'title');
  const inf = f.querySelector('.kinfo'); if (inf) { for (const e of inf.querySelectorAll('h1,.kitx,.kipic,.kiqr')) inside(e.getBoundingClientRect(), e.className || e.tagName);
    if (nav) { const nr = nav.getBoundingClientRect(), tx = inf.querySelector('.kibody').getBoundingClientRect(); if (tx.bottom > nr.top + 1) bad.push('card under the Back/Home buttons'); } }
  return { bad, title: ((f.querySelector('.khead h1, .kinfo h1') || {}).textContent || '').trim(), n: f.querySelectorAll('.kbtn').length, back: !!f.querySelector('.kback'), home: !!f.querySelector('.khome-btn'), mode: f.querySelector('.kinfo') ? 'info' : 'grid' };
}"""

with sync_playwright() as p:
    b = p.chromium.launch(executable_path='/usr/bin/google-chrome', args=['--no-sandbox'])
    ctx = b.new_context(); errs = []
    cp = ctx.new_page(); cp.on('pageerror', lambda e: errs.append('console: ' + str(e)))
    cp.goto(B + '/'); cp.evaluate("() => fetch('/api/login',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({username:'admin',password:'admin'})})")
    cp.goto(B + '/kiosk-demos.js'); cp.goto(B + '/')
    cp.add_script_tag(url=B + '/kiosk-demos.js'); cp.wait_for_timeout(300)
    demos = cp.evaluate("() => HS_KIOSK_DEMOS.map(d => ({ key: d.key, shape: d.shape, k: d.make() }))")
    ok(len(demos) == 5, 'five ready-made demo kiosks', [d['key'] for d in demos])
    saved = {}
    for d in demos:
        s, k = r('PUT', '/api/ds/kiosks', d['k'])
        good = s == 200 and len(k['pages']) == len(d['k']['pages']) and sum(len(x['buttons']) for x in k['pages']) == sum(len(x['buttons']) for x in d['k']['pages'])
        infos = [x for x in k['buttons'] + [y for pg in k['pages'] for y in pg['buttons']] if x['target'] == 'info:'] if s == 200 else []
        ok(good and infos and all(x['info'] and (x['info']['text'] or x['info']['qr']) for x in infos) and all(x['target'][5:] in [q['id'] for q in k['pages']] for x in k['buttons'] if x['target'].startswith('page:')),
           f"the {d['key']} demo saves with its {len(d['k']['pages'])} pages and {len(infos)} information cards", k if s != 200 else '')
        if s == 200: saved[d['key']] = k
    # Refused: a page that is not there, an empty card, an empty page. An old kiosk (no pages) saves as before.
    s, x = r('PUT', '/api/ds/kiosks', {'name': 'X', 'buttons': [{'label': 'Go', 'target': 'page:nope'}]}); ok(s == 400 and 'opens' in x, 'a button opening a page that is not there is refused', x)
    s, x = r('PUT', '/api/ds/kiosks', {'name': 'X', 'buttons': [{'label': 'Card', 'target': 'info:', 'info': {'text': ' '}}]}); ok(s == 400 and 'information card' in x, 'an empty information card is refused', x)
    s, x = r('PUT', '/api/ds/kiosks', {'name': 'X', 'buttons': [{'label': 'Go', 'target': 'page:p1'}], 'pages': [{'id': 'p1', 'title': 'Empty', 'buttons': []}]}); ok(s == 400 and 'Empty' in x, 'a page with no buttons is refused', x)
    s, x = r('PUT', '/api/ds/kiosks', {'name': 'Old', 'buttons': [{'label': 'A', 'target': 'playlist:' + pl['id']}]}); ok(s == 200 and x['pages'] == [] and x['design']['idleWarn'] is True, 'a kiosk without pages saves as before ("Still there?" on by default)', x)
    s, x = r('GET', '/api/ds'); ok(s == 200 and len([k for k in x.get('kiosks', []) if k.get('pages')]) == 5, 'the controller lists the kiosks with their pages', s)

    # ---- every demo on the screen, in landscape and portrait, in its own shape and fitted to any screen ----
    pg = ctx.new_page(); pg.on('pageerror', lambda e: errs.append('player: ' + str(e)))
    for key, k in ([] if 'QUICK' in __import__('os').environ else saved.items()):
        for shape in (k['design']['shape'], 'any'):
            if shape != k['design']['shape']:
                k2 = dict(k); k2['design'] = dict(k['design'], shape='any'); s, k2 = r('PUT', '/api/ds/kiosks', k2)
            for vw, vh in ((1280, 720), (720, 1280)):
                pg.set_viewport_size({'width': vw, 'height': vh}); pg.goto(B + '/signage?preview=kiosk:' + k['id']); pg.wait_for_timeout(1800)
                where = f"{key}, {'portrait' if vh > vw else 'landscape'} screen, {'its own shape' if shape != 'any' else 'fits any screen'}"
                home = pg.evaluate(CHECK); probs = []; seen = 0
                if home.get('err'): ok(False, where + ': the kiosk opens', home); continue
                probs += ['home: ' + x for x in home['bad']]
                # Open every button that opens a page or a card, two levels deep, checking each, then Back.
                def walk(depth, trail):
                    global seen
                    n = pg.evaluate("() => document.querySelectorAll('.kframe .kbtn').length")
                    for i in range(n):
                        lab = pg.evaluate(f"() => (document.querySelectorAll('.kframe .kbtn')[{i}].querySelector('b') || {{}}).textContent")
                        tgt = pg.evaluate(f"""() => {{ const k = B.kiosks[Object.keys(B.kiosks)[0]], all = k.buttons.concat(...(k.pages || []).map(p => p.buttons)); const b = all.find(x => x.label === {json.dumps(lab)}); return b ? b.target : '' }}""")
                        if not (tgt.startswith('page:') or tgt == 'info:'): continue
                        pg.locator('.kframe .kbtn').nth(i).click(); pg.wait_for_timeout(350); c = pg.evaluate(CHECK); seen += 1
                        probs.extend(f'{trail} › {lab}: {x}' for x in c['bad'])
                        if not c['home'] or (depth > 0 and not c['back']): probs.append(f'{trail} › {lab}: no ' + ('Back' if c['home'] else 'Home'))
                        if c['mode'] == 'info':
                            q = pg.evaluate("() => ({ h: (document.querySelector('.kinfo h1') || {}).textContent, qr: !!document.querySelector('.kiqr svg'), txt: !!document.querySelector('.kitxt, .kiprice') })")
                            if lab not in (q['h'] or '') or not q['txt']: probs.append(f'{trail} › {lab}: card without its title or text')
                        elif depth < 2: walk(depth + 1, trail + ' › ' + lab)
                        if depth == 0: pg.locator('.knav .khome-btn:not(.kback)').click()
                        else: pg.locator('.kback').click()
                        pg.wait_for_timeout(300)
                        t = pg.evaluate(CHECK)['title']
                        if depth == 0 and t != (k['title'] or ''): probs.append(f'{lab}: Home did not go home ({t})')
                seen = 0; walk(0, 'home')
                ok(not probs and seen > 3, f'{where}: {home["n"]} buttons fit, {seen} pages and cards open, Back and Home work', probs[:6])
        if k['design']['shape'] != 'any': r('PUT', '/api/ds/kiosks', k)   # its own shape again

    # ---- "Still there?", within reach, the remote, proof of play ----
    k = dict(saved['mall']); k['idleSecs'] = 20; s, k = r('PUT', '/api/ds/kiosks', k)
    s, pr = r('POST', '/signage/api/pair', {}); s, pp = r('POST', '/api/ds/players/pair', {'code': pr['code'], 'name': 'Mall'}); s, kk = r('GET', f"/signage/api/pair/{pr['id']}")
    r('PUT', '/api/ds/players/' + pp['id'], {'default': 'kiosk:' + k['id']})
    sp = b.new_page(viewport={'width': 720, 'height': 1280}); sp.on('pageerror', lambda e: errs.append('screen: ' + str(e)))
    sp.goto(B + '/signage'); sp.evaluate(f"localStorage.setItem('hsds.key', {json.dumps(kk['key'])})"); sp.reload(); sp.wait_for_timeout(4500)
    gr = sp.evaluate("() => { const f = document.querySelector('.kframe').getBoundingClientRect(), g = document.querySelector('.kgrid').getBoundingClientRect(); return (g.top - f.top) / f.height }")
    ok(gr > .4, 'within reach: on a tall screen the buttons sit in the lower half', round(gr, 2))
    sp.locator('.kbtn').first.click(); sp.wait_for_timeout(500); t0 = sp.evaluate("() => document.querySelector('.kframe h1').textContent")
    sp.wait_for_timeout(11000); w = sp.evaluate("() => { const w = document.querySelector('.kwarn'); return w ? w.textContent : '' }")
    ok('Still there?' in w and any(ch.isdigit() for ch in w), '“Still there?” with a countdown, 10 seconds before going back', w)
    sp.mouse.click(360, 300); sp.wait_for_timeout(400)
    ok(not sp.locator('.kwarn').count() and sp.evaluate("() => document.querySelector('.kframe h1').textContent") == t0, 'a touch keeps the visitor where they are')
    sp.wait_for_timeout(21500)
    ok(sp.evaluate("() => (document.querySelector('.kframe .khead h1') || {}).textContent") == k['title'] and not sp.locator('.kback').count(), 'nobody touching: after the countdown it goes back to the home page')
    sp.keyboard.press('ArrowRight'); sp.keyboard.press('ArrowRight'); f2 = sp.evaluate("() => [...document.querySelectorAll('.kbtn')].indexOf(document.activeElement)")
    sp.keyboard.press('Enter'); sp.wait_for_timeout(400); deep = sp.evaluate("() => document.querySelector('.kframe h1').textContent")
    last = sp.evaluate("() => (plays.filter(p => p.kind === 'touch').pop() || {}).name")
    sp.keyboard.press('Escape'); sp.wait_for_timeout(400); back = sp.evaluate("() => (document.querySelector('.kframe .khead h1') || {}).textContent")
    ok(f2 == 2 and deep != k['title'] and back == k['title'], 'the remote: arrows move, OK opens, Back goes back', (f2, deep, back))
    lab3 = k['buttons'][2]['label']
    ok(last == 'Touch: ' + lab3, 'each touch is counted for proof of play', (last, lab3))

    # ---- the console: New kiosk offers the demos; the editor edits pages and cards; the preview opens pages ----
    cp.set_viewport_size({'width': 1500, 'height': 950}); cp.evaluate("() => { localStorage.setItem('wp.look','calm'); localStorage.setItem('wp.product','signage'); }")
    cp.evaluate("() => location.hash = 'signage/kiosks'"); cp.reload(); cp.wait_for_timeout(1800)
    ok(cp.locator('.dgcard', has_text='Restaurant menu kiosk').locator(':text("more pages of buttons")').count() == 1, 'a kiosk card says how many more pages it has')
    cp.locator('button', has_text='New kiosk').first.click(); cp.wait_for_timeout(900)
    ok(cp.locator('.dgkdemo').count() == 6, 'New kiosk: a blank kiosk or one of the five demos', cp.locator('.dgkdemo').count())
    cp.locator('.dgkdemo', has_text='Hospital').click(); cp.wait_for_timeout(1500)
    ok(cp.input_value('#kiN') == 'Hospital wayfinding kiosk' and cp.locator('h2', has_text='New touch kiosk').count() == 1, 'choosing a demo opens it in the editor, as a new kiosk')
    cp.click('[data-kt=btns]'); cp.wait_for_timeout(300)
    chips = cp.locator('#kiPg [data-kpg]').count(); ok(chips >= 4, 'the Buttons tab lists the home page and the other pages', chips)
    cp.locator('#kiPg [data-kpg="1"]').click(); cp.wait_for_timeout(300)
    ok(cp.input_value('#kpT') == 'Our doctors' and cp.locator('#kiB .dgkinfo').count() == 3, 'a page opens with its title and its buttons’ information cards', cp.input_value('#kpT') if cp.locator('#kpT').count() else '')
    cp.fill('#kiB [data-ki=price] >> nth=0', 'Consultation $40'); cp.fill('#kpT', 'Our specialists'); cp.wait_for_timeout(500)
    # The live preview opens a page and a card when touched.
    cp.wait_for_timeout(800); fpv = cp.frame(url=lambda u: 'kiosk-draft' in u)
    labels = fpv.evaluate("() => [...document.querySelectorAll('.kbtn b')].map(b => b.textContent)") if fpv else []
    if fpv and 'Our doctors' in labels: fpv.locator('.kbtn', has_text='Our doctors').click(); cp.wait_for_timeout(500)
    pvt = fpv.evaluate("() => (document.querySelector('.kframe .khead h1') || {}).textContent") if fpv else ''
    ok(pvt == 'Our specialists', 'the live preview opens a page of buttons when touched (with the unsaved title)', (labels[:8], pvt))
    # Add a button on the home page that opens a new information card.
    cp.locator('#kiPg [data-kpg="-1"]').click(); cp.wait_for_timeout(200); cp.click('#kiAdd'); cp.wait_for_timeout(200)
    cp.locator('#kiB [data-kb=label]').last.fill('Parking'); cp.locator('#kiB [data-kb=target]').last.select_option('info:'); cp.wait_for_timeout(300)
    cp.locator('#kiB [data-ki=text]').last.fill('Free for 3 hours.'); cp.locator('#kiB [data-ki=qr]').last.fill('https://example.com/park')
    cp.click('#mok'); cp.wait_for_timeout(1500)
    s, x = r('GET', '/api/ds'); hk = [k for k in x['kiosks'] if k['name'] == 'Hospital wayfinding kiosk']
    good = hk and any(b['label'] == 'Parking' and b['target'] == 'info:' and b['info']['qr'] == 'https://example.com/park' for b in hk[-1]['buttons']) and any(p['title'] == 'Our specialists' and p['buttons'][0]['info']['price'] == 'Consultation $40' for p in hk[-1]['pages'])
    ok(good, 'Save keeps every page, the changed page title, a price and the new card with its QR link', hk[-1]['buttons'][-1] if hk else x.get('kiosks'))
    # Editing it again: the pages are there; a new page made from a button's "Opens…".
    cp.locator('.dgcard', has_text='Hospital wayfinding kiosk').last.locator('button', has_text='Edit').click(); cp.wait_for_timeout(1200); cp.click('[data-kt=btns]')
    PG = '#kiPg [data-kpg]:not([data-kpg=new]):not([data-kpg=del])'
    n0 = cp.locator(PG).count(); cp.click('#kiAdd'); cp.locator('#kiB [data-kb=label]').last.fill('Floors'); cp.locator('#kiB [data-kb=target]').last.select_option('newpage'); cp.wait_for_timeout(400)
    ok(cp.locator(PG).count() == n0 + 1 and cp.input_value('#kpT') == 'Floors', '“＋ A new page of buttons” makes the page, named after the button, and opens it')
    cp.click('#mcancel'); cp.wait_for_timeout(300)
    # The Arabic console: the same window, no script errors.
    cp.evaluate("() => localStorage.setItem('wp-lang','ar')"); cp.reload(); cp.wait_for_timeout(1800)
    cp.locator('button', has_text='كشك جديد').first.click(); cp.wait_for_timeout(900); cp.locator('.dgkdemo').nth(1).click(); cp.wait_for_timeout(1200); cp.click('[data-kt=btns]'); cp.wait_for_timeout(300)
    ok(cp.locator('#kiPg').inner_text().find('الصفحات') >= 0, 'the Arabic console: the kiosk editor’s new words in Arabic', cp.locator('#kiPg').inner_text()[:80])
    cp.evaluate("() => localStorage.removeItem('wp-lang')")
    ok(not errs, 'no script errors', errs[:4])
    b.close()
print('ALL OK' if not fails else f'{fails} FAILED'); sys.exit(1 if fails else 0)
