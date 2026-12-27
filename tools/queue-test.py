#!/usr/bin/env python3
"""25 Dec 2026, Queue Pro end-to-end test. Starts its own Wall Pro server (fresh data) and stand-ins for an SMS gateway,
Meta's WhatsApp Cloud API and a network receipt printer.

  python3 tools/queue-test.py [--dll server/bin/Release/net8.0/WallPro.Server.dll] [--port 8096] [--no-browser]

Checks: joining, smart order (the pages' JavaScript must agree with the server), calling, transfer, journeys, hold, no-show,
appointments (no double booking), the phone page, geofence, kiosk, TV, keypad, printing, SMS, WhatsApp chat with its
signature, roles, day change, reports and CSV, privacy, then every page in English, Arabic and Chinese on a computer and a
phone: no error, no untranslated text, nothing wider than the screen.
"""
import argparse, atexit, base64, datetime, hashlib, hmac, http.cookiejar, http.server, json, os, shutil, signal, socket, subprocess, sys, tempfile, threading, time, urllib.request, urllib.error, urllib.parse
HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.dirname(HERE)
ap = argparse.ArgumentParser(); ap.add_argument('--dll', default=os.path.join(ROOT, 'server/bin/Release/net8.0/WallPro.Server.dll')); ap.add_argument('--port', type=int, default=8096); ap.add_argument('--no-browser', action='store_true'); ap.add_argument('--shots'); ap.add_argument('--exe'); A = ap.parse_args()
if not A.exe and os.path.exists('/usr/bin/google-chrome'): A.exe = '/usr/bin/google-chrome'
B = f'http://127.0.0.1:{A.port}'; fails = 0; count = 0
def ok(c, what, extra=''):
    global fails, count
    count += 1; fails += 0 if c else 1; print(('ok    ' if c else 'FAIL  ') + what + ('' if c else f'   {str(extra)[:400]}'), flush=True)

# ---- stand-ins ----
got = {'sms': [], 'wa': []}
class H(http.server.BaseHTTPRequestHandler):
    def do_POST(self):
        b = self.rfile.read(int(self.headers.get('Content-Length', 0))); k = 'wa' if 'messages' in self.path else 'sms'; got[k].append((self.path, dict(self.headers), json.loads(b))); self.send_response(200); self.end_headers(); self.wfile.write(b'{}')
    def log_message(self, *a): pass
mock = http.server.ThreadingHTTPServer(('127.0.0.1', 0), H); threading.Thread(target=mock.serve_forever, daemon=True).start(); MP = mock.server_port
prn = socket.socket(); prn.bind(('127.0.0.1', 0)); prn.listen(3); printed = []
def printer():
    while True:
        s, _ = prn.accept(); d = b''
        while x := s.recv(65536): d += x
        printed.append(d)
threading.Thread(target=printer, daemon=True).start()

# ---- the server ----
data = tempfile.mkdtemp(prefix='queue-'); env = dict(os.environ, WALLPRO_DATA=data, ConsolePath=os.path.join(ROOT, 'console'), WALLPRO_WA_URL=f'http://127.0.0.1:{MP}/wa'); srv = None
def start(pre=()):
    global srv
    srv = subprocess.Popen([*pre, 'dotnet', os.path.abspath(A.dll), '--Urls', B], env=env, cwd=os.path.dirname(os.path.abspath(A.dll)), stdout=open(data + '.log', 'a'), stderr=subprocess.STDOUT, start_new_session=True)
    for _ in range(80):
        try: urllib.request.urlopen(B + '/queue/', timeout=2); return
        except Exception: time.sleep(.5)
    sys.exit('the server did not start: ' + open(data + '.log').read()[-1500:])
def stop():
    os.killpg(srv.pid, signal.SIGTERM); srv.wait(20); time.sleep(1)
class Who:
    def __init__(s): s.o = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
    def __call__(s, m, p, b=None, h=None, raw=False):
        d = b if isinstance(b, bytes) else None if b is None else json.dumps(b).encode()
        try: x = s.o.open(urllib.request.Request(B + p, data=d, method=m, headers={'Content-Type': 'application/json', **(h or {})}), timeout=40); t = x.read(); c = x.status
        except urllib.error.HTTPError as e: t = e.read(); c = e.code
        if raw: return c, t
        try: return c, json.loads(t) if t else None
        except ValueError: return c, t.decode()
