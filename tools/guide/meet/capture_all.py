# 27 Dec 2026: takes the pictures of the Meet Pro user guide (console/guide/meet/) from the demo meeting room made by
# seed.py ("Boardroom"), with the Simulator (simulator.html) as the room screens' engine, so the camera, the laptop cable
# and the PCs have pictures without any hardware. Each picture records where its numbered call-outs are (meta.json); a
# call-out that no longer finds its button is printed as "missing" and fails the check in update-pictures.py.
# Usage (from capture.sh): GUIDE_PRODUCT=meet GUIDE_LANG=en python3 tools/guide/meet/capture_all.py [picture names]
import sys, os, json, re
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
from cap import *
SCRUB = r"""() => {
  const rep = [[/(127\.0\.0\.1|192\.0\.2\.\d+|localhost)(:8443)/g, '10.20.6.10$2'], [/(127\.0\.0\.1|192\.0\.2\.\d+)(:8096)/g, '10.20.6.10:8080'], [/(127\.0\.0\.1|192\.0\.2\.\d+)(?=[^\d:]|$)/g, '10.20.6.10'],
    [/X11; Linux x86_64 · /g, ''], [/Linux x86_64/g, ''], [/key=[A-Za-z0-9_-]{20,}/g, 'key=YOUR-API-KEY'], [/(X-Api-Key: |api_key=")[A-Za-z0-9_-]{20,}/g, '$1YOUR-API-KEY'],
    [/\b[A-Z0-9]{5}-[A-Z0-9]{5}-[A-Z0-9]{5}-[A-Z0-9]{5}\b/g, 'XXXXX-XXXXX-XXXXX-XXXXX'], [/vm · Ubuntu [0-9. ]+LTS/g, 'BOARDROOM-PC · Windows 11 IoT Enterprise LTSC'],
    [/\/tmp\/[\w-]+\/data\/recordings|\/tmp\/lg-data\/recordings/g, 'D:\\Recordings'], [/\/tmp\/[\w-]+\/data|\/tmp\/lg-data/g, 'C:\\ProgramData\\Hipersign\\WallPro'], [/Disk \//g, 'Disk C:'], [/free on \//g, 'free on C:']];
  const w = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
  for (let n; (n = w.nextNode());) { let t = n.nodeValue, o = t; for (const [a, b] of rep) t = t.replace(a, b); if (t !== o) n.nodeValue = t; }
  document.querySelectorAll('header *, .top *').forEach(e => { if (e.children.length === 0 && e.textContent.trim() === 'vm') e.style.visibility = 'hidden'; });
  document.querySelectorAll('input,code,pre').forEach(i => { if (i.value && /^[A-Za-z0-9_-]{32}$/.test(i.value)) i.value = 'YOUR-API-KEY'; });
  document.querySelectorAll('.navtrial').forEach(e => e.remove()); const tt = document.getElementById('trialtag'); if (tt) tt.hidden = true;
  document.querySelectorAll('body *').forEach(e => { if (e.children.length === 0 && (/^(Trial ·|تجريبي ·|试用 ·)/.test(e.textContent.trim()) || /trial · \d+ days left/i.test(e.textContent))) e.remove(); });
  document.querySelectorAll('#stats .stat').forEach(e => { if (/Trial|تجريبي|试用/.test(e.textContent) && e.title) e.remove(); });
}"""
def S(pg): pg.evaluate(SCRUB)
def clip_shot(pg, name, loc, sels=(), pad=14):
    bb = loc.bounding_box(); vw = pg.viewport_size['width']; vh = pg.viewport_size['height']
    clip = {'x': max(0, bb['x'] - pad), 'y': max(0, bb['y'] - pad), 'width': min(vw, bb['width'] + 2 * pad), 'height': min(vh - max(0, bb['y'] - pad), bb['height'] + 2 * pad)}
    marks = boxes(pg, sels); MISSING.update(missing(pg)); pg.screenshot(path=f'{OUT}/{name}.png', clip=clip)
    for m in marks:
        m['x'] = round((m['x'] * vw / 100 - clip['x']) / clip['width'] * 100, 2); m['y'] = round((m['y'] * vh / 100 - clip['y']) / clip['height'] * 100, 2)
        m['w'] = round(m['w'] * vw / 100 / clip['width'] * 100, 2); m['h'] = round(m['h'] * vh / 100 / clip['height'] * 100, 2)
    META[name] = {'marks': marks, 'w': round(clip['width']), 'h': round(clip['height'])}; print('shot', name, len(marks), 'marks')
