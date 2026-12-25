#!/usr/bin/env python3
# 25 Dec 2026: Queue Pro server test, on a fresh server (admin/admin) started with WALLPRO_QUEUE_TEST=1:
# branches, tickets from desk, kiosk and phone, smart order, waiting-time forecast, counters, journeys, appointments,
# screens and their rights, printing, text messages, reports, privacy, the day change, and a restart (--restarted, with
# WALLPRO_QUEUE_SHIFT set to the minutes the test moved the clock, printed at its end).
import base64, datetime, http.cookiejar, http.server, json, os, socketserver, sys, threading, time, urllib.request, urllib.error
B = os.environ.get('WP_URL', 'http://127.0.0.1:8097'); fails = []
class C:
    def __init__(s, key=None): s.o = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar())); s.key = key
    def r(s, m, p, b=None, raw=False):
        q = urllib.request.Request(B + p, data=None if b is None else json.dumps(b).encode(), method=m, headers={'Content-Type': 'application/json', **({'X-Queue-Key': s.key} if s.key else {})})
        try:
            with s.o.open(q) as f: t = f.read(); return f.status, t if raw else (json.loads(t) if t else None)
        except urllib.error.HTTPError as e:
            t = e.read()
            try: return e.code, json.loads(t)
            except Exception: return e.code, t.decode(errors='replace')
def ok(c, m, x=None):
    print(('ok   ' if c else 'FAIL ') + m + ('' if c else f'  {str(x)[:400]}')); c or fails.append(m)
A = C(); PUB = C()
ok(A.r('POST', '/api/login', {'username': 'admin', 'password': 'admin'})[0] == 200, 'signed in')
if '--restarted' in sys.argv:
    s, x = A.r('GET', '/api/q'); b = next(b for b in x['branches'] if b['n'][0] == 'City Clinic'); s, st = A.r('GET', '/api/q/b/' + b['id'])
    want = json.load(open('/tmp/queue-before.json')); ok([t['no'] for t in st['tk']] == want['tk'] and st['b']['seq'] == want['seq'], 'after a restart the waiting tickets and numbers are the same', [t['no'] for t in st['tk']])
    sys.exit(1 if fails else 0)
ok(PUB.r('GET', '/api/q')[0] == 401, 'not signed in: refused')
n3 = lambda a: [a, a + ' ar', a + ' zh']
svc = lambda i, p, n, avg, **k: dict(id=i, p=p, n=n3(n), avg=avg, on=True, **k)
cfg = dict(n=n3('City Clinic'), venue='hospital', tz='Asia/Kolkata', hours=['00:00-24:00'] * 7, svc=[svc(1, 'R', 'Registration', 3), svc(2, 'D', 'Doctor', 10), svc(3, 'P', 'Pharmacy', 4)],
           cn=[dict(id=4, no=1, sk=[1]), dict(id=5, no=2, sk=[2]), dict(id=6, no=3, sk=[3, 1])], jr=[dict(id=7, n=n3('Doctor visit'), st=[1, 2, 3])], set=dict(newDay=0, onlineBook=True, voice=['en', 'ar']))
s, b = A.r('POST', '/api/q/b', cfg); ok(s == 200, 'branch added', b); bid, code = b['id'], b['code']; P = '/api/q/b/' + bid
s, x = A.r('POST', '/api/q/b', {**cfg, 'svc': []}); ok(s == 400, 'a branch without services is refused', x)
s, x = A.r('POST', '/api/q/b', {**cfg, 'hours': ['25:00-3'] * 7}); ok(s == 400 and 'opening hours' in x['error'], 'wrong hours are refused', x)
def do(a, **k): return A.r('POST', P + '/do', dict(a=a, **k))
def st(): return A.r('GET', P)[1]
moved = 0
def clock(m):
    global moved; moved += m; A.r('POST', '/api/q/test/clock', {'add': m})
