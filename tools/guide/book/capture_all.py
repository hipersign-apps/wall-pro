# 27 Dec 2026: takes the pictures of the Book Pro user guide (console/guide/book/) from the demo site made by seed.py
# (five rooms at "Northgate HQ" with four paired door panels). The door panel pictures are the real door page (/door)
# opened as each paired panel, in a 10-inch panel's window (1280 x 800). Each picture records where its numbered
# call-outs are (meta.json); a call-out that no longer finds its button is printed as "missing" and fails the check.
# Usage (from capture.sh): GUIDE_PRODUCT=book GUIDE_LANG=en python3 tools/guide/book/capture_all.py [picture names]
import sys, os, json
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cap import *
from shots import SCRUB, S, clip_shot, modal_shot, page_shot, tall_shot, close, api
KEYS = json.load(open(os.path.join(WORK, 'door-keys.json')))
def panel_hello():   # the door pages opened in a browser report "Chrome"; the pictures show the panels as the seed made them
    import urllib.request
    for k in KEYS.values():
        q = urllib.request.Request(B + '/api/door/hello', data=json.dumps({'app': 'Book Pro Panel 1.3', 'device': 'Hipersign 10" PoE panel', 'os': 'Android 11', 'led': 'LED bar'}).encode(),
            method='POST', headers={'Content-Type': 'application/json', 'X-Panel-Key': k['key']})
        try: urllib.request.urlopen(q).read()
        except Exception as e: print('hello', e)
panel_hello()
DOOR_LANG = {'en': 'English', 'ar': 'Arabic', 'zh': 'Chinese'}
only = sys.argv[1:]
def want(n): return not only or n in only
def door(b, room, w=1280, h=800):
    ctx = b.new_context(viewport={'width': w, 'height': h}, device_scale_factor=1); q = ctx.new_page()
    q.goto(B + '/door'); q.evaluate("k => { localStorage.setItem('rb.key', k); }", KEYS[room]['key']); q.reload(); q.wait_for_timeout(3500)
    return ctx, q
