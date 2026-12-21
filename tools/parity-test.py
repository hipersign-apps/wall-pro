# 21 Dec 2026: the redesign ("Calm Control") changes the look only. This test proves it.
#   --record : open every page of every product in today's look and write the checklist of every control
#              (button, link, field, menu, tab) to tools/parity-inventory.json. Run once, before the redesign.
#   (no flag): open every page in the Classic look and then in the new look, on this machine, and check, against the Classic look, that every control is still there,
#              still visible where it was visible, and not covered by something else (so it can be clicked).
#              Controls the redesign moves into a menu are listed in MOVED below: they must still exist.
#              Then the same pages in Arabic and Chinese: nothing may stick out of the window.
# On a fresh server (admin/admin) at http://127.0.0.1:8096, with the same test data both times (made below).
import json, re, sys, os, urllib.request, http.cookiejar
from playwright.sync_api import sync_playwright
B = 'http://127.0.0.1:8096'; HERE = os.path.dirname(os.path.abspath(__file__)); INV = os.path.join(HERE, 'parity-inventory.json')
RECORD = '--record' in sys.argv
LOOK = 'classic' if RECORD else 'calm'
fails = 0
def ok(c, what, extra=''):
    global fails
    print(("ok   " if c else "FAIL ") + what + ("" if c else f"  {extra}")); fails += 0 if c else 1

# Controls the new look puts one click away (in a "more" menu or the Defaults menu) instead of on the page.
# Key prefix -> where it went. They must still exist on the page.
MOVED = {   # page -> control keys (start) that the new look moved into a menu
    'signage': ['view|button||Screenshot|', 'view|button||Identify|', 'view|button||Settings|', 'view|button||Restart player|', 'view|button||Log|',
                'view|button||Clean up storage|', 'view|button||Remove|', 'view|button||Sync now|', 'view|button||Wake for an hour|'],   # each screen card's "More" menu
    'signage/playlists': ['view|button||Preview|', 'view|button||Copy|', 'view|button||Delete|'],   # each playlist card's "More" menu
    'signage/layouts': ['view|button||Preview|', 'view|button||Copy|', 'view|button||Delete|'],     # each layout card's "More" menu
    'signage/kiosks': ['view|button||Play now|', 'view|button||Delete|'],                           # each kiosk card's "More" menu
}
# Content, not controls: the wall's windows change from run to run.
IGNORE = ('view|button|selwin|', 'headertop|button|looktoggle|')   # the look switch itself says "New look" or "Classic look"

cj = http.cookiejar.CookieJar(); O = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(cj))
def r(m, p, b=None, raw=None, ct='application/json', jar=True):
    q = urllib.request.Request(B + p, data=raw if raw is not None else (json.dumps(b).encode() if b is not None else None), method=m, headers={'Content-Type': ct})
    try: x = (O if jar else urllib.request.build_opener()).open(q); t = x.read(); return x.status, json.loads(t) if t else None
    except urllib.error.HTTPError as e: return e.code, e.read().decode()[:300]
r('POST', '/api/login', {'username': 'admin', 'password': 'admin'})
# The same test data each run: two screens, two playlists, a layout, a kiosk, two pictures.
if not any(p['name'] == 'Reception' for p in (r('GET', '/api/ds')[1] or {}).get('players', [])):
    png = bytes.fromhex('89504e470d0a1a0a0000000d4948445200000001000000010806000000') + b'\x1f\x15\xc4\x89' + bytes.fromhex('0000000d49444154789c6360f8cfc0000003010100c9fe92ef0000000049454e44ae426082')
    def upload(name):
        bnd = 'Xy'; body = (f'--{bnd}\r\nContent-Disposition: form-data; name="file"; filename="{name}"\r\nContent-Type: image/png\r\n\r\n').encode() + png + f'\r\n--{bnd}--\r\n'.encode()
        return r('POST', '/api/media', raw=body, ct='multipart/form-data; boundary=' + bnd)[1]['id']
    m1 = upload('biryani.png'); upload('juice.png')
    for name, groups in (('Reception', ['Lobby']), ('Hall', [])):
        s, pr = r('POST', '/signage/api/pair', {}, jar=False); r('POST', '/api/ds/players/pair', {'code': pr['code'], 'name': name, 'groups': groups})
    r('PUT', '/api/ds/playlists', {'name': 'Menu', 'items': [{'kind': 'text', 'title': 'One', 'secs': 6}, {'kind': 'text', 'title': 'Two', 'secs': 6}]})
    r('PUT', '/api/ds/playlists', {'name': 'Offers', 'items': [{'kind': 'media', 'src': m1, 'secs': 10}]})
    r('PUT', '/api/ds/layouts', {'name': 'Shop', 'zones': [{'id': 'main', 'name': 'Main', 'x': 0, 'y': 0, 'w': 100, 'h': 90, 'kind': 'playlist', 'playlist': ''}, {'id': 't', 'name': 'Ticker', 'x': 0, 'y': 90, 'w': 100, 'h': 10, 'kind': 'ticker', 'text': 'Open'}]})
    r('PUT', '/api/ds/kiosks', {'name': 'Lobby kiosk', 'buttons': [{'label': 'Menu', 'icon': '🍽', 'target': 'web:https://example.com/a'}, {'label': 'Offers', 'icon': '🏷', 'target': 'web:https://example.com/b'}]})

