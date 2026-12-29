# 26 Dec 2026: takes the pictures of the Wall Pro user guide (console/guide/wall/) from the demo site made by seed.py,
# with the Simulator (simulator.html) as the wall engine, so cameras and PCs have pictures without any hardware.
# Each picture records where its numbered call-outs are (meta.json); a call-out that no longer finds its button is
# printed as "missing" and fails the check in update-pictures.py.
# Usage (from capture.sh): GUIDE_PRODUCT=wall GUIDE_LANG=en python3 tools/guide/wall/capture_all.py [picture names]
import sys, os, json, urllib.request
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
from cap import *
SCRUB = r"""() => {
  const rep = [[/127\.0\.0\.1:8096/g, '10.20.3.31:8080'], [/192\.0\.2\.\d+:8097/g, '10.20.9.12:8080'], [/192\.0\.2\.\d+:8096/g, '10.20.3.31:8080'], [/127\.0\.0\.1(?=[^\d:]|$)/g, '10.20.3.31'], [/192\.0\.2\.2(?![\d:])/g, '10.20.4.71'],
    [/X11; Linux x86_64 · /g, ''], [/Linux x86_64/g, ''], [/Mockvision/g, 'Northcam'], [/Lobby PTZ/g, 'Gate PTZ'], [/key=[A-Za-z0-9_-]{20,}/g, 'key=YOUR-API-KEY'], [/(X-Api-Key: |api_key=")[A-Za-z0-9_-]{20,}/g, '$1YOUR-API-KEY'],
    [/\b2HE2T-[A-Z0-9-]+/g, 'XXXXX-XXXXX-XXXXX-XXXXX'], [/vm · Ubuntu [0-9. ]+LTS/g, 'V-SERVER-01 · Windows 11 IoT Enterprise LTSC'], [/\/tmp\/lg-data\/recordings|\/tmp\/[\w-]+\/data\/recordings/g, 'D:\\Recordings'],
    [/\/tmp\/lg-data|\/tmp\/[\w-]+\/data/g, 'C:\\ProgramData\\Hipersign\\WallPro'], [/Disk \//g, 'Disk C:'], [/free on \//g, 'free on C:']];
  const w = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
  for (let n; (n = w.nextNode());) { let t = n.nodeValue, o = t; for (const [a, b] of rep) t = t.replace(a, b); if (t !== o) n.nodeValue = t; }
  document.querySelectorAll('header *, .top *').forEach(e => { if (e.children.length === 0 && e.textContent.trim() === 'vm') e.style.visibility = 'hidden'; });
  document.querySelectorAll('input,code,pre').forEach(i => { if (i.value && /^[A-Za-z0-9_-]{32}$/.test(i.value)) i.value = 'YOUR-API-KEY'; });
  // the pictures come from a demo controller without a licence key: no trial marks
  document.querySelectorAll('.navtrial').forEach(e => e.remove());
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
class Box:   # a rectangle on the page, standing in for a locator in clip_shot
    def __init__(self, x, y, w, h): self.b = {'x': x, 'y': y, 'width': w, 'height': h}
    def bounding_box(self): return self.b
def union(*locs):
    bs = [l.bounding_box() for l in locs]; x0 = min(b['x'] for b in bs); y0 = min(b['y'] for b in bs)
    return Box(x0, y0, max(b['x'] + b['width'] for b in bs) - x0, max(b['y'] + b['height'] for b in bs) - y0)
def modal_shot(pg, name, sels=(), pad=16):
    S(pg); pg.add_style_tag(content='.mask{background:#eef1f8!important;backdrop-filter:none!important}')
    pg.evaluate("() => { const m = document.querySelector('.modal'); if (m) { m.style.maxHeight = 'none'; m.style.overflow = 'visible'; } }"); pg.wait_for_timeout(200)
    h = pg.evaluate("() => { const m = document.querySelector('.modal'); return m ? m.scrollHeight : 0 }")
    if h + 120 > pg.viewport_size['height']: pg.set_viewport_size({'width': pg.viewport_size['width'], 'height': int(h + 160)}); pg.wait_for_timeout(500)
    clip_shot(pg, name, pg.locator('.modal').first, sels)
def page_shot(pg, name, sels=()): S(pg); shot(pg, name, sels)
def close(pg):
    try:
        if pg.locator('#mcancel:visible').count(): pg.click('#mcancel', timeout=2000)
    except Exception: pass
    pg.keyboard.press('Escape'); pg.wait_for_timeout(300); pg.set_viewport_size({'width': 1440, 'height': 900})
def api(pg, m, p, b=None):
    return pg.evaluate("([m, p, b]) => fetch(p, {method: m, headers: {'Content-Type': 'application/json'}, body: b ? JSON.stringify(b) : undefined}).then(r => r.text())", [m, p, b])
def ids(pg):
    st = json.loads(api(pg, 'GET', '/api/state')); return {s['name']: s['id'] for s in st.get('sources', [])}, {l['name']: l['id'] for l in st.get('layouts', [])}
def walltab(pg, name):
    _, L = ids(pg); api(pg, 'POST', '/api/recall', {'id': L[name]}); go(pg, 'sources', 600); go(pg, 'wall', 2600)

only = sys.argv[1:]
def want(n): return not only or n in only
with sync_playwright() as p:
    b, pg = start(p)
    sim = pg.context.new_page(); sim.goto(B + '/simulator.html#wall'); sim.wait_for_timeout(3500)   # the virtual wall: the engine while the pictures are taken
    pg.bring_to_front()
    if want('screens'):   # the home page and PDF cover picture: the virtual wall itself, as the Simulator draws it
        api(pg, 'POST', '/api/recall', {'id': ids(pg)[1]['Day shift']}); sim.bring_to_front(); sim.wait_for_timeout(3000)
        cv = sim.locator('#wCv'); bb = cv.bounding_box(); sim.screenshot(path=f'{OUT}/screens.png', clip=bb)
        META['screens'] = {'marks': [], 'w': round(bb['width']), 'h': round(bb['height'])}; print('shot screens'); pg.bring_to_front()
    if want('signin') or want('first-password'):
        ctx = b.new_context(viewport={'width': 1440, 'height': 900}); q = ctx.new_page()
        q.goto(B + '/'); q.evaluate(f"() => localStorage.setItem('wp-lang','{LANG}')"); q.reload(); q.wait_for_timeout(1500)
        if want('signin'):
            S(q); clip_shot(q, 'signin', q.locator('#loginForm'), [('User', '#lu'), ('Password', '#lp'), ('Sign in', '#lbtn'), ('Forgot password?', '#forgotLink')], pad=40)
        if want('first-password'):
            api(pg, 'POST', '/api/users', {'username': 'new.operator', 'name': 'New Operator', 'role': 'Operator', 'password': 'First-pass-2026!'})
            q.fill('#lu', 'new.operator'); q.fill('#lp', 'First-pass-2026!'); q.click('#lbtn'); q.wait_for_timeout(2500)
            if q.locator('.modal').count(): modal_shot(q, 'first-password', [('Current password', '#pc'), ('New password', '#pn'), ('Save', '#mok')])
            else: print('  missing: the first-password window did not open')
        ctx.close()
    if want('console'):
        walltab(pg, 'Day shift')
        page_shot(pg, 'console', [('Product switcher', '.prodsw'), ('Status', '#stats'), ('Help', '#helpBtn'), ('Search', '#gsBtn'), ('Language', '#langSel'), ('Your account', '.userchip'), ('Main menu', '#nav')])
    if want('wall'):
        walltab(pg, 'Day shift')
        page_shot(pg, 'wall', [('Preview', '#pv'), ('Find a source', '#chips'), ('Sources', '#srclist'), ('Layout tabs', '#tabs'), ('Tools', '#tools [data-act=wallmsg]'), ('Take control', '[data-act=owntake]'),
            ('Live', 'label.sw:has(#live)'), ('The wall', '#vw'), ('Zoom', '#zoomctl'), ('Status line', '#strip'), ('Layout settings', '#props')])
    if want('place'):
        walltab(pg, 'Day shift'); S_, _ = ids(pg); sid = S_['Main gate']
        pg.locator('#srclist .srow, #srclist > *', has_text='Main gate').first.click(); pg.wait_for_timeout(1500)
        page_shot(pg, 'place', [('The chosen source', '#pv'), ('Add to wall', f'#pv [data-act=addsrc]'), ('Drag or +', f'#srclist [data-act=addsrc][data-id="{sid}"]')])
    if want('window') or want('window-settings'):
        walltab(pg, 'Day shift'); pg.locator('#props [data-act=selwin]', has_text='Main gate').first.click(); pg.wait_for_timeout(900)
        if want('window'):
            page_shot(pg, 'window', [('The selected window', '#vw .win.sel'), ('Snapping', '#snap'), ('Source', '#pSrc'), ('Position and size', '#pX'), ('Locked', 'label:has(#pLk)'),
                ('Layer', '#props [data-act=z][data-id=front]'), ('Done', '#props [data-act=desel]')])
        if want('window-settings'):
            pg.set_viewport_size({'width': 1440, 'height': 2300}); pg.wait_for_timeout(500)
            pg.add_style_tag(content='#props{max-height:none!important;overflow:visible!important;height:auto!important;position:static!important}')
            S(pg); hd = lambda t: f'#props h4:text-is("{T(pg, t)}")'
            # two pictures side by side in print: Appearance to Border, then Sound to Remove window (one tall strip was unreadable)
            pb = pg.locator('#props').bounding_box(); a = pg.locator(hd('Appearance')).bounding_box()['y'] - 6; m = pg.locator(hd('Sound')).bounding_box()['y'] - 10
            clip_shot(pg, 'window-settings', Box(pb['x'], a, pb['width'], m - a), [('Appearance', hd('Appearance')), ('Picture', '#props details.pic summary'), ('Label', hd('Label')), ('Border', hd('Border'))], pad=4)
            clip_shot(pg, 'window-settings-2', Box(pb['x'], m, pb['width'], pb['y'] + pb['height'] - m), [('Sound', hd('Sound')), ('Split and carousel', hd('Split and carousel')), ('Crop and zoom', '#props [data-act=cropwin]'), ('Remove window', '#props [data-act=delwin]')], pad=4)
            pg.set_viewport_size({'width': 1440, 'height': 900}); pg.reload(); pg.wait_for_timeout(1500)
    if want('quick-layouts'):
        walltab(pg, 'Day shift'); pg.click('[data-act=quickl]'); pg.wait_for_timeout(800)
        modal_shot(pg, 'quick-layouts', [('Layout over', '#qlS'), ('Arrangements', '.modal .qlgal >> nth=-1'), ('Edit cells…', '#qlEdit'), ('Fill empty cells…', '.modal .qlmore button >> nth=-1')]); close(pg)
    if want('grid'):
        walltab(pg, 'Day shift'); pg.click('[data-act=gridm]'); pg.wait_for_timeout(800); S_, _ = ids(pg)
        pg.fill('#gC', '2'); pg.fill('#gR', '2'); pg.locator('#gF').check()
        for n in ['Main gate', 'North gate', 'Truck yard', 'Car park B']: pg.locator(f'[data-gs="{S_[n]}"]').check()
        modal_shot(pg, 'grid', [('Grid over', '#gS'), ('Which displays', '#gD'), ('Columns and rows', '#gC'), ('Fill the grid', '#gL'), ('Apply', '#mok')]); close(pg)
    if want('message'):
        walltab(pg, 'Day shift'); pg.click('[data-act=wallmsg]'); pg.wait_for_timeout(700)
        pg.fill('#wmT', ({'en': 'Fire drill at 15:00. Please follow the wardens.', 'ar': 'تمرين إخلاء عند الساعة 15:00. يرجى اتباع المشرفين.', 'zh': '15:00 进行消防演习，请听从疏散员指挥。'}[LANG]))
        pg.select_option('#wmS', index=1)
        modal_shot(pg, 'message', [('Message', '#wmT'), ('Kind', '#wmS'), ('Where', '#wmP'), ('Show on', '#wmW'), ('Take it down after', '#wmM'), ('Show it', '#mok')]); close(pg)
    if want('message-wall'):
        walltab(pg, 'Day shift')
        api(pg, 'POST', '/api/message', {'text': {'en': 'Fire drill at 15:00. Please follow the wardens.', 'ar': 'تمرين إخلاء عند الساعة 15:00. يرجى اتباع المشرفين.', 'zh': '15:00 进行消防演习，请听从疏散员指挥。'}[LANG], 'style': 'warning', 'pos': 'bottom', 'minutes': 0, 'span': True})
        pg.wait_for_timeout(4000)
        S(pg); clip_shot(pg, 'message-wall', union(pg.locator('#stats'), pg.locator('#vw')), [('Message on the wall', '#stats .stat:has-text("' + T(pg, 'Message on the wall') + '"), #stats [data-act=msgclear], #stats .msg'), ('The message', '#vw')])
        api(pg, 'DELETE', '/api/message')
    if want('layouts'):
        go(pg, 'layouts', 2500)
        page_shot(pg, 'layouts', [('New layout', '#view [data-act=newlay]'), ('Folders and filters', '#lfold'), ('A layout', '#view article.card >> nth=0'), ('Recall to wall', '#view article.card >> nth=1 >> [data-act=recall]'),
            ('Edit, Duplicate, Delete', '#view article.card >> nth=1 >> [data-act=editlay]'), ('⋯', '#view article.card >> nth=1 >> summary')])
    if want('save-as'):
        walltab(pg, 'Day shift'); pg.click('[data-act=saveas]'); pg.wait_for_timeout(700)
        nm = {'en': 'Night shift', 'ar': 'المناوبة الليلية', 'zh': '夜班'}[LANG]; pg.locator('.modal input').nth(0).fill(nm)
        pg.locator('.modal input, .modal textarea').nth(1).fill({'en': 'Dashboard small, all cameras large', 'ar': 'لوحة المعلومات صغيرة وكل الكاميرات كبيرة', 'zh': '仪表板缩小，所有摄像机放大'}[LANG])
        modal_shot(pg, 'save-as', [('Name', '.modal input >> nth=0'), ('Description', '.modal input, .modal textarea >> nth=1'), ('Save', '#mok')]); close(pg)
    if want('schedules'):
        go(pg, 'layouts', 2500); pg.set_viewport_size({'width': 1440, 'height': 2600}); pg.wait_for_timeout(600); S(pg)
        top = pg.locator('#view h2:text-is("' + T(pg, 'Layout tour') + '"), #view h3:text-is("' + T(pg, 'Layout tour') + '")').first
        sec = pg.locator('#view section.panel, #view .panel', has=top).first
        y0 = top.bounding_box()['y'] - 30; last = pg.locator('#view button:has-text("' + T(pg, 'Add window') + '")').last; y1 = last.bounding_box()['y'] + 60
        vw = pg.viewport_size['width']; x0 = pg.locator('#view').bounding_box()['x']
        clip = {'x': x0, 'y': y0, 'width': vw - x0, 'height': y1 - y0}
        marks = boxes(pg, [('Layout tour', top), ('Schedules', '#view table >> nth=0'), ('New schedule', '#view button:has-text("' + T(pg, 'Add schedule') + '")'), ('Maintenance', '#view button:has-text("' + T(pg, 'Start') + '") >> nth=-1')])
        pg.screenshot(path=f'{OUT}/schedules.png', clip=clip); vh = pg.viewport_size['height']
        for m in marks:
            m['x'] = round((m['x'] * vw / 100 - clip['x']) / clip['width'] * 100, 2); m['y'] = round((m['y'] * vh / 100 - clip['y']) / clip['height'] * 100, 2)
            m['w'] = round(m['w'] * vw / 100 / clip['width'] * 100, 2); m['h'] = round(m['h'] * vh / 100 / clip['height'] * 100, 2)
        META['schedules'] = {'marks': marks, 'w': round(clip['width']), 'h': round(clip['height'])}; print('shot schedules', len(marks), 'marks')
        pg.set_viewport_size({'width': 1440, 'height': 900})
    if want('sources'):
        go(pg, 'sources', 3500)
        page_shot(pg, 'sources', [('Add a source', '#view [data-act=addsrcm]'), ('Filters', '#view [data-srcst=all]'), ('Search and folders', '#sq'), ('A source', '#stb tr:has([data-act=editsrc]) >> nth=0'), ('Use, Edit, Delete', '#stb [data-act=pvsrc] >> nth=0')])
    if want('add-source'):
        go(pg, 'sources', 2500); pg.click('[data-act=addsrcm]'); pg.wait_for_timeout(700)
        pg.fill('#fN', {'en': 'Loading bay', 'ar': 'رصيف التحميل', 'zh': '装卸区'}[LANG]); pg.fill('#fA', 'rtsp://10.20.4.61:554/Streaming/Channels/101'); pg.fill('#fB', 'rtsp://10.20.4.61:554/Streaming/Channels/102')
        modal_shot(pg, 'add-source', [('Name', '#fN'), ('Type', '#fT'), ('Stream address', '#fA'), ('Backup address', '#fB'), ('Transport and reconnect', '#fTr'), ('Add source', '#mok')]); close(pg)
    if want('routing') or want('routing-matrix'):
        walltab(pg, 'Day shift'); go(pg, 'routing', 2500); pg.evaluate("() => { const b = document.querySelector('[data-rtview=wall]'); if (b) b.click(); }"); pg.wait_for_timeout(800)
        pg.locator('.rtwbox').nth(2).click(); pg.wait_for_timeout(600)
        page_shot(pg, 'routing', [('Wall view or Matrix', '#view .seg2'), ('The wall', '#view .rtmap'), ('The chosen window', '#view .rtwbox >> nth=2'), ('Sources', '#view .rtsrcs')])
        if want('routing-matrix'):
            pg.click('[data-rtview=matrix]'); pg.wait_for_timeout(1000); page_shot(pg, 'routing-matrix', [('Matrix', '#view table >> nth=0')]); pg.click('[data-rtview=wall]'); pg.wait_for_timeout(300)
    if want('find-cameras') or want('camera-login'):
        go(pg, 'sources', 2000); pg.click('[data-act=findcams]')
        for _ in range(20):
            pg.wait_for_timeout(800)
            if pg.locator('#fcL button').count(): break
        if want('find-cameras'): modal_shot(pg, 'find-cameras', [('Cameras found', '#fcL table, #fcL'), ('Add', '#fcL button >> nth=0'), ('Camera on another network?', '#fcA')])
        if want('camera-login'):
            pg.set_viewport_size({'width': 1440, 'height': 900}); pg.locator('#fcL button').first.click(); pg.wait_for_timeout(800)
            pg.fill('#acU', 'admin'); pg.fill('#acP', 'cam123'); pg.click('#acChk'); pg.wait_for_timeout(2500)
            if pg.locator('#acN').count(): pg.fill('#acN', 'Loading bay PTZ')
            modal_shot(pg, 'camera-login', [('User name and password', '#acU'), ('Sign in to the camera', '#acChk'), ('Add camera', '#mok')])
        close(pg); pg.evaluate("() => document.getElementById('modalRoot').innerHTML = ''")
    if want('ptz'):
        S_, _ = ids(pg); go(pg, "sources", 1500)
        pg.locator(f'#stb [data-act=ptz][data-id="{S_["Gate PTZ"]}"]').first.click(); pg.wait_for_timeout(4000); S(pg)
        page_shot(pg, 'ptz', [('The camera picture', '#ptz .kvmstage'), ('Pan and tilt', '#ptz .ptzpad'), ('Zoom', '#ptz .ptzzoom'), ('Presets', '#ptzPre')])
        pg.click('#ptzClose'); pg.wait_for_timeout(400)
    if want('displays'):
        go(pg, 'displays', 2500)
        page_shot(pg, 'displays', [('Displays or LED wall', '#dform select >> nth=0'), ('Wall name and display resolution', '#dN'), ('Columns and rows', '#dform select:near(#dN) >> nth=2'), ('Bezel compensation, fade, labels', '#dT'),
            ('Outputs', '#dprev'), ('Apply to wall', '#dform button.pri'), ('Add another wall', '#view .pghead button')])
    if want('screen-power'):
        go(pg, 'displays', 2000); pg.locator('#view button:has-text("' + T(pg, 'Add screen') + '")').last.click(); pg.wait_for_timeout(700)
        pg.fill('#sN', {'en': 'Display 1', 'ar': 'الشاشة 1', 'zh': '显示屏 1'}[LANG]); 
        if pg.locator('#sH').is_visible(): pg.fill('#sH', '10.20.6.11')
        modal_shot(pg, 'screen-power', [('Name', '#sN'), ('Control', '#sP'), ('Connection', '#sT'), ('Address', '#sH'), ('MAC address', '#sM'), ('Add screen', '#mok')]); close(pg)
    if want('screen-inputs'):   # 29 Dec 2026: a screen's inputs for the redundant pair
        go(pg, 'displays', 2000); pg.locator('#view button:has-text("' + T(pg, 'Add screen') + '")').last.click(); pg.wait_for_timeout(700)
        pg.fill('#sN', {'en': 'Display 1', 'ar': 'الشاشة 1', 'zh': '显示屏 1'}[LANG]); pg.select_option('#sP', 'samsung'); pg.wait_for_timeout(300)
        if pg.locator('#sH').is_visible(): pg.fill('#sH', '10.20.6.11')
        pg.select_option('#sIn', 'hdmi1'); pg.select_option('#sIb', 'hdmi2')
        if pg.locator('#sO option').count() > 1: pg.select_option('#sO', index=1)
        modal_shot(pg, 'screen-inputs', [('Control', '#sP'), ('Input of the main controller', '#sIn'), ('Input of the backup controller', '#sIb'), ('Controller output that feeds it', '#sO')]); close(pg)
    if want('camera-settings'):   # 29 Dec 2026: more cameras per controller
        go(pg, 'displays', 2500); S(pg); pg.locator('label:has(#dLow)').scroll_into_view_if_needed(); pg.evaluate('window.scrollBy(0, 120)'); pg.wait_for_timeout(400)
        clip_shot(pg, 'camera-settings', union(pg.locator('label:has(#dSh)'), pg.locator('label:has(#dLow)')), [('Camera pictures', '#dSh'), ('Second streams', '#dLow')], pad=30)
    if want('led-add'):
        go(pg, 'led', 2000); pg.locator('#view button:has-text("' + T(pg, 'Add processor') + '")').first.click(); pg.wait_for_timeout(700)
        pg.fill('#lpN', {'en': 'Lobby LED', 'ar': 'شاشة LED في الردهة', 'zh': '大厅 LED'}[LANG]); pg.fill('#lpH', '10.20.6.40')
        modal_shot(pg, 'led-add', [('Name and model', '#lpM'), ('IP address', '#lpH'), ('Brightness schedule', '#lpSt'), ('Add', '#mok')]); close(pg)
    if want('audio'):
        go(pg, 'audio', 2500)
        page_shot(pg, 'audio', [('Wall output', '#vol'), ('Sound from windows', '#view .panel.card >> nth=1'), ('Sound for HDMI inputs', '#view table.stack >> nth=-1')])
    if want('alarms') or want('alarm-rule'):
        st = json.loads(api(pg, 'GET', '/api/state')); key = (st.get('settings') or {}).get('apiKey') or st.get('apiKey')
        if not key:
            sysj = json.loads(api(pg, 'GET', '/api/system')) if api(pg, 'GET', '/api/system').startswith('{') else {}
            key = sysj.get('apiKey')
        api(pg, 'GET', '/api/alarm/Gate%20barrier%20forced?key=' + str(key) + '&reason=Barrier%20sensor%2012')
        go(pg, 'alarms', 3000)
        if want('alarms'): page_shot(pg, 'alarms', [('Add alarm rule', '[data-act=newalarm]'), ('On now', '#view .wpkpi >> nth=0'), ('The rules', '#view table.stack >> nth=-1'), ('From another system', '#view .panel.card:has(code) >> nth=-1')])
        if want('alarm-rule'):
            pg.locator('#view table.stack >> nth=-1').locator('button:has-text("' + T(pg, 'Edit') + '")').first.click(); pg.wait_for_timeout(800)
            modal_shot(pg, 'alarm-rule', [('Name', '#arN'), ('Starts when', '#arT'), ('What happens', '#arL'), ('Emergency message', '#arM'), ('Record', '#arR'), ('Ends', '#arCa')]); close(pg)
        for a in json.loads(api(pg, 'GET', '/api/state')).get('alarms', []): api(pg, 'POST', f"/api/alarms/active/{a['id']}/clear")
    if want('record'):
        go(pg, 'recordings', 2000); pg.click('[data-act=recnew]'); pg.wait_for_timeout(1500)
        modal_shot(pg, 'record', [('What to record', '#rcK'), ('Name', '#rcN'), ('Stop after', '#rcM'), ('Quality', '#rcQ'), ('Start recording', '#mok')]); close(pg)
    if want('recordings'):
        go(pg, 'recordings', 2500)
        page_shot(pg, 'recordings', [('Picture of the wall and Record…', '#recNewB'), ('Recording now, saved, space', '#recKpi'), ('The recordings', '#view table.stack'), ('Where and how', '#rsD'), ('Clean-up', '#rsK')])
    if want('wallai'):
        go(pg, 'wallai', 3000)
        page_shot(pg, 'wallai', [('Private, works offline', '.aiwstat'), ('Command the wall', '#aiwF'), ('Ask the control room', '#aiqF'), ('Reports', '#aiwShift')])
    if want('users'):
        go(pg, 'users', 2500)
        page_shot(pg, 'users', [('Add user', '[data-act=adduser]'), ('The accounts', '#view table.stack >> nth=0'), ('Sign-in', '#secf'), ('Security', '#secx')])
    if want('user-edit'):
        go(pg, 'users', 2000); pg.locator('#view table.stack >> nth=0').locator('tr', has_text='Sara Khan').locator('button').first.click(); pg.wait_for_timeout(800)
        modal_shot(pg, 'user-edit', [('Name, sign-in name, password', '#uN'), ('Role', '#uR'), ('What they may use', '#uRb'), ('May start recordings', '#uRecw'), ('Account active', 'label:has(#uA)')]); close(pg)
    if want('licence'):
        go(pg, 'features', 2500)
        page_shot(pg, 'licence', [('Customer and Machine ID', '.ftmeta'), ('Wall Pro', '#view section.ftsec >> nth=0'), ('Add-ons', '#view section.ftsec >> nth=0 >> h3 >> nth=-1'), ('Print / PDF', '#ftPrint')])
    if want('eventlog'):
        go(pg, 'logs', 2500)
        page_shot(pg, 'eventlog', [('Download CSV', '#view button:has-text("Download CSV")'), ('Categories', '#lc'), ('The events', '#lb')])
    if want('system'):
        go(pg, 'system', 3500)
        page_shot(pg, 'system', [('Wall engine', '#engineCard'), ('Health', '#hwCard'), ('Updates', '#updCard'), ('Language and licence', '#langCard')])
    if want('pair'):   # 29 Dec 2026: the redundant pair card
        go(pg, 'system', 3500); S(pg); pg.locator('#pairCard').scroll_into_view_if_needed(); pg.wait_for_timeout(500)
        clip_shot(pg, 'pair', pg.locator('#pairCard'), [('Redundant pair', '#pairCard h3'), ('Make a pairing code', '#prCode'), ('Join a main controller', '#prJoinB')])
    if want('api'):
        go(pg, 'api', 2500)
        page_shot(pg, 'api', [('The command console', '#view .term, #term, #cmdf'), ('Ready-made commands', '#view button:has-text("Run here") >> nth=0'), ('Developer kit', '#view a:has-text("API reference")'), ('Webhooks', '#view button:has-text("Add a webhook")')])
    if want('sites'):
        api(pg, 'PUT', '/api/central', {'on': True, 'name': 'Northgate control room'}); pg.reload(); pg.wait_for_timeout(1500); go(pg, 'sites', 3500)
        pg.evaluate("() => { const st = document.getElementById('stBody'); new MutationObserver(() => {}).observe(st, {childList: true}); window.fetch = new Proxy(window.fetch, {apply: (f, t, a) => String(a[0]).includes('/api/fleet') ? new Promise(() => {}) : f.apply(t, a)}); }"); pg.wait_for_timeout(300)
        page_shot(pg, 'sites', [('Add a controller', '[data-act=siteadd]'), ('Tabs', '#stTabs'), ('A controller', '#stBody .dev >> nth=0')])
    errs = [e for e in pg.errs if 'ResizeObserver' not in e]
    if errs: print('page errors:', errs[:5])
    save_meta(); b.close()
