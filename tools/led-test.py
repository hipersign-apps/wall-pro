# 12 Dec 2026: NovaStar LED processor control, on a fresh server (admin/admin), against tools/novastar-sim.py:
# adding a processor, reading its model and brightness, brightness / blackout / freeze / presets / inputs as the
# frames the processor receives, the brightness schedule, an unreachable processor, Telnet-free API checks.
import json, sys, os, time, subprocess, threading, urllib.request, http.cookiejar, argparse, datetime as dt
ap = argparse.ArgumentParser(); ap.add_argument('--base', default='http://127.0.0.1:8096'); ap.add_argument('--simport', type=int, default=15299); A = ap.parse_args(); B = A.base
op = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
def r(m, p, b=None, jar=True):
    o = op if jar else urllib.request.build_opener()
    try:
        x = o.open(urllib.request.Request(B + p, data=None if b is None else json.dumps(b).encode(), method=m, headers={'Content-Type': 'application/json'}))
        t = x.read(); return x.status, (json.loads(t) if t else None)
    except urllib.error.HTTPError as e:
        t = e.read()
        try: return e.code, json.loads(t)
        except Exception: return e.code, t[:200]
fails = 0
def ok(c, what, extra=None):
    global fails
    print(("ok   " if c else "FAIL ") + what + ("" if c else f"  {extra}")); fails += 0 if c else 1

here = os.path.dirname(os.path.abspath(__file__))
sim = subprocess.Popen([sys.executable, os.path.join(here, 'novastar-sim.py'), '--port', str(A.simport), '--model', '0C62'], stdout=subprocess.PIPE, text=True)
lines = []
threading.Thread(target=lambda: [lines.append(l.strip()) for l in sim.stdout], daemon=True).start()
time.sleep(1.0)
def wrote(reg, data, since):
    t0 = time.time()
    while time.time() - t0 < 5:
        if f'WRITE {reg} {data}' in lines[since:]: return True
        time.sleep(0.1)
    return False
