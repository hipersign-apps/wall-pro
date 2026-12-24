# Helpers to capture the console for the manual: sign in, open a page, mark what to point at.
import json, os
import os
HERE = os.path.dirname(os.path.abspath(__file__)); WORK = os.environ.get('GUIDE_WORK', '/tmp/guide-work')
from playwright.sync_api import sync_playwright
B = 'http://127.0.0.1:8096'; PW = 'Manual-demo-2026!'; OUT = os.path.join(WORK, 'shots'); os.makedirs(OUT, exist_ok=True)
HIDE = '.restart{display:none!important}'
META = {}

def start(p, w=1440, h=900, look='calm'):
    b = p.chromium.launch(executable_path='/usr/bin/google-chrome', args=['--no-sandbox'])
    ctx = b.new_context(viewport={'width': w, 'height': h}, device_scale_factor=1)
    pg = ctx.new_page(); pg.errs = []; pg.on('pageerror', lambda e: pg.errs.append(str(e)))
    pg.goto(B + '/'); pg.evaluate("pw => fetch('/api/login',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({username:'admin',password:pw})})", PW)
    pg.evaluate(f"() => {{ localStorage.setItem('wp.look','{look}'); localStorage.setItem('wp-lang','en'); }}"); pg.reload(); pg.wait_for_timeout(1800)
    return b, pg

def go(pg, hash_, wait=2200):
    pg.evaluate("h => location.hash = h", hash_); pg.wait_for_timeout(wait); pg.add_style_tag(content=HIDE); pg.mouse.move(2, 2)

def boxes(pg, sels):
    """Positions (in % of the picture) of the elements to number, in order. sels: list of (label, selector or locator)."""
    out = []
    for lab, sel in sels:
        loc = pg.locator(sel).first if isinstance(sel, str) else sel
        try: bb = loc.bounding_box()
        except Exception: bb = None
        if not bb: print('  missing:', lab, sel); continue
        vw, vh = pg.viewport_size['width'], pg.viewport_size['height']
        out.append({'n': len(out) + 1, 'label': lab, 'x': round(bb['x'] / vw * 100, 2), 'y': round(bb['y'] / vh * 100, 2), 'w': round(bb['width'] / vw * 100, 2), 'h': round(bb['height'] / vh * 100, 2)})
    return out

def shot(pg, name, sels=(), clip=None):
    marks = boxes(pg, sels)
    pg.screenshot(path=f'{OUT}/{name}.png', clip=clip)
    META[name] = {'marks': marks, 'w': pg.viewport_size['width'], 'h': pg.viewport_size['height']}
    print('shot', name, len(marks), 'marks')

def save_meta():
    old = {}
    if os.path.exists(f'{OUT}/meta.json'): old = json.load(open(f'{OUT}/meta.json'))
    old.update(META); json.dump(old, open(f'{OUT}/meta.json', 'w'), indent=1)
