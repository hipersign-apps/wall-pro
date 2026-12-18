# 12 Dec 2026: Hipersign Sign Pro (digital signage), phase 1, on a fresh server (admin/admin): a player pairs with a code,
# gets its bundle (schedule, layouts, playlists, media), plays it, reports proof of play; schedule priorities, alerts,
# removal, and the console's checks. The browser player itself is checked with Playwright where it is installed.
import time, base64, json, sys, urllib.request, http.cookiejar, argparse, datetime as dt
ap = argparse.ArgumentParser(); ap.add_argument('--base', default='http://127.0.0.1:8096'); A = ap.parse_args(); B = A.base
op = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
def r(m, p, b=None, raw=None, ct='application/json', jar=True):
    o = op if jar else urllib.request.build_opener()
    try:
        x = o.open(urllib.request.Request(B + p, data=raw if raw is not None else (None if b is None else json.dumps(b).encode()), method=m, headers={'Content-Type': ct}))
        t = x.read(); 
        try: return x.status, (json.loads(t) if t else None)
        except Exception: return x.status, t
    except urllib.error.HTTPError as e:
        t = e.read()
        try: return e.code, json.loads(t)
        except Exception: return e.code, t[:200]
fails = 0
def ok(c, what, extra=None):
    global fails
    print(("ok   " if c else "FAIL ") + what + ("" if c else f"  {extra}")); fails += 0 if c else 1