def join(s_, **k): s, x = do('join', s=s_, **k); assert s == 200, x; return x['extra']
# ---- order, forecast, calls
t1 = join(1); t2 = join(1); clock(4); t3 = join(1, cls='senior')
s, x = A.r('GET', P); ok([t['no'] for t in x['tk']] == ['R001', 'R002', 'R003'], 'numbers run on', x['tk'])
ok(all(t.get('eta') is None for t in x['tk']), 'no open counter: no waiting time is promised')
s, e = do('next', c=4); ok(s == 409 and 'Open this counter' in e['error'], 'a closed counter cannot call', e)
s, x = do('take', c=4); ok(s == 200 and x['state']['b']['cn'][0]['who'], 'counter opened by the person')
et = {t['no']: round(t['eta'], 1) for t in x['state']['tk']}; ok(et == {'R003': 0.0, 'R001': 3.5, 'R002': 7.0}, 'forecast: senior first, then 3 min each plus the change-over', et)
ok(abs(x['state']['etaNew']['1'] - 10.5) < .1 and x['state']['etaNew'].get('2') is None, 'waiting time for a new visitor', x['state']['etaNew'])
s, x = do('next', c=4); cur = next(t for t in x['state']['tk'] if t['st'] == 'called'); ok(cur['no'] == 'R003', 'smart order calls the senior visitor first', cur)
s, e = do('next', c=4); ok(s == 409, 'one visitor at a time', e)
do('start', c=4); clock(2); s, x = do('fnext', c=4); ok(next(t for t in x['state']['tk'] if t['st'] == 'called')['no'] == 'R001', 'finish and call next')
s, x = do('recall', c=4); ok(x['state']['b']['calls'][0]['no'] == 'R001' and x['state']['b']['ev'] == 3, 'called again', x['state']['b']['calls'])
s, x = do('noshow', c=4); ok(x['state']['stats']['nos'] == 1, 'no-show counted')
s, x = do('back', id=t1['id']); ok(any(t['no'] == 'R001' and t['st'] == 'wait' for t in x['state']['tk']), 'a no-show can come back')
# fairness: after 3 jumps the longest waiting goes first
A.r('PUT', P, {'rules': dict(fair=2, vip=100)})
for i in range(4): join(1, cls='vip')
seen = []
for i in range(3): s, x = do('next', c=4); seen.append(next(t for t in x['state']['tk'] if t['st'] == 'called')['cls']); do('finish', c=4)
ok(seen == ['vip', 'vip', 'std'], 'fairness turn after two jumps', seen)
s, x = do('next', c=4); do('hold', c=4); s, x = A.r('GET', P); h = next(t for t in x['tk'] if t['st'] == 'hold'); s, x = do('unhold', c=4, id=h['id']); ok(s == 200 and any(t['id'] == h['id'] and t['st'] == 'called' for t in x['state']['tk']), 'hold and call back', x)
do('start', c=4); s, x = do('transfer', c=4, to=6); tr = next(t for t in x['state']['tk'] if t['id'] == h['id']); ok(tr['only'] == 6 and tr['st'] == 'wait', 'sent to one counter', tr)
do('take', c=5); s, x = A.r('GET', P); ok(not x['b']['cn'][0]['open'] and x['b']['cn'][1]['open'], 'one person works at one counter at a time', x['b']['cn'])
while True:
    s, x = A.r('GET', P); w = [t for t in x['tk'] if t['st'] == 'wait']
    if not w: break
    do('remove', id=w[0]['id'])
