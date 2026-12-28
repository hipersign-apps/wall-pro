#!/usr/bin/env python3
# 28 Dec 2026: puts the Net Pro user guide and its live guide into Net Pro itself (net-pro/web/guide/), so that a Net Pro
# on its own (a customer's server, the Net Pro box, with no internet) has its guide in its Help page, in English, Arabic and
# Chinese. Net Pro's pages allow scripts only from their own files (Content-Security-Policy), so the guide's page script is
# moved into a file of its own and its one onclick becomes a listener. Paths to the suite's /vendor and /brand become the
# guide's own copies. The PDFs go in A4 only, to keep Net Pro small.
#   python3 tools/guide/net/export-to-netpro.py ../net-pro            (then build Net Pro)
#   python3 tools/guide/net/export-to-netpro.py ../net-pro --check    (fails if Net Pro's copy is out of date)
import os, re, shutil, sys, filecmp, tempfile
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))
G = os.path.join(ROOT, 'console', 'guide'); V = os.path.join(ROOT, 'console', 'vendor')
args = [a for a in sys.argv[1:] if not a.startswith('--')]; check = '--check' in sys.argv
if not args: sys.exit('usage: export-to-netpro.py <net-pro folder> [--check]')
DEST = os.path.join(os.path.abspath(args[0]), 'web', 'guide')
FONTS = ['manrope-latin-400-normal.woff2', 'manrope-latin-500-normal.woff2', 'manrope-latin-600-normal.woff2', 'manrope-latin-700-normal.woff2', 'manrope-latin-800-normal.woff2',
         'noto-sans-arabic-arabic-400-normal.woff2', 'noto-sans-arabic-arabic-700-normal.woff2']

def paths(s, up):   # the suite's absolute paths, as the guide's own copies (up: '' for /guide/, '../' for /guide/net/)
    s = s.replace('/vendor/fonts/', up + 'fonts/').replace('/brand/hipersign-logo.svg', up + 'brand/hipersign-logo.svg')
    return s

