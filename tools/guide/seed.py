# Fills the local demo Sign Pro (cloud role) with invented "Lumen Coffee" content for the manual's screenshots.
import json, os, glob, urllib.request, http.cookiejar, datetime as dt
import os
HERE = os.path.dirname(os.path.abspath(__file__)); WORK = os.environ.get('GUIDE_WORK', '/tmp/guide-work')
B = 'http://127.0.0.1:8096'; PICS = os.path.join(WORK, 'pics'); PW = 'Manual-demo-2026!'
cj = http.cookiejar.CookieJar(); O = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(cj))
def r(m, p, b=None, raw=None, ct='application/json'):
    q = urllib.request.Request(B + p, data=raw if raw is not None else (json.dumps(b).encode() if b is not None else None), method=m, headers={'Content-Type': ct})
    try:
        x = O.open(q); t = x.read(); return json.loads(t) if t else None
    except urllib.error.HTTPError as e:
        print('ERR', m, p, e.code, e.read()[:300]); return None
def up(path, name=None):
    bnd = 'Bnd9'; fn = name or os.path.basename(path); mt = 'video/mp4' if fn.endswith('.mp4') else 'image/png'
    body = f'--{bnd}\r\nContent-Disposition: form-data; name="file"; filename="{fn}"\r\nContent-Type: {mt}\r\n\r\n'.encode() + open(path, 'rb').read() + f'\r\n--{bnd}--\r\n'.encode()
    return r('POST', '/api/media', raw=body, ct='multipart/form-data; boundary=' + bnd)

r('POST', '/api/login', {'username': 'admin', 'password': 'admin'})
r('POST', '/api/me/password', {'current': 'admin', 'next': PW})
O.cookiejar = cj; r('POST', '/api/login', {'username': 'admin', 'password': PW})
me = [u for u in r('GET', '/api/state')['users'] if u['username'] == 'admin'][0]
r('POST', '/api/users', {'id': me['id'], 'name': 'Nadia Rahman', 'username': 'admin', 'email': 'nadia@lumen-coffee.example', 'role': 'Administrator', 'on': True})

# Media library: folders and the pictures
M = {}
for f in ['cinnamon-latte', 'breakfast-deal', 'berry-smoothie', 'lumen-rewards', 'coffee-beans', 'welcome-head-office', 'barista-of-the-month', 'menu-board-portrait', 'lumen-logo']:
    M[f] = up(f'{PICS}/{f}.png')
if os.path.exists(f'{PICS}/coffee-pour.mp4'): M['coffee-pour'] = up(f'{PICS}/coffee-pour.mp4')
for f, folder, tags in [('cinnamon-latte', 'Offers', ['winter']), ('breakfast-deal', 'Offers', ['breakfast']), ('berry-smoothie', 'Offers', ['summer']), ('lumen-rewards', 'Offers', ['loyalty']),
                        ('coffee-beans', 'Backgrounds', []), ('welcome-head-office', 'Head office', []), ('barista-of-the-month', 'Head office', ['team']), ('menu-board-portrait', 'Menus', []), ('lumen-logo', 'Brand', []), ('coffee-pour', 'Videos', [])]:
    if f in M and M[f]: r('PUT', '/api/media/' + M[f]['id'], {'folder': folder, 'tags': tags})
r('PUT', '/api/ds/brand', {'name': 'Lumen Coffee', 'logo': M['lumen-logo']['id'], 'font': 'poppins', 'colors': ['#3b2416', '#f5c58a', '#b5651d', '#f3e3cf', '#ffffff']})

# Screens: the four headless players (online) and two that are offline
codes = [open(f).read().strip() for f in sorted(glob.glob('/tmp/man-codes/*.txt'))]
names = [('Downtown · Menu board', ['Downtown', 'Menu boards'], 'landscape'), ('Downtown · Window', ['Downtown'], 'landscape'),
         ('Marina · Menu board', ['Marina', 'Menu boards'], 'portrait'), ('Head office · Lobby', ['Head office'], 'landscape')]
P = {}
for code, (n, g, o) in zip(codes, names): P[n] = r('POST', '/api/ds/players/pair', {'code': code, 'name': n, 'groups': g, 'orientation': o})
for n, g in [('Airport · Counter', ['Airport']), ('Head office · Meeting room', ['Head office'])]:
    import time
    for _ in range(30):
        try: pr = json.loads(urllib.request.urlopen(urllib.request.Request(B + '/signage/api/pair', data=b'{}', method='POST', headers={'Content-Type': 'application/json'})).read()); break
        except urllib.error.HTTPError: time.sleep(10)
    P[n] = r('POST', '/api/ds/players/pair', {'code': pr['code'], 'name': n, 'groups': g})
r('POST', '/api/ds/groups', {'name': 'Airport', 'players': [P['Airport · Counter']['id']], 'merge': True})

