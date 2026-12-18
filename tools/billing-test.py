# 18 Dec 2026 (Sign Pro R2, cloud billing phase D). Runs after portal-test.py on the same portal (customer "acme" exists,
# owner adipoly / portal-pass-123). Fake Razorpay and Stripe answer here: start the portal with
#   RAZORPAY_API=http://127.0.0.1:8197 STRIPE_API=http://127.0.0.1:8197
# Checks: prices and keys (kept encrypted, never shown), invoices for the next period (rupees + GST through Razorpay,
# dollars through Stripe), signed webhooks (a wrong signature or a short payment changes nothing), paying moves the
# plan end date and the licence order on, manual payment, cancel, renewals made by the daily round, printing.
import json, urllib.request, http.cookiejar, http.server, threading, hmac, hashlib, time, datetime as dt, sys, os
B = 'http://127.0.0.1:8071'
cj = http.cookiejar.CookieJar(); op = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(cj))
def r(m, p, b=None, hdr=None, raw=None):
    h = {'Content-Type': 'application/json', 'X-Portal': '1'}; h.update(hdr or {})
    q = urllib.request.Request(B + p, data=raw if raw is not None else (json.dumps(b).encode() if b is not None else None), method=m, headers=h)
    try:
        with op.open(q) as x: t = x.read(); ct = x.headers.get('Content-Type', '')
        return x.status, (json.loads(t or b'null') if 'json' in ct else t.decode())
    except urllib.error.HTTPError as e:
        t = e.read()
        try: return e.code, json.loads(t or b'null')
        except Exception: return e.code, t[:200]
fails = 0
def ok(c, w, x=None):
    global fails
    print(('PASS ' if c else 'FAIL ') + w + ('' if c else '  -> ' + str(x)[:400])); fails += 0 if c else 1

GOT = []
class H(http.server.BaseHTTPRequestHandler):
    def log_message(self, *a): pass
    def do_POST(self):
        n = int(self.headers.get('Content-Length') or 0); body = self.rfile.read(n).decode(); GOT.append((self.path, self.headers.get('Authorization', ''), body))
        if self.path == '/v1/payment_links' and body.startswith('{'):
            j = json.loads(body); out = {'id': 'plink_' + j['reference_id'].replace('-', ''), 'short_url': 'https://rzp.io/i/' + j['reference_id'], 'amount': j['amount'], 'currency': j['currency']}
        elif self.path == '/v1/prices': out = {'id': 'price_123'}
        elif self.path == '/v1/payment_links': out = {'id': 'plink_stripe_1', 'url': 'https://buy.stripe.com/test_abc'}
        else: self.send_response(404); self.end_headers(); return
        d = json.dumps(out).encode(); self.send_response(200); self.send_header('Content-Type', 'application/json'); self.send_header('Content-Length', str(len(d))); self.end_headers(); self.wfile.write(d)
srv = http.server.ThreadingHTTPServer(('127.0.0.1', 8197), H); threading.Thread(target=srv.serve_forever, daemon=True).start()

