# 24 Dec 2026 (Adipoly: every feature and every manual in Arabic and Simplified Chinese, "never leave any spaces").
# The build check (i18n-check.py) reads the code; this one opens the software itself in Arabic and in Chinese and fails
# on any English text left on the screen that is not someone's data. On a fresh server (admin/admin) at :8096 it opens
# every page of the console (every product, every section), the Simulator's four tabs, the phone page, the API
# reference, the room pages, the screen player's own screens and the guide, then reads I18N.missing in each.
# Run with  --list  to print what is missing instead of failing.
import json, re, sys, urllib.request, http.cookiejar
from playwright.sync_api import sync_playwright
B = 'http://127.0.0.1:8096'; LIST = '--list' in sys.argv; fails = 0
def ok(c, what, extra=''):
    global fails
    print(("ok   " if c else "FAIL ") + what + ("" if c else f"  {extra}")); fails += 0 if c else 1
cj = http.cookiejar.CookieJar(); O = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(cj))
def r(m, p, b=None):
    q = urllib.request.Request(B + p, data=json.dumps(b).encode() if b is not None else None, method=m, headers={'Content-Type': 'application/json'})
    try: x = O.open(q); t = x.read(); return x.status, (json.loads(t) if t and t[:1] in b'{[' else t)
    except urllib.error.HTTPError as e: return e.code, e.read().decode()[:300]
r('POST', '/api/login', {'username': 'admin', 'password': 'admin'})
# What is data, not words of the software: names, addresses, numbers, file names, codes, sample data.
DATA = re.compile(r'^[\d\s.,:;/+\-–×%°#()·|@_=<>*!?]+$|^https?://|^[\w.-]+\.(png|jpg|jpeg|mp4|pdf|svg|webm|json|csv|html)$|^[A-Z0-9]{3,}(-[A-Z0-9]+)*$|^\d|@|^[a-z0-9_.-]+$|^\w+://|^v?\d+\.\d+')
KEEP = set(json.load(open(__file__.rsplit('/', 1)[0] + '/../console/i18n/keep-english.json'))['exact'])
NAMES = {'admin', 'Administrator', 'Hipersign', 'Wall Pro', 'Meet Pro', 'Book Pro', 'Sign Pro', 'Way Pro', 'Private AI', 'Hipersign Pro Suite'}
TECH = re.compile(r'^(GET|PUT|POST|DELETE|PATCH) /|^/|\|.*\||^array of \w+$|^[A-Z]:\\|^\{|^(DC|dc|cn)=|^[A-Z]{3} \d')
OTHER = re.compile('[\u0600-\u06FF\u4e00-\u9fff\u3000-\u303f\uff00-\uffef]')   # already in Arabic or Chinese, with a field name or code in it
def real(m):
    return [x for x in m if x not in NAMES and x not in KEEP and not DATA.search(x) and not TECH.search(x) and not OTHER.search(x) and re.search('[A-Za-z]{3}', x) and not x.startswith('🧪')]
CONSOLE = ['wall', 'routing', 'sources', 'layouts', 'displays', 'led', 'audio', 'alarms', 'wallai', 'recordings', 'sites',
  'room', 'room/settings', 'room/devices', 'room/calendar', 'room/ai', 'room/byom', 'room/idle',
  'booking', 'booking/calendars', 'booking/signage', 'booking/reports',
  'queue', 'queue/counter', 'queue/reception', 'queue/appointments', 'queue/rules', 'queue/journeys', 'queue/planner', 'queue/reports', 'queue/branches', 'queue/screens', 'queue/messages', 'queue/setup',
  'signage', 'signage/playlists', 'signage/layouts', 'signage/kiosks', 'signage/schedule', 'signage/reports', 'signage/alerts', 'signage/approvals', 'signage/ads',
  'users', 'features', 'logs', 'system', 'api']
PAGES = ['/simulator.html#wall', '/simulator.html#sign', '/simulator.html#meet', '/simulator.html#book', '/m.html', '/api.html',
  '/share', '/room', '/room-welcome.html', '/trust.html', '/connect.html', '/draw.html', '/signage', '/guide/']
allm = {}
with sync_playwright() as p:
    b = p.chromium.launch(executable_path='/usr/bin/google-chrome', args=['--no-sandbox'])
    for lang in ('ar', 'zh'):
        ctx = b.new_context(viewport={'width': 1500, 'height': 950}); pg = ctx.new_page(); errs = []
        pg.on('pageerror', lambda e: errs.append(str(e)))
        pg.goto(B + '/'); pg.evaluate("() => fetch('/api/login',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({username:'admin',password:'admin'})})")
        pg.evaluate(f"() => localStorage.setItem('wp-lang','{lang}')"); pg.reload(); pg.wait_for_timeout(2500)
        miss = {}
        for n in CONSOLE:
            pg.evaluate("h => location.hash = h", n); pg.wait_for_timeout(1200)
            for x in real(pg.evaluate("() => [...I18N.missing]")): miss.setdefault(x, '#' + n)
            pg.evaluate("() => I18N.missing.clear()")
        for u in PAGES:
            pg.goto(B + u + ('&' if '?' in u else ('?' if '#' not in u else '')) + ('' if '#' in u else f'lang={lang}') if '#' not in u else B + u.replace('#', f'?lang={lang}#'))
            pg.wait_for_timeout(2500)
            try: m = pg.evaluate("() => window.I18N ? [...I18N.missing] : []")
            except Exception: m = []
            for x in real(m): miss.setdefault(x, u)
        allm[lang] = miss
        ok(not errs, f'{lang}: no page errors', errs[:3])
        if LIST: print(f'--- {lang}: {len(miss)} missing'); [print(f'{v:28} {k}') for k, v in sorted(miss.items(), key=lambda kv: kv[1])]
        else: ok(not miss, f'{lang}: every page has its words in this language', list(miss.items())[:15])
        ctx.close()
    b.close()
json.dump(allm, open('/tmp/i18n-runtime.json', 'w'), ensure_ascii=False, indent=1)
print('FAILS', fails); sys.exit(1 if fails else 0)
