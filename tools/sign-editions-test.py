# 31 Dec 2026: what each Sign Pro edition contains (Standard, Plus, Enterprise), on a fresh server (admin/admin).
#   python sign-editions-test.py --edition standard|pro|all [--base http://127.0.0.1:8096]
# standard, pro: the server runs with HIPERSIGN_TEST_SIGN_EDITION set to it (or has a licence sold with the split).
# all: a trial, Enterprise, or a licence sold before the split: nothing may be refused.
import argparse, json, sys, urllib.request, http.cookiejar
ap = argparse.ArgumentParser(); ap.add_argument('--base', default='http://127.0.0.1:8096'); ap.add_argument('--edition', required=True, choices=['standard', 'pro', 'all']); A = ap.parse_args()
op = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar())); fails = 0
def r(m, p, b=None, jar=True, h=None):
    o = op if jar else urllib.request.build_opener()
    try: x = o.open(urllib.request.Request(A.base + p, data=None if b is None else json.dumps(b).encode(), method=m, headers=dict({'Content-Type': 'application/json'}, **(h or {})))); t = x.read(); return x.status, (json.loads(t) if t else None)
    except urllib.error.HTTPError as e:
        t = e.read()
        try: return e.code, json.loads(t)
        except Exception: return e.code, t[:200]
def ok(c, what, extra=None):
    global fails
    print(('ok   ' if c else 'FAIL ') + what + ('' if c else f'  {extra}')); fails += 0 if c else 1
s, x = r('POST', '/api/login', {'username': 'admin', 'password': 'admin'}); ok(s == 200, 'sign in', x)
s, pr = r('POST', '/signage/api/pair', {}, jar=False); s, p = r('POST', '/api/ds/players/pair', {'code': pr['code'], 'name': 'Edition test'}); pid = p['id']
plus = [('kiosk', 'PUT', '/api/ds/kiosks', {'name': 'K', 'buttons': []}), ('sync', 'PUT', f'/api/ds/players/{pid}', {'sync': 'Front'}),
        ('video wall', 'PUT', f'/api/ds/players/{pid}', {'span': {'cols': 2, 'rows': 1, 'col': 1, 'row': 1}}), ('reports', 'GET', '/api/ds/reports', None),
        ('approval', 'PUT', '/api/ds/approval', {'on': True})]
ent = [('advertisers', 'POST', '/api/ds/ads/advertisers', {'name': 'Acme'}), ('webhooks', 'POST', '/api/webhooks', {'url': 'http://127.0.0.1:9/x', 'events': ['screen.offline']}),
       ('single sign-on', 'PUT', '/api/security', {'sso': {'on': True, 'kind': 'oidc', 'issuer': 'http://127.0.0.1:9', 'clientId': 'x'}})]
for name, lst, off in (('Plus', plus, A.edition == 'standard'), ('Enterprise', ent, A.edition != 'all')):
    for what, m, path, body in lst:
        s, x = r(m, path, body); up = s == 402 and bool((x or {}).get('upgrade')) and name in x.get('error', '')
        ok(up if off else s != 402, f'{A.edition}: {what} is ' + ('refused with the edition it needs' if off else 'not refused'), (s, x))
r('PUT', '/api/ds/approval', {'on': False}); r('PUT', '/api/security', {'sso': {'on': False}})
s, cfg = r('GET', '/api/state'); key = cfg['settings'].get('apiKey'); ok(bool(key), 'the API key is read')
s, x = r('GET', '/api/ds', jar=False, h={'X-Api-Key': key or '-'}); ok((s == 200) == (A.edition == 'all'), f'{A.edition}: the API key ' + ('works' if A.edition == 'all' else 'is not accepted'), (s, x if s != 200 else ''))
s, x = r('POST', '/api/ds/alerts', {'text': 'Fire drill', 'minutes': 1}); ok(s == 200, 'emergency messages work in every edition', (s, x))
s, x = r('PUT', '/api/ds/playlists', {'name': 'P', 'items': [{'kind': 'text', 'title': 'Hello'}]}); ok(s == 200, 'playlists work in every edition', (s, x))
s, f = r('GET', '/api/licence/features'); sg = [q for q in f['products'] if q['id'] == 'signage'][0]; st = {i['id']: i['status'] for i in sg['pro']}
if A.edition != 'all': ok(st.get('kiosk') == ('not' if A.edition == 'standard' else st['kiosk']) and (A.edition == 'standard' or st['kiosk'] != 'not') and st.get('ads') == 'not', 'Licence & features shows what is missing', st)
print('FAILED' if fails else 'ALL PASSED', fails); sys.exit(1 if fails else 0)
