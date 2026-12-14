# 14 Dec 2026: Diagnose against a fresh Wall Pro (admin/admin): the checks, a "Fix it", and the diagnose file (with
# every password and key left out).
import json, sys, io, zipfile, urllib.request, http.cookiejar, argparse
ap = argparse.ArgumentParser(); ap.add_argument('--base', default='http://127.0.0.1:8096'); A = ap.parse_args(); B = A.base
op = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
def r(m, p, b=None, raw=False):
    try:
        x = op.open(urllib.request.Request(B + p, data=None if b is None else json.dumps(b).encode(), method=m, headers={'Content-Type': 'application/json'}))
        t = x.read(); return x.status, (t if raw else json.loads(t) if t else None)
    except urllib.error.HTTPError as e:
        t = e.read()
        try: return e.code, json.loads(t)
        except Exception: return e.code, t[:200]
fails = 0
def ok(c, what, extra=None):
    global fails
    print(("ok   " if c else "FAIL ") + what + ("" if c else f"  {extra}")); fails += 0 if c else 1
r('POST', '/api/login', {'username': 'admin', 'password': 'admin'})
s, x = r('GET', '/api/diag'); ok(s == 403 or s == 200, 'diagnose answers')
r('POST', '/api/me/password', {'current': 'admin', 'next': 'Diagnose-Test-2026!x'})
s, d = r('GET', '/api/diag'); C = {c['id']: c for c in d['checks']} if s == 200 else {}
ok(s == 200 and 'licence' in C and 'engine' in C and 'events' in C, 'the checks', list(C)[:12])
ok(C.get('engine', {}).get('status') == 'bad' and C['engine']['product'] == 'wall', 'no engine here: said so', C.get('engine'))
# A small problem with a Fix it: approval on, nobody to approve except admins (admins approve) -> fine; screens counting viewers with the AI off.
r('PUT', '/api/ds/approval', {'on': True})
s, pr = r('POST', '/signage/api/pair', {}); s, pp = r('POST', '/api/ds/players/pair', {'code': pr['code'], 'name': 'Lobby'})
r('PUT', '/api/ds/players/' + pp['id'], {'audience': True})
s, d = r('GET', '/api/diag'); C = {c['id']: c for c in d['checks']}
ok('ds-ai' in C and C['ds-ai']['fix'] == 'ai-on', 'audience counter with the AI off: Fix it offered', C.get('ds-ai'))
ok(C.get('ds-nothing', {}).get('status') == 'warn', 'a screen with nothing to play', C.get('ds-nothing'))
s, x = r('POST', '/api/diag/fix/ai-on'); ok(s == 200 and 'switched on' in x['message'], 'Fix it: the AI switched on', x)
s, d = r('GET', '/api/diag'); ok('ds-ai' not in {c['id'] for c in d['checks']}, 'fixed: the problem is gone')
s, x = r('POST', '/api/diag/fix/nope'); ok(s == 404, 'an unknown fix')
# The diagnose file, with secrets left out.
r('PUT', '/api/alerts', {'smtpHost': 'mail.example.com', 'smtpUser': 'me', 'secret': 'Sup3r-Secret-Mail!', 'to': 'a@example.com'})
s, z = r('GET', '/api/diag/file', raw=True); zf = zipfile.ZipFile(io.BytesIO(z)) if s == 200 else None
names = zf.namelist() if zf else []
ok(s == 200 and {'README.txt', 'checks.json', 'settings.json', 'events.json', 'server-log.txt', 'signage/screens.json'} <= set(names), 'the diagnose file', names)
alltext = b''.join(zf.read(n) for n in names) if zf else b''
st = json.loads(zf.read('settings.json')) if zf else {}
ok(b'Sup3r-Secret-Mail!' not in alltext and st.get('apiKey') == '(hidden)', 'no passwords or keys in it', {k: st.get(k) for k in ('apiKey', 'smtpSecret')})
ok(b'Lobby' in zf.read('signage/screens.json'), 'the screens are in it')
ok(b'[WARN]' in zf.read('README.txt') or b'[BAD]' in zf.read('README.txt'), 'the README lists the problems', zf.read('README.txt')[:300])
print('ALL PASSED' if fails == 0 else f'FAILED {fails}', fails); sys.exit(1 if fails else 0)