# Every control in #view, the menu and the top bar: a stable key (kind, action, id or name, words without numbers),
# whether it shows, and whether a click at its centre reaches it.
SCAN = r"""() => {
  const norm = s => (s || '').replace(/\s+/g, ' ').trim().replace(/[0-9a-f]{6,}/gi, '#').replace(/\d+/g, 'N').slice(0, 48);
  const sel = 'button, a[href], input:not([type=hidden]), select, textarea, summary, [role=tab], [role=switch], [data-act]';
  const out = [], seen = {};
  for (const root of ['#view', '#nav', 'header.top']) for (const el of document.querySelectorAll(root + ' ' + sel.split(', ').join(', ' + root + ' '))) {
    const id = el.dataset.act || el.id || el.name || el.dataset.tab || el.getAttribute('aria-label') || '';
    const words = el.matches('input,select,textarea') ? (el.closest('label')?.querySelector('span')?.textContent || el.placeholder || '') : el.textContent;
    let k = root.replace(/[#.]/g, '') + '|' + el.tagName.toLowerCase() + (el.type && el.tagName === 'INPUT' ? ':' + el.type : '') + '|' + norm(id) + '|' + norm(words);
    seen[k] = (seen[k] || 0) + 1; k += '|' + seen[k];
    const cs = getComputedStyle(el), rc = el.getBoundingClientRect();
    let vis = rc.width > 1 && rc.height > 1 && cs.visibility !== 'hidden' && !el.closest('[hidden]') && el.checkVisibility?.({ opacityProperty: true }) !== false;
    let hit = null;
    if (vis) {
      el.scrollIntoView({ block: 'center', inline: 'center' }); const q = el.getBoundingClientRect();
      const x = Math.min(innerWidth - 2, Math.max(1, q.left + q.width / 2)), y = Math.min(innerHeight - 2, Math.max(1, q.top + q.height / 2));
      const top = document.elementFromPoint(x, y); hit = !!top && (top === el || el.contains(top) || top.contains(el) || !!top.closest('label')?.contains(el));
    }
    out.push({ k, vis, hit });
  }
  const sw = document.documentElement.scrollWidth > innerWidth + 1;
  return { items: out, overflow: sw };
}"""

_src = open(os.path.join(HERE, '..', 'console', 'app.js'), encoding='utf-8').read()
_nav = _src[_src.index('const NAV = ['):_src.index('// 10 Dec 2026 (note 19): one console')]
ALL_PAGES = re.findall(r"\['([a-z:/]+)', '", _nav)
def pages(pg):
    return ALL_PAGES  # pages this server does not show are skipped in crawl() (the console sends them elsewhere)

def close_dialogs(pg):
    for _ in range(3):
        if not pg.locator('#modalRoot .modal').count(): return
        pg.keyboard.press('Escape'); pg.wait_for_timeout(300)
    pg.evaluate("() => document.getElementById('modalRoot').replaceChildren()")

def crawl(pg, lang='en'):
    res = {}
    for p in pages(pg):
        close_dialogs(pg)
        pg.evaluate(f"() => {{ location.hash = '{p}' }}"); pg.wait_for_timeout(1200)
        # wait until the page has finished loading (the number of controls stops changing)
        last = -1
        for _ in range(16):
            n = pg.evaluate("() => document.querySelectorAll('#view button, #view a[href], #view input, #view select, #view textarea').length")
            if n == last: break
            last = n; pg.wait_for_timeout(600)
        if os.environ.get("PDEBUG"): print("page", p, last, flush=True)
        if pg.evaluate("() => (location.hash.slice(1))") != p: continue
        s = pg.evaluate(SCAN); res[p] = s
        # In-page tabs: each one opened and scanned too.
        tabs = pg.locator('#view .tabs button, #view .ktabs button, #view [role=tab]')
        for i in range(min(tabs.count(), 12)):
            try: tabs.nth(i).click(timeout=1500); pg.wait_for_timeout(500)
            except Exception: continue
            if pg.locator('#modalRoot .modal').count(): close_dialogs(pg); continue   # a "tab" that opens a dialog (+ New layout) is not a page
            res[f'{p} · tab {i + 1}'] = pg.evaluate(SCAN)
        close_dialogs(pg)
    return res

