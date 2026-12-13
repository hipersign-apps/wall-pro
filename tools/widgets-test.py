# 12 Dec 2026: Sign Pro widgets on a fresh server (admin/admin) started with WALLPRO_OPENMETEO and WALLPRO_GEOCODE set to
# the mock (tools/feeds-mock.py, started here): saving each widget, what the screens fetch through the controller
# (weather, news, tables, a Google Sheet link), that only addresses used by widgets can be fetched, counters.
import json, sys, os, time, subprocess, urllib.request, urllib.parse, http.cookiejar, argparse
ap = argparse.ArgumentParser(); ap.add_argument('--base', default='http://127.0.0.1:8096'); ap.add_argument('--mock', type=int, default=8099); A = ap.parse_args(); B = A.base
M = f'http://127.0.0.1:{A.mock}'
op = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
def r(m, p, b=None, jar=True):
    o = op if jar else urllib.request.build_opener()
    try:
        x = o.open(urllib.request.Request(B + p, data=None if b is None else json.dumps(b).encode(), method=m, headers={'Content-Type': 'application/json'}))
        t = x.read(); return x.status, (json.loads(t) if t else None)
    except urllib.error.HTTPError as e:
        t = e.read()
        try: return e.code, json.loads(t)
        except Exception: return e.code, t[:200]
fails = 0
def ok(c, what, extra=None):
    global fails
    print(("ok   " if c else "FAIL ") + what + ("" if c else f"  {extra}")); fails += 0 if c else 1
