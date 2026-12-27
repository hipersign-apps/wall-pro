# 27 Dec 2026: the demo site for the Book Pro user guide pictures: five meeting rooms at the invented "Northgate HQ"
# (Northgate Logistics Park), with meetings today on the Wall Pro calendar and four paired door panels. The panels are
# paired the way a real tablet is (the same /panel/pair calls the door page makes); their keys are kept in
# $GUIDE_WORK/door-keys.json so capture_all.py can open each door page as that panel. A few things are done at the doors
# (book now, check in, extend, end early) so the Reports page has numbers. No real person or customer is shown.
# Usage: python3 tools/guide/book/seed.py   (a fresh server on 127.0.0.1:8096, admin / admin; sets the demo password)
import json, os, urllib.request, http.cookiejar
from datetime import datetime, timedelta, timezone
B = 'http://127.0.0.1:8096'; PW = 'Manual-demo-2026!'; WORK = os.environ.get('GUIDE_WORK', '/tmp/guide-book-work')
cj = http.cookiejar.CookieJar(); O = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(cj))
ANON = urllib.request.build_opener()
def r(m, p, b=None, key=None, opener=None):
    h = {'Content-Type': 'application/json'}
    if key: h['X-Panel-Key'] = key
    q = urllib.request.Request(B + p, data=json.dumps(b).encode() if b is not None else None, method=m, headers=h)
    try: x = (opener or (ANON if key else O)).open(q); t = x.read(); return x.status, (json.loads(t) if t and t[:1] in b'{[' else t)
    except urllib.error.HTTPError as e: return e.code, e.read().decode()[:300]
s, _ = r('POST', '/api/login', {'username': 'admin', 'password': 'admin'})
if s == 200: r('POST', '/api/me/password', {'current': 'admin', 'next': PW})
s, _ = r('POST', '/api/login', {'username': 'admin', 'password': PW}); assert s == 200, ('login', s)
# the people (meeting organisers book as themselves, so the panels show their names)
for u in [('sara.k', 'Sara Khan', 'Operator'), ('omar.h', 'Omar Haddad', 'Operator'), ('li.wei', 'Li Wei', 'Editor'), ('j.mathew', 'John Mathew', 'Administrator'), ('nadia.r', 'Nadia Rahman', 'Editor'), ('priya.n', 'Priya Nair', 'Editor')]:
    s, x = r('POST', '/api/users', {'username': u[0], 'name': u[1], 'role': u[2], 'password': 'Demo-user-pass-2026!'})
    if s != 200: print('user', u, s, x)
WHO = {}
for u in ('nadia.r', 'priya.n', 'li.wei', 'j.mathew'):
    o = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
    if r('POST', '/api/login', {'username': u, 'password': 'Demo-user-pass-2026!'}, opener=o)[0] == 200: WHO[u] = o
ROOMS = [  # name, floor, seats, equipment, check-in minutes
    ('Boardroom', 'Level 5', 14, ['screen', 'video', 'whiteboard', 'accessible'], 10), ('Huddle 1', 'Level 3', 4, ['screen', 'phone'], 0),
    ('Huddle 2', 'Level 3', 4, ['screen', 'video'], 0), ('Training room', 'Level 1', 24, ['projector', 'whiteboard', 'ac', 'accessible'], 15),
    ('Quiet room', 'Level 3', 2, ['phone'], 0)]
sp = {}
for n, fl, c, eq, ci in ROOMS:
    s, x = r('POST', '/api/spaces', {'name': n, 'site': 'Northgate HQ', 'floor': fl, 'capacity': c, 'equipment': eq, 'source': 'local', 'showTitles': True, 'allowBook': True, 'checkInMin': ci})
    if isinstance(x, dict) and x.get('id'): sp[n] = x['id']
    else:
        s, x = r('GET', '/api/spaces'); sp.update({y['name']: y['id'] for y in x.get('spaces', [])})
now = datetime.now(timezone.utc); now5 = now - timedelta(minutes=now.minute % 5, seconds=now.second, microseconds=now.microsecond)
def book(room, start_min, mins, title, who='nadia.r'):
    st = now5 + timedelta(minutes=start_min)
    s, x = r('POST', f'/api/spaces/{sp[room]}/bookings', {'start': st.isoformat(), 'end': (st + timedelta(minutes=mins)).isoformat(), 'title': title}, opener=WHO.get(who))
    if s != 200: print('booking', room, title, s, x)
for b_ in [('Boardroom', -20, 70, 'Quarterly sales review', 'nadia.r'), ('Boardroom', 120, 60, 'Board meeting prep', 'j.mathew'), ('Boardroom', 200, 60, 'Customer visit: Gulf Freight', 'nadia.r'),
           ('Huddle 1', 10, 30, 'Supplier call', 'li.wei'), ('Huddle 1', 150, 45, 'Hiring interview', 'priya.n'),
           ('Training room', -45, 120, 'Forklift safety training', 'priya.n'), ('Training room', 180, 60, 'New starters welcome', 'priya.n'),
           ('Quiet room', 90, 30, 'One-to-one', 'j.mathew'), ('Huddle 2', 140, 30, 'Design review', 'li.wei')]: book(*b_)