with sync_playwright() as pw:
    b = pw.chromium.launch(executable_path='/usr/bin/google-chrome', args=['--no-sandbox'])
    ctx = b.new_context(viewport={'width': 1440, 'height': 900}); pg = ctx.new_page()
    errs = []; pg.on('pageerror', lambda e: errs.append(str(e)))
    pg.goto(B + '/'); pg.evaluate("() => fetch('/api/login',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({username:'admin',password:'admin'})})")
    pg.evaluate(f"() => {{ localStorage.setItem('wp.look', '{LOOK}'); localStorage.setItem('wp-lang', 'en'); }}")
    pg.reload(); pg.wait_for_timeout(2500)
    WIDTHS = (1440, 1024, 390)   # laptop, tablet (the slim menu), phone (menu as a row)
    def crawl_all():
        out = {}
        for W in WIDTHS:
            pg.set_viewport_size({'width': W, 'height': 900}); pg.wait_for_timeout(500)
            out[str(W)] = crawl(pg)
        return out
    if not RECORD:
        # The yardstick is the Classic look on this same machine, in this same run (the Classic look is the console as
        # it was: the new code only acts in the new look). Some controls depend on the machine (a set-up link, an
        # extra device), so a list recorded elsewhere is only a reference (reported below, not failed).
        pg.evaluate("() => localStorage.setItem('wp.look', 'classic')"); pg.reload(); pg.wait_for_timeout(2500)
        classic = crawl_all()
        pg.evaluate("() => localStorage.setItem('wp.look', 'calm')"); pg.reload(); pg.wait_for_timeout(2500)
    allgot = crawl_all()
    got = allgot['1440']
    if RECORD:
        inv = {W: {p: [{'k': it['k'], 'vis': it['vis'], 'hit': it['hit']} for it in s['items']] for p, s in g.items()} for W, g in allgot.items()}
        inv['overflow'] = {W: [p for p, x in g.items() if x['overflow']] for W, g in allgot.items()}   # pages already wider than the window before the redesign
        json.dump(inv, open(INV, 'w'), indent=0, ensure_ascii=False)
        for W, v in inv.items():
            if W == 'overflow': continue
            n = sum(len(x) for x in v.values()); nv = sum(1 for x in v.values() for it in x if it['vis'])
            print(f"recorded at {W} px: {len(v)} pages and tabs, {n} controls ({nv} showing)")
        ok(not errs, 'no script errors while recording', errs[:3])
        sys.exit(1 if fails else 0)
    INVALL = json.load(open(INV))
    for W in WIDTHS:
        ref = INVALL[str(W)]; inv = {p: [{'k': it['k'], 'vis': it['vis'], 'hit': it['hit']} for it in x['items']] for p, x in classic[str(W)].items()}
        drift = sorted({it['k'] for p, its in ref.items() for it in its if not it['k'].startswith(IGNORE)} - {it['k'] for its in inv.values() for it in its})
        print(f"note {W} px: {len(drift)} controls of the recorded list are not on this machine's Classic page either (machine differences): {drift[:6]}")
        gotw = allgot[str(W)]
        missing_pages = [p for p in inv if p not in gotw]
        ok(not missing_pages, f'{W} px: every page opens in the new look ({len(inv)})', missing_pages[:10])
        total = lost = hidden = covered = 0
        for p, items in inv.items():
            if p not in gotw: continue
            now = {it['k']: it for it in gotw[p]['items']}
            bad_l, bad_h, bad_c = [], [], []
            for it in items:
                if it['k'].startswith(IGNORE): continue
                total += 1; n = now.get(it['k']); moved = any(it['k'].startswith(m) for m in MOVED.get(p, []))
                if not n: bad_l.append(it['k']); continue
                if it['vis'] and not n['vis'] and not moved: bad_h.append(it['k'])
                elif it['hit'] and n['vis'] and n['hit'] is False and not moved: bad_c.append(it['k'])
            lost += len(bad_l); hidden += len(bad_h); covered += len(bad_c)
            if bad_l or bad_h or bad_c: ok(False, f'{W} px, {p}: every control there, showing and clickable', {'missing': bad_l[:6], 'no longer showing': bad_h[:6], 'covered': bad_c[:6]})
        ok(lost == 0 and hidden == 0 and covered == 0, f'{W} px: all {total} controls of the Classic look are in the new look (missing {lost}, hidden {hidden}, covered {covered})')
        was = {p for p, x in classic[str(W)].items() if x['overflow']}
        ok(not any(x['overflow'] and p not in was for p, x in gotw.items()), f'{W} px: no page is wider than the window (that was not before)', [p for p, x in gotw.items() if x['overflow'] and p not in was][:8])
    pg.set_viewport_size({'width': 1440, 'height': 900})
    for lang in ('ar', 'zh'):
        pg.evaluate(f"() => localStorage.setItem('wp-lang', '{lang}')"); pg.reload(); pg.wait_for_timeout(2500)
        g2 = crawl(pg, lang)
        ok(not any(s['overflow'] for s in g2.values()), f'{lang}: no page is wider than the window', [p for p, s in g2.items() if s['overflow']][:8])
        vc = lambda its: sum(i['vis'] for i in its if not i['k'].startswith(IGNORE))
        diff = [p for p in got if p in g2 and vc(got[p]['items']) != vc(g2[p]['items'])]
        ok(not diff, f'{lang}: every page shows the same controls as in English', diff[:8])
    ok(not errs, 'no script errors', errs[:3])
    b.close()
print('ALL OK' if not fails else f'{fails} FAILED'); sys.exit(1 if fails else 0)
