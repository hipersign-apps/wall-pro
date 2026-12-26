# 26 Dec 2026: the demo site for the Wall Pro user guide pictures: "Northgate Logistics Park", an invented logistics
# park with a control room wall of 8 displays (4 x 2). Cameras, PCs and the TV channel are drawn by the Simulator
# (simulator.html is the wall engine while the pictures are taken; it draws each source by its name), so no real camera
# or customer data is ever shown. The addresses are invented.
# Usage: python3 tools/guide/wall/seed.py   (a fresh server on 127.0.0.1:8096, admin / admin; sets the demo password)
import json, sys, urllib.request, http.cookiejar
B = 'http://127.0.0.1:8096'; PW = 'Manual-demo-2026!'
cj = http.cookiejar.CookieJar(); O = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(cj))
def r(m, p, b=None):
    q = urllib.request.Request(B + p, data=json.dumps(b).encode() if b is not None else None, method=m, headers={'Content-Type': 'application/json'})
    try: x = O.open(q); t = x.read(); return x.status, (json.loads(t) if t and t[:1] in b'{[' else t)
    except urllib.error.HTTPError as e: return e.code, e.read().decode()[:300]
s, _ = r('POST', '/api/login', {'username': 'admin', 'password': 'admin'})
if s == 200: r('POST', '/api/me/password', {'current': 'admin', 'next': PW})
s, _ = r('POST', '/api/login', {'username': 'admin', 'password': PW}); assert s == 200, ('login', s)
r('PUT', '/api/wall', {'id': 'main', 'name': 'Control room wall', 'cols': 4, 'rows': 2, 'dw': 1920, 'dh': 1080, 'bg': '#000000'})
SRC = [  # name, type, address, folder
    ('Main gate', 'stream', 'rtsp://10.20.4.21:554/Streaming/Channels/101', 'Gates'), ('North gate', 'stream', 'rtsp://10.20.4.22:554/Streaming/Channels/101', 'Gates'),
    ('Truck yard', 'stream', 'rtsp://10.20.4.31:554/Streaming/Channels/101', 'Yard'), ('Car park B', 'stream', 'rtsp://10.20.4.32:554/Streaming/Channels/101', 'Yard'),
    ('Warehouse 1 dock', 'stream', 'rtsp://10.20.4.41:554/Streaming/Channels/101', 'Warehouses'), ('Warehouse 2 aisle', 'stream', 'rtsp://10.20.4.42:554/Streaming/Channels/101', 'Warehouses'),
    ('Reception lobby', 'stream', 'rtsp://10.20.4.51:554/Streaming/Channels/101', 'Buildings'), ('Office corridor', 'stream', 'rtsp://10.20.4.52:554/Streaming/Channels/101', 'Buildings'),
    ('Operations dashboard', 'vnc', '10.20.5.11:5900', 'PCs'), ('Fleet map', 'vnc', '10.20.5.12:5900', 'PCs'),
    ('News channel', 'stream', 'udp://239.10.1.5:5000', 'TV'), ('Meeting table laptop', 'hdmi', '1', 'Inputs')]
ids = {}
_, have = r('GET', '/api/state')
for n, t, a, f in SRC:
    s, x = r('POST', '/api/sources', {'name': n, 'type': t, 'addr': a, 'width': 1920, 'height': 1080})
    if isinstance(x, dict) and x.get('id'): ids[n] = x['id']; r('POST', '/api/folders', {'kind': 'source', 'folder': f, 'ids': [x['id']]})
    else: print('source', n, s, x)