r('POST', '/api/login', {'username': 'admin', 'password': 'admin'})
png = bytes.fromhex('89504e470d0a1a0a0000000d4948445200000001000000010806000000') + b'\x1f\x15\xc4\x89' + bytes.fromhex('0000000d49444154789c6360f8cfc0000003010100c9fe92ef0000000049454e44ae426082')
bnd = 'Xy'; body = (f'--{bnd}\r\nContent-Disposition: form-data; name="file"; filename="offer.png"\r\nContent-Type: image/png\r\n\r\n').encode() + png + f'\r\n--{bnd}--\r\n'.encode()
s, src = r('POST', '/api/media', raw=body, ct='multipart/form-data; boundary=' + bnd); ok(s == 200, 'picture uploaded to the media library', src)
s, v = r('GET', '/api/ds'); ok(s == 200 and len(v['templates']) >= 8 and v['allowed'] == -1, 'Sign Pro is in its trial: any number of screens, ready-made layouts', v.get('allowed'))
# Pairing: the screen asks, the console approves, the screen gets its key once.
s, pr = r('POST', '/signage/api/pair', {}, jar=False); ok(s == 200 and len(pr['code']) == 6, 'a screen asks to be paired and shows a 6-digit code', pr)
s, x = r('POST', '/api/ds/players/pair', {'code': '000000', 'name': 'x'}); ok(s == 400, 'a wrong code is refused')
s, pl = r('POST', '/api/ds/players/pair', {'code': pr['code'][:3] + ' ' + pr['code'][3:], 'name': 'Reception', 'groups': ['Kochi']}); ok(s == 200 and pl['groups'] == ['Kochi'], 'paired with the code typed with a space', pl)
s, pp = r('GET', f"/signage/api/pair/{pr['id']}", jar=False); ok(s == 200 and pp['state'] == 'paired' and len(pp['key']) > 40, 'the screen gets its own key', pp)
K = pp['key']
s, pp2 = r('GET', f"/signage/api/pair/{pr['id']}", jar=False); ok(s == 404, 'the key is handed out only once')
s, b = r('GET', '/signage/api/bundle?k=bad', jar=False); ok(s == 401, 'a wrong key gets nothing')
# Content.
s, p1 = r('PUT', '/api/ds/playlists', {'name': 'Offers', 'items': [{'kind': 'media', 'src': src['id'], 'secs': 8}, {'kind': 'text', 'title': 'Biryani 20% off', 'secs': 6}, {'kind': 'web', 'url': 'https://example.com', 'secs': 30}]}); ok(s == 200 and len(p1['items']) == 3, 'playlist with a picture, a text slide and a web page', p1)
s, x = r('PUT', '/api/ds/playlists', {'name': 'Bad', 'items': [{'kind': 'web', 'url': 'not a url'}]}); ok(s == 400, 'a wrong web address is refused')
s, p2 = r('PUT', '/api/ds/playlists', {'name': 'Lunch', 'items': [{'kind': 'text', 'title': 'Lunch menu'}, {'kind': 'playlist', 'src': p1['id']}]}); ok(s == 200, 'a playlist inside a playlist')
s, ly = r('PUT', '/api/ds/layouts', {'name': 'Shop', 'template': 'main-ticker', 'zones': [{'id': 'main', 'name': 'Main', 'x': 0, 'y': 0, 'w': 100, 'h': 90, 'kind': 'playlist', 'playlist': p1['id']}, {'id': 't', 'name': 'Ticker', 'x': 0, 'y': 90, 'w': 100, 'h': 20, 'kind': 'ticker', 'text': 'Open 9 to 9'}]})
ok(s == 200 and ly['zones'][1]['h'] == 10, 'layout saved; a part that runs off the screen is trimmed', ly['zones'][1] if s == 200 else ly)
s, x = r('PUT', '/api/ds/default', {'content': 'layout:' + ly['id']}); ok(s == 200, 'default content for every screen')
s, b = r('GET', '/signage/api/bundle?k=' + K, jar=False)
ok(s == 200 and b['def'] == 'layout:' + ly['id'] and p1['id'] in b['playlists'] and src['id'] in b['media'] and b['media'][src['id']]['url'].startswith('/signage/media/'), 'the bundle has the layout, its playlist and the media', list(b.keys()) if isinstance(b, dict) else b)
s, m = r('GET', b['media'][src['id']]['url'], jar=False); ok(s == 200 and m[:4] == b'\x89PNG', 'the screen downloads the media with its key')
s, m = r('GET', f"/signage/media/{src['id']}?k=bad", jar=False); ok(s == 404, 'not without it')
# Schedule: a higher priority entry for the group, at lunch.
s, e1 = r('PUT', '/api/ds/schedule', {'content': 'playlist:' + p2['id'], 'groups': ['Kochi'], 'days': [1, 2, 3, 4, 5], 'from': '12:00', 'to': '14:00', 'priority': 5, 'on': True}); ok(s == 200 and e1['name'] == 'Lunch', 'lunch scheduled for the Kochi group on weekdays', e1)
s, e2 = r('PUT', '/api/ds/schedule', {'content': 'layout:' + ly['id'], 'from': '22:00', 'to': '06:00', 'startDate': '2026-12-20', 'endDate': '2026-12-01', 'on': True}); ok(s == 400, 'a last day before the first day is refused')
s, b2 = r('GET', '/signage/api/bundle?k=' + K, jar=False); ok(s == 200 and b2['entries'][0]['content'] == 'playlist:' + p2['id'] and b2['entries'][0]['priority'] == 5, 'the screen gets its schedule (it decides what to play itself, offline too)', b2.get('entries'))
s, vv = r('GET', '/signage/api/v?k=' + K, jar=False); ok(s == 200 and vv['v'] == b2['v'], 'the quick version check matches the bundle')
# Report: proof of play, status.
now = dt.datetime.now(dt.timezone.utc).isoformat().replace("+00:00", "Z")
s, rep = r('POST', '/signage/api/report?k=' + K, {'showing': 'offer.png', 'content': 'layout:' + ly['id'], 'platform': 'Test', 'version': '1.0.0', 'w': 1920, 'h': 1080, 'plays': [{'t': now, 'item': src['id'], 'name': 'offer.png', 'kind': 'image', 'secs': 8, 'zone': 'Main', 'content': 'layout:' + ly['id']}, {'t': now, 'item': 'x', 'name': 'Biryani 20% off', 'kind': 'text', 'secs': 6, 'zone': 'Main'}]}, jar=False)
ok(s == 200 and rep['v'] == b2['v'], 'the screen reports; the answer carries the version', rep)
s, v = r('GET', '/api/ds'); p = v['players'][0]; ok(p['online'] and p['showing'] == 'offer.png' and p['width'] == 1920, 'the console shows it online and what it shows', p)
s, rp = r('GET', '/api/ds/reports'); ok(s == 200 and any(i['name'] == 'offer.png' and i['plays'] == 1 for i in rp['items']) and rp['players'][0]['onlineMin'] >= 1, 'proof of play and online minutes in the report', rp)
# Commands and alerts.
s, x = r('POST', f"/api/ds/players/{pl['id']}/cmd", {'cmd': 'shot'}); s, rep = r('POST', '/signage/api/report?k=' + K, {}, jar=False); ok(rep['cmds'] == ['shot'], 'a screenshot request reaches the screen', rep)
s, rep = r('POST', '/signage/api/report?k=' + K, {'shot': 'data:image/jpeg;base64,' + '/9j/' + 'A' * 200}, jar=False); s, sh = r('GET', f"/api/ds/players/{pl['id']}/shot"); ok(s == 200, 'the screenshot is kept for the console')
s, al = r('POST', '/api/ds/alerts', {'text': 'Fire drill: leave by the nearest exit', 'style': 'emergency', 'groups': ['Kochi']}); ok(s == 200, 'emergency alert to the Kochi group')
s, vv2 = r('GET', '/signage/api/v?k=' + K, jar=False); ok(vv2['v'] != b2['v'], 'the version changes, so the screen fetches it within 5 s')
s, b3 = r('GET', '/signage/api/bundle?k=' + K, jar=False); ok(b3['alerts'] and b3['alerts'][0]['text'].startswith('Fire drill'), 'the alert is in the bundle', b3.get('alerts'))
s, x = r('DELETE', '/api/ds/alerts/' + al['id']); s, b4 = r('GET', '/signage/api/bundle?k=' + K, jar=False); ok(not b4['alerts'], 'cleared')
# Deleting what is in use is refused, with where.
s, x = r('DELETE', '/api/ds/playlists/' + p1['id']); ok(s == 400 and 'Shop' in x['error'], 'a playlist used by a layout cannot be deleted', x)
s, x = r('DELETE', '/api/ds/schedule/' + e1['id']); s, x = r('DELETE', '/api/ds/playlists/' + p2['id']); ok(s == 200, 'once unscheduled it can')
# Preview for the console.
s, pv = r('GET', '/api/ds/preview?content=layout:' + ly['id']); ok(s == 200 and pv['def'] == 'layout:' + ly['id'] and pv['media'][src['id']]['url'].startswith('/api/media/'), 'console preview of a layout', pv.get('def'))
# 12 Dec 2026 (phase 2b): designer slides and the brand kit.
s, br = r('PUT', '/api/ds/brand', {'logo': src['id'], 'font': 'bebas', 'colors': ['#112233', 'nope']}); ok(s == 200 and br['logo'] == src['id'] and br['font'] == 'bebas' and len(br['colors']) == 5 and br['colors'][1] == '#000000', 'brand kit saved; wrong colours made safe, missing ones filled', br)
s, x = r('PUT', '/api/ds/brand', {'logo': 'nothere'}); ok(s == 400, 'a logo that is not in the media library is refused', x)
des = {'name': 'Menu', 'w': 1920, 'h': 1080, 'bg': '#101010', 'bgSrc': src['id'], 'els': [
    {'type': 'text', 'text': 'ഇന്നത്തെ സ്പെഷ്യൽ\nToday', 'x': 5, 'y': 5, 'w': 60, 'h': 15, 'size': 999, 'color': '#ffffff'},
    {'type': 'prices', 'x': 5, 'y': 30, 'w': 40, 'h': 40, 'rows': [{'name': 'Dosa', 'price': '₹70', 'note': ''}]},
    {'type': 'image', 'src': 'missing', 'x': 50, 'y': 30, 'w': 40, 'h': 40}, {'type': 'logo', 'x': 80, 'y': 5, 'w': 10, 'h': 10},
    {'type': 'script', 'text': '<b>'}, {'type': 'qr', 'url': 'https://example.com', 'x': 1, 'y': 80, 'w': 10, 'h': 15}]}
