# 23 Dec 2026: Wall Pro grid, round 3. Zoom (buttons, Ctrl + wheel, the overview map that pans, Fit); Live beside while
# a layout is edited in Preview; splitting a source into 2 × 2 windows with each part's crop, and Undo; a carousel
# window (a source cycle made from the window); two walls: the walls strip, a source dropped on the other wall (asks,
# Undo), a window moved to the other wall, and switching wall. On a fresh server (admin/admin) at http://127.0.0.1:8096.
from playwright.sync_api import sync_playwright
B='http://127.0.0.1:8096'; fails=0
def ok(c,w,x=''):
    global fails; print(('ok   ' if c else 'FAIL ')+w+('' if c else f'  {x}')); fails+=0 if c else 1
def c(pg,sel,n=0):
    bb=pg.locator(sel).nth(n).bounding_box(); return bb['x']+bb['width']/2, bb['y']+bb['height']/2
def mdrag(pg,a,b):
    pg.mouse.move(*a); pg.mouse.down(); pg.mouse.move(a[0]+8,a[1]+4,steps=2); pg.mouse.move(*b,steps=14); pg.wait_for_timeout(250); pg.mouse.up(); pg.wait_for_timeout(600)
with sync_playwright() as p:
    b=p.chromium.launch(executable_path='/usr/bin/google-chrome',args=['--no-sandbox']); pg=b.new_page(viewport={'width':1600,'height':950}); errs=[]; pg.on('pageerror',lambda e:errs.append(str(e)))
    pg.goto(B+'/'); pg.evaluate("() => fetch('/api/login',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({username:'admin',password:'admin'})})")
    if not any(w['name']=='Lobby wall' for w in pg.request.get(B+'/api/state').json()['walls']):
        pg.request.post(B+'/api/walls', data={'name':'Lobby wall','cols':2,'rows':1,'dw':1920,'dh':1080,'network':True,'bg':'#000000'})
    pg.evaluate("localStorage.setItem('wp.look','calm'); localStorage.removeItem('wp-ui'); localStorage.setItem('wp.wall','main')"); pg.reload(); pg.wait_for_timeout(1500)
    pg.evaluate("location.hash='wall'"); pg.wait_for_timeout(2000); pg.add_style_tag(content='.restart{display:none!important}')
    st=lambda: pg.request.get(B+'/api/state').json()
    def wins(lname=None, wall='main'):
        s=st(); w=[x for x in s['walls'] if x['id']==wall][0]; L=s.get('allLayouts',s['layouts']); l=[x for x in L if (x['name']==lname if lname else x['id']==w['onWall'])][0]
        nm={x['id']:x['name'] for x in s['sources']}; return [(nm.get(x['src']),x['x'],x['y'],x['w'],x['h'],x.get('crop')) for x in l['wins']]
    # zoom
    w0=pg.locator('#vw').bounding_box()['width']; pg.click('[data-zoom=in]'); pg.wait_for_timeout(300); w1=pg.locator('#vw').bounding_box()['width']
    ok(abs(w1/w0-1.5)<0.05 and pg.locator('#minimap').is_visible(), 'Zoom in: the wall is 1.5 × bigger and the overview map shows', (w0,w1))
    pg.mouse.move(*c(pg,'#stage')); pg.keyboard.down('Control'); pg.mouse.wheel(0,-200); pg.keyboard.up('Control'); pg.wait_for_timeout(300)
    ok(pg.locator('#vw').bounding_box()['width']>w1, 'Ctrl + wheel zooms in further')
    sl0=pg.evaluate("document.getElementById('stage').scrollLeft"); mm=pg.locator('#minimap').bounding_box(); pg.mouse.click(mm['x']+mm['width']-6, mm['y']+mm['height']/2); pg.wait_for_timeout(300)
    ok(pg.evaluate("document.getElementById('stage').scrollLeft")>sl0, 'Clicking the overview map pans the wall')
    pg.screenshot(path='/tmp/T3-zoom.png')
    pg.click('[data-zoom=fit]'); pg.wait_for_timeout(300); ok(abs(pg.locator('#vw').bounding_box()['width']-w0)<2 and not pg.locator('#minimap').is_visible(), 'Fit: back to the whole wall, map hidden')
    # live beside while editing another layout
    if pg.locator('#live').is_checked(): pg.uncheck('#live'); pg.wait_for_timeout(500)
    pg.locator('[data-act=tab]').nth(2).click(); pg.wait_for_timeout(600); pg.click('[data-zoom=live]'); pg.wait_for_timeout(700)
    ok(pg.locator('#livepip').is_visible() and 'Take' in pg.inner_text('#livepip'), 'Live beside: the wall now, with Take to wall, while editing another layout', pg.inner_text('#livepip') if pg.locator('#livepip').count() else '')
    pg.screenshot(path='/tmp/T3-live-beside.png')
    pg.click('[data-zoom=live]'); pg.wait_for_timeout(300); ok(not pg.locator('#livepip').is_visible(), 'Live beside turns off')
    pg.check('#live'); pg.wait_for_timeout(800)
    # split a source into 2 x 2
    for sname in ('Colour bars',):
        pg.locator(f'.src[data-pick] >> text="{sname}"').first.dblclick(); pg.wait_for_timeout(500)
    name=pg.locator('[data-act=tab].on').inner_text().strip()
    before=[x for x in wins(name) if x[0]=='Colour bars']
    pg.select_option('#pSplit','2x2'); pg.wait_for_timeout(900)
    parts=[x for x in wins(name) if x[0]=='Colour bars']
    ok(len(parts)==len(before)+3, 'Split 2 × 2: the window becomes four', parts)
    q=sorted(parts[-4:],key=lambda x:(x[2],x[1])) if len(parts)>=4 else []
    ok(q and [tuple(x[5]) for x in q]==[(0,0,50,50),(50,0,0,50),(0,50,50,0),(50,50,0,0)], 'Each part shows its quarter of the picture (crop)', [x[5] for x in q])
    pg.click('[data-act=undo]'); pg.wait_for_timeout(900); ok(len([x for x in wins(name) if x[0]=='Colour bars'])==len(before), 'Undo puts the one window back')
    # carousel
    pg.locator('#vw .win').last.click(); pg.wait_for_timeout(300); pg.click('#pCar'); pg.wait_for_timeout(300)
    for i in range(3):
        cb=pg.locator('#cyL [data-cy]').nth(i)
        if not cb.is_checked(): cb.check()
    pg.fill('#cyS','5'); pg.click('#mok'); pg.wait_for_timeout(1200)
    s=st(); cy=[x for x in s['sources'] if x['type']=='cycle']
    ok(cy and cy[-1]['interval']==5 and len(cy[-1]['items'])>=2, 'Carousel: a source cycle is made (5 s each)', cy[-1] if cy else None)
    ok(any(x[0]==cy[-1]['name'] for x in wins(name)), 'and the window shows it')
    # walls strip: drop a source onto the other wall
    ok(pg.locator('[data-wallthumb]').count()==2, 'Two walls: the walls strip shows both')
    pg.screenshot(path='/tmp/T3-walls.png')
    other=[x for x in st()['walls'] if x['id']!='main'][0]['id']; n0=len(wins(wall=other))
    sb=pg.locator('[data-dk=wsrc][data-dk-label="Motion test"]'); sb.scroll_into_view_if_needed()
    mdrag(pg, c(pg,'[data-dk=wsrc][data-dk-label="Motion test"]'), c(pg,f'[data-wallthumb="{other}"]'))
    t=pg.inner_text('.dkmenu') if pg.locator('.dkmenu').count() else ''
    ok('Copy to Lobby wall' in t, 'A source dropped on the other wall asks first', t[:100]); 
    if t: pg.locator('.dkmenu button').first.click(); pg.wait_for_timeout(1200)
    ok(len(wins(wall=other))==n0+1, 'It is on the other wall', wins(wall=other))
    pg.locator('.undotoast button').click(); pg.wait_for_timeout(1200); ok(len(wins(wall=other))==n0, 'Undo takes it off again')
    # a window dragged onto the other wall: move
    wb=pg.locator('#vw .win').first.bounding_box(); here0=len(wins(name))
    mdrag(pg,(wb['x']+wb['width']/2,wb['y']+wb['height']/2+12), c(pg,f'[data-wallthumb="{other}"]'))
    t=pg.inner_text('.dkmenu') if pg.locator('.dkmenu').count() else ''
    ok('Move to Lobby wall' in t, 'A window dropped on the other wall: copy or move', t[:120])
    if t: pg.locator('.dkmenu button').nth(1).click(); pg.wait_for_timeout(1500)
    ok(len(wins(wall=other))==n0+1 and len(wins(name))==here0-1, 'Move: it leaves this wall and is on the other', (len(wins(name)),here0))
    pg.click(f'[data-wallthumb="{other}"]'); pg.wait_for_timeout(1500)
    ok('Lobby wall' in pg.inner_text('#wallstrip .wthumb2.on'), 'Clicking the other wall works on it')
    ok(not errs, 'no script errors', errs); print('ALL OK' if not fails else f'{fails} FAILED'); b.close()
    import sys; sys.exit(1 if fails else 0)