# the door panels: paired the way a real tablet is
keys = {}
for room, name in [('Boardroom', 'Boardroom door'), ('Huddle 1', 'Huddle 1 door'), ('Huddle 2', 'Huddle 2 door'), ('Training room', 'Training room door')]:
    anon = urllib.request.build_opener()
    s, pr = r('POST', '/panel/pair', opener=anon)
    if s != 200: print('pair', s, pr); continue
    s, x = r('POST', '/api/panels', {'code': pr['code'], 'name': name, 'mode': 'door', 'space': sp[room]})
    if s != 200: print('approve', s, x); continue
    s, k = r('GET', f"/panel/pair/{pr['id']}", opener=anon); keys[room] = {'key': k['key'], 'id': x['id'] if isinstance(x, dict) else ''}
    r('POST', '/api/door/hello', {'app': 'Book Pro Panel 1.3', 'device': 'Hipersign 10" PoE panel', 'os': 'Android 11', 'led': 'LED bar'}, key=k['key'])
os.makedirs(WORK, exist_ok=True); json.dump(keys, open(os.path.join(WORK, 'door-keys.json'), 'w'))
# the training room's panel: signage beside the booking view; the others booking only
pid = {p['name']: p['id'] for p in (r('GET', '/api/panels')[1] or [])}
r('PUT', '/api/panels/' + pid.get('Training room door', ''), {'name': 'Training room door', 'space': sp['Training room'], 'ledDriver': 'auto', 'orient': 'auto', 'display': 'split', 'idleMin': 2, 'splitSide': 'start', 'splitPct': 50})
r('PUT', '/api/panels/' + pid.get('Huddle 2 door', ''), {'name': 'Huddle 2 door', 'space': sp['Huddle 2'], 'ledDriver': 'auto', 'orient': 'auto', 'display': 'idle', 'idleMin': 5, 'splitSide': 'start', 'splitPct': 60})
# two invented posters for the media library and the door panels' signage (drawn here, no photos)
def poster(title, sub, c1, c2):
    from PIL import Image, ImageDraw, ImageFont
    import io
    im = Image.new('RGB', (1920, 1080), c1); d = ImageDraw.Draw(im)
    for i in range(1080): d.line([(0, i), (1920, i)], fill=tuple(int(c1[k] + (c2[k] - c1[k]) * i / 1080) for k in range(3)))
    def font(n):
        for f in ('/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf', '/usr/share/fonts/truetype/liberation/LiberationSans-Bold.ttf'):
            if os.path.exists(f): return ImageFont.truetype(f, n)
        return ImageFont.load_default()
    d.text((140, 380), title, font=font(110), fill='white'); d.text((140, 540), sub, font=font(54), fill=(230, 236, 255)); d.text((140, 900), 'NORTHGATE HQ', font=font(40), fill=(200, 210, 240))
    b = io.BytesIO(); im.save(b, 'PNG'); return b.getvalue()
def upload(name, data):
    bd = '----guide' + os.urandom(6).hex()
    body = (f'--{bd}\r\nContent-Disposition: form-data; name="name"\r\n\r\n{name}\r\n--{bd}\r\nContent-Disposition: form-data; name="file"; filename="{name}.png"\r\nContent-Type: image/png\r\n\r\n').encode() + data + f'\r\n--{bd}--\r\n'.encode()
    q = urllib.request.Request(B + '/api/media', data=body, method='POST', headers={'Content-Type': 'multipart/form-data; boundary=' + bd})
    try: return json.loads(O.open(q).read())
    except urllib.error.HTTPError as e: print('upload', name, e.code, e.read()[:200]); return {}
m1 = upload('Safety week', poster('Safety week', 'Hard hats and vests on the warehouse floor', (21, 94, 117), (8, 47, 73)))
m2 = upload('Canteen menu', poster('Canteen this week', 'Biryani Tuesday · Fresh juice bar every day', (124, 58, 237), (67, 20, 140)))
s, x = r('PUT', '/api/booking/signage', {'items': [{'id': '', 'kind': 'source', 'src': m1.get('id', ''), 'secs': 10},{'id': '', 'kind': 'text', 'title': 'Welcome to Northgate HQ', 'text': 'Visitors please sign in at reception on the ground floor', 'secs': 10},
    {'id': '', 'kind': 'text', 'title': 'Town hall on Thursday', 'text': '15:00 in the canteen, all staff welcome', 'secs': 10}, {'id': '', 'kind': 'web', 'url': 'https://intranet.northgate.example/news', 'secs': 30}]})
if s != 200: print('door signage', s, x)
s, x = r('PUT', '/api/spaces-accounts', {'msTenant': '', 'msClient': '', 'msSecret': '', 'googleKey': '', 'googleUser': '', 'color': '#4775ff', 'lengths': [15, 30, 60], 'clearMs': False, 'clearGoogle': False, 'panelPin': '4321'})
if s != 200: print('accounts', s, x)
# things done at the doors, for the Reports page
K = lambda room: keys.get(room, {}).get('key')
if K('Boardroom'): r('POST', '/api/door/checkin', {}, key=K('Boardroom'))
if K('Training room'): r('POST', '/api/door/checkin', {}, key=K('Training room')); r('POST', '/api/door/extend', {'minutes': 15}, key=K('Training room'))
if K('Huddle 2'):
    for _ in range(2): r('POST', '/api/door/book', {'minutes': 15}, key=K('Huddle 2')); r('POST', '/api/door/end', {}, key=K('Huddle 2'))
print('seeded', len(sp), 'rooms,', len(keys), 'door panels')
