# 22 Dec 2026: System -> Support -> "Software this PC needs": detection, Install from the Wall Pro folder, the signed
# support-files pack (.wsf), and the refusals (pack not signed by Hipersign, a file changed after the pack was loaded).
# Starts its own server (fake helper, fake detection, a test update key, a fake Wall Pro folder) on port 8097.
import base64, hashlib, io, json, os, shutil, subprocess, sys, tempfile, time, urllib.request, http.cookiejar, zipfile
from cryptography.hazmat.primitives import hashes, serialization
from cryptography.hazmat.primitives.asymmetric import ec
from cryptography.hazmat.primitives.asymmetric.utils import decode_dss_signature
HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.dirname(HERE)
B = 'http://127.0.0.1:8097'; fails = 0
def ok(c, what, extra=''):
    global fails
    print(("ok   " if c else "FAIL ") + what + ("" if c else f"  {str(extra)[:500]}")); fails += 0 if c else 1
tmp = tempfile.mkdtemp(prefix='wpcomp'); data = os.path.join(tmp, 'data'); app = os.path.join(tmp, 'app'); os.makedirs(data); os.makedirs(os.path.join(app, 'engine', 'redist'))
key = ec.generate_private_key(ec.SECP256R1()); pub = base64.b64encode(key.public_key().public_bytes(serialization.Encoding.DER, serialization.PublicFormat.SubjectPublicKeyInfo)).decode()
def sign(b):
    r, s = decode_dss_signature(key.sign(b, ec.ECDSA(hashes.SHA256()))); return base64.b64encode(r.to_bytes(32, 'big') + s.to_bytes(32, 'big')).decode()
def fake_installer(path, marker):
    open(path, 'w').write(f'#!/bin/sh\necho "$@" > "{marker}"\nexit 0\n'); os.chmod(path, 0o755)
fake_installer(os.path.join(app, 'engine', 'redist', 'vc_redist.x64.exe'), os.path.join(tmp, 'vc.ran'))
fakes = os.path.join(tmp, 'detect.json')
json.dump({'vcredist': '14.26.28720.3', 'gstreamer': '1.26.10', 'webview2': None, 'libreoffice': None, 'hevc': None, 'time': 'stopped', 'nosleep': '30'}, open(fakes, 'w'))
env = dict(os.environ, WALLPRO_DATA=data, WALLPRO_APP_DIR=app, WALLPRO_HELPER_MOCK='1', WALLPRO_COMPONENTS_FAKE=fakes, WALLPRO_UPDATE_PUBKEY=pub)
srv = subprocess.Popen(['dotnet', os.path.join(ROOT, 'server', 'bin', 'Release', 'net8.0', 'WallPro.Server.dll'), '--Urls', B, f'--ConsolePath={os.path.join(ROOT, "console")}'],
                       cwd=os.path.join(ROOT, 'server', 'bin', 'Release', 'net8.0'), env=env, stdout=open(os.path.join(tmp, 'server.log'), 'w'), stderr=subprocess.STDOUT)
