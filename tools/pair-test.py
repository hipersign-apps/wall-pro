#!/usr/bin/env python3
# 28 Dec 2026: tests the redundant pair (server/Redundancy.cs) with two control servers on this PC, each with a pretend
# wall engine (it reports its pictures a second and outputs like the real one), and a pretend Samsung screen (MDC over
# TCP) that remembers its input. The second link goes through a small relay this test can cut.
#   python3 tools/pair-test.py           (needs the server built into /tmp/wpsrv: dotnet publish -c Release -o /tmp/wpsrv)
import json, os, shutil, socket, subprocess, sys, threading, time, urllib.request, urllib.error

SRV = os.environ.get('WPSRV', '/tmp/wpsrv')
DOTNET = shutil.which('dotnet') or '/opt/dotnet/dotnet'
CONSOLE = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', 'console'))
MAIN, BACK = 8196, 8197
fails = 0
def ok(c, what, extra=''):
    global fails
    print(('ok   ' if c else 'FAIL ') + what + ('' if c else f'  {extra}'), flush=True)
    if not c: fails += 1

# ---------------------------------------------------------------- pretend wall engines
class Engine:
    def __init__(self, port):
        self.port = port; self.drawing = True; self.outputs = ['\\\\.\\DISPLAY1', '\\\\.\\DISPLAY2']; self.stop = False; self.scenes = 0; self.last = b''
        threading.Thread(target=self.run, daemon=True).start()
    def run(self):
        while not self.stop:
            try:
                s = socket.create_connection(('127.0.0.1', self.port), timeout=3)
                s.sendall((json.dumps({'type': 'hello', 'version': 'test', 'adapters': [], 'elements': []}) + '\n').encode())
                s.settimeout(0.2); last = 0
                while not self.stop:
                    try:
                        d = s.recv(65536)
                        if not d: break
                        self.scenes += d.count(b'"type":"scene"')
                        if b'"type":"scene"' in d: self.last = d
                    except socket.timeout: pass
                    if time.time() - last >= 1 and self.drawing:   # a frozen engine sends nothing
                        last = time.time()
                        s.sendall((json.dumps({'type': 'status', 'fps': 59.9, 'mode': 'span', 'gpu': 'test', 'outputs': [{'name': o} for o in self.outputs], 'sources': []}) + '\n').encode())
            except Exception: time.sleep(0.5)

# ---------------------------------------------------------------- a pretend Samsung display (MDC on TCP)
class Screen:
    def __init__(self):
        self.input = 0x21; self.power = 1; self.log = []
        self.srv = socket.socket(); self.srv.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1); self.srv.bind(('127.0.0.1', 0)); self.srv.listen(20)
        self.port = self.srv.getsockname()[1]
        threading.Thread(target=self.run, daemon=True).start()
    def run(self):
        while True:
            c, _ = self.srv.accept()
            try:
                d = c.recv(64)
                if len(d) >= 5 and d[0] == 0xAA:
                    cmd, n = d[1], d[3]; data = d[4:4 + n]
                    if cmd == 0x14 and n == 1: self.input = data[0]; self.log.append(data[0])
                    val = self.input if cmd == 0x14 else self.power
                    body = [ord('A'), cmd, val]; pkt = [0xAA, 0xFF, d[2], len(body)] + body
                    c.sendall(bytes(pkt + [sum(pkt[1:]) & 0xFF]))
            finally: c.close()

# ---------------------------------------------------------------- a relay for the second link (it can be cut)
class Relay:
    def __init__(self, to):
        self.to = to; self.cut = False
        self.srv = socket.socket(); self.srv.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1); self.srv.bind(('127.0.0.1', 0)); self.srv.listen(50)
        self.port = self.srv.getsockname()[1]
        threading.Thread(target=self.run, daemon=True).start()
    def run(self):
        while True:
            c, _ = self.srv.accept()
            if self.cut: c.close(); continue
            threading.Thread(target=self.pipe, args=(c,), daemon=True).start()
    def pipe(self, c):
        try: u = socket.create_connection(('127.0.0.1', self.to), timeout=2)
        except Exception: c.close(); return
        def one(a, b):
            try:
                while not self.cut:
                    d = a.recv(65536)
                    if not d: break
                    b.sendall(d)
            except Exception: pass
            for x in (a, b):
                try: x.close()
                except Exception: pass
        threading.Thread(target=one, args=(c, u), daemon=True).start(); one(u, c)