atexit.register(lambda: srv and srv.poll() is None and stop())
start(); ad = Who(); anon = Who()
s, _ = ad('POST', '/api/login', {'username': 'admin', 'password': 'admin'}); ok(s == 200, 'signed in')
s, x = anon('GET', '/api/queue'); ok(s == 401, 'the staff pages need a sign-in', s)
s, br = ad('POST', '/api/queue/branches', {'kind': 'hospital', 'name': 'Test clinic'}); ok(s == 200, 'added a branch', br)
q0 = ad('GET', '/api/queue')[1]; print('      ', json.dumps(q0)[:300]); BR = q0['branches'][0]; ID = BR['id']; CODE = BR['code']
def do(a, w=ad, **k): return w('POST', f'/api/queue/b/{ID}/do', {'a': a, **k})
def live(since=0): return ad('GET', f'/api/queue/b/{ID}/live?since={since}')[1]
def tk(no): return next(t for t in live()['tk'] if t['no'] == no)
s, x = do('hours', hours=[{'on': True, 'o': 0, 'c': 1440}] * 7); ok(s == 200, 'open all day for the test', x)

# ---- joining and the order ----
s, a1 = do('join', s=1, name='Anna'); ok(s == 200 and a1['no'] == 'D001', 'reception gives a ticket', a1)
P = f'/queue/api/p/{CODE}'; s, p = anon('GET', P); ok(s == 200 and p['open'] and any(v['waiting'] == 1 for v in p['svc']), 'the phone page shows services and how many wait', p)
s, a2 = anon('POST', P + '/join', {'s': 1, 'name': 'Bilal', 'phone': '+971 50 123 4567', 'lang': 'ar', 'cls': 'vip'}); ok(s == 200 and a2['no'] == 'D002' and a2['cls'] == 'std', 'a phone joins; it cannot make itself a VIP', a2)
s, x = anon('POST', P + '/join', {'s': 1, 'had': a2['tok']}); ok(x.get('no') == 'D002', 'pressing twice keeps one ticket', x)
s, a3 = do('join', s=1, name='Vera', cls='vip'); s, a4 = do('join', s=1, name='Ed', cls='urgent'); s, a5 = do('join', s=2, cls='senior'); s, a6 = do('join', s=0, jr=0, name='Jo')
s, x = do('open', c=2, on=True); ok(s == 200, 'opened a counter', x)
for i in (0, 3): do('open', c=i, on=True)
def parity(what):
    L = live(); js = r'''const fs=require('fs'),vm=require('vm');global.document={querySelector:()=>null};global.performance={now:()=>0};global.localStorage={getItem:()=>null};
const src=fs.readFileSync(process.argv[1]+'/i18n-queue.js','utf8')+fs.readFileSync(process.argv[1]+'/core.js','utf8');const d=JSON.parse(fs.readFileSync(0,'utf8'));
vm.runInThisContext(src+';merge(D0=>D0);'.replace('merge(D0=>D0);','')+`;function RUN(d){merge(d);return{o:S.cn.map((c,i)=>c.open?order(i).map(x=>x.no):null),e:live().map(x=>[x.no,eta(x),ahead(x)]),es:S.svc.map((s,i)=>etaS(i))}}`);console.log(JSON.stringify(RUN(d)))'''
    r = subprocess.run(['node', '-e', js, os.path.join(ROOT, 'console/queue')], input=json.dumps(L), capture_output=True, text=True)
    if r.returncode: ok(False, what, r.stderr); return
    J = json.loads(r.stdout); bad = []
    for no, e, ah in J['e']:
        t = anon('GET', '/queue/api/t/' + next(t['tok'] for t in L['tk'] if t['no'] == no))[1]
        if t['ahead'] != ah or (t.get('eta') is None) != (e is None) or (e is not None and abs(t.get('eta') - e) > .3): bad.append((no, e, ah, t.get('eta'), t['ahead']))
    for v in anon('GET', P)[1]['svc']:
        e = J['es'][v['i']]
        if (v.get('e') is None) != (e is None) or (e is not None and abs(v.get('e') - e) > .3): bad.append((v['i'], v.get('e'), e))
    ok(not bad, what, bad); return J['o']
