# Keeps the demo screens online: one headless browser page per screen, playing /signage like a real player.
# Writes each page's pairing code to /tmp/man-codes/<n>.txt, then keeps running (killed by the caller).
import os, sys, time
from playwright.sync_api import sync_playwright
B = 'http://127.0.0.1:8096'; N = int(sys.argv[1]) if len(sys.argv) > 1 else 4
os.makedirs('/tmp/man-codes', exist_ok=True)
sizes = [(1280, 720), (1280, 720), (720, 1280), (1280, 720), (1280, 720), (1280, 720)]
with sync_playwright() as p:
    b = p.chromium.launch(executable_path='/usr/bin/google-chrome', args=['--no-sandbox', '--autoplay-policy=no-user-gesture-required'])
    pages = []
    for i in range(N):
        w, h = sizes[i]; ctx = b.new_context(viewport={'width': w, 'height': h}); pg = ctx.new_page(); pg.goto(B + '/signage'); pages.append(pg)
    for i, pg in enumerate(pages):
        for _ in range(60):
            t = pg.evaluate("() => (document.getElementById('pcode') || {}).textContent || ''").replace(' ', '').strip()
            if len(t) >= 6 and t[:6].isdigit(): open(f'/tmp/man-codes/{i}.txt', 'w').write(t[:6]); break
            time.sleep(0.5)
    print('codes written', flush=True)
    while True:
        time.sleep(5)
