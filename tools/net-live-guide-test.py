#!/usr/bin/env python3
# 28 Dec 2026: runs every lesson of the Net Pro live guide on Net Pro's sample network, in English, Arabic and Chinese,
# pressing "Show me" when a step waits, and checks afterwards that the guide left nothing behind (its device, block,
# planned work). Net Pro must have the guide in it (tools/guide/net/export-to-netpro.py, then build Net Pro).
#   netpro -demo -data /tmp/np-test -port 9443 -http 9095 &   then   python3 tools/net-live-guide-test.py [en ar zh] [lesson ...]
import sys, time, os
from playwright.sync_api import sync_playwright
B=os.environ.get('B','http://127.0.0.1:9095')
LANGS = [a for a in sys.argv[1:] if a in ('en', 'ar', 'zh')] or ['en', 'ar', 'zh']; ids = [a for a in sys.argv[1:] if a not in LANGS] or 'overview ask incident finddev security device block report wall collect maint'.split()
with sync_playwright() as p:
    b=p.chromium.launch(executable_path='/usr/bin/google-chrome',args=['--no-sandbox','--use-gl=swiftshader','--enable-unsafe-swiftshader'])
    ctx=b.new_context(viewport={'width':1500,'height':1000}); pg=ctx.new_page(); errs=[]
    pg.on('pageerror', lambda e: errs.append(str(e)))
    pg.on('console', lambda m: errs.append(m.text) if m.type=='error' and 'Failed to load' not in m.text else None)
    pg.goto(B+'/'); pg.wait_for_timeout(1000); pg.fill('input[name=Name]','demo'); pg.fill('input[name=Pass]','demo-demo-demo'); pg.keyboard.press('Enter'); pg.wait_for_timeout(2000)
    fails = 0
    for lang in LANGS:
     for lid in ids:
         pg.goto(B+f'/guide/net/live.html?lesson={lid}&lang={lang}'); pg.wait_for_function('window.LIVE_READY', timeout=20000); pg.wait_for_timeout(1500)
         try: pg.click('#go', timeout=8000)
         except Exception as e: fails += 1; print('FAIL', lang, lid, 'no start', pg.evaluate("()=>document.querySelector('#gP')?.textContent")); continue
         t0=time.time(); last=None; stuck=0
         while time.time()-t0 < 150:
             v = pg.evaluate("() => [LIVE.view, LIVE.step]")
             if v[0]=='done': break
             if v[0]=='lesson':
                 if last==v[1]: stuck+=1
                 else: stuck=0; last=v[1]
                 if stuck==6 or (stuck>6 and stuck%14==0):
                     for bid in ['#show','#manual']:
                         try:
                             if pg.locator(bid).count(): pg.click(bid, timeout=3000); break
                         except Exception: pass
                 if stuck>60: break
             pg.wait_for_timeout(500)
         v = pg.evaluate("() => [LIVE.view, LIVE.step, document.querySelector('#sayBox')?.textContent || '']")
         if v[0]=='done': pg.locator('#quiz button[data-i="0"]').click(); pg.wait_for_timeout(300)
         fails += v[0] != 'done'; print(('ok  ' if v[0]=='done' else 'FAIL'), lang, lid, v[:2], '' if v[0]=='done' else v[2][:120], flush=True)
         pass
    left = pg.evaluate("""async () => { const g = u => fetch(u).then(r => r.json()); const d = await g('/api/devices'), bl = await g('/api/blocks'), s = await g('/api/settings');
      return { dev: d.filter(x => x.ip === '192.0.2.10').length, blk: bl.blocks.filter(x => x.ip === '192.0.2.66' && x.status === 'active').length, maint: s.maint.filter(m => /🧪/.test(m.name)).length } }""")
    print('left behind', left); fails += sum(left.values()) + len(errs)
    print('errors', errs[:8]); b.close()
print('ALL OK' if not fails else f'FAILS {fails}'); sys.exit(1 if fails else 0)
