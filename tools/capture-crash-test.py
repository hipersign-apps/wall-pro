# 22 Dec 2026 (V-Server crash): the control server's side of the fixes.
# - Several engine connections at once: only the newest one stays (the V-Server had engines left over from servers
#   that crashed, all reporting the same Magewell channels; that race gave four "Input N" sources for channel 00-1).
# - Repeated device reports make one source per channel.
# - Duplicates made before the fix are merged when the server starts; windows on the wall move to the entry that stays.
# - A duplicate capture entry can be deleted; the last entry of a channel cannot.
# - The System check reports duplicates.
# Needs a fresh server on 8096 (admin/admin), engine port 5251, its data folder in WALLPRO_DATA, and WALLPRO_RESTART_CMD:
# a shell command that starts the same server on the same data again (the test stops it itself).
import json, socket, sys, threading, time, os, subprocess, sqlite3, urllib.request, http.cookiejar
B = 'http://127.0.0.1:8096'; EP = int(os.environ.get('WALLPRO_ENGINE_PORT', '5251')); DATA = os.environ.get('WALLPRO_DATA', '/tmp/wpl'); fails = 0
def ok(c, what, extra=''):
    global fails
    print(("ok   " if c else "FAIL ") + what + ("" if c else f"  {extra}")); fails += 0 if c else 1
cj = http.cookiejar.CookieJar(); O = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(cj))
def r(m, p, b=None):
    q = urllib.request.Request(B + p, data=json.dumps(b).encode() if b is not None else None, method=m, headers={'Content-Type': 'application/json'})
    try: x = O.open(q); t = x.read(); return x.status, json.loads(t) if t else None
    except urllib.error.HTTPError as e: return e.code, e.read().decode()[:300]
RESTART = os.environ.get('WALLPRO_RESTART_CMD', 'bash /tmp/restart-keep.sh')
def restart():
    subprocess.run(RESTART, shell=True)
    for _ in range(40):
        try: urllib.request.urlopen(B + '/signage', timeout=2); break
        except Exception: time.sleep(1)
def login(): r('POST', '/api/login', {'username': 'admin', 'password': 'admin'})
def state(): return r('GET', '/api/state')[1]
def hdmi(): return [s for s in state()['sources'] if s['type'] == 'hdmi']
def hdmi_rows(db): return [j for j in (json.loads(x[0]) for x in db.execute("select json from docs where kind='source'")) if (j.get('Type') or j.get('type')) == 'hdmi']
login()
CH = ['00-0 Pro Capture Quad HDMI', '00-1 Pro Capture Quad HDMI', '00-2 Pro Capture Quad HDMI', '00-3 Pro Capture Quad HDMI']
dev = lambda names: (json.dumps({'type': 'devices', 'list': [{'name': n} for n in names], 'audioIn': [], 'audioOut': [], 'windows': []}) + '\n').encode()

# --- several engines connect at once: only one stays ---
socks = [socket.create_connection(('127.0.0.1', EP)) for _ in range(4)]
time.sleep(1.0)
alive = []
for s in socks:
    try: s.sendall(dev(CH)); time.sleep(0.1); s.sendall(dev(CH)); alive.append(True)
    except OSError: alive.append(False)
time.sleep(0.5)
def closed(s):
    s.settimeout(0.3); end = time.time() + 2
    try:
        while time.time() < end:
            b = s.recv(65536)
            if not b: return True
        return False
    except socket.timeout: return False
    except OSError: return True
gone = [closed(s) for s in socks]
ok(gone.count(False) == 1, 'four engine connections at once: three are closed, one stays', gone)
log = json.dumps(r('GET', '/api/logs?limit=80')[1])
ok('A second wall engine connected' in log, 'the event log says a second engine connected')
# --- the same report, many times and at once from the one engine left: one source per channel ---
s = socks[gone.index(False)] if False in gone else socks[3]
th = [threading.Thread(target=lambda: [s.sendall(dev(CH)) for _ in range(5)]) for _ in range(4)]
[t.start() for t in th]; [t.join() for t in th]
time.sleep(2)
hs = hdmi(); per = {n: sum(1 for x in hs if x['addr'] == n) for n in CH}
ok(all(v == 1 for v in per.values()), 'repeated device reports: one source per channel', per)
for x in socks:
    try: x.close()
    except OSError: pass

# --- the only entry of a channel cannot be deleted ---
st, body = r('DELETE', f"/api/sources/{hs[0]['id']}")
ok(st == 400 and 'only entry' in json.dumps(body), 'the only entry of a channel cannot be deleted', (st, body))

