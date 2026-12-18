# 13 Dec 2026: Sign Pro phase 2d (Private AI for signage) against a fresh Wall Pro on :8096. Write my slide with the
# quick built-in writer (no model), then with an AI box that answers like llama-server; translating a slide.
import json, urllib.request, http.cookiejar, time, threading, argparse
from http.server import BaseHTTPRequestHandler, HTTPServer
ap = argparse.ArgumentParser(); ap.add_argument('--base', default='http://127.0.0.1:8096'); ap.add_argument('--box', type=int, default=8098); A = ap.parse_args(); B = A.base
class Box(BaseHTTPRequestHandler):
    def log_message(self, *a): pass
    def do_GET(self):
        self.send_response(200 if self.headers.get('Authorization') == 'Bearer box-key' else 401); self.end_headers(); self.wfile.write(b'{"status":"ok"}')
    def do_POST(self):
        b = json.loads(self.rfile.read(int(self.headers.get('Content-Length', 0))))
        sys_, user = b['messages'][0]['content'], b['messages'][1]['content']
        if isinstance(user, list): ans = '2'   # a camera picture: how many people look (audience counter)
        elif 'proofread' in sys_:
            w = 'Biriyani' if 'Biriyani' in user else user.split('\n')[0][3:].split(' ')[0]
            ans = json.dumps({'issues': [{'text': w, 'fix': 'Biryani' if w == 'Biriyani' else w + 'X', 'why': 'spelling'}, {'text': 'not on the slide', 'fix': 'x', 'why': ''}]}, ensure_ascii=False)
        elif 'Translate' in sys_:
            src = json.loads(user)
            out = {'texts': ['ML ' + t for t in src['texts']], 'rows': [{'name': 'ML ' + r['name'], 'price': r['price'], 'note': r['note']} for r in src['rows']]}
            ans = json.dumps(out, ensure_ascii=False)
        elif 'garbage' in user: ans = 'Sorry, I cannot help with that.'
        elif 'menu' in user.lower(): ans = 'Here you go: {"template":"menu6","texts":["Breakfast"],"rows":[{"name":"Dosa","price":"₹70","note":""},{"name":"Idli","price":"₹40","note":"2 pieces"}]}'
        else: ans = '{"template":"offer","texts":["ഇന്ന് മാത്രം","20% കിഴിവ്","എല്ലാ ബിരിയാണിക്കും","ചോദിക്കൂ"],"rows":[]}'
        self.send_response(200); self.send_header('Content-Type', 'application/json'); self.end_headers()
        self.wfile.write(json.dumps({'choices': [{'message': {'content': ans}}]}).encode())
srv = HTTPServer(('127.0.0.1', A.box), Box); threading.Thread(target=srv.serve_forever, daemon=True).start()
op = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
def r(m, p, b=None):
    try:
        x = op.open(urllib.request.Request(B + p, data=None if b is None else json.dumps(b).encode(), method=m, headers={'Content-Type': 'application/json'}))
        t = x.read(); return x.status, (json.loads(t) if t else None)
    except urllib.error.HTTPError as e:
        t = e.read()
        try: return e.code, json.loads(t)
        except Exception: return e.code, t[:200]
fails = 0
def ok(c, what, extra=None):
    global fails
    print(("ok   " if c else "FAIL ") + what + ("" if c else f"  {extra}")); fails += 0 if c else 1
