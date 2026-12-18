# 18 Dec 2026 (Sign Pro R4): ad sales. Advertisers, the price card, campaigns booked into the ad break's slots, sold-out
# checks, approval of editors' bookings, the break on each screen (slots shared out in turn, files rotating), proof of
# play per campaign (counted from what the real player page logs), the report, invoices and their export to the ERP,
# and the console page. Needs a fresh server on --base (admin/admin).
import argparse, http.cookiejar, json, sys, time, urllib.request, datetime
ap = argparse.ArgumentParser(); ap.add_argument('--base', default='http://127.0.0.1:8096'); A = ap.parse_args(); B = A.base
fails = 0
def ok(c, what, extra=None):
    global fails
    print(("ok   " if c else "FAIL ") + what + ("" if c else f"  {extra}")); fails += 0 if c else 1
def mk():
    return urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
adm = mk(); ed = mk()
def r(m, p, b=None, o=None, raw=None, ct='application/json', text=False):
    o = o or adm
    try:
        x = o.open(urllib.request.Request(B + p, data=raw if raw is not None else (None if b is None else json.dumps(b).encode()), method=m, headers={'Content-Type': ct})); t = x.read()
        if text: return x.status, t.decode('utf-8', 'ignore')
        return x.status, (json.loads(t) if t else None)
    except urllib.error.HTTPError as e:
        t = e.read()
        try: return e.code, json.loads(t)
        except Exception: return e.code, t[:300]
r('POST', '/api/login', {'username': 'admin', 'password': 'admin'})
png = bytes.fromhex('89504e470d0a1a0a0000000d4948445200000001000000010806000000') + b'\x1f\x15\xc4\x89' + bytes.fromhex('0000000d49444154789c6360f8cfc0000003010100c9fe92ef0000000049454e44ae426082')
def upload(name):
    bnd = 'Xy'; body = (f'--{bnd}\r\nContent-Disposition: form-data; name="file"; filename="{name}"\r\nContent-Type: image/png\r\n\r\n').encode() + png + f'\r\n--{bnd}--\r\n'.encode()
    s, x = r('POST', '/api/media', raw=body, ct='multipart/form-data; boundary=' + bnd); return x['id']
m1, m2, m3 = upload('cola-1.png'), upload('cola-2.png'), upload('bank.png')
# screens: 2 in Kochi, 1 in Mall
keys = {}
for name, grp in [('Kochi 1', 'Kochi'), ('Kochi 2', 'Kochi'), ('Mall 1', 'Mall')]:
    s, pr = r('POST', '/signage/api/pair', {}); s, pp = r('POST', '/api/ds/players/pair', {'code': pr['code'], 'name': name, 'groups': [grp]}); s, poll = r('GET', '/signage/api/pair/' + pr['id']); keys[name] = (poll['key'], pp['id'])
today = datetime.date.today(); D = lambda n: (today + datetime.timedelta(days=n)).isoformat()

# price card and break
s, x = r('PUT', '/api/ds/ads/settings', {'slots': 4, 'currency': 'INR', 'taxPct': 18, 'taxName': 'GST', 'seller': 'Hipersign Media, Kochi', 'invoicePrefix': 'AD-', 'erpItem': 'Screen Advertising',
    'rates': [{'group': '', 'perSlotDay': 100}, {'group': 'Mall', 'perSlotDay': 250}], 'approval': True})
ok(s == 200 and x['settings']['slots'] == 4 and len(x['settings']['rates']) == 2, 'the ad break (4 slots) and price card are saved', x)
s, cola = r('POST', '/api/ds/ads/advertisers', {'name': 'Cola Co', 'contact': 'Meera', 'email': 'ads@cola.example', 'taxId': '32ABCDE1234F1Z5', 'erpCustomer': 'Cola Company Pvt Ltd'})
s, bank = r('POST', '/api/ds/ads/advertisers', {'name': 'City Bank'}); ok(s == 200 and bank['id'], 'advertisers added')
s, x = r('POST', '/api/ds/ads/advertisers', {'name': 'cola co'}); ok(s == 400, 'the same advertiser twice is refused', x)
s, x = r('POST', '/api/ds/ads/advertisers', {'name': 'Bad mail', 'email': 'not-an-email'}); ok(s == 400, 'a wrong e-mail is refused', x)

