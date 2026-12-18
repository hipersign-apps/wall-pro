# 18 Dec 2026 (Sign Pro R4): the 20 newest widgets (60 in all) on a fresh server (admin/admin): the checks on what is
# typed, and each one drawn by the player page (Playwright), with a picture of each in --shots.
import argparse, datetime as dt, http.cookiejar, json, os, re, sys, urllib.parse, urllib.request
ap = argparse.ArgumentParser(); ap.add_argument('--base', default='http://127.0.0.1:8096'); ap.add_argument('--shots', default='/tmp/r4shots'); A = ap.parse_args(); B = A.base
os.makedirs(A.shots, exist_ok=True)
fails = 0
def ok(c, what, extra=None):
    global fails
    print(("ok   " if c else "FAIL ") + what + ("" if c else f"  {extra}")); fails += 0 if c else 1
op = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
def r(m, p, b=None, raw=None, ct='application/json'):
    try:
        x = op.open(urllib.request.Request(B + p, data=raw if raw is not None else (None if b is None else json.dumps(b).encode()), method=m, headers={'Content-Type': ct})); t = x.read()
        return x.status, (json.loads(t) if t else None)
    except urllib.error.HTTPError as e:
        t = e.read()
        try: return e.code, json.loads(t)
        except Exception: return e.code, t[:200]
r('POST', '/api/login', {'username': 'admin', 'password': 'admin'})
png = bytes.fromhex('89504e470d0a1a0a0000000d4948445200000001000000010806000000') + b'\x1f\x15\xc4\x89' + bytes.fromhex('0000000d49444154789c6360f8cfc0000003010100c9fe92ef0000000049454e44ae426082')
bnd = 'Xy'; body = (f'--{bnd}\r\nContent-Disposition: form-data; name="file"; filename="anjali.png"\r\nContent-Type: image/png\r\n\r\n').encode() + png + f'\r\n--{bnd}--\r\n'.encode()
s, pic = r('POST', '/api/media', raw=body, ct='multipart/form-data; boundary=' + bnd); PIC = pic['id']
today = dt.date.today(); now = dt.datetime.now()
hm = lambda d: (now + dt.timedelta(minutes=d)).strftime('%H:%M')
W = {
 'digital': {'h24': True, 'opt': 'seconds', 'caption': 'Kochi office'},
 'since': {'to': (today - dt.timedelta(days=412)).isoformat(), 'mode': 'days', 'caption': 'days without an accident'},
 'nextup': {'text': f"{hm(25)} Bus to Kochi\n{hm(55)} Bus to Thrissur\n{hm(-30)} Bus to Aluva", 'h24': True},
 'rating': {'text': '4.7', 'base': '1,250', 'mode': 'google'},
 'daymenu': {'text': '\n'.join(f"{d}: Special of {d}" for d in ['Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat', 'Sun'])},
 'html': {'text': '<div id=x style="color:#fff;font:40px sans-serif">Hello from HTML</div><script>document.getElementById("x").textContent += " and script"</script>'},
 'holiday': {'text': f"{(today + dt.timedelta(days=9)).strftime('%d-%m-%Y')} Founders Day\n{(today - dt.timedelta(days=3)).strftime('%d-%m-%Y')} Past day"},
 'onduty': {'text': 'Daily 00:00-23:59 Dr. Rao (Room 4)', 'h24': True},
 'occupancy': {'name': 'Inside', 'every': 20, 'title': 'Please come in', 'caption': 'Please wait'},
 'vcard': {'name': 'Meera Menon', 'text': '+91 98470 00000\nmeera@hipersign.com\nHipersign'},
 'upi': {'url': 'hipersign@okaxis', 'name': 'Hipersign Cafe', 'base': '150'},
 'scoreboard': {'text': 'Home\nAway', 'caption': 'Second half'},
 'wayfinding': {'text': 'left Toilets\nright Lifts\nahead Food court'},
 'gauge': {'name': 'Solar power', 'base': 'kW', 'text': '0 - 50'},
 'spotlight': {'name': PIC, 'text': 'Anjali Nair\nEmployee of the month'},
 'testimonial': {'text': 'Best biryani in town! — Ramesh K.', 'every': 10},
 'status': {'name': 'Shop', 'text': 'Open = green, Come in!\nClosed = red, Back at 2 pm'},
 'deadlines': {'text': f"{(today + dt.timedelta(days=5)).isoformat()} GST return\n{(today + dt.timedelta(days=40)).isoformat()} Year-end close"},
 'pricetag': {'text': 'Smart TV 55"', 'to': '34990', 'doneText': '49990', 'base': '₹', 'name': PIC},
 'greet': {'text': 'Welcome\nസ്വാഗതം', 'every': 2},
}
items = [{'kind': 'widget', 'widget': dict(w, type=t, title=w.get('title', '')), 'secs': 20} for t, w in W.items()]
s, pl = r('PUT', '/api/ds/playlists', {'name': 'R4 widgets', 'items': items}); ok(s == 200, 'all 20 new widgets save', pl)
if s == 200:
    got = {i['widget']['type']: i['widget'] for i in pl['items']}
    ok(got['pricetag']['doneText'] == '49990' and got['pricetag']['name'] == PIC and got['since']['to'] == W['since']['to'] and got['occupancy']['every'] == 20, 'their fields are kept', got['pricetag'])
    ok(len(got['greet']['text'].split('\n')) == 2, 'greet keeps the words typed', got['greet'])