here = os.path.dirname(os.path.abspath(__file__))
mock = subprocess.Popen([sys.executable, os.path.join(here, 'feeds-mock.py'), '--port', str(A.mock)], stdout=subprocess.DEVNULL); time.sleep(1)
try:
    r('POST', '/api/login', {'username': 'admin', 'password': 'admin'})
    s, g = r('GET', '/api/ds/geocode?q=Kochi'); ok(s == 200 and g[0]['name'] == 'Kochi' and abs(g[0]['lat'] - 9.94) < .01, 'city search finds Kochi', g)
    W = lambda w, secs=20: {'kind': 'widget', 'widget': w, 'secs': secs}
    s, pl = r('PUT', '/api/ds/playlists', {'name': 'Widgets', 'items': [
        W({'type': 'clock', 'h24': True}), W({'type': 'countdown', 'to': '2027-01-01T00:00', 'doneText': 'Happy new year'}),
        W({'type': 'weather', 'lat': 9.93988, 'lon': 76.26022, 'place': 'Kochi'}), W({'type': 'rss', 'url': M + '/news.xml'}),
        W({'type': 'sheet', 'url': M + '/prices.csv'}), W({'type': 'youtube', 'url': 'https://youtu.be/dQw4w9WgXcQ'}),
        W({'type': 'qr', 'url': 'https://example.com', 'caption': 'Scan me'}), W({'type': 'counter', 'name': 'Counter 1'}),
        {'kind': 'web', 'url': 'https://example.com', 'secs': 30, 'refresh': 5, 'zoom': 150, 'scroll': 300}]})
    its = pl['items'] if s == 200 else []
    ok(s == 200 and len(its) == 9 and its[2]['title'] == 'Weather: Kochi' and its[0]['title'] == 'Clock' and its[7]['title'] == 'Now serving: Counter 1' and its[7]['widget']['title'] == '', 'every kind of widget saved, with a title', pl)
    ok(its and its[8]['refresh'] == 5 and its[8]['zoom'] == 150 and its[8]['scroll'] == 300, 'a web page keeps its reload, zoom and scroll', its[8] if its else None)
    for w, why in [({'type': 'weather', 'lat': 0, 'lon': 0}, 'a weather widget without a place'), ({'type': 'youtube', 'url': 'https://example.com/x'}, 'a YouTube widget with another link'),
                   ({'type': 'countdown', 'to': 'soon'}, 'a countdown without a date'), ({'type': 'rss', 'url': 'file:///etc/passwd'}, 'a feed that is not a web address'), ({'type': 'party'}, 'an unknown widget')]:
        s, x = r('PUT', '/api/ds/playlists', {'name': 'bad', 'items': [W(w)]}); ok(s == 400, why + ' is refused', x)
    s, sh = r('PUT', '/api/ds/playlists', {'name': 'Sheet link', 'items': [W({'type': 'sheet', 'url': 'https://docs.google.com/spreadsheets/d/1AbC_dEf-123/edit#gid=456'})]})
    ok(s == 200 and sh['items'][0]['widget']['url'] == 'https://docs.google.com/spreadsheets/d/1AbC_dEf-123/export?format=csv&gid=456', 'a Google Sheet link becomes its CSV address', sh)
    s, wx = r('GET', '/signage/api/weather?lat=9.94&lon=76.26'); ok(s == 200 and wx['current']['temperature_2m'] == 31.4 and len(wx['daily']['time']) == 4, 'weather for Kochi comes through the controller', wx)
    s, wx = r('GET', '/signage/api/weather?lat=9.94&lon=76.26'); s2, h = 200, json.loads(urllib.request.urlopen(M + '/hits').read()); ok(h['forecast'] == 1, 'weather is kept for 15 minutes (asked once)', h)
    s, x = r('GET', '/signage/api/weather?lat=51.5&lon=-0.12'); ok(s == 403, 'weather for a place no widget uses is refused', x)
    s, nw = r('GET', '/signage/api/feed?u=' + urllib.parse.quote(M + '/news.xml')); ok(s == 200 and nw['title'] == 'Test news' and len(nw['items']) == 7 and nw['items'][0]['title'] == 'Headline 1', 'news headlines read from RSS', nw)
    s, tb = r('GET', '/signage/api/feed?u=' + urllib.parse.quote(M + '/prices.csv'))
    ok(s == 200 and tb['rows'][0] == ['Item', 'Price', 'Note'] and tb['rows'][1] == ['Dosa', '₹70', 'with chutney, sambar'] and tb['rows'][2][0] == 'Say "hi"' and tb['rows'][3][2] == 'two\nlines', 'the CSV table is read with quotes, commas and line breaks', tb)
    s, x = r('GET', '/signage/api/feed?u=' + urllib.parse.quote('http://169.254.169.254/latest/meta-data')); ok(s == 403, 'an address no widget uses cannot be fetched (not an open proxy)', x)
    s, x = r('GET', '/signage/api/feed?u=' + urllib.parse.quote(M + '/news.xml'), jar=False); ok(s == 401, 'a stranger (not a paired screen, not signed in) gets nothing', x)
    # Counters
    s, c = r('POST', '/api/ds/counter', {'name': 'Counter 1', 'value': 'A 041'}); ok(s == 200 and c['value'] == 'A 041', 'counter set to A 041', c)
    s, c = r('POST', '/api/ds/counter', {'name': 'Counter 1', 'step': 'next'}); ok(s == 200 and c['value'] == 'A 042', 'next: A 042 (letters and zeros kept)', c)
    s, c = r('POST', '/api/ds/counter', {'name': 'Counter 1', 'step': 'prev'}); s, c = r('POST', '/api/ds/counter', {'name': 'Counter 1', 'step': 'prev'}); ok(c['value'] == 'A 040', 'previous twice: A 040', c)
    s, c = r('POST', '/api/ds/counter', {'name': 'Counter 1', 'step': 'reset'}); ok(c['value'] == 'A 001', 'reset: A 001', c)
    s, c = r('POST', '/api/ds/counter', {'name': 'Counter 1', 'value': 'x' * 30}); ok(s == 400, 'a counter value over 20 characters is refused', c)
    s, v = r('GET', '/api/ds'); ok(v['counters'].get('Counter 1') == 'A 001', 'the console sees the counter', v.get('counters'))
    # A screen gets widgets and counters in its bundle.
    s, pr = r('POST', '/signage/api/pair', {}, jar=False); s, pp = r('POST', '/api/ds/players/pair', {'code': pr['code'], 'name': 'Queue'})
    s, x = r('PUT', '/api/ds/default', {'content': 'playlist:' + pl['id']})
    s, poll = r('GET', '/signage/api/pair/' + pr['id'], jar=False); K = poll['key']
    s, b1 = r('GET', '/signage/api/bundle?k=' + K, jar=False)
    ok(s == 200 and b1['counters']['Counter 1'] == 'A 001' and any(i.get('widget', {}) and i['widget']['type'] == 'weather' for i in b1['playlists'][pl['id']]['items']), 'the screen gets the widgets and the counter', b1.get('counters'))
    s, v1 = r('GET', '/signage/api/v?k=' + K, jar=False); r('POST', '/api/ds/counter', {'name': 'Counter 1', 'step': 'next'}); s, v2 = r('GET', '/signage/api/v?k=' + K, jar=False)
    ok(v1['v'] != v2['v'], 'moving the counter on tells the screens (their quick check changes)', (v1, v2))
    s, nw = r('GET', '/signage/api/feed?u=' + urllib.parse.quote(M + '/news.xml') + '&k=' + K, jar=False); ok(s == 200 and nw['items'], 'a paired screen fetches the news with its key', nw)
    # 13 Dec 2026 (Sign Pro AI, smart content): the weather where the screens are, for rules on items.
    s, f0 = r('GET', '/signage/api/facts?k=' + K, jar=False); ok(s == 200 and f0.get('weather') is None and f0.get('audience') is None, 'no place set: no weather facts', f0)
    s, x = r('PUT', '/api/ds/place', {'name': 'Kochi', 'lat': 9.93, 'lon': 76.26}); ok(s == 200 and x['place']['name'] == 'Kochi', 'the screens are in Kochi', x)
    s, f1 = r('GET', '/signage/api/facts?k=' + K, jar=False); ok(s == 200 and f1['weather']['sky'] == 'cloudy' and f1['weather']['tempC'] == 31.4 and not f1['weather']['rain'], 'the screen learns the weather there (cloudy, 31.4 °C)', f1)
    s, x = r('GET', '/signage/api/facts?k=bad', jar=False); ok(s == 401, 'only paired screens')
    s, x = r('PUT', '/api/ds/place', {'name': 'x', 'lat': 200, 'lon': 0}); ok(s == 400, 'a place off the globe is refused')
    # 13 Dec 2026: Sign Pro alerts (the server runs with WALLPRO_DSWATCH_FAST=1: checks every 2 s, minutes count as seconds).
    s, x = r('PUT', '/api/ds/notify', {'waUrl': 'ftp://x'}); ok(s == 400, 'a WhatsApp gateway that is not a web address is refused', x)
    s, x = r('PUT', '/api/ds/notify', {'waUrl': M + '/wa?apikey=SECRET1'}); ok(s == 400 and '{text}' in x['error'], 'a gateway without {text} is refused', x)
    s, x = r('PUT', '/api/ds/notify', {'contacts': [{'name': 'Ravi', 'email': 'not-an-email'}]}); ok(s == 400, 'a wrong email address is refused', x)
    s, nt = r('PUT', '/api/ds/notify', {'on': True, 'offlineMin': 2, 'back': True, 'country': '91', 'waMethod': 'GET', 'waUrl': M + '/wa?apikey=SECRET1&to={to}&text={text}',
        'contacts': [{'name': 'Ravi', 'whatsApp': '98470 12345', 'groups': []}, {'name': 'Calicut manager', 'whatsApp': '+44 7700 900123', 'groups': ['Calicut']}]})
    ok(s == 200 and nt['waSet'] and 'SECRET1' not in json.dumps(nt) and len(nt['contacts']) == 2, 'alerts saved; the gateway key is never shown back', nt)
    s, t = r('POST', '/api/ds/notify/test', {'whatsApp': '9847012345'}); hw = json.loads(urllib.request.urlopen(M + '/hits').read())['wa']
    ok(s == 200 and 'WhatsApp sent to 919847012345' in t['result'] and hw and hw[-1]['to'] == '919847012345' and 'Test from Hipersign' in hw[-1]['text'], 'a test WhatsApp goes out, the local number gets the country code', (t, hw[-1:]))
    r('POST', '/signage/api/report?k=' + K, {'showing': 'Offers'}, jar=False); n0 = len(hw); time.sleep(8)
    hw = json.loads(urllib.request.urlopen(M + '/hits').read())['wa']; new = hw[n0:]
    ok(any('Queue' in w['text'] and 'offline' in w['text'] and w['to'] == '919847012345' for w in new) and not any(w['to'] == '447700900123' for w in new), 'a screen that stops reporting is reported offline, only to the people for its group', new)
    s, x = r('POST', '/signage/api/report?k=' + K, {'showing': 'x'}, jar=False); time.sleep(5)
    hw = json.loads(urllib.request.urlopen(M + '/hits').read())['wa']
    ok(any('back online' in w['text'] for w in hw[n0:]), 'and back online when it reports again', hw[n0:])
    s, x = r('POST', '/signage/api/report?k=' + K, {'showing': 'x', 'dev': {'freeMb': 300, 'tempC': 91}}, jar=False); time.sleep(5)
    hw = json.loads(urllib.request.urlopen(M + '/hits').read())['wa']
    ok(any('storage' in w['text'] for w in hw[n0:]) and any('running hot' in w['text'] for w in hw[n0:]), 'low storage and heat are reported', [w['text'][:60] for w in hw[n0:]])
    s, nv = r('GET', '/api/ds/notify'); ok(s == 200 and len(nv['recent']) >= 3, 'the console lists the recent alerts', nv.get('recent', [])[:2])
    r('PUT', '/api/ds/notify', {'on': False})
finally:
    mock.terminate()
print('ALL PASSED' if fails == 0 else f'FAILED {fails}', fails); sys.exit(1 if fails else 0)