# a quote: 2 slots × (2 Kochi screens at 100 + 1 Mall screen at 250) × 7 days = 2 × 450 × 7 = 6300, less 10% = 5670
camp = {'advertiser': cola['id'], 'name': 'Summer cola', 'media': [m1, m2], 'secs': 8, 'slots': 2, 'from': D(0), 'until': D(6), 'groups': [], 'discount': 10}
s, q = r('POST', '/api/ds/ads/quote', camp); ok(s == 200 and q['price'] == 5670 and q['screens'] == 3 and q['days'] == 7 and q['tax'] == 1020.6 and q['free'] == 4 and not q.get('soldOut'), 'the price card: 2 slots × 3 screens × 7 days, Mall dearer, 10 % off, GST', q)
for bad in [dict(camp, slots=5), dict(camp, media=[]), dict(camp, until=D(-1)), dict(camp, groups=['Nowhere']), dict(camp, advertiser='x')]:
    s, x = r('POST', '/api/ds/ads/quote', bad); ok(s == 400, 'refused: ' + x.get('error', '?')[:60], x)
s, c1 = r('POST', '/api/ds/ads/campaigns', dict(camp, action='submit')); ok(s == 200 and c1['status'] == 'approved' and c1['price'] == 5670, 'an administrator books it: approved at once, at the quoted price', c1)
s, c2 = r('POST', '/api/ds/ads/campaigns', {'advertiser': bank['id'], 'name': 'Home loans', 'media': [m3], 'slots': 2, 'from': D(2), 'until': D(4), 'groups': ['Kochi'], 'action': 'submit'})
ok(s == 200 and c2['status'] == 'approved' and c2['price'] == 2 * 2 * 3 * 100, 'a second campaign on Kochi', c2)
s, x = r('POST', '/api/ds/ads/campaigns', {'advertiser': bank['id'], 'name': 'Too much', 'media': [m3], 'slots': 1, 'from': D(3), 'until': D(3), 'groups': ['Kochi'], 'action': 'submit'})
ok(s == 409 and x.get('soldOut') and 'Sold out' in x['error'] and '4 of 4' in x['error'], 'Kochi is sold out on those days', x)
s, q = r('POST', '/api/ds/ads/quote', {'advertiser': bank['id'], 'name': 'x', 'media': [m3], 'slots': 2, 'from': D(3), 'until': D(3), 'groups': ['Mall']}); ok(q['free'] == 2 and not q.get('soldOut'), 'the Mall still has 2 free slots then', q)
s, d = r('POST', '/api/ds/ads/campaigns', {'advertiser': bank['id'], 'name': 'Draft one', 'media': [m3], 'slots': 4, 'from': D(3), 'until': D(3), 'groups': ['Kochi'], 'action': 'save'})
ok(s == 200 and d['status'] == 'draft', 'a draft does not take slots (and may overbook until it is booked)', d)

# an editor's booking waits for approval
PW = 'Signpro-Test-2026!x'
r('POST', '/api/users', {'name': 'Sales Sam', 'username': 'sam', 'password': PW, 'role': 'Editor'}); r('POST', '/api/login', {'username': 'sam', 'password': PW}, o=ed)
s, c3 = r('POST', '/api/ds/ads/campaigns', {'advertiser': bank['id'], 'name': 'Mall loans', 'media': [m3], 'slots': 1, 'from': D(0), 'until': D(1), 'groups': ['Mall'], 'action': 'submit'}, o=ed)
ok(s == 200 and c3['status'] == 'pending', 'an editor\'s booking waits for approval', c3)
s, x = r('POST', f"/api/ds/ads/campaigns/{c3['id']}/approve", o=ed); ok(s == 403, 'the editor cannot approve it')
s, cal = r('GET', f'/api/ds/ads/calendar?from={D(0)}&days=7')
rows = {x['group']: x for x in cal['rows']}
ok(rows['Kochi']['cells'][3]['booked'] == 4 and rows['Kochi']['cells'][0]['booked'] == 2 and rows['Mall']['cells'][0]['booked'] == 3 and rows['Mall']['cells'][0]['pending'] == 1, 'the booking calendar: Kochi full on day 3, the Mall holds the pending slot', rows)
s, x = r('POST', f"/api/ds/ads/campaigns/{c3['id']}/approve"); ok(s == 200 and x['status'] == 'approved' and x['approvedBy'] == 'Administrator', 'the administrator approves it', x)