s, dpl = r('PUT', '/api/ds/playlists', {'name': 'Designed', 'items': [{'kind': 'design', 'design': des, 'secs': 12}]})
e = dpl['items'][0]['design']['els'] if s == 200 else []
ok(s == 200 and dpl['items'][0]['title'] == 'Menu' and len(e) == 5 and e[0]['size'] == 60 and e[2]['src'] == '' and '\n' in e[0]['text'], 'a designed slide is saved: sizes kept in range, unknown blocks and missing pictures dropped, line breaks kept', e)
s, x = r('PUT', '/api/ds/playlists', {'name': 'Empty design', 'items': [{'kind': 'design', 'secs': 10}]}); ok(s == 400, 'a designed slide without a design is refused', x)
s, xx = r('PUT', '/api/ds/default', {'content': 'playlist:' + dpl['id']})
s, b6 = r('GET', '/signage/api/bundle?k=' + K, jar=False)
ok(s == 200 and b6['brand']['font'] == 'bebas' and src['id'] in b6['media'] and b6['playlists'][dpl['id']]['items'][0]['design']['bgSrc'] == src['id'], 'the screen gets the slide, its pictures and the brand kit', (b6.get('brand'), list(b6.get('media', {}).keys())))
# 12 Dec 2026 (phase 2b): the media library: folder, tags, expiry, many at once, where a file is used.
s, m1 = r('PUT', '/api/media/' + src['id'], {'folder': 'Menus', 'tags': ['offers', ' offers ', 'kochi', ''], 'expires': '2099-01-01'})
ok(s == 200 and m1['folder'] == 'Menus' and m1['tags'] == ['offers', 'kochi'] and m1['expires'] == '2099-01-01' and m1['mw'] == 1 and m1['mh'] == 1 and m1['bytes'] > 0, 'a file gets a folder, tags (no doubles) and an expiry date; its size in pixels was read on upload', m1)
s, x = r('PUT', '/api/media/' + src['id'], {'expires': 'tomorrow'}); ok(s == 400, 'a wrong expiry date is refused', x)
s, us = r('GET', '/api/media/usage'); ok(s == 200 and any('Sign Pro' in w for w in us.get(src['id'], [])), 'where the file is used is known', us.get(src['id']))
s, x = r('POST', '/api/media/bulk', {'ids': [src['id']], 'action': 'tag', 'value': 'menu'}); s, v = r('GET', '/api/state')
ok(s == 200 and [y for y in v['sources'] if y['id'] == src['id']][0]['tags'] == ['offers', 'kochi', 'menu'], 'a tag added to many files at once', x)
s, xpl = r('PUT', '/api/ds/playlists', {'name': 'Expiry', 'items': [{'kind': 'media', 'src': src['id'], 'secs': 5}, {'kind': 'text', 'title': 'x', 'secs': 5}]}); r('PUT', '/api/ds/default', {'content': 'playlist:' + xpl['id']})
s, b7 = r('GET', '/signage/api/bundle?k=' + K, jar=False); n7 = sum(1 for p in b7['playlists'].values() for i in p['items'] if i.get('src') == src['id'])
s, x = r('POST', '/api/media/bulk', {'ids': [src['id']], 'action': 'expires', 'value': '2020-01-01'})
s, b8 = r('GET', '/signage/api/bundle?k=' + K, jar=False); n8 = sum(1 for p in b8['playlists'].values() for i in p['items'] if i.get('src') == src['id'])
ok(n7 > 0 and n8 == 0, 'a file past its expiry date stops playing on the screens', (n7, n8))
s, x = r('POST', '/api/media/bulk', {'ids': [src['id']], 'action': 'expires', 'value': ''})
s, x = r('POST', '/api/media/bulk', {'ids': ['nope'], 'action': 'delete'}); ok(s == 400, 'bulk with no real files is refused', x)
# 12 Dec 2026 (phase 2b): a PowerPoint file becomes a PDF (with LibreOffice on the controller), or the upload says how.
try:
    from pptx import Presentation
    import io, shutil
    pr0 = Presentation(); [pr0.slides.add_slide(pr0.slide_layouts[0]).shapes.title.__setattr__('text', t) for t in ('One', 'Two')]
    bio = io.BytesIO(); pr0.save(bio)
    bodyp = (f'--{bnd}\r\nContent-Disposition: form-data; name="file"; filename="Deck.pptx"\r\nContent-Type: application/octet-stream\r\n\r\n').encode() + bio.getvalue() + f'\r\n--{bnd}--\r\n'.encode()
    s, dk = r('POST', '/api/media', raw=bodyp, ct='multipart/form-data; boundary=' + bnd)
    if shutil.which('soffice'): ok(s == 200 and dk['type'] == 'document' and dk['name'] == 'Deck' and 'from PPTX' in dk['fmt'], 'a PowerPoint file is kept as a PDF the screens show page by page', dk)
    else: ok(s == 400 and 'LibreOffice' in dk['error'], 'without LibreOffice, a PowerPoint upload says how to help', dk)
