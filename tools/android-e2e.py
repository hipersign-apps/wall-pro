#!/usr/bin/env python3
"""
End-to-end test of the Hipersign Share Android app, run by CI on Linux inside an Android emulator session:

  real control server (dotnet) ── Chrome showing the room screen (room-receiver.html, slot 1)
        ▲ wss://10.0.2.2:8443/ws/share
  Android emulator: the app, opened by the share-page link with autostart=1, shares its screen

Passes when the server lists the phone as a presenter and the room screen plays its video.
Usage: android-e2e.py <app.apk>     (adb on PATH, emulator running; writes e2e-*.png)
"""
import asyncio, json, os, re, sqlite3, subprocess, sys, time, urllib.request

APK = sys.argv[1]
DATA = '/tmp/wp-e2e'
BASE = 'http://127.0.0.1:8080'
PKG = 'com.hipersign.share'


def adb(*args, check=False):
    r = subprocess.run(['adb', *args], capture_output=True, text=True)
    if check and r.returncode != 0:
        raise SystemExit(f'adb {args} failed: {r.stderr}')
    return r.stdout


def api(opener, method, path, body=None):
    req = urllib.request.Request(BASE + path, method=method, data=json.dumps(body).encode() if body is not None else None,
                                 headers={'Content-Type': 'application/json'})
    with opener.open(req, timeout=10) as r:
        t = r.read().decode()
        return json.loads(t) if t else None