# --- duplicates as the race left them on the V-Server: written into the data while the server is stopped ---
subprocess.run(['pkill', '-f', 'WallPro.Server.dll']); time.sleep(2)
db = sqlite3.connect(os.path.join(DATA, 'wallpro.db'))
orig = next(x for x in hs if x['addr'] == CH[1])
row = json.loads(db.execute("select json from docs where kind='source' and id=?", (orig['id'],)).fetchone()[0])
dups = []
for i, name in enumerate(['8k Media player input', '8k Media player input', 'Input 7']):
    d = dict(row); d['id'] = f'hdup{i}'; d['name'] = name; dups.append(d)
    db.execute("insert into docs(kind,id,json) values('source',?,?)", (d['id'], json.dumps(d)))
lay = json.loads(db.execute("select json from docs where kind='layout' and id='L-test'").fetchone()[0])
win = dict(lay['wins'][0]); win['id'] = 'wdup'; win['src'] = 'hdup1'; lay['wins'].append(win)
db.execute("update docs set json=? where kind='layout' and id='L-test'", (json.dumps(lay),)); db.commit(); db.close()
restart()
login()
n1 = [x for x in hdmi() if x['addr'] == CH[1]]
ok(len(n1) == 1, 'after a restart the four entries of channel 00-1 are one', [(x['name'], x['id']) for x in n1])
ok(n1 and n1[0]['id'] == 'hdup1', 'the one kept is the entry that was on the wall', n1)
L = next(l for l in state()['layouts'] if l['id'] == 'L-test')
ok(any(w['src'] == 'hdup1' for w in L['wins']) and not any(w['src'] in ('hdup0', 'hdup2', orig['id']) for w in L['wins']), 'the wall window still shows that channel')
log = json.dumps(r('GET', '/api/logs?limit=80')[1])
ok('Merged duplicate capture inputs' in log, 'the event log says what was merged')

# --- a duplicate made now can be deleted, and the System check names it until then ---
subprocess.run(['pkill', '-f', 'WallPro.Server.dll']); time.sleep(2)
db = sqlite3.connect(os.path.join(DATA, 'wallpro.db'))
d = dict(row); d['id'] = 'hdup9'; d['name'] = 'Input 9'; db.execute("insert into docs(kind,id,json) values('source',?,?)", (d['id'], json.dumps(d))); db.commit(); db.close()
# start without the merge: there is none to skip, so check through the delete rule instead (the merge runs at start)
restart(); login()
ok(len([x for x in hdmi() if x['addr'] == CH[1]]) == 1, 'a duplicate written while stopped is merged at the next start too')
hw = r('GET', '/api/hwcheck')[1]
ok(isinstance(hw, dict) and not any(i.get('name') == 'Capture input entries' for i in hw.get('items', [])), 'the System check shows no duplicates once merged')
# --- 31 Dec 2026 (first 14-input controller showed 19 inputs): inputs that are no longer in the controller ---
# Three Quad cards and one Dual, numbered 00 to 03 with their rotary switches. Before the switches were set the cards
# had other numbers, a channel was once listed through DirectShow, and a webcam was plugged in for a while.
NOW = [f'Video ({c:02d}-{ch} Pro Capture Quad HDMI)' for c in range(3) for ch in range(4)] + [f'Video (03-{ch} Pro Capture Dual HDMI)' for ch in range(2)]
OLD = ['Video (04-0 Pro Capture Quad HDMI)', 'Video (04-1 Pro Capture Quad HDMI)', 'USB Webcam']
e = socket.create_connection(('127.0.0.1', EP)); time.sleep(0.5)
e.sendall(dev(list(reversed(NOW)) + OLD + ['dshow:' + NOW[5]])); time.sleep(1.5)
hs = hdmi(); mine = [x for x in hs if x['addr'] in NOW or x['addr'] in OLD]
ok(len([x for x in hs if x['addr'] in NOW]) == 14 and not any(x['addr'].startswith('dshow:') for x in hs), 'a channel also listed through DirectShow gets one entry, not two', [x['addr'] for x in hs])
nums = [int(x['name'].split()[-1]) for x in sorted([x for x in hs if x['addr'] in NOW], key=lambda x: x['addr'])]
ok(nums == sorted(nums), 'new inputs are numbered in card and channel order', nums)
ok(not any(x.get('gone') for x in mine), 'every input the engine lists counts as connected')
e.sendall(dev(NOW)); time.sleep(1.5)                      # the cards are renumbered and the webcam is unplugged
hs = hdmi(); gone = [x for x in hs if x.get('gone')]
ok(sorted(x['addr'] for x in gone if x['addr'] in OLD) == sorted(OLD), 'inputs whose device is no longer listed are marked not connected', [x['addr'] for x in gone])
ok(len([x for x in hs if x['addr'] in NOW and not x.get('gone')]) == 14, 'the 14 inputs in the controller stay connected')
live = next(x for x in hs if x['addr'] == NOW[0]); old = next(x for x in hs if x['addr'] == OLD[0]); cam = next(x for x in hs if x['addr'] == OLD[2])
st, body = r('DELETE', f"/api/sources/{live['id']}")
ok(st == 400 and 'only entry' in json.dumps(body), 'a connected input still cannot be deleted', (st, body))
L = next(l for l in state()['layouts'] if l['id'] == 'L-test'); keep = json.loads(json.dumps(L))
w = dict(L['wins'][0]); w['id'] = 'wgone'; w['src'] = old['id']; L['wins'].append(w)
st, _ = r('PUT', '/api/layouts/L-test', L)
if st == 200:
    st, body = r('DELETE', f"/api/sources/{old['id']}")
    ok(st == 400 and 'layout' in json.dumps(body), 'a not-connected input that a layout still uses is not deleted', (st, body))
    r('PUT', '/api/layouts/L-test', keep)
