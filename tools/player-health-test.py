# 19 Dec 2026 (Adipoly: both Android screens went offline for hours with the network and power fine; one black, one
# playing; "exit and connect again" fixed them). The cause in their logs: the fresh start for memory (18 Dec) reloaded
# the page about 200 times in 50 s (just after a reload the memory still read over 600 MB), and the page that came out
# of it hung. This checks the player keeps itself right:
#  - memory reading over 600 MB from the start: no fresh start in the first 20 minutes, then one, then none for 30 min;
#  - a report to the controller with no answer gives up after 20 s and the screen reports (online) again;
#  - no answer from the controller for 3 minutes while the box reaches it: a new page engine (the Android app's
#    freshPage), at most every 10 minutes; while the box does not reach it either: keeps playing, says so once;
#  - stored media that never answer: the player still starts and plays (from the server);
#  - the same log line again is counted, not repeated; the page tells the app it is alive every 15 s.
# On a fresh server (admin/admin) at http://127.0.0.1:8096.
import json, sys, time, urllib.request, http.cookiejar
from playwright.sync_api import sync_playwright
B = 'http://127.0.0.1:8096'; fails = 0
def ok(c, what, extra=''):
    global fails
    print(("ok   " if c else "FAIL ") + what + ("" if c else f"  {extra}")); fails += 0 if c else 1
cj = http.cookiejar.CookieJar(); O = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(cj))
def r(m, p, b=None, jar=True):
    q = urllib.request.Request(B + p, data=json.dumps(b).encode() if b is not None else None, method=m, headers={'Content-Type': 'application/json'})
    try: x = (O if jar else urllib.request.build_opener()).open(q); t = x.read(); return x.status, json.loads(t) if t else None
    except urllib.error.HTTPError as e: return e.code, e.read().decode()[:300]
r('POST', '/api/login', {'username': 'admin', 'password': 'admin'})
s, pl = r('PUT', '/api/ds/playlists', {'name': 'Menu', 'items': [{'kind': 'text', 'title': 'Biryani', 'secs': 5}, {'kind': 'text', 'title': 'Juice', 'secs': 5}]})
r('PUT', '/api/ds/default', {'content': 'playlist:' + pl['id']})
def screen(name):
    s, pr = r('POST', '/signage/api/pair', {}, jar=False); s, pp = r('POST', '/api/ds/players/pair', {'code': pr['code'], 'name': name})
    s, k = r('GET', f"/signage/api/pair/{pr['id']}", jar=False); return pp['id'], k['key']
online = lambda pid: next(p for p in r('GET', '/api/ds')[1]['players'] if p['id'] == pid)['online']
# A stand-in for the Android app (window.HipersignPlayer): counts alive(), answers probe() as told, freshPage() reloads.
FAKE_APP = """(() => { const st = k => +(localStorage.getItem('t.' + k) || 0), inc = k => localStorage.setItem('t.' + k, st(k) + 1);
  window.HipersignPlayer = { info: () => JSON.stringify({ app: 'test' }), alive: () => inc('alive'), probe: () => localStorage.getItem('t.reach') === '1',
    freshPage: why => { inc('fresh'); localStorage.setItem('t.why', why); location.reload(); }, takeLog: () => '[]', setWatchdog() { }, usbTrust() { }, paired() { } }; })();"""
HEAP = "Object.defineProperty(performance, 'memory', { configurable: true, get: () => ({ usedJSHeapSize: 700 * 1048576, totalJSHeapSize: 800 * 1048576, jsHeapSizeLimit: 2e9 }) });"
log = lambda pg: pg.evaluate("() => PLOG.join('\\n')")
cnt = lambda pg, k: pg.evaluate(f"() => +(localStorage.getItem('t.{k}') || 0)")