with sync_playwright() as p:
    b, pg = start(p)
    pg.evaluate("() => localStorage.setItem('wp.product', 'booking')"); pg.reload(); pg.wait_for_timeout(1500)
    if want('signin'):
        ctx = b.new_context(viewport={'width': 1440, 'height': 900}); q = ctx.new_page()
        q.goto(B + '/'); q.evaluate(f"() => localStorage.setItem('wp-lang','{LANG}')"); q.reload(); q.wait_for_timeout(1500)
        S(q); clip_shot(q, 'signin', q.locator('#loginForm'), [('User', '#lu'), ('Password', '#lp'), ('Sign in', '#lbtn'), ('Forgot password?', '#forgotLink')], pad=40); ctx.close()
    if want('console'):
        go(pg, 'booking', 3000)
        page_shot(pg, 'console', [('Product switcher', '.prodsw'), ('Status', '#stats'), ('Help', '#helpBtn'), ('Search', '#gsBtn'), ('Language', '#langSel'), ('Your account', '.userchip'), ('Main menu', '#nav')])
    if want('rooms'):
        go(pg, 'booking', 3500)
        tall_shot(pg, 'rooms', [('Pair a door panel, Add a room', '#view .pghead .row'), ('Rooms, free, in use, panels online', '#rbBody .wpkpis, #rbBody .kpis'), ('Today and next hours', '.rbday'),
            ('The rooms', '#rbBody table.stack >> nth=0'), ('Room buttons', '#rbBody table.stack >> nth=0 >> tr >> nth=1 >> td.acts'), ('Door panels', '#rbBody table.stack >> nth=1'), ('Setting up a door panel', '#rbBody .sec >> nth=1')], h=1750)
    if want('dayview'):
        go(pg, 'booking', 3500); S(pg); clip_shot(pg, 'dayview', pg.locator('.rbday'), [('Hours', '.rbdhours'), ('A room and its calendar', '.rbdname >> nth=0'), ('A meeting', '.rbdm >> nth=0'), ('Now', '.rbdnow >> nth=0'), ('Free time', '.rbdname:has-text("Quiet room") + .rbdlane')])
    if want('book-drag'):
        go(pg, 'booking', 3500)
        lane = pg.locator('.rbdname:has-text("Quiet room") + .rbdlane'); bb = lane.bounding_box()
        x0 = bb['x'] + bb['width'] * 0.62; pg.mouse.move(x0, bb['y'] + bb['height'] / 2); pg.mouse.down(); pg.mouse.move(x0 + 40, bb['y'] + bb['height'] / 2, steps=6); pg.mouse.move(x0 + bb['width'] * 0.08, bb['y'] + bb['height'] / 2, steps=6); pg.mouse.up(); pg.wait_for_timeout(800)
        if pg.locator('.modal').count():
            pg.fill('#rbkT', {'en': 'Team stand-up', 'ar': 'اجتماع الفريق اليومي', 'zh': '团队站会'}[LANG]); modal_shot(pg, 'book-drag', [('Time', '.modal p.muted'), ('Title', '#rbkT'), ('Book', '#mok')])
        close(pg)
    if want('room-form'):
        go(pg, 'booking', 3000); pg.locator('#rbBody tr:has-text("Boardroom") [data-rb=edit]').first.click(); pg.wait_for_timeout(800)
        modal_shot(pg, 'room-form', [('Name and seats', '#rN'), ('Site and floor', '#rS'), ('Equipment', '.modal [data-eq] >> nth=0'), ('Calendar', '#rSrc'), ('Titles', 'label:has(#rT)'), ('Book at the door', 'label:has(#rB)'), ('Check-in', '#rCi')])
        close(pg)
    if want('pair'):
        go(pg, 'booking', 3000); pg.click('[data-rb=pair]'); pg.wait_for_timeout(700); pg.fill('#pC', '482 913')
        modal_shot(pg, 'pair', [('Code on the panel', '#pC'), ('Room', '#pR'), ('Panel name', '#pN'), ('Pair', '#mok')]); close(pg)
    if want('panel-edit'):
        go(pg, 'booking', 3000); pg.locator('#rbBody tr:has-text("Training room door") [data-rb=pedit]').click(); pg.wait_for_timeout(1200)
        modal_shot(pg, 'panel-edit', [('Name and room', '#qN'), ('Shows', '#qD'), ('Signage side and size', '#qS'), ('Mounted', '#qO'), ('LED bar', '#qL')]); close(pg)
    if want('calendars'):
        go(pg, 'booking/calendars', 3500)
        page_shot(pg, 'calendars', [('Calendar accounts', '[data-rb=accounts]'), ('Calendars in use', '#rbBody .wpkpis, #rbBody .kpis'), ('Each room\'s calendar', '#rbBody table.stack'), ('Check calendar', '#rbBody [data-rb=test] >> nth=0')])
    if want('accounts'):
        go(pg, 'booking/calendars', 3000); pg.click('[data-rb=accounts]'); pg.wait_for_timeout(800)
        modal_shot(pg, 'accounts', [('Microsoft 365', '#aT'), ('Client secret', '#aK'), ('Google Workspace', '#aG'), ('Accent colour', '#aCol'), ('Book-now lengths', '#aL')]); close(pg)
    if want('door-signage'):
        go(pg, 'booking/signage', 3000)
        page_shot(pg, 'door-signage', [('How panels show it', '#dsBody > p.muted'), ('Slides', '#dsRows'), ('Upload', 'label[for=dsUp]'), ('Add a slide', '[data-dsadd=text]'), ('Save', '#dsSave')])
    if want('media'):
        go(pg, 'booking:media', 3000)
        page_shot(pg, 'media', [('Upload', '#view .pghead .btn.pri, #view label.btn.pri'), ('The files', '#view .panel >> nth=0')])
    if want('reports'):
        go(pg, 'booking/reports', 3000)
        page_shot(pg, 'reports', [('Period', '.seg2'), ('Totals', '#rbBody .kpis'), ('Per day', '#rbBody .bars, #rbBody .panel.card'), ('Per room', '#rbBody table')])
    if want('users'):
        go(pg, 'users', 2500); page_shot(pg, 'users', [('Add user', '[data-act=adduser]'), ('The accounts', '#view table.stack >> nth=0'), ('Sign-in', '#secf'), ('Security', '#secx')])
    if want('licence'):
        go(pg, 'features', 2500); page_shot(pg, 'licence', [('Customer and Machine ID', '.ftmeta'), ('Book Pro', '#view section.ftsec:has-text("Book Pro")'), ('Print / PDF', '#ftPrint')])
    if want('eventlog'):
        go(pg, 'logs', 2500); page_shot(pg, 'eventlog', [('Download CSV', '#view button:has-text("Download CSV")'), ('Categories', '#lc'), ('The events', '#lb')])
    if want('system'):
        go(pg, 'system', 3500); page_shot(pg, 'system', [('Health', '#hwCard'), ('Updates', '#updCard'), ('Language and licence', '#langCard')])
    if want('api'):
        go(pg, 'api', 2500); page_shot(pg, 'api', [('The command console', '#view .term, #term, #cmdf'), ('Ready-made commands', '#view button:has-text("Run here") >> nth=0'), ('Developer kit', '#view a:has-text("API reference")')])
    # the door panels, in the language of this run
    api(pg, 'PUT', '/api/settings', {'lang': DOOR_LANG[LANG]})
    try:
        if want('door') or want('door-book'):
            ctx, q = door(b, 'Huddle 2')
            if want('door'): S(q); shot(q, 'door', [('Room name and clock', '#room'), ('Seats and equipment', '#meta'), ('Free or in use', '#word'), ('Until when', '#line'), ('Book now', '#acts'), ('Today', '#side')])
            if want('door-book'):
                q.click('[data-a=book]'); q.wait_for_timeout(700); S(q); shot(q, 'door-book', [('How long', '#sheet .lens'), ('Book', '#sheet [data-x=go]')])
            ctx.close()
        if want('door-busy'):
            ctx, q = door(b, 'Boardroom'); S(q); shot(q, 'door-busy', [('In use', '#word'), ('The meeting and its end', '#line'), ('Extend', '[data-a=extend]'), ('End now', '[data-a=end]'), ('The rest of today', '#agenda')]); ctx.close()
        if want('door-soon'):
            ctx, q = door(b, 'Huddle 1'); S(q); shot(q, 'door-soon', [('Starting soon', '#word'), ('Next meeting', '#line'), ('Book now or check in', '#acts')]); ctx.close()
        if want('door-split'):
            ctx, q = door(b, 'Training room'); q.wait_for_timeout(2500); S(q); shot(q, 'door-split', [('Signage', '#sign'), ('Booking view', '#status')]); ctx.close()
        if want('door-settings'):
            ctx, q = door(b, 'Huddle 1')
            for _ in range(5): q.click('#clock'); q.wait_for_timeout(120)
            q.wait_for_timeout(400); q.fill('#pinIn', '4321'); q.click('[data-x=ok]'); q.wait_for_timeout(900)
            S(q); shot(q, 'door-settings', [('Reload and unpair', '#sheet .row >> nth=0'), ('Mounted', '#sheet .orients'), ('Close', '[data-x=close]')]); ctx.close()
        if want('door-pair'):
            ctx = b.new_context(viewport={'width': 1280, 'height': 800}); q = ctx.new_page(); q.goto(B.replace('127.0.0.1', '127.0.0.2') + '/door'); q.wait_for_timeout(3000)   # another address: the seed's four pairings fill this one's pairing places
            S(q); shot(q, 'door-pair', [('The pairing code', '#code')]); ctx.close()
    finally:
        api(pg, 'PUT', '/api/settings', {'lang': 'English'})
    errs = [e for e in pg.errs if 'ResizeObserver' not in e]
    if errs: print('page errors:', errs[:5])
    save_meta(); b.close()
