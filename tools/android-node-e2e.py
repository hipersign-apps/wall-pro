#!/usr/bin/env python3
"""
End-to-end test of the Hipersign Display Node app for Android boxes, run by CI on Linux in the Android emulator:

  real control server (dotnet), no wall engine ── this script plays the engine's part: it reads the display node
  streams the server asks for ("nodes": port, passphrase) and serves a test picture there with ffmpeg (SRT listener)
        ▲ ws://10.0.2.2:8080/ws/node (pairing)      ▲ srt://10.0.2.2:<port> (the picture)
  Android emulator: the Display Node app, started with the controller address

Passes when the app pairs, is approved with the code it shows, and reports that it plays the picture.
Usage: android-node-e2e.py <node.apk> [--no-emulator]   (writes e2e-node-*.png; --no-emulator: a scripted node pulls
the stream with ffmpeg instead, to check the controller side on a PC without an emulator)
"""
import http.cookiejar, json, os, secrets, socket, subprocess, sys, threading, time, urllib.request

APK = sys.argv[1] if len(sys.argv) > 1 else ''
NO_EMU = '--no-emulator' in sys.argv
DATA = '/tmp/wp-node-e2e'
PORT = int(os.environ.get('E2E_HTTP_PORT', '8080'))
ENGINE_PORT = int(os.environ.get('WALLPRO_ENGINE_PORT', '5251'))
BASE = f'http://127.0.0.1:{PORT}'
PKG = 'com.hipersign.node'
DOTNET = os.environ.get('DOTNET', 'dotnet')


def adb(*args, check=False):
    r = subprocess.run(['adb', *args], capture_output=True, text=True)
    if check and r.returncode != 0:
        raise SystemExit(f'adb {args} failed: {r.stderr}')
    return r.stdout


opener = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))


def api(method, path, body=None):
    req = urllib.request.Request(BASE + path, method=method, data=json.dumps(body).encode() if body is not None else None,
                                 headers={'Content-Type': 'application/json'})
    with opener.open(req, timeout=10) as r:
        t = r.read().decode()
        return json.loads(t) if t else None


# ---------- the engine's part: serve each requested node stream with ffmpeg ----------
streams = {}        # node id -> (port, pass)
ffmpegs = {}        # node id -> Popen


def fake_engine():
    while True:
        try:
            s = socket.create_connection(('127.0.0.1', ENGINE_PORT), timeout=5)
            s.settimeout(None)
            print('fake engine connected to the server', flush=True)
            buf = b''
            while True:
                d = s.recv(65536)
                if not d:
                    break
                buf += d
                while b'\n' in buf:
                    line, buf = buf.split(b'\n', 1)
                    try:
                        m = json.loads(line)
                    except Exception:
                        continue
                    if m.get('type') == 'nodes':
                        for n in m.get('list') or []:
                            key = (n['port'], n['pass'])
                            if streams.get(n['id']) != key:
                                streams[n['id']] = key
                                serve(n)
        except Exception as e:
            time.sleep(1)


def serve(n):
    """Like the engine: keep listening for the node, again after every disconnect (ffmpeg serves one caller per run)."""
    key = (n['port'], n['pass'])
    url = f"srt://0.0.0.0:{n['port']}?mode=listener&passphrase={n['pass']}&pbkeylen=16&latency={n.get('latency', 120) * 1000}&pkt_size=1316"
    w, h = n.get('width', 1280), n.get('height', 720)
    print(f"serving node {n['id']}: {w}x{h} on UDP {n['port']}", flush=True)

    def loop():
        runs = 0
        while streams.get(n['id']) == key:
            runs += 1
            p = subprocess.Popen(
                ['ffmpeg', '-hide_banner', '-loglevel', 'error', '-re', '-f', 'lavfi', '-i', f'testsrc2=size={w}x{h}:rate=30',
                 '-c:v', 'libx264', '-preset', 'ultrafast', '-tune', 'zerolatency', '-pix_fmt', 'yuv420p', '-g', '30', '-b:v', '4M',
                 '-f', 'mpegts', url], stdout=subprocess.DEVNULL, stderr=open(f"e2e-node-ffmpeg-{n['port']}.log", 'a'))
            ffmpegs[n['id']] = p
            p.wait()
            if runs < 50:
                print(f"test stream for {n['id']} ended (run {runs}, exit {p.returncode}); listening again", flush=True)
            time.sleep(0.3)
    threading.Thread(target=loop, daemon=True).start()


