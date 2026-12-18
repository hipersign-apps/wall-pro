# 18 Dec 2026 (Adipoly's notes of 17 Dec): on a fresh server (admin/admin): the watchdog setting, timing nudge, "moving
# across", the whole-wall fit reach the screen's bundle; Sync now and Clean up storage are commands; the new changes
# between items are kept.
import json, sys, urllib.request, http.cookiejar
B = 'http://127.0.0.1:8096'
op = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar())); fails = 0
def r(m, p, b=None, jar=True):
    o = op if jar else urllib.request.build_opener()
    try: x = o.open(urllib.request.Request(B + p, data=None if b is None else json.dumps(b).encode(), method=m, headers={'Content-Type': 'application/json'})); t = x.read(); return x.status, (json.loads(t) if t else None)
    except urllib.error.HTTPError as e:
        t = e.read()
        try: return e.code, json.loads(t)
        except Exception: return e.code, t[:200]
def ok(c, what, extra=None):
    global fails
    print(('ok   ' if c else 'FAIL ') + what + ('' if c else f'  {extra}')); fails += 0 if c else 1
r('POST', '/api/login', {'username': 'admin', 'password': 'admin'})
def pair(n):
    s, pr = r('POST', '/signage/api/pair', {}, jar=False); s, p = r('POST', '/api/ds/players/pair', {'code': pr['code'], 'name': n}); s, pp = r('GET', f"/signage/api/pair/{pr['id']}", jar=False); return p, pp['key']
(p1, k1), (p2, k2) = pair('Wall A'), pair('Wall B')
s, x = r('PUT', f"/api/ds/players/{p1['id']}", {'watchdog': 120, 'sync': 'Front', 'nudge': 40, 'span': {'cols': 2, 'rows': 1, 'col': 1, 'row': 1, 'bezel': 0, 'fit': 'stretch'}}); ok(s == 200, 'screen settings saved', x)
s, b = r('GET', '/signage/api/bundle?k=' + k1, jar=False); sc = b['screen']
ok(sc['watchdog'] == 120 and sc['nudge'] == 40 and sc['span']['fit'] == 'stretch' and sc['chase'] == -1, 'the bundle has the watchdog, the nudge and the whole-wall fit', sc)
s, x = r('PUT', f"/api/ds/players/{p2['id']}", {'sync': 'Front', 'chase': 1, 'span': None}); s, b = r('GET', '/signage/api/bundle?k=' + k2, jar=False)
ok(b['screen']['chase'] == 1 and b['screen']['watchdog'] == 60, '"moving across": screen 2 has its place; the watchdog is 1 minute by default', b['screen'])
s, x = r('PUT', f"/api/ds/players/{p1['id']}", {'nudge': 99999}); s, b = r('GET', '/signage/api/bundle?k=' + k1, jar=False); ok(b['screen']['nudge'] == 3000, 'a nudge stays within ±3 s', b['screen'])
for c in ('sync', 'cleanup'):
    s, x = r('POST', f"/api/ds/players/{p1['id']}/cmd", {'cmd': c}); ok(s == 200, f'command {c} is sent', x)
s, rep = r('POST', '/signage/api/report?k=' + k1, {'showing': '', 'platform': 't', 'version': '1'}, jar=False); ok(s == 200 and set(rep.get('cmds', [])) >= {'sync', 'cleanup'}, 'the screen gets them with its next report', rep)
s, pl = r('PUT', '/api/ds/playlists', {'name': 'Moves', 'items': [{'kind': 'text', 'title': t, 'transition': t} for t in ['slide-right', 'slide-up', 'slide-down', 'push', 'zoom', 'zoom-out', 'wipe', 'flip', 'bogus']]})
ok(s == 200 and [i['transition'] for i in pl['items']] == ['slide-right', 'slide-up', 'slide-down', 'push', 'zoom', 'zoom-out', 'wipe', 'flip', 'fade'], 'the new changes between items are kept (unknown → fade)', [i.get('transition') for i in pl.get('items', [])] if isinstance(pl, dict) else pl)
s, ps = r('GET', '/api/ds'); q = [p for p in ps['players'] if p['id'] == p1['id']][0]; ok(q['watchdog'] == 120 and q['nudge'] == 3000, 'the console sees them', q)
print('FAILED' if fails else 'ALL PASSED', fails); sys.exit(1 if fails else 0)