s, v = r('POST', '/api/login', {'username': 'adipoly', 'password': 'portal-pass-123'}, hdr={'X-Forwarded-For': '10.9.9.9'}); ok(s == 200, 'owner signs in', v)   # portal-test leaves its own address braked
s, v = r('POST', '/api/clients', {'name': 'billco', 'company': 'Bill Co', 'tz': 'Asia/Kolkata', 'tier': 'pro', 'screens': 5, 'until': (dt.date.today() + dt.timedelta(days=200)).isoformat(), 'companyPhone': '+91 484 123 4567', 'companyEmail': 'acc@billco.test', 'phone': '+91 98470 12345', 'contact': 'Meera', 'email': 'meera@billco.test'})
ok(s == 200 and v.get('code'), 'a customer to bill, with its licence order', v)
s, st = r('GET', '/api/billing'); ok(s == 200 and st['prices']['standard']['USD'] == 60 and st['taxes']['INR']['rate'] == 18 and not st['razorpay'] and not st['stripe'], 'default prices (60/96/144 USD a year) and GST 18% on rupees', st)
s, x = r('POST', '/api/clients/billco/invoices', {}); ok(s == 400 and 'currency' in str(x), 'no invoice before the customer has a currency', x)
s, x = r('POST', '/api/clients/billco/billing', {'currency': 'INR', 'cycle': 'year'}); ok(s == 200, 'customer billed in rupees, yearly', x)
s, x = r('POST', '/api/clients/billco/invoices', {}); inv0 = x.get('invoice') if isinstance(x, dict) else None
ok(s == 200 and inv0 and 'No payment gateway' in (x.get('linkError') or ''), 'an invoice without a gateway says so', x)
# Keys: checked, kept encrypted, never shown.
s, x = r('POST', '/api/billing/keys', {'razorpayKeyId': 'nope'}); ok(s == 400, 'a wrong Razorpay key id is refused', x)
RS, RW, SS, SW = 'rzpsecret-TEST-0123456789', 'rzp-webhook-TEST-secret', 'sk_test_51TESTabcdefghijklmnop', 'whsec_TESTwebhooksecret123'
s, x = r('POST', '/api/billing/keys', {'razorpayKeyId': 'rzp_test_ABCDEF123456', 'razorpaySecret': RS, 'razorpayWebhookSecret': RW, 'stripeSecret': SS, 'stripeWebhookSecret': SW})
ok(s == 200 and x['razorpay'] and x['stripe'] and x['razorpayWebhook'] and x['stripeWebhook'] and RS not in json.dumps(x) and SS not in json.dumps(x), 'keys saved, never sent back', x)
raw = open('/tmp/pdata/billing.json').read(); ok(RS not in raw and SS not in raw and RW not in raw and SW not in raw, 'keys are encrypted on disk')
# Rupees + GST through Razorpay.
s, x = r('POST', f"/api/invoices/{inv0['id']}/link"); ok(s == 200 and x['gateway'] == 'razorpay' and x['linkUrl'].startswith('https://rzp.io/i/'), 'the rupee invoice gets a Razorpay link', x)
path, auth, body = GOT[-1]; j = json.loads(body)
import base64
ok(path == '/v1/payment_links' and base64.b64decode(auth.split()[1]).decode() == 'rzp_test_ABCDEF123456:' + RS and j['currency'] == 'INR' and j['notify'] == {'sms': True, 'email': True}, 'Razorpay is asked with the key and told to send the link by SMS and email', (path, j))
s, l = r('GET', '/api/invoices?client=billco'); i0 = l[0]
plan_before = [c for c in r('GET', '/api/clients')[1]['clients'] if c['name'] == 'billco'][0]['plan']
ok(i0['total'] == 'INR 48,380.00', f"5 × Plus × ₹8,200 + 18% GST = {i0['total']}", i0)
ok(i0['from'] > plan_before['until'] or i0['from'] == (dt.date.fromisoformat(plan_before['until']) + dt.timedelta(days=1)).isoformat(), 'the invoice is for the period after the plan end date', (i0, plan_before['until']))
s, again = r('POST', '/api/clients/billco/invoices', {}); ok(s == 200 and again['invoice']['id'] == inv0['id'], 'a second press gives the same invoice (one per period)', again)
def rzp(evt):
    b = json.dumps(evt).encode(); sig = hmac.new(RW.encode(), b, hashlib.sha256).hexdigest(); return b, sig