with sync_playwright() as p:
    b = p.chromium.launch(executable_path='/usr/bin/google-chrome', args=['--no-sandbox'])
    # 1. The loop of 19 Dec: memory reads over 600 MB at once.
    pid, key = screen('Office Android 1'); ctx = b.new_context(viewport={'width': 960, 'height': 540}); ctx.add_init_script(FAKE_APP); pg = ctx.new_page()
    pg.clock.install(time=time.time()); pg.add_init_script(HEAP)
    pg.goto(B + '/signage'); pg.evaluate(f"localStorage.setItem('hsds.key', {json.dumps(key)})"); pg.reload(); pg.wait_for_timeout(4000)
    pg.clock.run_for(60_000); pg.wait_for_timeout(500)
    ok(cnt(pg, 'fresh') == 0 and 'Player started' in log(pg), 'memory over 600 MB from the start: no fresh start in the first minutes (the 19 Dec loop)', [cnt(pg, 'fresh'), log(pg)[-300:]])
    ok(online(pid), 'the screen reports: online')
    ok(cnt(pg, 'alive') >= 3, 'the page tells the app it is alive every 15 s', cnt(pg, 'alive'))
    pg.clock.run_for(20 * 60_000); pg.wait_for_timeout(1500)
    ok(cnt(pg, 'fresh') == 1 and 'memory over' in pg.evaluate("() => localStorage.getItem('t.why')"), 'after 20 minutes: one fresh start, in a new page engine (the app\'s freshPage)', [cnt(pg, 'fresh'), pg.evaluate("() => localStorage.getItem('t.why')")])
    pg.wait_for_timeout(4000); pg.clock.run_for(25 * 60_000); pg.wait_for_timeout(1500)
    ok(cnt(pg, 'fresh') == 1, 'the new page (memory still reading high) does not start again within 30 minutes', cnt(pg, 'fresh'))
    ok(online(pid), 'and keeps reporting')
    ctx.close()

    # 2. A report with no answer; 3. the page's connection stuck while the box reaches the controller.
    pid, key = screen('Office Android 2'); ctx = b.new_context(viewport={'width': 960, 'height': 540}); ctx.add_init_script(FAKE_APP); pg = ctx.new_page()
    pg.clock.install(time=time.time())
    pg.goto(B + '/signage'); pg.evaluate(f"localStorage.setItem('hsds.key', {json.dumps(key)})"); pg.reload(); pg.wait_for_timeout(4000)
    held = []
    pg.route('**/signage/api/report**', lambda route: held.append(route))   # never answered
    pg.clock.run_for(100_000); pg.wait_for_timeout(800)
    ok(pg.evaluate("() => /not reachable.*abort/.test(lastError)"), 'a report with no answer gives up after 20 s (it used to wait for ever: offline for hours)', pg.evaluate("() => [reportBusy, lastError]"))
    pg.unroute('**/signage/api/report**'); pg.clock.run_for(35_000); pg.wait_for_timeout(1500)
    ok(online(pid), 'and the next report goes: online again')
    # Every request to the controller hangs; the box itself does not reach it (network down): keep playing.
    pg.route('**/signage/api/**', lambda route: held.append(route))
    pg.clock.run_for(4 * 60_000); pg.wait_for_timeout(800)
    ok(cnt(pg, 'fresh') == 0 and 'Controller not reachable since' in log(pg), 'the box cannot reach the controller either: no restart, it says it plays from storage', [cnt(pg, 'fresh'), log(pg)[-300:]])
    ok(pg.evaluate("() => !!document.querySelector('#stage') && document.body.innerText.includes('Biryani') || document.body.innerText.includes('Juice')"), 'and keeps playing')
    # The box reaches it (the native check gets through): the page's own connection is stuck: a new page engine.
    pg.evaluate("() => localStorage.setItem('t.reach', '1')"); pg.clock.run_for(30_000); pg.wait_for_timeout(1500)
    ok(cnt(pg, 'fresh') == 1 and 'connection was stuck' in pg.evaluate("() => localStorage.getItem('t.why')"), 'the box reaches the controller but the page cannot: started again in a new page engine', [cnt(pg, 'fresh'), pg.evaluate("() => localStorage.getItem('t.why')")])
    pg.wait_for_timeout(3000); pg.clock.run_for(5 * 60_000); pg.wait_for_timeout(800)
    ok(cnt(pg, 'fresh') == 1, 'still stuck: not again within 10 minutes (no loop)', cnt(pg, 'fresh'))
    pg.unroute('**/signage/api/**'); pg.clock.run_for(60_000); pg.wait_for_timeout(2000)
    ok(online(pid), 'the controller answers again: online')
    ctx.close()

    # 4. Stored media that never answer: the player still starts.
    pid, key = screen('Hall'); ctx = b.new_context(viewport={'width': 960, 'height': 540})
    ctx.add_init_script("indexedDB.open = () => ({});"); pg = ctx.new_page()
    pg.goto(B + '/signage'); pg.evaluate(f"localStorage.setItem('hsds.key', {json.dumps(key)})"); pg.reload(); pg.wait_for_timeout(22000)
    ok('Player started' in log(pg) and 'Stored media did not answer' in log(pg), 'the media store never answers: the player starts anyway (after 15 s) and says so', log(pg)[-300:])
    ok(online(pid), 'and reports: online')
    # 5. The same line again is counted on one line.
    n0 = pg.evaluate("() => PLOG.length"); pg.evaluate("() => { for (let i = 0; i < 5; i++) plog('Same thing'); }")
    ok(pg.evaluate("() => PLOG.length") == n0 + 1 and pg.evaluate("() => PLOG[PLOG.length - 1]").endswith('Same thing (×5)'), 'the same log line five times is one line "(×5)"', pg.evaluate("() => PLOG.slice(-2)"))
    ctx.close(); b.close()

# The controller writes down when a screen was out of touch (needs the server running over 5 minutes; checked in CI's
# long run only when WALLPRO_DSWATCH_FAST is set).
print('ALL OK' if not fails else f'{fails} FAILED'); sys.exit(1 if fails else 0)
