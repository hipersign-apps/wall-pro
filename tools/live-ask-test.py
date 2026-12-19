# 19 Dec 2026: the console asks before changing live screens (with Undo), pop-up boxes close on an outside click or
# Esc (asking first when something was typed), the tidy server address in "Add a screen", the controller's clock
# (time server check against a local fake NTP server) and players following it when the box's own clock is wrong,
# and Chinese menus. On a fresh server (admin/admin) at http://127.0.0.1:8096.
import json, socket, struct, sys, threading, time, urllib.request, http.cookiejar
from playwright.sync_api import sync_playwright
B = 'http://127.0.0.1:8096'; fails = 0
def ok(c, what, extra=''):
    global fails
    print(("ok   " if c else "FAIL ") + what + ("" if c else f"  {extra}")); fails += 0 if c else 1
cj = http.cookiejar.CookieJar(); O = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(cj))
def r(m, p, b=None, jar=True):
    q = urllib.request.Request(B + p, data=json.dumps(b).encode() if b is not None else None, method=m, headers={'Content-Type': 'application/json'})
    try: x = (O if jar else urllib.request.build_opener()).open(q); return x.status, json.loads(x.read() or b'null')
    except urllib.error.HTTPError as e: return e.code, e.read().decode()[:300]
r('POST', '/api/login', {'username': 'admin', 'password': 'admin'})

# A fake time server 5 s ahead of this computer.
def ntp():
    s = socket.socket(socket.AF_INET, socket.SOCK_DGRAM); s.bind(('127.0.0.1', 1123))
    ts = lambda t: struct.pack('!II', int(t) + 2208988800, int((t - int(t)) * 2**32))
    while True:
        d, a = s.recvfrom(64); r0 = bytearray(48); r0[0] = 0x1C; r0[1] = 2; r0[24:32] = d[40:48]; r0[32:40] = ts(time.time() + 5); r0[40:48] = ts(time.time() + 5); s.sendto(bytes(r0), a)
threading.Thread(target=ntp, daemon=True).start(); time.sleep(.3)
s, c = r('GET', '/api/clock'); ok(s == 200 and c['server'] == 'pool.ntp.org', 'the clock card: default time server pool.ntp.org', c)
s, c = r('PUT', '/api/clock', {'server': 'bad server!'}); ok(s == 400, 'a wrong time server name is refused')
s, c = r('PUT', '/api/clock', {'server': '127.0.0.1:1123'}); ok(s == 200 and abs(c['offsetMs'] - 5000) < 300 and not c['ok'] and '5 s slow' in c['result'], 'the controller sees its clock is 5 s behind the time server', c)
s, c = r('POST', '/api/clock/sync'); ok(s == 200 and c['checkedAt'], 'Sync now checks again')
r('PUT', '/api/clock', {'server': ''})
s, l = r('PUT', '/api/language', {'lang': 'zh'}); ok(s == 200 and l['lang'] == 'zh', 'Chinese can be the default language'); r('PUT', '/api/language', {'lang': 'en'})
zh = json.load(urllib.request.urlopen(B + '/i18n/zh.json')); ok(len(zh['exact']) > 1000 and zh['exact']['Screens'] == '屏幕', 'the Chinese menu words are there', len(zh['exact']))

# A paired screen and a playlist.
s, pr = r('POST', '/signage/api/pair', {}, jar=False)
s, pl = r('POST', '/api/ds/players/pair', {'code': pr['code'], 'name': 'Reception'})
s, pp = r('GET', f"/signage/api/pair/{pr['id']}", jar=False); K = pp['key']
s, p1 = r('PUT', '/api/ds/playlists', {'name': 'Menu', 'items': [{'kind': 'text', 'title': 'Biryani', 'secs': 6}]})

