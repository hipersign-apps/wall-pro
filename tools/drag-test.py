# 19 Dec 2026: drag and drop in Sign Pro, with a mouse and with a finger (touch), and in Arabic (right to left).
# Screens: content from the tray onto a screen, a group and every screen (the menu, Play now, Undo, when nothing is
# scheduled, Cancel, Esc); screens onto a group and onto "+ New group". Playlist editor: reorder by the grip and media
# dropped in at a place. Layout part, kiosk buttons, the calendar, media folders and the ad booking calendar.
# Wall Pro (22 Dec 2026): sources onto the wall and onto Routing windows, by mouse and finger. Meet Pro: the room
# screens, idle-screen slides (and files from the computer) and room-control buttons.
# On a fresh server (admin/admin) at http://127.0.0.1:8096.
import json, sys, time, urllib.request, http.cookiejar
from playwright.sync_api import sync_playwright
B = 'http://127.0.0.1:8096'; fails = 0
def ok(c, what, extra=''):
    global fails
    print(("ok   " if c else "FAIL ") + what + ("" if c else f"  {extra}")); fails += 0 if c else 1
cj = http.cookiejar.CookieJar(); O = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(cj))
def r(m, p, b=None, raw=None, ct='application/json', jar=True):
    q = urllib.request.Request(B + p, data=raw if raw is not None else (json.dumps(b).encode() if b is not None else None), method=m, headers={'Content-Type': ct})
    try: x = (O if jar else urllib.request.build_opener()).open(q); t = x.read(); return x.status, json.loads(t) if t else None
    except urllib.error.HTTPError as e: return e.code, e.read().decode()[:300]
r('POST', '/api/login', {'username': 'admin', 'password': 'admin'})
png = bytes.fromhex('89504e470d0a1a0a0000000d4948445200000001000000010806000000') + b'\x1f\x15\xc4\x89' + bytes.fromhex('0000000d49444154789c6360f8cfc0000003010100c9fe92ef0000000049454e44ae426082')
def upload(name):
    bnd = 'Xy'; body = (f'--{bnd}\r\nContent-Disposition: form-data; name="file"; filename="{name}"\r\nContent-Type: image/png\r\n\r\n').encode() + png + f'\r\n--{bnd}--\r\n'.encode()
    s, x = r('POST', '/api/media', raw=body, ct='multipart/form-data; boundary=' + bnd); return x['id']
m1, m2 = upload('biryani.png'), upload('juice.png')
def pair(name, groups):
    s, pr = r('POST', '/signage/api/pair', {}, jar=False); s, pp = r('POST', '/api/ds/players/pair', {'code': pr['code'], 'name': name, 'groups': groups}); return pp['id']
P1, P2 = pair('Reception', ['Lobby']), pair('Hall', [])
s, pl1 = r('PUT', '/api/ds/playlists', {'name': 'Menu', 'items': [{'kind': 'text', 'title': 'One', 'secs': 6}, {'kind': 'text', 'title': 'Two', 'secs': 6}, {'kind': 'text', 'title': 'Three', 'secs': 6}]})
s, pl2 = r('PUT', '/api/ds/playlists', {'name': 'Offers', 'items': [{'kind': 'media', 'src': m1, 'secs': 10}]})
s, ly = r('PUT', '/api/ds/layouts', {'name': 'Shop', 'zones': [{'id': 'main', 'name': 'Main', 'x': 0, 'y': 0, 'w': 100, 'h': 90, 'kind': 'playlist', 'playlist': ''}, {'id': 't', 'name': 'Ticker', 'x': 0, 'y': 90, 'w': 100, 'h': 10, 'kind': 'ticker', 'text': 'Open'}]})
s, ki = r('PUT', '/api/ds/kiosks', {'name': 'Lobby kiosk', 'buttons': [{'label': 'Menu', 'icon': '🍽', 'target': 'web:https://example.com/a'}, {'label': 'Offers', 'icon': '🏷', 'target': 'web:https://example.com/b'}, {'label': 'Find us', 'icon': '🗺', 'target': 'web:https://example.com/c'}]})
ok(s == 200, 'test data: 2 screens, 2 playlists, a layout and a kiosk', ki)
ds = lambda: r('GET', '/api/ds')[1]
pid = lambda n: next(p for p in ds()['players'] if p['name'] == n)

def centre(pg, sel, n=0):
    b = pg.locator(sel).nth(n).bounding_box(); return b['x'] + b['width'] / 2, b['y'] + b['height'] / 2
def upper(pg, sel, n=0):
    b = pg.locator(sel).nth(n).bounding_box(); return b['x'] + b['width'] / 2, b['y'] + 40
def mdrag(pg, a, b, hold=None, steps=14):
    pg.mouse.move(*a); pg.mouse.down(); pg.mouse.move(a[0] + 8, a[1] + 4, steps=2)
    pg.mouse.move(*b, steps=steps); pg.wait_for_timeout(250)
    if hold: hold()
    pg.mouse.up(); pg.wait_for_timeout(500)
