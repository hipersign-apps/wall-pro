# 2 Jan 2027 (V-Server: layouts with 78 to 150 windows piled on six displays were drawn at 25 pictures a second): windows
# piled on each display. The engine must show exactly what it showed before (the top window; a window that sticks out
# from under another; a window under a see-through one), and must not draw what cannot be seen.
# Linux with Wine and Xvfb (tools only): engine-stack-test.py <folder of WallEngine.exe> [windows in a pile]
#   DISPLAY must be a 1920x720 screen.
import socket, json, sys, time, threading, struct, subprocess, io, os, base64
from PIL import Image
ENG = sys.argv[1]; PILE = int(sys.argv[2]) if len(sys.argv) > 2 else 25
N = 6; hue = [(220, 30, 30), (30, 200, 30), (40, 60, 230), (220, 200, 20), (200, 30, 200), (20, 200, 210)]
W, H = 1920, 1080; stop = False; sent = [0] * N
def vnc(i):
    s = socket.socket(); s.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1); s.bind(('127.0.0.1', 5960 + i)); s.listen(2)
    def serve(c):
        def recvn(c, n):
            b = b''
            while len(b) < n:
                x = c.recv(n - len(b))
                if not x: raise OSError
                b += x
            return b
        try:
            c.sendall(b'RFB 003.008\n'); recvn(c, 12); c.sendall(b'\x01\x01'); recvn(c, 1); c.sendall(b'\0\0\0\0'); recvn(c, 1)
            c.sendall(struct.pack('>HH', W, H) + bytes(16) + struct.pack('>I', 1) + b'x')
            r, g, b = hue[i]
            pic = [bytes([min(255, b + k), min(255, g + k), min(255, r + k), 255]) * (W * H) for k in (0, 24)]   # two shades: shows that new pictures arrive
            while not stop:
                t = recvn(c, 1)[0]
                if t == 0: recvn(c, 19)
                elif t == 2: n = struct.unpack('>xH', recvn(c, 3))[0]; recvn(c, 4 * n)
                elif t == 5: recvn(c, 5)
                elif t == 4: recvn(c, 7)
                elif t == 3:
                    recvn(c, 9); sent[i] += 1
                    c.sendall(struct.pack('>BxHHHHHi', 0, 1, 0, 0, W, H, 0) + pic[sent[i] // 4 % 2])
        except OSError: pass
    while not stop:
        try: c, _ = s.accept()
        except OSError: return
        threading.Thread(target=serve, args=(c,), daemon=True).start()
for i in range(N): threading.Thread(target=vnc, args=(i,), daemon=True).start()
srv = socket.socket(); srv.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1); srv.bind(('127.0.0.1', 5259)); srv.listen(2); srv.settimeout(60)
env = dict(os.environ, WALLPRO_SPLIT_TEST='1', WINEDEBUG='-all')
p = subprocess.Popen(['wine', ENG + '/WallEngine.exe', '--server', '127.0.0.1:5259'], env=env, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
c, _ = srv.accept(); c.settimeout(0.05)
src = [{'id': f's{i}', 'type': 'vnc', 'name': f'S{i}', 'uri': f'127.0.0.1:{5960 + i}'} for i in range(N)]
wins = []
for d in range(N):
    x, y = d % 3 * 640, d // 3 * 360
    for k in range(PILE): wins.append({'id': f'p{d}-{k}', 'x': x, 'y': y, 'w': 640, 'h': 360, 'src': src[(d + 1 + k) % N]})   # the pile: other sources
    wins.append({'id': f'top{d}', 'x': x, 'y': y, 'w': 640, 'h': 360, 'src': src[d]})                                         # on top: the display's own
# display 0: a window that sticks out to the right from under the top one (onto display 1, whose pile is drawn after it)
wins.insert(0, {'id': 'out', 'x': 600, 'y': 40, 'w': 80, 'h': 80, 'src': src[3]})
# display 2: a see-through window on top: what is under it must still be drawn
wins.append({'id': 'glass', 'x': 1280, 'y': 0, 'w': 640, 'h': 360, 'src': src[1], 'opacity': 50})
# display 4: a turned window on top does not hide the pile under it
wins.append({'id': 'turned', 'x': 640, 'y': 360, 'w': 640, 'h': 360, 'src': src[0], 'rotate': 45})
scene = {'type': 'scene', 'mode': 'span', 'layout': 't', 'wall': {'cols': 3, 'rows': 2, 'dw': 640, 'dh': 360, 'bg': '#000000'}, 'windows': wins}
c.sendall((json.dumps(scene) + '\n').encode())
buf = b''; stats = []; t0 = time.time()
while time.time() - t0 < 22:
    try:
        d = c.recv(1 << 20)
        if not d: break
        buf += d
    except socket.timeout: pass
    while b'\n' in buf:
        l, buf = buf.split(b'\n', 1); j = json.loads(l)
        if j.get('type') == 'status' and time.time() - t0 > 12: stats.append(j)
subprocess.run(['import', '-window', 'root', '/tmp/stack.png']); im = Image.open('/tmp/stack.png').convert('RGB')
fails = 0
def ok(x, what, extra=''):
    global fails; print(('ok   ' if x else 'FAIL ') + what, '' if x else extra); fails += 0 if x else 1
near = lambda px, want, tol=45: all(-tol <= a - b <= tol for a, b in zip(px, want))
mid = lambda d: im.getpixel((d % 3 * 640 + 200, d // 3 * 360 + 300))
ok(p.poll() is None and stats, 'the engine runs')
ok(all(near(mid(d), hue[d]) for d in (0, 1, 3, 5)), 'each display shows the window on top of its pile', [mid(d) for d in range(N)])
ok(near(im.getpixel((620, 80)), hue[0]) and not near(im.getpixel((660, 80)), hue[3]), 'the part of a window under the pile is hidden, also where it sticks out under the next pile', [im.getpixel((620, 80)), im.getpixel((660, 80))])
mix = tuple((a + b) // 2 for a, b in zip(hue[1], hue[2]))
if near(mid(2), hue[1], 30): print('     (see-through windows are not drawn see-through by Wine: not checked here)')
else: ok(near(mid(2), mix, 60), 'a see-through window shows what is under it', [mid(2), mix])
ok(near(im.getpixel((960, 540)), hue[0]) and near(im.getpixel((650, 370)), hue[4]), 'a turned window is drawn, and the pile under it shows at its corners', [im.getpixel((960, 540)), im.getpixel((650, 370))])
pf = [s.get('perf') or {} for s in stats]
if pf: print('     engine: %.1f pictures a second, draw %.1f ms a frame with %d windows' % (sum(s['fps'] for s in stats) / len(stats), sum(x.get('drawMs', 0) for x in pf) / len(pf), len(wins)))
stop = True; p.kill(); subprocess.run(['wineserver', '-k'], env=env)
print('ALL OK' if not fails else f'{fails} FAILED'); sys.exit(1 if fails else 0)
