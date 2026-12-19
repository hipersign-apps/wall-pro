# 19 Dec 2026 (Adipoly): touch kiosks with more design options and portrait; media library folders made first, with
# files kept in them. On a fresh server (admin/admin) at http://127.0.0.1:8096.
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
def upload(name, folder=''):
    bnd = 'Xy'; body = (f'--{bnd}\r\nContent-Disposition: form-data; name="file"; filename="{name}"\r\nContent-Type: image/png\r\n\r\n').encode() + png + f'\r\n'.encode()
    if folder: body += f'--{bnd}\r\nContent-Disposition: form-data; name="folder"\r\n\r\n{folder}\r\n'.encode()
    body += f'--{bnd}--\r\n'.encode()
    s, x = r('POST', '/api/media', raw=body, ct='multipart/form-data; boundary=' + bnd); return x['id']
m1, m2 = upload('banner.png'), upload('burger.png')
s, pl = r('PUT', '/api/ds/playlists', {'name': 'Menu', 'items': [{'kind': 'text', 'title': 'One', 'secs': 6}]})

# ---- kiosk design: saved, kept within limits, its pictures go to the screens ----
design = {'shape': 'portrait', 'theme': 'glass', 'style': 'list', 'columns': 1, 'hero': True, 'corners': 'round', 'gap': 'wide', 'textPct': 120, 'iconPct': 150, 'font': 'serif', 'align': 'left',
          'clock': True, 'banner': m1, 'bg2': '#4c1d95', 'dim': 40, 'footer': 'Ask our staff', 'homePos': 'top-right', 'homeLabel': 'Back', 'hint': 'Tap to start', 'motion': 'pop'}
s, k = r('PUT', '/api/ds/kiosks', {'name': 'Tall kiosk', 'title': 'Welcome', 'bg': '#0b1020', 'fg': '#ffffff', 'accent': '#7c3aed', 'logo': False, 'idleSecs': 60, 'design': design,
    'buttons': [{'label': 'Menu', 'icon': '🍽', 'target': 'playlist:' + pl['id'], 'image': m2}, {'label': 'Offers', 'icon': '🏷', 'target': 'media:' + m2}, {'label': 'Find us', 'icon': '🗺', 'target': 'web:https://example.com'}]})
ok(s == 200 and k['design']['style'] == 'list' and k['design']['shape'] == 'portrait' and k['buttons'][0]['image'] == m2 and k['design']['banner'] == m1, 'a kiosk saves its design (portrait, list, banner, button picture)', k if s != 200 else k['design'])
s, k2 = r('PUT', '/api/ds/kiosks', {'name': 'Odd', 'buttons': [{'label': 'A', 'target': 'playlist:' + pl['id']}], 'design': {'shape': 'round', 'style': 'x', 'columns': 99, 'textPct': 999, 'dim': 500, 'banner': 'nope'}})
ok(s == 200 and k2['design']['shape'] == 'any' and k2['design']['style'] == 'tile' and k2['design']['columns'] == 6 and k2['design']['textPct'] == 150 and k2['design']['dim'] == 80 and k2['design']['banner'] == '', 'wrong design values are put back within limits', k2.get('design') if isinstance(k2, dict) else k2)
s, old = r('PUT', '/api/ds/kiosks', {'name': 'Plain', 'buttons': [{'label': 'A', 'target': 'playlist:' + pl['id']}]})
ok(s == 200 and old['design']['style'] == 'tile' and old['design']['shape'] == 'any', 'a kiosk saved without a design gets the plain one (as before)')
s, pv = r('POST', '/api/ds/preview/kiosk', {'name': 'Draft', 'title': 'Draft', 'design': design, 'buttons': [{'label': 'Menu', 'image': m2}]})
ok(s == 200 and pv['def'] == 'kiosk:draft' and m1 in pv['media'] and m2 in pv['media'] and pv['kiosks']['draft']['design']['style'] == 'list', 'the live preview gets the unsaved kiosk with its pictures', pv if s != 200 else list(pv['media']))

