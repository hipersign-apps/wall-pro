# 28 Dec 2026: takes the pictures of the Queue Pro user guide (console/guide/queue/) from the practice branch made by
# seed.py ("Northgate Clinic", stopped at 11:05). The staff pages are Queue Pro's own pages (/queue/, the same pages the
# console shows); the visitor pages are the real ticket kiosk, waiting-room TV, counter display and phone pages, opened
# as the connected screens. The practice notice and the "Practice" mark are hidden in the pictures. Each picture records
# where its numbered call-outs are (meta.json); a call-out that no longer finds its button fails the check.
# Usage (from capture.sh): GUIDE_PRODUCT=queue GUIDE_LANG=en python3 tools/guide/queue/capture_all.py [picture names]
import sys, os, json, urllib.request
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
sys.path.insert(0, os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'book'))
from cap import *
from shots import SCRUB, S, clip_shot, page_shot, tall_shot, close, api
K = json.load(open(os.path.join(WORK, 'queue-keys.json')))
PRACTICE = r"""() => { document.querySelectorAll('#view > .lock').forEach(e => { if (e.querySelector('[data-c=speed]')) e.remove(); });
  document.querySelectorAll('#branch option').forEach(o => { o.textContent = o.textContent.replace(/ · .*$/, ''); });
  document.querySelectorAll('#view .pl').forEach(e => { if (/^(Practice|تجريبي|练习|تدريب)/.test(e.textContent.trim())) e.remove(); }); }"""
def Q(pg): S(pg); pg.evaluate(PRACTICE)
def qgo(pg, v, wait=2200): pg.goto(B + '/queue/#' + v); pg.wait_for_timeout(wait); pg.mouse.move(2, 2)
def qshot(pg, name, sels): Q(pg); shot(pg, name, sels)
def qtall(pg, name, sels, h=1400):
    pg.set_viewport_size({'width': 1440, 'height': h}); pg.wait_for_timeout(600); Q(pg); shot(pg, name, sels); pg.set_viewport_size({'width': 1440, 'height': 900})
def dlg_shot(pg, name, sels):
    Q(pg); pg.add_style_tag(content='dialog::backdrop{background:#eef1f8!important}'); pg.wait_for_timeout(200)
    h = pg.evaluate("() => document.querySelector('#dlg')?.scrollHeight || 0")
    if h + 120 > pg.viewport_size['height']: pg.set_viewport_size({'width': 1440, 'height': int(h + 200)}); pg.wait_for_timeout(500)
    clip_shot(pg, name, pg.locator('#dlg'), sels, pad=16)
def anon(m, p, b=None, h=None):
    q = urllib.request.Request(B + p, data=json.dumps(b).encode() if b is not None else None, method=m, headers={'Content-Type': 'application/json', **(h or {})})
    try: return json.loads(urllib.request.urlopen(q).read() or b'null')
    except Exception as e: print('anon', p, e); return None