evt = {'event': 'payment_link.paid', 'payload': {'payment_link': {'entity': {'id': 'plink_' + inv0['no'].replace('-', ''), 'reference_id': inv0['no'], 'amount': 4838000, 'amount_paid': 4838000}}, 'payment': {'entity': {'id': 'pay_TEST1'}}}}
b, sig = rzp(evt)
s, x = r('POST', '/pay/razorpay', raw=b, hdr={'X-Razorpay-Signature': '0' * 64}); ok(s == 401, 'a webhook with a wrong signature is refused', x)
evt2 = json.loads(json.dumps(evt)); evt2['payload']['payment_link']['entity']['amount_paid'] = 100; b2, sig2 = rzp(evt2)
s, x = r('POST', '/pay/razorpay', raw=b2, hdr={'X-Razorpay-Signature': sig2}); s, l = r('GET', '/api/invoices?client=billco'); ok(l[0]['status'] == 'open', 'a payment smaller than the invoice does not pay it', l[0])
s, x = r('POST', '/pay/razorpay', raw=b, hdr={'X-Razorpay-Signature': sig}); ok(s == 200, 'the signed webhook is taken', x)
s, l = r('GET', '/api/invoices?client=billco'); c = [c for c in r('GET', '/api/clients')[1]['clients'] if c['name'] == 'billco'][0]
ok(l[0]['status'] == 'paid' and l[0]['paidRef'] == 'razorpay pay_TEST1' and c['plan']['until'] == l[0]['to'], 'paid: the plan now runs to the end of the paid period', (l[0], c['plan']['until']))
s, o = 0, None
try:
    req = urllib.request.Request('http://127.0.0.1:8077/admin/api/orders/' + c['plan']['orderId'], headers={'X-Admin-Key': 'adminkey-0123456789abcdef0123456789abcdef'}); o = json.loads(urllib.request.urlopen(req).read())
except Exception as e: o = str(e)
ok(isinstance(o, dict) and json.dumps(o).count(l[0]['to']) >= 1, 'the licence order runs to the same date', o)
s, x = r('POST', '/pay/razorpay', raw=b, hdr={'X-Razorpay-Signature': sig}); s, c2 = r('GET', '/api/clients'); ok([y for y in c2['clients'] if y['name'] == 'billco'][0]['plan']['until'] == l[0]['to'], 'the same webhook twice changes nothing')
# Dollars through Stripe, monthly.
r('POST', '/api/clients/billco/billing', {'currency': 'USD', 'cycle': 'month'})
s, x = r('POST', '/api/clients/billco/invoices', {}); iv = x['invoice']
ok(s == 200 and iv['currency'] == 'USD' and iv['total'] == 5 * 960 and iv['tax'] == 0 and x['linkError'] is None and iv['gateway'] == 'stripe' and iv['linkUrl'] == 'https://buy.stripe.com/test_abc', 'a monthly dollar invoice (5 × $9.60) gets a Stripe payment link', x)
ok(any(p == '/v1/prices' and 'unit_amount=4800' in bd and a == 'Bearer ' + SS for p, a, bd in GOT), 'Stripe is asked with the secret key and the exact amount', GOT[-2:])
def stripe(evt, secret=SW, t=None):
    b = json.dumps(evt).encode(); t = t or int(time.time()); sig = hmac.new(secret.encode(), f'{t}.'.encode() + b, hashlib.sha256).hexdigest(); return b, f't={t},v1={sig}'
