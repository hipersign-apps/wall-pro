# 12 Dec 2026: control-room AI step 1 (wall commands) against a fresh Wall Pro on :8096 (adds 16 cameras, SCADA and a layout).
import json, urllib.request, http.cookiejar, sys
B = 'http://127.0.0.1:8096'
op = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
def r(m, p, b=None):
    try:
        x = op.open(urllib.request.Request(B + p, data=None if b is None else json.dumps(b).encode(), method=m, headers={'Content-Type': 'application/json'}))
        t = x.read(); return x.status, (json.loads(t) if t else None)
    except urllib.error.HTTPError as e:
        t = e.read(); 
        try: return e.code, json.loads(t)
        except Exception: return e.code, t[:200]
fails = 0
def ok(c, what, extra=None):
    global fails
    print(("ok   " if c else "FAIL ") + what + ("" if c else f"  {extra}")); fails += 0 if c else 1
r('POST', '/api/login', {'username': 'admin', 'password': 'admin'})
print(r('PUT', '/api/ai', {'on': True})[0])
for i in range(1, 17): r('POST', '/api/sources', {'name': f'Camera {i}', 'type': 'stream', 'addr': f'rtsp://10.0.0.{i}/s'})
r('POST', '/api/sources', {'name': 'SCADA', 'type': 'web', 'addr': 'http://scada.local'})
r('POST', '/api/layouts', {'name': 'Night shift', 'wins': []})
s, st = r('GET', '/api/state'); wall = st['wall']; print('wall', wall['cols'], wall['rows'], wall['dw'], wall['dh'])
s, p = r('POST', '/api/ai/wall/ask', {'text': 'show cameras 12 to 16 on the left half'})
ok(s == 200 and p['action'] == 'place' and len(p['sourceIds']) == 5, 'cameras 12 to 16 on the left half -> 5 sources', (s, p))
print('   ', p.get('summary'))
s, a = r('POST', '/api/ai/wall/apply', {'id': p['id']}); ok(s == 200, 'applied', (s, a))
s, st = r('GET', '/api/state'); lay = [l for l in st['layouts'] if l['id'] == st['onWall']][0]
new = [w for w in lay['wins'] if w['src'].startswith('s')]
ok(lay['id'] == 'L-ai-main' and len(new) == 5 and all(w['x'] + w['w'] <= wall['cols'] * wall['dw'] / 2 + 1 for w in new) and len(lay['wins']) == 7, 'AI view on the wall: 5 windows in the left half, the right half kept', [(w['src'], w['x'], w['y'], w['w'], w['h']) for w in lay['wins']])
s, p = r('POST', '/api/ai/wall/ask', {'text': 'SCADA full wall'}); ok(s == 200 and p['action'] == 'place' and len(p['sourceIds']) == 1, 'SCADA full wall', (s, p))
s, p = r('POST', '/api/ai/wall/ask', {'text': 'recall night shift'}); ok(s == 200 and p['action'] == 'recall', 'recall night shift', (s, p))
r('POST', '/api/ai/wall/apply', {'id': p['id']})
s, st = r('GET', '/api/state'); ok([l for l in st['layouts'] if l['id'] == st['onWall']][0]['name'] == 'Night shift', 'Night shift on the wall')
s, p = r('POST', '/api/ai/wall/ask', {'text': 'camera 3 on display 2'}); ok(s == 200 and p['rect'] == [wall['dw'], 0, wall['dw'], wall['dh']], 'camera 3 on display 2', (s, p))
r('POST', '/api/ai/wall/apply', {'id': p['id']})
s, p = r('POST', '/api/ai/wall/ask', {'text': 'go back'}); ok(s == 200 and p['action'] == 'back' and 'Night shift' in p['summary'], 'go back to Night shift', (s, p))
s, p = r('POST', '/api/ai/wall/ask', {'text': 'clear the right side'}); ok(s == 200 and p['action'] == 'clear', 'clear the right side', (s, p))
s, p = r('POST', '/api/ai/wall/ask', {'text': 'make me a coffee'}); ok(s == 400, 'not a command -> explained', (s, p))
s, p = r('POST', '/api/ai/wall/ask', {'text': 'اعرض الكاميرات ١٢ إلى ١٦ على اليسار'}); ok(s == 200 and len(p['sourceIds']) == 5 and p['lang'] == 'ar' and 'left' in p['summary'], 'Arabic: cameras 12 to 16 on the left, without the text model', (s, p))
s, p = r('POST', '/api/ai/wall/ask', {'text': 'امسح النصف الأيمن'}); ok(s == 200 and p['action'] == 'clear' and 'right' in p['summary'], 'Arabic: clear the right half', (s, p))
s, p = r('POST', '/api/ai/wall/ask', {'text': 'الكاميرا ٣ على الشاشة ٢'}); ok(s == 200 and len(p['sourceIds']) == 1 and 'display 2' in p['summary'], 'Arabic: camera 3 on display 2', (s, p))
s, p = r('POST', '/api/ai/wall/ask', {'text': 'استدع night shift'}); ok(s == 200 and p['action'] == 'recall', 'Arabic: recall a layout by its name', (s, p))
s, p = r('POST', '/api/ai/wall/ask', {'text': 'ارجع'}); ok(s == 200 and p['action'] == 'back', 'Arabic: go back', (s, p))
s, p = r('POST', '/api/ai/wall/ask', {'text': 'اصنع لي قهوة'}); ok(s == 400, 'Arabic non-command -> explained', (s, p))
s, p = r('POST', '/api/ai/wall/apply', {'id': 'nope'}); ok(s == 400, 'expired plan refused')
s, v = r('GET', '/api/ai/wall'); ok(s == 200 and len(v['recent']) >= 2, 'recent list', v)
print('fails', fails)