# ---- roles
A.r('POST', '/api/users', {'name': 'Meera', 'username': 'meera', 'password': 'Meera-pass-1', 'role': 'Operator'}); O = C(); s, x = O.r('POST', '/api/login', {'username': 'meera', 'password': 'Meera-pass-1'})
if s != 200: print('     (sign-in of the staff member)', s, x)
O.r('POST', '/api/me/password', {'old': 'Meera-pass-1', 'new': 'Meera-pass-2'})
s, x = O.r('POST', P + '/do', {'a': 'next', 'c': 5}); ok(s == 409 and 'working at this counter' in str(x), "staff cannot act at someone else's counter", (s, x))
s, x = O.r('PUT', P, {'n': n3('Hacked')}); ok(s == 403, 'staff cannot change the setup', x)
s, x = O.r('POST', P + '/do', {'a': 'skill', 'c': 5, 's': 1}); ok(s == 409, 'staff cannot change who serves what', x)
s, u = A.r('GET', '/api/q'); me = next(z for z in u['users'] if z['name'] == 'Meera'); A.r('PUT', P, {'staff': [u['me']['id']]}); ok(O.r('GET', P)[0] == 404 and O.r('GET', '/api/q')[1]['branches'] == [], 'a branch can be kept to its own staff', (O.r('GET', P)[0], O.r('GET', '/api/q'))); A.r('PUT', P, {'staff': []}); ok(O.r('GET', P)[0] == 200, 'and opened to all again')
# ---- journey from the phone
s, f = PUB.r('GET', f'/api/q/p/{code}'); ok(s == 200 and 'City Clinic' == f['b']['n'][0] and 'tk' not in f, 'the phone page sees the services', f)
s, t = PUB.r('POST', f'/api/q/p/{code}/join', {'jr': 7, 'phone': '+91 98470 12345', 'name': 'Anita', 'cls': 'urgent', 'lang': 'zh'}); ok(s == 200 and t['no'].startswith('R') and t['cls'] == 'std', 'joined from the phone; urgent is not for visitors to choose', t)
TK = f"/api/q/p/{code}/t/{t['key']}"; ok('姓名' not in str(t) and t['msg'][0]['x'].startswith(t['no'] + '：'), 'the message is in the visitor’s language', t['msg'])
do('take', c=4); do('next', c=4); do('finish', c=4); s, x = PUB.r('GET', TK); ok(x['t']['s'] == 2 and x['t']['st'] == 'wait' and x['t']['no'] == t['no'], 'journey: same ticket, next step', x['t'])
s, x = PUB.r('POST', TK, {'a': 'late'}); ok(s == 200, 'asked for more time'); PUB.r('POST', TK, {'a': 'say', 'x': 'I am outside'})
s, x = A.r('GET', P); z = next(q for q in x['tk'] if q['id'] == t['id']); ok(z['say'] == 'I am outside' and z['back'] == 6 and z['phone'] == '…2345', 'staff see the message; the number is shortened', z)
do('take', c=5); do('next', c=5); do('finish', c=5); do('take', c=6); do('next', c=6); do('finish', c=6); s, x = PUB.r('GET', TK); ok(x['t']['st'] == 'done', 'visit finished', x['t'])
s, x = PUB.r('POST', TK, {'a': 'rate', 'n': 2, 'x': '=cmd|bad'}); ok(s == 200 and x['rate'] == 2, 'rated'); s, x = PUB.r('POST', TK, {'a': 'leave'}); ok(s == 409, 'a finished visit cannot be left', x)
ok(PUB.r('GET', f'/api/q/p/{code}/t/' + 'a' * 16)[0] == 409, "a guessed ticket address shows nothing")
# ---- appointments
s, x = A.r('GET', P); now, off = x['now'], x['off']; day = (datetime.datetime(1970, 1, 1) + datetime.timedelta(minutes=now + off)).date(); tom = day + datetime.timedelta(days=1)
ok(off == 330, 'branch time zone', off); s, sl = PUB.r('GET', f'/api/q/p/{code}/slots?s=2&d={tom}'); ok(s == 200 and len(sl) == 48 and (sl[0] + 330) % 1440 == 0, 'free times of a day, in the branch’s time', len(sl) if s == 200 else sl)
s, bk = PUB.r('POST', f'/api/q/p/{code}/book', {'s': 2, 't': sl[20], 'name': 'Ravi', 'phone': '9847012345'}); ok(s == 200 and len(bk['code']) == 6, 'booked online', bk)
s, x = PUB.r('POST', f'/api/q/p/{code}/book', {'s': 2, 't': sl[20], 'name': 'Sita', 'phone': '9847012346'}); ok(s == 409, 'the same time cannot be booked twice', x)
ok(sl[20] not in PUB.r('GET', f'/api/q/p/{code}/slots?s=2&d={tom}')[1], 'a taken time is not offered')
# ---- screens
s, pr = PUB.r('POST', '/api/q/screen/pair', {}); K = C(pr['key']); ok(K.r('GET', '/api/q/screen')[1] == {'pending': True}, 'a new screen waits for its code')
s, x = A.r('POST', '/api/q/devices', {'code': '000000', 'branch': bid, 'kind': 'kiosk', 'name': 'x'}); ok(s == 400, 'a wrong code is refused', x)
got = []
class H(socketserver.BaseRequestHandler):
    def handle(s):
        d = b''
        while (c := s.request.recv(65536)): d += c
        got.append(d)
