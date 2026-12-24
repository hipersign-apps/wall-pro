# 24 Dec 2026: Sign Pro display groups as their own list, on a fresh server (admin/admin):
# "+ New group" with ticked screens (also with none), rename everywhere, choose screens, delete (screens stay), Undo,
# refusal while a schedule uses the group, branch managers can't, and the console windows.
import json, os, sys, urllib.request, http.cookiejar
from playwright.sync_api import sync_playwright

B = os.environ.get('WP_URL', 'http://127.0.0.1:8096')
jar = http.cookiejar.CookieJar(); op = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(jar))
fails = []
def ok(c, m, x=None):
    print(('ok   ' if c else 'FAIL ') + m + ('' if c else f'  {x}')); c or fails.append(m)
def r(m, path, body=None, o=op):
    q = urllib.request.Request(B + path, data=None if body is None else json.dumps(body).encode(), method=m, headers={'Content-Type': 'application/json'})
    try:
        with o.open(q) as f: t = f.read(); return f.status, (json.loads(t) if t else None)
    except urllib.error.HTTPError as e:
        t = e.read();
        try: return e.code, json.loads(t)
        except Exception: return e.code, t.decode(errors='replace')
def quote(s): return urllib.request.quote(s, safe='')

ok(r('POST', '/api/login', {'username': 'admin', 'password': 'admin'})[0] == 200, 'signed in')
ids = []
for n in ['Reception', 'Cafe menu', 'Lift lobby', 'Car park']:
    s, pr = r('POST', '/signage/api/pair', {}); s, pl = r('POST', '/api/ds/players/pair', {'code': pr['code'], 'name': n, 'groups': []}); ids.append(pl['id'])
def G(): return r('GET', '/api/ds')[1]
def members(g): return sorted(p['name'] for p in G()['players'] if g in p['groups'])

s, x = r('POST', '/api/ds/groups', {'name': 'Kochi branch', 'players': ids[:2]}); ok(s == 200 and x['screens'] == 2, 'a new group with two screens', x)
ok(members('Kochi branch') == ['Cafe menu', 'Reception'], 'its screens are in it')
s, x = r('POST', '/api/ds/groups', {'name': 'Future shop', 'players': []}); ok(s == 200, 'a group with no screens yet')
ok('Future shop' in G()['groups'], 'an empty group is kept in the list')
s, x = r('POST', '/api/ds/groups', {'name': 'kochi BRANCH'}); ok(s == 400 and 'already' in x['error'], 'the same name twice is refused', x)
s, x = r('POST', '/api/ds/groups', {'name': '  '}); ok(s == 400, 'an empty name is refused')
s, x = r('PUT', '/api/ds/groups/' + quote('Kochi branch') + '/screens', {'players': [ids[1], ids[2]]}); ok(s == 200 and members('Kochi branch') == ['Cafe menu', 'Lift lobby'], 'choosing its screens adds and removes', members('Kochi branch'))

# A schedule and a branch manager using the group: rename reaches them; delete is refused while a schedule uses it.
s, pl = r('PUT', '/api/ds/playlists', {'name': 'Menu', 'items': [{'kind': 'text', 'title': 'Lunch'}]})
pid = (pl or {}).get('id')
s, ev = r('PUT', '/api/ds/schedule', {'name': 'Lunch menu', 'content': 'playlist:' + str(pid), 'groups': ['Kochi branch'], 'from': '12:00', 'to': '14:00', 'priority': 5, 'on': True})
ok(s == 200, 'a schedule for the group', ev)
s, u = r('POST', '/api/users', {'name': 'Branch boss', 'username': 'boss', 'password': 'Boss-pass-123', 'role': 'Editor', 'signGroups': ['Kochi branch']}); ok(s == 200, 'a branch manager for the group', u)
s, x = r('POST', '/api/ds/groups/rename', {'from': 'Kochi branch', 'to': 'Kochi'}); ok(s == 200 and x['name'] == 'Kochi', 'renamed', x)
d = G(); ok(members('Kochi') == ['Cafe menu', 'Lift lobby'] and 'Kochi branch' not in d['groups'], 'the screens have the new name')
ok(any(e['name'] == 'Lunch menu' and e['groups'] == ['Kochi'] for e in d['events']), 'the schedule has the new name', [e['groups'] for e in d['events']])
ul = r('GET', '/api/state')[1]['users']
ok(any(x.get('username') == 'boss' and x.get('signGroups') == ['Kochi'] for x in ul), 'the branch manager has the new name')
s, x = r('POST', '/api/ds/groups/rename', {'from': 'Kochi', 'to': 'future SHOP'}); ok(s == 400, 'renaming onto another group is refused', x)
s, x = r('DELETE', '/api/ds/groups/Kochi'); ok(s == 400 and 'Lunch menu' in x['error'], 'delete is refused while a schedule uses it (it would fall back to every screen)', x)