r('POST', '/api/login', {'username': 'admin', 'password': 'admin'})
W = lambda p, lang='en', shape='landscape': r('POST', '/api/ds/ai/write', {'prompt': p, 'lang': lang, 'shape': shape})
# Quick writer: no model running.
s, st = r('GET', '/api/ds/ai'); ok(s == 200 and st['allowed'] and not st['model'] and 'quick' in st['message'], 'no model: the quick writer is used', st)
s, x = W('Biryani offer 20% off today, red colours'); ok(s == 200 and x['template'] == 'offer' and x['texts'][1] == '20% OFF' and 'biryani' in x['texts'][2].lower() and x['colors'][0] == '#b91c1c' and not x['model'], 'an offer, in red', x)
s, x = W('Biryani offer 20% off today', shape='portrait'); ok(x['template'] == 'poster', 'on a portrait screen: the poster', x)
s, x = W('Breakfast menu: masala dosa 70, idli 40, poori 65, filter coffee 25, tea 20'); ok(x['template'] == 'menu6' and len(x['rows']) == 5 and x['rows'][0] == {'name': 'Masala dosa', 'price': '₹70', 'note': ''} and x['texts'][0] == 'Breakfast menu', 'a menu with its prices', x)
s, x = W('Events: Board meeting 10:00, ERP training 14:00, Team dinner 19:30'); ok(x['template'] == 'events' and [e['price'] for e in x['rows']] == ['10:00', '14:00', '19:30'], 'events with their times', x)
s, x = W('Welcome Mr. Rahul Menon from Kochi Metro'); ok(x['template'] == 'welcome' and 'Rahul Menon' in x['texts'][1], 'a welcome', x)
s, x = W('Happy birthday Anjali Nair'); ok(x['template'] == 'birthday' and x['texts'][1] == 'Anjali Nair', 'a birthday', x)
s, x = W('We are closed on 25 December, open again on 26 December'); ok(x['template'] == 'closed' and '25 December' in x['texts'][0], 'a holiday notice', x)
s, x = W('Now serving A 042 counter 3'); ok(x['template'] == 'token' and x['texts'][1:] == ['A 042', 'Counter 3'], 'a token number', x)
s, x = W('Fire drill on Friday at 11 am. Gather at the car park'); ok(x['template'] == 'notice' and 'Fire drill' in x['texts'][1], 'anything else: a notice', x)
s, x = W('Biryani offer 20% off', 'ml'); ok(x['lang'] == 'en' and 'Malayalam needs the AI model' in x['note'], 'another language needs the model: said so', x)
s, x = W('hi'); ok(s == 400, 'too short a request is refused')
s, x = r('POST', '/api/ds/ai/translate', {'lang': 'ml', 'texts': ['Hello'], 'rows': []}); ok(s == 409, 'translating needs the model', x)
s, x = r('POST', '/api/ds/ai/check', {'texts': ['Biriyani 20% off']}); ok(s == 200 and not x['model'] and x['issues'] == [], 'spelling check without the model: nothing, and says so', x)
# With an AI box (the vision model writes too).
r('PUT', '/api/ai', {'on': True, 'visionOn': True, 'visionUrl': f'http://127.0.0.1:{A.box}', 'visionKey': 'box-key'})
for _ in range(20):
    s, st = r('GET', '/api/ds/ai')
    if st['model']: break
    time.sleep(2)
ok(st['model'], 'with the AI box: the AI writes', st)
s, x = W('Biryani offer 20% off today, red colours', 'ml'); ok(s == 200 and x['model'] and x['template'] == 'offer' and x['texts'][1] == '20% കിഴിവ്' and x['lang'] == 'ml' and x['colors'][0] == '#b91c1c', 'the AI writes the slide in Malayalam, colours kept', x)
s, x = W('Breakfast menu please'); ok(x['model'] and x['template'] == 'menu6' and x['rows'][1]['note'] == '2 pieces', 'JSON found inside the answer', x)
s, x = W('garbage offer 20% off'); ok(s == 200 and not x['model'] and x['template'] == 'offer', 'an unusable answer: the quick writer instead', x)
s, x = r('POST', '/api/ds/ai/translate', {'lang': 'ml', 'texts': ['Menu', 'Open till 11 pm'], 'rows': [{'name': 'Dosa', 'price': '₹70', 'note': ''}]})
ok(s == 200 and x['texts'] == ['ML Menu', 'ML Open till 11 pm'] and x['rows'][0]['name'] == 'ML Dosa' and x['rows'][0]['price'] == '₹70', 'a slide translated, prices kept', x)
s, x = r('POST', '/api/ds/ai/check', {'texts': ['Chicken Biriyani 20% off', 'Open till 11 pm']})
ok(s == 200 and x['model'] and x['issues'] == [{'text': 'Biriyani', 'fix': 'Biryani', 'why': 'spelling'}], 'spelling mistakes found; only words that are on the slide', x)
# Part 3, smart content: rules on items are checked, kept and sent to the screens.
items = [{'kind': 'text', 'title': 'Umbrellas', 'secs': 5, 'when': {'kind': 'weather', 'is': 'rain'}},
         {'kind': 'text', 'title': 'Cold drinks', 'secs': 5, 'when': {'kind': 'temp', 'op': 'above', 'value': 30}},
         {'kind': 'text', 'title': 'Breakfast', 'secs': 5, 'when': {'kind': 'time', 'from': '07:00', 'to': '11:00', 'days': [1, 2, 3, 3, 9]}},
         {'kind': 'text', 'title': 'Skip the queue', 'secs': 5, 'when': {'kind': 'counter', 'name': 'Queue', 'op': 'above', 'value': 10}},
         {'kind': 'text', 'title': 'Advert', 'secs': 5, 'when': {'kind': 'audience', 'op': 'above', 'value': 0}},
         {'kind': 'text', 'title': 'Menu', 'secs': 5}]