srv = socketserver.TCPServer(('127.0.0.1', 0), H); threading.Thread(target=srv.serve_forever, daemon=True).start()
s, dk = A.r('POST', '/api/q/devices', {'code': pr['code'], 'branch': bid, 'kind': 'kiosk', 'name': 'Entrance', 'print': 'network', 'printer': f'127.0.0.1:{srv.server_address[1]}'}); ok(s == 200, 'kiosk paired', dk)
s, x = K.r('GET', '/api/q/screen'); ok(s == 200 and x['device']['name'] == 'Entrance' and 'Anita' not in json.dumps(x) and '98470' not in json.dumps(x), 'the kiosk sees no names or numbers of visitors')
s, kt = K.r('POST', '/api/q/screen/join', {'s': 3, 'lang': 'ar', 'grp': 3, 'cls': 'vip'}); ok(s == 200 and kt['cls'] == 'std' and kt['link'].endswith(f"/q/{code}/{kt['key']}"), 'ticket from the kiosk (VIP is off for visitors)', kt)
bits = bytes(range(72)) * 300; s, x = K.r('POST', '/api/q/screen/print', {'bits': base64.b64encode(bits).decode()}); time.sleep(.5); d = got[0] if got else b''
pic = b''; i = d.find(b'\x1dv0')
while i >= 0: w = d[i+4] + d[i+5] * 256; h = d[i+6] + d[i+7] * 256; pic += d[i+8:i+8+w*h]; i = d.find(b'\x1dv0', i + 8 + w * h)
ok(s == 200 and pic == bits and d.endswith(b'\x1dVB\x00'), 'the receipt printer gets the whole ticket picture and a cut', (s, x, len(pic)))
s, x = K.r('POST', '/api/q/screen/print', {'bits': base64.b64encode(b'123').decode()}); ok(s == 400, 'a wrong picture is refused')
ok(K.r('GET', P)[0] == 401 and K.r('POST', P + '/do', {'a': 'next', 'c': 6})[0] == 401, 'a kiosk cannot do what staff do')
s, x = K.r('POST', '/api/q/screen/arrive', {'code': bk['code']}); ok(s == 409, "tomorrow's appointment cannot check in today", x)
# ---- text messages through a gateway
sms = []
class G(http.server.BaseHTTPRequestHandler):
    def do_POST(s): sms.append((s.headers.get('Authorization'), json.loads(s.rfile.read(int(s.headers['Content-Length']))))); s.send_response(200); s.end_headers()
    def log_message(s, *a): pass
