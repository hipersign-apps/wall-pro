# 12 Dec 2026: control-room AI step 5 (SOP assistant) on a fresh Wall Pro :8096.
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
s, st = r('GET', '/api/state'); key = st['settings']['apiKey']
r('POST', '/api/alarms', {'name': 'Fire zone 3', 'trigger': 'webhook'}); r('POST', '/api/alarms', {'name': 'Network core down', 'trigger': 'webhook'})
s, st = r('GET', '/api/state'); net = [a for a in st['alarmRules'] if a['name'] == 'Network core down'][0]['id']
s, x = r('PUT', '/api/ai/sops', [{'name': 'Fire response', 'match': 'fire, smoke', 'steps': ['1. Confirm on the zone cameras', '2) Call the fire brigade: 997', '- Start evacuation announcement']},
                                  {'name': 'NOC: core outage', 'match': '', 'alarms': [net], 'steps': ['Check the core switch status page', 'Call the network on-call engineer']}])
ok(s == 200 and len(x) == 2 and x[0]['steps'][1] == 'Call the fire brigade: 997', 'procedures saved, numbering stripped', (s, x))
s, x = r('PUT', '/api/ai/sops', [{'name': 'Empty', 'steps': []}]); ok(s == 400, 'a procedure without steps is refused')
r('GET', '/api/alarm/' + urllib.parse.quote('Fire zone 3') + '?key=' + key)
s, inc = r('GET', '/api/ai/wall/incidents'); i0 = inc['incidents'][0]
ok([p['name'] for p in i0['sops']] == ['Fire response'], 'fire alarm -> Fire response procedure (matched by its words)', i0.get('sops'))
sop = i0['sops'][0]['id']
s, x = r('POST', f"/api/ai/wall/incidents/{i0['id']}/step", {'sop': sop, 'step': 0, 'done': True}); ok(s == 200, 'step 1 ticked', (s, x))
s, inc = r('GET', '/api/ai/wall/incidents'); ok(inc['incidents'][0]['sops'][0]['done'] == [0], 'the tick is kept')
s, lg = r('GET', '/api/logs?q=Fire%20response'); ok(s == 200 and any('step 1 done' in e['ev'] for e in lg), 'the tick is in the event log (and so in the incident report)', lg)
s, x = r('POST', f"/api/ai/wall/incidents/{i0['id']}/sop-wall", {'sop': sop}); ok(s == 200, 'steps put on the wall', (s, x))
s, st = r('GET', '/api/state'); ok(any('Fire response' in m['text'] for m in st['messages']), 'the wall message shows the procedure', st.get('messages'))
r('GET', '/api/alarm/' + urllib.parse.quote('Fire zone 3') + '?key=' + key + '&state=clear')
r('GET', '/api/alarm/' + urllib.parse.quote('Network core down') + '?key=' + key)
s, inc = r('GET', '/api/ai/wall/incidents'); ok([p['name'] for p in inc['incidents'][0]['sops']] == ['NOC: core outage'], 'NOC alarm -> its linked procedure', inc)
print('fails', fails)