only = sys.argv[1:]
def want(n): return not only or n in only
SEC = lambda has: f'#view section.c:has({has})'
with sync_playwright() as p:
    b, pg = start(p)
    pg.evaluate("() => localStorage.setItem('wp.product', 'queue')"); pg.reload(); pg.wait_for_timeout(1500)
    if want('signin'):
        ctx = b.new_context(viewport={'width': 1440, 'height': 900}); q = ctx.new_page()
        q.goto(B + '/'); q.evaluate(f"() => localStorage.setItem('wp-lang','{LANG}')"); q.reload(); q.wait_for_timeout(1500)
        S(q); clip_shot(q, 'signin', q.locator('#loginForm'), [('User', '#lu'), ('Password', '#lp'), ('Sign in', '#lbtn'), ('Forgot password?', '#forgotLink')], pad=40); ctx.close()
    if want('console'):
        go(pg, 'queue', 4000)
        try: pg.frame_locator('iframe.qpro').locator('body').evaluate(PRACTICE.replace('() =>', '(x) =>'))
        except Exception as e: print('frame', e)
        page_shot(pg, 'console', [('Product switcher', '.prodsw'), ('Status', '#stats'), ('Help', '#helpBtn'), ('Search', '#gsBtn'), ('Language', '#langSel'), ('Your account', '.userchip'), ('Main menu', '#nav'), ('Queue Pro', '#view iframe.qpro')])
    # ---- the visitors' screens, in this language (first, so the Screens page shows them online) ----
    devs = json.loads(api(pg, 'GET', '/api/queue/devices') or '[]'); devs = devs if isinstance(devs, list) else devs.get('devices', [])
    for d in devs:
        try: api(pg, 'PUT', '/api/queue/devices/' + d['id'], {'name': d.get('name'), 'branch': d.get('branch'), 'lang': LANG})
        except Exception as e: print('dev lang', e)
    def screen(name, url, w, h, sels, scale=1, wait=4000, pre=None):
        ctx = b.new_context(viewport={'width': w, 'height': h}, device_scale_factor=scale); q = ctx.new_page()
        q.goto(B + '/queue/'); q.evaluate(f"() => {{ localStorage.setItem('qp.lang','{LANG}'); localStorage.setItem('wp-lang','{LANG}'); }}")
        q.goto(B + url); q.wait_for_timeout(wait)
        if pre: pre(q)
        S(q); shot(q, name, sels); ctx.close()
    if want('kiosk') and K.get('kiosk'):
        screen('kiosk', '/queue/kiosk?k=' + K['kiosk'], 600, 1000, [('Services', '#main button >> nth=0'), ('Journeys', '#main button >> nth=5'), ('Tell us what you need, appointment', '#main button >> nth=-7'), ('Languages and access', '#main button >> nth=-5')], scale=1.4)
    if want('tv') and K.get('tv'):
        screen('tv', '/queue/tv?k=' + K['tv'], 1920, 1080, [], scale=0.5)
    if want('display') and K.get('display'):
        screen('display', '/queue/display?k=' + K['display'], 1280, 720, [], scale=0.75)
    if want('phone'):
        screen('phone', '/q/' + K['code'], 400, 860, [('Language', 'select'), ('What do you need?', 'main button >> nth=0'), ('Book an appointment', 'main button >> nth=-1')], scale=1.5)
    if want('ticket'):   # a visitor who joined in this language, so the messages are in it too
        tk = anon('POST', f"/queue/api/p/{K['code']}/join", {'s': 1, 'name': {'en': 'Sara', 'ar': 'سارة', 'zh': '莎拉'}[LANG], 'lang': LANG}) or {}
        screen('ticket', '/q/t/' + (tk.get('tok') or K.get('ticket', '')), 400, 860, [('Your number and place', 'main > *:first-child, #main > *:first-child'), ('More time or leave', 'main button >> nth=0'), ('Messages', 'main input, #main input')], scale=1.5)
    for d in devs:
        try: api(pg, 'PUT', '/api/queue/devices/' + d['id'], {'name': d.get('name'), 'branch': d.get('branch'), 'lang': 'en'})
        except Exception: pass
    if want('overview'):
        qgo(pg, 'overview'); qtall(pg, 'overview', [('Serve, Reception', '[data-a="go:counter"]'), ('Now', '#view .kp'), ('Queues', SEC('h2') + ' >> nth=0'), ('Suggestions', '[data-a="adv:0"]'),
            ('Ask about your queue', '#askq'), ('Counters', SEC('[data-a^="open:"]')), ('Open or close', '[data-a="open:0"]'), ('Branch, alert, language', '#top')], h=1350)
    if want('counter'):
        qgo(pg, 'counter')
        for i in range(8):   # a counter serving someone now (the practice staff may be between visitors)
            if pg.locator('[data-a="c:fnext"]').count(): break
            pg.select_option('select[data-c=cnt]', str(i)); pg.wait_for_timeout(900)
        qshot(pg, 'counter', [('Your counter', 'select[data-c=cnt]'), ('Who you serve', '#view .cur'), ('Finish and call next', '[data-a="c:fnext"]'), ('Hold, transfer, note', '[data-a=trans]'),
            ('Who comes next', SEC('[data-a^="nx:"]')), ('Call this one', '[data-a^="c:pick:"] >> nth=0'), ('On hold', SEC('h2') + ' >> nth=1')])
    if want('reception'):
        qgo(pg, 'reception'); qshot(pg, 'reception', [('Add a visitor', '[data-a=add]'), ('Search', '#rq'), ('A visitor', '[data-a^="tkm:"] >> nth=0'), ('People inside', SEC('[data-a^="occ:"]')), ('Appointments arriving', SEC('[data-a^="chk:"]'))])
    if want('add-visitor'):
        qgo(pg, 'reception'); pg.click('[data-a=add]'); pg.wait_for_timeout(800)
        dlg_shot(pg, 'add-visitor', [('Service or journey', '#dlg select >> nth=0'), ('Priority', '#dlg select >> nth=1'), ('Name and phone', '#dlg input >> nth=0'), ('Give the ticket', '#dlg button.p >> nth=-1')])
        pg.keyboard.press('Escape'); pg.wait_for_timeout(300)
    if want('appointments'):
        qgo(pg, 'appointments')
        n = pg.locator('#view .hd select option').count()
        for i in range(n):   # a service with bookings still to come today
            if pg.locator('[data-a^="apc:"]').count(): break
            v = pg.locator('#view .hd select option').nth(i).get_attribute('value'); pg.select_option('#view .hd select', v); pg.wait_for_timeout(900)
        qshot(pg, 'appointments', [('Service and day', '#view .hd select'), ('Free times', SEC('[data-a^="slot:"]')), ('A free time', '[data-a^="slot:"] >> nth=4'), ('Booked', SEC('[data-a^="apc:"]')), ('Cancel', '[data-a^="apc:"] >> nth=0')])
    if want('rules'):
        qgo(pg, 'rules'); qtall(pg, 'rules', [('Smart order on', '[data-a="st:smart"]'), ('Priority points', '#rg_vip'), ('Waiting target', '#rg_sla'), ('Fair to the longest waiting', '#rg_fair'), ('Standard rules', '[data-a=rdef]'), ('Order right now', '#view section.c >> nth=-1')], h=1100)
    if want('journeys'):
        qgo(pg, 'journeys'); qshot(pg, 'journeys', [('New journey', '[data-a=jnew]'), ('A journey', SEC('[data-a^="jren:"]') + ' >> nth=0'), ('A step', '[data-a="jrem:0:1"]'), ('Add a step', SEC('[data-a^="jren:"]') + ' >> nth=0 >> select'), ('Rename, delete', '[data-a="jren:0"]')])
    if want('planner'):
        qgo(pg, 'planner'); qshot(pg, 'planner', [('Visitors in each half hour', SEC('h2') + ' >> nth=0'), ('Counters needed', '#view section.c h3 >> nth=0'), ('What if?', '#wi_c'), ('The result', '#wout')])
    if want('reports'):
        qgo(pg, 'reports'); qtall(pg, 'reports', [('Refresh and export', '[data-a="rep:0"]'), ('Totals', '#view .kp'), ('Wait by time of arrival', SEC('h2') + ' >> nth=0'), ('Visitors by hour', SEC('h2') + ' >> nth=1'), ('Services', SEC('table') + ' >> nth=0'), ('Staff', SEC('table') + ' >> nth=1'), ('How visitors joined, ratings', SEC('h2') + ' >> nth=4')], h=1450)
    if want('branches'):
        qgo(pg, 'branches'); qshot(pg, 'branches', [('Add a branch', '[data-a=bnew]'), ('A branch', SEC('[data-a^="bgo:"]')), ('Open', '[data-a^="bgo:"]')])
    if want('screens'):
        qgo(pg, 'screens'); qtall(pg, 'screens', [('Add a screen or device', '[data-a=dadd]'), ('Connected', SEC('[data-a^="dedit:"]')), ('Change', '[data-a^="dedit:"] >> nth=0'), ('To connect a screen', '#view section.c h3 >> nth=0'),
            ('QR code for your door', SEC('[data-a^="copy:"]')), ('Pictures and messages on the TV', SEC('[data-a=madd]'))], h=1150)
    if want('add-device'):
        qgo(pg, 'screens'); pg.click('[data-a=dadd]'); pg.wait_for_timeout(800)
        dlg_shot(pg, 'add-device', [('What it is', '#dt'), ('Name', '#dn'), ('Code on the screen', '#dcode'), ('Add', '#dlg button.p >> nth=-1')])
        pg.keyboard.press('Escape'); pg.wait_for_timeout(300)
    if want('messages'):
        qgo(pg, 'messages'); qtall(pg, 'messages', [('SMS', SEC('[data-a="sd:smsOn"]')), ('WhatsApp', SEC('[data-a="sd:waOn"]')), ('E-mail', SEC('[data-a="sd:mailOn"]')), ('Who may work where', SEC('h2') + ' >> nth=3'), ('Words of the messages', SEC('h2') + ' >> nth=4')], h=1600)
    if want('setup'):
        qgo(pg, 'setup'); qtall(pg, 'setup', [('Start the day again', '[data-a=reset]'), ('Branch', '#bn0'), ('What a counter is called', '#bp0'), ('Services', SEC('[data-a=svadd]')), ('Change a service', '[data-a="sved:0"]'), ('Who can serve what', SEC('[data-a=cnadd]')), ('A counter\'s services', '[data-a="sk:0:0"]')], h=1500)
    if want('users') or want('licence'): pg.goto(B + '/#queue'); pg.evaluate("() => localStorage.setItem('wp.product', 'queue')"); pg.wait_for_timeout(2500)
    if want('users'):
        go(pg, 'users', 2500); page_shot(pg, 'users', [('Add user', '[data-act=adduser]'), ('The accounts', '#view table.stack >> nth=0'), ('Sign-in', '#secf'), ('Security', '#secx')])
    if want('licence'):
        go(pg, 'features', 2500); page_shot(pg, 'licence', [('Customer and Machine ID', '.ftmeta'), ('Queue Pro', '#view section.ftsec:has(h2:text-matches("Queue Pro$"))'), ('Print / PDF', '#ftPrint')])
    errs = [e for e in pg.errs if 'ResizeObserver' not in e]
    if errs: print('page errors:', errs[:5])
    save_meta(); b.close()