gs = http.server.HTTPServer(('127.0.0.1', 0), G); threading.Thread(target=gs.serve_forever, daemon=True).start(); gu = f'http://127.0.0.1:{gs.server_address[1]}/send'
s, x = A.r('PUT', '/api/q/global', {'smsOn': True, 'smsUrl': gu, 'smsBody': 'x'}); ok(s == 400, 'a gateway needs {to} and {text}', x)
s, x = A.r('PUT', '/api/q/global', {'smsOn': True, 'smsUrl': gu, 'smsBody': '{"to":"{to}","msg":"{text}"}', 'smsHeader': 'Authorization: Bearer abc', 'publicUrl': 'https://q.example.com', 'test': '9847000000'}); ok(s == 200 and x['test'] == 'ok', 'test message sent', x)
ok('abc' not in json.dumps(A.r('GET', '/api/q')[1]), 'the gateway secret is never shown'); s, t = PUB.r('POST', f'/api/q/p/{code}/join', {'s': 3, 'phone': '+91 98470 12345'}); time.sleep(.6)
ok(sms[-1][0] == 'Bearer abc' and sms[-1][1]['to'] == '+919847012345' and f"https://q.example.com/q/{code}/{t['key']}" in sms[-1][1]['msg'], 'the visitor gets a text with the link', sms[-1:])
s, x = A.r('PUT', '/api/q/global', {'smsUrl': gu + '2'}); PUB.r('POST', f'/api/q/p/{code}/join', {'s': 3, 'phone': '9847012399'}); time.sleep(.6); ok(sms[-1][0] is None, 'a changed gateway address does not get the old secret', sms[-1])
n = len(sms); do('take', c=6); do('next', c=6); do('start', c=6); clock(1.5); time.sleep(1.2); ok(any('almost' in m[1]['msg'] for m in sms[n:]), 'told when it is almost their turn', sms[n:])
do('finish', c=6)
# ---- alert, removing things in use, licence count, reports
s, x = do('alert', x=['Please leave the building', '', '']); ok(K.r('GET', '/api/q/screen')[1]['b']['alert'][0] == 'Please leave the building', 'an alert reaches the screens'); do('alert')
s, x = A.r('GET', P); ok('alert' not in x['b'], 'and ends')
s, e = A.r('PUT', P, {'svc': [z for z in x['b']['svc'] if z['id'] != 3]}); ok(s == 400 and 'waiting' in e['error'], 'a service with visitors waiting cannot be removed', e)
s, x = A.r('PUT', P, {'svc': x['b']['svc'] + [dict(id=0, p='X', n=['X-ray', '', ''], avg=8, on=True)], 'cn': x['b']['cn'] + [dict(id=0, no=0, sk=[1, 999])]}); ok(s == 200 and x['b']['svc'][-1]['id'] > 7 and x['b']['cn'][-1]['no'] == 4 and x['b']['cn'][-1]['sk'] == [1], 'services and counters can be added while the day runs', x)
s, r = A.r('GET', P + f'/report?from={day}&to={day}'); ok(s == 200 and r['stats']['all'] >= 10 and r['rates'][1] == 1 and sum(r['bins']) == r['stats']['all'] and any(z['who'] for z in r['staff']), 'report', r)
s, x = A.r('GET', P + f'/report?from={day}&to={day}&csv=1', raw=True); ok(s == 200 and x.decode('utf-8-sig').startswith('day,ticket') and "'=cmd|bad" in x.decode() and 'Anita' not in x.decode(), 'CSV export: no names, and no formulas from visitors’ comments')
# ---- the day change
x = st(); q0 = [t['no'] for t in x['tk'] if t['st'] in ('wait', 'called', 'serving', 'hold')]
s, y = A.r('GET', P + '?rev=' + str(x['rev'])); ok(y.get('same'), 'nothing changed: a tiny answer', y)
clock(1440); s, x = A.r('GET', P); ok(x['tk'] == [] and x['b']['seq'] == {} and not any(c['open'] for c in x['b']['cn']) and x['b']['day'] == str(tom), 'a new day starts clean', (x['tk'], x['b']['day']))
s, x = A.r('GET', P + '?full=true'); ok(len(x['past']) == 1 and x['past'][0]['d'] == str(day), 'yesterday is kept for the forecast', x['past'])
s, kt = K.r('POST', '/api/q/screen/arrive', {'code': bk['code']}); ok(s == 200 and kt['no'] == 'D001', 'appointment checked in at the kiosk', kt); ok(K.r('POST', '/api/q/screen/arrive', {'code': bk['code']})[0] == 409, 'only once')
A.r('PUT', P, {'set': dict(newDay=0, keepDays=1, onlineBook=True)}); clock(1440 * 3); A.r('GET', P); s, x = A.r('GET', P + f'/closed'); s, r = A.r('GET', P + f'/report?from={day}&to={day}'); ok(r['stats']['all'] >= 10, 'old tickets still count')
import sqlite3
db = os.environ.get('WALLPRO_DATA')
if db: d = sqlite3.connect(db + '/queue.db'); rows = ' '.join(r[0] for r in d.execute('SELECT json FROM tickets')) + ' '.join(r[0] for r in d.execute('SELECT json FROM appts')); ok('Anita' not in rows and '9847012345' not in rows and 'I am outside' not in rows and 'Ravi' not in rows, 'names, numbers and messages are removed after the days set')
A.r('DELETE', '/api/q/devices/' + dk['id']); ok(K.r('GET', '/api/q/screen')[0] == 410, 'a removed screen stops')
# ---- 25 Dec 2026, after comparing with other queue systems: questions, video, outcomes, broadcast, look, near, warnings, moving a booking, rating tablet, chat
class M(socketserver.StreamRequestHandler):
    def handle(s):
        w = lambda x: s.wfile.write(x.encode() + b'\r\n'); w('220 t'); d = []
        while (l := s.rfile.readline()):
            u = l.strip().upper()
            if u.startswith((b'EHLO', b'HELO')): w('250 t')
            elif u == b'DATA':
                w('354 go')
                while (x := s.rfile.readline()) not in (b'.\r\n', b''): d.append(x)
                mails.append(b''.join(d).decode(errors='replace')); d = []; w('250 ok')
            elif u == b'QUIT': w('221 bye'); break
            else: w('250 ok')