with sync_playwright() as p:
    b = p.chromium.launch(executable_path='/usr/bin/google-chrome', args=['--no-sandbox'])
    errs = []
    # The kiosk on a landscape screen: the portrait page centred, in the list style, with its parts.
    s, pr = r('POST', '/signage/api/pair', {}, jar=False); s, pp = r('POST', '/api/ds/players/pair', {'code': pr['code'], 'name': 'Lobby'}); s, kk = r('GET', f"/signage/api/pair/{pr['id']}", jar=False)
    r('PUT', '/api/ds/players/' + pp['id'], {'default': 'kiosk:' + k['id']})
    pg = b.new_page(viewport={'width': 1280, 'height': 720}); pg.on('pageerror', lambda e: errs.append(str(e)))
    pg.goto(B + '/signage'); pg.evaluate(f"localStorage.setItem('hsds.key', {json.dumps(kk['key'])})"); pg.reload(); pg.wait_for_timeout(4000)
    fr = pg.evaluate("() => { const f = document.querySelector('.kframe'); if (!f) return null; const r = f.getBoundingClientRect(); return { w: r.width, h: r.height, x: r.left, cls: f.className } }")
    ok(fr and abs(fr['w'] - 405) < 3 and fr['h'] == 720 and abs(fr['x'] - 437.5) < 3, 'a portrait kiosk on a landscape screen: a 9:16 page, centred', fr)
    ok(fr and all(c in fr['cls'] for c in ['ks-list', 'kc-round', 'kg-wide', 'kf-serif', 'ka-left', 'km-pop', 'kh-top-right']), 'the design is applied (list, round, wide, classic letters, left title, pop, Home top right)', fr)
    hm = pg.evaluate("() => ({ hero: !!document.querySelector('.kbtn.khero'), clock: /^\\d\\d:\\d\\d$/.test((document.querySelector('.kclock') || {}).textContent || ''), foot: (document.querySelector('.kfoot') || {}).textContent, banner: !!document.querySelector('.kbanner'), img: !!document.querySelector('.kbtn .kim'), cols: document.querySelector('.kgrid').style.gridTemplateColumns })")
    ok(hm['hero'] and hm['clock'] and hm['foot'] == 'Ask our staff' and hm['banner'] and hm['img'] and hm['cols'] == 'repeat(1, 1fr)', 'large first button, clock, bottom line, banner and the button picture are drawn', hm)
    pg.locator('.kbtn').nth(1).click(); pg.wait_for_timeout(800)
    ok(pg.inner_text('.khome-btn').strip().endswith('Back'), 'an opened button shows the Home button with its own label', pg.inner_text('.khome-btn') if pg.locator('.khome-btn').count() else '')
    # On a portrait screen the same kiosk fills it.
    pg.set_viewport_size({'width': 720, 'height': 1280}); pg.wait_for_timeout(1200)
    fr = pg.evaluate("() => { const r = document.querySelector('.kframe').getBoundingClientRect(); return { w: r.width, h: r.height } }")
    ok(fr['w'] == 720 and fr['h'] == 1280, 'on a portrait screen it fills the screen', fr)

    # The kiosk editor: ready-made looks, shape, live preview.
    cp = b.new_page(viewport={'width': 1500, 'height': 950}); cp.on('pageerror', lambda e: errs.append(str(e)))
    cp.goto(B + '/'); cp.evaluate("() => fetch('/api/login',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({username:'admin',password:'admin'})})")
    cp.reload(); cp.wait_for_timeout(1500); cp.evaluate("() => location.hash='signage/kiosks'"); cp.wait_for_timeout(1500)
    cp.locator(f'[data-dg=editki][data-id="{old["id"]}"]').click(); cp.wait_for_timeout(2500)
    fl = cp.frame_locator('#kiPvF')
    ok(fl.locator('.kbtn').count() == 1, 'the editor shows a live preview drawn by the player itself')
    cp.locator('[data-theme=clean]').click(); cp.wait_for_timeout(1200)
    st = fl.locator('.kframe').get_attribute('class') or ''
    ok('ks-card' in st and cp.input_value('#kiBg') == '#f1f5f9', 'a ready-made look (Clean white) changes the colours and the button style, and the preview follows', st)
    cp.locator('#kdShape [data-v=portrait]').click(); cp.wait_for_timeout(1200)
    box = cp.evaluate("() => { const r = document.querySelector('#kiPvBox').getBoundingClientRect(); return r.height > r.width }")
    ok(box and cp.locator('#kdPvOn [data-v=portrait].on').count() == 1, 'choosing Portrait turns the preview into a portrait screen')
    cp.fill('#kdFoot', 'Wi-Fi: Guest'); cp.wait_for_timeout(1000)
    ok(fl.locator('.kfoot').inner_text() == 'Wi-Fi: Guest', 'typing a bottom line shows in the preview at once')
    cp.click('#mok'); cp.wait_for_timeout(1200)
    s, ds = r('GET', '/api/ds'); sv = next(x for x in ds['kiosks'] if x['id'] == old['id'])
    ok(sv['design']['style'] == 'card' and sv['design']['shape'] == 'portrait' and sv['design']['footer'] == 'Wi-Fi: Guest' and sv['bg'] == '#f1f5f9', 'Save keeps the design', sv['design'])

    # ---- media library folders ----
    cp.evaluate("() => location.hash='media'"); cp.wait_for_timeout(1500)
    ok(cp.locator('.mfnew').count() == 1, 'the library opens on its folders, with "New folder"')
    cp.locator('.mfnew').click(); cp.fill('#nfN', 'Offers'); cp.click('#mok'); cp.wait_for_timeout(1200)
    ok(cp.locator('.mfold[data-mopen="Offers"]').count() == 1 and 'Empty' in cp.inner_text('.mfold[data-mopen="Offers"]'), 'a new folder is made while empty and shows as a folder', cp.inner_text('.mfolders'))
    s, fs = r('GET', '/api/media/folders'); ok(s == 200 and 'Offers' in fs, 'the controller keeps the empty folder', fs)
    s, x = r('POST', '/api/media/folders', {'name': 'offers'}); ok(s == 400, 'the same name twice is refused')
    cp.locator('.mfold[data-mopen="Offers"]').click(); cp.wait_for_timeout(800)
    ok(cp.locator('.mcrumb').count() == 1 and 'Offers' in cp.inner_text('.mcrumb') and cp.locator('.mcard').count() == 0, 'opening the folder: its name, back to the library, and its (no) files')
    cp.set_input_files('#mUp', files=[{'name': 'deal.png', 'mimeType': 'image/png', 'buffer': png}]); cp.wait_for_timeout(2500)
    s, st = r('GET', '/api/state'); deal = next((x for x in st['sources'] if x['name'].startswith('deal')), None)
    ok(deal and deal.get('folder') == 'Offers' and cp.locator('.mcard').count() == 1, 'a file uploaded inside the folder is kept in it', deal)
    cp.locator('[data-mren]').click(); cp.fill('#mrN', 'Deals'); cp.click('#mok'); cp.wait_for_timeout(1500)
    s, st = r('GET', '/api/state'); deal = next(x for x in st['sources'] if x['id'] == deal['id'])
    ok(deal.get('folder') == 'Deals' and 'Deals' in cp.inner_text('.mcrumb'), 'rename: the folder and its files take the new name', deal.get('folder'))
    cp.locator('[data-mup]').click(); cp.wait_for_timeout(800)
    ok(cp.locator('.mfold[data-mopen="Deals"]').count() == 1 and cp.locator('.mcard').count() == 2 and 'Files not in a folder' in cp.inner_text('.mfhead'), 'back at the top: the folder, then the files not in a folder', cp.locator('.mcard').count())
    cp.locator('.mfold[data-mopen="Deals"]').click(); cp.wait_for_timeout(600)
    cp.locator('[data-mdel]').click(); cp.wait_for_timeout(400); cp.locator('.askmask [data-yes]').click(); cp.wait_for_timeout(1500)
    s, st = r('GET', '/api/state'); deal = next((x for x in st['sources'] if x['id'] == deal['id']), None); s, fs = r('GET', '/api/media/folders')
    ok(deal and not deal.get('folder') and 'Deals' not in fs, 'remove the folder: its file stays in the library, out of any folder', [deal, fs])
    cp.locator('[data-mflat]').first.click(); cp.wait_for_timeout(600)
    ok(cp.locator('.mcard').count() == 3, '"Show every file": all files at once', cp.locator('.mcard').count())
    ok(not errs, 'no script errors', errs[:3])
    b.close()
print('ALL OK' if not fails else f'{fails} FAILED'); sys.exit(1 if fails else 0)