o = parity('the pages and the server agree on order, wait and place'); ok(o[2][0] == 'D003' or o[2][0] == 'D004', 'urgent or VIP first', o)
exp = o[2][0]; ok(exp == 'D004', 'the urgent visitor is first', o[2])
s, x = do('next', c=2); ok(s == 200 and tk(exp)['st'] == 'called', 'the counter calls the one the page showed', x)
s, x = do('next', c=2); ok(s == 400, 'a second call before finishing is refused', x)
do('recall', c=2); ok(tk('D004')['rec'] == 1, 'called again'); do('start', c=2); ok(tk('D004')['st'] == 'serving', 'started')
s, x = do('transfer', c=2, s=3); t = tk('D004'); ok(t['st'] == 'wait' and t['s'] == 3 and len(t['hist']) == 1, 'sent on to X-ray with the same number', t)
s, x = do('next', c=2); ok(tk('D003')['st'] == 'called', 'then the VIP', (s, x)); do('noshow', c=2); ok(tk('D003')['st'] == 'noshow', 'did not come'); do('requeue', t=tk('D003')['id']); ok(tk('D003')['st'] == 'wait', 'came after all: back in the queue')
do('pick', c=2, t=a1['id']); do('hold', c=2); ok(tk('D001')['st'] == 'hold', 'on hold'); s, x = do('unhold', c=2, t=a1['id']); ok(tk('D001')['st'] in ('called', 'serving'), 'taken up again', tk('D001')); do('finish', c=2)
t = tk('D001'); ok(t['st'] == 'done', 'finished', t)
parity('they still agree after calls, a no-show and a transfer')
do('next', c=0); ok(tk('R001')['st'] == 'called', 'the journey starts at registration'); do('start', c=0); do('finish', c=0); t = tk('R001'); ok(t['st'] == 'wait' and t['s'] == 1 and t['step'] == 1, 'after registration it waits for the doctor by itself', t)
do('open', c=2, on=False)
s, x = do('next', c=2); ok(s == 400, 'a closed counter cannot call', x)
do('open', c=2, on=True); T2 = '/queue/api/t/' + a2['tok']
# the wait of a priority visitor may not push the longest waiting one back for ever
time.sleep(1.2)
for i in range(4): do('join', s=1, cls='vip')
seq = []
for i in range(5): do('next', c=2); c = next(t for t in live()['tk'] if t.get('c') == 2 and t['st'] == 'called'); seq.append(c['no']); do('start', c=2); do('finish', c=2)
ok('D002' in seq or 'R001' in seq, 'after three priority visitors the longest waiting one is called', seq)

# ---- the visitor's phone ----
s, z = anon('POST', P + '/join', {'s': 2, 'name': '=1+1', 'phone': '0501234567', 'lang': 'zh'}); Z = '/queue/api/t/' + z['tok']
s, x = anon('POST', Z + '/late', {}); ok(s == 200, 'needs more time', x)
for _ in range(9): s, x = anon('POST', Z + '/late', {})
ok(s == 400, 'but not without end', x)
anon('POST', Z + '/msg', {'x': 'I am outside'}); s, x = do('note', t=z['id'] if 'id' in z else tk(z['no'])['id'], msg='Come in'); v = anon('GET', Z)[1]; ok([m['x'] for m in v['msg'] if m.get('k') != 'join'] == ['I am outside', 'Come in'], 'messages both ways', v['msg'])
ok('phone' not in json.dumps(v).lower() and 'name' not in [k.lower() for k in v], 'the ticket page shows no name or number', v)
s, x = anon('POST', Z + '/rate', {'n': 5}); ok(s == 400, 'no rating before the visit is finished')
do('pick', c=3, t=tk(z['no'])['id']) if 2 in live()['cn'][3]['sk'] else (do('open', c=5, on=True), do('pick', c=5, t=tk(z['no'])['id'])); cc = tk(z['no'])['c']; v = anon('GET', Z)[1]; ok(v['st'] == 'called' and v['point'], 'the phone says where to go', v)
do('start', c=cc); do('finish', c=cc); s, x = anon('POST', Z + '/rate', {'n': 1, 'x': 'Slow'}); ok(s == 200 and tk(z['no'])['rate'] == 1, 'rated')
s, y = anon('POST', P + '/join', {'s': 2}); s, x = anon('POST', '/queue/api/t/' + y['tok'] + '/leave', {}); ok(tk(y['no'])['st'] == 'left', 'left the queue')
do('set', set={'lat': 25.2, 'lon': 55.27, 'radius': 500}); s, x = anon('POST', P + '/join', {'s': 2}); ok(s == 400 and 'location' in x['error'], 'geofence: asks for the place', x); s, x = anon('POST', P + '/join', {'s': 2, 'lat': 25.3, 'lon': 55.27}); ok(s == 400 and 'far' in x['error'], 'too far', x); s, x = anon('POST', P + '/join', {'s': 2, 'lat': 25.201, 'lon': 55.27}); ok(s == 200, 'near enough', x); do('set', set={'radius': 0})
do('svc', s=2, fields=[{'n': ['File number', 'رقم الملف', '档案号'], 'type': 'number', 'req': True}]); s, x = anon('POST', P + '/join', {'s': 2, 'form': {'0': ''}}); ok(s == 400 and 'File number' in x['error'], 'a needed answer is asked for', x); s, x = anon('POST', P + '/join', {'s': 2, 'form': {'0': '77'}}); ok(s == 200 and tk(x['no'])['form'] == {'File number': '77'}, 'and shown to staff', x); do('svc', s=2, fields=[])
s, x = anon('GET', '/queue/api/t/0000000000000000000000'); ok(s == 404, 'an unknown ticket is not found')

