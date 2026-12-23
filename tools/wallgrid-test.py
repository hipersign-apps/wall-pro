# 23 Dec 2026: Wall Pro grid, round 1. The quick-layout gallery (1 big + 5, 2 × 2 in each display) and Undo; the size
# while moving; Tidy; swapping two windows (let go over another, and Swap places with two selected); Fill empty cells;
# where a source dragged over the wall will go. On a fresh server (admin/admin) at http://127.0.0.1:8096.
from playwright.sync_api import sync_playwright
B='http://127.0.0.1:8096'
fails=0
def ok(c,w,x=''):
    global fails; print(('ok   ' if c else 'FAIL ')+w+('' if c else f'  {x}')); fails+=0 if c else 1
with sync_playwright() as p:
    b=p.chromium.launch(executable_path='/usr/bin/google-chrome',args=['--no-sandbox']); pg=b.new_page(viewport={'width':1600,'height':950}); errs=[]; pg.on('pageerror',lambda e:errs.append(str(e)))
    pg.goto(B+'/'); pg.evaluate("() => fetch('/api/login',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({username:'admin',password:'admin'})})")
    pg.evaluate("localStorage.setItem('wp.look','calm'); localStorage.removeItem('wp-ui')"); pg.reload(); pg.wait_for_timeout(1500)
    pg.evaluate("location.hash='wall'"); pg.wait_for_timeout(2000)
    pg.add_style_tag(content='.restart{display:none!important}')
    pg.locator('[data-act=tab]').nth(2).click(); pg.wait_for_timeout(800)   # a layout that is not on the wall
    name=pg.locator('[data-act=tab].on').inner_text(); print('editing', name)
    st=lambda: pg.request.get(B+'/api/state').json()
    def L():
        s=st(); lid=[l for l in s.get('allLayouts',s['layouts']) if l['name'].strip()==name.strip()][0]; nm={x['id']:x['name'] for x in s['sources']}
        return [(nm.get(w['src']),w['x'],w['y'],w['w'],w['h']) for w in lid['wins']]
    w0=L(); print('windows', w0)
    if len(w0)<4:
        for sname in ('Colour bars','Motion test','Alignment grid'):
            pg.locator(f'.src[data-pick] >> text="{sname}"').first.dblclick(); pg.wait_for_timeout(400)
        w0=L(); print('windows now', w0)
    pg.click('[data-act=quickl]'); pg.wait_for_timeout(400)
    ok(pg.locator('.qlbtn').count()==12, 'Quick layouts: 12 layouts in the gallery')
    pg.click('[data-ql="1p5"]'); pg.wait_for_timeout(1200); w1=L()
    big=max(w1,key=lambda x:x[3]*x[4]); ok((big[3],big[4])==(2560,1440) and (big[1],big[2])==(0,0), '1 big + 5: the biggest window takes the big cell', w1)
    ok(pg.locator('#vw .gc').count()==6, '1 big + 5: its six cells are drawn on the wall')
    pg.click('[data-act=undo]'); pg.wait_for_timeout(1000); ok(sorted(L())==sorted(w0), 'Undo puts the windows back', L())
    pg.click('[data-act=quickl]'); pg.wait_for_timeout(300); pg.select_option('#qlS','each'); pg.click('[data-ql="2x2"]'); pg.wait_for_timeout(1000)
    ok(all(x[3]==960 and x[4]==540 for x in L()), '2 × 2 in each display: windows become quarter-display cells', L())
    # tidy: nudge one window off and tidy (snapping off, so it can be anywhere)
    pg.select_option('#snap','off'); pg.wait_for_timeout(300)
    win=pg.locator('#vw .win').first; bb=win.bounding_box(); pg.mouse.move(bb['x']+bb['width']/2,bb['y']+bb['height']/2+10); pg.mouse.down()
    pg.keyboard.down('Alt'); pg.mouse.move(bb['x']+bb['width']/2+23,bb['y']+bb['height']/2+19,steps=8); pg.wait_for_timeout(150)
    chip=pg.locator('#vw .szchip').inner_text() if pg.locator('#vw .szchip').count() else None
    pg.mouse.up(); pg.keyboard.up('Alt'); pg.wait_for_timeout(800)
    ok(chip and 'display' in chip and '960 × 540' in chip, 'While moving: the size shows (displays and pixels)', chip)
    off=[x for x in L() if x[1]%960 or x[2]%540]; ok(len(off)==1, 'A window moved freely is off the grid', L())
    pg.select_option('#snap','grid'); pg.click('[data-act=quickl]'); pg.wait_for_timeout(300); pg.click('#qlTidy'); pg.wait_for_timeout(1000)
    ok(not [x for x in L() if x[1]%960 or x[2]%540], 'Tidy moves it back into the grid', L())
    # swap two windows by moving one onto the other
    ws=pg.locator('#vw .win'); a=ws.nth(0).bounding_box(); t=ws.nth(1).bounding_box(); before=L()
    pg.mouse.move(a['x']+a['width']/2,a['y']+a['height']/2+10); pg.mouse.down(); pg.mouse.move(t['x']+t['width']/2,t['y']+t['height']/2,steps=12); pg.mouse.up(); pg.wait_for_timeout(500)
    ok(pg.locator('#stage .swapoffer').count()==1, 'A window let go over another offers to swap places', pg.locator('#stage .swapoffer').count())
    pg.screenshot(path='/tmp/g-swapoffer.png')
    pg.click('#stage .swapoffer'); pg.wait_for_timeout(1000); aft=L()
    pos=lambda l:{x[0]:(x[1],x[2]) for x in l}
    pb,pa=pos(before),pos(aft); swapped=[k for k in pb if pb[k]!=pa.get(k)]
    ok(len(swapped)==2 and pa[swapped[0]]==pb[swapped[1]] and pa[swapped[1]]==pb[swapped[0]], 'Swap: the two windows exchange places', (before,aft))
    # fill empty cells
    pg.click('[data-act=quickl]'); pg.wait_for_timeout(300); pg.click('[data-ql="3x3"]'); pg.wait_for_timeout(800); n0=len(L())
    pg.click('[data-act=quickl]'); pg.wait_for_timeout(300); pg.click('#qlFill'); pg.wait_for_timeout(400)
    for i in range(3): pg.locator('#feL [data-fe]').nth(i).check()
    pg.click('#mok'); pg.wait_for_timeout(1000); ok(len(L())==n0+3, 'Fill empty cells adds the ticked sources into empty cells', len(L()))
    # drop preview while dragging a source
    s1=pg.locator('[data-dk=wsrc]').nth(5); s1.scroll_into_view_if_needed(); sb=s1.bounding_box(); vw=pg.locator('#vw').bounding_box()
    pg.mouse.move(sb['x']+20,sb['y']+sb['height']/2); pg.mouse.down(); pg.mouse.move(sb['x']+30,sb['y']+sb['height']/2,steps=3); pg.mouse.move(vw['x']+vw['width']*0.9,vw['y']+vw['height']*0.9,steps=12); pg.wait_for_timeout(300)
    pv=pg.locator('#vw .dropprev').inner_text() if pg.locator('#vw .dropprev').count() else None; pg.screenshot(path='/tmp/g-dropprev.png')
    ok(pv and 'Cell' in pv, 'While dragging a source: the cell it will fill lights up', pv)
    pg.keyboard.press('Escape'); pg.mouse.up(); pg.wait_for_timeout(500); ok(pg.locator('#vw .dropprev').count()==0, 'The highlight goes when the drag ends')
    # two selected: Swap places in the selection panel
    ws=pg.locator('#vw .win'); before=L(); ws.nth(0).click(); ws.nth(1).click(modifiers=['Shift']); pg.wait_for_timeout(300)
    ok(pg.locator('[data-act=swapsel]').count()==1, 'Two windows selected: Swap places is offered')
    pg.click('[data-act=swapsel]'); pg.wait_for_timeout(1000); aft=L(); ch=[i for i in range(len(before)) if before[i][1:3]!=aft[i][1:3]]
    ok(len(ch)==2 and aft[ch[0]][1:3]==before[ch[1]][1:3] and aft[ch[1]][1:3]==before[ch[0]][1:3], 'Swap places exchanges the two', (before,aft))
    ok(not errs, 'no script errors', errs)
    print('errors', errs); print('ALL OK' if not fails else f'{fails} FAILED'); b.close()
import sys; sys.exit(1 if fails else 0)