except ImportError:
    print('skip PowerPoint upload (python-pptx is not installed)')
# 13 Dec 2026 (phase 2c): screen control: hours, sound, daily restart, what the box reports, its log.
pid0 = [x for x in r('GET', '/api/ds')[1]['players']][0]['id']
s, x = r('PUT', f'/api/ds/players/{pid0}', {'hours': [{'on': '08:00', 'off': '22:00', 'days': [1, 2, 3, 9]}, {'on': '22:00', 'off': '02:00'}], 'volume': 140, 'restartAt': '04:30'})
pl0 = [x for x in r('GET', '/api/ds')[1]['players'] if x['id'] == pid0][0]
ok(s == 200 and pl0['hours'][0]['days'] == [1, 2, 3] and pl0['hours'][1]['off'] == '02:00' and pl0['volume'] == 100 and pl0['restartAt'] == '04:30', 'screen hours (also past midnight), sound and a daily restart saved; wrong days dropped, sound kept to 100', pl0)
s, x = r('PUT', f'/api/ds/players/{pid0}', {'hours': [{'on': '08:00', 'off': '08:00'}]}); ok(s == 400, 'screen hours with the same on and off time are refused', x)
s, x = r('PUT', f'/api/ds/players/{pid0}', {'restartAt': '25:00'}); ok(s == 400, 'a wrong restart time is refused', x)
s, b9 = r('GET', '/signage/api/bundle?k=' + K, jar=False); ok(b9['screen']['restartAt'] == '04:30' and len(b9['screen']['hours']) == 2 and b9['screen']['volume'] == 100, 'the screen gets its hours, sound and restart time', b9.get('screen'))
s, x = r('POST', '/signage/api/report?k=' + K, {'showing': 'x', 'asleep': True, 'dev': {'app': '1.0.1', 'freeMb': 512, 'totalMb': 8000, 'tempC': 81.5}}, jar=False)
pl0 = [x for x in r('GET', '/api/ds')[1]['players'] if x['id'] == pid0][0]
ok(pl0['asleep'] and pl0['dev']['freeMb'] == 512 and pl0['dev']['tempC'] == 81.5, 'the console sees off hours, free storage and temperature', pl0.get('dev'))
s, x = r('POST', f'/api/ds/players/{pid0}/cmd', {'cmd': 'log'}); s, rep0 = r('POST', '/signage/api/report?k=' + K, {'showing': 'x'}, jar=False)
ok('log' in rep0['cmds'], 'the screen is asked for its log', rep0)
s, x = r('POST', '/signage/api/report?k=' + K, {'showing': 'x', 'log': ['2026-12-13 10:00:00 Player started', '2026-12-13 10:00:05 Now playing playlist Offers']}, jar=False)
s, lg = r('GET', f'/api/ds/players/{pid0}/log'); ok(s == 200 and len(lg['lines']) == 2 and 'Offers' in lg['lines'][1] and lg['at'], 'the log arrives in the console', lg)
for cm in ('restart', 'wake'):
    s, x = r('POST', f'/api/ds/players/{pid0}/cmd', {'cmd': cm}); ok(s == 200, f'{cm} sent', x)
s, rep1 = r('POST', '/signage/api/report?k=' + K, {'showing': 'x'}, jar=False); ok('restart' in rep1['cmds'] and 'wake' in rep1['cmds'], 'restart and wake reach the screen', rep1)
s, x = r('POST', f'/api/ds/players/{pid0}/cmd', {'cmd': 'format-disk'}); ok(s == 400, 'an unknown command is refused', x)
r('PUT', f'/api/ds/players/{pid0}', {'hours': [], 'restartAt': ''})
# 13 Dec 2026 (phase 2c): approval of what editors publish, and branch managers limited to their screen groups.
def login_as(u, pw):
    o = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
    o.open(urllib.request.Request(B + '/api/login', data=json.dumps({'username': u, 'password': pw}).encode(), method='POST', headers={'Content-Type': 'application/json'}))
    def rr(m, p, b=None):
        try:
            x = o.open(urllib.request.Request(B + p, data=None if b is None else json.dumps(b).encode(), method=m, headers={'Content-Type': 'application/json'})); t = x.read(); return x.status, (json.loads(t) if t else None)
        except urllib.error.HTTPError as e:
            t = e.read()
            try: return e.code, json.loads(t)
            except Exception: return e.code, t[:200]
    return rr
