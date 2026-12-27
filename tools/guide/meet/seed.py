# 27 Dec 2026: the demo site for the Meet Pro user guide pictures: the "Boardroom" of the invented "Northgate Logistics
# Park", a meeting room with two 86-inch screens side by side. The room camera, the laptop cable, the PCs and the TV channel
# are drawn by the Simulator (simulator.html is the room screen's engine while the pictures are taken), so no real camera
# or customer data is ever shown. The addresses are invented.
# Usage: python3 tools/guide/meet/seed.py   (a fresh server on 127.0.0.1:8096, admin / admin; sets the demo password)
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
r('PUT', '/api/wall', {'id': 'main', 'name': 'Boardroom screens', 'cols': 2, 'rows': 1, 'dw': 1920, 'dh': 1080, 'bg': '#000000'})
SRC = [  # name, type, address, folder
    ('Room camera', 'stream', 'rtsp://10.20.6.21:554/Streaming/Channels/101', 'Room'), ('Laptop cable (table)', 'hdmi', '1', 'Room'),
    ('Sales dashboard', 'vnc', '10.20.5.21:5900', 'PCs'), ('Fleet map', 'vnc', '10.20.5.12:5900', 'PCs'),
    ('News channel', 'stream', 'udp://239.10.1.5:5000', 'TV'), ('Company intranet', 'web', 'https://intranet.northgate.example/news', 'Web')]
ids = {}
for n, t, a, f in SRC:
    s, x = r('POST', '/api/sources', {'name': n, 'type': t, 'addr': a, 'width': 1920, 'height': 1080})
    if isinstance(x, dict) and x.get('id'): ids[n] = x['id']; r('POST', '/api/folders', {'kind': 'source', 'folder': f, 'ids': [x['id']]})
    else: print('source', n, s, x)
W, H = 1920, 1080
def win(n, x, y, w, h, z=1): return {'id': f'w{z}{int(x)}{int(y)}', 'src': ids[n], 'x': x, 'y': y, 'w': w, 'h': h, 'z': z, 'cap': True}
LAY = [
    ('Board meeting', 'Meetings', 'The laptop on the left screen, the room camera and the dashboard on the right', [win('Laptop cable (table)', 0, 0, W, H, 1), win('Room camera', W, 0, W, H / 2, 2), win('Sales dashboard', W, H / 2, W, H / 2, 3)]),
    ('Video call', 'Meetings', 'The far end large, the room camera small', [win('Room camera', 0, 0, W, H, 1), win('Company intranet', W, 0, W, H, 2)]),
    ('Sales review', 'Meetings', 'The dashboard across both screens', [win('Sales dashboard', 0, 0, 2 * W, H, 1)]),
    ('Visitors', 'Events', 'The intranet news and the TV channel', [win('Company intranet', 0, 0, W, H, 1), win('News channel', W, 0, W, H, 2)]),
]
lids = {}
for n, f, d, ws in LAY:
    s, x = r('POST', '/api/layouts', {'name': n, 'desc': d, 'wins': ws})
    if isinstance(x, dict) and x.get('id'): lids[n] = x['id']; r('POST', '/api/folders', {'kind': 'layout', 'folder': f, 'ids': [x['id']]})
    else: print('layout', n, s, x)
# the screens (power by Samsung MDC, invented addresses) and the room itself
for i, ip in enumerate(['10.20.6.31', '10.20.6.32']):
    s, x = r('POST', '/api/screens', {'name': ['Left screen', 'Right screen'][i], 'protocol': 'samsung', 'transport': 'tcp', 'host': ip, 'port': 1515, 'setId': 1})
    if s != 200: print('screen', s, x)
s, x = r('PUT', '/api/room', {'name': 'Boardroom', 'message': 'Welcome to Northgate Logistics Park', 'wifi': 'Northgate-Guest', 'camera': ids['Room camera'], 'hdmi': ids['Laptop cable (table)'],
    'auto': True, 'approve': False, 'screens': True, 'touchInk': True, 'sleepMin': 30})
if s != 200: print('room', s, x)
G = lambda u, d='': {'kind': 'http', 'target': u, 'method': 'POST', 'data': d}
btns = [{'id': 'b1', 'group': 'Lights', 'label': 'Lights on', 'actions': [G('http://10.20.6.40/api/scene/1')]}, {'id': 'b2', 'group': 'Lights', 'label': 'Presentation', 'actions': [G('http://10.20.6.40/api/scene/2')]},
        {'id': 'b3', 'group': 'Lights', 'label': 'Lights off', 'actions': [G('http://10.20.6.40/api/scene/0')]}, {'id': 'b4', 'group': 'Blinds', 'label': 'Blinds down', 'actions': [G('http://10.20.6.41/blinds/down')]},
        {'id': 'b5', 'group': 'Blinds', 'label': 'Blinds up', 'actions': [G('http://10.20.6.41/blinds/up')]}, {'id': 'b6', 'group': 'Climate', 'label': 'Cooler', 'actions': [G('http://10.20.6.42/ac/setpoint', '{"delta":-1}')]}]
s, x = r('PUT', '/api/room/buttons', {'buttons': btns})
if s != 200: print('buttons', s, x)
s, x = r('PUT', '/api/room/calendar', {'source': 'local', 'showTitles': True, 'allowBook': True, 'autoStart': True, 'autoEnd': True, 'checkInMin': 10})
if s != 200: print('calendar', s, x)
s, x = r('POST', '/api/room/book', {'mins': 60, 'title': 'Quarterly sales review'})
if s != 200: print('book', s, x)
s, x = r('PUT', '/api/room/signage', {'on': True, 'corner': True, 'afterMin': 5, 'from': '07:00', 'to': '20:00', 'days': [0, 1, 2, 3, 4],
    'items': [{'kind': 'text', 'title': 'Welcome to Northgate', 'text': 'Safety first: visitors sign in at reception', 'secs': 10}, {'kind': 'web', 'url': 'https://intranet.northgate.example/news', 'secs': 20},
              {'kind': 'info', 'secs': 10}, {'kind': 'text', 'title': 'Town hall on Thursday', 'text': '15:00 in the canteen, all staff welcome', 'secs': 10}]})
if s != 200: print('idle screen', s, x)
for u in [('sara.k', 'Sara Khan', 'Operator'), ('omar.h', 'Omar Haddad', 'Operator'), ('li.wei', 'Li Wei', 'Editor'), ('j.mathew', 'John Mathew', 'Administrator')]:
    s, x = r('POST', '/api/users', {'username': u[0], 'name': u[1], 'role': u[2], 'password': 'Demo-user-pass-2026!'})
    if s != 200: print('user', u, s, x)
r('POST', '/api/recall', {'id': lids['Board meeting']})
print('seeded', len(ids), 'sources,', len(lids), 'layouts')