# ---- appointments ----
day = (datetime.date.fromisoformat(live()['day']) + datetime.timedelta(days=2)).isoformat(); s, sl = anon('GET', f'{P}/slots?s=1&day={day}'); ok(s == 200 and len(sl) > 10, 'free times', sl)
rs = []; th = [threading.Thread(target=lambda n=n: rs.append(anon('POST', P + '/book', {'s': 1, 'day': day, 't': sl[3], 'name': f'P{n}'})[0])) for n in range(6)]; [t.start() for t in th]; [t.join() for t in th]; cap = live()['cfg']['set']['slotCap']; ok(rs.count(200) == cap, f'six people press the same time at once: {cap} get(s) it', rs)
s, bk = anon('POST', P + '/book', {'s': 1, 'day': day, 't': sl[5], 'name': 'Nora', 'phone': '0509999999'}); s, x = anon('GET', '/queue/api/a/' + bk['tok']); ok(x['ap'] == bk['code'] and x['st'] == 'booked', 'booked', x)
s, x = anon('POST', f"/queue/api/a/{bk['tok']}/move", {'day': day, 't': sl[7]}); ok(s == 200 and anon('GET', '/queue/api/a/' + bk['tok'])[1]['t'] == sl[7] and sl[5] in anon('GET', f'{P}/slots?s=1&day={day}')[1], 'moved; the old time is free again', x)
s, x = anon('POST', f"/queue/api/a/{bk['tok']}/cancel", {}); ok(s == 200 and anon('GET', '/queue/api/a/' + bk['tok'])[1]['st'] == 'cancel', 'cancelled')
s, ics = anon('GET', f"/queue/ics/{live()['cfg']['ics']}.ics"); ok(s == 200 and 'P' in ics and 'Nora' not in ics and ics.count('BEGIN:VEVENT') == cap, 'the calendar address lists the bookings', ics[:200])
now = live()['now']; L = [t for t in anon('GET', f"{P}/slots?s=0&day={live()['day']}")[1]]
if L: s, bt = anon('POST', P + '/book', {'s': 0, 'day': live()['day'], 't': L[-1], 'name': 'Today'}); ok(s == 200, 'booked for today', bt)

# ---- devices ----
def pair(typ, **k):
    p = anon('POST', '/queue/pair', {})[1]; s, x = ad('POST', '/api/queue/devices', {'type': typ, 'branch': ID, 'code': p['code'], 'name': typ, **k}); ok(s == 200 and 'key' not in x, f'{typ} connected with its code', x); r = anon('GET', '/queue/pair/' + p['id'])[1]; return r['key'], x['device']['id']
s, x = ad('POST', '/api/queue/devices', {'type': 'tv', 'branch': ID, 'code': '000000'}); ok(s == 400, 'a wrong code is refused', x)
KK, kid = pair('kiosk', print='net', host='127.0.0.1', port=prn.getsockname()[1]); KT, tid = pair('tv'); KD, did = pair('display', counter=2)
def dev(k, m='GET', p='/queue/api/device', b=None): return anon(m, p, b, {'X-Queue-Key': k})
s, x = dev(KK); ok(s == 200 and len(x['svc']) == 5 and x.get('calls') is None, 'the kiosk gets the services', x)
s, x = dev(KK, 'POST', '/queue/api/kiosk/join', {'s': 4, 'cls': 'urgent'}); ok(s == 200 and x['cls'] == 'std', 'a kiosk ticket; nobody can press Urgent there', x)
if L: s, x = dev(KK, 'POST', '/queue/api/kiosk/checkin', {'code': bt['code']}); ok(s == 200 and x['no'].startswith('R'), 'checked in with the appointment code', x)
s, x = dev(KT, 'POST', '/queue/api/kiosk/join', {'s': 4}); ok(s == 401, 'a TV cannot give tickets', x)
bits = base64.b64encode(b'\xaa' * (72 * 300)).decode(); s, x = dev(KK, 'POST', '/queue/api/kiosk/print', {'w': 576, 'h': 300, 'bits': bits}); time.sleep(.4); ok(s == 200 and printed and printed[0].startswith(b'\x1b@') and printed[0].count(b'\xaa' * 72) >= 1 and printed[0].endswith(b'\x1dVB\x00'), 'printed on the network printer (ESC/POS) and cut', x)
s, x = dev(KT); ok('Bilal' not in json.dumps(x) and '4567' not in json.dumps(x), 'the TV gets no names or numbers of people')
r0 = dev(KT)[1]['rev']; tm = time.time(); threading.Timer(1, lambda: do('occ', n=1)).start(); x = dev(KT, p=f'/queue/api/device?since={r0}&wait=20')[1]; ok(x['rev'] > r0 and time.time() - tm < 4, 'the TV hears of a change at once', time.time() - tm)
s, x = ad('POST', '/api/queue/devices', {'type': 'keypad', 'branch': ID, 'counter': 2, 'name': 'Pad'}); HK = '/queue/hook/' + x['key']; do('join', s=1); s, x = anon('GET', HK + '?do=next'); ok(s == 200 and x.get('now'), 'a keypad calls the next visitor', x); s, x = anon('GET', HK + '?do=finish'); ok(s == 200, 'and finishes', x); s, x = anon('GET', HK + '?do=in&n=3'); ok(x['inside'] == 4, 'a door sensor counts people', x); ok(anon('GET', '/queue/hook/wrong')[0] == 404, 'a wrong keypad address does nothing')
ad('DELETE', f'/api/queue/devices/{did}'); ok(dev(KD)[0] == 401, 'a removed screen is cut off')