mails = []; ms = socketserver.ThreadingTCPServer(('127.0.0.1', 0), M); threading.Thread(target=ms.serve_forever, daemon=True).start()
s, x = A.r('PUT', '/api/alerts', {'smtpHost': '127.0.0.1', 'smtpPort': ms.server_address[1], 'smtpTls': False, 'from': 'q@example.com'}); print('     (mail server set)', s)
C0 = dict(n=n3('Loan Office'), venue='bank', tz='Asia/Kolkata', hours=['00:00-24:00'] * 7, svc=[svc(1, 'L', 'Loans', 5, kw='loan money قرض 贷款', video=True, ask=[dict(n=n3('Purpose'), req=True, opts=[n3('Home'), n3('Car')]), dict(n=n3('Salary slip number'), req=False, opts=[])]), svc(2, 'C', 'Cards', 5, kw='card')], cn=[dict(id=4, no=1, sk=[1, 2], meet='https://meet.example.com/room1')], jr=[],
    set=dict(newDay=0, outcomes=[n3('Approved'), n3('Refused')], warnTo='boss@example.com, +919800000001', warnWait=10, warnEmpty=True, warnRate=True, report='daily', color='#ffee00', logo='data:image/png;base64,' + base64.b64encode(b'\x89PNG\r\n\x1a\n' + b'0' * 50).decode(), remind=24, onlineBook=True))
