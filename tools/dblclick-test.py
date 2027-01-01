# 1 Jan 2027 (Adipoly): double-click steps. A source smaller than its grid cell: cell, display, full wall, back to its
# display, back to its cell, and round again. It is in front while enlarged; locked windows stay; Shift = the free space.
# On a fresh server (admin/admin) at http://127.0.0.1:8096.
import json
from playwright.sync_api import sync_playwright
B='http://127.0.0.1:8096'; fails=0
def ok(c,w,x=''):
    global fails; print(('ok   ' if c else 'FAIL ')+w+('' if c else f'  {x}')); fails+=0 if c else 1
with sync_playwright() as p:
    b=p.chromium.launch(executable_path='/usr/bin/google-chrome',args=['--no-sandbox']); pg=b.new_page(viewport={'width':1600,'height':950}); errs=[]; pg.on('pageerror',lambda e:errs.append(str(e)))
    pg.goto(B+'/'); pg.evaluate("() => fetch('/api/login',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({username:'admin',password:'admin'})})")
    api=pg.request; st=lambda: api.get(B+'/api/state').json(); s=st(); W=s['wall']; dw,dh,cols,rows=W['dw'],W['dh'],W['cols'],W['rows']; print('   wall',cols,'x',rows,dw,dh)
    src=[x['id'] for x in s['sources']][:3]; d=cols*rows-1; ox,oy=(d%cols)*dw,(d//cols)*dh   # the last display, so that "the middle of the wall" would be wrong
    lay=dict(s['layouts'][0]); lid=lay['id']
    wins=[{'id':'a','src':src[0],'x':ox+60,'y':oy+50,'w':500,'h':300,'z':1},{'id':'b','src':src[1],'x':ox+dw/2,'y':oy,'w':dw/2,'h':dh/2,'z':2},{'id':'c','src':src[2],'x':0,'y':0,'w':dw,'h':dh,'z':3}]
    r=api.put(f'{B}/api/layouts/{lid}',data={**lay,'wins':wins}); print('   layout',r.status)
    def load(grid):
        pg.evaluate("g=>{localStorage.setItem('wp.look','calm');localStorage.removeItem('wp.dblsteps');localStorage.removeItem('wp.prevpos')}",None); pg.evaluate("location.hash='wall'"); pg.reload(); pg.wait_for_timeout(2000); pg.add_style_tag(content='.restart{display:none!important}')
        pg.locator('[data-act=tab]').first.click(); pg.wait_for_timeout(700)
        if grid: pg.click('[data-act=quickl]'); pg.wait_for_timeout(300); pg.select_option('#qlS','each'); pg.click('[data-ql="2x2"]'); pg.wait_for_timeout(900); put(wins)
    def put(ws): x=[l for l in st()['layouts'] if l['id']==lid][0]; r=api.put(f'{B}/api/layouts/{lid}',data={**x,'wins':ws}); assert r.ok,r.text(); pg.wait_for_timeout(900)
    win=lambda i='a': [w for w in [l for l in st()['layouts'] if l['id']==lid][0]['wins'] if w['id']==i][0]
    at=lambda i='a': tuple(round(win(i)[k]) for k in 'xywh')
    def dbl(i='a',mod=None):
        e=pg.locator(f'#vw .win[data-w="{i}"]'); bb=e.bounding_box(); x,y=bb['x']+bb['width']*.3,bb['y']+bb['height']*.6
        if mod: pg.keyboard.down(mod)
        pg.mouse.dblclick(x,y)
        if mod: pg.keyboard.up(mod)
        pg.wait_for_timeout(900)
    load(True)
    cell,disp,wall=(ox,oy,dw/2,dh/2),(ox,oy,dw,dh),(0,0,cols*dw,rows*dh); cell=tuple(round(v) for v in cell)
    ok(at()==(ox+60,oy+50,500,300),'starts smaller than its cell',at())
    dbl(); ok(at()==cell,'1st: fills its own grid cell only',at()); z0=win()['z']
    dbl(); ok(at()==disp and win()['z']>win('b')['z'],'2nd: fills its display, in front',(at(),win()['z']))
    dbl(); ok(at()==wall,'3rd: fills the entire wall',at())
    dbl(); ok(at()==disp,'4th: back to the display it came from',at())
    dbl(); ok(at()==cell and win()['z']==z0,'5th: back to its cell, in the order it had',(at(),win()['z'],z0))
    dbl(); ok(at()==disp,'6th: and round again',at()); dbl(); ok(at()==wall,'7th: the wall again',at())
    pg.reload(); pg.wait_for_timeout(2000); pg.add_style_tag(content='.restart{display:none!important}'); pg.locator('[data-act=tab]').first.click(); pg.wait_for_timeout(700)
    dbl(); ok(at()==disp,'after reloading the page it still knows its display',at())
    pg.click('[data-act=undo]') if pg.locator('[data-act=undo]').first.is_enabled() else None; pg.wait_for_timeout(700); ok(at()==wall,'Undo is one step',at())
    ok(at('b')==tuple(round(v) for v in (ox+dw/2,oy,dw/2,dh/2)) and at('c')==(0,0,dw,dh),'the other windows did not move')
    put([dict(wins[0],x=ox,y=oy,w=dw/2,h=dh/2)]+wins[1:]); dbl(); ok(at()==disp,'already filling its cell: the first step is its display',at())
    put([dict(wins[0],x=ox+100,y=oy+50,w=dw*.3,h=dh*.8)]+wins[1:]); dbl(); ok(at()==(ox,oy,round(dw/2),dh),'over two cells: fills those two',at())
    put([dict(wins[0],locked=True)]+wins[1:]); dbl(); ok(at()==(ox+60,oy+50,500,300),'a locked window stays',at())
    put([wins[0]]+wins[2:]); dbl(mod='Shift'); fr=at(); ok(fr[2]*fr[3]>=dw*dh and at('c')==(0,0,dw,dh),'Shift: fills the free space around it',fr); dbl(mod='Shift'); ok(at()==(ox+60,oy+50,500,300),'Shift again: back where it was',at())
    # no grid: display, wall, display
    pg.evaluate("localStorage.clear()"); put(wins); load(False)
    ok(not pg.locator('#vw .gc').count(),'no grid on the wall now')
    dbl(); ok(at()==disp,'no grid, 1st: its display',at()); dbl(); ok(at()==wall,'2nd: the entire wall',at()); dbl(); ok(at()==disp,'3rd: back to its display',at())
    ok(not errs,'no page errors',errs); b.close()
print('ALL OK' if not fails else f'{fails} FAILED'); raise SystemExit(1 if fails else 0)
