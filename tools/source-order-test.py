# 1 Jan 2027 (Adipoly: "arrange the sources up and down … show the inputs on top"): one order of the sources for everyone.
# Drag on the Sources page and in the Wall page's list, the move menu, inputs on top, Undo; layouts, windows and the
# sources themselves do not change. On a fresh server (admin/admin) at http://127.0.0.1:8096.
import json, os, subprocess, time
from playwright.sync_api import sync_playwright
B='http://127.0.0.1:8096'
fails=0
def ok(c,w,x=''):
    global fails; print(('ok   ' if c else 'FAIL ')+w+('' if c else f'  {x}')); fails+=0 if c else 1
with sync_playwright() as p:
    b=p.chromium.launch(executable_path='/usr/bin/google-chrome',args=['--no-sandbox']); pg=b.new_page(viewport={'width':1600,'height':950}); errs=[]; pg.on('pageerror',lambda e:errs.append(str(e)))
    pg.goto(B+'/'); pg.evaluate("() => fetch('/api/login',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({username:'admin',password:'admin'})})")
    api=pg.request; st=lambda: api.get(B+'/api/state').json()
    for n in ('Zeta cam','Alpha cam','Mid cam'): assert api.post(B+'/api/sources',data={'name':n,'type':'stream','addr':'rtsp://127.0.0.1/'+n[0]}).ok
    for n in (10,2,1): r=api.post(B+'/api/sources',data={'name':f'Input {n}','type':'hdmi','addr':f'Fake {n}'}); print('   input',n,r.status)
    fixed=lambda: json.dumps([[{k:v for k,v in l.items()} for l in st()['layouts']], st()['wall'], sorted([s['id'],s['name'],s['addr'],s.get('folder')] for s in st()['sources'])],sort_keys=True)
    ids=lambda: [s['id'] for s in st()['sources']]; names=lambda: [s['name'] for s in st()['sources']]
    orig=ids(); before=fixed()
    put=lambda d: api.put(B+'/api/sources/order',data=d)
    # the server: only the given ones change places
    r=put({'ids':[orig[4],orig[1],'nope']}); ok(r.ok and ids()==[orig[0],orig[4],orig[2],orig[3],orig[1]]+orig[5:],'Two sources change places, the others stay',ids())
    ok(put({'x':1}).status==400,'A wrong request is refused'); put({'reset':True}); ok(ids()==orig,'Back to the original order')
    new=api.post(B+'/api/sources',data={'name':'Late cam','type':'stream','addr':'rtsp://127.0.0.1/l'}).json()['id']; orig=ids(); before=fixed()
    # the Sources page
    pg.evaluate("localStorage.removeItem('wp-ui')"); pg.reload(); pg.wait_for_timeout(1500); pg.add_style_tag(content='.restart{display:none!important}')
    pg.evaluate("location.hash='sources'"); pg.wait_for_timeout(1500)
    rows=lambda: pg.eval_on_selector_all('#stb tr[data-sid]','x=>x.map(r=>r.dataset.sid)')
    ok(rows()==orig,'The page lists the original order')
    act=lambda id,a: (pg.locator(f'#stb tr[data-sid="{id}"] details.more summary').click(), pg.wait_for_timeout(200), pg.locator(f'#stb tr[data-sid="{id}"] [data-act={a}]').click(), pg.wait_for_timeout(700))
    act(orig[3],'srctop'); ok(ids()[0]==orig[3] and rows()==ids(),'Move to top',ids())
    act(orig[3],'srcdown'); ok(ids()[1]==orig[3],'Move down'); act(orig[3],'srcup'); ok(ids()[0]==orig[3],'Move up')
    ok(pg.locator(f'#stb tr[data-sid="{orig[3]}"] [data-act=srcup]').is_disabled(),'The first one cannot go further up')
    act(orig[3],'srcbottom'); ok(ids()[-1]==orig[3],'Move to bottom')
    put({'reset':True}); pg.wait_for_timeout(700)
    g=pg.locator(f'#stb tr[data-sid="{orig[2]}"] .dgdrag').bounding_box(); t=pg.locator(f'#stb tr[data-sid="{orig[0]}"]').bounding_box()
    pg.mouse.move(g['x']+6,g['y']+8); pg.mouse.down(); pg.mouse.move(g['x']+6,t['y']+t['height']/2+4,steps=8); pg.mouse.move(g['x']+6,t['y']+6,steps=6); pg.wait_for_timeout(400); pg.mouse.up(); pg.wait_for_timeout(1000)
    ok(ids()[:3]==[orig[2],orig[0],orig[1]],'Dragged by its grip to the top',names()[:4])
    if os.environ.get('SHOT'): pg.screenshot(path='/tmp/so-sources.png')
    pg.locator('.undotoast button').click(); pg.wait_for_timeout(700); ok(ids()==orig,'Undo puts it back')
    pg.locator('details.more:has([data-act=srcinputs]) summary').click(); pg.wait_for_timeout(200)
    if pg.locator('[data-act=srcinputs]').is_enabled():
        pg.locator('[data-act=srcinputs]').click(); pg.wait_for_timeout(700); s=st()['sources']; h=[x['name'] for x in s if x['type']=='hdmi']; ok([x['name'] for x in s[:len(h)]]==h and h[:2]==['Input 1','Input 2'] ,'Inputs on top in number order',names())
        ok([x['id'] for x in s if x['type']!='hdmi']==[x for x in orig if x in {y['id'] for y in s if y['type']!='hdmi'}],'the others keep their order')
    else: pg.keyboard.press('Escape'); print('   (no capture inputs here)')
    # favourites stay first and do not move the others
    put({'reset':True}); api.post(B+'/api/me/favs',data={'id':orig[5],'on':True}); pg.reload(); pg.wait_for_timeout(2000)
    ok(rows()[0]==orig[5],'A favourite is listed first'); act(orig[3],'srcup'); w=orig[:]; w[2],w[3]=w[3],w[2]; ok(ids()==w,'Move up next to a favourite moves only that one',ids()); put({'reset':True})
    api.post(B+'/api/me/favs',data={'id':orig[5],'on':False})
    # the Wall page's list: drop in the list arranges, drop on the wall opens as before
    pg.reload(); pg.wait_for_timeout(1000); pg.evaluate("location.hash='wall'"); pg.wait_for_timeout(2000); pg.add_style_tag(content='.restart{display:none!important}')
    wl=lambda: pg.eval_on_selector_all('#srclist .src','x=>x.map(r=>r.dataset.pick)'); v=wl()
    a=pg.locator('#srclist .src').nth(3).bounding_box(); t=pg.locator('#srclist .src').nth(0).bounding_box()
    pg.mouse.move(a['x']+80,a['y']+12); pg.mouse.down(); pg.mouse.move(a['x']+80,t['y']+40,steps=8); pg.mouse.move(a['x']+80,t['y']+4,steps=5); pg.wait_for_timeout(300)
    if os.environ.get('SHOT'): pg.screenshot(path='/tmp/so-wall.png')
    pg.mouse.up(); pg.wait_for_timeout(1000); ok(wl()==[v[3],v[0],v[1],v[2]]+v[4:],'Dropped higher in the Wall page list it moves there',wl()[:5])
    ok(fixed()==before,'Layouts, windows, the wall and the sources themselves did not change')
    pg.evaluate("location.hash='routing'"); pg.wait_for_timeout(1200); o=ids()
    ok(not errs,'no page errors',errs)
    if os.environ.get('WALLPRO_RESTART_CMD'):
        subprocess.run('pkill -f [W]allPro.Server.dll; sleep 2; '+os.environ['WALLPRO_RESTART_CMD'],shell=True)
        for i in range(40):
            try:
                if api.get(B+'/signage').ok: break
            except Exception: pass
            time.sleep(1)
        api.post(B+'/api/login',data={'username':'admin','password':'admin'}); ok(ids()==o,'The order is kept after a restart',ids())
    b.close()
print('ALL OK' if not fails else f'{fails} FAILED'); raise SystemExit(1 if fails else 0)