def tdrag(pg, cdp, a, b, press=420, hold=None):
    cdp.send('Input.dispatchTouchEvent', {'type': 'touchStart', 'touchPoints': [{'x': a[0], 'y': a[1]}]}); pg.wait_for_timeout(press)
    for i in range(1, 13):
        cdp.send('Input.dispatchTouchEvent', {'type': 'touchMove', 'touchPoints': [{'x': a[0] + (b[0] - a[0]) * i / 12, 'y': a[1] + (b[1] - a[1]) * i / 12}]}); pg.wait_for_timeout(25)
    pg.wait_for_timeout(250)
    if hold: hold()
    cdp.send('Input.dispatchTouchEvent', {'type': 'touchEnd', 'touchPoints': []}); pg.wait_for_timeout(500)
CHIP = lambda name: f'.dkchip[data-dk-label^="{name}"]'

with sync_playwright() as p:
    b = p.chromium.launch(executable_path='/usr/bin/google-chrome', args=['--no-sandbox'])
    ctx = b.new_context(viewport={'width': 1400, 'height': 950}); cp = ctx.new_page()
    errs = []; cp.on('pageerror', lambda e: errs.append(str(e)))
    cp.goto(B + '/'); cp.evaluate("() => fetch('/api/login',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({username:'admin',password:'admin'})})")
    cp.reload(); cp.wait_for_timeout(1500); cp.evaluate("() => location.hash='signage'"); cp.wait_for_timeout(2500)
    ok(cp.locator('.dktray').count() == 1 and cp.locator('.dkchip').count() == 4, 'Screens: the tray shows the playlists, the layout and the kiosk', cp.locator('.dkchip').count())
    card = f'.dgcard[data-pid="{P1}"]'
    seen = {}
    def look():
        seen['ghost'] = cp.locator('.dkghost').count(); seen['hint'] = cp.inner_text('.dkghost .dkhint') if seen['ghost'] else ''
        seen['over'] = cp.locator(card + '.dkover').count(); seen['oks'] = cp.locator('.dkok').count(); seen['dim'] = cp.evaluate(f"() => getComputedStyle(document.querySelector('.dgcard[data-pid=\"{P2}\"]')).opacity")
    mdrag(cp, centre(cp, CHIP('Menu')), centre(cp, card), look)
    ok(seen['ghost'] == 1 and 'Reception' in seen['hint'], 'while dragging, a card follows the mouse and says where it goes', seen)
    ok(seen['over'] == 1 and seen['oks'] >= 3, 'the screen under it lights up; every place that takes it glows', seen)
    ok(cp.locator('.dkmenu').count() == 1 and 'Menu' in cp.inner_text('.dkmenu') and 'Reception' in cp.inner_text('.dkmenu'), 'the drop asks what to do, naming the playlist and the screen')
    ok(cp.locator('.dkghost').count() == 0 and cp.locator('.dkok').count() == 0, 'the glow and the card are gone after the drop')
    cp.locator('.dkmi', has_text='Play now for 1 hour').click(); cp.wait_for_timeout(900)
    ev = [e for e in ds()['events'] if e['priority'] == 11]
    ok(len(ev) == 1 and ev[0]['players'] == [P1] and ev[0]['content'] == 'playlist:' + pl1['id'] and ev[0].get('until'), 'Play now for 1 hour on that screen only', ev)
    cp.locator('.undotoast button').click(); cp.wait_for_timeout(900)
    ok(not [e for e in ds()['events'] if e['priority'] == 11], 'Undo stops it')
    # A group: when nothing is scheduled.
    mdrag(cp, centre(cp, CHIP('Offers')), centre(cp, '[data-dg=grp][data-id="Lobby"]'))
    ok('group Lobby' in cp.inner_text('.dkmenu'), 'onto a group chip: the menu names the group')
    cp.locator('.dkmi', has_text='when nothing is scheduled').click(); cp.wait_for_timeout(900)
    ok(pid('Reception')['default'] == 'playlist:' + pl2['id'] and not pid('Hall').get('default'), 'its screens play it when nothing is scheduled; the others not')
    cp.locator('.undotoast button').click(); cp.wait_for_timeout(900); ok(not pid('Reception').get('default'), 'Undo puts the screen back')
    # Every screen, Cancel.
    mdrag(cp, centre(cp, CHIP('Shop')), centre(cp, '.panel.card[data-dt=group][data-id=""]'))
    ok('every screen' in cp.inner_text('.dkmenu'), 'onto the "every screen" bar: the menu says every screen')
    cp.locator('.dkmx').click(); cp.wait_for_timeout(500); ok(cp.locator('.dkmenu').count() == 0 and not ds().get('def'), 'Cancel: nothing changes')
    # Esc while dragging.
    a = centre(cp, CHIP('Menu')); cp.mouse.move(*a); cp.mouse.down(); cp.mouse.move(a[0] + 40, a[1] + 120, steps=8); cp.keyboard.press('Escape'); cp.wait_for_timeout(400); cp.mouse.up(); cp.wait_for_timeout(400)
    ok(cp.locator('.dkmenu').count() == 0 and cp.locator('.dkghost').count() == 0, 'Esc while dragging puts it back')
    # A click on a chip is not a drag.
    cp.locator(CHIP('Menu')).click(); cp.wait_for_timeout(300); ok(cp.locator('.dkmenu').count() == 0, 'a plain click does not start anything')
    # A screen onto a group, and onto "+ New group".
    hall = f'.dgcard[data-pid="{P2}"] .dgth'
    mdrag(cp, centre(cp, hall), centre(cp, '[data-dg=grp][data-id="Lobby"]'))
    ok('Lobby' in pid('Hall')['groups'], 'a screen dragged onto a group joins it', pid('Hall')['groups'])
    cp.locator('.undotoast button').click(); cp.wait_for_timeout(900); ok('Lobby' not in pid('Hall')['groups'], 'Undo takes it out again')
    seen.clear()
    def look2(): seen['new'] = cp.evaluate("() => getComputedStyle(document.querySelector('.dknew')).display")
    a = centre(cp, hall); cp.mouse.move(*a); cp.mouse.down(); cp.mouse.move(a[0] + 20, a[1] + 10, steps=4); cp.wait_for_timeout(200); look2()
    nb = cp.locator('.dknew').bounding_box(); cp.mouse.move(nb['x'] + nb['width'] / 2, nb['y'] + nb['height'] / 2, steps=12); cp.wait_for_timeout(250); cp.mouse.up(); cp.wait_for_timeout(600)
    ok(seen['new'] != 'none', '"+ New group" appears while a screen is dragged', seen)
    cp.fill('#ngN', 'Cafe'); cp.click('#mok'); cp.wait_for_timeout(900); ok('Cafe' in pid('Hall')['groups'], 'dropped on "+ New group": a name, and the screen is in the new group', pid('Hall')['groups'])

    # Touch: a short press-and-move scrolls (no drag); a long press drags.
    tctx = b.new_context(viewport={'width': 1100, 'height': 1000}, has_touch=True, is_mobile=False); tp = tctx.new_page()
    tp.goto(B + '/'); tp.evaluate("() => fetch('/api/login',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({username:'admin',password:'admin'})})")
    tp.reload(); tp.wait_for_timeout(1500); tp.evaluate("() => location.hash='signage'"); tp.wait_for_timeout(2500)
    cdp = tctx.new_cdp_session(tp)
    tdrag(tp, cdp, centre(tp, CHIP('Menu')), upper(tp, card), press=60)
    ok(tp.locator('.dkmenu').count() == 0, 'touch: a quick swipe over the tray does not drag (the page scrolls)')
    seen.clear(); tdrag(tp, cdp, centre(tp, CHIP('Menu')), upper(tp, card), hold=lambda: seen.update(g=tp.locator('.dkghost.ok').count()))
    ok(seen.get('g') == 1 and tp.locator('.dkmenu').count() == 1 and 'Reception' in tp.inner_text('.dkmenu'), 'touch: press, hold and drag a playlist onto a screen: the menu opens', seen)
    tp.locator('.dkmx').tap(); tp.wait_for_timeout(300)

    # Playlist editor: reorder by the grip (mouse and finger), and drop a picture in at a place.
    cp.evaluate("() => location.hash='signage/playlists'"); cp.wait_for_timeout(1500)
    cp.locator(f'[data-dg=editpl][data-id="{pl1["id"]}"]').click(); cp.wait_for_timeout(800)
    names = lambda pg: pg.evaluate("() => [...document.querySelectorAll('#plItems .dgitem .dgimeta b')].map(b => b.textContent)")
    ok(names(cp) == ['One', 'Two', 'Three'], 'the playlist opens in its order', names(cp))
    mdrag(cp, centre(cp, '#plItems .dgitem .dgdrag', 2), (centre(cp, '#plItems .dgitem', 0)[0], cp.locator('#plItems .dgitem').nth(0).bounding_box()['y'] + 5))
    ok(names(cp) == ['Three', 'One', 'Two'], 'drag the third item by ⋮⋮ to the top', names(cp))
    it1 = cp.locator('#plItems .dgitem').nth(1).bounding_box()
    mdrag(cp, centre(cp, CHIP('juice')), (it1['x'] + 100, it1['y'] + 4))
    ok(names(cp)[1].startswith('juice') and len(names(cp)) == 4, 'drop a picture from the tray between the first and second items', names(cp))
    cp.locator(CHIP('biryani')).click(); cp.wait_for_timeout(300); ok(names(cp)[-1].startswith('biryani'), 'a click on a tray picture adds it at the end')
    cp.click('#mok'); cp.wait_for_timeout(600)
    if cp.locator('.askmask').count(): cp.locator('.askmask [data-yes]').click(); cp.wait_for_timeout(600)
    if cp.locator('#mok').count(): cp.click('#mok'); cp.wait_for_timeout(900)
    s, pls = r('GET', '/api/ds'); x = next(q for q in pls['playlists'] if q['id'] == pl1['id'])
    ok([i.get('title') or i.get('src') for i in x['items']] == ['Three', m2, 'One', 'Two', m1], 'saved in that order', [i.get('title') or i.get('src') for i in x['items']])
    tp.evaluate("() => location.hash='signage/playlists'"); tp.wait_for_timeout(1500); tp.locator(f'[data-dg=editpl][data-id="{pl2["id"]}"]').tap(); tp.wait_for_timeout(800)
    tp.locator(CHIP('juice')).tap(); tp.wait_for_timeout(300)
    tdrag(tp, cdp, centre(tp, '#plItems .dgitem .dgdrag', 1), (centre(tp, '#plItems .dgitem', 0)[0], tp.locator('#plItems .dgitem').nth(0).bounding_box()['y'] + 5), press=30)
    ok(names(tp)[0].startswith('juice'), 'touch: drag an item by ⋮⋮ straight away (no long press needed on the grip)', names(tp))
    tctx.close()

    # Layout part.
    cp.evaluate("() => location.hash='signage/layouts'"); cp.wait_for_timeout(1500); cp.locator(f'[data-dg=editly][data-id="{ly["id"]}"]').click(); cp.wait_for_timeout(900)
    mdrag(cp, centre(cp, '.modal ' + CHIP('Offers')), centre(cp, '.dgz[data-kind=playlist]'))
    ok(cp.evaluate("() => document.querySelector('#lyZ [data-zf=playlist]').value") == pl2['id'], 'layout: a playlist dropped on a part plays there')
    cp.click('#mcancel'); cp.wait_for_timeout(300)
    if cp.locator('.askmask').count(): cp.locator('.askmask [data-yes]').click(); cp.wait_for_timeout(300)
    # Kiosk.
    cp.evaluate("() => location.hash='signage/kiosks'"); cp.wait_for_timeout(1500); cp.locator(f'[data-dg=editki][data-id="{ki["id"]}"]').click(); cp.wait_for_timeout(900)
    cp.locator('[data-kt=btns]').click(); cp.wait_for_timeout(300)   # 19 Dec 2026: the buttons have their own tab
    lab = lambda: cp.evaluate("() => [...document.querySelectorAll('#kiB [data-kb=label]')].map(i => i.value)")
    mdrag(cp, centre(cp, '#kiB .dgkirow .dgdrag', 2), (centre(cp, '#kiB .dgkirow', 0)[0], cp.locator('#kiB .dgkirow').nth(0).bounding_box()['y'] + 4))
    ok(lab() == ['Find us', 'Menu', 'Offers'], 'kiosk: drag a button by ⋮⋮ to reorder', lab())
    cp.locator('#kiB .dgkirow').nth(1).scroll_into_view_if_needed(); cp.locator('.modal ' + CHIP('Menu')).scroll_into_view_if_needed(); cp.wait_for_timeout(200)
    mdrag(cp, centre(cp, '.modal ' + CHIP('Menu')), centre(cp, '#kiB .dgkirow', 1))
    ok(cp.evaluate("() => document.querySelectorAll('#kiB [data-kb=target]')[1].value") == 'playlist:' + pl1['id'], 'kiosk: a playlist dropped on the "Menu" button: it opens that playlist')
    cp.click('#mcancel'); cp.wait_for_timeout(300)
    if cp.locator('.askmask').count(): cp.locator('.askmask [data-yes]').click(); cp.wait_for_timeout(300)
    # Calendar (week): the entry box opens with that day and time.
    cp.evaluate("() => location.hash='signage/schedule'"); cp.wait_for_timeout(1800)
    col = cp.locator('.dgcday').nth(3); cb = col.bounding_box(); cp.evaluate("() => document.querySelector('#dgCalScroll').scrollTop = document.querySelector('#dgCalScroll').scrollHeight * 12 / 24 - 100"); cp.wait_for_timeout(300); cb = col.bounding_box()
    vis = cp.locator('#dgCalScroll').bounding_box(); y = vis['y'] + 120; mins = int((y - cb['y']) / cb['height'] * 96) * 15
    mdrag(cp, centre(cp, CHIP('Shop')), (cb['x'] + cb['width'] / 2, y)); cb = col.bounding_box(); mins = int((y - cb['y']) / cb['height'] * 96) * 15
    ok(cp.locator('#evC').count() == 1 and cp.input_value('#evC') == 'layout:' + ly['id'] and cp.input_value('#evF') == f'{mins // 60:02d}:{mins % 60:02d}' and cp.input_value('#evS') == col.get_attribute('data-date'),
       'calendar: content dropped on a day and hour opens the entry with that day and time', [cp.input_value('#evF') if cp.locator('#evF').count() else None, mins])
    cp.click('#mcancel'); cp.wait_for_timeout(300)
    if cp.locator('.askmask').count(): cp.locator('.askmask [data-yes]').click(); cp.wait_for_timeout(300)
    # Media library: files onto "+ New folder", then the selected two onto "Not in a folder".
    cp.evaluate("() => location.hash='media'"); cp.wait_for_timeout(1500)
    mdrag(cp, centre(cp, f'.mcard[data-mid="{m1}"] .mth'), centre(cp, '[data-dt=mfolder][data-f="+"]'))
    cp.fill('#nfN', 'Food'); cp.click('#mok'); cp.wait_for_timeout(1500)
    fold = lambda i: next(x for x in r('GET', '/api/state')[1]['sources'] if x['id'] == i).get('folder', '')
    ok(fold(m1) == 'Food', 'media: a file dropped on "+ New folder" goes into it', fold(m1))
    cp.locator('[data-mflat]').first.click(); cp.wait_for_timeout(600)   # 19 Dec 2026: the library opens on its folders; every file here
    cp.locator(f'.mck[data-mid="{m1}"]').check(); cp.wait_for_timeout(300); cp.locator(f'.mck[data-mid="{m2}"]').check(); cp.wait_for_timeout(300)
    seen.clear(); mdrag(cp, centre(cp, f'.mcard[data-mid="{m2}"] .mth'), centre(cp, '[data-dt=mfolder][data-f="Food"]'), hold=lambda: seen.update(c=cp.inner_text('.dkghost .dkcount') if cp.locator('.dkcount').count() else ''))
    cp.wait_for_timeout(900); ok(seen.get('c') == '2' and fold(m2) == 'Food', 'two selected files dragged together (the card shows 2) into the folder', seen)
    cp.locator('.undotoast button').click(); cp.wait_for_timeout(1200); ok(fold(m2) == '' and fold(m1) == 'Food', 'Undo puts each file back where it was', [fold(m1), fold(m2)])

    # 22 Dec 2026: Wall Pro: a source from the list onto a window of the wall (menu, Replace, Undo), with a finger too,
    # and on Routing a source tile onto a window (it changes the wall at once: menu first, then Undo).
    def wins():
        st = r('GET', '/api/state')[1]; L = st.get('allLayouts') or st['layouts']; on = st['walls'][0]['onWall'] if st.get('walls') else st['onWall']
        nm = {x['id']: x['name'] for x in st['sources']}; return sorted(nm.get(w.get('src'), '-') for w in next(l for l in L if l['id'] == on)['wins'])
    before = wins(); cp.evaluate("() => location.hash='wall'"); cp.wait_for_timeout(1800)
    noCover = ".restart{display:none!important}"   # CI has no wall engine: its black notice covers the windows
    cp.add_style_tag(content=noCover)
    srcSel = lambda n: f'[data-dk="wsrc"][data-dk-label="{n}"]'
    cp.locator(srcSel('Motion test')).scroll_into_view_if_needed()
    mdrag(cp, centre(cp, srcSel('LED cabinets')), centre(cp, '#vw .win', 0))
    t = cp.inner_text('.dkmenu') if cp.locator('.dkmenu').count() else ''
    ok('Replace' in t and 'Add it on top as a new window' in t, 'Wall: a source dropped on a window asks: replace, or add on top', t[:160])
    cp.locator('.dkmenu button').first.click(); cp.wait_for_timeout(1200)
    ok('LED cabinets' in wins() and wins() != before, 'Wall: Replace puts the source in that window', wins())
    cp.locator('.undotoast button').click(); cp.wait_for_timeout(1200); ok(wins() == before, 'Wall: Undo puts the old source back', wins())
    cp.locator(srcSel('LED cabinets')).click(); cp.wait_for_timeout(300)
    ok(cp.locator('.dkmenu').count() == 0, 'Wall: a plain click on a source is still a click (no drag)')
    tc = b.new_context(viewport={'width': 1400, 'height': 950}, has_touch=True); tpg = tc.new_page(); tcdp = tc.new_cdp_session(tpg)
    tpg.goto(B + '/'); tpg.evaluate("() => fetch('/api/login',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({username:'admin',password:'admin'})})")
    tpg.reload(); tpg.wait_for_timeout(1200); tpg.evaluate("() => location.hash='wall'"); tpg.wait_for_timeout(1800)
    tpg.add_style_tag(content=noCover)
    tdrag(tpg, tcdp, centre(tpg, srcSel('LED cabinets')), centre(tpg, '#vw .win', 1))
    ok(tpg.locator('.dkmenu').count() == 1, 'Wall: the same drop works with a finger (press, hold and drag)')
    tpg.keyboard.press('Escape'); tpg.wait_for_timeout(300); ok(wins() == before, 'Wall: Esc / Cancel changes nothing', wins()); tc.close()
    cp.evaluate("() => location.hash='routing'"); cp.wait_for_timeout(1600)
    rt = '[data-dk="rsrc"][data-dk-label="Display numbers"]'; cp.locator(rt).scroll_into_view_if_needed()
    mdrag(cp, centre(cp, rt), centre(cp, '[data-dt=rwin]:not([disabled])', 0))
    t = cp.inner_text('.dkmenu') if cp.locator('.dkmenu').count() else ''
    ok('Show it in window 1' in t, 'Routing: a source tile dropped on a window asks first (the wall changes at once)', t[:160])
    cp.locator('.dkmenu button').first.click(); cp.wait_for_timeout(1200)
    ok(sorted(wins()).count('Display numbers') == before.count('Display numbers') + 1, 'Routing: the window shows the dropped source', wins())
    cp.locator('.undotoast button').click(); cp.wait_for_timeout(1200); ok(wins() == before, 'Routing: Undo routes the old source back', wins())

    # 22 Dec 2026: Meet Pro: a source from the shelf onto a window of the room screens (menu, Undo); idle-screen slides
    # and room-control buttons reorder by the grip; a picture from the computer dropped on the idle screen adds a slide.
    cp.evaluate("() => localStorage.setItem('wp.product','rooms')"); cp.reload(); cp.wait_for_timeout(1500)
    cp.evaluate("() => location.hash='room'"); cp.wait_for_timeout(2000)
    ok(cp.locator('.rchip').count() > 3 and cp.locator('.rscreens [data-dt=rwin]').count() == 4, 'Meet Pro: the room screens show their windows and a shelf of sources', cp.locator('.rchip').count())
    mdrag(cp, centre(cp, '.rchip[data-dk-label="Display numbers"]'), centre(cp, '.rscreens [data-dt=rwin]', 0))
    t = cp.inner_text('.dkmenu') if cp.locator('.dkmenu').count() else ''
    ok('Show it in window 1' in t, 'Meet Pro: a source dropped on a room-screen window asks first', t[:120])
    cp.locator('.dkmenu button').first.click(); cp.wait_for_timeout(1200)
    ok(wins().count('Display numbers') == before.count('Display numbers') + 1, 'Meet Pro: the window shows it', wins())
    cp.locator('.undotoast button').click(); cp.wait_for_timeout(1200); ok(wins() == before, 'Meet Pro: Undo puts it back', wins())
    cp.evaluate("() => location.hash='room/idle'"); cp.wait_for_timeout(1800)
    cp.click('[data-sgadd="text"]'); cp.click('[data-sgadd="web"]'); cp.wait_for_timeout(300)
    kinds = lambda: cp.evaluate("() => [...document.querySelectorAll('#sgRows tr.sgrow td:nth-child(2)')].map(x => x.textContent.trim())")
    k0 = kinds(); a0 = centre(cp, '#sgRows tr.sgrow .dgdrag', 1); t0 = centre(cp, '#sgRows tr.sgrow', 0)
    mdrag(cp, a0, (t0[0], t0[1] - 12)); ok(kinds() == k0[::-1], 'Meet Pro idle screen: a slide dragged by its grip moves up', [k0, kinds()])
    dt = cp.evaluate_handle("() => { const d = new DataTransfer(); d.items.add(new File([new Uint8Array([137,80,78,71])], 'menu.png', { type: 'image/png' })); return d; }")
    cp.locator('#sgCard').dispatch_event('dragenter', {'dataTransfer': dt}); cp.wait_for_timeout(150)
    ok(cp.locator('#sgCard.fdover').count() == 1, 'Meet Pro idle screen: a file from the computer over the card says where it goes')
    cp.locator('#sgCard').dispatch_event('drop', {'dataTransfer': dt}); cp.wait_for_timeout(2500)
    ok(len(kinds()) == 3, 'Meet Pro idle screen: the dropped picture is uploaded and added as a slide', kinds())
    r('PUT', '/api/room/buttons', {'buttons': [{'group': 'Lights', 'label': 'Lights on', 'actions': [{'kind': 'tcp', 'target': '10.0.0.5:23', 'data': 'ON', 'method': 'GET', 'baud': 9600, 'delayMs': 0}]},
        {'group': 'Blinds', 'label': 'Blinds down', 'actions': [{'kind': 'tcp', 'target': '10.0.0.6:23', 'data': 'DN', 'method': 'GET', 'baud': 9600, 'delayMs': 0}]}]})
    cp.evaluate("() => location.hash='room/devices'"); cp.reload(); cp.wait_for_timeout(2200)
    order = lambda: [x['label'] for x in r('GET', '/api/room')[1].get('buttons', [])]
    a0 = centre(cp, '#rbRows .dgdrag', 1); t0 = centre(cp, '#rbRows tr.rbrow', 0); mdrag(cp, a0, (t0[0], t0[1] - 14)); cp.wait_for_timeout(1000)
    ok(order() == ['Blinds down', 'Lights on'], 'Meet Pro room controls: dragged by the grip, the new order is saved', order())
    cp.locator('.undotoast button').click(); cp.wait_for_timeout(1300); ok(order() == ['Lights on', 'Blinds down'], 'Meet Pro room controls: Undo restores the order', order())
    cp.evaluate("() => localStorage.removeItem('wp.product')")
    # 22 Dec 2026: Book Pro: the day view. A Wall Pro calendar booking drags to another room and time (menu, Undo); a
    # clash is refused with the other meeting named; dragging across free time books it (Undo removes it); a door
    # panel drags onto another room. The server refuses moves and bookings for rooms on other calendars.
    import datetime as _dt
    nowu = _dt.datetime.now(_dt.timezone.utc).replace(second=0, microsecond=0); base = nowu - _dt.timedelta(minutes=nowu.minute % 15)
    T = lambda m: (base + _dt.timedelta(minutes=m)).isoformat()
    sp = {}
    for n, src in (('Boardroom', 'local'), ('Huddle 1', 'local'), ('Training room', 'local'), ('Focus pod', 'none')):
        sp[n] = r('POST', '/api/spaces', {'name': n, 'site': 'HQ', 'floor': '3', 'capacity': 6, 'source': src, 'equipment': [], 'showTitles': True, 'allowBook': True})[1]['id']
    for room, a0, d0, t0 in (('Boardroom', -30, 60, 'Board review'), ('Boardroom', 90, 45, 'Sales forecast'), ('Huddle 1', 30, 30, 'Design stand-up')):
        ok(r('POST', f'/api/spaces/{sp[room]}/bookings', {'start': T(a0), 'end': T(a0 + d0), 'title': t0})[0] == 200, f'Book Pro: booked {t0} in {room}')
    st, x = r('POST', f'/api/spaces/{sp["Boardroom"]}/bookings', {'start': T(0), 'end': T(20), 'title': 'Clash'})
    ok(st == 400 and 'Board review' in str(x), 'Book Pro: a booking over another one is refused, naming it', x)
    st, x = r('POST', f'/api/spaces/{sp["Focus pod"]}/bookings', {'start': T(60), 'end': T(90), 'title': 'X'}); ok(st == 400, 'Book Pro: a room without the Wall Pro calendar is not booked here', x)
    c1 = json.loads(urllib.request.urlopen(urllib.request.Request(B + '/panel/pair', method='POST', data=b'{}', headers={'Content-Type': 'application/json'})).read())
    ok(r('POST', '/api/panels', {'code': c1['code'], 'name': 'Huddle door', 'space': sp['Huddle 1'], 'mode': 'door'})[0] == 200, 'Book Pro: a door panel paired to Huddle 1')
    SP = lambda: {q['name']: sorted((m['title'], m['start'][:16]) for m in q['today']) for q in r('GET', '/api/spaces')[1]['spaces']}
    PN = lambda: {pp['name']: q['name'] for q in r('GET', '/api/spaces')[1]['spaces'] for pp in q['panels']}
    cp.set_viewport_size({'width': 1400, 'height': 1500})
    cp.evaluate("() => localStorage.setItem('wp.product','booking')"); cp.reload(); cp.wait_for_timeout(1500); cp.evaluate("() => location.hash='booking'"); cp.wait_for_timeout(2500)
    s0 = SP(); lane = lambda n: f'.rbdlane[data-space="{sp[n]}"]'
    ok(cp.locator('.rbdlane').count() == 4 and cp.locator('.rbdm.mv').count() == 3, 'Book Pro: the day view shows every room and the moveable bookings', cp.locator('.rbdm').count())
    bx = cp.locator('.rbdm.mv[data-dk-label="Sales forecast"]').bounding_box(); tl = cp.locator(lane('Training room')).bounding_box()
    mdrag(cp, (bx['x'] + 6, bx['y'] + bx['height'] / 2), (bx['x'] + 6, tl['y'] + tl['height'] / 2))
    t = cp.inner_text('.dkmenu') if cp.locator('.dkmenu').count() else ''
    ok('Move to Training room' in t, 'Book Pro: a booking dropped on another room asks first', t[:120])
    cp.locator('.dkmenu button').first.click(); cp.wait_for_timeout(1500); s1 = SP()
    ok([m[0] for m in s1['Training room']] == ['Sales forecast'] and s1['Training room'][0][1] == s0['Boardroom'][1][1], 'Book Pro: it moves to that room at the same time', s1)
    cp.locator('.undotoast button').click(); cp.wait_for_timeout(1500); ok(SP() == s0, 'Book Pro: Undo moves it back', SP())
    bx = cp.locator('.rbdm.mv[data-dk-label="Design stand-up"]').bounding_box(); cur = cp.locator(lane('Boardroom') + ' .rbdm.now').bounding_box()
    mdrag(cp, (bx['x'] + 4, bx['y'] + bx['height'] / 2), (cur['x'] + cur['width'] * 0.55, cur['y'] + cur['height'] / 2))
    if cp.locator('.dkmenu').count(): cp.locator('.dkmenu button').first.click(); cp.wait_for_timeout(1300)
    ok(SP() == s0 and 'is booked then' in cp.evaluate("() => [...document.querySelectorAll('.toast')].map(t => t.innerText).join(' ')"), 'Book Pro: a move onto another meeting is refused and says why')
    hl = cp.locator(lane('Huddle 1')).bounding_box(); y = hl['y'] + hl['height'] / 2
    # Free time well after the seeded meetings (they sit near "now"), whatever the time of day the test runs.
    fa, fb = cp.evaluate("""(sel) => { const ln = document.querySelector(sel), W = ln.getBoundingClientRect().width;
      const hs = [...document.querySelectorAll('.rbdhours span')], H = 3600e3, t0 = new Date(); t0.setHours(+hs[0].textContent, 0, 0, 0); if (+t0 > Date.now()) t0.setDate(t0.getDate() - 1);
      const nowP = (Date.now() - +t0) / (hs.length * H), ends = [...ln.querySelectorAll('.rbdm')].map(m => (m.offsetLeft + m.offsetWidth) / W);
      const a = Math.max(nowP, ...ends) + 0.03; return [a, Math.min(a + 0.07, 0.98)]; }""", lane('Huddle 1'))
    cp.mouse.move(hl['x'] + hl['width'] * fa, y); cp.mouse.down(); cp.mouse.move(hl['x'] + hl['width'] * fb, y, steps=10); cp.wait_for_timeout(150); cp.mouse.up(); cp.wait_for_timeout(600)
    ok(cp.locator('#rbkT').count() == 1, 'Book Pro: dragging across free time asks for a title')
    cp.fill('#rbkT', 'Interview'); cp.click('#mok'); cp.wait_for_timeout(1500)
    ok('Interview' in [m[0] for m in SP()['Huddle 1']], 'Book Pro: the free time is booked', SP()['Huddle 1'])
    cp.locator('.undotoast button').click(); cp.wait_for_timeout(1500); ok(SP() == s0, 'Book Pro: Undo removes the new booking', SP())
    p0 = PN(); mdrag(cp, centre(cp, 'tr[data-dk=rpanel] .dgdrag', 0), centre(cp, lane('Training room')))
    t = cp.inner_text('.dkmenu') if cp.locator('.dkmenu').count() else ''
    ok('Move it to Training room' in t, 'Book Pro: a door panel dropped on another room asks first', t[:100])
    cp.locator('.dkmenu button').first.click(); cp.wait_for_timeout(1500); ok(PN() == {'Huddle door': 'Training room'}, 'Book Pro: the panel moves to that room', PN())
    cp.locator('.undotoast button').click(); cp.wait_for_timeout(1500); ok(PN() == p0, 'Book Pro: Undo puts the panel back', PN())
    cp.evaluate("() => location.hash='booking/signage'"); cp.wait_for_timeout(1800)
    cp.click('[data-dsadd="text"]'); cp.click('[data-dsadd="web"]'); cp.wait_for_timeout(300)
    dk = lambda: cp.evaluate("() => [...document.querySelectorAll('#dsRows tr.sgrow td:nth-child(2)')].map(x => x.textContent.trim())")
    k0 = dk(); a0 = centre(cp, '#dsRows tr.sgrow .dgdrag', 1); t0 = centre(cp, '#dsRows tr.sgrow', 0); mdrag(cp, a0, (t0[0], t0[1] - 12))
    ok(dk() == k0[::-1], 'Book Pro signage: a slide dragged by its grip moves up', [k0, dk()])
    dt = cp.evaluate_handle("() => { const d = new DataTransfer(); d.items.add(new File([new Uint8Array([137,80,78,71])], 'door.png', { type: 'image/png' })); return d; }")
    cp.locator('#dsCard').dispatch_event('drop', {'dataTransfer': dt}); cp.wait_for_timeout(2500)
    ok(len(dk()) == 3, 'Book Pro signage: a picture dropped from the computer is uploaded and added', dk())
    cp.evaluate("() => localStorage.removeItem('wp.product')"); cp.set_viewport_size({'width': 1400, 'height': 950})

    # Arabic (right to left): the tray and the menu are there and in Arabic.
    cp.evaluate("() => localStorage.setItem('wp-lang','ar')"); cp.evaluate("() => location.hash='signage'"); cp.reload(); cp.wait_for_timeout(2500)
    ok(cp.evaluate("() => document.documentElement.dir") == 'rtl', 'Arabic: the console is right to left')
    mdrag(cp, centre(cp, CHIP('Menu')), centre(cp, card))
    t = cp.inner_text('.dkmenu') if cp.locator('.dkmenu').count() else ''
    ok(t and 'Play now for 1 hour' not in t and 'Cancel' not in t, 'Arabic: the drop menu is in Arabic', t[:200])
    cp.keyboard.press('Escape'); cp.wait_for_timeout(300); ok(cp.locator('.dkmenu').count() == 0, 'Esc closes the menu')
    cp.evaluate("() => localStorage.removeItem('wp-lang')")
    ok(not errs, 'no script errors', errs[:3])
    b.close()
print('ALL OK' if not fails else f'{fails} FAILED'); sys.exit(1 if fails else 0)