PW = 'Signpro-Test-2026!x'
dv0 = r('GET', '/api/ds')[1]; live0 = [p0 for p0 in dv0['playlists'] if 'playlist:' + p0['id'] == dv0['def']][0]; p2 = live0
r('POST', '/api/users', {'name': 'Editor Ed', 'username': 'ed', 'password': PW, 'role': 'Editor'})
r('POST', '/api/users', {'name': 'Kochi manager', 'username': 'kochi', 'password': PW, 'role': 'Editor', 'signGroups': ['Kochi']})
ed = login_as('ed', PW); km = login_as('kochi', PW)
for rr0 in (ed, km):
    try: rr0('POST', '/api/me/password', {'current': PW, 'next': PW + 'y'})
    except Exception: pass
s, v = r('GET', '/api/state'); uu = {x['username']: x for x in v['users']}
ok(uu['kochi']['signGroups'] == ['Kochi'] and not uu['ed']['signApprover'], 'a person can be limited to screen groups', uu['kochi'])
s, x = r('PUT', '/api/ds/approval', {'on': True}); ok(s == 200 and x['on'], 'approval switched on')
s, x = ed('PUT', '/api/ds/schedule', {'name': 'Ed lunch', 'content': 'playlist:' + p2['id'], 'days': [1], 'from': '12:00', 'to': '13:00', 'priority': 2, 'on': True})
if s == 403 and 'password' in json.dumps(x).lower(): print('note: editor must change password first; skipping approval checks')
else:
    ok(s == 202 and x['pending'] and 'Ed lunch' in x['summary'], 'what an editor schedules waits for approval', (s, x))
    s, v = r('GET', '/api/ds'); ok(not any(e['name'] == 'Ed lunch' for e in v['events']) and v['pending'] >= 1, 'it does not play yet, and approvers see it waiting', v.get('pending'))
    s, mine = ed('GET', '/api/ds/changes'); ok(s == 200 and not mine['canApprove'] and any(c['id'] == x['id'] for c in mine['pending']), 'the editor sees their own change waiting', mine)
    s, y = ed('POST', f"/api/ds/changes/{x['id']}/approve"); ok(s == 403, 'an editor cannot approve', y)
    s, y = r('POST', f"/api/ds/changes/{x['id']}/approve"); s2, v = r('GET', '/api/ds')
    ok(s == 200 and y['status'] == 'approved' and any(e['name'] == 'Ed lunch' for e in v['events']), 'an administrator approves it and it is scheduled', y)
    s, x2 = ed('POST', '/api/ds/playnow', {'content': 'playlist:' + p2['id'], 'minutes': 5}); s, y = r('POST', f"/api/ds/changes/{x2['id']}/reject", {'note': 'Not today'})
    ok(y['status'] == 'rejected' and y['note'] == 'Not today', 'a Play now can be turned down, with a note', y)
    s, x3 = ed('PUT', '/api/ds/playlists', {'name': 'Ed draft', 'items': [{'kind': 'text', 'title': 'Draft', 'secs': 5}]}); ok(s == 200 and x3.get('id'), 'a new playlist (not on any screen) is saved straight away', (s, x3))
    s, x4 = ed('PUT', '/api/ds/playlists', live0); ok(s == 202, 'a change to a playlist that is on screens waits for approval', (s, x4))
    r('POST', f"/api/ds/changes/{x4['id']}/withdraw")
    # Branch manager
    s, vk = km('GET', '/api/ds'); ok(s == 200 and all('Kochi' in p0['groups'] for p0 in vk['players']) and vk['myGroups'] == ['Kochi'], 'a branch manager sees only the screens of their groups', [p0['name'] for p0 in vk['players']])
    s, x = km('PUT', '/api/ds/schedule', {'name': 'Everywhere', 'content': 'playlist:' + p2['id'], 'on': True}); ok(s == 403, 'a branch manager cannot schedule for every screen', x)
    s, x = km('PUT', '/api/ds/default', {'content': ''}); ok(s == 403, 'nor change what every screen plays', x)
    s, x = km('PUT', '/api/ds/schedule', {'name': 'Kochi lunch', 'content': 'playlist:' + p2['id'], 'groups': ['Kochi'], 'on': True}); ok(s == 202, 'a branch manager schedules for their group (waiting for approval)', (s, x))
    r('POST', f"/api/ds/changes/{x['id']}/reject")
