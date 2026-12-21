# 21 Dec 2026: Sign Pro Screens page in the new look, and a new Play now replacing the earlier one (Adipoly's notes 2 to 4).
# Server: a Play now on the same screens ends the earlier one; on every screen ends every earlier one; an earlier one on
# more screens goes on for the rest; Undo stops the new one and puts back what it replaced; the Classic behaviour of the
# schedule is otherwise unchanged. Console: Now serving only when a playlist uses it, one "playing now" strip, the
# online count as a chip, each card's main button and More menu (every action still there and working), the vertical
# drag panel, Classic look gives the old page back. On a fresh server (admin/admin) at http://127.0.0.1:8096.
import json, sys, urllib.request, http.cookiejar
from playwright.sync_api import sync_playwright
B = 'http://127.0.0.1:8096'; fails = 0
def ok(c, what, extra=''):
    global fails
    print(("ok   " if c else "FAIL ") + what + ("" if c else f"  {extra}")); fails += 0 if c else 1
cj = http.cookiejar.CookieJar(); O = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(cj))
def r(m, p, b=None, jar=True):
    q = urllib.request.Request(B + p, data=json.dumps(b).encode() if b is not None else None, method=m, headers={'Content-Type': 'application/json'})
    try: x = (O if jar else urllib.request.build_opener()).open(q); t = x.read(); return x.status, json.loads(t) if t else None
    except urllib.error.HTTPError as e: return e.code, e.read().decode()[:300]
r('POST', '/api/login', {'username': 'admin', 'password': 'admin'})
def pair(name, groups):
    s, pr = r('POST', '/signage/api/pair', {}, jar=False); s, pp = r('POST', '/api/ds/players/pair', {'code': pr['code'], 'name': name, 'groups': groups}); return pp['id']
A, Bp, C = pair('Office Android 1', ['Office']), pair('Office Android 2', ['Office']), pair('Office Windows 1', [])
s, erp = r('PUT', '/api/ds/playlists', {'name': 'ERP', 'items': [{'kind': 'text', 'title': 'ERP', 'secs': 6}]})
s, offer = r('PUT', '/api/ds/playlists', {'name': 'Offer', 'items': [{'kind': 'text', 'title': 'Offer', 'secs': 6}]})
s, four = r('PUT', '/api/ds/layouts', {'name': 'Four quarters', 'zones': [{'id': 'm', 'name': 'Main', 'x': 0, 'y': 0, 'w': 100, 'h': 100, 'kind': 'playlist', 'playlist': ''}]})
PN = lambda: sorted([(e['name'], tuple(sorted(e['players'])), tuple(sorted(e['groups']))) for e in r('GET', '/api/ds')[1]['events'] if e['priority'] == 11])
def play(content, players=(), groups=(), mins=0): return r('POST', '/api/ds/playnow', {'content': content, 'minutes': mins, 'players': list(players), 'groups': list(groups)})[1]

