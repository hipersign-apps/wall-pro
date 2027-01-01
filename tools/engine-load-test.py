# 1 Jan 2027 (six Full HD windows drew 22 pictures a second on the first six-screen controller): six live Full HD
# pictures (small VNC servers) on a 3x2 wall, with console previews all the time. Checks that every display shows its own
# source, that the pictures are new, that previews arrive and show the right source, and prints the engine's own figures.
# Linux with Wine and Xvfb (tools only, not in the build): engine-load-test.py <folder of WallEngine.exe> [seconds] [no]
#   DISPLAY must be a 1920x720 screen; "no" as third argument = without previews.
import socket, json, sys, time, threading, struct, subprocess, io, os, base64
from PIL import Image
ENG = sys.argv[1]; SECS = float(sys.argv[2]) if len(sys.argv) > 2 else 12; PREV = len(sys.argv) < 4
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
scene = {'type': 'scene', 'mode': 'span', 'layout': 't', 'wall': {'cols': 3, 'rows': 2, 'dw': 640, 'dh': 360, 'bg': '#000000'},
         'windows': [{'id': f'w{i}', 'x': i % 3 * 640, 'y': i // 3 * 360, 'w': 640, 'h': 360, 'src': src[i]} for i in range(N)]}
send = lambda o: c.sendall((json.dumps(o) + '\n').encode())
send(scene)
buf = b''; stats = []; pics = []; asked = {}; t0 = time.time(); nextp = t0 + 5; k = 0; shots = []
while time.time() - t0 < 6 + SECS:
    try:
        d = c.recv(1 << 20)
        if not d: break
        buf += d
    except socket.timeout: pass
    while b'\n' in buf:
        l, buf = buf.split(b'\n', 1); j = json.loads(l)
        if j.get('type') == 'status' and time.time() - t0 > 6: stats.append(j)
        if j.get('type') in ('srcsnap', 'snapshot') and j.get('jpeg'): pics.append((j.get('id', 'wall'), time.time() - asked.pop(j.get('id', 'wall'), time.time()), j['jpeg'], time.time()))
    if PREV and time.time() > nextp:
        nextp += 0.15; k += 1; id = 'wall' if k % 7 == 0 else src[k % 7 - 1]['id']
        if id not in asked: asked[id] = time.time(); send({'type': 'snapshot', 'width': 960, 'wall': ''} if id == 'wall' else {'type': 'srcsnap', 'id': id, 'width': 480, 'src': src[int(id[1])]})
    if time.time() - t0 > 7 and len(shots) < 6 and time.time() - t0 > 7 + len(shots) * 0.7:
        subprocess.run(['import', '-window', 'root', '/tmp/load.png']); im = Image.open('/tmp/load.png').convert('RGB'); shots.append([im.getpixel((i % 3 * 640 + 320, i // 3 * 360 + 180)) for i in range(N)])
if os.environ.get('STRESS'):   # layouts, output mode and sources change all the time; then the first layout must be right again
    import random; random.seed(4)
    for n in range(40):
        o = list(range(N)); random.shuffle(o); k = random.choice([1, 3, 4, 6]); s = json.loads(json.dumps(scene)); s['layout'] = f'x{n}'
        s['windows'] = [dict(scene['windows'][i], src=src[o[i]], id=f'v{n}-{i}') for i in range(k)]; s['mode'] = 'window' if n % 7 == 3 else 'span'; s['fade'] = 300 if n % 2 else 0
        send(s); end = time.time() + random.choice([0.1, 0.4, 0.9])
        if n % 3 == 0: send({'type': 'srcsnap', 'id': 's0', 'width': 480, 'src': src[0]}); send({'type': 'snapshot', 'width': 960, 'wall': ''})
        while time.time() < end:
            try: c.recv(1 << 20)
            except socket.timeout: pass
    send(scene); end = time.time() + 8
    while time.time() < end:
        try: c.recv(1 << 20)
        except socket.timeout: pass
    subprocess.run(['import', '-window', 'root', '/tmp/load.png']); im = Image.open('/tmp/load.png').convert('RGB')
    after = [im.getpixel((i % 3 * 640 + 320, i // 3 * 360 + 180)) for i in range(N)]
fails = 0
def ok(x, what, extra=''):
    global fails; print(('ok   ' if x else 'FAIL ') + what, '' if x else extra); fails += 0 if x else 1
near = lambda px, i, tol=40: all(-tol <= a - b <= tol for a, b in zip(px, hue[i]))
ok(p.poll() is None and stats, 'the engine runs')
ok(stats and len(stats[-1].get('surfaces') or []) == 2, 'two graphics surfaces', stats[-1].get('surfaces') if stats else '')
ok(shots and all(near(s[i], i) for s in shots for i in range(N)), 'every display shows its own source', shots)
ok(all(len({s[i] for s in shots}) > 1 for i in range(N)), 'the pictures on every display are new ones', shots)
if os.environ.get('STRESS'): ok(p.poll() is None and all(near(after[i], i) for i in range(N)), 'after 40 changes of layout, mode and sources the wall is right', after)
if PREV:
    good = bad = 0
    for id, dt, b, _ in pics:
        im = Image.open(io.BytesIO(base64.b64decode(b))).convert('RGB')
        if id == 'wall': g = all(near(im.getpixel((i % 3 * im.width // 3 + im.width // 6, i // 3 * im.height // 2 + im.height // 4)), i) for i in range(N))
        else: g = near(im.getpixel((im.width // 2, im.height // 2)), int(id[1]))
        good += g; bad += not g
    ok(good > 10 and not bad, 'previews arrive and show the right picture', (good, bad))
    print(f'     {good} previews, {sum(x[1] for x in pics) / max(1, len(pics)) * 1000:.0f} ms each')
av = lambda f: sum(f(s) for s in stats) / max(1, len(stats))
print('     engine: %.1f pictures a second, slowest loop %.0f ms, %.0f MB/s loaded' % (av(lambda s: s['fps']), max(s['perf'].get('loopMaxMs', 0) for s in stats), av(lambda s: s['perf'].get('uploadMBs', 0))),
      '| per frame: load %.1f draw %.1f wait %.1f ms' % tuple(av(lambda s: s['perf'].get(k, 0)) for k in ('loadMs', 'drawMs', 'waitMs')))
stop = True; p.kill(); subprocess.run(['wineserver', '-k'], env=env)
print('ALL OK' if not fails else f'{fails} FAILED'); sys.exit(1 if fails else 0)