def main():
    subprocess.run(['rm', '-rf', DATA]); os.makedirs(DATA)
    env = dict(os.environ, WALLPRO_DATA=DATA, WALLPRO_TEST_ADDONS='1', ConsolePath=os.path.abspath('console'), WALLPRO_ENGINE_PORT=str(ENGINE_PORT))
    srv = subprocess.Popen([DOTNET, 'bin/Release/net8.0/WallPro.Server.dll', '--Urls', f'http://0.0.0.0:{PORT}'], cwd=os.path.abspath('server'),
                           env=env, stdout=open('e2e-node-server.log', 'w'), stderr=subprocess.STDOUT)
    threading.Thread(target=fake_engine, daemon=True).start()
    ok = False
    try:
        for _ in range(60):
            try:
                api('POST', '/api/login', {'username': 'admin', 'password': 'admin'}); break
            except Exception:
                time.sleep(1)
        wall = api('POST', '/api/walls', {'name': 'Network wall', 'cols': 2, 'rows': 1, 'dw': 1920, 'dh': 1080, 'bg': '#000000', 'network': True})
        print('network wall', wall['id'], 'network =', wall.get('network'), flush=True)

        if NO_EMU:
            pend = scripted_node()
        else:
            print(adb('install', '-r', APK, check=True).strip(), flush=True)
            adb('shell', f'am start -n {PKG}/.MainActivity --es controller 10.0.2.2:{PORT}')
            pend = None
            for _ in range(60):
                time.sleep(1)
                pend = next((n for n in api('GET', '/api/nodes')['nodes'] if not n['approved'] and n['online']), None)
                if pend:
                    break
            subprocess.run('adb exec-out screencap -p > e2e-node-1-code.png', shell=True)
            if not pend:
                raise SystemExit('The Display Node app did not ask to join')
        print(f"node asks to join: {pend['name']} ({pend['kind']}, {pend['screenW']}x{pend['screenH']}), code {pend['code']}", flush=True)
        try:
            api('POST', f"/api/nodes/{pend['id']}/approve", {'code': '000000' if pend['code'] != '000000' else '111111'})
            raise SystemExit('approved with a wrong code')
        except urllib.error.HTTPError:
            print('wrong code refused: OK', flush=True)
        api('POST', f"/api/nodes/{pend['id']}/approve", {'code': pend['code'], 'wall': wall['id'], 'col': 0, 'row': 0})

        nv = None
        for i in range(90):
            time.sleep(1)
            nv = next(n for n in api('GET', '/api/nodes')['nodes'] if n['id'] == pend['id'])
            if nv.get('player') and nv['player']['playing']:
                ok = True
                break
            if i % 10 == 9:
                print('waiting:', json.dumps(nv.get('player')), 'stream served:', pend['id'] in streams, flush=True)
        print('node:', json.dumps({k: nv.get(k) for k in ('online', 'player', 'stream')}), flush=True)
        if not NO_EMU:
            time.sleep(3)
            subprocess.run('adb exec-out screencap -p > e2e-node-2-playing.png', shell=True)
            api('POST', f"/api/nodes/{pend['id']}/identify")
            time.sleep(2)
            subprocess.run('adb exec-out screencap -p > e2e-node-3-identify.png', shell=True)
            print(adb('logcat', '-d', '-t', '200', '-s', 'AndroidRuntime:E', 'ExoPlayerImplInternal:*', 'MediaCodec:E')[-4000:], flush=True)
    finally:
        streams.clear()
        for p in ffmpegs.values():
            p.kill()
        srv.terminate()
    if not ok:
        raise SystemExit('The Display Node app did not play its picture')
    print('Android display node: OK', flush=True)


def scripted_node():
    """Without an emulator: a node made here pairs over the WebSocket and pulls its stream with ffmpeg."""
    import asyncio, websockets
    nid, key = secrets.token_hex(8), secrets.token_hex(16)
    result = {}

    async def run():
        async with websockets.connect(f'ws://127.0.0.1:{PORT}/ws/node') as ws:
            await ws.send(json.dumps({'t': 'hello', 'id': nid, 'key': key, 'machine': 'Scripted box', 'kind': 'android', 'screenW': 1280, 'screenH': 720}))
            m = json.loads(await ws.recv())
            result['pend'] = next(n for n in api('GET', '/api/nodes')['nodes'] if n['id'] == nid)
            result['ready'].set()
            while True:
                m = json.loads(await ws.recv())
                if m['t'] == 'play':
                    url = f"srt://127.0.0.1:{m['port']}?mode=caller&passphrase={m['pass']}&pbkeylen=16"
                    r = subprocess.run(['ffmpeg', '-hide_banner', '-loglevel', 'error', '-y', '-i', url, '-frames:v', '1', 'e2e-node-pulled.jpg'], timeout=30)
                    await ws.send(json.dumps({'t': 'state', 'playing': r.returncode == 0 and os.path.exists('e2e-node-pulled.jpg'), 'fmt': '', 'error': ''}))
                    await asyncio.sleep(4)
                    return

    result['ready'] = threading.Event()
    threading.Thread(target=lambda: asyncio.run(run()), daemon=True).start()
    result['ready'].wait(20)
    return result['pend']


if __name__ == '__main__':
    main()
