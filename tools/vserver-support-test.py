# 22 Dec 2026: Support page, version check, support log and "Run diagnose".
# Needs a fresh server on 8096 (admin/admin) started with WALLPRO_MACHINE_FAKE=<copy of tests/fixtures/machine-vserver.json>
# and WALLPRO_SUPPORT_FAST=1, its data folder in WALLPRO_DATA. The fake file is changed during the test.
import io, json, os, re, subprocess, sys, time, zipfile, urllib.request, http.cookiejar
B = 'http://127.0.0.1:8096'; DATA = os.environ['WALLPRO_DATA']; FAKE = os.environ['WALLPRO_MACHINE_FAKE']; fails = 0
def ok(c, what, extra=''):
    global fails
    print(("ok   " if c else "FAIL ") + what + ("" if c else f"  {str(extra)[:400]}")); fails += 0 if c else 1
cj = http.cookiejar.CookieJar(); O = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(cj))
def r(m, p, b=None, raw=False):
    q = urllib.request.Request(B + p, data=json.dumps(b).encode() if b is not None else None, method=m, headers={'Content-Type': 'application/json'})
    try:
        x = O.open(q, timeout=120); t = x.read(); return x.status, (t if raw else (json.loads(t) if t else None))
    except urllib.error.HTTPError as e: return e.code, e.read().decode()[:400]
r('POST', '/api/login', {'username': 'admin', 'password': 'admin'})
for _ in range(30):
    st, s = r('GET', '/api/support')
    if st == 200 and s.get('machine'): break
    time.sleep(1)
ok(st == 200 and s.get('machine'), 'the Support page has the machine information', (st, s))
F = {(f['area'], f['item']): f for f in s['findings']}
mag = F.get(('Capture card', '00-0 Pro Capture Quad HDMI'))
ok(mag and mag['status'] == 'update' and mag['latest'] == '1.3.0.4437' and 'magewell.com' in mag['advice'], 'old Magewell driver: update to 1.3.0.4437 from magewell.com', mag)
ok(('Capture card', '00-1 Pro Capture Quad HDMI') in F, 'each capture channel is listed')
nv = F.get(('Graphics card', 'NVIDIA T1000 8GB'))
ok(nv and nv['status'] == 'ok' and nv['current'] == '621.47', 'NVIDIA 32.0.16.2147 is read as 621.47, the newest production driver', nv)
intel = F.get(('Graphics card', 'Intel(R) UHD Graphics 770'))
ok(intel and intel['status'] == 'update', 'an Intel graphics driver over 12 months old: update', intel)
cpu = F.get(('Processor', 'Intel(R) Core(TM) i7-14700K'))
ok(cpu and cpu['status'] == 'fail' and '0x12F' in cpu['advice'], 'i7-14700K with microcode 0x129: needs the BIOS with 0x12F', cpu)
bios = next((f for f in s['findings'] if f['area'] == 'BIOS'), None)
ok(bios and bios['status'] == 'update' and 'months old' in bios['advice'], 'a BIOS from 2023 (board not in the list): look for a newer one', bios)
ok(any(f['item'] == 'Windows Time' for f in s['findings']), 'the disabled Windows Time service is reported')
ok('BIOS A.40' in s['code'] and 'mc 0x129' in s['code'] and len(s['code']) <= 1000, 'the support code carries the BIOS and microcode', s['code'])
log = '\n'.join(s['log'])
ok(' START ' in log and 'Wall Pro' in log, 'the support log has the start line')
ok(' MACHINE ' in log and 'PRO Z790-P' in log, 'the support log has the machine summary')
ok(' VERSION ' in log and '0x12F' in log, 'the support log lists what is out of date')
time.sleep(4)
st, lg = r('GET', '/api/support/log?q=HEALTH')
ok(st == 200 and any(' HEALTH ' in l for l in lg['log']), 'health lines are written', lg)
# 1 Jan 2027: with an engine (a stand-in here) the line says what the engine was doing
import socket
e = socket.create_connection(('127.0.0.1', 5251)); stat = {'type': 'status', 'fps': 7.9, 'mode': 'span', 'perf': {'cores': 28, 'cpu': 31.5, 'loopMaxMs': 140, 'loopWorstMs': 900, 'pics': 88.0, 'capOpen': 14, 'capMade': 112, 'waitOtherMs': 1.2, 'uploadMBs': 612.0, 'loadMs': 0.0, 'drawMs': 41.2, 'waitMs': 3.1},
    'sources': [{'id': 'a', 'state': 'playing', 'made': 240.0, 'pps': 8.0}, {'id': 'b', 'state': 'playing', 'made': 60.0, 'pps': 0.0}, {'id': 'c', 'state': 'nosignal', 'made': 0.0, 'pps': 0.0}]}