with sync_playwright() as p:
    b = p.chromium.launch(executable_path='/usr/bin/google-chrome', args=['--no-sandbox'])
    # The player on a box whose own clock is 2 hours slow: it follows the controller's.
    pctx = b.new_context(viewport={'width': 960, 'height': 540}); pg = pctx.new_page()
    pg.clock.install(time=time.time() - 7200)
    pg.goto(B + '/signage'); pg.evaluate(f"localStorage.setItem('hsds.key', {json.dumps(K)})"); pg.reload()
    pg.wait_for_timeout(3000); pg.evaluate("() => syncClock()"); pg.wait_for_timeout(500)
    sk = pg.evaluate("() => skew"); ok(abs(sk - 7200000) < 10000, 'a box 2 hours slow: the player uses the controller\'s time', sk)
    now = pg.evaluate("() => serverNow().getTime()"); ok(abs(now - time.time() * 1000) < 3000, 'its clock widget and schedules see the right time', now - time.time() * 1000)
    # Android (or the PC) sets the box's own clock right: the jump is noticed and the time read again.
    pg.clock.set_system_time(time.time()); pg.wait_for_timeout(34000)
    now = pg.evaluate("() => serverNow().getTime()"); ok(abs(now - time.time() * 1000) < 3000, 'when the box\'s clock is set right, the player notices the jump and follows the right time again', now - time.time() * 1000)
    log = pg.evaluate("() => PLOG.map(x => x.m || x.text || JSON.stringify(x)).join('\\n')"); ok('clock is' in log and 'jumped' in log, 'the player log says so', log[-400:])
    pctx.close()

    ctx = b.new_context(viewport={'width': 1400, 'height': 900}); cp = ctx.new_page()
    cp.goto(B + '/'); cp.evaluate("() => fetch('/api/login',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({username:'admin',password:'admin'})})")
    cp.reload(); cp.wait_for_timeout(1500); cp.evaluate("() => location.hash='signage'"); cp.wait_for_timeout(2000)
    val = 'playlist:' + p1['id']
    cp.locator('[data-dgdef]').select_option(val); cp.wait_for_timeout(400)
    ok(cp.locator('.askmask').count() == 1 and 'Menu' in cp.inner_text('.askmask'), 'changing what every screen plays asks first, naming the content')
    cp.locator('.askmask [data-no]').click(); cp.wait_for_timeout(400)
    s, d = r('GET', '/api/ds'); ok(cp.evaluate("() => document.querySelector('[data-dgdef]').value") == '' and not d.get('def'), 'Cancel: nothing changes and the list goes back', d.get('def'))
    cp.locator('[data-dgdef]').select_option(val); cp.wait_for_timeout(300); cp.locator('.askmask [data-yes]').click(); cp.wait_for_timeout(900)
    s, d = r('GET', '/api/ds'); ok(d.get('def') == val, 'Change: saved', d.get('def'))
    ok(cp.locator('.undotoast').count() == 1, 'an Undo toast for 10 seconds')
    cp.locator('.undotoast button').click(); cp.wait_for_timeout(900)
    s, d = r('GET', '/api/ds'); ok(not d.get('def'), 'Undo puts it back', d.get('def'))
    cp.evaluate("() => localStorage.setItem('hsLiveAsk','0')"); cp.wait_for_timeout(1200)
    cp.locator('[data-dgdef]').select_option(val); cp.wait_for_timeout(900)
    s, d = r('GET', '/api/ds'); ok(cp.locator('.askmask').count() == 0 and d.get('def') == val, 'with "Ask before changing" off, it changes straight away')
    cp.evaluate("() => localStorage.removeItem('hsLiveAsk')")
    # Add a screen: tidy address, outside click, Esc, typed text asks.
    cp.evaluate("() => document.querySelector('[data-dg=pair]').click()"); cp.wait_for_timeout(600)
    w = cp.evaluate("() => { const a = document.querySelector('.dgaddrv'); return [a.scrollWidth, a.clientWidth, getComputedStyle(a).fontSize] }")
    ok(w[0] <= w[1] + 1 and w[2] == '16px', 'the server address is normal size and fits its box', w)
    cp.mouse.click(5, 5); cp.wait_for_timeout(300); ok(cp.locator('#pcC').count() == 0, 'a click outside the box closes it')
    cp.evaluate("() => document.querySelector('[data-dg=pair]').click()"); cp.wait_for_timeout(500); cp.keyboard.press('Escape'); cp.wait_for_timeout(300)
    ok(cp.locator('#pcC').count() == 0, 'Esc closes it')
    cp.evaluate("() => document.querySelector('[data-dg=pair]').click()"); cp.wait_for_timeout(500); cp.fill('#pcN', 'Lobby'); cp.mouse.click(5, 5); cp.wait_for_timeout(300)
    ok(cp.locator('.askmask').count() == 1 and cp.locator('#pcC').count() == 1, 'after typing, a click outside asks "Close without saving?"')
    cp.locator('.askmask [data-no]').click(); cp.wait_for_timeout(200); ok(cp.input_value('#pcN') == 'Lobby', 'Keep editing keeps what was typed')
    cp.keyboard.press('Escape'); cp.wait_for_timeout(300); cp.locator('.askmask [data-yes]').click(); cp.wait_for_timeout(300); ok(cp.locator('#pcC').count() == 0, 'Close closes it')
    cp.evaluate("() => document.querySelector('[data-dg=pair]').click()"); cp.wait_for_timeout(500); cp.select_option('#pcPf', 'linux'); cp.mouse.click(5, 5); cp.wait_for_timeout(300)
    ok(cp.locator('#pcC').count() == 0, 'choosing the kind of screen alone does not count as typing')
    # Remove a screen: the console's own question, in red.
    cp.evaluate(f"() => document.querySelector('[data-dg=rm][data-id=\"{pl['id']}\"]').click()"); cp.wait_for_timeout(400)
    ok(cp.locator('.askmask .btn.bad').count() == 1, 'Remove asks in the console\'s own box, with a red Remove button')
    cp.locator('.askmask [data-no]').click(); cp.wait_for_timeout(300)
    s, d = r('GET', '/api/ds'); ok(any(x['id'] == pl['id'] for x in d['players']), 'Cancel keeps the screen')
    # System: the clock card and the setting.
    cp.evaluate("() => location.hash='system'"); cp.wait_for_timeout(2000)
    ok(cp.locator('#clockCard dl').count() == 1 and 'pool.ntp.org' in cp.inner_text('#clockCard'), 'System shows the clock card')
    ok(cp.locator('#liveAsk').is_checked(), 'System has "Ask before changing what screens show", on')
    # Chinese menus.
    cp.evaluate("() => localStorage.setItem('wp-lang','zh')"); cp.reload(); cp.wait_for_timeout(1500); cp.evaluate("() => location.hash='signage'"); cp.wait_for_timeout(2000)
    t = cp.inner_text('body'); ok('屏幕' in t and '播放列表' in t and '计划' in t, 'the console in Chinese')
    ok(cp.evaluate("() => document.documentElement.lang") == 'zh' and cp.locator('#langSel option[value=zh]').count() == 1, 'Chinese is in the language menu')
    b.close()
print('ALL OK' if not fails else f'{fails} FAILED'); sys.exit(1 if fails else 0)
