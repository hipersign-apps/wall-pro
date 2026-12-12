# 12 Dec 2026: control-room AI step 3 (alarm triage) against a fresh Wall Pro on :8096.
import json, urllib.request, http.cookiejar, urllib.parse
B = 'http://127.0.0.1:8096'
op = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
def r(m, p, b=None):
    try:
        x = op.open(urllib.request.Request(B + p, data=None if b is None else json.dumps(b).encode(), method=m, headers={'Content-Type': 'application/json'}))
        t = x.read(); return x.status, (json.loads(t) if t else None)
    except urllib.error.HTTPError as e:
        t = e.read()
        try: return e.code, json.loads(t)
        except Exception: return e.code, t[:200]
fails = 0
def ok(c, what, extra=None):
    global fails
    print(("ok   " if c else "FAIL ") + what + ("" if c else f"  {extra}")); fails += 0 if c else 1
r('POST', '/api/login', {'username': 'admin', 'password': 'admin'}); r('PUT', '/api/ai', {'on': True})
ids = {}
for n in ['Zone 3 entrance', 'Zone 3 car park', 'Gate 1', 'Lobby']:
    s, x = r('POST', '/api/sources', {'name': n, 'type': 'stream', 'addr': 'rtsp://10.0.0.9/' + n.replace(' ', '')}); ids[n] = x['id']
r('POST', '/api/layouts', {'name': 'Fire plan', 'wins': []})
s, st = r('GET', '/api/state'); key = st['settings']['apiKey']; fire = [l for l in st['layouts'] if l['name'] == 'Fire plan'][0]['id']
r('POST', '/api/alarms', {'name': 'Fire zone 3', 'trigger': 'webhook', 'highlight': [ids['Lobby']]})
r('POST', '/api/alarms', {'name': 'Door zone 3 forced', 'trigger': 'webhook'})
s, inc = r('GET', '/api/ai/wall/incidents'); ok(s == 200 and inc['incidents'] == [], 'no incidents when nothing is on', inc)
for n in ['Fire zone 3', 'Door zone 3 forced']:
    s, x = r('GET', '/api/alarm/' + urllib.parse.quote(n) + '?key=' + key); ok(s == 200, 'alarm started: ' + n, (s, x))
s, inc = r('GET', '/api/ai/wall/incidents'); inc = inc['incidents']
ok(len(inc) == 1 and len(inc[0]['items']) == 2, 'two alarms at once = one incident', inc)
i0 = inc[0]; print('    ', i0['headline'], '|', i0['summary'])
ok(set(i0['sources']) == {ids['Zone 3 entrance'], ids['Zone 3 car park'], ids['Lobby']}, 'its sources: Zone 3 cameras (by name) and the highlighted Lobby', i0['sources'])
ok(i0['suggestion'] and i0['suggestion']['action'] == 'place' and len(i0['suggestion']['sourceIds']) == 3, 'suggested wall: those 3 sources', i0['suggestion'])
s, inc2 = r('GET', '/api/ai/wall/incidents'); ok(inc2['incidents'][0]['suggestion']['id'] == i0['suggestion']['id'], 'the same suggestion while it waits (no pile-up)')
s, a = r('POST', '/api/ai/wall/apply', {'id': i0['suggestion']['id']}); ok(s == 200, 'operator applies the suggestion', (s, a))
s, st = r('GET', '/api/state'); lay = [l for l in st['layouts'] if l['id'] == st['onWall']][0]
ok(lay['id'] == 'L-ai-main' and sum(1 for w in lay['wins'] if w['src'] in ids.values()) == 3, 'the 3 sources are on the wall', lay['wins'])
s, e = r('POST', '/api/ai/wall/incidents/' + i0['id'] + '/explain', {}); ok(s == 400 and 'text model' in str(e), 'explain needs the text model', (s, e))
# An alarm with its own layout, alone, suggests that layout.
for n in ['Fire zone 3', 'Door zone 3 forced']: r('GET', '/api/alarm/' + urllib.parse.quote(n) + '?key=' + key + '&state=clear')
r('POST', '/api/alarms', {'name': 'Evacuation', 'trigger': 'webhook', 'layout': fire})
r('GET', '/api/alarm/Evacuation?key=' + key)
s, inc = r('GET', '/api/ai/wall/incidents'); inc = inc['incidents']
ok(len(inc) == 1 and inc[0]['suggestion'] and inc[0]['suggestion']['action'] == 'recall' and inc[0]['suggestion']['layoutId'] == fire, 'an alarm with its own layout suggests that layout', inc)
print('fails', fails)
