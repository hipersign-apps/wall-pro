# 15 Dec 2026: Sign Pro Cloud role. Run against a fresh server started with WALLPRO_ROLE=signage-cloud TZ=Asia/Dubai
# (admin/admin): only Sign Pro is on, Hipersign's parts are refused, the account zone comes from TZ.
import json, sys, argparse, urllib.request, http.cookiejar
ap = argparse.ArgumentParser(); ap.add_argument('--base', default='http://127.0.0.1:8096'); ap.add_argument('--tz', default='Asia/Dubai'); A = ap.parse_args(); B = A.base
op = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar())); fails = 0
def r(m, p, b=None):
    try: x = op.open(urllib.request.Request(B + p, data=None if b is None else json.dumps(b).encode(), method=m, headers={'Content-Type': 'application/json'})); t = x.read(); return x.status, (json.loads(t) if t else None)
    except urllib.error.HTTPError as e: return e.code, e.read()
def ok(c, what, extra=None):
    global fails
    print(('ok   ' if c else 'FAIL ') + what + ('' if c else f'  {extra}')); fails += 0 if c else 1
s, x = r('POST', '/api/login', {'username': 'admin', 'password': 'admin'}); ok(s == 200, 'sign in')
s, st = r('GET', '/api/state'); ok(st['server']['role'] == 'signage' and st['server']['cloud'] is True, 'role signage, cloud on', st['server'].get('role'))
ok({p['id']: p['state'] for p in st['products']}.get('videowall') == 'off' and {p['id']: p['state'] for p in st['products']}.get('signage') != 'off', 'only Sign Pro is on')
s, z = r('GET', '/api/ds/timezones'); ok(z['account'] == A.tz, 'account time zone from TZ', z.get('account'))
for p, b in [('/api/updates/apply', {}), ('/api/engine/stop', {'minutes': 5}), ('/api/maintenance', {'on': True}), ('/api/central/join', {}), ('/api/snmp', {}), ('/api/system/power', {})]:
    s, x = r('POST', p, b); ok(s == 403, 'refused in the cloud: ' + p, s)
s, x = r('GET', '/api/updates'); ok(s == 200, 'reading is still allowed')
s, pl = r('PUT', '/api/ds/playlists', {'name': 'Cloud test', 'items': []}); ok(s == 200, 'Sign Pro works')
print('FAILED' if fails else 'ALL PASSED', fails); sys.exit(1 if fails else 0)