s, L = A.r('POST', '/api/q/b', C0); ok(s == 200, 'second branch', L); LP = '/api/q/b/' + L['id']; LC = '/api/q/p/' + L['code']
ld = lambda a, **k: A.r('POST', LP + '/do', dict(a=a, **k))
s, x = A.r('PUT', LP, {'set': dict(logo='data:image/png;base64,' + base64.b64encode(b'<svg onload=alert(1)>').decode())}); ok(s == 400, 'a logo that is not a picture is refused', x)
s, x = A.r('PUT', LP, {'cn': [dict(id=4, no=1, sk=[1, 2], meet='javascript:alert(1)')]}); ok(s == 400, 'a wrong video link is refused', x)
s, x = PUB.r('GET', LC); lg = PUB.r('GET', x['b']['logo'], raw=True); ok(lg[1][:4] == b'\x89PNG' and x['b']['color'] == '#ffee00', 'own logo and colour reach the visitor pages')
s, x = PUB.r('POST', LC + '/join', {'s': 1}); ok(s == 409 and 'star' in x['error'], 'a required question must be answered', x)
s, v = PUB.r('POST', LC + '/join', {'s': 1, 'ans': [1, 'S-77'], 'mode': 'video', 'phone': '+919811111111', 'name': 'Omar'}); ok(s == 200 and v['mode'] == 'video' and 'meet' not in v, 'joined for a video call', v)
s, x = PUB.r('POST', LC + '/join', {'s': 2, 'mode': 'video'}); ok(x['mode'] == 'here', 'video only where the service offers it'); PUB.r('POST', f"{LC}/t/{x['key']}", {'a': 'leave'})
s, st2 = A.r('GET', LP); ok([a['a'][0] for a in st2['tk'][0]['ans']] == ['Car', 'S-77'], 'the answers show at the counter', st2['tk'][0]['ans'])
n = len(sms); s, x = ld('broadcast', x='We are running late'); time.sleep(.5); ok(x['extra']['n'] == 1 and any('running late' in m[1]['msg'] for m in sms[n:]), 'message to everybody waiting', x['extra'])
clock(6); time.sleep(1); ok(any('No open counter for Loans' in m for m in mails) and any(m[1]['to'] == '+919800000001' for m in sms[n:]), 'managers warned: nobody serves a waiting visitor', mails)
ld('take', c=4); clock(6); time.sleep(1); ok(any('has waited' in m for m in mails), 'managers warned: waiting too long'); k = len(mails); clock(3); time.sleep(.8); ok(len(mails) == k, 'the same warning is not repeated at once')
ld('next', c=4); ld('start', c=4); s, x = PUB.r('GET', f"{LC}/t/{v['key']}"); ok(x['t']['meet'] == 'https://meet.example.com/room1', 'the video link opens when called', x['t'])
s, pr = PUB.r('POST', '/api/q/screen/pair', {}); RT = C(pr['key']); s, x = A.r('POST', '/api/q/devices', {'code': pr['code'], 'branch': L['id'], 'kind': 'rate', 'name': 'Rate', 'counter': 4}); ok(s == 200, 'rating tablet paired', x)
clock(1); ld('finish', c=4, out=1); ok(RT.r('GET', '/api/q/screen')[1]['rate'] == v['no'], 'the tablet asks the visitor who just finished'); s, x = RT.r('POST', '/api/q/screen/rate', {'n': 1}); time.sleep(.6); ok(s == 200 and any('gave 1 out of 5' in m for m in mails), 'rated on the tablet; managers warned', mails[-1:])
ok(RT.r('POST', '/api/q/screen/rate', {'n': 5})[0] == 409, 'one rating per visit')
s, x = A.r('GET', LP); d0 = x['b']['day']; s, r = A.r('GET', LP + f'/report?from={d0}&to={d0}'); ok(r['outcomes'][1]['k'] == 1 and r['outcomes'][0]['k'] == 0, 'outcomes counted in the report', r['outcomes'])
A.r('PUT', LP, {'set': {**x['b']['set'], 'near': 200, 'lat': 10.0, 'lon': 76.0}}); s, e = PUB.r('POST', LC + '/join', {'s': 2}); ok(s == 409 and 'location' in e['error'], 'near only: a location is needed', e)
s, e = PUB.r('POST', LC + '/join', {'s': 2, 'lat': 10.01, 'lon': 76.0}); ok(s == 409 and 'too far' in e['error'], 'near only: 1.1 km away is refused', e); s, e = PUB.r('POST', LC + '/join', {'s': 2, 'lat': 10.001, 'lon': 76.0, 'phone': '+919811111111'}); ok(s == 200, 'near only: 110 m away is fine', e); PUB.r('POST', f"{LC}/t/{e['key']}", {'a': 'leave'})
A.r('PUT', LP, {'set': {**x['b']['set'], 'near': 0}})
# a booking: reminder, moving, cancelling, by the visitor
dt = datetime.date.fromisoformat(d0) + datetime.timedelta(days=2); s, sl = PUB.r('GET', f'{LC}/slots?s=2&d={dt}'); n = len(sms); s, bk2 = PUB.r('POST', LC + '/book', {'s': 2, 't': sl[10], 'name': 'Lina', 'phone': '+919822222222'}); time.sleep(.5)
import re
lk = re.search(r'/q/\w+/a/(\w{16})', sms[-1][1]['msg']); ok(lk, 'the booking text has a link to change it', sms[-1]); AK = f'{LC}/a/{lk.group(1)}'
s, x = PUB.r('GET', AK); ok(x['a']['code'] == bk2['code'] and x['a']['st'] == 'booked', 'the visitor sees the booking'); s, x = PUB.r('POST', AK, {'a': 'move', 't': sl[12]}); ok(s == 200 and x['t'] == sl[12], 'moved by the visitor', x); ok(sl[10] in PUB.r('GET', f'{LC}/slots?s=2&d={dt}')[1], 'the old time is free again')
n = len(sms); mn_ = A.r('GET', LP)[1]['now']; clock(sl[12] - mn_ - 1430); time.sleep(1.2); ok(any('reminder' in m[1]['msg'] for m in sms[n:]), 'reminder a day before', sms[n:]); k = len([m for m in sms if 'reminder' in m[1]['msg']]); time.sleep(1); ok(len([m for m in sms if 'reminder' in m[1]['msg']]) == k, 'only one reminder')
ok(any('Visitors:' in m and 'queue-' in m for m in mails), 'the daily report came by e-mail with its list', mails[-1:]); s, x = PUB.r('POST', AK, {'a': 'cancel'}); ok(x['st'] == 'cancel', 'cancelled by the visitor')
# chat
s, x = A.r('PUT', '/api/q/global', {'chatOn': True}); s, g = A.r('GET', '/api/q'); CH = '/' + g['sms']['chat'].split('/', 3)[3]; ok(CH.startswith('/api/q/chat/'), 'chat address', CH)
ok(PUB.r('GET', CH + '?hub.mode=subscribe&hub.challenge=4711&hub.verify_token=' + CH.rsplit('/', 1)[1], raw=True)[1] == b'4711' and PUB.r('POST', '/api/q/chat/' + 'a' * 32, {})[0] == 404, 'the gateway can check the address; a wrong one is refused')
def wa(text, fr='919833333333'):
    n = len(sms); s, x = PUB.r('POST', CH, {'object': 'whatsapp_business_account', 'entry': [{'changes': [{'value': {'messages': [{'from': fr, 'type': 'text', 'text': {'body': text}}]}}]}]}); time.sleep(.35); return [m[1]['msg'] for m in sms[n:] if m[1]['to'] == '+' + fr]