for _ in range(14): e.sendall((json.dumps(stat) + '\n').encode()); time.sleep(0.5)
st, lg = r('GET', '/api/support/log?q=HEALTH'); e.close()
ok(any('engine: span, cpu 31.5%, slowest loop 140 ms (in the last minutes 900), 2 sources making 300 pictures/s (most 240), 14 capture inputs open making 112 pictures/s, 88.0 drawn/s, 612.0 MB/s to the graphics cards, per frame 0.0 + 41.2 ms work and 3.1 ms wait (other cards 1.2)' in l for l in lg['log']), 'the health line says what the engine was doing', lg['log'][-3:])
# a driver update: the next reading logs the change
m = json.load(open(FAKE)); m['capture'][0]['driver'] = m['capture'][1]['driver'] = '1.3.0.4437'; m['bios']['version'] = 'A.70'; m['bios']['date'] = '2026-10-01'; m['processor'][0]['microcode'] = '0x12F'
json.dump(m, open(FAKE, 'w'))
st, run = r('POST', '/api/support/run')
ok(st == 200 and run['name'].endswith('.zip') and run['size'] > 1000, 'Run diagnose makes the file', (st, run))
F2 = {(f['area'], f['item']): f for f in run['findings']}
ok(F2[('Capture card', '00-0 Pro Capture Quad HDMI')]['status'] == 'ok', 'after the driver update the Magewell driver is ok')
ok(F2[('Processor', 'Intel(R) Core(TM) i7-14700K')]['status'] == 'ok', 'after the BIOS update the microcode is ok')
st, lg = r('GET', '/api/support/log?q=changed')
txt = '\n'.join(lg['log'])
ok('BIOS version changed from A.40 to A.70' in txt and 'Capture device driver for 00-0 Pro Capture Quad HDMI changed from 1.3.0.4323 to 1.3.0.4437' in txt and 'Processor microcode changed from 0x129 to 0x12F' in txt,
   'driver, BIOS and microcode changes go into the support log', txt)
st, ev = r('GET', '/api/logs?limit=100')
ok('BIOS version changed' in json.dumps(ev), 'and into the event log')
st, z = r('GET', '/api/support/packs/' + run['name'], raw=True)
ok(st == 200, 'the diagnose file downloads')
zf = zipfile.ZipFile(io.BytesIO(z)); names = zf.namelist()
for n in ['README.txt', 'machine.json', 'version-check.json', 'checks.json', 'hardware-check.json', 'events.json']:
    ok(n in names, f'the file has {n}', names)
ok(any(re.match(r'logs/support-\d{4}-\d\d-\d\d\.log', n) for n in names), 'the file has the support log', names)
rd = zf.read('README.txt').decode()
ok('Drivers, BIOS and processor' in rd and 'Support code' in rd and 'PRO Z790-P' in rd, 'README has the machine and the version check', rd[:600])
st, s2 = r('GET', '/api/support')
ok(s2['packs'] and s2['packs'][0]['name'] == run['name'], 'the Support page lists the file')
st, body = r('POST', '/api/support/send', {'to': 'support@example.com', 'name': run['name']})
ok(st == 400 and 'mail server' in json.dumps(body), 'without a mail server, Send says so', (st, body))
st, body = r('POST', '/api/support/send', {'to': 'nonsense'})
ok(st == 400 and 'email' in json.dumps(body).lower(), 'a wrong address is refused', (st, body))
# the analyzer reads the file
p = os.path.join(DATA, 'support', 'packs', run['name'])
a = subprocess.run([sys.executable, '-I', os.path.join(os.path.dirname(os.path.abspath(__file__)), 'support-analyze.py'), p], capture_output=True, text=True)
ok(a.returncode == 0 and 'Likely causes' in a.stdout and 'PRO Z790-P' in a.stdout, 'tools/support-analyze.py reads the diagnose file', a.stdout[-800:] + a.stderr[-800:])

# the real V-Server (ASUS PRIME B760-PLUS, BIOS 1846, 22 Dec 2026): BIOS current, microcode known from the BIOS, Wi-Fi only
asus = json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'tests', 'fixtures', 'machine-vserver-asus.json')))
json.dump(asus, open(FAKE, 'w'))
st, run = r('POST', '/api/support/run')
G = {(f['area'], f['item']): f for f in run['findings']}
b = next((f for f in run['findings'] if f['area'] == 'BIOS'), None)
ok(b and b['status'] == 'ok' and b['latest'] == '1846', 'ASUS PRIME B760-PLUS on BIOS 1846: the newest BIOS', b)
c = G.get(('Processor', 'Intel(R) Core(TM) i7-14700K'))
ok(c and c['status'] == 'ok' and '0x12F' in c['advice'], 'microcode not readable, but BIOS 1846 carries 0x12F: ok', c)
w = [f for f in run['findings'] if f['area'] == 'Network']
ok(any(f['status'] == 'warn' and 'Wi-Fi' in f['advice'] for f in w), 'a V-Server on Wi-Fi alone is flagged', w)
ok(any(f['status'] == 'update' and 'months old' in f['advice'] for f in w), 'the 2019 Wi-Fi driver is flagged', w)
ok(all(G[('Capture card', f'00-{i} Pro Capture Quad HDMI')]['status'] == 'ok' for i in range(4)), 'Magewell 1.3.0.4437 on all four channels: ok')
print('ALL OK' if not fails else f'{fails} FAILED'); sys.exit(1 if fails else 0)
