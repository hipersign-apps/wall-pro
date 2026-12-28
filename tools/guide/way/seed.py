# 28 Dec 2026: the demo site for the Way Pro user guide pictures: "Lumen Mall", one of Way Pro's twelve ready-made sample
# buildings (console/way/demos.js: every shop, offer and time in it is invented), published, with two kiosks connected the
# way a real kiosk is (the same /api/way/pair calls) and a fortnight of invented visits for the Insights page. The kiosks'
# keys and the venue are kept in $GUIDE_WORK/way-keys.json for capture_all.py. No real person or customer is shown.
# Usage: python3 tools/guide/way/seed.py   (a fresh server on 127.0.0.1:8096, admin / admin; sets the demo password)
import json, os, random, subprocess, datetime, urllib.request, http.cookiejar
B = 'http://127.0.0.1:8096'; PW = 'Manual-demo-2026!'; WORK = os.environ.get('GUIDE_WORK', '/tmp/guide-way-work')
ROOT = os.path.dirname(os.path.abspath(__file__)) + '/../../..'
cj = http.cookiejar.CookieJar(); O = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(cj)); ANON = urllib.request.build_opener()
def r(m, p, b=None, opener=None, h=None):
    q = urllib.request.Request(B + p, data=json.dumps(b).encode() if b is not None else None, method=m, headers={'Content-Type': 'application/json', **(h or {})})
    try: x = (opener or O).open(q); t = x.read(); return x.status, (json.loads(t) if t and t[:1] in b'{[' else t)
    except urllib.error.HTTPError as e: return e.code, e.read().decode()[:300]
s, _ = r('POST', '/api/login', {'username': 'admin', 'password': 'admin'})
if s == 200: r('POST', '/api/me/password', {'current': 'admin', 'next': PW})
s, _ = r('POST', '/api/login', {'username': 'admin', 'password': PW}); assert s == 200, ('login', s)
demos = json.loads(subprocess.check_output(['node', '-e', "process.stdout.write(JSON.stringify(require(process.argv[1])))", ROOT + '/console/way/demos.js']))
mall = next(d for d in demos if d['id'] == 'mall'); mall = {k: v for k, v in mall.items() if k not in ('id', 'icon', 'type', 'sell')}
mall['phone'] = True
s, v = r('POST', '/api/way/venues', {'venue': mall}); assert s == 200, ('venue', s, v)
VID = v['id']; print('venue', VID)
s, x = r('POST', f'/api/way/venues/{VID}/publish', {'note': 'Opening day'}); print('publish', s)
s, v = r('GET', f'/api/way/venues/{VID}'); V = v['venue']
for l in V['list']: l['when'] = {'Till 22:00': '10:00–22:00', 'All day': '10:00–22:00', 'Till 20:00': '10:00–20:00'}.get(l['when'], l['when'])   # times only: the same in every language
V['tours'] = [{'id': 't1', 'name': {'en': 'Family day out', 'ar': 'يوم عائلي', 'zh': '家庭欢乐日'}, 'stops': ['steps', 'play', 'gelato', 'cinema']},
              {'id': 't2', 'name': {'en': 'New in the mall', 'ar': 'الجديد في المول', 'zh': '商场新店'}, 'stops': ['saffron', 'luma', 'olive']}]
for pl in V['places']:
    if pl['id'] == 'volt': pl['desc'] = {'en': 'Phones, laptops, TVs and gaming. Repairs at the back of the store.', 'ar': 'هواتف وحواسيب وتلفزيونات وألعاب. الصيانة في آخر المتجر.', 'zh': '手机、电脑、电视和游戏设备。店内后方提供维修。'}; pl['phone'] = '+971 4 555 0142'
s, x = r('PUT', f'/api/way/venues/{VID}', V)
s, x = r('POST', f'/api/way/venues/{VID}/publish', {'note': 'New offers on the live list'}); print('publish 2', s)
keys = {'venue': VID, 'token': V.get('token'), 'kiosks': {}}
places = [p['id'] for p in V['places'] if p.get('cat') not in ('park', 'parking') and not p['id'].startswith('z')]
for name, at in [('Entrance kiosk', 'k1'), ('Food court kiosk', 'k2')]:
    s, p = r('POST', '/api/way/pair', {}, opener=ANON); assert s == 200, ('pair', s, p)
    s, k = r('POST', '/api/way/kiosks', {'code': p['code'], 'venue': VID, 'name': name, 'at': at}); assert s == 200, ('kiosk', s, k)
    s, c = r('POST', '/api/way/pair/check', {'code': p['code'], 'secret': p['secret']}, opener=ANON)
    keys['kiosks'][at] = {'id': k['id'], 'key': c['key'], 'name': name}
# a fortnight of invented visits, so Insights has something to show
rnd = random.Random(7); now = datetime.datetime.now().astimezone()
words = ['shoes', 'toilets', 'atm', 'coffee', 'pharmacy', 'cinema', 'parking', 'kids', 'phone repair', 'perfume']
for at, k in keys['kiosks'].items():
    ev = []
    for d in range(13, -1, -1):
        for i in range(rnd.randint(25, 60) if at == 'k1' else rnd.randint(12, 35)):
            t = (now - datetime.timedelta(days=d)).replace(hour=rnd.choice([10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21]), minute=rnd.randint(0, 59))
            iso = t.isoformat(); l = rnd.choices(['en', 'ar', 'zh'], [6, 3, 1])[0]
            ev.append({'t': 'touch', 'k': '', 'l': l, 'at': iso})
            pl = rnd.choice(places[:18]); ev.append({'t': 'place', 'k': pl, 'at': iso}); ev.append({'t': 'route', 'k': pl, 'at': iso, **({'free': True} if rnd.random() < .1 else {})})
            if rnd.random() < .5: w = rnd.choice(words); ev.append({'t': 'search', 'k': w, 'at': iso, **({'ok': False} if w in ('kids', 'phone repair') and rnd.random() < .5 else {})})
    for i in range(0, len(ev), 190):
        s, x = r('POST', '/api/way/k/beat', {'v': 2, 'ev': ev[i:i + 190], 'size': '1080×1920', 'ua': 'Guide demo kiosk'}, opener=ANON, h={'X-Way-Key': k['key']})
        if s != 200: print('beat', s, x); break
for u in [('sara.k', 'Sara Khan', 'Operator'), ('li.wei', 'Li Wei', 'Editor')]:
    s, x = r('POST', '/api/users', {'username': u[0], 'name': u[1], 'role': u[2], 'password': 'Demo-user-pass-2026!'})
    if s != 200: print('user', u, s, x)
os.makedirs(WORK, exist_ok=True); json.dump(keys, open(os.path.join(WORK, 'way-keys.json'), 'w'))
print('seeded', VID, list(keys['kiosks']))