m = wa('hi'); ok(len(m) == 1 and '1. City Clinic' in m[0] and '2. Loan Office' in m[0], 'chat: choose a branch', m); m = wa('2'); ok('1. Loans' in m[0] and '2. Cards' in m[0], 'chat: choose a service', m)
m = wa('I lost my card'); ok(m and 'C00' in m[0] and '/q/' + L['code'] in m[0], 'chat: plain words find the service and give a ticket', m); m = wa('1'); ok('0 ahead' in m[0], 'chat: place in the queue', m); m = wa('وقت'); ok('تراجع' in m[0], 'chat: more time, in Arabic', m)
ld('take', c=4); n = len(sms); ld('next', c=4); time.sleep(.4); ok(any('ear' not in x[1]['msg'] and 'C00' in x[1]['msg'] for x in sms[n:]), 'chat: called', sms[n:]); n = len(sms); ld('finish', c=4); time.sleep(.4); ok(any('1' in x[1]['msg'] and '5' in x[1]['msg'] for x in sms[n:]), 'chat: asked for a rating', sms[n:]); m = wa('5'); ok(m and A.r('GET', LP + '/closed')[1][0].get('rate') == 5, 'chat: rated', m)
q = urllib.request.Request(B + CH, data=b'From=whatsapp%3A%2B919844444444&Body=%E8%B4%B7%E6%AC%BE', headers={'Content-Type': 'application/x-www-form-urlencoded'}); n = len(sms); rr = urllib.request.urlopen(q).read(); time.sleep(.4); ok(rr == b'<Response/>' and sms[-1][1]['to'] == '+919844444444' and '网点' in sms[-1][1]['msg'], 'chat: Twilio’s form, answered in Chinese', sms[-1])
A.r('PUT', '/api/q/global', {'chatOn': False}); ok(PUB.r('POST', CH, {})[0] == 404, 'chat switched off'); ok(A.r('DELETE', LP)[0] == 200, 'branch removed')
join(1); join(2); x = st(); json.dump(dict(tk=[t['no'] for t in x['tk']], seq=x['b']['seq']), open('/tmp/queue-before.json', 'w'))
open('/tmp/queue-shift', 'w').write(str(moved)); print(f'\n{len(fails)} failed'); sys.exit(1 if fails else 0)