# Playlists
it = lambda k, secs=10, **x: dict({'kind': 'media', 'src': M[k]['id'], 'secs': secs, 'transition': 'fade'}, **x)
offers = r('PUT', '/api/ds/playlists', {'name': 'Winter offers', 'items': [it('cinnamon-latte'), it('breakfast-deal'), it('lumen-rewards', 8)]})
summer = r('PUT', '/api/ds/playlists', {'name': 'Summer drinks', 'items': [it('berry-smoothie'), it('lumen-rewards', 8)]})
menu = r('PUT', '/api/ds/playlists', {'name': 'Menu board', 'items': [it('menu-board-portrait', 30)]})
office = r('PUT', '/api/ds/playlists', {'name': 'Head office welcome', 'items': [it('welcome-head-office', 12), it('barista-of-the-month', 10),
    {'kind': 'text', 'title': 'Town hall today', 'text': 'Main meeting room · 4 pm', 'bg': '#14213d', 'fg': '#ffffff', 'secs': 8},
    {'kind': 'widget', 'secs': 10, 'widget': {'type': 'clock', 'title': 'Dubai'}}]})
morning = r('PUT', '/api/ds/playlists', {'name': 'Breakfast hours', 'items': [it('breakfast-deal', 12), it('cinnamon-latte', 10)]})

# Layouts
lb = r('PUT', '/api/ds/layouts', {'name': 'Shop window with ticker', 'zones': [
    {'id': 'main', 'name': 'Main', 'x': 0, 'y': 0, 'w': 100, 'h': 88, 'kind': 'playlist', 'playlist': offers['id']},
    {'id': 'tick', 'name': 'Ticker', 'x': 0, 'y': 88, 'w': 100, 'h': 12, 'kind': 'ticker', 'text': 'Free Wi-Fi in every branch  ·  Order ahead with the Lumen app  ·  Open 7 am to 11 pm'}]})
lbar = r('PUT', '/api/ds/layouts', {'name': 'Lobby L-bar', 'zones': [
    {'id': 'main', 'name': 'Main', 'x': 0, 'y': 0, 'w': 75, 'h': 85, 'kind': 'playlist', 'playlist': office['id']},
    {'id': 'side', 'name': 'Side', 'x': 75, 'y': 0, 'w': 25, 'h': 85, 'kind': 'clock'},
    {'id': 'bar', 'name': 'Bottom', 'x': 0, 'y': 85, 'w': 100, 'h': 15, 'kind': 'ticker', 'text': 'Welcome to Lumen Coffee head office  ·  Visitors please sign in at reception'}]})

# Touch kiosk
r('PUT', '/api/ds/kiosks', {'name': 'Order help kiosk', 'buttons': [
    {'label': 'Our menu', 'icon': '☕', 'target': 'playlist:' + menu['id']}, {'label': 'Offers', 'icon': '🏷', 'target': 'playlist:' + offers['id']},
    {'label': 'Rewards', 'icon': '⭐', 'target': 'playlist:' + summer['id']}, {'label': 'Find a branch', 'icon': '📍', 'target': 'web:https://example.com/branches'}]})

# What plays when nothing is scheduled, and per screen
r('PUT', '/api/ds/default', {'content': 'playlist:' + offers['id']})
r('PUT', '/api/ds/players/' + P['Marina · Menu board']['id'], {'default': 'playlist:' + menu['id']})
r('PUT', '/api/ds/players/' + P['Head office · Lobby']['id'], {'default': 'layout:' + lbar['id']})
r('PUT', '/api/ds/players/' + P['Downtown · Window']['id'], {'default': 'layout:' + lb['id']})

# Schedule
r('PUT', '/api/ds/schedule', {'name': 'Breakfast hours', 'content': 'playlist:' + morning['id'], 'groups': ['Downtown', 'Marina'], 'days': [0, 1, 2, 3, 4, 5, 6], 'from': '07:00', 'to': '11:00', 'priority': 5, 'on': True})
r('PUT', '/api/ds/schedule', {'name': 'Weekend summer drinks', 'content': 'playlist:' + summer['id'], 'groups': ['Downtown'], 'days': [5, 6], 'from': '12:00', 'to': '18:00', 'priority': 4, 'on': True})
r('PUT', '/api/ds/schedule', {'name': 'Menu boards all day', 'content': 'playlist:' + menu['id'], 'groups': ['Menu boards'], 'days': [], 'from': '', 'to': '', 'priority': 2, 'on': True})

# Alerts (rules about screens), users, ad sales
r('PUT', '/api/ds/notify', {'offlineMin': 10})
for u in [('Omar Haddad', 'omar', 'Editor', ['Downtown', 'Marina']), ('Priya Nair', 'priya', 'Operator', []), ('Leo Martins', 'leo', 'Viewer', [])]:
    r('POST', '/api/users', {'name': u[0], 'username': u[1], 'email': u[1] + '@lumen-coffee.example', 'password': 'Lumen-staff-2026!', 'role': u[2], 'signGroups': u[3]})
adv = r('POST', '/api/ds/ads/advertisers', {'name': 'Oasis Water', 'contact': 'Hana', 'email': 'ads@oasis-water.example'})
today = dt.date.today()
if adv:
    r('POST', '/api/ds/ads/campaigns', {'advertiser': adv['id'], 'name': 'Oasis summer bottles', 'media': [M['berry-smoothie']['id']], 'slots': 2, 'from': str(today), 'until': str(today + dt.timedelta(days=13)), 'groups': ['Downtown'], 'action': 'submit'})
print('seeded', len(P), 'screens')