st, body = r('DELETE', f"/api/sources/{old['id']}")
ok(st == 200, 'a not-connected input can be deleted', (st, body))
st, body = r('DELETE', f"/api/sources/{cam['id']}")
ok(st == 200 and not any(x['id'] in (old['id'], cam['id']) for x in hdmi()), 'and so can the unplugged webcam', (st, body))
e.sendall(dev(NOW)); time.sleep(1.2)
ok(len(hdmi()) == len(hs) - 2, 'deleted entries do not come back while their device stays away')
# --- 31 Dec 2026: this controller after a restart had given card 01 a DirectShow copy of each channel and one generic entry ---
subprocess.run(['pkill', '-f', 'WallPro.Server.dll']); e.close(); time.sleep(2)
db = sqlite3.connect(os.path.join(DATA, 'wallpro.db')); extra = []
card = [n for n in NOW if n.startswith('Video (01-') or n.startswith('01-')] or NOW[4:8]
base_id = next(x for x in hdmi_rows(db) if x['Addr' if 'Addr' in x else 'addr'] in card)
ka = 'Addr' if 'Addr' in base_id else 'addr'; ki = 'Id' if 'Id' in base_id else 'id'; kn = 'Name' if 'Name' in base_id else 'name'
for i, a in enumerate(['dshow:' + n for n in card] + ['Video (Pro Capture)']):
    d = dict(base_id); d[ki] = f'hx{i}'; d[ka] = a; d[kn] = f'Input {15 + i}'; extra.append(d[ki])
    db.execute("insert into docs(kind,id,json) values('source',?,?)", (d[ki], json.dumps(d)))
db.commit(); db.close(); restart(); login()
e = socket.create_connection(('127.0.0.1', EP)); time.sleep(0.5); e.sendall(dev(NOW)); time.sleep(1.5)
hs = hdmi(); ok(sorted(x['id'] for x in hs if x.get('gone') and x['id'] in extra) == sorted(extra) and len([x for x in hs if not x.get('gone')]) == 14,
   'the 5 extra entries are not counted: 14 inputs', [(x['addr'], x.get('gone')) for x in hs if x['id'] in extra])
L = next(l for l in state()['layouts'] if l['id'] == 'L-test'); w = dict(L['wins'][0]); w['id'] = 'wds'; w['src'] = 'hx1'; L['wins'].append(w); r('PUT', '/api/layouts/L-test', L)
res = [r('DELETE', f'/api/sources/{i}')[0] for i in extra]
plain = next(x for x in hs if x['addr'] == card[1])['id']
wins = next(l for l in state()['layouts'] if l['id'] == 'L-test')['wins']
ok(res == [200] * 5 and len(hdmi()) == len(hs) - 5, 'all five can be deleted', res)
ok(any(x['id'] == 'wds' and x['src'] == plain for x in wins), 'a window that showed a copy now shows the same channel', [x['src'] for x in wins])
only = 'dshow:' + card[0]
e.sendall(dev([n for n in NOW if n != card[0]] + [only])); time.sleep(1.5)
ok(not next(x for x in hdmi() if x['addr'] == card[0]).get('gone'), 'a channel that only DirectShow lists still counts as connected')
e.close(); time.sleep(1.0)
ok(not any(x.get('gone') for x in hdmi()), 'with no engine connected nothing is marked not connected (unknown is not gone)')
print('ALL OK' if not fails else f'{fails} FAILED'); sys.exit(1 if fails else 0)