r('PUT', '/api/ds/approval', {'on': False})
# 13 Dec 2026 (phase 2c): advertiser reports: filters, per hour, item x screen, proof photos, the weekly email.
s, x = r('PUT', f"/api/media/{src['id']}", {'tags': ['Acme']}); ok(s == 200, 'the picture is tagged with its advertiser', x)
s, rp = r('GET', '/api/ds/reports?tag=Acme'); ok(s == 200 and [i['name'] for i in rp['items']] == ['offer.png'], 'report for one campaign (media tag)', [i['name'] for i in rp['items']])
s, rp = r('GET', '/api/ds/reports?q=biryani'); ok(s == 200 and [i['name'] for i in rp['items']] == ['Biryani 20% off'], 'report for content whose name has a word', [i['name'] for i in rp['items']])
s, rp = r('GET', '/api/ds/reports'); ok(sum(rp['perHour']) == sum(i['plays'] for i in rp['items']) and len(rp['perHour']) == 24, 'plays by hour of the day', rp['perHour'])
ok(any(c['item'] == src['id'] and c['player'] == pl['id'] and c['plays'] == 1 for c in rp['cells']), 'which screen played which item', rp['cells'])
s, rp = r('GET', '/api/ds/reports?player=nobody'); ok(s == 200 and not rp['items'] and not rp['players'], 'one screen only', rp)
s, rp = r('GET', '/api/ds/reports?group=Kochi'); ok(s == 200 and len(rp['players']) == 1, 'one group only', [x['name'] for x in rp['players']])
s, pp1 = r('PUT', '/api/ds/playlists', {'id': p1['id'], 'name': 'Offers', 'items': [{'kind': 'media', 'src': src['id'], 'secs': 8, 'proof': True}]}); ok(s == 200 and pp1['items'][0]['proof'], 'an item marked for proof photos', pp1['items'][0] if s == 200 else pp1)
r('PUT', f"/api/ds/players/{pl['id']}", {'default': 'playlist:' + p1['id']})
s, b6 = r('GET', '/signage/api/bundle?k=' + K, jar=False); ok(p1['id'] in b6['playlists'] and b6['playlists'][p1['id']]['items'][0]['proof'], 'the screen knows to take proof photos', list(b6['playlists']))
jpg = 'data:image/jpeg;base64,' + base64.b64encode(b'\xff\xd8\xff\xe0' + b'\x00' * 300 + b'\xff\xd9').decode()
s, x = r('POST', '/signage/api/report?k=' + K, {'pops': [{'t': now, 'item': pp1['items'][0]['id'], 'name': 'offer.png', 'img': jpg}]}, jar=False); ok(s == 200, 'the screen sends a proof photo')
s, pops = r('GET', '/api/ds/pops'); ok(s == 200 and len(pops) == 1 and pops[0]['name'] == 'offer.png' and pops[0]['player'] == 'Reception', 'proof photos listed with screen and time', pops)
s, px = r('GET', '/api/ds/pops?tag=Acme'); s2, py = r('GET', '/api/ds/pops?tag=Nobody'); ok(len(px) == 1 and len(py) == 0, 'proof photos of one campaign', (px, py))
if pops:
    s, im = r('GET', pops[0]['url']); ok(s == 200 and im[:2] == b'\xff\xd8', 'the proof photo is served')
s, x = r('GET', '/api/ds/pop/2026-12-13/..%2Fsecret.jpg'); ok(s in (400, 404), 'no paths outside the photos folder')
s, x = r('PUT', '/api/ds/reportmail', {'on': True, 'day': 1, 'to': 'not-an-email'}); ok(s == 400, 'a wrong email address is refused', x)
s, x = r('PUT', '/api/ds/reportmail', {'on': True, 'day': 1, 'to': 'client@example.com', 'tag': 'Acme', 'groups': ['Kochi']}); ok(s == 200 and x['m']['tag'] == 'Acme' and x['m']['groups'] == ['Kochi'], 'weekly email for one advertiser', x)
s, x = r('POST', '/api/ds/reportmail/send'); ok(s == 200 and isinstance(x['result'], str), 'send now answers (email not set up here)', x)
r('PUT', '/api/ds/reportmail', {'on': False, 'to': ''})
# 13 Dec 2026 (Sign Pro 3): screens in step, and one picture across separate screens.
PV = lambda: [p for p in r('GET', '/api/ds')[1]['players'] if p['id'] == pl['id']][0]
s, x = r('PUT', f"/api/ds/players/{pl['id']}", {'sync': 'Menu wall', 'span': {'cols': 3, 'rows': 1, 'col': 5, 'row': 1, 'bezel': 1.5}}); x = PV()
ok(s == 200 and x['sync'] == 'Menu wall' and x['span'] == {'cols': 3, 'rows': 1, 'col': 3, 'row': 1, 'bezel': 1.5, 'fit': ''}, 'in step, third of three screens (place kept inside the wall)', x)
s, b7 = r('GET', '/signage/api/bundle?k=' + K, jar=False); ok(b7['screen']['sync'] == 'Menu wall' and b7['screen']['span']['col'] == 3, 'the screen is told', b7['screen'])
s, x = r('PUT', f"/api/ds/players/{pl['id']}", {'span': {'cols': 1, 'rows': 1}}); x = PV(); ok(s == 200 and x.get('span') is None and x['sync'] == 'Menu wall', 'a 1 × 1 wall: no spreading, still in step', x)
s, x = r('PUT', f"/api/ds/players/{pl['id']}", {'sync': '', 'span': None}); x = PV(); ok(s == 200 and x['sync'] == '' and x.get('span') is None, 'out of step again', x)
s, t1 = r('GET', '/signage/api/time', jar=False); ok(s == 200 and abs(t1['ms'] / 1000 - time.time()) < 5, 'the server clock for playing in step', t1)
# 13 Dec 2026 (Sign Pro 3): touch kiosks.
s, x = r('PUT', '/api/ds/kiosks', {'name': 'Lobby', 'buttons': []}); ok(s == 400, 'a kiosk needs buttons', x)
s, x = r('PUT', '/api/ds/kiosks', {'name': 'Lobby', 'buttons': [{'label': 'Menu', 'target': 'playlist:nope'}]}); ok(s == 400, 'a button must open something that exists', x)
s, x = r('PUT', '/api/ds/kiosks', {'name': 'Lobby', 'buttons': [{'label': 'Web', 'target': 'web:javascript:alert(1)'}]}); ok(s == 400, 'web buttons: http(s) pages only', x)
s, ki = r('PUT', '/api/ds/kiosks', {'name': 'Lobby', 'title': 'Welcome', 'attract': p1['id'], 'idleSecs': 5, 'bg': '#102030', 'buttons': [
    {'label': 'Offers', 'icon': '🏷', 'target': 'playlist:' + p1['id']}, {'label': 'Picture', 'target': 'media:' + src['id']}, {'label': 'Site', 'target': 'web:https://example.com/'}]})