# A branch manager can't make, rename or delete groups.
bop = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
ok(r('POST', '/api/login', {'username': 'boss', 'password': 'Boss-pass-123'}, o=bop)[0] == 200, 'the branch manager signs in')
ok(r('POST', '/api/ds/groups', {'name': 'Mine'}, o=bop)[0] == 403, 'a branch manager cannot make a group')
ok(r('POST', '/api/ds/groups/rename', {'from': 'Kochi', 'to': 'X'}, o=bop)[0] == 403, 'nor rename one')

# Delete keeps the screens; Undo (merge) puts them back.
s, x = r('DELETE', '/api/ds/groups/' + quote('Future shop')); ok(s == 200 and 'Future shop' not in G()['groups'], 'an unused group is deleted')
s, x = r('POST', '/api/ds/groups', {'name': 'Car park', 'players': [ids[3]]})
s, x = r('DELETE', '/api/ds/groups/' + quote('Car park')); ok(s == 200 and x['players'] == [ids[3]] and len(G()['players']) == 4 and members('Car park') == [], 'delete: the screens stay, out of the group', x)
s, x = r('POST', '/api/ds/groups', {'name': 'Car park', 'players': x['players'], 'merge': True}); ok(s == 200 and members('Car park') == ['Car park'], 'Undo puts the group back with its screens')

# The console: + New group (click), ⚙ Group…, both looks.
with sync_playwright() as p:
    b = p.chromium.launch(executable_path='/usr/bin/google-chrome', args=['--no-sandbox'])
    for look in ['calm', 'classic']:
        pg = b.new_context(viewport={'width': 1400, 'height': 900}).new_page(); errs = []; pg.on('pageerror', lambda e: errs.append(str(e)))
        pg.goto(B + '/'); pg.evaluate("() => fetch('/api/login',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({username:'admin',password:'admin'})})")
        pg.evaluate(f"localStorage.setItem('wp.look','{look}')"); pg.reload(); pg.wait_for_timeout(1500); pg.evaluate("location.hash='signage'"); pg.wait_for_timeout(2500)
        pg.locator('button', has_text='Add screen').first.click(); pg.wait_for_timeout(600)
        ok(pg.evaluate("() => { const b = document.querySelector('#mform #mok'); if (!b) return false; const r = b.getBoundingClientRect(); return r.bottom <= innerHeight && r.height > 0; }"), f'{look}: Add a screen shows its Add screen button inside the window')
        pg.click('#mcancel'); pg.wait_for_timeout(300)
        nb = pg.locator('[data-dg=newgroup]'); ok(nb.count() == 1, f'{look}: the + New group button is there')
        nb.click(); pg.wait_for_timeout(400)
        ok(pg.locator('#ngP label[data-n]').count() == 4, f'{look}: the window lists every screen')
        pg.fill('#ngN', 'Lobby ' + look); pg.fill('#ngPq', 'lift'); pg.click('[data-pickall=ngP]'); pg.fill('#ngPq', '')
        ok(pg.locator('#ngP input:checked').count() == 1, f'{look}: search + tick all shown ticks only the screens shown')
        pg.click('#mok'); pg.wait_for_timeout(1200)
        ok(members('Lobby ' + look) == ['Lift lobby'], f'{look}: the group is made with that screen', members('Lobby ' + look))
        mg = pg.locator('[data-dg=mangroup]'); ok(mg.count() == 1, f'{look}: the new group is chosen and ⚙ Group… is offered')
        mg.click(); pg.wait_for_timeout(400); pg.fill('#mgN', 'Lobby ' + look + ' 2'); pg.locator('#mgP label', has_text='Reception').locator('input').check(); pg.click('#mok'); pg.wait_for_timeout(1200)
        ok(members('Lobby ' + look + ' 2') == ['Lift lobby', 'Reception'], f'{look}: renamed and a screen added in one save', members('Lobby ' + look + ' 2'))
        pg.locator('[data-dg=mangroup]').click(); pg.wait_for_timeout(400); pg.click('#mgDel'); pg.wait_for_timeout(300); pg.click('.askbox [data-yes]'); pg.wait_for_timeout(1200)
        ok('Lobby ' + look + ' 2' not in G()['groups'] and len(G()['players']) == 4, f'{look}: deleted, the screens stay')
        ok(not errs, f'{look}: no script errors', errs)
    b.close()
print('ALL OK' if not fails else f'FAILED {len(fails)}'); sys.exit(1 if fails else 0)