W, H = 1920, 1080
def win(n, x, y, w, h, z=1): return {'id': f'w{z}{int(x)}{int(y)}', 'src': ids[n], 'x': x, 'y': y, 'w': w, 'h': h, 'z': z, 'cap': True}
LAY = [
    ('Day shift', 'Daily', 'Dashboard and map on the left, cameras and the news on the right', [win('Operations dashboard', 0, 0, 2 * W, H, 1), win('Fleet map', 0, H, 2 * W, H, 2)] +
        [win(n, 2 * W + (i % 3) * 2 * W / 3, (i // 3) * 2 * H / 3, 2 * W / 3, 2 * H / 3, 3 + i) for i, n in enumerate(['Main gate', 'North gate', 'Truck yard', 'Car park B', 'Warehouse 1 dock', 'Warehouse 2 aisle', 'Reception lobby', 'Office corridor', 'News channel'])]),
    ('Night watch', 'Daily', 'All cameras large', [win(n, (i % 4) * W, (i // 4) * H, W, H, 1 + i) for i, n in enumerate(['Main gate', 'North gate', 'Truck yard', 'Car park B', 'Warehouse 1 dock', 'Warehouse 2 aisle', 'Reception lobby', 'Office corridor'])]),
    ('Gate incident', 'Security', 'Main gate across the wall, the other gate and the yard beside it', [win('Main gate', 0, 0, 3 * W, 2 * H, 1), win('North gate', 3 * W, 0, W, H, 2), win('Truck yard', 3 * W, H, W, H, 3)]),
    ('Fleet overview', 'Daily', 'Fleet map full size with the dashboard', [win('Fleet map', 0, 0, 3 * W, 2 * H, 1), win('Operations dashboard', 3 * W, 0, W, H, 2), win('News channel', 3 * W, H, W, H, 3)]),
    ('Visitor day', 'Events', 'News channel and the meeting table laptop', [win('News channel', 0, 0, 2 * W, 2 * H, 1), win('Meeting table laptop', 2 * W, 0, 2 * W, 2 * H, 2)]),
]
lids = {}
for n, f, d, ws in LAY:
    s, x = r('POST', '/api/layouts', {'name': n, 'desc': d, 'wins': ws})
    if isinstance(x, dict) and x.get('id'): lids[n] = x['id']; r('POST', '/api/folders', {'kind': 'layout', 'folder': f, 'ids': [x['id']]})
    else: print('layout', n, s, x)
r('POST', '/api/recall', {'id': lids['Day shift']})
for sc in [{'action': 'layout', 'lay': lids['Day shift'], 'days': 'Mon–Fri', 'time': '07:00'}, {'action': 'layout', 'lay': lids['Night watch'], 'days': 'Daily', 'time': '19:00'},
           {'action': 'screens-off', 'days': 'Sat–Sun', 'time': '22:00'}, {'action': 'screens-on', 'days': 'Sat–Sun', 'time': '06:30'}]:
    s, x = r('POST', '/api/schedules', sc)
    if s != 200: print('schedule', s, x)
for al in [{'name': 'Gate barrier forced', 'trigger': 'webhook', 'layout': lids['Gate incident'], 'highlight': [ids['Main gate']], 'message': 'Gate barrier forced: check the main gate', 'priority': 2},
           {'name': 'Warehouse camera lost', 'trigger': 'signal-lost', 'source': ids['Warehouse 1 dock'], 'highlight': [ids['Warehouse 1 dock']]}]:
    s, x = r('POST', '/api/alarms', al)
    if s != 200: print('alarm', s, x)
for u in [('sara.k', 'Sara Khan', 'Operator'), ('omar.h', 'Omar Haddad', 'Operator'), ('li.wei', 'Li Wei', 'Editor'), ('j.mathew', 'John Mathew', 'Administrator')]:
    s, x = r('POST', '/api/users', {'username': u[0], 'name': u[1], 'role': u[2], 'password': 'Demo-user-pass-2026!'})
    if s != 200: print('user', u, s, x)
# A PTZ camera from tools/onvif-mock.py (capture.sh starts it on port 8099), if it answers.
s, x = r('POST', '/api/onvif/add', {'xaddr': 'http://127.0.0.1:8099/onvif/device_service', 'user': 'admin', 'password': 'cam123', 'profile': 'sub', 'name': 'Gate PTZ'})
if s == 200: r('POST', '/api/folders', {'kind': 'source', 'folder': 'Gates', 'ids': [x.get('id') or (x.get('source') or {}).get('id', '')]})
else: print('no PTZ camera (tools/onvif-mock.py not running?)', s)
# This controller as a central console, with a second controller (capture.sh starts one on port 8097) reporting to it.
r('PUT', '/api/central', {'on': True, 'name': 'Northgate control room'})
s, code = r('POST', '/api/fleet/codes', {'site': 'North gatehouse'})
try:
    cj2 = http.cookiejar.CookieJar(); O2 = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(cj2))
    def r2(m, p, b=None):
        q = urllib.request.Request('http://127.0.0.1:8097' + p, data=json.dumps(b).encode() if b is not None else None, method=m, headers={'Content-Type': 'application/json'})
        x = O2.open(q); t = x.read(); return x.status, (json.loads(t) if t[:1] in (b'{', b'[') else t)
    r2('POST', '/api/login', {'username': 'admin', 'password': 'admin'})
    r2('POST', '/api/central/join', {'url': B, 'code': code['code'], 'site': 'North gatehouse'})
    import time; time.sleep(3); _, fl = r('GET', '/api/fleet')
    for d in fl.get('devices', []): r('PUT', '/api/fleet/' + d['id'], {'name': 'Gatehouse wall', 'site': 'North gatehouse'})
except Exception as e: print('no second controller for Sites (port 8097):', e)
print('seeded', len(ids), 'sources,', len(lids), 'layouts')
