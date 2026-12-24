# Helpers to capture the console for the manual: sign in, open a page, mark what to point at.
import json, os, re
import os
HERE = os.path.dirname(os.path.abspath(__file__)); WORK = os.environ.get('GUIDE_WORK', '/tmp/guide-work')
from playwright.sync_api import sync_playwright
B = 'http://127.0.0.1:8096'; PW = 'Manual-demo-2026!'; OUT = os.path.join(WORK, 'shots-' + os.environ.get('GUIDE_LANG', 'en')); os.makedirs(OUT, exist_ok=True)
HIDE = '.restart{display:none!important}'
LANG = os.environ.get('GUIDE_LANG', 'en')   # the console language the pictures are taken in
META = {}

def start(p, w=1440, h=900, look='calm'):
    b = p.chromium.launch(executable_path='/usr/bin/google-chrome', args=['--no-sandbox'])
    ctx = b.new_context(viewport={'width': w, 'height': h}, device_scale_factor=1)
    pg = ctx.new_page(); pg.errs = []; pg.on('pageerror', lambda e: pg.errs.append(str(e)))
    pg.goto(B + '/'); pg.evaluate("pw => fetch('/api/login',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({username:'admin',password:pw})})", PW)
    pg.evaluate(f"() => {{ localStorage.setItem('wp.look','{look}'); localStorage.setItem('wp-lang','{LANG}'); }}"); pg.reload(); pg.wait_for_timeout(1800)
    return b, pg

def go(pg, hash_, wait=2200):
    pg.evaluate("h => location.hash = h", hash_); pg.wait_for_timeout(wait); pg.add_style_tag(content=HIDE); pg.mouse.move(2, 2)

_D = None
DATA = {'Downtown · Window', 'Downtown · Menu board', 'Summer drinks', 'Winter offers', 'Order help kiosk', 'Lobby L-bar', 'Breakfast hours', 'Oasis summer bottles', 'Marina · Window', 'Marina'}
def T(pg, s):
    """An English console label (or the start of one) as the console shows it in LANG, from the console's dictionary.
    Names of the demo data stay as they are. A part of a label is looked up as the shortest label that contains it."""
    global _D
    if LANG == 'en' or s in DATA: return s
    if _D is None: _D = json.load(open(os.path.join(HERE, '..', '..', 'console', 'i18n', LANG + '.json'), encoding='utf-8')).get('exact', {})
    if s in _D: return _D[s]
    k = sorted((k for k in _D if s.lower() in k.lower()), key=len)
    if not k: return s
    t = _D[k[0]]
    if k[0].lower().startswith(s.lower()) and len(s) < len(k[0]):   # the same start of the translated label, as far as the words go
        return t
    return t
def L(pg, sel):
    """A selector with its English label texts in the console's language."""
    if LANG == 'en' or not isinstance(sel, str): return sel
    sel = re.sub(r'(has-text|:text-is|:text)\("([^"]+)"\)', lambda m: m.group(1) + '("' + T(pg, m.group(2)).replace('"', '\\"') + '")', sel)
    sel = re.sub(r'(placeholder\*?=)"([^"]+)"', lambda m: m.group(1) + '"' + T(pg, m.group(2)).replace('"', '\\"') + '"', sel)   # a search box's words
    sel = re.sub(r'text=/([^/$]+)\$/', lambda m: 'text=/' + re.escape(T(pg, m.group(1))) + '$/', sel)
    return re.sub(r'(^|, )text=(?!/)([^>]+?)(?=( >>|$))', lambda m: m.group(1) + 'text=' + T(pg, m.group(2).strip()), sel)
def missing(pg):
    try: return pg.evaluate("() => window.I18N ? [...I18N.missing] : []")
    except Exception: return []
MISSING = set()
def boxes(pg, sels):
    """Positions (in % of the picture) of the elements to number, in order. sels: list of (label, selector or locator)."""
    out = []
    for lab, sel in sels:
        loc = pg.locator(L(pg, sel)).first if isinstance(sel, str) else sel
        try: bb = loc.bounding_box()
        except Exception: bb = None
        if not bb: print('  missing:', lab, sel); continue
        vw, vh = pg.viewport_size['width'], pg.viewport_size['height']
        out.append({'n': len(out) + 1, 'label': lab, 'x': round(bb['x'] / vw * 100, 2), 'y': round(bb['y'] / vh * 100, 2), 'w': round(bb['width'] / vw * 100, 2), 'h': round(bb['height'] / vh * 100, 2)})
    return out

def shot(pg, name, sels=(), clip=None):
    marks = boxes(pg, sels); MISSING.update(missing(pg))
    pg.screenshot(path=f'{OUT}/{name}.png', clip=clip)
    META[name] = {'marks': marks, 'w': pg.viewport_size['width'], 'h': pg.viewport_size['height']}
    print('shot', name, len(marks), 'marks')

import atexit
@atexit.register
def save_missing():
    if LANG != 'en' and MISSING: open(f'{OUT}/missing-{LANG}.txt', 'w').write('\n'.join(sorted(MISSING)))
def save_meta():
    old = {}
    if os.path.exists(f'{OUT}/meta.json'): old = json.load(open(f'{OUT}/meta.json'))
    old.update(META); json.dump(old, open(f'{OUT}/meta.json', 'w'), indent=1)