class Box:
    def __init__(self, x, y, w, h): self.b = {'x': x, 'y': y, 'width': w, 'height': h}
    def bounding_box(self): return self.b
def modal_shot(pg, name, sels=(), pad=16):
    S(pg); pg.add_style_tag(content='.mask{background:#eef1f8!important;backdrop-filter:none!important}')
    pg.evaluate("() => { const m = document.querySelector('.modal'); if (m) { m.style.maxHeight = 'none'; m.style.overflow = 'visible'; } }"); pg.wait_for_timeout(200)
    h = pg.evaluate("() => { const m = document.querySelector('.modal'); return m ? m.scrollHeight : 0 }")
    if h + 120 > pg.viewport_size['height']: pg.set_viewport_size({'width': pg.viewport_size['width'], 'height': int(h + 160)}); pg.wait_for_timeout(500)
    clip_shot(pg, name, pg.locator('.modal').first, sels)
def page_shot(pg, name, sels=()): S(pg); shot(pg, name, sels)
def tall_shot(pg, name, sels=(), h=1500):   # a page longer than the window, whole
    pg.set_viewport_size({'width': 1440, 'height': h}); pg.wait_for_timeout(600); S(pg); shot(pg, name, sels); pg.set_viewport_size({'width': 1440, 'height': 900})
def close(pg):
    try:
        if pg.locator('#mcancel:visible').count(): pg.click('#mcancel', timeout=2000)
    except Exception: pass
    pg.keyboard.press('Escape'); pg.wait_for_timeout(300); pg.set_viewport_size({'width': 1440, 'height': 900})
def api(pg, m, p, b=None):
    return pg.evaluate("([m, p, b]) => fetch(p, {method: m, headers: {'Content-Type': 'application/json'}, body: b ? JSON.stringify(b) : undefined}).then(r => r.text())", [m, p, b])
def ids(pg):
    st = json.loads(api(pg, 'GET', '/api/state')); return {s['name']: s['id'] for s in st.get('sources', [])}, {l['name']: l['id'] for l in st.get('layouts', [])}
def recall(pg, name): api(pg, 'POST', '/api/recall', {'id': ids(pg)[1][name]})
def room(pg): return json.loads(api(pg, 'GET', '/api/room'))
def share(p, pg, name):   # a guest laptop sharing its screen through the real share page (Chrome's pretend screen)
    gb = p.chromium.launch(executable_path='/usr/bin/google-chrome', args=['--no-sandbox', '--ignore-certificate-errors', '--use-fake-ui-for-media-stream', '--use-fake-device-for-media-stream',
        '--auto-select-desktop-capture-source=Entire screen', '--enable-usermedia-screen-capturing'])
    q = gb.new_context(ignore_https_errors=True, viewport={'width': 1100, 'height': 800}).new_page()
    q.goto(f"https://127.0.0.1:8443/share?code={room(pg).get('code', '')}"); q.wait_for_timeout(2500)
    try: q.locator('#name, input[name=name], input[autocomplete=name]').first.fill(name)
    except Exception: pass
    q.locator('button:has-text("Share my screen")').first.click(); q.wait_for_timeout(6000)
    print('  sharing:', [x.get('name') for x in room(pg).get('presenters', [])]); return gb
