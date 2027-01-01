# 1 Jan 2027 (Adipoly: after the preview the wall was sometimes covered only partly until the engine was restarted): the
# preview window is minimised, maximised or moved, then "entire wall" is chosen: every screen must be covered, and the engine
# must go on reporting. Linux with Wine and Xvfb, by hand: engine-cover-test.py <folder of WallEngine.exe> <w.exe>
# (w.exe: tools/engine-cover-helper.c). DISPLAY must be a 1920x720 screen.
import socket, json, sys, time, subprocess, os
from PIL import Image
ENG, W = sys.argv[1:3]; env = dict(os.environ, WALLPRO_SPLIT_TEST='1', WINEDEBUG='-all'); fails = 0
def ok(c, w, x=''):
    global fails; print(('ok   ' if c else 'FAIL ') + w, '' if c else x); fails += 0 if c else 1
srv = socket.socket(); srv.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1); srv.bind(('127.0.0.1', 5259)); srv.listen(2); srv.settimeout(60)
p = subprocess.Popen(['wine', ENG + '/WallEngine.exe', '--server', '127.0.0.1:5259'], env=env, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
c, _ = srv.accept(); c.settimeout(0.1); buf = b''; last = [0, {}]
def pump(s):
    global buf; end = time.time() + s
    while time.time() < end:
        try: d = c.recv(1 << 20)
        except socket.timeout: continue
        buf += d
        while b'\n' in buf:
            l, buf = buf.split(b'\n', 1); j = json.loads(l)
            if j.get('type') == 'status': last[0] = time.time(); last[1] = j
def mode(m): c.sendall((json.dumps({'type': 'scene', 'mode': m, 'layout': 't', 'wall': {'cols': 3, 'rows': 2, 'dw': 640, 'dh': 360, 'bg': '#206040'}, 'windows': []}) + '\n').encode())
def act(a): return subprocess.run(['wine', W, a], env=env, capture_output=True, text=True).stdout.strip().replace('\n', ' | ')
WANT = ('extra 960,0 960x720', 'main  0,0 960x720')
def place(): l = act('list'); return sorted(x.strip() for x in l.split(' | ')) == sorted(WANT), l
def covered():
    subprocess.run(['import', '-window', 'root', '/tmp/cover.png']); im = Image.open('/tmp/cover.png').convert('RGB')
    return [all(abs(a - b) < 12 for a, b in zip(im.getpixel((x * 640 + dx, y * 360 + dy)), (0x20, 0x60, 0x40))) for y in range(2) for x in range(3) for dx, dy in ((20, 20), (320, 180), (620, 340))]
mode('span'); pump(4); ok(all(covered()), 'entire wall at the start: every screen is covered', act('list'))
for what in ('min', 'max', 'move'):
    mode('window'); pump(2); act(what); pump(3); seen = time.time() - last[0]
    ok(seen < 2.5, f'preview, then {what}: the engine still reports', f'{seen:.0f} s ago')
    mode('span'); pump(4); cv = covered(); pl = place(); ok(all(cv) and pl[0], f'preview, {what}, entire wall: every screen is covered', (sum(cv), 'of', len(cv), pl[1]))
    ok(time.time() - last[0] < 2.5 and last[1].get('mode') == 'span' and len(last[1].get('surfaces') or []) == 2, '   and it reports the full wall on two cards', last[1].get('mode'))
for what in ('min', 'move', 'hideextra'):
    act(what); pump(4); cv = covered(); pl = place(); ok(all(cv) and pl[0], f'entire wall, then {what}: put back by itself', (sum(cv), 'of', len(cv), pl[1]))
p.kill(); subprocess.run(['wineserver', '-k'], env=env); print('ALL OK' if not fails else f'{fails} FAILED'); sys.exit(1 if fails else 0)