# the break on each screen
s, pl = r('PUT', '/api/ds/playlists', {'name': 'Mall loop', 'items': [{'kind': 'text', 'title': 'Welcome', 'secs': 5}, {'kind': 'ads', 'title': 'Ad break'}]})
ok(s == 200 and pl['items'][1]['kind'] == 'ads', 'a playlist with an ad break', pl)
r('PUT', '/api/ds/default', {'content': 'playlist:' + pl['id']})
def bundle(name):
    s, b = r('GET', '/signage/api/bundle?k=' + keys[name][0], o=urllib.request.build_opener()); return b
bm = bundle('Mall 1'); its = bm['playlists'][pl['id']]['items']
ads = [i for i in its if i.get('camp')]
ok(len(its) == 4 and [i['camp'] for i in ads] == [c1['id'], c3['id'], c1['id']], 'Mall today: Summer cola 2 slots and Mall loans 1, shared out in turn (A B A)', [(i.get('camp'), i.get('title')) for i in its])
ok(ads[0]['rot'] == [m1, m2] and ads[0]['secs'] == 8 and ads[0]['title'] == 'Cola Co · Summer cola' and all(m in bm['media'] for m in (m1, m2, m3)), 'a slot rotates through the campaign\'s files, which travel with the bundle', ads[0])
bk = bundle('Kochi 1'); ok([i.get('camp') for i in bk['playlists'][pl['id']]['items'] if i.get('camp')] == [c1['id'], c1['id']], 'Kochi today: only Summer cola (Home loans starts in 2 days)', bk['playlists'][pl['id']]['items'])
s, x = r('POST', f"/api/ds/ads/campaigns/{c3['id']}/stop"); bm2 = bundle('Mall 1')
ok(x['status'] == 'draft' and not any(i.get('camp') == c3['id'] for i in bm2['playlists'][pl['id']]['items']), 'a stopped campaign leaves the screens', x['status'])
r('POST', '/api/ds/ads/campaigns', {'id': c3['id'], 'action': 'submit'})

# the real player page plays the break and logs each slot under its campaign
from playwright.sync_api import sync_playwright
with sync_playwright() as p:
    br = p.chromium.launch(executable_path='/usr/bin/google-chrome'); ctx = br.new_context(viewport={'width': 960, 'height': 540}); pg = ctx.new_page(); errs = []; pg.on('pageerror', lambda e: errs.append(str(e)))
    pg.goto(B + '/signage'); pg.evaluate(f"localStorage.setItem('hsds.key', {json.dumps(keys['Mall 1'][0])})"); pg.reload()
    pg.wait_for_timeout(65000)   # welcome 5 s + cola 8 s + loans 8 s + cola 8 s, then again, and a report to the controller
    ok(not errs, 'no script errors on the player', errs)
    br.close()
time.sleep(1)
s, rep = r('GET', f"/api/ds/ads/campaigns/{c1['id']}/report?format=json")
ok(s == 200 and rep['plays'] >= 2 and rep['perScreen'].get(keys['Mall 1'][1], 0) >= 2, 'proof of play per campaign, from what the player played', rep)
s, rep3 = r('GET', f"/api/ds/ads/campaigns/{c3['id']}/report?format=json"); ok(rep3['plays'] >= 1, 'the other campaign counted on its own', rep3)
s, html = r('GET', f"/api/ds/ads/campaigns/{c1['id']}/report", text=True); ok(s == 200 and 'Proof of play: Summer cola' in html and 'Cola Co' in html and 'Mall 1' in html, 'the advertiser\'s report page', html[:200])
s, x = r('POST', f"/api/ds/ads/campaigns/{c2['id']}/send"); ok(s == 400 and 'e-mail' in x['error'], 'sending a report needs the advertiser\'s e-mail', x)

