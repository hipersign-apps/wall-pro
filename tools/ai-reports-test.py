# 12 Dec 2026: control-room AI step 4 (incident reports, shift handover without the model) on a fresh Wall Pro :8096.
import json, urllib.request, http.cookiejar, urllib.parse, time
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
r('POST', '/api/alarms', {'name': 'Intrusion gate 2', 'trigger': 'webhook'})
r('GET', '/api/alarm/' + urllib.parse.quote('Intrusion gate 2') + '?key=' + key)
time.sleep(22)
s, rep = r('GET', '/api/ai/wall/reports'); ok(s == 200 and len(rep['incidents']) == 1 and rep['incidents'][0]['open'], 'incident followed while open', rep)
s, a = r('GET', '/api/alarms'); 
r('GET', '/api/alarm/' + urllib.parse.quote('Intrusion gate 2') + '?key=' + key + '&state=clear')
time.sleep(14)
s, rep = r('GET', '/api/ai/wall/reports'); inc = rep['incidents'][0]
ok(not inc['open'] and inc['meta']['headline'].startswith('Intrusion gate 2'), 'report written when it ended', inc)
s, t = r('GET', '/api/ai/wall/reports/' + inc['id']); txt = t['text']
ok('# Incident: Intrusion gate 2' in txt and '## Timeline' in txt and 'Alarm Intrusion gate 2' in txt and 'cleared' in txt, 'report: what happened, timeline with the alarm and its clearing', txt)
print(txt[:600])
s, sh = r('POST', '/api/ai/shift', {'hours': 2}); ok(s == 200 and '## Alarms' in sh['text'] and 'Intrusion gate 2' in sh['text'] and '## Open now' in sh['text'], 'shift report without the AI model (counted from the log)', (s, sh))
print(sh.get('text', '')[:700])
print('fails', fails)
