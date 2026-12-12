# 12 Dec 2026: control-room AI step 2 (ask the control room) against a fresh Wall Pro on :8096 with its data in $WPDATA.
import json, urllib.request, http.cookiejar, sqlite3, os, datetime as dt
B = 'http://127.0.0.1:8096'; DB = os.environ.get('WPDATA', '/tmp/wpl') + '/wallpro.db'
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
for i in range(1, 9): r('POST', '/api/sources', {'name': f'Camera {i}', 'type': 'stream', 'addr': f'rtsp://10.0.0.{i}/s'})
r('POST', '/api/users', {'username': 'ahmed', 'name': 'Ahmed', 'role': 'Operator', 'password': 'Passw0rd!long'})
now = dt.datetime.now(dt.timezone.utc)
def ago(**k): return (now - dt.timedelta(**k)).isoformat()
rows = [
  (ago(hours=30), 'System', 'Alert', 'Camera 7: No signal', 'Warning'), (ago(hours=29, minutes=30), 'System', 'Alert', 'Camera 7: Working again', 'OK'),
  (ago(hours=5), 'System', 'Alert', 'Camera 7: No signal', 'Warning'), (ago(hours=4), 'System', 'Alert', 'Camera 7: Working again', 'OK'),
  (ago(hours=3), 'System', 'Alert', 'Camera 2: Picture frozen for 30 s', 'Warning'), (ago(hours=2, minutes=50), 'System', 'Alert', 'Camera 2: Working again', 'OK'),
  (ago(days=10), 'System', 'Alert', 'Camera 7: No signal', 'Warning'), (ago(days=10, hours=-1), 'System', 'Alert', 'Camera 7: Working again', 'OK'),
  (ago(hours=6), 'System', 'Alarm', 'Alarm Fire zone 3: from the fire panel', 'Warning'), (ago(hours=5, minutes=50), 'Ahmed', 'Alarm', 'Alarm Fire zone 3 cleared', 'OK'),
  (ago(hours=2), 'Ahmed', 'Layout', 'Recalled Night shift', 'OK'), (ago(hours=1), 'Ahmed', 'Layout', 'Recalled SCADA', 'OK'), (ago(minutes=30), 'Administrator', 'Layout', 'Recalled Night shift', 'OK'),
]
c = sqlite3.connect(DB); c.executemany('INSERT INTO logs(t,user,cat,ev,res) VALUES(?,?,?,?,?)', rows); c.commit(); c.close()
def ask(q): return r('POST', '/api/ai/wall/question', {'text': q})
s, a = ask('How often did camera 7 lose signal this week?')
ok(s == 200 and 'Camera 7' in a['answer'] and 'twice' in a['answer'] and '1 h 30 min' in a['answer'] and len(a['events']) == 4, 'camera 7 this week: twice, 1 h 30 min down', (s, a))
print('    ', a.get('answer'))
s, a = ask('how often did camera 7 lose signal in the last 30 days'); ok(s == 200 and '3 times' in a['answer'], 'camera 7, last 30 days: 3 times', a)
s, a = ask('which cameras failed most today?'); ok(s == 200 and a['answer'].startswith('Most problems today') and 'Camera 7' in a['answer'] and 'Camera 2' in a['answer'], 'which failed most today', a)
print('    ', a.get('answer'))
s, a = ask('what alarms went off this week?'); ok(s == 200 and '1 alarm' in a['answer'] and 'Fire zone 3' in a['answer'], 'alarms this week', a)
s, a = ask('what did Ahmed do today?'); ok(s == 200 and 'Ahmed did 3 things' in a['answer'], 'what did Ahmed do today', a)
print('    ', a.get('answer'))
s, a = ask('which layout was recalled most this week?'); ok(s == 200 and 'Night shift (2)' in a['answer'], 'layouts recalled', a)
s, a = ask('what is down now?'); ok(s == 200 and a['period'] == 'now', 'what is down now', a)
s, a = ask('كم مرة فقدت الكاميرا ٧ الإشارة هذا الأسبوع؟'); ok(s == 200 and 'Camera 7' in a['answer'] and '2 مرة' in a['answer'], 'Arabic: camera 7 this week', (s, a))
print('    ', a.get('answer'))
s, a = ask('ما هي الإنذارات اليوم'); ok(s == 200 and 'إنذار' in a['answer'], 'Arabic: alarms today', (s, a))
s, a = ask('write me a poem about the sea'); ok(s == 400 and 'text model' in str(a), 'other questions need the text model', (s, a))
print('fails', fails)
