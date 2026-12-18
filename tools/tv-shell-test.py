# 18 Dec 2026 (Sign Pro R2): the Samsung (Tizen) and LG (webOS) app shell in Chrome, with stand-ins for the displays'
# own APIs: the address screen, the player page in its frame, model and firmware reaching the console, a real
# screenshot asked by the console, panel off outside screen hours, restart. Needs a server on --base (admin/admin).
import subprocess, sys, json, os, argparse, threading, http.server, functools, urllib.request, http.cookiejar, time, pathlib, tempfile
ap = argparse.ArgumentParser(); ap.add_argument('--base', default='http://127.0.0.1:8096'); A = ap.parse_args(); B = A.base
ROOT = pathlib.Path(__file__).resolve().parent.parent
out = tempfile.mkdtemp(); subprocess.run([str(ROOT / 'player-tv' / 'build.sh'), '0.9.777', out], check=True, capture_output=True)
fails = 0
def ok(c, what, extra=None):
    global fails
    print(("ok   " if c else "FAIL ") + what + ("" if c else f"  {extra}")); fails += 0 if c else 1
op = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
def r(m, p, b=None):
    try:
        x = op.open(urllib.request.Request(B + p, data=None if b is None else json.dumps(b).encode(), method=m, headers={'Content-Type': 'application/json'})); t = x.read(); return x.status, (json.loads(t) if t else None)
    except urllib.error.HTTPError as e: return e.code, e.read()[:200]
