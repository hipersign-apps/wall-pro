#!/usr/bin/env python3
# 28 Dec 2026 (Wall Pro, more cameras, step 1): the camera load test. It sends many test cameras to a V-Server, puts them
# on its wall, and records what the wall really manages: pictures per second for every camera, the engine's processor
# use, memory, its slowest loop, and the pictures it missed. The true numbers for the version being sold, before a
# client is given a guaranteed number of cameras.
#
# It runs on a second PC on the same network as the V-Server (not on the V-Server: the test cameras would take its
# processor). That PC serves the test cameras with MediaMTX (MIT licence) from three short test clips made once with
# ffmpeg; each camera is its own RTSP address, so the V-Server opens and decodes every one separately, as with real
# cameras. Only Python 3 is needed besides those two programs (put mediamtx.exe and ffmpeg.exe beside this file, or let
# --download fetch them from their GitHub releases).
#
#   python camera-load-test.py --server https://192.168.1.50:8443 --user admin --case lo:200
#   python camera-load-test.py --server ... --case fhd:32 --case uhd:8 --case mix:184lo+16fhd
#   python camera-load-test.py --server ... --ramp lo:50,100,150,200,250,300      find where it stops keeping up
#   python camera-load-test.py --server ... --case fhd:32 --compare-shrink        with and without shrinking pictures
#   python camera-load-test.py --server ... --case lo:200 --minutes 4320          the 72-hour test
#
# The wall is given back as it was afterwards: the layout that was on it is shown again, and the test layout and test
# cameras (all named "LT ...") are deleted (unless --keep). Results go into a folder of their own: samples.csv (every
# 2 seconds), summary.json, and report.md.
import argparse, csv, getpass, json, math, os, platform, shutil, socket, ssl, subprocess, sys, time, urllib.request, urllib.error, zipfile, tarfile
from datetime import datetime

HERE = os.path.dirname(os.path.abspath(__file__))
KINDS = {   # name: (width, height, frames per second, bitrate kbit/s)
    'lo': (640, 360, 25, 600), 'fhd': (1920, 1080, 25, 4000), 'uhd': (3840, 2160, 25, 12000),
}
PORT = 8554

def log(*a): print(time.strftime('%H:%M:%S'), *a, flush=True)

# ---------------------------------------------------------------- the V-Server's API
class Api:
    def __init__(self, base, insecure):
        self.base = base.rstrip('/'); self.token = None
        self.ctx = ssl.create_default_context()
        if insecure: self.ctx.check_hostname = False; self.ctx.verify_mode = ssl.CERT_NONE   # the V-Server makes its own certificate
    def call(self, method, path, body=None):
        data = None if body is None else json.dumps(body).encode()
        req = urllib.request.Request(self.base + path, data=data, method=method)
        req.add_header('Content-Type', 'application/json')
        if self.token: req.add_header('Authorization', 'Bearer ' + self.token)
        try:
            with urllib.request.urlopen(req, context=self.ctx, timeout=30) as r:
                t = r.read(); return json.loads(t) if t else {}
        except urllib.error.HTTPError as e:
            t = e.read().decode('utf-8', 'replace')
            try: msg = json.loads(t).get('error') or t
            except Exception: msg = t
            raise SystemExit(f'{method} {path}: {e.code} {msg[:300]}')
    def login(self, user, password):
        r = self.call('POST', '/api/login', {'username': user, 'password': password})
        if r.get('needCode'):
            code = input('Two-step code: ').strip()
            r = self.call('POST', '/api/login/code', {'ticket': r['ticket'], 'code': code})
        if not r.get('token'): raise SystemExit('Sign-in failed: ' + str(r.get('error')))
        self.token = r['token']
        if str(r.get('role', '')).lower() not in ('admin', 'administrator'): log('note: an administrator account is needed to read the engine figures')

# ---------------------------------------------------------------- test cameras on this PC
def exe(name):
    n = name + ('.exe' if os.name == 'nt' else '')
    p = os.path.join(HERE, n)
    return p if os.path.exists(p) else shutil.which(name)

