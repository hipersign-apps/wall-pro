# 2 Jan 2027 (V-Server: the engine held 10.7 GB after a night with a layout tour): a web page is put on the wall and taken
# off again many times; the engine's memory must not grow with every time. Linux with Wine and Xvfb, by hand:
#   engine-web-memory-test.py <folder of WallEngine.exe and the WebView2Loader.dll made from tools/fake-webview2.c> [times]
import socket, json, sys, time, subprocess, os, io, base64, random
from PIL import Image
ENG = sys.argv[1]; N = int(sys.argv[2]) if len(sys.argv) > 2 else 60; MB = 1 << 20
env = dict(os.environ, WINEDEBUG='-all'); drive = os.path.join(env['WINEPREFIX'], 'drive_c'); fails = 0
def ok(c, w, x=''):
    global fails; print(('ok   ' if c else 'FAIL ') + w, x); fails += 0 if c else 1
b = io.BytesIO(); Image.new('RGB', (1920, 1080), (200, 40, 40)).save(b, 'JPEG', quality=80)
open(drive + '/fake-webview2-frame.txt', 'wb').write(base64.b64encode(b.getvalue()))
srv = socket.socket(); srv.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1); srv.bind(('127.0.0.1', 5259)); srv.listen(2); srv.settimeout(60)
p = subprocess.Popen(['wine', ENG + '/WallEngine.exe', '--server', '127.0.0.1:5259'], env=env, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
c, _ = srv.accept(); c.settimeout(0.05); buf = b''; last = {}
def pump(s):
    global buf; end = time.time() + s
    while time.time() < end:
        try: d = c.recv(1 << 20)
        except socket.timeout: continue
        buf += d
        while b'\n' in buf:
            l, buf = buf.split(b'\n', 1); j = json.loads(l)
            if j.get('type') == 'status': last.update(j)
def mem():
    for q in os.listdir('/proc'):
        if q.isdigit():
            try:
                if 'WallEngine' in open(f'/proc/{q}/comm').read(): return sum(int(l.split()[1]) for l in open(f'/proc/{q}/status') if l.startswith(('RssAnon', 'VmSwap'))) * 1024
            except OSError: pass
    return 0
def scene(web):
    w = [{'id': 'w1', 'x': 0, 'y': 0, 'w': 640, 'h': 360, 'src': {'id': 'page', 'type': 'web', 'name': 'Page', 'uri': 'https://example.com', 'width': 1920, 'height': 1080}}] if web else []
    c.sendall((json.dumps({'type': 'scene', 'mode': 'window', 'layout': 't', 'wall': {'cols': 3, 'rows': 2, 'dw': 640, 'dh': 360, 'bg': '#000000'}, 'windows': w}) + '\n').encode())
scene(True); pump(4); st = [x for x in last.get('sources', []) if x['id'] == 'page']
ok(bool(st) and st[0]['state'] == 'playing', 'the page plays', st)
def rounds(n):
    for _ in range(n): scene(False); pump(0.25); scene(True); pump(0.35)
rounds(8); scene(False); pump(2); a = mem(); rounds(N); scene(False); pump(3); z = mem()
o, cl = map(int, open(drive + '/fake-webview2.txt').read().split())
ok(o == cl and o > N * 0.8, 'every page was closed again', f'{o} opened, {cl} closed')
ok(z - a < 60 * MB, f'memory after {N} times', f'{a / MB:.0f} -> {z / MB:.0f} MB ({(z - a) / MB / max(1, N):.1f} MB each time)')
p.kill(); subprocess.run(['wineserver', '-k'], env=env); print('ALL OK' if not fails else f'{fails} FAILED'); sys.exit(1 if fails else 0)
