# 24 Dec 2026: makes the Sign Pro user guide PDFs (A4 and Letter) from console/guide/print.html, in two passes so the
# contents page shows each chapter's page number. Needs a running controller serving the console (any data; the guide
# is static) and Google Chrome / Playwright. Usage: python3 tools/guide/make-pdf.py [--base http://127.0.0.1:8096]
#   [--version 0.9.xxx] [--check]
# --check: makes nothing, and fails if the PDFs were made from older guide files (content.js, meta.js, print.html or
# the pictures), so the PDFs in the repo always match the guide.
import argparse, hashlib, io, json, os, sys
from playwright.sync_api import sync_playwright
from pypdf import PdfReader, PdfWriter
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))); G = os.path.join(ROOT, 'console', 'guide')
ap = argparse.ArgumentParser(); ap.add_argument('--base', default='http://127.0.0.1:8096'); ap.add_argument('--version', default=''); ap.add_argument('--check', action='store_true'); a = ap.parse_args()

def stamp():
    h = hashlib.sha256()
    for f in ['content.js', 'meta.js', 'print.html'] + sorted('img/' + x for x in os.listdir(os.path.join(G, 'img'))):
        h.update(f.encode()); h.update(open(os.path.join(G, f), 'rb').read())
    return h.hexdigest()[:16]

if a.check:
    want = stamp(); bad = []
    for size in ('A4', 'Letter'):
        p = os.path.join(G, 'pdf', f'Sign-Pro-User-Guide-{size}.pdf')
        got = (PdfReader(p).metadata or {}).get('/GuideStamp') if os.path.exists(p) else None
        if got != want: bad.append(f'{size}: made from {got}, guide is {want}')
    print('\n'.join(bad) or 'guide PDFs are up to date'); sys.exit(1 if bad else 0)

def render(pg, size, pages):
    pg.add_init_script(f"window.GUIDE_NOBRAND = true; window.GUIDE_VERSION = {json.dumps(a.version)}; window.GUIDE_PAGES = {json.dumps(pages)};")
    pg.goto(f'{a.base}/guide/print.html?size={size}'); pg.wait_for_function('window.GUIDE_READY === true', timeout=60000); pg.wait_for_timeout(500)
    return pg.pdf(format=size, print_background=True, prefer_css_page_size=True, outline=True, tagged=True)

def toc_pages(pdf, ids):
    """The page each chapter starts on, from the links of the contents page (Chrome keeps them as links to pages)."""
    r = PdfReader(io.BytesIO(pdf)); idx = {p.indirect_reference.idnum: i for i, p in enumerate(r.pages)}; out = []
    for page in r.pages[1:4]:
        for an in page.get('/Annots') or []:
            an = an.get_object(); d = an.get('/Dest') or (an.get('/A') or {}).get('/D')
            if isinstance(d, str): d = r.named_destinations.get(d)
            if d is None: continue
            pref = d[0] if isinstance(d, list) else getattr(d, 'page', None)
            num = pref.idnum if hasattr(pref, 'idnum') else (pref.indirect_reference.idnum if pref is not None else None)
            if num in idx: out.append(idx[num] + 1)
    return dict(zip(ids, out)) if len(out) >= len(ids) else {}

with sync_playwright() as p:
    b = p.chromium.launch(executable_path=os.environ.get('CHROME', '/usr/bin/google-chrome'), args=['--no-sandbox'])
    s = stamp()
    for size in ('A4', 'Letter'):
        pg = b.new_page(); first = render(pg, size, {})
        ids = pg.evaluate("() => GUIDE.flatMap(g => g.topics.map(t => t.id))"); pg.close()
        pages = toc_pages(first, ids)
        if not pages: print(f'{size}: contents page numbers not found; the PDF has none'); data = first
        else: pg = b.new_page(); data = render(pg, size, pages); pg.close()
        w = PdfWriter(clone_from=io.BytesIO(data))
        for page in w.pages:   # the pictures as JPEG (Chrome stores them uncompressed): about a quarter of the size
            for im in page.images:
                try:
                    if im.image.mode in ('RGB', 'L') and im.image.width > 200: im.replace(im.image, quality=82)
                except Exception: pass
        w.compress_identical_objects(remove_identicals=True, remove_unreferenced=True)
        w.add_metadata({'/Title': 'Hipersign Sign Pro · User Guide', '/Author': 'Hipersign', '/Subject': f'Sign Pro user guide ({size}) {a.version}'.strip(), '/GuideStamp': s})
        os.makedirs(os.path.join(G, 'pdf'), exist_ok=True); out = os.path.join(G, 'pdf', f'Sign-Pro-User-Guide-{size}.pdf')
        with open(out, 'wb') as f: w.write(f)
        print(f'{size}: {len(PdfReader(out).pages)} pages, {os.path.getsize(out) // 1024} KB, chapter pages found for {len(pages)} of {len(ids)}')
    b.close()
