# 18 Dec 2026 (Sign Pro R2): the Linux / Raspberry Pi player without a real screen. Builds the .deb, checks the
# controller's one-line installer, the address rule of hs-player-setup, the player loop (a fake Chromium that closes
# at once must be started again, with the right page address) and the updater (against the controller's info).
# Needs a server on --base whose apps folder has the .deb (the CI step copies it to server/bin/Release/connect).
import subprocess, tempfile, os, sys, time, urllib.request, argparse, json, shutil, pathlib
ap = argparse.ArgumentParser(); ap.add_argument('--base', default='http://127.0.0.1:8096'); A = ap.parse_args(); B = A.base
ROOT = pathlib.Path(__file__).resolve().parent.parent; PKG = ROOT / 'player-linux' / 'pkg' / 'opt' / 'hipersign-sign-player'
fails = 0
def ok(c, what, extra=None):
    global fails
    print(("ok   " if c else "FAIL ") + what + ("" if c else f"  {extra}")); fails += 0 if c else 1
def get(p):
    try:
        with urllib.request.urlopen(B + p) as r: return r.status, r.read()
    except urllib.error.HTTPError as e: return e.code, e.read()

# The package.
out = tempfile.mkdtemp()
r = subprocess.run([str(ROOT / 'player-linux' / 'build-deb.sh'), '0.9.500', out], capture_output=True, text=True)
deb = os.path.join(out, 'hipersign-sign-player_0.9.500_all.deb')
ok(r.returncode == 0 and os.path.exists(deb), 'the .deb builds', r.stderr)
c = subprocess.run(['dpkg-deb', '-c', deb], capture_output=True, text=True).stdout
ok(all(x in c for x in ['./opt/hipersign-sign-player/hs-player', './etc/xdg/autostart/hipersign-sign-player.desktop', './lib/systemd/system/hipersign-sign-player-update.timer', './lib/systemd/system/hipersign-sign-player-boot.service']), 'the .deb has the player, the autostart and the update timer', c)
ok(subprocess.run(['dpkg-deb', '-f', deb, 'Version'], capture_output=True, text=True).stdout.strip() == '0.9.500', 'the version is in the package')
for f in ['hs-player', 'hs-player-setup', 'hs-player-update', 'hs-player-boot']:
    ok(subprocess.run(['bash', '-n', str(PKG / f)]).returncode == 0, f'{f}: shell syntax')

# The controller hands it out.
s, info = get('/app/sign-player/info'); info = json.loads(info)
ok(s == 200 and info['linux'] and info['linuxVersion'].startswith('0.9.'), 'the controller offers the Linux player', info)
s, d = get('/app/sign-player.deb'); ok(s == 200 and d[:7] == b'!<arch>', 'the .deb downloads', d[:20])
s, sh = get('/app/sign-player-linux.sh'); sh = sh.decode()
ok(s == 200 and 'hs-player-setup "http://127.0.0.1:' in sh and '/app/sign-player.deb' in sh and '\r' not in sh, 'the one-line installer carries this controller\'s address', sh[:400])
p = os.path.join(out, 'inst.sh'); open(p, 'w').write(sh); ok(subprocess.run(['bash', '-n', p]).returncode == 0, 'the installer is valid shell')

# hs-player-setup: the same address rule as the Windows and Android players.
conf = os.path.join(out, 'conf')
for typed, want in [('adipoly.signpro.hipersign.com', 'https://adipoly.signpro.hipersign.com'), ('192.168.1.20', 'http://192.168.1.20:8080'), ('192.168.1.20:9000', 'http://192.168.1.20:9000'),
                    ('wallpc', 'http://wallpc:8080'), ('signage.company.com:8443', 'https://signage.company.com:8443'), ('http://10.0.0.5:8080/', 'http://10.0.0.5:8080')]:
    subprocess.run(['bash', str(PKG / 'hs-player-setup'), typed], env=dict(os.environ, HS_CONF=conf), capture_output=True)
    got = open(conf).read().strip(); ok(got == 'SERVER=' + want, f'"{typed}" → {want}', got)