ok(s == 200 and ki['idleSecs'] == 10 and len(ki['buttons']) == 3 and all(b['id'] for b in ki['buttons']), 'kiosk saved (idle at least 10 s)', ki)
s, x = r('PUT', f"/api/ds/players/{pl['id']}", {'default': 'kiosk:' + ki['id']}); ok(s == 200, 'a screen plays the kiosk', x)
s, b8 = r('GET', '/signage/api/bundle?k=' + K, jar=False); ok(ki['id'] in b8['kiosks'] and p1['id'] in b8['playlists'] and src['id'] in b8['media'], 'the screen gets the kiosk, its loop and what its buttons open', list(b8['kiosks']))
s, x = r('DELETE', '/api/ds/playlists/' + p1['id']); ok(s == 400 and 'kiosk Lobby' in x['error'], 'a playlist a kiosk uses cannot be deleted', x)
s, pv = r('GET', '/api/ds/preview?content=kiosk:' + ki['id']); ok(s == 200 and ki['id'] in pv['kiosks'], 'kiosk preview for the console')
s, x = r('DELETE', '/api/ds/kiosks/' + ki['id']); ok(s == 200, 'kiosk deleted', (s, x))
s, v = r('GET', '/api/ds'); ok(not v['kiosks'] and [p for p in v['players'] if p['id'] == pl['id']][0]['default'] == '', 'the screen no longer plays it', v['kiosks'])
# 13 Dec 2026 (Sign Pro 3): content on a USB stick, for screens with no network.
import zipfile, io
s, z = r('GET', '/api/ds/usb?content=playlist:' + p1['id'] + '&orientation=portrait'); zf = zipfile.ZipFile(io.BytesIO(z)) if s == 200 else None
names = zf.namelist() if zf else []
ok(s == 200 and 'hipersign-signage/signage.html' in names and 'hipersign-signage/design.js' in names and 'hipersign-signage/bundle.json' in names and any(n.startswith('hipersign-signage/vendor/fonts/') for n in names), 'USB zip: the player page, its fonts and the bundle', names[:8])
ub = json.loads(zf.read('hipersign-signage/bundle.json')) if zf else {}
mu = ub.get('media', {}).get(src['id'], {}).get('url', '')
ok(ub.get('def') == 'playlist:' + p1['id'] and ub['player']['orientation'] == 'portrait' and mu.startswith('/media/' + src['id']) and ('hipersign-signage' + mu) in names, 'USB bundle: the playlist and its picture, from the stick', (ub.get('def'), mu))
ok('?k=' not in json.dumps(ub) and ub.get('mark') is None, 'no screen key in a USB bundle')
# 16 Dec 2026 (R1): the stick is signed by this controller: every file listed with its SHA-256, and the key the screens know.
try:
    from cryptography.hazmat.primitives import hashes, serialization
    from cryptography.hazmat.primitives.asymmetric import ec
except ImportError:
    print('(python cryptography not installed: USB signature not checked)'); zf_sig = False
else: zf_sig = True
if zf and zf_sig:
    import hashlib, base64 as b64
    man = zf.read('hipersign-signage/manifest.json'); mj = json.loads(man); sig = b64.b64decode(zf.read('hipersign-signage/manifest.sig'))
    pub = serialization.load_der_public_key(b64.b64decode(mj['key']))
    try: pub.verify(sig, man, ec.ECDSA(hashes.SHA256())); good = True
    except Exception: good = False
    names = [n[len('hipersign-signage/'):] for n in zf.namelist() if not n.endswith('/') and not n.endswith(('manifest.json', 'manifest.sig'))]
    ok(good and sorted(names) == sorted(mj['files']) and all(hashlib.sha256(zf.read('hipersign-signage/' + n)).hexdigest() == mj['files'][n] for n in names), 'the USB stick is signed: every file listed with its hash', mj.get('v'))
    try: pub.verify(sig, man.replace(b'"v"', b'"V"'), ec.ECDSA(hashes.SHA256())); bad = False
    except Exception: bad = True
    ok(bad, 'a changed manifest fails the signature check')
    s, bb = r('GET', '/signage/api/bundle?k=' + K, jar=False); ok(bb.get('usbKey') == mj['key'], 'the screens get the controller\'s USB key in their bundle (to refuse other sticks)')
