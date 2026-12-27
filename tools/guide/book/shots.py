# 27 Dec 2026: picture helpers shared by the Book Pro guide's capture (the same as the Meet Pro capture's own):
# hide invented-server details (addresses, keys, trial marks), and take page, tall-page and window pictures.
import json
from cap import *
SCRUB = r"""() => {
  const rep = [[/(127\.0\.0\.1|192\.0\.2\.\d+|localhost)(:8443)/g, '10.20.6.10$2'], [/(127\.0\.0\.1|192\.0\.2\.\d+)(:8096)/g, '10.20.6.10:8080'], [/(127\.0\.0\.1|192\.0\.2\.\d+)(?=[^\d:]|$)/g, '10.20.6.10'],
    [/X11; Linux x86_64 · /g, ''], [/Linux x86_64/g, ''], [/key=[A-Za-z0-9_-]{20,}/g, 'key=YOUR-API-KEY'], [/(X-Api-Key: |api_key=")[A-Za-z0-9_-]{20,}/g, '$1YOUR-API-KEY'],
    [/\b[A-Z0-9]{5}-[A-Z0-9]{5}-[A-Z0-9]{5}-[A-Z0-9]{5}\b/g, 'XXXXX-XXXXX-XXXXX-XXXXX'], [/vm · Ubuntu [0-9. ]+LTS/g, 'NORTHGATE-BOOK · Windows 11 IoT Enterprise LTSC'],
    [/\/tmp\/[\w-]+\/data\/recordings|\/tmp\/lg-data\/recordings/g, 'D:\\Recordings'], [/\/tmp\/[\w-]+\/data|\/tmp\/lg-data/g, 'C:\\ProgramData\\Hipersign\\WallPro'], [/Disk \//g, 'Disk C:'], [/free on \//g, 'free on C:']];
  const w = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
  for (let n; (n = w.nextNode());) { let t = n.nodeValue, o = t; for (const [a, b] of rep) t = t.replace(a, b); if (t !== o) n.nodeValue = t; }
  document.querySelectorAll('header *, .top *').forEach(e => { if (e.children.length === 0 && e.textContent.trim() === 'vm') e.style.visibility = 'hidden'; });
  document.querySelectorAll('input,code,pre').forEach(i => { if (i.value && /^[A-Za-z0-9_-]{32}$/.test(i.value)) i.value = 'YOUR-API-KEY'; });
  document.querySelectorAll('.navtrial').forEach(e => e.remove()); const tt = document.getElementById('trialtag'); if (tt) tt.hidden = true;
  document.querySelectorAll('body *').forEach(e => { if (e.children.length === 0 && (/^(Trial ·|تجريبي ·|试用 ·)/.test(e.textContent.trim()) || /trial · \d+ days left/i.test(e.textContent))) e.remove(); });
  document.querySelectorAll('#stats .stat').forEach(e => { if (/Trial|تجريبي|试用/.test(e.textContent) && e.title) e.remove(); });
}"""
def S(pg): pg.evaluate(SCRUB)
def clip_shot(pg, name, loc, sels=(), pad=14):
    bb = loc.bounding_box(); vw = pg.viewport_size['width']; vh = pg.viewport_size['height']
    clip = {'x': max(0, bb['x'] - pad), 'y': max(0, bb['y'] - pad), 'width': min(vw, bb['width'] + 2 * pad), 'height': min(vh - max(0, bb['y'] - pad), bb['height'] + 2 * pad)}
    marks = boxes(pg, sels); MISSING.update(missing(pg)); pg.screenshot(path=f'{OUT}/{name}.png', clip=clip)
    for m in marks:
        m['x'] = round((m['x'] * vw / 100 - clip['x']) / clip['width'] * 100, 2); m['y'] = round((m['y'] * vh / 100 - clip['y']) / clip['height'] * 100, 2)
        m['w'] = round(m['w'] * vw / 100 / clip['width'] * 100, 2); m['h'] = round(m['h'] * vh / 100 / clip['height'] * 100, 2)
    META[name] = {'marks': marks, 'w': round(clip['width']), 'h': round(clip['height'])}; print('shot', name, len(marks), 'marks')
class Box:
    def __init__(self, x, y, w, h): self.b = {'x': x, 'y': y, 'width': w, 'height': h}
    def bounding_box(self): return self.b
def modal_shot(pg, name, sels=(), pad=16):
    S(pg); pg.add_style_tag(content='.mask{background:#eef1f8!important;backdrop-filter:none!important}')
    pg.evaluate("() => { const m = document.querySelector('.modal'); if (m) { m.style.maxHeight = 'none'; m.style.overflow = 'visible'; } }"); pg.wait_for_timeout(200)
    h = pg.evaluate("() => { const m = document.querySelector('.modal'); return m ? m.scrollHeight : 0 }")
    if h + 120 > pg.viewport_size['height']: pg.set_viewport_size({'width': pg.viewport_size['width'], 'height': int(h + 160)}); pg.wait_for_timeout(500)
    clip_shot(pg, name, pg.locator('.modal').first, sels)
def page_shot(pg, name, sels=()): S(pg); shot(pg, name, sels)
def tall_shot(pg, name, sels=(), h=1500):   # a page longer than the window, whole
    pg.set_viewport_size({'width': 1440, 'height': h}); pg.wait_for_timeout(600); S(pg); shot(pg, name, sels); pg.set_viewport_size({'width': 1440, 'height': 900})
def close(pg):
    try:
        if pg.locator('#mcancel:visible').count(): pg.click('#mcancel', timeout=2000)
    except Exception: pass
    pg.keyboard.press('Escape'); pg.wait_for_timeout(300); pg.set_viewport_size({'width': 1440, 'height': 900})
def api(pg, m, p, b=None):
    return pg.evaluate("([m, p, b]) => fetch(p, {method: m, headers: {'Content-Type': 'application/json'}, body: b ? JSON.stringify(b) : undefined}).then(r => r.text())", [m, p, b])