bad = [('since', {}), ('nextup', {'text': '25:00 Never'}), ('rating', {'text': '6'}), ('daymenu', {'text': 'Funday: x'}), ('html', {'text': ''}), ('holiday', {'text': '2027-01-26 Wrong order'}),
       ('onduty', {'text': 'Mon Dr. X'}), ('occupancy', {'name': 'Inside', 'every': 0}), ('vcard', {}), ('upi', {'url': 'not an id', 'name': 'x'}), ('upi', {'url': 'a@okaxis', 'name': 'x', 'base': 'ten'}),
       ('scoreboard', {'text': 'Only one'}), ('wayfinding', {'text': 'somewhere Toilets'}), ('gauge', {'name': 'x', 'text': '50 - 10'}), ('spotlight', {'name': 'nope', 'text': 'x'}),
       ('testimonial', {}), ('status', {'name': 'Shop', 'text': 'Open = purple'}), ('deadlines', {'text': '31-03-2027 x'}), ('pricetag', {'text': 'TV', 'to': '0'}), ('pricetag', {'text': 'TV', 'to': '100', 'doneText': '90'})]
for t, w in bad:
    s, x = r('PUT', '/api/ds/playlists', {'name': 'Bad', 'items': [{'kind': 'widget', 'widget': dict(w, type=t)}]}); ok(s == 400, f'{t}: refused ({(x or {}).get("error", "")[:70]})', x)
s, g = r('PUT', '/api/ds/playlists', {'name': 'Greet default', 'items': [{'kind': 'widget', 'widget': {'type': 'greet'}}]}); ok(s == 200 and 'സ്വാഗതം' in g['items'][0]['widget']['text'], 'greet without words: Welcome in 9 languages')
for n, v in [('Inside', '23'), ('Home', '2'), ('Away', '1'), ('Solar power', '31.5'), ('Shop', 'Open')]: r('POST', '/api/ds/counter', {'name': n, 'value': v})

from playwright.sync_api import sync_playwright
expect = {'digital': 'Kochi office', 'since': '412', 'nextup': 'Bus to Kochi', 'rating': '4.7', 'daymenu': 'Special of ' + today.strftime('%a'), 'html': None, 'holiday': 'in 9 days',
          'onduty': 'Dr. Rao', 'occupancy': 'Please wait', 'vcard': 'Meera Menon', 'upi': '₹150', 'scoreboard': 'Second half', 'wayfinding': 'Food court', 'gauge': None, 'spotlight': 'Employee of the month',
          'testimonial': 'Ramesh K.', 'status': 'Come in!', 'deadlines': 'GST return', 'pricetag': '30% off', 'greet': None}