def download():
    """Fetches MediaMTX and ffmpeg from their GitHub releases into this folder (Windows or Linux, 64-bit)."""
    def get(url, out):
        log('downloading', url)
        with urllib.request.urlopen(url, timeout=120) as r, open(out, 'wb') as f: shutil.copyfileobj(r, f)
    rel = json.load(urllib.request.urlopen('https://api.github.com/repos/bluenviron/mediamtx/releases/latest', timeout=60))
    want = 'windows_amd64.zip' if os.name == 'nt' else 'linux_amd64.tar.gz'
    asset = next(a for a in rel['assets'] if a['name'].endswith(want))
    arc = os.path.join(HERE, asset['name']); get(asset['browser_download_url'], arc)
    if arc.endswith('.zip'): zipfile.ZipFile(arc).extract('mediamtx.exe', HERE)
    else:
        with tarfile.open(arc) as t: t.extract('mediamtx', HERE)
    os.remove(arc)
    if not exe('ffmpeg'):
        name = 'ffmpeg-master-latest-win64-gpl.zip' if os.name == 'nt' else 'ffmpeg-master-latest-linux64-gpl.tar.xz'
        arc = os.path.join(HERE, name); get('https://github.com/BtbN/FFmpeg-Builds/releases/download/latest/' + name, arc)
        n = 'ffmpeg.exe' if os.name == 'nt' else 'ffmpeg'
        if arc.endswith('.zip'):
            z = zipfile.ZipFile(arc); m = next(x for x in z.namelist() if x.endswith('/bin/' + n))
            with z.open(m) as s, open(os.path.join(HERE, n), 'wb') as d: shutil.copyfileobj(s, d)
        else:
            with tarfile.open(arc) as t:
                m = next(x for x in t.getmembers() if x.name.endswith('/bin/' + n)); m.name = n; t.extract(m, HERE)
            os.chmod(os.path.join(HERE, n), 0o755)
        os.remove(arc)

class Cameras:
    """MediaMTX serving rtsp://<this PC>:8554/lo1 ... /fhd1 ... /uhd1 ...: every address is a separate RTSP session of
    one of three looping test clips (a moving pattern with a clock, so frozen pictures would show)."""
    def __init__(self, work):
        self.work = work; self.procs = []
    def clip(self, kind):
        w, h, fps, kbps = KINDS[kind]
        out = os.path.join(self.work, f'clip-{kind}.mp4')
        if os.path.exists(out): return out
        log(f'making the {kind} test clip ({w}x{h}, {fps}/s, H.264)')
        vf = f"testsrc2=size={w}x{h}:rate={fps},drawtext=text='%{{pts\\:hms}}':x=20:y=20:fontsize={max(18, h // 14)}:fontcolor=white:box=1:boxcolor=black"
        cmd = [exe('ffmpeg'), '-hide_banner', '-loglevel', 'error', '-y', '-f', 'lavfi', '-i', vf, '-t', '30', '-c:v', 'libx264', '-preset', 'veryfast', '-tune', 'zerolatency',
               '-profile:v', 'high', '-pix_fmt', 'yuv420p', '-g', str(fps * 2), '-bf', '0', '-b:v', f'{kbps}k', '-maxrate', f'{kbps}k', '-bufsize', f'{kbps * 2}k', out]
        r = subprocess.run(cmd)
        if r.returncode != 0:   # no drawtext (no fonts): the pattern alone
            cmd[cmd.index(vf)] = f'testsrc2=size={w}x{h}:rate={fps}'
            subprocess.run(cmd, check=True)
        return out
    def start(self, kinds):
        if not exe('mediamtx') or not exe('ffmpeg'): raise SystemExit('mediamtx and ffmpeg are needed beside this file (or run with --download)')
        paths = ''.join(f'''  "~^{k}[0-9]+$":
    source: rtsp://127.0.0.1:{PORT}/base-{k}
    sourceOnDemand: yes
''' for k in KINDS) + ''.join(f'  base-{k}:\n    source: publisher\n' for k in KINDS)
        cfg = os.path.join(self.work, 'mediamtx.yml')
        open(cfg, 'w').write(f'''logLevel: warn
rtspAddress: :{PORT}
rtspTransports: [tcp]
rtmp: no
hls: no
webrtc: no
srt: no
writeQueueSize: 4096
paths:
{paths}''')
        self.procs.append(subprocess.Popen([exe('mediamtx'), cfg], cwd=self.work))
        time.sleep(2)
        for k in sorted(kinds):
            clip = self.clip(k)
            self.procs.append(subprocess.Popen([exe('ffmpeg'), '-hide_banner', '-loglevel', 'error', '-re', '-stream_loop', '-1', '-i', clip, '-c', 'copy', '-f', 'rtsp', '-rtsp_transport', 'tcp',
                                                f'rtsp://127.0.0.1:{PORT}/base-{k}']))
        time.sleep(3)
        for p in self.procs:
            if p.poll() is not None: raise SystemExit('a test camera program stopped at once: see its messages above')
    def stop(self):
        for p in reversed(self.procs):
            try: p.terminate(); p.wait(5)
            except Exception: p.kill()