def tap_consent():
    """If Android still asks "start sharing?", press the button that goes ahead (text differs by version)."""
    xml = adb('exec-out', 'uiautomator', 'dump', '/dev/tty')
    for label in ('Start now', 'Start', 'Share screen', 'Next', 'Start recording'):
        m = re.search(r'text="%s"[^>]*bounds="\[(\d+),(\d+)\]\[(\d+),(\d+)\]"' % re.escape(label), xml)
        if m:
            x1, y1, x2, y2 = map(int, m.groups())
            adb('shell', 'input', 'tap', str((x1 + x2) // 2), str((y1 + y2) // 2))
            print('tapped', label, flush=True)
            return True
    return False


async def main():
    # 1. The control server, as on a controller (no engine: Chrome plays the room screen's part).
    subprocess.run(['rm', '-rf', DATA]); os.makedirs(DATA)
    env = dict(os.environ, WALLPRO_DATA=DATA, SharePath=os.path.abspath(APK))
    env['ConsolePath'] = os.path.abspath('console')
    srv = subprocess.Popen(['dotnet', 'bin/Release/net8.0/WallPro.Server.dll'], cwd=os.path.abspath('server'), env=env,
                           stdout=open('e2e-server.log', 'w'), stderr=subprocess.STDOUT)
    import http.cookiejar
    opener = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
    for _ in range(60):
        try:
            api(opener, 'POST', '/api/login', {'username': 'admin', 'password': 'admin'}); break
        except Exception:
            time.sleep(1)
    api(opener, 'POST', '/api/me/password', {'current': 'admin', 'next': 'Hipersign2026'})
    api(opener, 'PUT', '/api/room', {'name': 'CI room'})
    room = api(opener, 'GET', '/api/room')
    code = room['code']
    token = json.loads(sqlite3.connect(f'{DATA}/wallpro.db').execute("select json from docs where kind='settings'").fetchone()[0])['roomToken']
    print('room code', code, 'app served:', urllib.request.urlopen(BASE + '/app/info').read().decode(), flush=True)

    # 2. The room screen: slot 1 in Chrome (the engine's web view does this on a real wall).
    from playwright.async_api import async_playwright
    async with async_playwright() as p:
        b = await p.chromium.launch(args=['--no-sandbox', '--autoplay-policy=no-user-gesture-required',
                                          '--disable-features=WebRtcHideLocalIpsWithMdns'])
        rx = await b.new_page(viewport={'width': 1280, 'height': 720})
        await rx.goto(f'{BASE}/room-receiver.html?slot=1&t={token}')
        await rx.wait_for_timeout(1500)
        print('room screen page:', await rx.evaluate("document.title + ' / video element: ' + !!document.getElementById('v')"), flush=True)

        # 3. The phone: install, allow screen capture for the test, open the share-page link.
        print(adb('install', '-r', '-g', APK, check=True).strip(), flush=True)
        adb('shell', 'appops', 'set', PKG, 'PROJECT_MEDIA', 'allow')
        link = f'hipersignshare://share?host=10.0.2.2:8443&code={code}&name=CI%20Phone&autostart=1'
        adb('shell', f"am start -a android.intent.action.VIEW -d '{link}' {PKG}")

        ok = False
        for i in range(90):
            await asyncio.sleep(1)
            if i % 3 == 2 and not ok:
                tap_consent()
            pres = api(opener, 'GET', '/api/room')['presenters']
            vid = await rx.evaluate("(()=>{const v=document.getElementById('v');return v?[!v.hidden,v.videoWidth,v.videoHeight,+v.currentTime.toFixed(1)]:null})()")
            if i % 5 == 0:
                print(f'{i:2d}s presenters={[(x["slot"], x["name"]) for x in pres]} receiver video={vid}', flush=True)
            if pres and vid and vid[0] and vid[1] > 0 and vid[3] > 2:
                ok = True
                print(f'PASS: {pres[0]["name"]} on screen {pres[0]["slot"]}, room screen playing {vid[1]}x{vid[2]}', flush=True)
                # The phone's sound comes as an audio track in the same stream (its level needs real sound: the emulator has none).
                await asyncio.sleep(3)
                au = await rx.evaluate("""(async()=>{const v=document.getElementById('v');const s=v&&v.srcObject;if(!s)return null;
                  const a=s.getAudioTracks();return {tracks:a.length,state:a.map(t=>t.readyState),muted:v.muted}})()""")
                print(f'{"PASS" if au and au["tracks"] > 0 else "FAIL"}: phone sound track on the room screen: {au}', flush=True)
                break
        await rx.screenshot(path='e2e-room-screen.png')
        with open('e2e-phone.png', 'wb') as f:
            f.write(subprocess.run(['adb', 'exec-out', 'screencap', '-p'], capture_output=True).stdout)

        turned = True
        if ok:
            # The phone turns to landscape and back: the share must stay up and the room screen must get the new shape.
            # (Android 14 allows one capture display per share; recreating it on rotation used to drop the share.)
            adb('shell', 'am start -a android.settings.SETTINGS')   # an app that turns with the phone
            adb('shell', 'settings put system accelerometer_rotation 0')
            for rot, name in ((1, 'landscape'), (0, 'portrait')):
                adb('shell', f'settings put system user_rotation {rot}')
                shape = None
                for _ in range(15):
                    await asyncio.sleep(1)
                    shape = await rx.evaluate("(()=>{const v=document.getElementById('v');return v&&!v.hidden?[v.videoWidth,v.videoHeight,+v.currentTime.toFixed(1)]:null})()")
                    if shape and ((shape[0] > shape[1]) == (rot == 1)):
                        break
                await asyncio.sleep(3)   # let the turn settle, then check the picture really fills the new shape
                fill = await rx.evaluate("""(()=>{const v=document.getElementById('v');if(!v||!v.videoWidth)return null;
                  const c=document.createElement('canvas');c.width=v.videoWidth;c.height=v.videoHeight;const g=c.getContext('2d');g.drawImage(v,0,0);
                  const half=(x0)=>{const d=g.getImageData(x0,0,c.width/2|0,c.height).data;let n=0;for(let i=0;i<d.length;i+=16)if(d[i]+d[i+1]+d[i+2]>60)n++;return +(n*16/d.length*4/4).toFixed(2)};
                  return [half(0),half(c.width/2|0)]})()""")
                pres = api(opener, 'GET', '/api/room')['presenters']
                good = bool(pres) and shape is not None and ((shape[0] > shape[1]) == (rot == 1)) and fill is not None and min(fill) > 0.5
                print(f'{"PASS" if good else "FAIL"}: turned to {name}: presenters={len(pres)} room screen video={shape} picture filled (left, right half)={fill}', flush=True)
                await rx.screenshot(path=f'e2e-room-screen-{name}.png')
                with open(f'e2e-phone-{name}.png', 'wb') as f:
                    f.write(subprocess.run(['adb', 'exec-out', 'screencap', '-p'], capture_output=True).stdout)
                turned = turned and good
            adb('shell', 'settings put system accelerometer_rotation 1')

            # The host stops the share: the phone must hear "ended" and the room screen go back to waiting.
            api(opener, 'POST', '/api/room/stop', {'slot': 1})
            await asyncio.sleep(4)
            print('after Stop: presenters', api(opener, 'GET', '/api/room')['presenters'],
                  'room screen idle:', await rx.evaluate("!document.getElementById('idle').hidden"), flush=True)
            with open('e2e-phone-after-stop.png', 'wb') as f:
                f.write(subprocess.run(['adb', 'exec-out', 'screencap', '-p'], capture_output=True).stdout)
        await b.close()
    print(adb('logcat', '-d', '-t', '300', '-s', 'org.webrtc.Logging:W', 'AndroidRuntime:E', 'ShareService:*', 'HipersignShare:*')[-6000:], flush=True)
    srv.terminate()
    if not ok:
        raise SystemExit('FAIL: the phone did not reach the room screen')
    if not turned:
        raise SystemExit('FAIL: the share did not survive the phone turning')


asyncio.run(main())