try:
    for _ in range(60):
        try: urllib.request.urlopen(B + '/signage', timeout=2); break
        except Exception: time.sleep(1)
    cj = http.cookiejar.CookieJar(); O = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(cj))
    def r(m, p, b=None, raw=None, ct='application/json'):
        q = urllib.request.Request(B + p, data=raw if raw is not None else (json.dumps(b).encode() if b is not None else None), method=m, headers={'Content-Type': ct})
        try: x = O.open(q, timeout=60); t = x.read(); return x.status, json.loads(t) if t else None
        except urllib.error.HTTPError as e: return e.code, e.read().decode()[:400]
    r('POST', '/api/login', {'username': 'admin', 'password': 'admin'})
    def comps(): st, c = r('GET', '/api/support/components'); return {x['id']: x for x in c['items']}, c
    I, C = comps()
    ok(I['vcredist']['status'] == 'fail' and I['vcredist']['installed'].startswith('14.26') and I['vcredist']['min'] == '14.40', 'an old C++ runtime (14.26) is "needed: 14.40 or newer"', I['vcredist'])
    ok(I['vcredist']['file'] == 'vc_redist.x64.exe' and I['vcredist']['fileFrom'] == 'Wall Pro', 'its installer comes with Wall Pro (engine\\redist)', I['vcredist'])
    ok(I['gstreamer']['status'] == 'ok', 'GStreamer 1.26.10 is fine', I['gstreamer'])
    ok(I['webview2']['status'] == 'warn' and I['webview2'].get('file') is None and I['webview2']['canDownload'], 'WebView2 missing: recommended, Download offered', I['webview2'])
    ok(I['libreoffice']['status'] == 'info' and 'only needed' in I['libreoffice']['advice'], 'LibreOffice missing: optional, says what it is for', I['libreoffice'])
    ok(I['time']['status'] == 'warn' and I['time']['fix'] == 'time', 'Windows Time stopped: Fix it', I['time'])
    ok(I['nosleep']['status'] == 'warn', 'a PC that sleeps after 30 minutes is flagged', I['nosleep'])
    st, b = r('POST', '/api/support/components/vcredist/install')
    ok(st == 200, 'Install starts', (st, b))
    for _ in range(20):
        I, C = comps(); j = next((x for x in (C['jobs'] or []) if x['id'] == 'vcredist'), None)
        if j and j['state'] != 'running': break
        time.sleep(0.5)
    ok(j and j['state'] == 'done' and j['message'] == 'Installed.', 'the job says Installed', j)
    ok(os.path.exists(os.path.join(tmp, 'vc.ran')) and open(os.path.join(tmp, 'vc.ran')).read().strip() == '/install /quiet /norestart', 'it ran silently with the version list\'s arguments', open(os.path.join(tmp, 'vc.ran')).read() if os.path.exists(os.path.join(tmp, 'vc.ran')) else 'did not run')

    # the support-files pack
    def pack(files, signed=True, product='Hipersign Support Files', version='2026.12.22'):
        man = {'product': product, 'version': version, 'built': '2026-12-22T10:00:00Z', 'files': [{'path': n, 'sha256': hashlib.sha256(b).hexdigest(), 'size': len(b)} for n, b in files.items()]}
        mb = json.dumps(man).encode(); buf = io.BytesIO()
        with zipfile.ZipFile(buf, 'w') as z:
            z.writestr('manifest.json', mb)
            if signed: z.writestr('manifest.sig', sign(mb))
            for n, b in files.items(): z.writestr('files/' + n, b)
        return buf.getvalue()
    def upload(blob, name='HipersignSupportFiles-2026.12.22.wsf'):
        bnd = 'Qz'; body = (f'--{bnd}\r\nContent-Disposition: form-data; name="file"; filename="{name}"\r\nContent-Type: application/octet-stream\r\n\r\n').encode() + blob + f'\r\n--{bnd}--\r\n'.encode()
        return r('POST', '/api/support/files', raw=body, ct='multipart/form-data; boundary=' + bnd)
    wv = f'#!/bin/sh\necho "$@" > "{os.path.join(tmp, "wv.ran")}"\nexit 0\n'.encode()
    st, b = upload(pack({'MicrosoftEdgeWebView2RuntimeInstallerX64.exe': wv}, signed=False))
    ok(st == 400 and 'not signed' in json.dumps(b), 'a pack not signed by Hipersign is refused', (st, b))
    st, b = upload(pack({'x.exe': b'1'}, product='Something else'))
    ok(st == 400, 'a pack of another product is refused', (st, b))
    st, b = upload(pack({'MicrosoftEdgeWebView2RuntimeInstallerX64.exe': wv}))
    ok(st == 200 and '2026.12.22' in json.dumps(b), 'the signed pack loads', (st, b))
    I, C = comps()
    ok(I['webview2']['file'] == 'MicrosoftEdgeWebView2RuntimeInstallerX64.exe' and I['webview2']['fileFrom'] == 'support files 2026.12.22', 'WebView2 now installs from the support files', I['webview2'])
    ok(C['packs'] and C['packs'][0]['version'] == '2026.12.22', 'the page lists the loaded pack', C['packs'])
    p = os.path.join(data, 'support', 'files', '2026.12.22', 'MicrosoftEdgeWebView2RuntimeInstallerX64.exe'); os.chmod(p, 0o755)
    st, b = r('POST', '/api/support/components/webview2/install')
    for _ in range(20):
        I, C = comps(); j = next((x for x in (C['jobs'] or []) if x['id'] == 'webview2'), None)
        if j and j['state'] != 'running': break
        time.sleep(0.5)
    ok(j and j['state'] == 'done' and open(os.path.join(tmp, 'wv.ran')).read().strip() == '/silent /install', 'WebView2 installs from the pack, silently', j)
    # a file changed after loading: refused
    open(p, 'ab').write(b'# changed\n')
    st, b = r('POST', '/api/support/components/webview2/install')
    ok(st == 400 and 'does not match' in json.dumps(b), 'a file changed after the pack was loaded is refused', (st, b))
    # a file dropped into the downloads folder with no signature: refused
    dl = os.path.join(data, 'support', 'files', 'downloads'); os.makedirs(dl, exist_ok=True); fake_installer(os.path.join(dl, 'LibreOffice_25.8.4_Win_x86-64.msi'), os.path.join(tmp, 'lo.ran'))
    st, b = r('POST', '/api/support/components/libreoffice/install')
    ok(st == 400 and not os.path.exists(os.path.join(tmp, 'lo.ran')), 'an unsigned file in the downloads folder is not run', (st, b))
    st, b = r('POST', '/api/support/components/nothing/install')
    ok(st == 404, 'an unknown component is refused', st)
    # what the support log says
    log = open(os.path.join(data, 'logs', sorted(os.listdir(os.path.join(data, 'logs')))[-1])).read()
    ok('Microsoft Visual C++ runtime (x64): Installed.' in log and 'Support files 2026.12.22 loaded' in log, 'installs and packs go into the support log', log[-600:])
finally:
    srv.terminate(); srv.wait(10); shutil.rmtree(tmp, ignore_errors=True)
print('ALL OK' if not fails else f'{fails} FAILED'); sys.exit(1 if fails else 0)