# invoices and the ERP
s, inv = r('POST', f"/api/ds/ads/campaigns/{c1['id']}/invoice"); ok(s == 200 and inv['no'] == 'AD-0001' and inv['net'] == 5670 and inv['tax'] == 1020.6 and inv['total'] == 6690.6, 'an invoice at the agreed price, with GST', inv)
s, x = r('POST', f"/api/ds/ads/campaigns/{c1['id']}/invoice"); ok(s == 400, 'one invoice per campaign')
s, x = r('POST', f"/api/ds/ads/campaigns/{d['id']}/invoice"); ok(s == 400, 'a draft cannot be invoiced')
s, inv2 = r('POST', f"/api/ds/ads/campaigns/{c2['id']}/invoice"); ok(inv2['no'] == 'AD-0002', 'invoice numbers follow on')
s, csv = r('GET', '/api/ds/ads/invoices.csv?new=1', text=True); lines = csv.strip().splitlines()
ok(len(lines) == 3 and '"Cola Company Pvt Ltd"' in lines[1] and '"32ABCDE1234F1Z5"' in lines[1] and '6690.6' in lines[1], 'CSV for the accounts, with the ERP customer name and tax ID', lines)
s, erp = r('GET', '/api/ds/ads/invoices.erpnext.json?new=1')
ok(erp[0]['doctype'] == 'Sales Invoice' and erp[0]['customer'] == 'Cola Company Pvt Ltd' and erp[0]['items'][0] == {'item_code': 'Screen Advertising', 'description': erp[0]['items'][0]['description'], 'qty': 1, 'rate': 5670} and erp[0]['taxes'][0]['rate'] == 18, 'ERPNext Sales Invoices', erp[0])
s, A2 = r('GET', '/api/ds/ads'); s, x = r('POST', '/api/ds/ads/invoices/exported', {'ids': [i['id'] for i in A2['invoices']]})
s, erp2 = r('GET', '/api/ds/ads/invoices.erpnext.json?new=1'); ok(x['marked'] == 2 and erp2 == [], 'marked as exported: the next export has only new ones')
s, x = r('DELETE', f"/api/ds/ads/campaigns/{c1['id']}"); ok(s == 400, 'an invoiced campaign cannot be deleted', x)
s, x = r('DELETE', f"/api/ds/ads/advertisers/{cola['id']}"); ok(s == 400, 'an advertiser with campaigns cannot be deleted', x)
s, x = r('GET', '/api/ds/ads/invoices.csv', o=urllib.request.build_opener()); ok(s in (401, 403), 'signed out: no invoices')
# lowering the break below a booking warns
s, x = r('PUT', '/api/ds/ads/settings', {'slots': 1}); ok(x['warn'] and 'Summer cola' in x['warn'], 'a smaller break warns about bigger bookings', x)
r('PUT', '/api/ds/ads/settings', {'slots': 4})

# the console page
with sync_playwright() as p:
    br = p.chromium.launch(executable_path='/usr/bin/google-chrome'); cp = br.new_page(viewport={'width': 1300, 'height': 900}); cerr = []; cp.on('pageerror', lambda e: cerr.append(str(e)))
    cp.goto(B + '/'); cp.evaluate("() => fetch('/api/login',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({username:'admin',password:'admin'})})")
    cp.goto(B + '/#signage/ads'); cp.reload(); cp.wait_for_timeout(3000)
    t = cp.inner_text('#dgBody'); ok('Summer cola' in t and 'Home loans' in t and 'Approved' in t, 'the Ad sales page lists the campaigns', t[:300])
    cp.screenshot(path='/tmp/ads-campaigns.png')
    cp.click('[data-adt="calendar"]'); cp.wait_for_timeout(1500); ok(cp.query_selector('.adcal') is not None, 'the booking calendar draws'); cp.screenshot(path='/tmp/ads-calendar.png')
    cp.click('[data-adt="campaigns"]'); cp.wait_for_timeout(1200); cp.click('[data-ad="new"]'); cp.wait_for_timeout(800)
    cp.fill('#cpN', 'Weekend cola'); cp.check('.cpG[value="Mall"]'); cp.check('#cpM input[value="%s"]' % m1); cp.wait_for_timeout(1200)
    qt = cp.inner_text('#cpQ'); ok('INR' in qt and 'free' in qt, 'booking: the price and free slots show while typing', qt); cp.screenshot(path='/tmp/ads-book.png')
    cp.click('#cpBook'); cp.wait_for_timeout(1500); s, A3 = r('GET', '/api/ds/ads'); ok(any(c['name'] == 'Weekend cola' and c['status'] == 'approved' for c in A3['campaigns']), 'booked from the console')
    ok(not cerr, 'no script errors on the console', cerr)
    br.close()
print('PASS' if fails == 0 else f'{fails} FAILED'); sys.exit(1 if fails else 0)