# ---- messages ----
def wait(f, n=60):
    for _ in range(n):
        if f(): return True
        time.sleep(.1)
    return False
s, x = ad('PUT', '/api/queue/send', {'smsOn': True, 'smsUrl': f'http://127.0.0.1:{MP}/sms', 'smsMethod': 'POST', 'smsType': 'json', 'smsBody': '{"to":"{to}","text":"{text}"}', 'smsHeaders': 'X-Key: topsecret', 'waOn': True, 'waPhone': '111', 'waToken': 'TOK', 'waSecret': 'appsecret'}); ok(s == 200, 'SMS and WhatsApp set up', x)
sd = ad('GET', '/api/queue/send'); ok('topsecret' not in json.dumps(sd) and 'appsecret' not in json.dumps(sd), 'the keys never come back to the browser')
s, x = anon('POST', P + '/join', {'s': 1, 'phone': '+971501112233', 'lang': 'ar'}); ok(wait(lambda: got['sms']) and got['sms'][0][2]['to'] == '+971501112233' and x['no'] in got['sms'][0][2]['text'] and got['sms'][0][1].get('X-Key') == 'topsecret', 'an SMS in the visitor\'s language when joining', got['sms'])
do('open', c=2, on=True); do('pick', c=2, t=tk(x['no'])['id']); ok(wait(lambda: any('يرجى التوجه' in m[2]['text'] for m in got['sms'])), 'and when called', got['sms']); do('finish', c=2)
def wa(text, mid, sig=True, frm='971505550000'):
    b = json.dumps({'entry': [{'changes': [{'value': {'contacts': [{'profile': {'name': 'Wafa'}}], 'messages': [{'from': frm, 'id': mid, 'text': {'body': text}}]}}]}]}).encode(); n = len(got['wa']); h = {'X-Hub-Signature-256': 'sha256=' + hmac.new(b'appsecret' if sig else b'x', b, hashlib.sha256).hexdigest()}
    s, _ = anon('POST', '/queue/whatsapp', b, h); return s, (got['wa'][-1][2]['text']['body'] if len(got['wa']) > n else None)
s, x = wa('hi', 'm0', False); ok(s == 403 and x is None, 'a WhatsApp message with a wrong signature is refused', s)
s, x = wa('hello', 'm1'); ok(x and '1. Registration' in x, 'WhatsApp: hello gives the list', (s, x, got['wa'][-2:], ad('GET', '/api/queue/send')[1]['recent'][:3])); s, x = wa('أحتاج تحليل دم', 'm2'); ok(x and 'L0' in x, 'WhatsApp: "I need a blood test" in Arabic joins the laboratory', x); s, y = wa('أحتاج تحليل دم', 'm2'); ok(y is None, 'the same message sent twice by Meta counts once', y); s, x = wa('status', 'm3'); ok(x and 'ahead' in x, 'WhatsApp: status', x); s, x = wa('leave', 'm4'); ok(x == 'You left the queue.', 'WhatsApp: leave', x)
ok(anon('GET', f"/queue/whatsapp?hub.verify_token={sd[1]['waVerify']}&hub.challenge=55", raw=True)[1] == b'55' and anon('GET', '/queue/whatsapp?hub.verify_token=no&hub.challenge=55')[0] == 403, 'Meta\'s check of the address')
# 27 Dec 2026: plain SMS in (the SMS company posts incoming messages to /queue/sms/<secret>); answers go back by SMS.
si = ad('GET', '/api/queue/send')[1].get('smsIn') or ''
def smsin(text, frm='971507770000', form=False, key=None):
    n = len(got['sms']); k = si if key is None else key
    if form: c, _ = anon('POST', f'/queue/sms/{k}', f'From=%2B{frm}&Body={urllib.parse.quote(text)}'.encode(), {'Content-Type': 'application/x-www-form-urlencoded'})
    else: c, _ = anon('POST', f'/queue/sms/{k}', {'from': frm, 'text': text})
    return c, (got['sms'][-1][2] if wait(lambda: len(got['sms']) > n, 40) else None)