def my_address(server):
    host = server.split('://', 1)[-1].split('/')[0].rsplit(':', 1)[0].strip('[]')
    s = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    try: s.connect((host, 9)); return s.getsockname()[0]
    finally: s.close()

# ---------------------------------------------------------------- one test
def parse_case(c):
    """lo:200 · fhd:32 · uhd:8 · mix:184lo+16fhd  ->  {'lo': 200}"""
    name, _, spec = c.partition(':')
    if name in KINDS: return {name: int(spec)}
    if name == 'mix':
        out = {}
        for part in spec.split('+'):
            k = part.lstrip('0123456789'); out[k] = out.get(k, 0) + int(part[:len(part) - len(k)])
        if all(k in KINDS for k in out): return out
    raise SystemExit(f'unknown case {c!r} (lo:N, fhd:N, uhd:N or mix:NloNfhd...)')

def grid(n, W, H):
    cols = max(1, math.ceil(math.sqrt(n * (W / H) / (16 / 9))))
    rows = math.ceil(n / cols)
    cw, ch = W / cols, H / rows
    return [(round((i % cols) * cw), round((i // cols) * ch), math.floor(cw), math.floor(ch)) for i in range(n)]

def run_case(api, host, case, minutes, warm, out_dir, tag, keep, addr=None, low=None):
    st = api.call('GET', '/api/state')
    wall = st['wall']; W, H = wall['cols'] * wall['dw'], wall['rows'] * wall['dh']
    before = st.get('onWall')
    n = sum(case.values())
    label = '+'.join(f'{v} {k}' for k, v in case.items())
    log(f'case {label}: {n} cameras on a {W}x{H} wall')
    srcs = []
    for k, v in case.items():
        for i in range(1, v + 1):
            url = addr.replace('{kind}', k).replace('{n}', str(i)) if addr else f'rtsp://{host}:{PORT}/{k}{i}'
            # 28 Dec 2026 (step 4): --two-streams gives the Full HD and 4K test cameras a small second stream
            lo = None if low is None or k == 'lo' else (low.replace('{kind}', k).replace('{n}', str(i)) if isinstance(low, str) else f'rtsp://{host}:{PORT}/lo{9000 + i}')
            s = api.call('POST', '/api/sources', {'name': f'LT {k} {i:03d}', 'type': 'stream', 'addr': url, 'addrLow': lo, 'transport': 'TCP', 'lowLatency': True})
            srcs.append(s.get('id') or s.get('source', {}).get('id'))
    wins = [{'src': sid, 'x': x, 'y': y, 'w': w, 'h': h, 'z': i, 'cap': False, 'fit': 'stretch'} for i, (sid, (x, y, w, h)) in enumerate(zip(srcs, grid(n, W, H)))]
    lay = api.call('POST', '/api/layouts', {'name': f'LT {tag} {label}', 'wins': wins})
    lid = lay.get('id') or lay.get('layout', {}).get('id')
    rows = []
    try:
        api.call('POST', '/api/recall', {'id': lid})
        log(f'on the wall; waiting {warm} s for every camera to start')
        time.sleep(warm)
        end = time.time() + minutes * 60; first = time.time(); last_print = 0
        while time.time() < end:
            p = api.call('GET', '/api/engine/perf')
            mine = [s for s in (p.get('sources') or []) if s.get('id') in srcs]
            pf = p.get('perf') or {}
            playing = [s for s in mine if s.get('state') == 'playing']
            pps = [float(s.get('pps') or 0) for s in mine]
            row = {'t': round(time.time() - first, 1), 'engine_fps': p.get('fps'), 'cpu': pf.get('cpu'), 'mem_mb': pf.get('memMB'), 'loop_max_ms': pf.get('loopMaxMs'),
                   'pictures_per_s': pf.get('pics'), 'upload_mb_s': pf.get('uploadMBs'), 'playing': len(playing), 'cameras': n,
                   'pps_mean': round(sum(pps) / len(pps), 2) if pps else 0, 'pps_min': min(pps) if pps else 0,
                   'missed_per_s': round(sum(float(s.get('miss') or 0) for s in mine), 1), 'sizes': ' '.join(sorted({s.get('size') or '' for s in mine}))}
            rows.append(row)
            if time.time() - last_print > 30:
                last_print = time.time()
                log(f"  {row['playing']}/{n} playing · camera pictures/s mean {row['pps_mean']} min {row['pps_min']} · engine {row['engine_fps']} fps · cpu {row['cpu']}% · slowest loop {row['loop_max_ms']} ms")
            time.sleep(2)
    finally:
        if before and before != lid:
            try: api.call('POST', '/api/recall', {'id': before})
            except SystemExit as e: log('could not show the earlier layout again:', e)
        if not keep:
            api.call('DELETE', f'/api/layouts/{lid}')
            for sid in srcs:
                try: api.call('DELETE', f'/api/sources/{sid}')
                except SystemExit: pass
    fps_target = min(KINDS[k][2] for k in case)
    def stat(key, f):
        v = [r[key] for r in rows if isinstance(r.get(key), (int, float))]
        return round(f(v), 2) if v else None
    mean = lambda v: sum(v) / len(v)
    s = {'case': label, 'cameras': n, 'wall': f'{W}x{H}', 'samples': len(rows), 'minutes': minutes, 'source_fps': fps_target,
         'all_playing_share': round(sum(1 for r in rows if r['playing'] == n) / max(1, len(rows)), 3),
         'camera_pps_mean': stat('pps_mean', mean), 'camera_pps_worst': stat('pps_min', min),
         'engine_fps_mean': stat('engine_fps', mean), 'engine_fps_min': stat('engine_fps', min),
         'cpu_mean': stat('cpu', mean), 'cpu_max': stat('cpu', max), 'mem_mb_max': stat('mem_mb', max),
         'loop_max_ms': stat('loop_max_ms', max), 'upload_mb_s_mean': stat('upload_mb_s', mean), 'missed_per_s_mean': stat('missed_per_s', mean)}
    s['keeps_up'] = bool(s['camera_pps_mean'] and s['camera_pps_mean'] >= 0.9 * fps_target and s['all_playing_share'] >= 0.98 and (s['loop_max_ms'] or 0) < 1000)
    with open(os.path.join(out_dir, f"samples-{tag}-{label.replace(' ', '').replace('+', '_')}.csv"), 'w', newline='') as f:
        if rows:
            wr = csv.DictWriter(f, fieldnames=list(rows[0].keys())); wr.writeheader(); wr.writerows(rows)
    log(f"  result: {'keeps up' if s['keeps_up'] else 'does NOT keep up'} · camera pictures/s {s['camera_pps_mean']} of {fps_target} · cpu {s['cpu_mean']}% (max {s['cpu_max']}) · slowest loop {s['loop_max_ms']} ms")
    return s

def report(out_dir, info, results):
    json.dump({'info': info, 'results': results}, open(os.path.join(out_dir, 'summary.json'), 'w'), indent=2)
    L = [f"# Camera load test, {info['started']}", '', f"V-Server: {info['server']} · engine graphics: {info.get('gpu')} · Wall Pro {info.get('version', '?')}", '',
         '| Test | Cameras | Shrink | Keeps up | Camera pictures/s (of) | Worst camera | Engine fps | CPU mean / max | Slowest loop | Memory | Upload MB/s |',
         '|---|---|---|---|---|---|---|---|---|---|---|']
    for r in results:
        L.append(f"| {r['case']} | {r['cameras']} | {r.get('shrink', '')} | {'yes' if r['keeps_up'] else '**no**'} | {r['camera_pps_mean']} ({r['source_fps']}) | {r['camera_pps_worst']} | {r['engine_fps_mean']} | {r['cpu_mean']}% / {r['cpu_max']}% | {r['loop_max_ms']} ms | {r['mem_mb_max']} MB | {r['upload_mb_s_mean']} |")
    L += ['', '"Keeps up": cameras drawn at 90 % or more of their own rate, all playing 98 % of the time, and no engine loop over a second.',
          'Camera pictures/s is what the wall drew per camera (the test cameras send 25 a second).']
    open(os.path.join(out_dir, 'report.md'), 'w').write('\n'.join(L) + '\n')
    print('\n'.join(L))

def main():
    ap = argparse.ArgumentParser(description='Wall Pro camera load test')
    ap.add_argument('--server', required=True, help='the V-Server, e.g. https://192.168.1.50:8443')
    ap.add_argument('--user', default='admin'); ap.add_argument('--password', help='asked for if not given')
    ap.add_argument('--case', action='append', default=[], help='lo:200, fhd:32, uhd:8, mix:184lo+16fhd (several allowed)')
    ap.add_argument('--ramp', help='lo:50,100,150,... runs the counts in turn and stops after the first one that does not keep up')
    ap.add_argument('--minutes', type=float, default=3, help='how long each test runs once all cameras play (72 hours = 4320)')
    ap.add_argument('--warm', type=int, default=30, help='seconds to wait for the cameras to start')
    ap.add_argument('--compare-shrink', action='store_true', help='run each test with "Camera pictures: only as large as their windows" on and off')
    ap.add_argument('--host', help="this PC's address as the V-Server reaches it (found by itself)")
    ap.add_argument('--keep', action='store_true', help='leave the test layout and cameras on the V-Server')
    ap.add_argument('--strict-tls', action='store_true', help="check the V-Server's certificate")
    ap.add_argument('--download', action='store_true', help='fetch mediamtx and ffmpeg from GitHub first')
    ap.add_argument('--no-engine-check', action='store_true', help=argparse.SUPPRESS)   # for testing this tool without a wall
    ap.add_argument('--cameras-from', help='use real cameras or a recorder instead of the test cameras: an RTSP address with {kind} and {n}, '
                    'e.g. rtsp://user:pass@192.168.1.20/stream{n} (no test cameras are started)')
    ap.add_argument('--two-streams', action='store_true', help='give the Full HD and 4K cameras a small second stream (640x360), as camera sub-streams')
    ap.add_argument('--low-from', help='with --cameras-from: the small second stream of the real cameras, with {kind} and {n}')
    a = ap.parse_args()
    if a.download: download()
    cases = [parse_case(c) for c in a.case]
    ramp = None
    if a.ramp:
        k, _, counts = a.ramp.partition(':')
        if k not in KINDS: raise SystemExit('ramp: lo, fhd or uhd')
        ramp = [{k: int(x)} for x in counts.split(',') if x.strip()]
    if not cases and not ramp: cases = [parse_case('lo:200')]
    api = Api(a.server, insecure=not a.strict_tls)
    api.login(a.user, a.password or getpass.getpass(f'Password for {a.user}: '))
    host = a.host or my_address(a.server)
    out_dir = os.path.join(HERE, 'results-' + datetime.now().strftime('%Y%m%d-%H%M%S')); os.makedirs(out_dir)
    kinds = {k for c in (cases + (ramp or [])) for k in c}
    cams = Cameras(out_dir)
    if not a.cameras_from: cams.start(kinds | ({'lo'} if a.two_streams else set()))
    perf = api.call('GET', '/api/engine/perf')
    if perf.get('engine') != 'running' and not a.no_engine_check: cams.stop(); raise SystemExit('The wall engine is not running on this V-Server: start it first (Diagnostics, Engine).')
    st0 = api.call('GET', '/api/state')
    info = {'started': datetime.now().strftime('%Y-%m-%d %H:%M'), 'server': a.server, 'gpu': perf.get('gpu'), 'surfaces': perf.get('surfaces'),
            'version': (st0.get('server') or {}).get('version'), 'tester': platform.node(), 'camera_host': host}
    shrink0 = (st0.get('settings') or {}).get('shrinkPictures', True)
    results = []
    try:
        for i, c in enumerate(ramp or cases):
            for sh in ([True, False] if a.compare_shrink else [None]):
                if sh is not None: api.call('PUT', '/api/settings', {'shrinkPictures': sh}); time.sleep(2)
                r = run_case(api, host, c, a.minutes, a.warm, out_dir, f'{i + 1}{"" if sh is None else ("-shrink" if sh else "-full")}', a.keep, a.cameras_from, (a.low_from or True) if (a.two_streams or a.low_from) else None)
                r['shrink'] = '' if sh is None else ('on' if sh else 'off')
                results.append(r)
            if ramp and not results[-1]['keeps_up']: log('stopped the ramp: this count did not keep up'); break
    finally:
        if a.compare_shrink: api.call('PUT', '/api/settings', {'shrinkPictures': shrink0})
        cams.stop()
        if results: report(out_dir, info, results)
        log('results in', out_dir)

if __name__ == '__main__':
    main()
