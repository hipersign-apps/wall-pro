import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cap import *
SCRUB = r"""() => {
  const rep = [[/X11; Linux x86_64 · /g, ''], [/\b0p6j5o\S+?(?=["\s\\])/g, 'YOUR-API-KEY'], [/127\.0\.0\.1:8096/g, 'lumen.signpro.hipersign.com'], [/192\.0\.2\.\d+:8096/g, 'lumen.signpro.hipersign.com'], [/Could not reach the time server[^]*?refused/g, 'In step'], [/127\.0\.0\.1/g, '10.0.4.21'],
               [/2HE2T-[A-Z0-9-]+/g, 'XXXXX-XXXXX-XXXXX-XXXXX'], [/vm · Ubuntu [0-9. ]+LTS/g, 'Sign Pro Cloud'], [/Linux x86_64/g, '']];
  const w = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
  for (let n; (n = w.nextNode());) { let t = n.nodeValue, o = t; for (const [a, b] of rep) t = t.replace(a, b); if (t !== o) n.nodeValue = t; }
  document.querySelectorAll('input,textarea').forEach(i => { if (/^2HE2T-/.test(i.value)) i.value = 'XXXXX-XXXXX-XXXXX-XXXXX'; });
  // the machine name chip in the header ("vm")
  document.querySelectorAll('header *').forEach(e => { if (e.children.length === 0 && e.textContent.trim() === 'vm') e.style.visibility = 'hidden'; });
  document.querySelectorAll('.pill').forEach(e => { if (e.textContent.trim() === 'In step') { e.className = 'pill'; } });
  // event log lines that only say this test machine's disk is small
  document.querySelectorAll('tr').forEach(tr => { if (/Disk \/: Only/.test(tr.textContent)) tr.remove(); });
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
def modal_shot(pg, name, sels=(), pad=16):
    S(pg); pg.add_style_tag(content='.mask{background:#eef1f8!important;backdrop-filter:none!important}')
    pg.evaluate("() => { const m = document.querySelector('.modal'); if (m) { m.style.maxHeight = 'none'; m.style.overflow = 'visible'; } }"); pg.wait_for_timeout(200)
    h = pg.evaluate("() => { const m = document.querySelector('.modal'); return m ? m.scrollHeight : 0 }")
    if h + 120 > pg.viewport_size['height']: pg.set_viewport_size({'width': pg.viewport_size['width'], 'height': int(h + 160)}); pg.wait_for_timeout(500)
    clip_shot(pg, name, pg.locator('.modal').first, sels)
def page_shot(pg, name, sels=()): S(pg); shot(pg, name, sels)
def btn(pg, text, scope='body'): return pg.locator(scope).locator('button', has_text=T(pg, text)).first
def close(pg):
    try:
        if pg.locator('#mcancel:visible').count(): pg.click('#mcancel', timeout=2000)
    except Exception: pass
    pg.keyboard.press('Escape'); pg.wait_for_timeout(300); pg.set_viewport_size({'width': 1440, 'height': 900})

only = sys.argv[1:]
def want(n): return not only or n in only
with sync_playwright() as p:
    b, pg = start(p)
    # 1 Console overview
    if want('console'):
        go(pg, 'signage', 4000)
        page_shot(pg, 'console', [('Product switcher', '.prodsw'), ('Help', 'button:has-text("? Help")'), ('Search', 'header [placeholder*="Search"], header button:has-text("Search")'),
            ('Language', 'header select'), ('Your account', '.usermenu summary'), ('Main menu', 'nav'), ('Emergency alert', 'button:has-text("Alert…")')])
    if want('screens'):
        go(pg, 'signage', 3500)
        page_shot(pg, 'screens', [('Online count', '.dgonl'), ('Default content', 'select[data-dgdef]'), ('Groups', '[data-dg=grp][data-id=""]'), ('New group', '[data-dg=newgroup]'),
            ('Screen card', '.dgcard >> nth=1'), ('Add screen', 'button:has-text("Add screen")'), ('Drag and drop', '.dktray, .dgtray')])
    if want('screen-card'):
        go(pg, 'signage', 3500); S(pg)
        card = pg.locator('.dgcard', has_text='Downtown · Window').first; card.scroll_into_view_if_needed(); pg.wait_for_timeout(400)
        bb = card.bounding_box(); clip = {'x': bb['x'] - 12, 'y': bb['y'] - 12, 'width': bb['width'] + 24, 'height': bb['height'] + 24}
        sels = [('Live picture', card.locator('.dgth')), ('Status', card.locator('.pill').first), ('What it shows', card.locator('.muted.small').first), ("What's playing", card.locator('.dgwhy')),
                ('Groups', card.locator('.pill.off').first), ('Plays when nothing is scheduled', card.locator('.dgplays')), ('Play now', card.locator('button', has_text=T(pg, 'Play now'))), ('More', card.locator('summary', has_text=T(pg, 'More')))]
        marks = boxes(pg, sels); MISSING.update(missing(pg)); pg.screenshot(path=f'{OUT}/screen-card.png', clip=clip)
        vw, vh = 1440, 900
        for m in marks:  # into % of the clip
            m['x'] = round((m['x'] * vw / 100 - clip['x']) / clip['width'] * 100, 2); m['y'] = round((m['y'] * vh / 100 - clip['y']) / clip['height'] * 100, 2)
            m['w'] = round(m['w'] * vw / 100 / clip['width'] * 100, 2); m['h'] = round(m['h'] * vh / 100 / clip['height'] * 100, 2)
        META['screen-card'] = {'marks': marks, 'w': clip['width'], 'h': clip['height']}; print('shot screen-card', len(marks))
    if want('screen-more'):
        go(pg, 'signage', 3500); card = pg.locator('.dgcard', has_text='Downtown · Window').first
        card.locator('summary', has_text=T(pg, 'More')).click(); pg.wait_for_timeout(500); page_shot(pg, 'screen-more', [('More menu', card.locator('details.dgmore'))]); pg.reload(); pg.wait_for_timeout(1500)
    if want('add-screen'):
        go(pg, 'signage', 2500); btn(pg, 'Add screen').click(); pg.wait_for_timeout(800)
        pg.fill('#pcN', 'Marina · Window'); pg.fill('#pcG', 'Marina')
        modal_shot(pg, 'add-screen', [('Code on the screen', '#pcC'), ('Name', '#pcN'), ('Groups', '#pcG'), ('Screen mounted', '#pcO'), ('Server address', '.dgaddr'), ('What is the screen?', '#pcPf'), ('Add screen', '#mok')]); close(pg)
    if want('new-group'):
        go(pg, 'signage', 2500); pg.click('[data-dg=newgroup]'); pg.wait_for_timeout(500); pg.fill('#ngN', 'Window screens')
        for n in (): pg.locator('#ngP label', has_text=n).locator('input').check()
        modal_shot(pg, 'new-group', [('Group name', '#ngN'), ('Tick its screens', '#ngP'), ('What they play', '#ngD'), ('Make group', '#mok')]); close(pg)
    if want('play-now'):
        go(pg, 'signage', 2500); pg.locator('button', has_text=T(pg, 'Play now…')).first.click(); pg.wait_for_timeout(700)
        modal_shot(pg, 'play-now', [('What to play', '.modal select >> nth=0'), ('For how long', '.modal select >> nth=1'), ('Where', '.modal input[type=radio] >> nth=0'), ('Play now', '#mok')]); close(pg)
    if want('emergency'):
        go(pg, 'signage', 2500); btn(pg, 'Alert…').click(); pg.wait_for_timeout(700)
        modal_shot(pg, 'emergency', [('Message', '.modal textarea, .modal input[type=text] >> nth=0'), ('Style', '.modal select >> nth=0'), ('Show alert', '#mok')]); close(pg)
    if want('media'):
        go(pg, 'media', 3000)
        page_shot(pg, 'media', [('Upload', 'text=Upload pictures, videos'), ('AI picture', 'button:has-text("AI picture")'), ('Drop zone', '.drop, [class*=drop]'), ('Search and filters', 'input[placeholder*="Search by name"]'), ('Folders', ':text-is("Offers"):visible'), ('New folder', 'text=New folder')])
    if want('media-folder'):
        go(pg, 'media', 3000); pg.locator(L(pg, ':text-is("Offers"):visible')).first.click(); pg.wait_for_timeout(1200)
        page_shot(pg, 'media-folder', [('A file', '.mcard >> nth=0, .media-card >> nth=0')])
    if want('playlists'):
        go(pg, 'signage/playlists', 2500)
        page_shot(pg, 'playlists', [('New playlist', 'button:has-text("New playlist")'), ('Filters', 'button:has-text("In use")'), ('A playlist', '.panel:has-text("Winter offers") >> nth=-1'), ('Edit', '.panel:has-text("Breakfast hours") button:has-text("Edit")'), ('Brand kit', 'button:has-text("Brand kit")')])
    if want('playlist-editor'):
        go(pg, 'signage/playlists', 2500); pg.locator('.panel', has_text='Winter offers').locator('button', has_text=T(pg, 'Edit')).first.click(); pg.wait_for_timeout(1500)
        modal_shot(pg, 'playlist-editor', [('Name', '.modal input >> nth=0'), ('Drag to reorder', '.modal .dgdrag >> nth=0'), ('Seconds', '.modal input[type=number] >> nth=0'), ('Transition', '.modal select >> nth=0'), ('When it plays', '.modal button:has-text("Always") >> nth=0'),
            ('Remove', '.modal button:has-text("✕") >> nth=0'), ('Add content', '.modal :text("Upload files")'), ('Save', '#mok')]); close(pg)
    if want('designer'):
        go(pg, 'signage/playlists', 2500); pg.locator('.panel', has_text='Summer drinks').locator('button', has_text=T(pg, 'Edit')).first.click(); pg.wait_for_timeout(1200)
        btn(pg, 'Design a slide', '.modal').click(); pg.wait_for_timeout(2500); modal_shot(pg, 'designer'); pg.set_viewport_size({'width': 1440, 'height': 900}); pg.wait_for_timeout(300)
        (pg.locator('.modal :text("Offer of the day")') if LANG == 'en' else pg.locator('.modal .dgtpc')).first.click(); pg.wait_for_timeout(2500); S(pg); page_shot(pg, 'designer-edit'); pg.reload(); pg.wait_for_timeout(1500)
    if want('widgets'):
        go(pg, 'signage/playlists', 2500); pg.locator('.panel', has_text='Summer drinks').locator('button', has_text=T(pg, 'Edit')).first.click(); pg.wait_for_timeout(1200)
        btn(pg, '+ Widget', '.modal').click(); pg.wait_for_timeout(1500); modal_shot(pg, 'widgets'); pg.reload(); pg.wait_for_timeout(1500)
    if want('layouts'):
        go(pg, 'signage/layouts', 2500); page_shot(pg, 'layouts', [('New layout', 'button:has-text("New layout")'), ('A layout', '.panel:has-text("Lobby L-bar") >> nth=-1')])
    if want('layout-editor'):
        go(pg, 'signage/layouts', 2500); pg.locator('.panel', has_text='Lobby L-bar').locator('button', has_text=T(pg, 'Edit')).first.click(); pg.wait_for_timeout(1500)
        modal_shot(pg, 'layout-editor'); close(pg)
    if want('layout-new'):
        go(pg, 'signage/layouts', 2500); btn(pg, 'New layout').click(); pg.wait_for_timeout(1500); modal_shot(pg, 'layout-new'); close(pg)
    if want('kiosks'):
        go(pg, 'signage/kiosks', 2500); page_shot(pg, 'kiosks', [('New kiosk', 'button:has-text("New kiosk")'), ('A kiosk', '.panel:has-text("Order help kiosk") >> nth=-1'), ('Try it', 'button:has-text("Try it")')])
    if want('kiosk-new'):   # 24 Dec 2026: New kiosk offers blank or a ready-made demo kiosk
        go(pg, 'signage/kiosks', 2500); btn(pg, 'New kiosk').click(); pg.wait_for_timeout(1500); modal_shot(pg, 'kiosk-new'); close(pg)
    if want('kiosk-editor'):
        go(pg, 'signage/kiosks', 2500); pg.locator('.panel', has_text='Order help kiosk').locator('button', has_text=T(pg, 'Edit')).first.click(); pg.wait_for_timeout(1500); modal_shot(pg, 'kiosk-editor'); close(pg)
    if want('schedule'):
        go(pg, 'signage/schedule', 3000)
        page_shot(pg, 'schedule', [('Week, month or list', 'button:has-text("Week")'), ('Move through dates', 'button:has-text("Today")'), ('Show for', '#dgBody select >> nth=0'), ('An entry', '.dgcev >> nth=8'), ('Schedule content', 'button:has-text("Schedule content")'), ('Drag onto a day', '.dktray, .dgtray')])
    if want('schedule-entry'):
        go(pg, 'signage/schedule', 3000); btn(pg, 'Schedule content').click(); pg.wait_for_timeout(1200); modal_shot(pg, 'schedule-entry'); close(pg)
    if want('reports'):
        go(pg, 'signage/reports', 3500); page_shot(pg, 'reports', [('Dates', 'button:has-text("Last 7 days")'), ('Filters', 'select:not(#langSel) >> nth=0'), ('Figures', ':text-is("plays")')])
    if want('alerts'):
        go(pg, 'signage/alerts', 2500); page_shot(pg, 'alerts', [('Turn on', 'text=Tell the people below'), ('Limits', 'text=A screen is offline'), ('Who hears about it', 'text=/Who hears about it$/'), ('WhatsApp', 'text=WhatsApp gateway')])
    if want('approvals'):
        go(pg, 'signage/approvals', 2500); page_shot(pg, 'approvals', [('Turn on approvals', 'text=What editors publish waits'), ('Waiting', ':text-is("Waiting")')])
    if want('ads'):
        go(pg, 'signage/ads', 2500); page_shot(pg, 'ads', [('Figures', 'text=On air now'), ('Tabs', 'button:has-text("Booking calendar")'), ('Book a campaign', 'button:has-text("Book a campaign")'), ('A campaign', 'text=Oasis summer bottles')])
    if want('users'):
        go(pg, 'users', 2500); page_shot(pg, 'users', [('Add user', 'button:has-text("Add user")'), ('People', 'table >> nth=0'), ('Menus for roles', 'text=Menus for roles'), ('Sign-in', 'h3:text-is("Sign-in")')])
    if want('add-user'):
        go(pg, 'users', 2500); btn(pg, 'Add user').click(); pg.wait_for_timeout(800); modal_shot(pg, 'add-user'); close(pg)
    if want('licence'):
        go(pg, 'features', 2500); page_shot(pg, 'licence', [('Your licence', 'text=Machine ID'), ('Request a quote', 'button:has-text("Request a quote")'), ('Print / PDF', 'button:has-text("Print")')])
    if want('eventlog'):
        go(pg, 'logs', 2500); page_shot(pg, 'eventlog', [('Search', 'input[placeholder*="Search events"]'), ('Category', 'select:not(#langSel) >> nth=0'), ('Download CSV', 'button:has-text("Download CSV")')])
    if want('system'):
        go(pg, 'system', 3000); page_shot(pg, 'system', [('Things to look at', 'text=/🩺 \\d+/'), ('Language', 'text=Language >> nth=0'), ('Licence', '.panel:has-text("Machine ID") >> nth=-1')])
    if want('api'):
        go(pg, 'api', 2500); page_shot(pg, 'api')
    if want('help'):
        go(pg, 'signage', 2500); btn(pg, '? Help').click(); pg.wait_for_timeout(1200); page_shot(pg, 'help'); pg.keyboard.press('Escape'); pg.wait_for_timeout(300)
    if want('search'):
        go(pg, 'signage', 2500); pg.keyboard.press('Control+k'); pg.wait_for_timeout(500); pg.keyboard.type('add screen', delay=40); pg.wait_for_timeout(1200); page_shot(pg, 'search'); pg.keyboard.press('Escape')
    if want('account'):
        go(pg, 'signage', 2500); pg.locator('.usermenu summary').click(); pg.wait_for_timeout(600); page_shot(pg, 'account'); pg.keyboard.press('Escape')
    save_meta(); print('errors', pg.errs, 'untranslated', len(MISSING)); b.close()