# --- server: replacing ---
e1 = play('playlist:' + erp['id'], [A]); ok(e1['replaced'] == [], 'first Play now replaces nothing')
e2 = play('layout:' + four['id'], [A]); ok([x['name'] for x in e2['replaced']] == ['Play now: ERP'] and e2['replaced'][0]['ended'], 'a new Play now on the same screen ends the earlier one', e2['replaced'])
ok(PN() == [('Play now: Four quarters', (A,), ())], 'only the new one is left', PN())
u = r('POST', f"/api/ds/playnow/{e2['id']}/undo")[1]; ok(u['back'] == 1 and PN() == [('Play now: ERP', (A,), ())], 'Undo stops the new one and puts the earlier one back', (u, PN()))
e3 = play('playlist:' + offer['id'], [A, C]); e4 = play('playlist:' + erp['id'], [C])
ok(PN() == sorted([('Play now: ERP', (C,), ()), ('Play now: Offer', (A,), ())]), 'an earlier Play now on more screens goes on for the rest', PN())
e5 = play('playlist:' + offer['id'], [], ['Office']); ok(('Play now: Offer', (), ('Office',)) in PN() and not any(n == 'Play now: Offer' and p == (A,) for n, p, g in PN()), 'a group covering a screen ends the earlier one on that screen', PN())
e6 = play('layout:' + four['id']); ok(PN() == [('Play now: Four quarters', (), ())] and len(e6['replaced']) == 2, 'Play now on every screen replaces every earlier one (the two left)', (PN(), e6['replaced']))
u = r('POST', f"/api/ds/playnow/{e6['id']}/undo")[1]; ok(u['back'] == 2 and len(PN()) == 2, 'Undo brings both back', (u, PN()))
e7 = play('playlist:' + erp['id'], [Bp]); ok(e7['replaced'] == [] and len(PN()) == 3, 'one screen of a group the earlier one covers: the group\'s Play now goes on for the others', PN())
e8 = play('playlist:' + offer['id'], [A], mins=5); ok(e8['until'] is not None, 'a timed Play now still works')
s, ev = r('PUT', '/api/ds/schedule', {'name': 'Mornings', 'content': 'playlist:' + erp['id'], 'players': [], 'groups': [], 'days': [], 'from': '09:00', 'to': '12:00', 'priority': 5, 'on': True})
play('playlist:' + offer['id']); ok(any(e['name'] == 'Mornings' for e in r('GET', '/api/ds')[1]['events']), 'ordinary schedule entries are never touched by Play now')
log = r('GET', '/api/logs?limit=40')[1]; ok('replaces' in json.dumps(log), 'the event log says what a Play now replaced')