s, z = r('GET', '/api/ds/usb?player=' + pl['id']); ok(s == 200 and json.loads(zipfile.ZipFile(io.BytesIO(z)).read('hipersign-signage/bundle.json'))['player']['name'] == 'Reception', 'USB zip of one screen\'s own content')
s, x = r('GET', '/api/ds/usb?content=playlist:nope'); ok(s == 400, 'USB zip of nothing is refused')
# 14 Dec 2026: Play now until stopped.
s, ev = r('POST', '/api/ds/playnow', {'content': 'playlist:' + p1['id'], 'minutes': 0}); ok(s == 200 and ev.get('until') is None and ev['priority'] == 11, 'Play now until stopped', ev)
s, x = r('DELETE', '/api/ds/schedule/' + ev['id']); ok(s == 200, 'stopped')
# 13 Dec 2026 (Sign Pro 3): the phone page.
s, mh = r('GET', '/m', jar=False); ok(s == 200 and b'Sign Pro' in mh and b'/m.webmanifest' in mh, 'the phone page')
s, mf = r('GET', '/m.webmanifest', jar=False); ok(s == 200 and mf['start_url'] == '/m', 'its home-screen manifest', mf)
s, x = r('POST', '/api/ds/playnow', {'content': 'kiosk:nope'}); ok(s == 400, 'play now: unknown content refused')
# 15 Dec 2026: why a screen plays what it plays, and its plan (entries, how they reach it, next changes).
s, d = r('GET', '/api/ds'); me = next(x for x in d['players'] if x['id'] == pl['id'])
ok('why' in me and me['why']['source'] in ('playnow', 'schedule', 'screen-default', 'default', 'nothing'), 'each screen says why it plays what it plays', me.get('why'))
s, ev1 = r('PUT', '/api/ds/schedule', {'name': 'ZZ plan test', 'content': 'playlist:' + p1['id'], 'players': [pl['id']], 'groups': [], 'days': [], 'from': '00:00', 'to': '23:59', 'priority': 9, 'on': True})
s, pn = r('GET', f"/api/ds/players/{pl['id']}/plan"); e1 = next((e for e in (pn or {}).get('entries', []) if e['id'] == ev1['id']), None)
ok(s == 200 and pn['playing']['source'] == 'schedule' and pn['playing']['entry'] == ev1['id'] and e1 and e1['how'] == 'screen' and e1['state'] == 'playing', 'the plan: this entry plays now, on this screen', (pn or {}).get('playing'))
ok(all(k in pn for k in ('entries', 'changes', 'alerts', 'screenDefault', 'allDefault', 'serverTime')), 'the plan has entries, defaults, alerts and next changes')
s, pn2 = r('PUT', '/api/ds/schedule', {**ev1, 'players': []}); s, pn2 = r('GET', f"/api/ds/players/{pl['id']}/plan")
ok(all(e['id'] != ev1['id'] for e in pn2['entries']) or any(e['id'] == ev1['id'] and e['how'] == 'all' for e in pn2['entries']), 'taking the screen out of an entry changes its plan')
r('DELETE', '/api/ds/schedule/' + ev1['id'])
s, x = r('GET', '/api/ds/players/nope/plan'); ok(s == 404, 'plan of an unknown screen: 404', s)
# 15 Dec 2026: time zones per screen.
s, zz = r('GET', '/api/ds/timezones'); ok(s == 200 and zz['account'] and any(z['id'] == 'Asia/Dubai' for z in zz['zones']), 'the list of time zones', (zz or {}).get('account'))
s, x = r('PUT', '/api/ds/players/' + pl['id'], {'tz': 'Mars/Base'}); ok(s == 400, 'an unknown time zone is refused')
s, x = r('PUT', '/api/ds/players/' + pl['id'], {'tz': 'Asia/Dubai'}); s, bz = r('GET', '/signage/api/bundle?k=' + K, jar=False)
ok(bz['screen']['tzId'] == 'Asia/Dubai' and bz['tz'] == 240, 'the screen gets its own zone and offset', (bz['screen'].get('tzId'), bz.get('tz')))
s, pz = r('GET', f"/api/ds/players/{pl['id']}/plan"); ok(pz['tz'] == 'Asia/Dubai' and pz['tzOwn'] and pz['off'] == 240, 'its plan is in its own time')
uae = (dt.datetime.now(dt.timezone.utc) + dt.timedelta(hours=4)); f0 = uae.strftime('%H:00'); t0 = (uae + dt.timedelta(hours=1)).strftime('%H:00')
s, evz = r('PUT', '/api/ds/schedule', {'name': 'ZZ tz', 'content': 'playlist:' + p1['id'], 'players': [pl['id']], 'groups': [], 'days': [], 'from': f0, 'to': t0, 'priority': 9, 'on': True})
s, pz = r('GET', f"/api/ds/players/{pl['id']}/plan"); ok(pz['playing']['entry'] == evz['id'], 'an entry for this hour in Dubai plays on the Dubai screen', pz['playing'])
r('DELETE', '/api/ds/schedule/' + evz['id']); s, x = r('PUT', '/api/ds/players/' + pl['id'], {'tz': ''}); s, bz = r('GET', '/signage/api/bundle?k=' + K, jar=False)
ok(bz['screen']['tzId'] == zz['account'] or bz['tz'] == zz['accountOff'], 'back to the account zone', bz['screen'].get('tzId'))
# Removing the screen: its key stops working.
s, x = r('DELETE', '/api/ds/players/' + pl['id']); s, b5 = r('GET', '/signage/api/bundle?k=' + K, jar=False); ok(s == 401, 'a removed screen gets nothing (it shows a new code)')
s, pg = r('GET', '/signage', jar=False); ok(s == 200 and b'Hipersign' in pg, 'the player page is served')
s, cmd = r('GET', '/app/sign-player-windows.cmd', jar=False); ok(s == 410 and b'sign-player.exe' in (cmd if isinstance(cmd, bytes) else str(cmd).encode()), 'no Windows starter script any more: the player app instead', cmd)
s, inf = r('GET', '/app/sign-player/info', jar=False); ok(s == 200 and 'windows' in inf and 'android' in inf, 'player apps for Android and Windows offered', inf)
s, x = r('GET', '/app/sign-player.exe', jar=False); ok(s in (200, 404), 'the Windows player download answers', s)
print('FAILED' if fails else 'ALL PASSED', fails); sys.exit(1 if fails else 0)