try:
    s, v = r('GET', '/api/led', jar=False); ok(s == 401, 'not signed in: refused', s)
    r('POST', '/api/login', {'username': 'admin', 'password': 'admin'})
    s, v = r('GET', '/api/led'); ok(s == 200 and v['procs'] == [] and any(m['id'] == 'vxpro' and m['port'] == 15200 for m in v['models']), 'no processors yet; NovaStar models listed', v)
    s, x = r('PUT', '/api/led', {'name': 'Lobby LED', 'model': 'vxpro', 'host': 'not a host!'}); ok(s == 400, 'a wrong address is refused', x)
    s, x = r('PUT', '/api/led', {'name': 'Lobby LED', 'model': 'nope', 'host': '127.0.0.1'}); ok(s == 400, 'an unknown model is refused', x)
    s, p = r('PUT', '/api/led', {'name': 'Lobby LED', 'model': 'vxpro', 'host': '127.0.0.1', 'port': A.simport}); ok(s == 200 and p['port'] == A.simport, 'processor added', p)
    s, p = r('POST', f"/api/led/{p['id']}/check"); ok(s == 200 and p['online'] and p['seen'] == 'VX1000' and p['brightness'] == 100, 'it answers: model VX1000, brightness 100%', p)
    ok(not any(l.startswith('BADSUM') for l in lines), 'every frame Wall Pro sent had a correct checksum', [l for l in lines if l.startswith('BADSUM')])
    pid = p['id']
    n = len(lines); s, p = r('POST', f'/api/led/{pid}/brightness', {'pct': 50}); ok(s == 200 and p['brightness'] == 50 and wrote('02000001', '80', n), 'brightness 50% sent as 0x80 to register 0x02000001', (p, lines[n:]))
    n = len(lines); s, p = r('POST', f'/api/led/{pid}/display', {'mode': 'black'}); ok(s == 200 and p['display'] == 'black' and wrote('13000004', '0500', n), 'blackout', lines[n:])
    n = len(lines); s, p = r('POST', f'/api/led/{pid}/display', {'mode': 'freeze'}); ok(s == 200 and wrote('13000004', '0400', n), 'freeze', lines[n:])
    n = len(lines); s, p = r('POST', f'/api/led/{pid}/display', {'mode': 'normal'}); ok(s == 200 and wrote('13000004', '0300', n), 'back to the normal picture', lines[n:])
    n = len(lines); s, p = r('POST', f'/api/led/{pid}/preset', {'n': 3}); ok(s == 200 and wrote('13510100', '02', n), 'preset 3 loaded', lines[n:])
    # The same bytes as the published NovaStar frames (serial 0): preset 3 and 100% brightness on a VX1000.
    def norm(h):
        b = bytearray.fromhex(h); b[3] = 0; c = (sum(b[2:-2]) + 0x5555) & 0xFFFF; b[-2] = c & 0xFF; b[-1] = c >> 8; return b.hex()
    raw = [l[4:] for l in lines[n:] if l.startswith('RAW ')]
    ok(raw and norm(raw[-1]) == '55aa0000fe0000000000010000015113010002bc56', 'the preset frame is byte for byte the NovaStar one', raw)
    n = len(lines); r('POST', f'/api/led/{pid}/brightness', {'pct': 100}); time.sleep(0.5); raw = [l[4:] for l in lines[n:] if l.startswith('RAW ')]
    ok(raw and norm(raw[-1]) == '55aa0000feff01ffffff0100010000020100ff545b', 'the brightness frame is byte for byte the NovaStar one', raw)
    s, x = r('POST', f'/api/led/{pid}/preset', {'n': 11}); ok(s == 400, 'preset 11 does not exist on a VX Pro', x)
    n = len(lines); s, p = r('POST', f'/api/led/{pid}/input', {'layer': 2, 'input': 2}); ok(s == 200 and wrote('13020042', '010000', n), 'layer 2 switched to HDMI 2', lines[n:])
    s, x = r('POST', f'/api/led/{pid}/brightness', {'pct': 140}); ok(s == 400, 'brightness over 100 is refused', x)
    s, x = r('POST', f'/api/led/{pid}/display', {'mode': 'party'}); ok(s == 400, 'an unknown display mode is refused', x)
    # A VX4S on the same simulator: its own registers.
    s, q = r('PUT', '/api/led', {'name': 'Hall VX4S', 'model': 'vx4s', 'host': '127.0.0.1', 'port': A.simport}); qid = q['id']
    n = len(lines); s, q = r('POST', f'/api/led/{qid}/input', {'input': 2}); ok(s == 200 and wrote('0220002D', 'a0', n), 'VX4S: HDMI chosen with its own code', lines[n:])
    n = len(lines); s, q = r('POST', f'/api/led/{qid}/display', {'mode': 'black'}); ok(s == 200 and wrote('02200050', '02', n), 'VX4S: blackout on its register', lines[n:])
    s, m = r('PUT', '/api/led', {'name': 'Sender', 'model': 'mctrl', 'host': '127.0.0.1', 'port': A.simport}); mid = m['id']
    s, x = r('POST', f'/api/led/{mid}/input', {'input': 1}); ok(s == 400 and 'not available' in x['error'], 'MCTRL: no input switching, said plainly', x)
    # The brightness schedule: the step that applies now is sent once.
    now = dt.datetime.now(); at = (now - dt.timedelta(minutes=1)).strftime('%H:%M'); later = (now + dt.timedelta(minutes=30)).strftime('%H:%M')
    n = len(lines)
    s, p = r('PUT', '/api/led', {'id': pid, 'name': 'Lobby LED', 'model': 'vxpro', 'host': '127.0.0.1', 'port': A.simport, 'scheduleOn': True, 'schedule': [{'at': later, 'pct': 90}, {'at': at, 'pct': 30}]})
    ok(s == 200 and p['schedule'][0]['at'] <= p['schedule'][1]['at'] and p['stepNow']['pct'] == 30, 'schedule saved; the step that applies now is 30%', p)
    t0 = time.time()
    while time.time() - t0 < 25 and not any(l.startswith('WRITE 02000001') for l in lines[n:]): time.sleep(0.5)
    s, v = r('GET', '/api/led'); lp = [x for x in v['procs'] if x['id'] == pid][0]
    ok(any(l.startswith('WRITE 02000001') for l in lines[n:]) and lp['brightness'] == 30, 'the schedule set the LED to 30% by itself', (lp, lines[n:]))
    s, x = r('PUT', '/api/led', {'id': pid, 'name': 'Lobby LED', 'model': 'vxpro', 'host': '127.0.0.1', 'schedule': [{'at': '25:99', 'pct': 10}]}); ok(s == 400, 'a wrong time in the schedule is refused', x)
    # A processor that is not there.
    s, d = r('PUT', '/api/led', {'name': 'Gone', 'model': 'vx', 'host': '127.0.0.1', 'port': 1}); s, d = r('POST', f"/api/led/{d['id']}/check")
    ok(s == 200 and not d['online'] and d['error'], 'an unreachable processor shows offline, with the reason', d)
    s, x = r('POST', f"/api/led/{d['id']}/brightness", {'pct': 20}); ok(s == 400 and x['error'], 'a command to it says why it failed', x)
    s, x = r('DELETE', f"/api/led/{d['id']}"); s, v = r('GET', '/api/led'); ok(s == 200 and all(x['id'] != d['id'] for x in v['procs']), 'processor removed')
    # 13 Dec 2026: the processor like one of our walls: named inputs and presets, layers and what they show.
    s, p = r('PUT', f'/api/led/{pid}/names', {'inputs': ['Laptop', '', 'Stage camera'], 'presets': ['', 'Service', 'Concert']})
    ok(s == 200 and p['inputNames'][0] == 'Laptop' and p['presetNames'][2] == 'Concert' and p['layerCount'] == 2, 'inputs and presets named', p)
    n = len(lines); s, p = r('POST', f'/api/led/{pid}/input', {'layer': 2, 'input': 'Stage camera'}); ok(s == 200 and p['layerInputs'] == [0, 3] and wrote('13020042', '020000', n), 'layer 2 shows the input called Stage camera (DVI 1)', (p.get('layerInputs'), lines[n:]))
    n = len(lines); s, p = r('POST', f'/api/led/{pid}/input', {'layer': 1, 'input': 'hdmi2'}); ok(s == 200 and p['layerInputs'] == [2, 3] and wrote('13020012', '010000', n), 'layer 1 by port name (hdmi2)', p.get('layerInputs'))
    s, p = r('POST', f'/api/led/{pid}/preset', {'n': 3}); ok(s == 200 and p['preset'] == 3 and p['layerInputs'] == [0, 0], 'a preset: what the layers show is not known any more', p)
    n = len(lines); s, x = r('POST', '/api/command', {'cmd': 'LED "Lobby LED" INPUT 1 Laptop'}); ok(s == 200 and 'OK' in json.dumps(x) and wrote('13020012', '000000', n), 'control command (Telnet / schedules): an input by its name', x)
    s, lg = r('GET', '/api/logs?limit=200')
    txt = json.dumps(lg)
    ok('Lobby LED: brightness 50%' in txt and 'Lobby LED: blackout' in txt, 'who changed the LED is in the event log', txt[:300])
finally:
    sim.terminate()
print('ALL PASSED' if fails == 0 else f'FAILED {fails}', fails); sys.exit(1 if fails else 0)