ok(len(si) >= 16 and 'topsecret' not in si, 'incoming SMS: the address has its own secret', si)
c, x = smsin('hello', key='wrong-key-0000000000'); ok(c == 404 and x is None, 'incoming SMS with a wrong address is refused', c)
c, x = smsin('hello'); ok(c == 200 and x and x['to'] == '+971507770000' and '1. Registration' in x['text'], 'incoming SMS: hello gives the list by SMS', (c, x))
n0 = len(got['sms']); c, x = smsin('1', form=True); ok(wait(lambda: any('R0' in m[2]['text'] for m in got['sms'][n0:]), 40), 'incoming SMS (form, as Twilio sends): 1 joins the queue (Registration)', got['sms'][n0:])
smst = [t for t in live()['tk'] if t.get('ch') == 'sms' or t.get('phone') == '+971507770000']
ok(smst and not smst[-1].get('wa'), 'the SMS ticket is not a WhatsApp chat (updates do not go by the WhatsApp chat)', smst[-1:] )
c, x = smsin('leave'); ok(x and x['to'] == '+971507770000', 'incoming SMS: leave answers by SMS', x)
ad('PUT', '/api/queue/send', {'smsOn': False, 'waOn': False})
ok(smsin('hello')[0] == 404, 'incoming SMS is off when SMS is off')

# ---- roles ----
s, vb = ad('POST', '/api/queue/branches', {'kind': 'bank', 'name': 'Second'}); ID2 = ad('GET', '/api/queue')[1]['branches'][1]['id']
us = {}
for r in ('Operator', 'Editor'):
    s, x = ad('POST', '/api/users', {'name': r, 'username': r.lower(), 'password': 'Passw0rd!x', 'role': r}); w = Who(); s2, _ = w('POST', '/api/login', {'username': r.lower(), 'password': 'Passw0rd!x'}); ok(s == 200 and s2 == 200, f'{r} made and signed in', (x, s2)); us[r] = w
uid = {u['name']: u['id'] for u in ad('GET', '/api/queue/send')[1]['users']}
ok(do('join', us['Operator'], s=1)[0] == 200, 'an Operator serves'); ok(do('set', us['Operator'], set={'cap': 5})[0] == 403, 'but does not change the setup'); ok(do('set', us['Editor'], set={'cap': 90})[0] == 200, 'an Editor does'); ok(us['Editor']('POST', '/api/queue/branches', {'kind': 'bank'})[0] == 403, 'only an Administrator adds branches'); ok(us['Editor']('GET', '/api/queue/send')[0] == 403, 'and sees the message settings')
do('open', us['Operator'], c=3, on=True, me=True); s, x = do('next', c=3); ok(s == 400 and 'working at this counter' in x['error'], 'two people cannot work one counter by accident', x); s, x = do('next', c=3, take=True); ok(s == 200 or 'waiting' in str(x), 'taking over is possible', x)
ad('PUT', '/api/queue/send', {'staff': {uid['Operator']: [ID2]}}); ok(do('join', us['Operator'], s=1)[0] == 403 and [b['id'] for b in us['Operator']('GET', '/api/queue')[1]['branches']] == [ID2], 'staff see only their own branch')

# ---- reports, privacy, day change ----
s, r = ad('GET', f'/api/queue/b/{ID}/report'); ok(s == 200, 'report', r); s, c = ad('GET', f'/api/queue/b/{ID}/report.csv', raw=True); c = c.decode('utf-8-sig'); ok(s == 200 and "=1+1" not in [f.strip('"') for l in c.splitlines() for f in l.split(',')], 'a name that looks like a formula is made harmless in the CSV', c[:300])
print('       report:', json.dumps(r)[:260])
n0 = len(live()['tk']); stop(); start(); ad('POST', '/api/login', {'username': 'admin', 'password': 'admin'}); ok(len(live()['tk']) == n0, 'after a restart every ticket is still there', (n0, len(live()['tk'])))
now = datetime.datetime.now(datetime.timezone.utc); d0 = live()['day']; do('set', set={'keepDays': 1}); m = now.hour * 60 + now.minute; do('offset', n=1445 - m if m >= 605 else -(m + 5))
ch = wait(lambda: live()['day'] != d0, 900)
if True:
    v = live(); ok(ch and v['tk'] == [] and all(not c['open'] for c in v['cn']) and len(v['days']) == 1, 'a new day starts at midnight: empty queue, closed counters, yesterday kept as numbers', (v['day'], len(v['tk'])))
    s, a = do('join', s=1); ok(a['no'] == 'D001', 'numbers start again', a)
    s, r = ad('GET', f"/api/queue/b/{ID}/report?from={d0}&to={d0}"); ok(s == 200 and r['all'] > 10, 'yesterday\'s report', r)
