# 24 Dec 2026 (Adipoly: kiosk next steps): the demos in Arabic, kiosks in two languages linked by a language button,
# search with a keyboard on the screen, and a picture for every demo card. On a fresh server (admin/admin) at :8096.
import json, sys, urllib.request, http.cookiejar
from playwright.sync_api import sync_playwright
B = 'http://127.0.0.1:8096'; fails = 0
def ok(c, what, extra=''):
    global fails
    print(("ok   " if c else "FAIL ") + what + ("" if c else f"  {extra}")); fails += 0 if c else 1
cj = http.cookiejar.CookieJar(); O = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(cj))
def r(m, p, b=None):
    q = urllib.request.Request(B + p, data=json.dumps(b).encode() if b is not None else None, method=m, headers={'Content-Type': 'application/json'})
    try: x = O.open(q); t = x.read(); return x.status, json.loads(t) if t else None
    except urllib.error.HTTPError as e: return e.code, e.read().decode()[:300]
r('POST', '/api/login', {'username': 'admin', 'password': 'admin'})
with sync_playwright() as p:
    b = p.chromium.launch(executable_path='/usr/bin/google-chrome', args=['--no-sandbox']); ctx = b.new_context(viewport={'width': 1500, 'height': 950}); errs = []
    cp = ctx.new_page(); cp.on('pageerror', lambda e: errs.append('console: ' + str(e)))
    cp.goto(B + '/'); cp.evaluate("() => fetch('/api/login',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({username:'admin',password:'admin'})})")
    cp.evaluate("() => { localStorage.setItem('wp.look','calm'); localStorage.setItem('wp.product','signage'); location.hash = 'signage/kiosks' }"); cp.reload(); cp.wait_for_timeout(1800)
    # Both languages, with pictures, from the New kiosk window.
    cp.locator('button', has_text='New kiosk').first.click(); cp.wait_for_timeout(900)
    cp.select_option('#kdmL', 'both'); ok(cp.is_checked('#kdmP'), 'pictures for the cards are offered (on)')
    cp.locator('.dgkdemo', has_text='Hotel').click(); cp.wait_for_selector('#kiN', timeout=60000); cp.wait_for_timeout(1200)
    s, x = r('GET', '/api/ds'); en = [k for k in x['kiosks'] if k['name'] == 'Hotel lobby kiosk']; ar = [k for k in x['kiosks'] if k['name'] == 'كشك ردهة الفندق']
    ok(en and ar and en[0]['langs'] == [{'label': 'العربية', 'kiosk': ar[0]['id']}] and ar[0]['langs'] == [{'label': 'English', 'kiosk': en[0]['id']}] and ar[0]['lang'] == 'ar',
       'both languages: an English and an Arabic kiosk, linked both ways', (en[:1], ar[:1]))
    cards = [y for k in (en + ar)[:2] for y in k['buttons'] + [z for pg in k['pages'] for z in pg['buttons']] if y['target'] == 'info:']
    s, stt = r('GET', '/api/state'); media = {m['id']: m for m in stt.get('sources', [])}
    ok(cards and all(c['info']['picture'] in media for c in cards) and all(media[c['info']['picture']].get('folder') == 'Demo pictures' for c in cards),
       f'every card of both kiosks has a picture ({len(cards)}), in the “Demo pictures” folder', [c['label'] for c in cards if not c['info']['picture']][:4])
    ok(cp.input_value('#kiN') == 'Hotel lobby kiosk' and cp.input_value('#kiLg') == '' and cp.locator('#kiLs [data-kl] select').first.input_value() == ar[0]['id'], 'the English one opens in the editor, with its language button')
    cp.click('#mcancel')
    # On a screen: the English kiosk, its language button, the Arabic kiosk right to left with Arabic words, and back.
    s, pr = r('POST', '/signage/api/pair', {}); s, pp = r('POST', '/api/ds/players/pair', {'code': pr['code'], 'name': 'Lobby'}); s, kk = r('GET', f"/signage/api/pair/{pr['id']}")
    k2 = dict(en[0]); k2['idleSecs'] = 20; k2['design'] = dict(k2['design'], search=True); s, _ = r('PUT', '/api/ds/kiosks', k2)
    k3 = dict(ar[0]); k3['idleSecs'] = 20; k3['design'] = dict(k3['design'], search=True, idleWarn=False); s, _ = r('PUT', '/api/ds/kiosks', k3)
    r('PUT', '/api/ds/players/' + pp['id'], {'default': 'kiosk:' + en[0]['id']})
    sp = b.new_page(viewport={'width': 1280, 'height': 720}); sp.on('pageerror', lambda e: errs.append('screen: ' + str(e)))
    sp.goto(B + '/signage'); sp.evaluate(f"localStorage.setItem('hsds.key', {json.dumps(kk['key'])})"); sp.reload(); sp.wait_for_timeout(4500)
    ok(sp.locator('.klangs button', has_text='العربية').count() == 1, 'the English home page shows the language button')
    sp.locator('.klangs button').click(); sp.wait_for_timeout(700)
    st = sp.evaluate("() => { const f = document.querySelector('.kframe'); return { dir: f.dir, lang: f.lang, h: f.querySelector('.khead h1').textContent, s: (f.querySelector('.ksrch-btn') || {}).textContent } }")
    ok(st['dir'] == 'rtl' and st['lang'] == 'ar' and st['h'] == 'أهلاً بكم في فندق لومن' and 'بحث' in (st['s'] or ''), 'the button opens the Arabic kiosk: right to left, its own title, the search in Arabic', st)
    sp.locator('.kbtn', has_text='الواي فاي').click(); sp.wait_for_timeout(500)
    nv = sp.evaluate("() => ({ home: (document.querySelector('.khome-btn') || {}).textContent, pic: !!document.querySelector('.kipic'), qr: (document.querySelector('.kiqr b') || {}).textContent })")
    ok('الرئيسية' in (nv['home'] or '') and nv['pic'] and nv['qr'] == 'امسح للاتصال', 'an Arabic card: the Home button in Arabic, its picture and its QR words', nv)
    sp.wait_for_timeout(21500)
    ok(sp.evaluate("() => (document.querySelector('.kframe .khead h1') || {}).textContent") == 'Welcome to The Lumen Hotel' and sp.evaluate("() => document.querySelector('.kframe').dir") != 'rtl',
       'nobody touching the Arabic kiosk: back to the English one it came from')
    # Search, with the keyboard on the screen.
    sp.locator('.ksrch-btn').click(); sp.wait_for_timeout(400)
    ok(sp.locator('.kkb button').count() > 30 and 'Type what you are looking for' in sp.inner_text('.ksq'), 'Search opens with a keyboard on the screen')
    for ch in 'safari': sp.locator(f'.kkb button:text-is("{ch}")').first.click()
    sp.wait_for_timeout(300); res = sp.evaluate("() => [...document.querySelectorAll('.ksres .kbtn b')].map(b => b.textContent)")
    ok(res == ['Desert safari'], 'typing on it finds the card, even on another page', res)
    sp.locator('.ksres .kbtn').first.click(); sp.wait_for_timeout(400)
    ok(sp.inner_text('.kinfo h1').strip().endswith('Desert safari') and sp.locator('.kback').count() == 1, 'the result opens the card, with Back')
    sp.locator('.kback').click(); sp.wait_for_timeout(400)
    ok(sp.inner_text('.ksq').find('safari') >= 0 and sp.locator('.ksres .kbtn').count() == 1, 'Back returns to the search, with what was typed')
    for _ in range(6): sp.locator('.kkb button:text-is("⌫")').click()
    sp.keyboard.type('wifi'); sp.wait_for_timeout(300)
    ok(sp.evaluate("() => [...document.querySelectorAll('.ksres .kbtn b')].map(b => b.textContent)") == ['Wi-Fi'] or 'Wi-Fi' in sp.evaluate("() => document.querySelector('.ksres').textContent"), 'a real keyboard types too')
    sp.keyboard.type('zzzz'); sp.wait_for_timeout(300); ok('Nothing found' in sp.inner_text('.ksres'), 'nothing found says so')
    # The Arabic kiosk's search: Arabic keys, Arabic text found.
    sp.locator('.knav .khome-btn:not(.kback)').click(); sp.wait_for_timeout(300); sp.locator('.klangs button').click(); sp.wait_for_timeout(500); sp.locator('.ksrch-btn').click(); sp.wait_for_timeout(300)
    ok(sp.locator('.kkb button:text-is("ض")').count() == 1, 'the Arabic kiosk’s keyboard has Arabic letters')
    for ch in 'سبا': sp.locator(f'.kkb button:text-is("{ch}")').first.click()
    sp.wait_for_timeout(300); ok('السبا والمسبح والنادي الرياضي' in sp.evaluate("() => document.querySelector('.ksres').textContent"), 'typing Arabic finds the Arabic card', sp.evaluate("() => document.querySelector('.ksres').textContent")[:80])
    # Arabic demo alone, in a portrait shape; and the editor keeps the language and search.
    cp.reload(); cp.wait_for_timeout(1500); cp.locator('button', has_text='New kiosk').first.click(); cp.wait_for_timeout(800)
    cp.select_option('#kdmL', 'ar'); cp.uncheck('#kdmP'); cp.locator('.dgkdemo', has_text='Hospital').click(); cp.wait_for_timeout(1500)
    ok(cp.input_value('#kiN') == 'كشك الإرشاد في المستشفى' and cp.input_value('#kiLg') == 'ar', 'the Arabic demo opens in the editor, as an Arabic kiosk')
    cp.check('#kdSearch'); cp.click('#mok'); cp.wait_for_timeout(1500)
    s, x = r('GET', '/api/ds'); hk = [k for k in x['kiosks'] if k['name'] == 'كشك الإرشاد في المستشفى']
    ok(hk and hk[0]['lang'] == 'ar' and hk[0]['design']['search'] and hk[0]['pages'][0]['title'] == 'ابحث عن قسم', 'Save keeps the language, the search and the Arabic pages', hk[0]['pages'][0]['title'] if hk else x)
    ok(not errs, 'no script errors', errs[:4])
    b.close()
print('ALL OK' if not fails else f'{fails} FAILED'); sys.exit(1 if fails else 0)