SAMPLE = {'name': {'en': 'Dana (Finance)', 'ar': 'دانة (المالية)', 'zh': '王丹（财务）'}}
only = sys.argv[1:]
def want(n): return not only or n in only
with sync_playwright() as p:
    b, pg = start(p)
    pg.evaluate("() => localStorage.setItem('wp.product', 'rooms')"); pg.reload(); pg.wait_for_timeout(1500)
    sim = pg.context.new_page(); sim.goto(B + '/simulator.html#wall'); sim.wait_for_timeout(3500)   # the virtual room screens: the engine while the pictures are taken
    pg.bring_to_front()
    # a touch panel on the table, paired (the real panel page in a tablet-sized window)
    PST = os.path.join(WORK, 'panel-state.json')   # the tablet keeps its pairing between the languages' runs
    tctx = b.new_context(viewport={'width': 1280, 'height': 800}, device_scale_factor=1, storage_state=PST if os.path.exists(PST) else None); tab = tctx.new_page()
    tab.goto(B + f'/panel?lang={LANG}'); tab.evaluate(f"() => localStorage.setItem('wp-lang','{LANG}')"); tab.reload(); tab.wait_for_timeout(2500)
    m = re.search(r'((?:\d\s*){6})', tab.locator('#pairCode').inner_text() if tab.locator('#pairCode:visible').count() else '')
    if m:
        print('pair panel', api(pg, 'POST', '/api/panels', {'code': re.sub(r'\D', '', m.group(1)), 'name': 'Table panel'})[:120])
        api(pg, 'PUT', '/api/room', {'panelPin': '4321'}); tab.wait_for_timeout(4000); tctx.storage_state(path=PST)
    if want('screens'):   # the home page and PDF cover picture: the room screens, as the Simulator draws them
        recall(pg, 'Board meeting'); sim.bring_to_front(); sim.wait_for_timeout(3000)
        cv = sim.locator('#wCv'); bb = cv.bounding_box(); sim.screenshot(path=f'{OUT}/screens.png', clip=bb)
        META['screens'] = {'marks': [], 'w': round(bb['width']), 'h': round(bb['height'])}; print('shot screens'); pg.bring_to_front()
    if want('signin'):
        ctx = b.new_context(viewport={'width': 1440, 'height': 900}); q = ctx.new_page()
        q.goto(B + '/'); q.evaluate(f"() => localStorage.setItem('wp-lang','{LANG}')"); q.reload(); q.wait_for_timeout(1500)
        S(q); clip_shot(q, 'signin', q.locator('#loginForm'), [('User', '#lu'), ('Password', '#lp'), ('Sign in', '#lbtn'), ('Forgot password?', '#forgotLink')], pad=40); ctx.close()
    recall(pg, 'Board meeting')
    guest = share(p, pg, SAMPLE['name'][LANG]) if (want('room') or want('screen-control') or want('room-control') or want('console')) else None
    if want('console'):
        go(pg, 'room', 2500)
        page_shot(pg, 'console', [('Product switcher', '.prodsw'), ('Status', '#stats'), ('Help', '#helpBtn'), ('Search', '#gsBtn'), ('Language', '#langSel'), ('Your account', '.userchip'), ('Main menu', '#nav')])
    if want('room'):
        go(pg, 'room', 3000)
        page_shot(pg, 'room', [('Draw, room control, welcome screen', '#view .pghead .row'), ('Now', '#view .wpkpi >> nth=0'), ('Sharing code', '.roomcode'), ('Who is sharing', '#roomLive table'),
            ('Screen layout', '#roomLive [data-act=roomlay] >> nth=0'), ('The meeting', '#roomLive .meetbar'), ('Room screens', '#roomScr'), ('Today in this room', '#roomToday')])
    if want('room-settings'):
        go(pg, 'room/settings', 2500)
        tall_shot(pg, 'room-settings', [('Room name', '#rN'), ('Welcome message and guest Wi-Fi', '#rM'), ('Room camera', '#rC'), ('Laptop cable', '#rH'), ('Automatic and host approval', 'label:has(#rA)'),
            ('Screens on and off', 'label:has(#rS)'), ('AirPlay', 'label:has(#rAp)'), ('Miracast', 'label:has(#rMc)'), ('Drawing on the touch screen', 'label:has(#rTi)'), ('Idle switch-off', '#rZ')], h=1250)
    if want('panels'):
        go(pg, 'room/devices', 3000)
        tall_shot(pg, 'panels', [('Panels, online, controls, PIN', '#devKpi'), ('Touch panels', '#panelsT'), ('Pair a panel', '[data-act=panelpair]'), ('Settings PIN', '#pinV'), ('Room controls', '#rbT'), ('Add button', '[data-act=rbadd]')], h=1100)
    if want('panel-button'):
        go(pg, 'room/devices', 2500); pg.locator('#rbT button:has-text("' + T(pg, 'Edit') + '"), #rbT [data-act=rbedit]').first.click(); pg.wait_for_timeout(800)
        if pg.locator('.modal').count(): modal_shot(pg, 'panel-button', [('Group and label', '.modal select >> nth=0'), ('What it sends', '.modal select >> nth=1'), ('Address', '.modal input >> nth=1'), ('Test', '.modal button:has-text("' + T(pg, 'Test') + '")'), ('Save', '#mok')])
        close(pg)
    if want('calendar'):
        go(pg, 'room/calendar', 3000)
        tall_shot(pg, 'calendar', [('Now and next', '#view [data-sec=calendar] .wpkpi >> nth=1'), ('Calendar', '#calBody select >> nth=0'), ('Titles and booking', '#calBody label.ck >> nth=0'), ('Ready before, reset after', '#calBody label.ck >> nth=2'),
            ('Give back unused rooms', '#calBody select >> nth=-1'), ('Today', '#calBody .note, #calSt'), ('Extend or end', '#calBody button:has-text("' + T(pg, 'Extend 15 min') + '")')], h=1000)
    if want('ai'):
        go(pg, 'room/ai', 3500)
        tall_shot(pg, 'ai', [('Switch it on', '#aiBody label.ck >> nth=0'), ('Models', '#aiBody select >> nth=0'), ('Keep for', '#aiBody input[type=number] >> nth=0'), ('Live captions', '#aiBody h4 >> nth=0'), ('Smart room', '#aiBody h4 >> nth=1')], h=1700)
    if want('byom'):
        go(pg, 'room/byom', 2500)
        page_shot(pg, 'byom', [('Lend the room to a laptop', '#byomCard label.ck >> nth=0'), ('Camera, microphone, speakers', '#byomCard select >> nth=0'), ('Save', '#byomCard button.pri')])
    if want('idle'):
        go(pg, 'room/idle', 3000)
        tall_shot(pg, 'idle', [('Playing now', '#sgBody .note >> nth=0'), ('Play the idle screen', '#sgBody label.ck >> nth=0'), ('When', '#sgBody input[type=time] >> nth=0'), ('Share card in the corner', '#sgBody label.ck >> nth=-1'),
            ('Slides', '#sgBody table'), ('Add a slide', '#sgBody button:has-text("' + T(pg, '+ Text') + '")'), ('Preview and Save', '#sgSave')], h=1100)
    if want('screen-control'):
        go(pg, 'rooms:wall', 3000)
        page_shot(pg, 'screen-control', [('Sources', '#srclist'), ('Layout tabs', '#tabs'), ('Tools', '#tools [data-act=quickl]'), ('Live', 'label.sw:has(#live)'), ('The room screens', '#vw'), ('Layout settings', '#props')])
    if want('sources'):
        go(pg, 'rooms:sources', 3500)
        page_shot(pg, 'sources', [('Add a source', '#view [data-act=addsrcm]'), ('Filters', '#view [data-srcst=all]'), ('Search and folders', '#sq'), ('A source', '#stb tr:has([data-act=editsrc]) >> nth=0')])
    if want('layouts'):
        go(pg, 'rooms:layouts', 3000)
        page_shot(pg, 'layouts', [('New layout', '#view [data-act=newlay]'), ('Folders and filters', '#lfold'), ('A layout', '#view article.card >> nth=0'), ('Recall to wall', '#view article.card >> nth=1 >> [data-act=recall]')])
    if want('displays'):
        go(pg, 'rooms:displays', 3000)
        tall_shot(pg, 'displays', [('Screens and their size', '#dN'), ('Outputs', '#dprev'), ('Apply', '#dform button.pri'), ('Screen power', '#view h3:has-text("' + T(pg, 'Screen power') + '"), #view h2:has-text("' + T(pg, 'Screen power') + '")')], h=1500)
    if want('audio'):
        go(pg, 'rooms:audio', 2500)
        page_shot(pg, 'audio', [('Room output', '#vol'), ('Sound from windows', '#view .panel.card >> nth=1')])
    if want('recordings'):
        go(pg, 'rooms:recordings', 2500)
        page_shot(pg, 'recordings', [('Record…', '#recNewB'), ('Recording now, saved, space', '#recKpi'), ('The recordings', '#view table.stack'), ('Where and how', '#rsD')])
    # the pages guests and the room use
    if want('welcome') or want('idle-screen'):   # the room screen's own page, as the console's Preview shows it (1920 x 1080, at half size)
        ctx = b.new_context(viewport={'width': 1920, 'height': 1080}, device_scale_factor=0.5); q = ctx.new_page()
        q.goto(B + '/'); q.evaluate("pw => fetch('/api/login',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({username:'admin',password:pw})})", PW)
        q.evaluate(f"() => localStorage.setItem('wp-lang','{LANG}')")
        def plain(route):   # the welcome screen itself: the same answer without the idle screen's part
            rsp = route.fetch(); j = rsp.json(); j.pop('signage', None); route.fulfill(response=rsp, json=j)
        for nm in ('welcome', 'idle-screen'):
            if not want(nm): continue
            if nm == 'welcome': q.route('**/api/room/signage/preview', plain)
            else: q.unroute('**/api/room/signage/preview')
            q.goto(B + '/room-welcome.html?preview=1'); q.wait_for_timeout(5000); S(q); shot(q, nm, [])
        ctx.close()
    if want('share'):
        ctx = b.new_context(viewport={'width': 1100, 'height': 860}); q = ctx.new_page()
        q.goto(B + f'/share?lang={LANG}'); q.evaluate(f"() => localStorage.setItem('wp-lang','{LANG}')"); q.reload(); q.wait_for_timeout(2000)
        c = room(pg).get('code', '');
        for sel, v in [('input[inputmode=numeric], #code, input[name=code]', c), ('#name, input[name=name], input[autocomplete=name]', SAMPLE['name'][LANG])]:
            try: q.locator(sel).first.fill(v)
            except Exception: pass
        S(q); shot(q, 'share', [('Room code', 'input[inputmode=numeric], #code, input[name=code]'), ('Your name', '#name, input[name=name], input[autocomplete=name]'), ('Share my screen', 'button:has-text("' + T(q, 'Share my screen') + '") >> nth=0'),
            ('Photos or videos', 'button:has-text("' + T(q, 'Photos or videos') + '"), label:has-text("' + T(q, 'Photos or videos') + '")')]); ctx.close()
    if want('room-control'):
        ctx = b.new_context(viewport={'width': 1280, 'height': 800}); q = ctx.new_page()
        q.goto(B + '/'); q.evaluate("pw => fetch('/api/login',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({username:'admin',password:pw})})", PW)
        q.evaluate(f"() => localStorage.setItem('wp-lang','{LANG}')"); q.goto(B + '/room'); q.wait_for_timeout(3000)
        S(q); shot(q, 'room-control', [('Code and New code', 'button:has-text("' + T(q, 'New code') + '")'), ('Screen layout', 'h2:has-text("' + T(q, 'Screen layout') + '"), h3:has-text("' + T(q, 'Screen layout') + '")'),
            ('Presenters', 'h2:has-text("' + T(q, 'Presenters') + '"), h3:has-text("' + T(q, 'Presenters') + '")'), ('Sound', 'h2:has-text("' + T(q, 'Sound') + '"), h3:has-text("' + T(q, 'Sound') + '")'), ('End meeting', 'button:has-text("' + T(q, 'End meeting') + '")')]); ctx.close()
    if want('panel'):
        tab.reload(); tab.wait_for_timeout(3500); tab.mouse.click(640, 400); tab.wait_for_timeout(1500)
        S(tab); shot(tab, 'panel', [('Menu', '#nav'), ('Share to this room', '#qr'), ('Room booking', 'text=' + T(tab, 'Room booking')), ('Meeting buttons', '#qStart, #qEnd'), ('Quick controls', 'text=' + T(tab, 'Quick controls')), ('Settings', '#gear')])
    if want('draw'):
        ctx = b.new_context(viewport={'width': 1280, 'height': 800}); q = ctx.new_page()
        q.goto(B + '/'); q.evaluate("pw => fetch('/api/login',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({username:'admin',password:pw})})", PW)
        q.evaluate(f"() => localStorage.setItem('wp-lang','{LANG}')"); q.goto(B + '/draw?host=1'); q.wait_for_timeout(3000)
        S(q); shot(q, 'draw', [('Pages', '#pg'), ('Whiteboard', '#boardBtn'), ('Only host', '#lockBtn'), ('Save', '#saveBtn'), ('Tools', '#tools'), ('Colours and widths', '#colors'), ('Undo and clear', '#undo')]); ctx.close()
    if want('connect'):
        ctx = b.new_context(viewport={'width': 1100, 'height': 860}); q = ctx.new_page()
        q.goto(B + f'/connect?lang={LANG}'); q.evaluate(f"() => localStorage.setItem('wp-lang','{LANG}')"); q.reload(); q.wait_for_timeout(2500)
        S(q); shot(q, 'connect', [('Your name', '#name'), ('Room code', '#code'), ('Connect', '#go')]); ctx.close()
    if guest: guest.close(); api(pg, 'POST', '/api/room/end'); recall(pg, 'Board meeting')
    # settings pages (shared with the other products)
    if want('users'):
        go(pg, 'users', 2500); page_shot(pg, 'users', [('Add user', '[data-act=adduser]'), ('The accounts', '#view table.stack >> nth=0'), ('Sign-in', '#secf'), ('Security', '#secx')])
    if want('licence'):
        go(pg, 'features', 2500); page_shot(pg, 'licence', [('Customer and Machine ID', '.ftmeta'), ('Meet Pro', '#view section.ftsec >> nth=0'), ('Print / PDF', '#ftPrint')])
    if want('eventlog'):
        go(pg, 'logs', 2500); page_shot(pg, 'eventlog', [('Download CSV', '#view button:has-text("Download CSV")'), ('Categories', '#lc'), ('The events', '#lb')])
    if want('system'):
        go(pg, 'system', 3500); page_shot(pg, 'system', [('Room screens engine', '#engineCard'), ('Health', '#hwCard'), ('Updates', '#updCard'), ('Language and licence', '#langCard')])
    if want('api'):
        go(pg, 'api', 2500); page_shot(pg, 'api', [('The command console', '#view .term, #term, #cmdf'), ('Ready-made commands', '#view button:has-text("Run here") >> nth=0'), ('Developer kit', '#view a:has-text("API reference")')])
    errs = [e for e in pg.errs if 'ResizeObserver' not in e]
    if errs: print('page errors:', errs[:5])
    save_meta(); b.close()
