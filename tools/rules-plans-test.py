# 18 Dec 2026 (Adipoly's decision): rules are in every plan. On a controller without the Private AI add-on (server
# started with WALLPRO_TEST_NO_AI=1) the screen still gets weather, time, queue, sensor and sheet rules; only the
# "people watching" conditions are left out, and the rest of a rule still holds.
import argparse, http.cookiejar, json, sys, urllib.request
ap = argparse.ArgumentParser(); ap.add_argument('--base', default='http://127.0.0.1:8096'); A = ap.parse_args(); B = A.base
fails = 0
def ok(c, what, extra=None):
    global fails
    print(("ok   " if c else "FAIL ") + what + ("" if c else f"  {extra}")); fails += 0 if c else 1
op = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
def r(m, p, b=None, o=None):
    try:
        x = (o or op).open(urllib.request.Request(B + p, data=None if b is None else json.dumps(b).encode(), method=m, headers={'Content-Type': 'application/json'})); t = x.read(); return x.status, (json.loads(t) if t else None)
    except urllib.error.HTTPError as e: return e.code, e.read()[:200]
r('POST', '/api/login', {'username': 'admin', 'password': 'admin'})
s, st = r('GET', '/api/ds/ai'); ok(s == 200 and st['allowed'] is False, 'this controller has no AI add-on', st)
items = [
 {'kind': 'text', 'title': 'Rain', 'secs': 5, 'when': {'kind': 'weather', 'is': 'rain'}},
 {'kind': 'text', 'title': 'Queue', 'secs': 5, 'when': {'kind': 'counter', 'name': 'Queue', 'op': 'above', 'value': 5, 'also': [{'kind': 'time', 'from': '07:00', 'to': '11:00'}]}},
 {'kind': 'text', 'title': 'Watched', 'secs': 5, 'when': {'kind': 'audience', 'op': 'above', 'value': 0}},
 {'kind': 'text', 'title': 'Watched at lunch', 'secs': 5, 'when': {'kind': 'audience', 'op': 'above', 'value': 0, 'also': [{'kind': 'time', 'from': '12:00', 'to': '14:00'}, {'kind': 'counter', 'name': 'Status', 'op': 'is', 'text': 'Open'}]}},
 {'kind': 'text', 'title': 'Sheet and people', 'secs': 5, 'when': {'kind': 'sheet', 'url': 'https://docs.google.com/spreadsheets/d/abc/edit#gid=0', 'cell': 'B2', 'op': 'below', 'value': 1, 'also': [{'kind': 'audience', 'op': 'above', 'value': 2}]}},
]
s, pl = r('PUT', '/api/ds/playlists', {'name': 'Plans', 'items': items}); ok(s == 200, 'rules can be saved without the add-on', pl)
r('PUT', '/api/ds/default', {'content': 'playlist:' + pl['id']})
s, pr = r('POST', '/signage/api/pair', {}, o=urllib.request.build_opener()); s, pp = r('POST', '/api/ds/players/pair', {'code': pr['code'], 'name': 'P'}); s, poll = r('GET', '/signage/api/pair/' + pr['id'], o=urllib.request.build_opener())
s, b = r('GET', '/signage/api/bundle?k=' + poll['key'], o=urllib.request.build_opener()); w = [i.get('when') for i in b['playlists'][pl['id']]['items']]
ok(w[0] and w[0]['kind'] == 'weather', 'a weather rule reaches the screen', w[0])
ok(w[1] and w[1]['kind'] == 'counter' and w[1]['also'][0]['kind'] == 'time', 'a queue and time rule reaches the screen', w[1])
ok(w[2] is None, 'a rule that is only "people watching" is left out (the item plays)', w[2])
ok(w[3] and w[3]['kind'] == 'time' and [a['kind'] for a in w[3]['also']] == ['counter'], 'mixed: the audience part is left out, the rest holds', w[3])
ok(w[4] and w[4]['kind'] == 'sheet' and not w[4].get('also'), 'mixed: the sheet part stays', w[4])
s, saved = r('GET', '/api/ds'); kept = next(p for p in saved['playlists'] if p['id'] == pl['id'])['items'][2]['when']
ok(kept and kept['kind'] == 'audience', 'the playlist itself keeps the audience rule for when the add-on is added', kept)
print('PASS' if fails == 0 else f'{fails} FAILED'); sys.exit(1 if fails else 0)