# The player loop: a "Chromium" that closes at once is started again, with the controller's page.
d = os.path.join(out, 'opt'); shutil.copytree(PKG, d); open(os.path.join(d, 'VERSION'), 'w').write('0.9.400')
fake = os.path.join(out, 'bin'); os.makedirs(fake); calls = os.path.join(out, 'calls')
open(os.path.join(fake, 'chromium'), 'w').write(f'#!/bin/sh\necho "$@" >> {calls}\nsleep 0.3\n'); os.chmod(os.path.join(fake, 'chromium'), 0o755)
open(conf, 'w').write('SERVER=https://adipoly.signpro.hipersign.com\n')
home = os.path.join(out, 'home'); os.makedirs(home)
env = dict(os.environ, HS_CONF=conf, HS_DIR=d, HOME=home, PATH=fake + ':' + os.environ['PATH']); env.pop('DISPLAY', None)
pr = subprocess.Popen(['bash', os.path.join(d, 'hs-player')], env=env, start_new_session=True); time.sleep(8)
pr2 = subprocess.run(['bash', os.path.join(d, 'hs-player')], env=env, timeout=5)   # a second copy leaves at once (one player per sign-in)
os.killpg(pr.pid, 9)
lines = open(calls).read().splitlines() if os.path.exists(calls) else []
ok(len(lines) >= 2, f'the player is started again when it closes ({len(lines)} starts in 8 s)', lines[:3])
ok(lines and '--kiosk' in lines[0] and 'https://adipoly.signpro.hipersign.com/signage?platform=Linux' in lines[0] and 'app=linux&ver=0.9.400' in lines[0], 'full screen on the controller\'s player page, with its version', lines[:1])
ok(pr2.returncode == 0, 'a second copy leaves at once')
log = open(os.path.join(home, '.local/state/hipersign-sign-player/player.log')).read()
ok('Player closed: started again' in log, 'the restarts are logged', log[-300:])

# The SD card's hipersign.txt sets the controller at start-up (Hipersign Sign Player OS).
bootf = os.path.join(out, 'hipersign.txt'); open(bootf, 'w').write('# Hipersign Sign Player OS: type the controller below\r\nacme.signpro.hipersign.com\r\n')
open(conf, 'w').write('SERVER=\n')
r = subprocess.run(['bash', os.path.join(d, 'hs-player-boot')], env=dict(os.environ, HS_CONF=conf, HS_BOOT_FILE=bootf), capture_output=True, text=True)
ok(open(conf).read().strip() == 'SERVER=https://acme.signpro.hipersign.com', 'hipersign.txt on the SD card sets the controller', open(conf).read() + r.stderr)
open(bootf, 'w').write('# only a comment\n'); open(conf, 'w').write('SERVER=https://keep.example.com\n')
subprocess.run(['bash', os.path.join(d, 'hs-player-boot')], env=dict(os.environ, HS_CONF=conf, HS_BOOT_FILE=bootf), capture_output=True)
ok(open(conf).read().strip() == 'SERVER=https://keep.example.com', 'an empty hipersign.txt leaves the controller as it is')
# The updater: installs only a newer version than its own.
open(conf, 'w').write(f'SERVER={B}\n')
have = info['linuxVersion']
for mine, want in [('0.0.1', True), (have, False), ('0.9.99999', False)]:
    open(os.path.join(d, 'VERSION'), 'w').write(mine)
    r = subprocess.run(['bash', os.path.join(d, 'hs-player-update')], env=dict(os.environ, HS_CONF=conf, HS_DIR=d, HS_DRYRUN='1'), capture_output=True, text=True)
    ok(('WOULD-INSTALL ' + have in r.stdout) == want, f'installed {mine}, controller {have}: {"update" if want else "no update"}', r.stdout + r.stderr)
shutil.rmtree(out, ignore_errors=True)
print('FAILS', fails); sys.exit(1 if fails else 0)