with sync_playwright() as pw:
    br = pw.chromium.launch(executable_path='/usr/bin/google-chrome', args=['--no-sandbox'])
    ctx = br.new_context(viewport={'width': 1280, 'height': 720})
    pg = ctx.new_page(); pg.goto(B + '/'); pg.evaluate("() => fetch('/api/login',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({username:'admin',password:'admin'})})")
    errs = []; pg.on('pageerror', lambda e: errs.append(str(e)))
    for t, w in W.items():
        s, one = r('PUT', '/api/ds/playlists', {'name': 'Only ' + t, 'items': [{'kind': 'widget', 'widget': dict(w, type=t), 'secs': 60}]})
        pg.goto(B + '/signage?preview=' + urllib.parse.quote('playlist:' + one['id'])); pg.wait_for_timeout(2500)
        txt = pg.evaluate("[...document.querySelectorAll('.wdg')].map(e=>e.innerText).join(' | ')")
        pg.screenshot(path=f'{A.shots}/{t}.png')
        if t == 'html':
            fr = pg.frames[-1]; ftxt = fr.evaluate("document.body.innerText") if fr != pg.main_frame else ''
            ok('Hello from HTML and script' in ftxt, 'html: drawn, its script runs in the closed box', ftxt)
            ok(pg.evaluate("document.querySelector('.wdg iframe').getAttribute('sandbox')") == 'allow-scripts', 'html: the box has no same-origin access')
        elif t == 'greet': ok('Welcome' in txt or 'സ്വാഗതം' in txt, f'greet is drawn ({txt!r})', txt)
        elif t == 'gauge': ok(pg.evaluate("!!document.querySelector('.w4gauge svg') && document.querySelector('.w4gauge').textContent.includes('31.5')"), 'gauge: the dial shows 31.5')
        else: ok(expect[t] in txt, f'{t} is drawn ({txt[:80]!r})', txt[:300])
        if t == 'occupancy': ok(pg.evaluate("getComputedStyle(document.querySelector('.wdg')).backgroundColor") == 'rgb(180, 35, 24)', 'occupancy: red when full (23 of 20)')
        if t == 'status': ok(pg.evaluate("getComputedStyle(document.querySelector('.wdg')).backgroundColor") == 'rgb(21, 127, 59)', 'status: green for Open')
        if t in ('vcard', 'upi'): ok(pg.evaluate("!!document.querySelector('.wqrb svg')"), f'{t}: a QR code')
        if t in ('spotlight', 'pricetag'):
            pg.wait_for_timeout(500); ok('url(' in pg.evaluate("document.querySelector('.w4pic').style.backgroundImage"), f'{t}: the picture from the media library')
    # occupancy turns green when people leave
    s, one = r('PUT', '/api/ds/playlists', {'name': 'Occ', 'items': [{'kind': 'widget', 'widget': dict(W['occupancy'], type='occupancy'), 'secs': 60}]})
    pg.goto(B + '/signage?preview=' + urllib.parse.quote('playlist:' + one['id'])); pg.wait_for_timeout(1500)
    r('POST', '/api/ds/counter', {'name': 'Inside', 'value': '12'}); pg.reload(); pg.wait_for_timeout(2500)
    ok('Please come in' in pg.inner_text('.wdg'), 'occupancy: "Please come in" when there is room again', pg.inner_text('.wdg'))
    src = urllib.request.urlopen(B + '/app.js').read().decode()
    blk = src[src.index('const DG_WIDGETS = ['):src.index(']];', src.index('const DG_WIDGETS = ['))]
    n = len(re.findall(r"\['[a-z0-9]+', '", blk)); ok(n == 60, f'the console offers 60 widgets ({n})')
    ok(not errs, 'no script errors on the player page', errs)
    br.close()
print('PASS' if fails == 0 else f'{fails} FAILED'); sys.exit(1 if fails else 0)