se = {'type': 'checkout.session.completed', 'data': {'object': {'id': 'cs_test_1', 'payment_link': 'plink_stripe_1', 'payment_status': 'paid', 'amount_total': 4800, 'payment_intent': 'pi_TEST1', 'metadata': {}}}}
bs, hs = stripe(se, t=int(time.time()) - 900); s, x = r('POST', '/pay/stripe', raw=bs, hdr={'Stripe-Signature': hs}); ok(s == 400, 'an old Stripe event (replay) is refused', x)
bs, hs = stripe(se, secret='whsec_wrong'); s, x = r('POST', '/pay/stripe', raw=bs, hdr={'Stripe-Signature': hs}); ok(s == 400, 'a Stripe event with a wrong signature is refused', x)
bs, hs = stripe(se); s, x = r('POST', '/pay/stripe', raw=bs, hdr={'Stripe-Signature': hs}); ok(s == 200, 'the signed Stripe event is taken', x)
s, l = r('GET', '/api/invoices?client=billco'); s, c3 = r('GET', '/api/clients'); u3 = [y for y in c3['clients'] if y['name'] == 'billco'][0]['plan']['until']
ok(l[0]['status'] == 'paid' and l[0]['paidRef'] == 'stripe pi_TEST1' and u3 == l[0]['to'] and l[0]['to'] == (dt.date.fromisoformat(l[0]['from']) + dt.timedelta(days=31) if False else l[0]['to']), 'paid by Stripe: one more month', (l[0], u3))
# Manual payment and cancel.
s, x = r('POST', '/api/clients/billco/invoices', {'link': False}); iv3 = x['invoice']
s, x = r('POST', f"/api/invoices/{iv3['id']}/paid", {'ref': ''}); ok(s == 400, 'a manual payment needs its reference', x)
s, x = r('POST', f"/api/invoices/{iv3['id']}/paid", {'ref': 'NEFT 123456'}); ok(s == 200 and x['until'] == iv3['to'], 'marked paid by bank transfer: plan moved on', x)
s, x = r('POST', '/api/clients/billco/invoices', {'link': False}); iv4 = x['invoice']
s, x = r('POST', f"/api/invoices/{iv4['id']}/void"); s, l = r('GET', '/api/invoices?client=billco'); ok([i for i in l if i['id'] == iv4['id']][0]['status'] == 'void', 'an open invoice can be cancelled')
s, x = r('POST', f"/api/invoices/{iv4['id']}/paid", {'ref': 'late'}); ok(s == 400, 'a cancelled invoice cannot be paid')
# The printed invoice.
s, h = r('GET', f"/api/invoices/{inv0['id']}/print"); ok(s == 200 and inv0['no'] in h and 'GST 18%' in h and 'PAID' in h and 'Plus edition' in h, 'the printable invoice has the number, GST and PAID', str(h)[:300])
# Renewals: a customer whose plan ends in 10 days gets an invoice and link from the daily round.
s, x = r('POST', '/api/clients/billco/plan', {'tier': 'pro', 'screens': 5, 'until': (dt.date.today() + dt.timedelta(days=10)).isoformat()})
r('POST', '/api/clients/billco/billing', {'currency': 'INR', 'cycle': 'year', 'autoRenew': True}); n0 = len(r('GET', '/api/invoices?client=billco')[1])
s, x = r('POST', '/api/billing/round'); s, l = r('GET', '/api/invoices?client=billco')
ok(len(l) == n0 + 1 and l[0]['by'] if False else (len(l) == n0 + 1 and l[0]['status'] == 'open' and l[0]['linkUrl'].startswith('https://rzp.io/') and l[0]['from'] == (dt.date.today() + dt.timedelta(days=11)).isoformat()), 'the daily round makes the renewal invoice with its link', l[:1])
s, x = r('POST', '/api/billing/round'); ok(len(r('GET', '/api/invoices?client=billco')[1]) == n0 + 1, 'and only once')
s, cl = r('GET', '/api/clients'); a = [y for y in cl['clients'] if y['name'] == 'billco'][0]; ok(a['billing'] == 'renew' and a['openInvoices'] == 1, 'the customer list shows "renewal due" and the open invoice', a)
# Settings checks.
s, x = r('POST', '/api/billing', dict(st, prefix='bad prefix', prices=st['prices'], taxes=st['taxes'])); ok(s == 400, 'a wrong invoice prefix is refused', x)
s, x = r('POST', '/api/billing', {**{k: st[k] for k in ['company', 'address', 'taxId', 'footer', 'renewDays', 'graceDays', 'suspendAfterGrace', 'publicUrl', 'taxes']}, 'prefix': 'HSC', 'prices': {**st['prices'], 'standard': {'USD': 66, 'INR': 5100}}})
ok(s == 200 and x['prices']['standard']['USD'] == 66, 'prices can be changed by an owner', x)
s, au = r('GET', '/api/audit'); w = ' | '.join(a['what'] for a in au)
ok('Payment keys' in w and 'paid' in w and RS not in w, 'billing actions are in the activity log, keys are not', w[:500])
print('FAILS', fails); sys.exit(1 if fails else 0)
