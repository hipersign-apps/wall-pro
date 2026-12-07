#!/usr/bin/env python3
"""
1.9 end-to-end test of RoomBook Panel (the door display app) in the Android emulator, run by CI on Linux:

  real control server (dotnet) with one bookable room on the Wall Pro calendar
        ▲ http://10.0.2.2:8080 (pairing, the door's state, booking), made natively by the app
  Android emulator: RoomBook Panel, started with the server's address

Passes when the app shows a pairing code, is paired to the room with that code, reports itself (device, Android,
LED driver), shows the room as free, and a tap on Book now → Book books the room (the server then says "in use").
Usage: android-roombook-e2e.py <roombook.apk>   (writes e2e-roombook-*.png and e2e-roombook-server.log)
"""
import http.cookiejar, json, os, re, subprocess, sys, time, urllib.request

APK = sys.argv[1]
DATA = '/tmp/wp-roombook-e2e'
PORT = int(os.environ.get('E2E_HTTP_PORT', '8080'))
BASE = f'http://127.0.0.1:{PORT}'
PKG = 'com.hipersign.roombook'
DOTNET = os.environ.get('DOTNET', 'dotnet')
opener = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))


def adb(*args, check=False):
    r = subprocess.run(['adb', *args], capture_output=True, text=True)
    if check and r.returncode != 0: raise SystemExit(f'adb {args} failed: {r.stderr}')
    return r.stdout


def api(method, path, body=None):
    req = urllib.request.Request(BASE + path, method=method, data=json.dumps(body).encode() if body is not None else None, headers={'Content-Type': 'application/json'})
    with opener.open(req, timeout=10) as r:
        t = r.read().decode(); return json.loads(t) if t else None


def shot(name): subprocess.run(f'adb exec-out screencap -p > e2e-roombook-{name}.png', shell=True)


def ui():
    adb('shell', 'uiautomator dump /sdcard/ui.xml'); return adb('shell', 'cat /sdcard/ui.xml')


def tap_text(label):
    x = ui()
    for m in re.finditer(r'<node [^>]*>', x):
        n = m.group(0)
        if f'text="{label}"' in n or f'content-desc="{label}"' in n:
            b = re.search(r'bounds="\[(\d+),(\d+)\]\[(\d+),(\d+)\]"', n)
            if b:
                x1, y1, x2, y2 = map(int, b.groups()); adb('shell', f'input tap {(x1 + x2) // 2} {(y1 + y2) // 2}'); return True
    return False


def main():
    os.makedirs(DATA, exist_ok=True)
    env = dict(os.environ, WALLPRO_DATA=DATA)
    srv = subprocess.Popen([DOTNET, 'bin/Release/net8.0/WallPro.Server.dll', '--Urls', f'http://0.0.0.0:{PORT}'], cwd=os.path.abspath('server'),
                           env=env, stdout=open('e2e-roombook-server.log', 'w'), stderr=subprocess.STDOUT)
    try:
        for _ in range(60):
            try: urllib.request.urlopen(BASE + '/door', timeout=2); break
            except Exception: time.sleep(1)
        api('POST', '/api/login', {'username': 'admin', 'password': 'admin'})
        room = api('POST', '/api/spaces', {'name': 'Huddle 4', 'site': 'CI', 'floor': '1st floor', 'capacity': 6, 'equipment': ['screen', 'video'], 'source': 'local'})
        print('room added:', room['id'], flush=True)
        print(adb('install', '-r', APK, check=True).strip(), flush=True)
        adb('shell', 'settings put global window_animation_scale 0')
        adb('shell', f'am start -n {PKG}/.MainActivity --es server 10.0.2.2:{PORT}')
        code = None
        for _ in range(40):
            time.sleep(2)
            m = re.search(r'text="(\d{3}) (\d{3})"', ui())
            if m: code = m.group(1) + m.group(2); break
        shot('1-code')
        if not code: raise SystemExit('FAIL: no pairing code on the panel')
        print('panel shows code', code, flush=True)
        api('POST', '/api/panels', {'code': code, 'name': 'CI door', 'mode': 'door', 'space': room['id']})
        panel = None
        for _ in range(30):
            time.sleep(2)
            sp = api('GET', '/api/spaces')['spaces'][0]
            if sp['panels'] and sp['panels'][0].get('online') and sp['panels'][0].get('os'): panel = sp['panels'][0]; break
        shot('2-free')
        if not panel: raise SystemExit('FAIL: the panel did not report in after pairing')
        print('panel reported:', panel.get('app'), '|', panel.get('device'), '|', panel.get('os'), '| LED:', panel.get('led'), flush=True)
        x = ui()
        if 'Available' not in x or 'Huddle 4' not in x: raise SystemExit('FAIL: the panel does not show the room as available')
        print('panel shows Huddle 4: Available', flush=True)
        if not tap_text('Book now'): raise SystemExit('FAIL: no Book now button')
        time.sleep(1.5); shot('3-sheet')
        if not tap_text('Book'): raise SystemExit('FAIL: no Book button in the booking sheet')
        busy = False
        for _ in range(15):
            time.sleep(1)
            if api('GET', '/api/spaces')['spaces'][0]['state'] == 'busy': busy = True; break
        time.sleep(2); shot('4-busy')
        if not busy: raise SystemExit('FAIL: booking at the panel did not reach the server')
        if 'In use' not in ui(): raise SystemExit('FAIL: the panel does not show In use after booking')
        print('booked at the panel: the server and the panel show In use', flush=True)
        print('RoomBook Panel end-to-end test passed', flush=True)
    finally:
        srv.terminate()


main()
