# 16 Dec 2026 (Sign Pro R1): Sign Pro Cloud free plan, on a fresh server started with
#   WALLPRO_ROLE=signage-cloud SIGNPRO_PLAN=free CLOUD_TOKEN=tok-free-test-1234567890abcdef   (admin/admin)
# 3 screens, 1 GB and 100 MB a file, a small corner mark, and the paid parts refused with "upgrade".
import json, sys, urllib.request, http.cookiejar
B = 'http://127.0.0.1:8096'
op = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar())); fails = 0
def r(m, p, b=None, raw=None, ct='application/json', jar=True, h=None):
    o = op if jar else urllib.request.build_opener()
    try: x = o.open(urllib.request.Request(B + p, data=raw if raw is not None else (None if b is None else json.dumps(b).encode()), method=m, headers=dict({'Content-Type': ct}, **(h or {})))); t = x.read(); return x.status, (json.loads(t) if t else None)
    except urllib.error.HTTPError as e:
        t = e.read()
        try: return e.code, json.loads(t)
        except Exception: return e.code, t[:200]
def ok(c, what, extra=None):
    global fails
    print(('ok   ' if c else 'FAIL ') + what + ('' if c else f'  {extra}')); fails += 0 if c else 1
s, x = r('POST', '/api/login', {'username': 'admin', 'password': 'admin'}); ok(s == 200, 'sign in')
s, st = r('GET', '/api/licence/features'); sg = [p for p in st['products'] if p['id'] == 'signage'][0]
ok(sg['state'] == 'licensed' and sg['tier'] == 'Free plan' and sg['amount'] == '3 screens', 'Licence & features: Sign Pro, free plan, 3 screens', sg)
ok(any(i['id'] == 'kiosks' and i['status'] == 'not' for i in sg['included']), 'it lists what the free plan leaves out')
s, d = r('GET', '/api/ds'); ok(d['plan'] == 'free' and d['storage']['limit'] == 1 << 30 and d['storage']['perFile'] == 100 << 20, 'the console gets the plan and the 1 GB storage meter', (d.get('plan'), d.get('storage')))
def pair(name):
    s, pr = r('POST', '/signage/api/pair', {}, jar=False); s, p = r('POST', '/api/ds/players/pair', {'code': pr['code'], 'name': name}); s, pp = r('GET', f"/signage/api/pair/{pr['id']}", jar=False); return p, pp['key']
keys = [pair(f'Screen {i}') for i in range(1, 5)]
s, b = r('GET', '/signage/api/bundle?k=' + keys[0][1], jar=False); ok(b['mark'] == 'free:Hipersign Sign Pro · free' and not b['locked'], 'screens 1-3 play with the small free mark', b.get('mark'))
s, b = r('GET', '/signage/api/bundle?k=' + keys[3][1], jar=False); ok('3 screens' in (b['mark'] or ''), 'a 4th screen is marked "not licensed"', b.get('mark'))
p1 = keys[0][0]
for what, path, body, m in [('sync', f"/api/ds/players/{p1['id']}", {'sync': 'Front'}, 'PUT'), ('video wall', f"/api/ds/players/{p1['id']}", {'span': {'cols': 2, 'rows': 1, 'col': 1, 'row': 1}}, 'PUT'),
                            ('kiosk', '/api/ds/kiosks', {'name': 'K', 'buttons': []}, 'PUT'), ('alert', '/api/ds/alerts', {'text': 'Fire'}, 'POST'), ('alert feed', '/api/ds/alertfeeds', {'url': 'https://x.example/rss'}, 'PUT'),
                            ('reports', '/api/ds/reports', None, 'GET'), ('approval', '/api/ds/approval', {'on': True}, 'PUT'), ('second user', '/api/users', {'username': 'ed', 'name': 'Ed', 'role': 'editor', 'password': 'Passw0rd!x'}, 'POST')]:
    s, x = r(m, path, body); ok(s == 402 and x.get('upgrade') and 'free plan' in x.get('error', ''), f'free plan: {what} is refused with "upgrade"', (s, x))
s, x = r('PUT', f"/api/ds/players/{p1['id']}", {'name': 'Reception'}); ok(s == 200, 'other screen settings still work', x)
s, pl = r('PUT', '/api/ds/playlists', {'name': 'Free content', 'items': [{'kind': 'text', 'title': 'Hello'}]}); ok(s == 200, 'playlists work')
def up(n, size):
    bnd = 'Xy'; body = f'--{bnd}\r\nContent-Disposition: form-data; name="file"; filename="{n}"\r\nContent-Type: video/mp4\r\n\r\n'.encode() + b'\0' * size + f'\r\n--{bnd}--\r\n'.encode()
    return r('POST', '/api/media', raw=body, ct='multipart/form-data; boundary=' + bnd)
s, x = up('big.mp4', 101 << 20); ok(s == 402 and '100 MB' in x['error'], 'a file over 100 MB is refused', (s, x))
s, x = up('ok.mp4', 60 << 20); ok(s == 200, 'a 60 MB video is taken', (s, x))
s, d = r('GET', '/api/ds'); ok(d['storage']['used'] >= 60 << 20, 'the meter counts it', d['storage'])
s, cs = r('GET', '/api/cloud/status', jar=False, h={'Authorization': 'Bearer tok-free-test-1234567890abcdef'}); ok(s == 200 and cs['plan'] == 'free' and cs['idleMinutes'] == 0, 'the host sees the free plan and how long it has been idle', cs)
print('FAILED' if fails else 'ALL PASSED', fails); sys.exit(1 if fails else 0)
