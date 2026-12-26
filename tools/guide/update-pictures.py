# 24 Dec 2026: after capture_all.py, check every numbered call-out still finds its button, then (unless --check)
# put the new pictures and their call-out positions into console/guide/ (img/*.webp and meta.js).
# A call-out whose button is gone or renamed fails the check, so the guide never points at something the console no
# longer has. Usage: python3 tools/guide/update-pictures.py [--check]
import json, os, re, subprocess, sys
HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.dirname(os.path.dirname(HERE)); G = os.path.join(ROOT, 'console', 'guide')
# 26 Dec 2026: GUIDE_PRODUCT=wall works on the Wall Pro guide (console/guide/wall/).
if os.environ.get('GUIDE_PRODUCT', 'sign') != 'sign': G = os.path.join(G, os.environ['GUIDE_PRODUCT'])
WORK = os.environ.get('GUIDE_WORK', '/tmp/guide-work'); LANG = os.environ.get('GUIDE_LANG', 'en'); SHOTS = os.path.join(WORK, 'shots-' + LANG)
SUF = '' if LANG == 'en' else '.' + LANG; IMG = os.path.join(G, 'img') if LANG == 'en' else os.path.join(G, 'img', LANG)
from PIL import Image
check = '--check' in sys.argv
meta = json.load(open(os.path.join(SHOTS, 'meta.json')))
pins = json.loads(subprocess.check_output(['node', '-e', "global.window={};require(process.argv[1]);const o={};for(const g of window.GUIDE)for(const t of g.topics)for(const s of (t.shots||[]))o[s.img]=(s.pins||[]).length;for(const t of window.GUIDE.flatMap(g=>g.topics))for(const s of (t.steps||[]))if(s[2])o[s[2]]=o[s[2]]??0;console.log(JSON.stringify(o))", os.path.join(G, 'content' + SUF + '.js')]))
bad = []
for img, n in pins.items():
    m = meta.get(img)
    if m is None: bad.append(f'{img}: no picture was taken'); continue
    if n and len(m.get('marks', [])) != n: bad.append(f'{img}: the guide numbers {n} parts, {len(m.get("marks", []))} were found on the page ({", ".join(x["label"] for x in m.get("marks", []))})')
if bad:
    print(f'Guide pictures ({LANG}) out of step with the console:\n  ' + '\n  '.join(bad)); sys.exit(1)
print(f'{LANG}: all {len(pins)} pictures and their call-outs found')
if check: sys.exit(0)
os.makedirs(IMG, exist_ok=True)
if 'screens' in meta and 'screens' not in pins: pins['screens'] = 0   # the home page and PDF cover picture
for img in pins:
    im = Image.open(os.path.join(SHOTS, img + '.png')).convert('RGB'); im.save(os.path.join(IMG, img + '.webp'), 'WEBP', quality=84, method=5)
    meta[img]['w'], meta[img]['h'] = im.width, im.height
open(os.path.join(G, 'meta' + SUF + '.js'), 'w').write('window.META=' + json.dumps({k: meta[k] for k in pins}, separators=(',', ':')) + ';')
print(f'{LANG}: pictures and meta{SUF}.js updated; now run tools/guide/make-pdf.py')