r('POST', '/api/login', {'username': 'admin', 'password': 'admin'})
JPEG = 'data:image/jpeg;base64,' + 'A' * 2000
STUBS = {'tizen': """window.__calls=[];window.webapis={productinfo:{getRealModel:()=>'QM55B',getFirmware:()=>'T-KSM2EDEUC-2140.3'},appcommon:{setScreenSaver(){},AppCommonScreenSaverState:{SCREEN_SAVER_OFF:0}}};
window.b2bapis={b2bcontrol:{getSerialNumber:()=>'0LJN3NAR600123',captureScreen(ok){__calls.push('shot');ok('/opt/x.jpg')},setPanelMute(v){__calls.push('panel '+v)},rebootDevice(){__calls.push('reboot')}}};
window.tizen={tvinputdevice:{registerKeyBatch(){}},tvaudiocontrol:{setVolume(v){__calls.push('vol '+v)}},filesystem:{resolve(p,ok){ok({fileSize:1500,openStream(m,ok2){ok2({readBase64:()=>'%s'.slice(23),close(){}})}})}}};""" % JPEG,
         'webos': """window.__calls=[];window.DeviceInfo=function(){};DeviceInfo.prototype.getPlatformInfo=function(ok){ok({modelName:'55UH5F',firmwareVersion:'05.00.10',serialNumber:'207KCXYZ'})};
window.Power=function(){};Power.DisplayMode={DISPLAY_ON:'on',DISPLAY_OFF:'off'};Power.PowerCommand={REBOOT:'reboot'};Power.prototype.setDisplayMode=function(a,b,o){__calls.push('panel '+o.displayMode)};Power.prototype.executePowerCommand=function(){__calls.push('reboot')};
window.Signage=function(){};Signage.ImgResolution={HD:'HD'};Signage.prototype.captureScreen=function(ok){__calls.push('shot');ok({data:'%s'.slice(23)})};window.Sound=function(){};Sound.prototype.setVolumeLevel=function(a,b,o){__calls.push('vol '+o.level)};""" % JPEG}
from playwright.sync_api import sync_playwright
with sync_playwright() as pw:
    br = pw.chromium.launch(executable_path='/usr/bin/google-chrome', args=['--no-sandbox', '--autoplay-policy=no-user-gesture-required'])
    for plat, model in [('tizen', 'QM55B'), ('webos', '55UH5F')]:
        d = os.path.join(out, plat)
        srv = http.server.ThreadingHTTPServer(('127.0.0.1', 0), functools.partial(http.server.SimpleHTTPRequestHandler, directory=d)); port = srv.server_address[1]
        srv.RequestHandlerClass.log_message = lambda *a: None
        threading.Thread(target=srv.serve_forever, daemon=True).start()
        ctx = br.new_context(viewport={'width': 1280, 'height': 720}); ctx.add_init_script(STUBS[plat])
        ctx.route('**/*.js', lambda route: route.fulfill(body='') if ('webapis.js' in route.request.url or 'b2bapis.js' in route.request.url or 'cordova' in route.request.url) else route.continue_())
        pg = ctx.new_page(); errs = []; pg.on('pageerror', lambda e: errs.append(str(e)))
        pg.goto(f'http://127.0.0.1:{port}/index.html'); pg.wait_for_timeout(1500)
        ok(pg.is_visible('#setup'), f'{plat}: first start asks for the controller')
        pg.fill('#addr', B.replace('http://', '')); pg.click('#save'); pg.wait_for_timeout(3000)
        src = pg.evaluate("document.getElementById('player').src")
        ok(pg.is_visible('#player') and src.startswith(B + '/signage?platform=') and f'app={plat}&ver=0.9.777' in src and model in src, f'{plat}: the player page plays in its frame', src)
        fr = pg.frame_locator('#player'); pg.wait_for_timeout(2500)
        fr = next((f for f in pg.frames if '/signage' in f.url), None)
        code = fr.evaluate("(document.getElementById('pcode')||{}).textContent||''") if fr else ''
        code = ''.join(ch for ch in code if ch.isdigit())
        s, p = r('POST', '/api/ds/players/pair', {'code': code.replace(' ', '').replace('-', ''), 'name': 'TV ' + plat}) if code else (0, None)
        ok(s == 200, f'{plat}: the pairing code shows and pairs ({code})', p)
        pid = p and p.get('id'); pg.wait_for_timeout(9000)
        s, ds = r('GET', '/api/ds'); pl = next((x for x in ds['players'] if x['id'] == pid), {}) if s == 200 else {}
        dev = pl.get('dev') or {}
        ok(dev.get('app') == '0.9.777' and dev.get('os') in ('Tizen', 'webOS') and model in (dev.get('model') or dev.get('device') or ''), f'{plat}: the console sees the display\'s model and app version', dev)
        r('POST', f'/api/ds/players/{pid}/cmd', {'cmd': 'shot'})
        for _ in range(45):   # commands go out with the next report (every 30 s)
            if 'shot' in pg.evaluate('__calls'): break
            pg.wait_for_timeout(1000)
        pg.wait_for_timeout(4000)
        try: sh = op.open(B + f'/api/ds/players/{pid}/shot').read(); s = 200
        except Exception as e: sh, s = b'', 0
        ok('shot' in pg.evaluate('__calls') and s == 200 and len(sh or b'') > 1000, f'{plat}: the console\'s screenshot uses the display\'s own capture', pg.evaluate('__calls'))
        r('PUT', f'/api/ds/players/{pid}', {**{k: pl[k] for k in ('name', 'orientation', 'default', 'notes') if k in pl}, 'volume': 35})
        pg.wait_for_timeout(9000)
        ok(any(c.startswith('vol 35') for c in pg.evaluate('__calls')), f'{plat}: the volume set in the console reaches the display', pg.evaluate('__calls'))
        pg.keyboard.press('5'); [pg.keyboard.press('5') for _ in range(4)]; pg.wait_for_timeout(500)
        ok(pg.is_visible('#setup') and pg.input_value('#addr') != '', f'{plat}: 5 pressed five times opens the address screen')
        ok(not errs, f'{plat}: no script errors', errs)
        ctx.close(); srv.shutdown()
    # 18 Dec 2026 (R4): BrightSign: the card files, the address from hipersign.txt (passed by autorun.brs), the player's
    # Node.js modules for model and screenshots, and BSMessagePort for volume and reboot.
    import zipfile
    zp = os.path.join(out, 'HipersignSignPlayer-brightsign.zip'); names = zipfile.ZipFile(zp).namelist() if os.path.exists(zp) else []
    ok({'autorun.brs', 'hipersign/index.html', 'hipersign/shell.js', 'hipersign.txt.example'} <= set(names), 'brightsign: the card zip has autorun.brs and the page', names)
    brs = open(os.path.join(out, 'brightsign', 'autorun.brs')).read()
    ok('roHtmlWidget' in brs and 'nodejs_enabled: true' in brs and 'SD:/hipersign.txt' in brs and 'RebootSystem()' in brs, 'brightsign: autorun.brs opens the page with Node.js and handles reboot')
    d = os.path.join(out, 'brightsign', 'hipersign')
    srv = http.server.ThreadingHTTPServer(('127.0.0.1', 0), functools.partial(http.server.SimpleHTTPRequestHandler, directory=d)); port = srv.server_address[1]
    srv.RequestHandlerClass.log_message = lambda *a: None
    threading.Thread(target=srv.serve_forever, daemon=True).start()
    ctx = br.new_context(viewport={'width': 1280, 'height': 720})
    ctx.add_init_script("""window.__calls=[];window.BSMessagePort=function(){this.PostBSMessage=m=>__calls.push(JSON.stringify(m))};
window.require=m=>({'@brightsign/deviceinfo':function(){this.model='XT1144';this.osVersion='9.0.110';this.serialNumber='D7E8A1000123'},
 '@brightsign/screenshot':function(){this.asyncScreenShot=o=>{__calls.push('shot');return Promise.resolve()}},
 'fs':{readFileSync:()=>({toString:()=>'%s'.slice(23)})},'@brightsign/videooutput':function(){this.setPowerSaveMode=v=>__calls.push('powersave '+v)}})[m];""" % JPEG)
    pg = ctx.new_page(); errs = []; pg.on('pageerror', lambda e: errs.append(str(e)))
    pg.goto(f'http://127.0.0.1:{port}/index.html?server=' + urllib.request.quote(B.replace('http://', ''))); pg.wait_for_timeout(3000)
    src = pg.evaluate("document.getElementById('player').src")
    ok(pg.is_visible('#player') and src.startswith(B + '/signage?platform=BrightSign%20XT1144') and 'app=brightsign&ver=0.9.777' in src, 'brightsign: hipersign.txt\'s address plays at once', src)
    pg.wait_for_timeout(2500); fr = next((f for f in pg.frames if '/signage' in f.url), None)
    code = ''.join(ch for ch in (fr.evaluate("(document.getElementById('pcode')||{}).textContent||''") if fr else '') if ch.isdigit())
    s, p = r('POST', '/api/ds/players/pair', {'code': code, 'name': 'BrightSign'}) if code else (0, None)
    ok(s == 200, f'brightsign: pairs ({code})', p); pid = p and p.get('id'); pg.wait_for_timeout(9000)
    s, ds = r('GET', '/api/ds'); pl = next((x for x in ds['players'] if x['id'] == pid), {}) if s == 200 else {}
    ok((pl.get('dev') or {}).get('os') == 'BrightSignOS' and 'XT1144' in ((pl.get('dev') or {}).get('model') or ''), 'brightsign: the console sees the model', pl.get('dev'))
    r('POST', f'/api/ds/players/{pid}/cmd', {'cmd': 'shot'})
    for _ in range(45):
        if 'shot' in pg.evaluate('__calls'): break
        pg.wait_for_timeout(1000)
    ok('shot' in pg.evaluate('__calls'), 'brightsign: the screenshot uses the player\'s own capture', pg.evaluate('__calls'))
    r('PUT', f'/api/ds/players/{pid}', {**{k: pl[k] for k in ('name', 'orientation', 'default', 'notes') if k in pl}, 'volume': 35}); pg.wait_for_timeout(9000)
    ok(any('"volume"' in c and '35' in c for c in pg.evaluate('__calls')), 'brightsign: the volume goes to autorun.brs', pg.evaluate('__calls'))
    ok(not errs, 'brightsign: no script errors', errs)
    ctx.close(); srv.shutdown()
    br.close()
print('FAILS', fails); sys.exit(1 if fails else 0)