ok(ad('DELETE', f'/api/queue/b/{ID2}')[0] == 200 and ad('GET', f'/api/queue/b/{ID2}/live')[0] == 404, 'a branch is deleted')

# ---- every page, three languages, computer and phone ----
if not A.no_browser:
    from playwright.sync_api import sync_playwright
    s, dm = ad('POST', '/api/queue/branches', {'kind': 'hospital', 'demo': True}); dem = [b for b in ad('GET', '/api/queue')[1]['branches'] if b['demo']][0]
    def key(typ, **k): return ad('POST', '/api/queue/devices', {'type': typ, 'branch': dem['id'], 'link': True, 'name': typ, **k})[1]['key']
    keys = {'kiosk': key('kiosk', print='none')}
    for l in ('en', 'ar', 'zh'):
        for y in ('board', 'rooms', 'big'): keys[f'tv {y} {l}'] = key('tv', lay=y, lang=l, voice=False)
        keys[f'display {l}'] = key('display', counter=1, lang=l)
    V = ['counter', 'reception', 'appointments', 'overview', 'rules', 'journeys', 'planner', 'reports', 'branches', 'screens', 'messages', 'setup']; SH = A.shots; SH and os.makedirs(SH, exist_ok=True)
    CHK = "()=>({w:Math.max(document.documentElement.scrollWidth-innerWidth,...[...document.querySelectorAll('#top')].map(e=>e.scrollWidth-e.clientWidth)),m:typeof missT==='undefined'?[]:[...missT],cut:[...document.querySelectorAll('button,.b,h1,h2,h3,label,th')].filter(e=>e.offsetParent&&e.scrollWidth>e.clientWidth+2&&getComputedStyle(e).overflow==='hidden').map(e=>e.textContent.slice(0,40)).slice(0,5)})"
    with sync_playwright() as pw:
        br = pw.chromium.launch(args=['--no-sandbox', '--force-prefers-reduced-motion'], **({'executable_path': A.exe} if A.exe else {}))
        def page(w, h, err, ctx=None, **k):
            c = ctx or br.new_context(viewport={'width': w, 'height': h}, **k); g = c.new_page(); g.on('pageerror', lambda e: err.append(str(e)[:300])); g.on('console', lambda m: m.type == 'error' and 'Failed to load' not in m.text and err.append(m.text[:300])); return g
        def see(g, what, err, wait=250):
            g.wait_for_timeout(wait); r = g.evaluate(CHK); ok(not err and r['w'] <= 0 and not r['m'] and not r['cut'], what, {'errors': err[:3], **r}); err.clear(); g.evaluate("()=>typeof missT!=='undefined'&&missT.clear()")
            if SH: g.screenshot(path=os.path.join(SH, what.replace(' ', '-').replace('/', '-') + '.png'))
        for w, h, n in ((1366, 820, 'computer'), (390, 844, 'phone')):
            err = []; g = page(w, h, err); g.goto(B + '/queue/'); g.wait_for_timeout(600); ok('ign in' in g.inner_text('body'), f'{n}: asks to sign in first', g.inner_text('body')[:200]); g.context.request.post(B + '/api/login', data={'username': 'admin', 'password': 'admin'}); err.clear()
            for l in ('en', 'ar', 'zh'):
                g.evaluate(f"localStorage.setItem('qp.lang','{l}')"); g.goto(f"{B}/queue/?b={dem['id']}#counter"); g.wait_for_timeout(900)
                g.evaluate(f"()=>{{const s=document.querySelector('#branch');if(s&&s.value!=='{dem['id']}'){{s.value='{dem['id']}';s.dispatchEvent(new Event('change',{{bubbles:true}}))}}const k=document.querySelector('#lang');if(k&&k.value!=='{l}'){{k.value='{l}';k.dispatchEvent(new Event('change',{{bubbles:true}}))}}}}"); g.wait_for_timeout(700)
                for v in V: g.evaluate(f"location.hash='{v}'"); see(g, f'{n} {l} {v}', err)
        for l in ('en', 'ar', 'zh'):
            err = []; g = page(390, 844, err); g.goto(B + '/queue/guide.html'); g.select_option('#l', l); see(g, f'guide {l}', err); g.context.close()
        err = []
        for k, v in keys.items():
            if k == 'kiosk': continue
            typ = k.split()[0]
            for w, h, n in ((1920, 1080, 'wide'), (1080, 1920, 'tall')): g = page(w, h, err); g.goto(f'{B}/queue/{typ}?k={v}'); see(g, f'{k} {n}', err, 1300); g.context.close()
        for w, h, n in ((1080, 1920, 'tall'), (1280, 800, 'wide')):
            for l in ('en', 'ar', 'zh'):
                g = page(w, h, err); g.goto(f"{B}/queue/kiosk?k={keys['kiosk']}"); g.wait_for_selector('.kio'); g.click(f'[data-a="lang:{l}"]'); see(g, f'kiosk {l} {n} start', err); g.click('[data-a=find]'); see(g, f'kiosk {l} {n} words', err); g.click('[data-a=home]'); g.click('[data-a=ap]'); see(g, f'kiosk {l} {n} appointment', err); g.click('[data-a=home]'); g.click('[data-a="svc:1"]'); see(g, f'kiosk {l} {n} details', err); g.click('[data-a=print]'); g.wait_for_selector('.done'); see(g, f'kiosk {l} {n} ticket', err); g.click('[data-a=big]'); g.click('[data-a=hc]'); g.click('[data-a=home]'); see(g, f'kiosk {l} {n} large high contrast', err); g.context.close()
        for l in ('en', 'ar', 'zh'):
            g = page(375, 740, err, is_mobile=True, has_touch=True); g.goto(f"{B}/q/{dem['code']}"); g.wait_for_selector('#lang'); g.select_option('#lang', l); see(g, f'visitor {l} start', err); g.click('[data-a="svc:1"]'); see(g, f'visitor {l} join', err); g.fill('#nm', 'Sam'); g.click('button.g'); g.wait_for_url('**/q/t/**'); g.wait_for_selector('.hero .n'); see(g, f'visitor {l} ticket', err, 600); no = g.inner_text('.hero .n')
            g.click('[data-a=leave]'); g.click('[data-a=leave]'); g.wait_for_timeout(700); see(g, f'visitor {l} left', err)
            g.goto(f"{B}/q/{dem['code']}"); g.wait_for_selector('[data-a=book]'); g.click('[data-a=book]'); g.wait_for_selector('.sl button'); g.click('.sl button >> nth=-1'); g.fill('#nm', 'Sam'); see(g, f'visitor {l} booking', err); g.click('button.g'); g.wait_for_url('**/q/a/**'); g.wait_for_selector('[data-a=mv]'); see(g, f'visitor {l} appointment', err); g.click('[data-a=mv]'); g.wait_for_selector('.sl button'); g.click('.sl button >> nth=0'); g.click('[data-a=move]'); g.wait_for_timeout(600); see(g, f'visitor {l} moved', err); g.click('[data-a=acancel]'); g.click('[data-a=acancel]'); g.wait_for_timeout(700); see(g, f'visitor {l} cancelled', err); g.context.close()
        # a call at the counter appears on the TV, the display and the visitor's phone
        g = page(1366, 820, err); g.context.request.post(B + '/api/login', data={'username': 'admin', 'password': 'admin'}); g.goto(f'{B}/#queue'); g.wait_for_timeout(2500); fr = [f for f in g.frames if '/queue/' in f.url]; ok(bool(fr) and 'embed=1' in fr[0].url, 'Queue Pro opens inside the console', [f.url for f in g.frames])
        if SH: g.screenshot(path=os.path.join(SH, 'console.png'))
        br.close()

# ---- the licence has ended ----
if shutil.which('faketime'):
    stop(); start(('faketime', '-f', '+45d')); ad('POST', '/api/login', {'username': 'admin', 'password': 'admin'}); s, x = do('join', s=1); ok(s >= 400 and 'licence' in x['error'], 'without a licence no tickets are given', (s, x)); s, x = anon('GET', P); ok(s == 200 and not x['open'], 'the phone page says closed', x); s, x = dev(KT); ok(s == 200 and x.get('mark'), 'the TV shows Unlicensed', x); s, x = do('alert', text='#0'); ok(s == 200, 'but a safety message always works', x)
stop(); shutil.rmtree(data, ignore_errors=True); print(f'\n{count - fails}/{count} passed'); sys.exit(1 if fails else 0)