def build(out):
    os.makedirs(os.path.join(out, 'net'), exist_ok=True)
    # ---- the guide's page: its script into guide-main.js, no inline handlers, only Net Pro's guide, A4 PDFs ----
    h = open(os.path.join(G, 'index.html'), encoding='utf-8').read()
    m = re.search(r'<script>(.*?)</script>', h, re.S)
    js = m.group(1); h = h[:m.start()] + '<script src="guide-main.js"></script>' + h[m.end():]
    if re.search(r'<script>(?!\s*</script>)', h): raise SystemExit('the guide page has another inline script: export-to-netpro.py must move it too')
    js = js.replace("onclick=\"openS()\"", "data-on=\"openS\"")
    h = h.replace('onclick="openS()"', 'data-on="openS"')
    js = js.replace("document.getElementById('pdfLt').href", "(document.getElementById('pdfLt') || {}).href")
    js += "\n// Net Pro: buttons that called a function by name in an onclick (not allowed by its pages' rules)\ndocument.addEventListener('click', e => { const b = e.target.closest && e.target.closest('[data-on]'); if (b && typeof window[b.dataset.on] === 'function') window[b.dataset.on](); });\n"
    h = re.sub(r'<a id="pdfLt"[^>]*>.*?</a>', '', h, flags=re.S)
    if re.search(r'\son[a-z]+="', h): raise SystemExit('the guide page has an inline event handler left: export-to-netpro.py must change it')
    open(os.path.join(out, 'index.html'), 'w', encoding='utf-8').write(paths(h, ''))
    open(os.path.join(out, 'guide-main.js'), 'w', encoding='utf-8').write(paths(js, ''))
    u = open(os.path.join(G, 'ui.js'), encoding='utf-8').read()
    u = re.sub(r"window\.GUIDE_PRODUCTS = \{.*?\n  net: ", "window.GUIDE_PRODUCTS = {\n  net: ", u, flags=re.S)   # only Net Pro's guide in Net Pro
    u = u.replace("return window.GUIDE_PRODUCTS[p] ? p : 'sign';", "return window.GUIDE_PRODUCTS[p] ? p : 'net';")
    if "net: { dir: 'net/'" not in u or "'net';" not in u: raise SystemExit('ui.js changed: export-to-netpro.py must be updated')
    open(os.path.join(out, 'ui.js'), 'w', encoding='utf-8').write(paths(u, ''))
    os.makedirs(os.path.join(out, 'img'), exist_ok=True); shutil.copy2(os.path.join(G, 'img', 'mark.png'), os.path.join(out, 'img', 'mark.png'))
    os.makedirs(os.path.join(out, 'brand'), exist_ok=True); shutil.copy2(os.path.join(ROOT, 'console', 'brand', 'hipersign-logo.svg'), os.path.join(out, 'brand', 'hipersign-logo.svg'))
    os.makedirs(os.path.join(out, 'fonts'), exist_ok=True)
    for f in FONTS: shutil.copy2(os.path.join(V, 'fonts', f), os.path.join(out, 'fonts', f))
    # ---- three.js for the live guide's 3D room, with its import made relative (no import map) ----
    os.makedirs(os.path.join(out, 'three'), exist_ok=True)
    shutil.copy2(os.path.join(V, 'three', 'three.module.min.js'), os.path.join(out, 'three', 'three.module.min.js'))
    shutil.copy2(os.path.join(V, 'three', 'LICENSE'), os.path.join(out, 'three', 'LICENSE'))
    c = open(os.path.join(V, 'three', 'CSS3DRenderer.js'), encoding='utf-8').read().replace("from 'three'", "from './three.module.min.js'")
    open(os.path.join(out, 'three', 'CSS3DRenderer.js'), 'w', encoding='utf-8').write(c)
    # ---- Net Pro's own guide folder ----
    N = os.path.join(G, 'net')
    for f in sorted(os.listdir(N)):
        p = os.path.join(N, f)
        if os.path.isdir(p): continue
        s = open(p, encoding='utf-8').read() if f.endswith(('.js', '.html')) else None
        if s is None: shutil.copy2(p, os.path.join(out, 'net', f)); continue
        if f.endswith('.html') and re.search(r'<script(?![^>]*\bsrc=)[^>]*>', s): raise SystemExit(f'net/{f} has an inline script: Net Pro would not run it')
        open(os.path.join(out, 'net', f), 'w', encoding='utf-8').write(paths(s, '../'))
    shutil.copytree(os.path.join(N, 'img'), os.path.join(out, 'net', 'img'))
    os.makedirs(os.path.join(out, 'net', 'pdf'), exist_ok=True)
    for f in sorted(os.listdir(os.path.join(N, 'pdf'))):
        if '-A4' in f: shutil.copy2(os.path.join(N, 'pdf', f), os.path.join(out, 'net', 'pdf', f))
    open(os.path.join(out, 'README.txt'), 'w', encoding='utf-8').write('Made by the wall-pro repository\'s tools/guide/net/export-to-netpro.py from console/guide/: do not edit here.\n')

def same(a, b):
    d = filecmp.dircmp(a, b)
    if d.left_only or d.right_only or d.funny_files: return False
    if filecmp.cmpfiles(a, b, d.common_files, shallow=False)[1:] != ([], []): return False
    return all(same(os.path.join(a, x), os.path.join(b, x)) for x in d.common_dirs)

if check:
    with tempfile.TemporaryDirectory() as t:
        build(t)
        if not os.path.isdir(DEST) or not same(t, DEST): sys.exit("Net Pro's copy of the guide is out of date: run tools/guide/net/export-to-netpro.py")
    print("Net Pro's copy of the guide is up to date")
else:
    if os.path.isdir(DEST): shutil.rmtree(DEST)
    build(DEST); n = sum(len(f) for _, _, f in os.walk(DEST)); sz = sum(os.path.getsize(os.path.join(r, x)) for r, _, f in os.walk(DEST) for x in f)
    print(f'guide put into {DEST}: {n} files, {sz / 1e6:.1f} MB')
