# 29 Dec 2026: makes the public copy of the user guides for the Hipersign website (hipersign.com/guides/): the same
# guide page as inside the software, for Sign Pro and Wall Pro, in English, Arabic and Chinese, with the PDFs and the
# videos, and without the live guides (they need a controller). Fonts are copied beside it (no font website).
# Usage: python3 tools/guide/export-site.py <out dir> [video dir]
import os, re, shutil, sys
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))); G = os.path.join(ROOT, 'console', 'guide')
OUT = sys.argv[1]; VID = sys.argv[2] if len(sys.argv) > 2 else None
PRODS = {'sign': ('', 'https://hipersign.com/hipersign-software-sign-pro'), 'wall': ('wall/', 'https://hipersign.com/hipersign-software-wall-pro')}
if os.path.exists(OUT): shutil.rmtree(OUT)
os.makedirs(OUT)
def cp(src, dst):
    os.makedirs(os.path.dirname(dst), exist_ok=True); shutil.copy2(src, dst)
for f in os.listdir(G):   # the shared page and the Sign Pro guide
    p = os.path.join(G, f)
    if os.path.isfile(p) and not f.startswith('live') and f.endswith(('.html', '.js')): cp(p, os.path.join(OUT, f))
for d in ('img', 'pdf'): shutil.copytree(os.path.join(G, d), os.path.join(OUT, d))
for f in os.listdir(os.path.join(G, 'wall')):   # the Wall Pro guide, without its live guide and voices
    p = os.path.join(G, 'wall', f)
    if f.startswith('live') or f == 'voice': continue
    (shutil.copytree if os.path.isdir(p) else cp)(p, os.path.join(OUT, 'wall', f))
fonts = set()
for f in ('index.html', 'print.html'):
    p = os.path.join(OUT, f); s = open(p, encoding='utf-8').read()
    fonts |= set(re.findall(r'/vendor/fonts/([\w.-]+)', s)); s = s.replace('/vendor/fonts/', 'vendor/fonts/')
    s = s.replace("fetch('/api/brand')", "Promise.resolve({ ok: false })")   # no partner branding on the website
    s = s.replace('<head>', '<head>\n<script>window.GUIDE_VIDEO_BASE = "videos/";</script>', 1)
    open(p, 'w', encoding='utf-8').write(s)
for f in fonts: cp(os.path.join(ROOT, 'console', 'vendor', 'fonts', f), os.path.join(OUT, 'vendor', 'fonts', f))
ui = open(os.path.join(OUT, 'ui.js'), encoding='utf-8').read()   # only the two products, no live guide, back to the website
keep = []
for line in ui.split('\n'):
    m = re.match(r"\s*(?:window\.GUIDE_PRODUCTS = \{ )?(\w+): \{ dir:", line)
    if m and m.group(1) not in PRODS: continue
    keep.append(line)
ui = '\n'.join(keep)
ui = re.sub(r"(wall: \{ dir: 'wall/'.*?live: 'wall/live\.html' \}),?", r"\1 };", ui)
for k, (d, back) in PRODS.items(): ui = re.sub(r"(%s: \{ dir: '%s'.*?back: )'[^']*'(, live: )'[^']*'" % (k, d), r"\1'%s'\2null" % back, ui)
open(os.path.join(OUT, 'ui.js'), 'w', encoding='utf-8').write(ui)
open(os.path.join(OUT, 'robots.txt'), 'w').write('User-agent: *\nAllow: /\n')
if VID:
    os.makedirs(os.path.join(OUT, 'videos'))
    for f in sorted(os.listdir(VID)):
        if f.endswith('.mp4'): shutil.copy2(os.path.join(VID, f), os.path.join(OUT, 'videos', f))
n = sum(len(fs) for _, _, fs in os.walk(OUT)); size = sum(os.path.getsize(os.path.join(r, f)) for r, _, fs in os.walk(OUT) for f in fs)
print(f'{OUT}: {n} files, {size / 1e6:.0f} MB')