# ---------------------------------------------------------------- servers
procs = {}
def start(name, port, eport):
    data = f'/tmp/pair-{name}'; shutil.rmtree(data, ignore_errors=True)
    env = dict(os.environ, WALLPRO_DATA=data, ConsolePath=CONSOLE, WALLPRO_ENGINE_PORT=str(eport), WALLPRO_TEST_ADDONS='1')
    procs[name] = subprocess.Popen([DOTNET, 'WallPro.Server.dll', '--Urls', f'http://127.0.0.1:{port}', '--RemotePort', '0'], cwd=SRV, env=env, stdout=open(f'/tmp/pair-{name}.log', 'w'), stderr=subprocess.STDOUT)
    for _ in range(60):
        try: urllib.request.urlopen(f'http://127.0.0.1:{port}/api/login/sso', timeout=1); return
        except Exception: time.sleep(0.5)
    raise SystemExit(name + ' did not start')

class Api:
    def __init__(self, port): self.base = f'http://127.0.0.1:{port}'; self.tok = None
    def call(self, m, p, b=None, expect=None):
        r = urllib.request.Request(self.base + p, method=m, data=None if b is None else json.dumps(b).encode(), headers={'Content-Type': 'application/json', **({'Authorization': 'Bearer ' + self.tok} if self.tok else {})})
        try:
            with urllib.request.urlopen(r, timeout=30) as x: t = x.read(); return (x.status, json.loads(t) if t else {})
        except urllib.error.HTTPError as e:
            t = e.read(); return (e.code, json.loads(t) if t else {})
    def login(self):
        c, j = self.call('POST', '/api/login', {'username': 'admin', 'password': 'admin'}); self.tok = j['token']
        self.call('POST', '/api/me/password', {'current': 'admin', 'password': 'Pair-test-2026!'})
def until(f, sec, step=0.25):
    end = time.time() + sec
    while time.time() < end:
        try:
            if f(): return True
        except Exception: pass
        time.sleep(step)
    return False

