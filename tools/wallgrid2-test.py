# 23 Dec 2026: Wall Pro grid, round 2. The cell editor (even grid, merge by dragging across cells, merge refused when
# the cells are not a rectangle, split in four, undo); a grid saved with the wall as its default, seen and used by
# another console; saving the wall's settings keeps its grids; bad cells are cleaned by the server; window styles
# saved for everyone and given to another window. On a fresh server (admin/admin) at http://127.0.0.1:8096.
from playwright.sync_api import sync_playwright
B='http://127.0.0.1:8096'; fails=0
def ok(c,w,x=''):
    global fails; print(('ok   ' if c else 'FAIL ')+w+('' if c else f'  {x}')); fails+=0 if c else 1
with sync_playwright() as p:
    b=p.chromium.launch(executable_path='/usr/bin/google-chrome',args=['--no-sandbox']); pg=b.new_page(viewport={'width':1600,'height':950}); errs=[]; pg.on('pageerror',lambda e:errs.append(str(e)))
    pg.goto(B+'/'); pg.evaluate("() => fetch('/api/login',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({username:'admin',password:'admin'})})")
    pg.evaluate("localStorage.setItem('wp.look','calm'); localStorage.removeItem('wp-ui')"); pg.reload(); pg.wait_for_timeout(1500)
    pg.evaluate("location.hash='wall'"); pg.wait_for_timeout(2000); pg.add_style_tag(content='.restart{display:none!important}')
    pg.locator('[data-act=tab]').nth(2).click(); pg.wait_for_timeout(600)
    st=lambda: pg.request.get(B+'/api/state').json()
    # cell editor: 3x3 even, merge 4 top-left cells, split last cell in four
    pg.click('[data-act=quickl]'); pg.wait_for_timeout(300); pg.click('#qlEdit'); pg.wait_for_timeout(400)
    pg.fill('#ceC','3'); pg.fill('#ceR','3'); pg.click('#ceEven'); pg.wait_for_timeout(200)
    ok(pg.locator('.cecell').count()==9, 'Cell editor: an even 3 × 3 grid')
    a=pg.locator('.cecell').nth(0).bounding_box(); z=pg.locator('.cecell').nth(4).bounding_box()
    pg.mouse.move(a['x']+10,a['y']+10); pg.mouse.down(); pg.mouse.move(z['x']+z['width']-10,z['y']+z['height']-10,steps=8); pg.mouse.up(); pg.wait_for_timeout(200)
    ok(pg.locator('.cecell.on').count()==4 and not pg.locator('#ceMerge').is_disabled(), 'Dragging across four cells selects them, and Merge is offered')
    pg.click('#ceMerge'); pg.wait_for_timeout(200); ok(pg.locator('.cecell').count()==6, 'Merge: 4 cells become 1 (6 in all)')
    pg.locator('.cecell').nth(5).click(); pg.wait_for_timeout(100)
    ok(pg.locator('.cecell.on').count()==2 and pg.locator('#ceMerge').is_disabled(), 'Cells that do not make a rectangle cannot merge')
    pg.locator('.cecell').nth(5).click(); pg.wait_for_timeout(100); pg.click('#ceS4'); pg.wait_for_timeout(200); ok(pg.locator('.cecell').count()==9, 'Split in four: one cell becomes four')
    pg.click('#ceUndo'); pg.wait_for_timeout(100); ok(pg.locator('.cecell').count()==6, 'Undo in the editor')
    pg.screenshot(path='/tmp/R2-cell-editor.png')
    pg.check('#ceSave'); pg.click('#mok'); pg.wait_for_timeout(900)
    ok(pg.locator('#vw .gc').count()==6, 'Use this grid: the wall shows its 6 cells')
    pg.fill('#sgN','Ops 1 + 5'); pg.check('#sgD'); pg.click('#mok'); pg.wait_for_timeout(1000)
    gs=st()['walls'][0].get('grids') or []
    ok(len(gs)==1 and gs[0]['name']=='Ops 1 + 5' and gs[0]['default'] and len(gs[0]['cells'])==6, 'Saved with the wall, as its default grid', gs)
    # a second console sees it and uses it as its default grid
    c2=b.new_context(viewport={'width':1600,'height':950}); p2=c2.new_page(); p2.goto(B+'/'); p2.evaluate("() => fetch('/api/login',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({username:'admin',password:'admin'})})")
    p2.evaluate("localStorage.setItem('wp.look','calm')"); p2.reload(); p2.wait_for_timeout(1500)
    p2.evaluate("location.hash='wall'"); p2.wait_for_timeout(2000)
    ok(p2.locator('#vw .gc').count()==6, 'Another console uses the wall’s default grid')
    p2.click('[data-act=quickl]'); p2.wait_for_timeout(300); ok(p2.locator('[data-qls]').count()==1, 'Another console sees the saved grid in Quick layouts')
    p2.screenshot(path='/tmp/R2-saved-grids.png'); c2.close()
    # window styles: style the first window, save it, give it to another
    for sname in ('Colour bars','Motion test'):
        pg.locator(f'.src[data-pick] >> text="{sname}"').first.dblclick(); pg.wait_for_timeout(400)
    pg.locator('#vw .win').nth(0).click(); pg.wait_for_timeout(300)
    pg.check('#pBd'); pg.wait_for_timeout(300); pg.fill('#pBw','8'); pg.press('#pBw','Tab'); pg.wait_for_timeout(400)
    pg.click('#pStyleSave'); pg.wait_for_timeout(300); pg.fill('#stN','Alarm frame'); pg.click('#mok'); pg.wait_for_timeout(800)
    ok([x['name'] for x in st()['settings'].get('winStyles',[])]==['Alarm frame'], 'Save as style: kept for everyone', st()['settings'].get('winStyles'))
    pg.locator('#vw .win').nth(2).click(); pg.wait_for_timeout(300); pg.select_option('#pStyle', label='Alarm frame'); pg.wait_for_timeout(800)
    s=st(); lay=[l for l in s.get('allLayouts',s['layouts']) if l['name']=='Meeting room'][0]
    sty=[w for w in lay['wins'] if w.get('border') and w.get('borderW')==8]; ok(len(sty)>=2, 'Giving the style: the other window gets the same border', [(w.get('border'),w.get('borderW')) for w in lay['wins']])
    # the server: saving the wall's settings keeps its grids; bad cells are dropped
    wall=st()['wall']; r=pg.request.put(B+'/api/wall', data=wall); ok(r.status==200, 'Saving the wall settings works', r.status)
    ok(len(st()['walls'][0].get('grids') or [])==1, 'Saving the wall settings keeps the saved grids')
    r=pg.request.put(B+'/api/walls/main/grids', data={'grids':[{'name':'Bad','scope':'wall','cells':[[0,0,2,2],[0.5,0.5,'x',1]]},{'name':'','c':2,'r':2}]})
    gs=r.json().get('grids',[]) if r.status==200 else []
    ok(r.status in (200,400) and all(g['name'] for g in gs) and all(0<=v<=1 for g in gs for c in (g.get('cells') or []) for v in c), 'Bad grid data is refused or cleaned', (r.status, gs))
    pg.request.put(B+'/api/walls/main/grids', data={'grids':[]})
    ok(not errs, 'no script errors', errs); print('ALL OK' if not fails else f'{fails} FAILED'); b.close()
import sys; sys.exit(1 if fails else 0)
