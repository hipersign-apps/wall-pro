# 28 Dec 2026: the demo site for the Queue Pro user guide pictures: "Northgate Clinic", a practice branch (Queue Pro fills
# it with simulated visitors and staff, and six days of history for the reports), stopped at 11:05 so every language's
# pictures show the same moment. Its ticket kiosk, waiting-room TV and counter display are connected the way a real
# screen is (the same /queue/pair calls); their keys, the branch's phone code and a visitor's ticket are kept in
# $GUIDE_WORK/queue-keys.json for capture_all.py. No real person or customer is shown.
# Usage: python3 tools/guide/queue/seed.py   (a fresh server on 127.0.0.1:8096, admin / admin; sets the demo password)
import json, os, urllib.request, http.cookiejar
B = 'http://127.0.0.1:8096'; PW = 'Manual-demo-2026!'; WORK = os.environ.get('GUIDE_WORK', '/tmp/guide-queue-work')
cj = http.cookiejar.CookieJar(); O = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(cj)); ANON = urllib.request.build_opener()
def r(m, p, b=None, opener=None, h=None):
    q = urllib.request.Request(B + p, data=json.dumps(b).encode() if b is not None else None, method=m, headers={'Content-Type': 'application/json', **(h or {})})
    try: x = (opener or O).open(q); t = x.read(); return x.status, (json.loads(t) if t and t[:1] in b'{[' else t)
    except urllib.error.HTTPError as e: return e.code, e.read().decode()[:300]
s, _ = r('POST', '/api/login', {'username': 'admin', 'password': 'admin'})
if s == 200: r('POST', '/api/me/password', {'current': 'admin', 'next': PW})
s, _ = r('POST', '/api/login', {'username': 'admin', 'password': PW}); assert s == 200, ('login', s)
s, br = r('POST', '/api/queue/branches', {'kind': 'hospital', 'name': 'Northgate Clinic', 'demo': True}); assert s == 200, ('branch', s, br)
ID, CODE = br['id'], br['code']
def do(a, **k): return r('POST', f'/api/queue/b/{ID}/do', {'a': a, **k})
print('speed', do('speed', n=0)[0])   # stopped: the same moment in every picture
# the screens, connected with their six-digit codes
keys = {'branch': ID, 'code': CODE}
for typ, extra in [('kiosk', {'print': 'none'}), ('tv', {}), ('display', {'counter': 1})]:
    s, p = r('POST', '/queue/pair', {}, opener=ANON)
    if s != 200: print('pair', typ, s, p); continue
    s, x = r('POST', '/api/queue/devices', {'type': typ, 'branch': ID, 'code': p['code'], 'name': {'kiosk': 'Entrance kiosk', 'tv': 'Waiting room TV', 'display': 'Room 2 display'}[typ], 'lang': 'en', **extra})
    if s != 200: print('device', typ, s, x); continue
    s, k = r('GET', f"/queue/pair/{p['id']}", opener=ANON); keys[typ] = k.get('key') if isinstance(k, dict) else None
# a visitor who joined from their phone (the ticket page picture)
s, pv = r('GET', f'/queue/api/p/{CODE}', opener=ANON)
svc = next((v['i'] for v in (pv.get('svc') or []) if v.get('i') == 1), 1) if isinstance(pv, dict) else 1
s, tk = r('POST', f'/queue/api/p/{CODE}/join', {'s': svc, 'name': 'Sara', 'lang': 'en'}, opener=ANON)
if s == 200: keys['ticket'] = tk.get('tok')
else: print('join', s, tk)
for u in [('sara.k', 'Sara Khan', 'Operator'), ('omar.h', 'Omar Haddad', 'Operator'), ('li.wei', 'Li Wei', 'Editor'), ('j.mathew', 'John Mathew', 'Administrator')]:
    s, x = r('POST', '/api/users', {'username': u[0], 'name': u[1], 'role': u[2], 'password': 'Demo-user-pass-2026!'})
    if s != 200: print('user', u, s, x)
os.makedirs(WORK, exist_ok=True); json.dump(keys, open(os.path.join(WORK, 'queue-keys.json'), 'w'))
print('seeded', {k: (v[:6] + '…' if isinstance(v, str) and len(v) > 12 else v) for k, v in keys.items()})