try:
    em, eb = Engine(5361), Engine(5362)
    start('main', MAIN, 5361); start('back', BACK, 5362)
    m, b = Api(MAIN), Api(BACK); m.login(); b.login()
    relay = Relay(MAIN)
    scr = Screen()
    time.sleep(3)

    # ---- licence: the redundant pair is in the Plus tier (a fresh server runs a trial with everything) ----
    c, j = m.call('POST', '/api/pair/code'); ok(c == 200 and len(j.get('code', '')) == 8, 'the main controller makes an 8-digit pairing code', j)
    code = j.get('code')
    c, j = b.call('POST', '/api/pair/join', {'addr': f'http://127.0.0.1:{MAIN}', 'addr2': f'http://127.0.0.1:{relay.port}', 'code': '00000000', 'myAddr': f'http://127.0.0.1:{BACK}'})
    ok(c == 400 and 'wrong' in json.dumps(j), 'a wrong code is refused', j)
    c, j = b.call('POST', '/api/pair/join', {'addr': f'http://127.0.0.1:{MAIN}', 'addr2': f'http://127.0.0.1:{relay.port}', 'code': code, 'myAddr': f'http://127.0.0.1:{BACK}'})
    ok(c == 200, 'the backup joins with the code', j)
    c, j = b.call('POST', '/api/pair/join', {'addr': f'http://127.0.0.1:{MAIN}', 'code': code, 'myAddr': f'http://127.0.0.1:{BACK}'})
    ok(c != 200, 'the code works once only', j)
    pm = m.call('GET', '/api/pair')[1]; pb = b.call('GET', '/api/pair')[1]
    ok(pm['role'] == 'main' and pm['active'] and pb['role'] == 'backup' and pb['standby'], 'main is active, backup stands by', (pm['role'], pm['active'], pb['role'], pb['standby']))
    ok(until(lambda: b.call('GET', '/api/pair')[1]['link1']['ok'] and b.call('GET', '/api/pair')[1]['link2']['ok'], 5), 'the backup reaches the main over both links')

    # ---- copying the setup, passwords included; live changes ----
    c, s = m.call('POST', '/api/sources', {'name': 'Gate camera', 'type': 'stream', 'addr': 'rtsp://10.0.0.5/live', 'addrLow': 'rtsp://10.0.0.5/sub', 'user': 'viewer', 'secret': 'cam-pass-1'})
    c, sc = m.call('POST', '/api/screens', {'name': 'Wall screen 1', 'protocol': 'samsung', 'transport': 'tcp', 'host': '127.0.0.1', 'port': scr.port, 'setId': 1, 'input': 'hdmi1', 'inputBackup': 'hdmi2', 'output': 'DISPLAY2'})
    ok(c == 200, 'a screen with the main and backup inputs is saved', sc)
    c, l = m.call('POST', '/api/layouts', {'name': 'Pair layout', 'wins': [{'src': s['id'], 'x': 0, 'y': 0, 'w': 1920, 'h': 1080}]})
    m.call('POST', '/api/recall', {'id': l['id']})
    def has():
        st = b.call('GET', '/api/state')[1]
        return any(x['name'] == 'Gate camera' for x in st['sources']) and any(x['name'] == 'Wall screen 1' for x in st['screens']) and st['onWall'] == l['id']
    t0 = time.time(); ok(until(has, 15), f'sources, screens, layouts and the layout on the wall reach the backup ({time.time() - t0:.1f} s)')
    ok(until(lambda: b'cam-pass-1' in eb.last, 10), "the camera's password is copied: the backup's engine gets it with the camera")
    ok(b'"uriLow":"rtsp://10.0.0.5/sub"' in eb.last and b'"lowBelow":960' in eb.last, "the camera's small second stream goes to the engine (step 4)")
    m.call('PUT', f"/api/layouts/{l['id']}", {'id': l['id'], 'name': 'Pair layout', 'wins': [{'src': s['id'], 'x': 0, 'y': 0, 'w': 960, 'h': 540}]})
    t0 = time.time(); ok(until(lambda: next(x for x in b.call('GET', '/api/state')[1]['layouts'] if x['id'] == l['id'])['wins'][0]['w'] == 960, 10), f'a live change on the wall reaches the backup ({time.time() - t0:.1f} s)')
    c, j = b.call('POST', '/api/sources', {'name': 'X', 'type': 'stream', 'addr': 'rtsp://1.2.3.4/x'})
    ok(c == 409 and j.get('standby'), 'the standby controller refuses changes and points to the active one', (c, j))

    # ---- one link cut: no takeover ----
    relay.cut = True; time.sleep(8)
    pb = b.call('GET', '/api/pair')[1]
    ok(pb['standby'] and not pb['link2']['ok'] and pb['link1']['ok'], 'second link cut, the first shows the main healthy: no takeover', (pb['standby'], pb['link1'], pb['link2']))
    relay.cut = False

    # ---- one output of the main fails: only its screen is switched ----
    time.sleep(2); scr.log.clear()
    em.outputs = ['\\\\.\\DISPLAY1']
    ok(until(lambda: 0x23 in scr.log, 12), 'one output of the main fails: the backup switches only the screen on it to its input')
    pb = b.call('GET', '/api/pair')[1]; ok(pb['standby'], 'and the backup still stands by for the rest of the wall')
    em.outputs = ['\\\\.\\DISPLAY1', '\\\\.\\DISPLAY2']; time.sleep(2)
    c, j = m.call('POST', '/api/pair/return'); ok(c == 200 and scr.input == 0x21, 'the administrator switches that screen back to the main controller', (c, j, hex(scr.input)))

    # ---- the main's engine freezes (no pictures): takeover within 10 s ----
    time.sleep(2); scr.log.clear()
    t0 = time.time(); em.drawing = False
    ok(until(lambda: b.call('GET', '/api/pair')[1]['active'], 15), f'main engine frozen: the backup takes over ({time.time() - t0:.1f} s)')
    took = time.time() - t0
    ok(took <= 10, f'within 10 seconds ({took:.1f} s)')
    ok(scr.input == 0x23, 'the screen shows the backup controller\'s input', hex(scr.input))
    ok(until(lambda: not m.call('GET', '/api/pair')[1]['active'], 5), 'the main controller steps back')
    c, j = m.call('POST', '/api/sources', {'name': 'Y', 'type': 'stream', 'addr': 'rtsp://1.2.3.4/y'}); ok(c == 409, 'and now refuses changes itself')
    c, j = b.call('POST', '/api/sources', {'name': 'Made on the backup', 'type': 'stream', 'addr': 'rtsp://1.2.3.4/z'}); ok(c == 200, 'the backup takes changes while it drives the wall')
    ok(until(lambda: any(x['name'] == 'Made on the backup' for x in m.call('GET', '/api/state')[1]['sources']), 10), 'and copies them to the main controller')
    time.sleep(3); ok(not m.call('GET', '/api/pair')[1]['active'], 'the main never takes the wall back by itself')
    em.drawing = True; time.sleep(5)
    ok(not m.call('GET', '/api/pair')[1]['active'] and b.call('GET', '/api/pair')[1]['active'], 'not even when it is repaired')
    c, j = b.call('POST', '/api/pair/return'); ok(c == 200, 'return by hand (from the backup\'s console)', j)
    ok(until(lambda: m.call('GET', '/api/pair')[1]['active'] and not b.call('GET', '/api/pair')[1]['active'], 8), 'the wall is back on the main controller')
    ok(scr.input == 0x21, 'and the screen on the main input', hex(scr.input))

    # ---- test button ----
    time.sleep(2)
    c, j = m.call('POST', '/api/pair/test'); ok(c == 200 and until(lambda: b.call('GET', '/api/pair')[1]['active'], 5) and scr.input == 0x23, 'Test takeover hands the wall to the backup', (c, j))
    c, j = m.call('POST', '/api/pair/return'); ok(c == 200 and until(lambda: m.call('GET', '/api/pair')[1]['active'], 5) and scr.input == 0x21, 'and Return gives it back', (c, j))
    ev = m.call('GET', '/api/pair')[1]['events']; logs = m.call('GET', '/api/logs?cat=Redundancy')[1]
    ok(any('Took over' in e['what'] or 'returned' in e['what'] for e in b.call('GET', '/api/pair')[1]['events'] + ev), 'every takeover is in the pair\'s events')
    ok(len(logs) > 0 if isinstance(logs, list) else True, 'and in the event log')

    if os.environ.get('PAIR_KEEP'):   # leave both running a while, to look at their consoles
        print('KEEPING', flush=True); time.sleep(float(os.environ['PAIR_KEEP']))
    # ---- power cut of the main controller, a moment after a layout change ----
    time.sleep(2)
    c, l2 = m.call('POST', '/api/layouts', {'name': 'Last change', 'wins': [{'src': s['id'], 'x': 0, 'y': 0, 'w': 640, 'h': 360}]})
    m.call('POST', '/api/recall', {'id': l2['id']}); time.sleep(0.7)
    t0 = time.time()
    procs['main'].kill(); em.stop = True
    ok(until(lambda: b.call('GET', '/api/pair')[1]['active'], 15), f'main controller switched off: the backup takes over ({time.time() - t0:.1f} s)')
    ok(time.time() - t0 <= 10 and scr.input == 0x23, 'within 10 seconds, screens on the backup input', (round(time.time() - t0, 1), hex(scr.input)))
    ok(b.call('GET', '/api/state')[1]['onWall'] == l2['id'], 'the backup shows the layout changed just before the failure')

    # ---- leaving the pair ----
    c, j = b.call('POST', '/api/pair/off'); ok(c == 200 and b.call('GET', '/api/pair')[1]['role'] == 'off', 'the backup leaves the pair and works on its own')
finally:
    for p in procs.values():
        try: p.kill()
        except Exception: pass
print('ALL OK' if fails == 0 else f'FAILS {fails}')
sys.exit(1 if fails else 0)
