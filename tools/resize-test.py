# 1 Jan 2027: a window put on one display can be made smaller and bigger by its corners with every "Snap to" setting (it
# jumped back to a whole display), the corner still catches on the snap lines, and Alt places it freely.
# On a fresh server (admin/admin) at http://127.0.0.1:8096.
from playwright.sync_api import sync_playwright
B='http://127.0.0.1:8096'
fails=0
def ok(c,w,x=''):
    global fails; print(('ok   ' if c else 'FAIL ')+w+('' if c else f'  {x}')); fails+=0 if c else 1
with sync_playwright() as p:
    b=p.chromium.launch(executable_path='/usr/bin/google-chrome',args=['--no-sandbox']); pg=b.new_page(viewport={'width':1600,'height':950}); errs=[]; pg.on('pageerror',lambda e:errs.append(str(e)))
    pg.goto(B+'/'); pg.evaluate("() => fetch('/api/login',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({username:'admin',password:'admin'})})")
    pg.evaluate("localStorage.removeItem('wp-ui')"); pg.reload(); pg.wait_for_timeout(1500)
    pg.evaluate("location.hash='wall'"); pg.wait_for_timeout(2000)
    pg.add_style_tag(content='.restart{display:none!important}')
    pg.locator('[data-act=tab]').nth(2).click(); pg.wait_for_timeout(800)
    name=pg.locator('[data-act=tab].on').inner_text().strip(); api=pg.request
    lay=lambda: next(l for l in (lambda s: s.get('allLayouts',s['layouts']))(api.get(B+'/api/state').json()) if l['name'].strip()==name)
    wall=api.get(B+'/api/state').json()['wall']; dw,dh,cols=wall['dw'],wall['dh'],wall['cols']
    def place():
        l=lay(); w=dict(l['wins'][0]); w.update(x=0,y=0,w=dw,h=dh,locked=False,group=None); l['wins']=[w]
        r=api.put(B+'/api/layouts/'+l['id'],data=l); assert r.ok, r.text()
        pg.wait_for_timeout(900); v=pg.locator('#vw .win').first.bounding_box(); pg.mouse.click(v['x']+v['width']/2,v['y']+v['height']/2); pg.wait_for_timeout(400)
    def size(): w=lay()['wins'][0]; return [w['x'],w['y'],w['w'],w['h']]
    def drag(fx,fy,alt=False):   # the bottom right corner to this part of a display
        h=pg.locator('#vw .win.sel .hd.se').bounding_box(); v=pg.locator('#vw').bounding_box(); s=v['width']/(dw*cols); g=size()
        x,y=h['x']+h['width']/2,h['y']+h['height']/2
        if alt: pg.keyboard.down('Alt')
        pg.mouse.move(x,y); pg.mouse.down(); pg.mouse.move(x+(fx*dw-g[2])*s,y+(fy*dh-g[3])*s,steps=10); pg.mouse.up()
        if alt: pg.keyboard.up('Alt')
        pg.wait_for_timeout(900)
    near=lambda a,f,d: abs(a-f*d)<=d*.02
    for snap in ('display','half','quarter','off'):
        pg.select_option('#snap',snap); place(); drag(.7,.66); g=size()
        ok(near(g[2],.7,dw) and near(g[3],.66,dh), f'Snap "{snap}": a one-display window gets the size it is pulled to', g)
    pg.select_option('#snap','half'); place(); drag(.515,.49); g=size(); ok(g[2]==dw/2 and g[3]==dh/2, 'Near a half the corner catches on it', g)
    pg.select_option('#snap','display'); place(); drag(1.4,1.3); g=size(); ok(near(g[2],1.4,dw) and near(g[3],1.3,dh), 'and it can grow over the next displays', g)
    pg.select_option('#snap','half'); place(); drag(.515,.515,True); g=size(); ok(g[2]!=dw/2 and near(g[2],.515,dw), 'Alt: no snapping', g)
    pg.reload(); pg.wait_for_timeout(2500); ok(not errs,'no page errors',errs)
    b.close()
print('ALL OK' if not fails else f'{fails} FAILED'); raise SystemExit(1 if fails else 0)