# --- console ---
r('PUT', '/api/ds/playlists', {'id': erp['id'], 'name': 'ERP', 'items': [{'kind': 'text', 'title': 'ERP', 'secs': 6}]})
r('POST', '/api/ds/counter', {'name': 'Old counter', 'step': 'next'})   # a counter no playlist uses any more
with sync_playwright() as p:
    b = p.chromium.launch(executable_path='/usr/bin/google-chrome', args=['--no-sandbox'])
    pg = b.new_page(viewport={'width': 1440, 'height': 900}); errs = []; pg.on('pageerror', lambda e: errs.append(str(e)))
    pg.goto(B + '/'); pg.evaluate("() => fetch('/api/login',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({username:'admin',password:'admin'})})")
    pg.evaluate("() => { localStorage.removeItem('wp.look'); localStorage.setItem('wp-lang','en'); }"); pg.reload(); pg.wait_for_timeout(1500)
    pg.evaluate("() => location.hash='signage'"); pg.wait_for_timeout(2500)
    ok(pg.evaluate("() => document.documentElement.classList.contains('look-calm')"), 'the new look is the default')
    ok(pg.locator('.dgctrbar').count() == 0, 'Now serving is not shown when no playlist uses a counter')
    ok(pg.locator('.dgpnbar').count() == 1 and pg.locator('.dgpn').count() == 0, 'Play now is one strip, not a pile of rows')
    ok('1 playing now' in pg.locator('.dgpnbar summary').inner_text(), 'the strip says how many are playing', pg.locator('.dgpnbar summary').inner_text())
    pg.locator('.dgpnbar summary').click(); pg.wait_for_timeout(300)
    ok(pg.locator('.dgpnbar [data-dg=pnstop]').count() == 1 and pg.locator('.dgpnbar [data-dg=pnstop]').first.is_visible(), 'opened, it lists each with a Stop')
    ok(pg.locator('.dgonl').count() == 1, 'the online count is a status chip')
    card = pg.locator('.dgcard').first
    ok(card.locator('[data-dg=pnscreen]').is_visible() and card.locator('details.dgmore').count() == 1, 'each card: one main button (Play now) and a More menu')
    acts = ['shot', 'ident', 'edit', 'restart', 'log', 'cleanup', 'rm']
    ok(all(card.locator(f'.menu [data-dg={a}]').count() == 1 for a in acts), 'every card action is in its More menu', [a for a in acts if card.locator(f'.menu [data-dg={a}]').count() != 1])
    card.locator('details.dgmore > summary').scroll_into_view_if_needed(); pg.wait_for_timeout(300)
    card.locator('details.dgmore > summary').click(); pg.wait_for_timeout(300)
    ok(card.locator('.menu [data-dg=edit]').is_visible(), 'More opens the menu')
    card.locator('.menu [data-dg=edit]').click(); pg.wait_for_timeout(600)
    ok(pg.locator('.modal').count() >= 1 and not card.locator('details.dgmore').evaluate('d => d.open'), 'a choice in the menu works (Settings opens) and the menu closes')
    pg.keyboard.press('Escape'); pg.wait_for_timeout(300)
    pg.evaluate('() => document.querySelector("main").scrollTo(0, 0)'); pg.wait_for_timeout(200)
    pg.locator('.dgcard').nth(1).locator('[data-dg=pnscreen]').click(); pg.wait_for_timeout(500)
    ok(pg.locator('.modal').count() >= 1, 'Play now on a card opens Play now for that screen')
    pg.keyboard.press('Escape'); pg.wait_for_timeout(300)
    tr = pg.locator('.dktray').bounding_box()
    ok(tr and tr['x'] > 1440 - 340 and tr['height'] > 500, 'the drag-and-drop panel stands at the side of the page', tr)
    vb = pg.locator('.dggrid').bounding_box(); ok(vb['x'] + vb['width'] <= tr['x'], 'the screen cards are not under the panel', (vb, tr))
    pg.screenshot(path='/tmp/screens-calm.png')
    card.locator('details.dgmore > summary').scroll_into_view_if_needed(); pg.wait_for_timeout(300); card.locator('details.dgmore > summary').click(); pg.wait_for_timeout(300); pg.screenshot(path='/tmp/screens-calm-more.png'); pg.mouse.click(700, 120); pg.wait_for_timeout(200)
    # drag from the side panel onto a card: the menu says what it replaces; Undo puts it back
    play('playlist:' + erp['id'], [Bp]); pg.wait_for_timeout(2500)
    chip = pg.locator('.dkchip[data-dk-label="Offer"]').bounding_box(); tgt = pg.locator(f'.dgcard[data-pid="{Bp}"] .dgth').bounding_box()
    pg.mouse.move(chip['x'] + 30, chip['y'] + 15); pg.mouse.down(); pg.mouse.move(chip['x'] + 40, chip['y'] + 20, steps=2); pg.mouse.move(tgt['x'] + tgt['width'] / 2, tgt['y'] + tgt['height'] / 2, steps=14); pg.wait_for_timeout(250); pg.mouse.up(); pg.wait_for_timeout(500)
    items = pg.locator('.dkmenu .dkmi'); ok(items.count() >= 2, 'dropping on a card opens the menu', items.count())
    pg.locator('.dkmenu .dkmi', has_text='until').first.click(); pg.wait_for_timeout(900)
    t = pg.locator('.undotoast').inner_text() if pg.locator('.undotoast').count() else ''
    ok('replaces' in t, 'the message says what it replaced', t)
    pg.screenshot(path='/tmp/screens-calm-drop.png')
    # a tray inside a dialog (the playlist editor) stays in the dialog: its Save button is not covered
    pg.evaluate("() => location.hash='signage/playlists'"); pg.wait_for_timeout(2000)
    pg.locator('[data-dg=editpl]').first.click(); pg.wait_for_timeout(1200)
    okb = pg.locator('#mok').bounding_box(); top = pg.evaluate("([x, y]) => { const e = document.elementFromPoint(x, y); return e && (e.id === 'mok' || !!e.closest('#mok')); }", [okb['x'] + okb['width'] / 2, okb['y'] + okb['height'] / 2]) if okb else False
    ok(top, 'the playlist editor\'s Save button is not covered by its drag tray')
    pg.keyboard.press('Escape'); pg.wait_for_timeout(400); pg.evaluate("() => location.hash='signage'"); pg.wait_for_timeout(2000)
    # Reports (note 6): a summary line, one chart with a switch, every control still there
    pg.evaluate("() => location.hash='signage/reports'"); pg.wait_for_timeout(2500)
    ok(pg.locator('.dgsumline').count() == 1, 'Reports: a summary in plain words at the top', pg.locator('.dgsumline').count())
    ok(all(pg.locator(x).count() for x in ['#dgCsv', '#dgPdf', '#dgMail', '#rpS', '#rpQ']), 'Reports: CSV, Print, Weekly email and the filters are all there')
    if pg.locator('.dgchsw').count():
        ok(pg.locator('.dgchday').is_visible() and not pg.locator('.dgchhour').is_visible(), 'Reports: one chart at a time (per day first)')
        pg.locator('[data-ch=hour]').click(); pg.wait_for_timeout(200)
        ok(pg.locator('.dgchhour').is_visible() and not pg.locator('.dgchday').is_visible(), 'Reports: the switch shows plays by hour')
    # Playlist, layout and kiosk cards: Edit and Play now, the rest in More
    pg.evaluate("() => location.hash='signage/playlists'"); pg.wait_for_timeout(2000)
    c = pg.locator('.dgcard').first
    ok(c.locator('[data-dg=editpl]').is_visible() and c.locator('details.dgmore .menu [data-dg=copypl]').count() == 1 and c.locator('.menu [data-dg=delpl]').count() == 1 and c.locator('.menu [data-dg=prev]').count() == 1, 'Playlists: Edit on the card; Preview, Copy, Delete in More')
    n0 = pg.locator('.dgcard').count(); c.locator('details.dgmore > summary').click(); pg.wait_for_timeout(200); c.locator('.menu [data-dg=copypl]').click(); pg.wait_for_timeout(600)
    if pg.locator('#mok').count(): pg.locator('#mok').click(); pg.wait_for_timeout(1500)
    ok(pg.locator('.dgcard').count() == n0 + 1, 'Playlists: Copy from the More menu works', (n0, pg.locator('.dgcard').count()))
    pg.evaluate("() => location.hash='signage/layouts'"); pg.wait_for_timeout(1500)
    ok(pg.locator('.dgcard').first.locator('[data-dg=editly]').is_visible() and pg.locator('.dgcard').first.locator('.menu [data-dg=delly]').count() == 1, 'Layouts: Edit on the card; Delete in More')
    pg.evaluate("() => location.hash='signage'"); pg.wait_for_timeout(2500)
    # Classic look: the old page
    pg.locator('summary.userchip').click(); pg.locator('#lookBtn').click(); pg.wait_for_timeout(1200)
    ok(not pg.evaluate("() => document.documentElement.classList.contains('look-calm')") and pg.locator('.dgpn').count() == 1 and pg.locator('.dgmore').count() == 0, 'Classic look gives the old Screens page back')
    ok(pg.locator('.dgcard').first.locator('[data-dg=shot]').is_visible(), 'Classic: the card buttons are on the card as before')
    pg.locator('summary.userchip').click(); ok(pg.locator('#lookBtn').inner_text() == 'New look', 'the menu offers the new look again'); pg.locator('#lookBtn').click(); pg.wait_for_timeout(800)
    # Arabic
    pg.evaluate("() => localStorage.setItem('wp-lang','ar')"); pg.reload(); pg.wait_for_timeout(2500)
    ok(pg.evaluate("() => document.documentElement.scrollWidth <= innerWidth + 1"), 'Arabic: nothing sticks out')
    tr = pg.locator('.dktray').bounding_box(); ok(tr['x'] < 40, 'Arabic: the panel is on the left', tr)
    pg.locator('#prodSw button').click(); pg.wait_for_timeout(300); bx = pg.locator('#prodPop').bounding_box()
    ok(bx['x'] >= 0 and bx['x'] + bx['width'] <= 1440, 'Arabic: the product menu stays inside the window', bx)
    pg.screenshot(path='/tmp/screens-calm-ar.png')
    pg.evaluate("() => localStorage.setItem('wp-lang','en')")
    ok(not errs, 'no script errors', errs[:3])
    b.close()
print('ALL OK' if not fails else f'{fails} FAILED'); sys.exit(1 if fails else 0)