s, pl = r('PUT', '/api/ds/playlists', {'name': 'Smart', 'items': items}); ok(s == 200 and pl['items'][0]['when']['is'] == 'rain' and pl['items'][2]['when']['days'] == [1, 2, 3] and pl['items'][5].get('when') is None, 'rules kept (days cleaned)', pl['items'] if s == 200 else pl)
for bad in [{'kind': 'weather', 'is': 'hail'}, {'kind': 'time', 'from': '25:00', 'to': '10:00'}, {'kind': 'time', 'from': '10:00', 'to': '10:00'}, {'kind': 'counter', 'name': ''}, {'kind': 'magic'}]:
    s, x = r('PUT', '/api/ds/playlists', {'name': 'Bad', 'items': [{'kind': 'text', 'title': 'x', 'when': bad}]}); ok(s == 400, 'an incomplete rule is refused: ' + json.dumps(bad), x)
s, pr = r('POST', '/signage/api/pair', {}); s, pp = r('POST', '/api/ds/players/pair', {'code': pr['code'], 'name': 'Shop'}); s, poll = r('GET', '/signage/api/pair/' + pr['id']); K = poll['key']
r('PUT', '/api/ds/default', {'content': 'playlist:' + pl['id']})
s, bd = r('GET', '/signage/api/bundle?k=' + K); its = bd['playlists'][pl['id']]['items']
ok({k: v for k, v in its[1]['when'].items() if k in ('kind', 'is', 'op', 'value', 'name', 'from', 'to', 'days')} == {'kind': 'temp', 'is': '', 'op': 'above', 'value': 30, 'name': '', 'from': '', 'to': '', 'days': []} and not its[1]['when'].get('also'), 'the screen gets the rules', its[1].get('when'))
s, f = r('GET', '/signage/api/facts?k=' + K); ok(s == 200 and f.get('weather') is None and f.get('audience') is None, 'facts for the screen: nothing known yet', f)
# Part 4, the audience counter (here the AI box counts; with the AI pack, the face detector on the controller).
import base64
jpg = 'data:image/jpeg;base64,' + base64.b64encode(b'\xff\xd8\xff\xe0' + b'\x00' * 400 + b'\xff\xd9').decode()
pid = pp['id']
s, x = r('POST', '/signage/api/look?k=' + K, {'img': jpg, 'items': its[0]['id']}); ok(s == 409 and x['stop'], 'counting is off for the screen: it is told to stop', x)
s, x = r('PUT', '/api/ds/players/' + pid, {'audience': True}); s, bd = r('GET', '/signage/api/bundle?k=' + K); ok(bd['screen']['audience'], 'switched on: the screen is told to count', bd['screen'])
s, x = r('POST', '/signage/api/look?k=' + K, {'img': jpg, 'items': its[0]['id'] + ',' + its[5]['id']}); ok(s == 200 and x['n'] == 2 and x['by'] == 'vision', 'a camera picture: 2 people looking', x)
s, x = r('POST', '/signage/api/look?k=' + K, {'img': jpg, 'items': its[0]['id']}); ok(s == 200 and x['n'] == 2, 'the vision AI is asked at most every 10 s; the last number stands', x)
s, x = r('POST', '/signage/api/look?k=' + K, {'img': 'data:image/jpeg;base64,AAAA'}); ok(s == 400, 'not a picture: refused', x)
s, f = r('GET', '/signage/api/facts?k=' + K); ok(f.get('audience') == 2, 'the screen\'s facts: 2 watching (for audience rules)', f)
s, v = r('GET', '/api/ds'); pv = [p for p in v['players'] if p['id'] == pid][0]; ok(pv['audience'] and pv['watching'] == 2, 'the console sees 2 watching', {k: pv.get(k) for k in ('audience', 'watching')})
s, rp = r('GET', '/api/ds/reports'); au = rp['audience']; ai = {x['item']: x for x in au['items']}
ok(au['views'] == 2 and ai[its[0]['id']]['views'] == 2 and ai[its[5]['id']]['views'] == 2 and ai[its[0]['id']]['peak'] == 2, 'views per item in the report', au)
s, rp = r('GET', '/api/ds/reports?player=nobody'); ok(rp['audience']['views'] == 0, 'other screens: no views', rp['audience'])
s, x = r('POST', '/api/ds/ai/translate', {'lang': 'fr', 'texts': ['Menu']}); ok(s == 400, 'a language not offered is refused')
print('FAILED' if fails else 'ALL PASSED', fails); srv.shutdown(); raise SystemExit(1 if fails else 0)
