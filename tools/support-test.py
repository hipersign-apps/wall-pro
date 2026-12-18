# 18 Dec 2026: the portal's support assistant and update requests, with a fake Anthropic API. Runs after portal-test.py
# (owner adipoly / portal-pass-123). Start the portal with
#   ANTHROPIC_API=http://127.0.0.1:8196 SUPPORT_TEST_PUBKEY=<printed by --pubkey>
# The test key pair is made here each run; the controllers' real keys are never used.
import json, sys, os, base64, threading, http.server, urllib.request, http.cookiejar
from cryptography.hazmat.primitives.asymmetric import ec
from cryptography.hazmat.primitives import hashes, serialization
KF = '/tmp/support-test-key.pem'
if not os.path.exists(KF):
    k = ec.generate_private_key(ec.SECP256R1()); open(KF, 'wb').write(k.private_bytes(serialization.Encoding.PEM, serialization.PrivateFormat.PKCS8, serialization.NoEncryption()))
priv = serialization.load_pem_private_key(open(KF, 'rb').read(), None)
PUB = base64.b64encode(priv.public_key().public_bytes(serialization.Encoding.DER, serialization.PublicFormat.SubjectPublicKeyInfo)).decode()
if '--pubkey' in sys.argv: print(PUB); sys.exit(0)
def b64u(b): return base64.urlsafe_b64encode(b).decode().rstrip('=')
def lic(customer, machine, kid='K-TEST1'):
    j = json.dumps({'id': kid, 'customer': customer, 'edition': 'controller', 'displays': 4, 'machine': machine}).encode()
    from cryptography.hazmat.primitives.asymmetric.utils import decode_dss_signature
    r_, s_ = decode_dss_signature(priv.sign(j, ec.ECDSA(hashes.SHA256())))   # the controllers' keys use r||s, as .NET does
    return 'HWP1.' + b64u(j) + '.' + b64u(r_.to_bytes(32, 'big') + s_.to_bytes(32, 'big'))

B = 'http://127.0.0.1:8071'
cj = http.cookiejar.CookieJar(); op = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(cj))
def r(m, p, b=None, hdr=None, jar=True):
    h = {'Content-Type': 'application/json', 'X-Portal': '1'}; h.update(hdr or {})
    o = op if jar else urllib.request.build_opener()
    try:
        with o.open(urllib.request.Request(B + p, data=json.dumps(b).encode() if b is not None else None, method=m, headers=h)) as x: return x.status, json.loads(x.read() or b'null')
    except urllib.error.HTTPError as e:
        t = e.read()
        try: return e.code, json.loads(t or b'null')
        except Exception: return e.code, t[:200]
fails = 0
def ok(c, w, x=None):
    global fails
    print(('PASS ' if c else 'FAIL ') + w + ('' if c else '  -> ' + str(x)[:500])); fails += 0 if c else 1

SEEN = []
class H(http.server.BaseHTTPRequestHandler):
    def log_message(self, *a): pass
    def do_POST(self):
        n = int(self.headers.get('Content-Length') or 0); j = json.loads(self.rfile.read(n)); SEEN.append((dict(self.headers), j))
        sysp = j['system']; last = j['messages'][-1]['content']
        if 'Reply ONLY with one JSON object' in sysp:
            txt = json.dumps({'language': 'Chinese', 'question_en': 'The screen shows black after the update.', 'reply': '请在控制台中按“重启播放器”。', 'reply_en': 'Press Restart player in the console.', 'request': {'kind': 'issue', 'summary': 'Black screen after update on a customer box'}})
            txt = 'Here you are:\n' + txt
        elif 'keeps closing' in last:
            txt = 'Update the player app: Screens → Update app.\n[[REQUEST:issue: Android player keeps closing after the latest app]]'
        else:
            txt = 'Sign Pro → Screens → Add screen, then choose the kind of screen.'
        d = json.dumps({'content': [{'type': 'text', 'text': txt}], 'stop_reason': 'end_turn'}).encode()
        self.send_response(200); self.send_header('Content-Type', 'application/json'); self.send_header('Content-Length', str(len(d))); self.end_headers(); self.wfile.write(d)
srv = http.server.ThreadingHTTPServer(('127.0.0.1', 8196), H); threading.Thread(target=srv.serve_forever, daemon=True).start()

s, v = r('POST', '/api/login', {'username': 'adipoly', 'password': 'portal-pass-123'}, hdr={'X-Forwarded-For': '10.9.9.6'}); ok(s == 200, 'owner signs in', v)
s, st = r('GET', '/api/support'); ok(s == 200 and not st['on'] and st['knowledge'] >= 10, f"assistant off until a key is saved; {st.get('knowledge')} guide sections", st)
s, x = r('POST', '/api/support/chat', {'messages': [{'role': 'user', 'text': 'How do I add a screen?'}]}); ok(s == 502 and 'API key' in x['error'], 'without a key it says so', x)
s, x = r('POST', '/api/support', {'key': 'not-a-key'}); ok(s == 400, 'a wrong key is refused')
AK = 'sk-ant-TEST-0123456789abcdef'
s, x = r('POST', '/api/support', {'key': AK, 'model': 'claude-sonnet-5-5'}); ok(s == 200 and x['on'], 'key saved')
raw = open('/tmp/pdata/support.json').read(); ok(AK not in raw, 'the key is encrypted on disk')
s, x = r('GET', '/api/support'); ok(AK not in json.dumps(x), 'the key is never sent back')
# Engineer: ask.
s, x = r('POST', '/api/support/chat', {'messages': [{'role': 'user', 'text': 'How do I add a Raspberry Pi screen?'}]})
h, j = SEEN[-1]
ok(s == 200 and 'Add screen' in x['reply'], 'the engineer gets an answer', x)
ok(h.get('x-api-key') == AK and h.get('anthropic-version') == '2023-06-01' and j['model'] == 'claude-sonnet-5-5', 'Anthropic is asked with the key and model', (h, j.get('model')))
ok('<guide' in j['system'] and 'Raspberry Pi' in j['system'], 'the matching guide sections go with the question', j['system'][-400:])
# Engineer: translate.
s, x = r('POST', '/api/support/chat', {'mode': 'translate', 'message': '更新后屏幕是黑的', 'customer': ''})
ok(s == 200 and x['language'] == 'Chinese' and x['question_en'] and x['reply'].startswith('请') and x['reply_en'], 'translator: the reply in Chinese, the question and reply in English', x)
s, x = r('POST', '/api/support/chat', {'mode': 'translate', 'message': ''}); ok(s == 400, 'an empty message is refused')
# Client chat from a controller (signed licence key).
msgs = {'messages': [{'role': 'user', 'text': 'Our Android player keeps closing every evening'}], 'version': '0.9.230'}
s, x = r('POST', '/support/client', msgs, jar=False); ok(s == 401, 'no licence key, no answer', x)
s, x = r('POST', '/support/client', msgs, hdr={'X-Hipersign-Licence': lic('Acme Mall', 'MACHINE-1'), 'X-Hipersign-Machine': 'MACHINE-2'}, jar=False); ok(s == 401, 'a key for another machine is refused', x)
bad = lic('Acme Mall', 'MACHINE-1'); bad = bad[:-6] + ('AAAAAA' if not bad.endswith('AAAAAA') else 'BBBBBB')
s, x = r('POST', '/support/client', msgs, hdr={'X-Hipersign-Licence': bad, 'X-Hipersign-Machine': 'MACHINE-1'}, jar=False); ok(s == 401, 'a forged key is refused', x)
s, x = r('POST', '/support/client', msgs, hdr={'X-Hipersign-Licence': lic('Acme Mall', 'MACHINE-1'), 'X-Hipersign-Machine': 'MACHINE-1'}, jar=False)
ok(s == 200 and 'Update the player app' in x['reply'] and '[[REQUEST' not in x['reply'] and x['request'], 'the customer gets the answer; the problem becomes an update request', x)
ok('language of the customer' in SEEN[-1][1]['system'] and 'Acme Mall' in SEEN[-1][1]['system'], 'answered in the customer\'s language, knowing who asks', SEEN[-1][1]['system'][:300])
s, rq = r('GET', '/api/requests'); first = rq[0]
ok(first['kind'] == 'issue' and 'keeps closing' in first['text'] and 'Acme Mall' in first['customer'] and first['source'] == 'client chat' and 'Customer: Our Android' in first['chat'], 'the request has the customer, the chat and the version', first)
s, x = r('GET', '/api/support'); ok(x['open'] >= 1, 'the new request is counted for the owner\'s sign-in', x)
# Limits.
r('POST', '/api/support', {'perHour': 2})
codes = [r('POST', '/support/client', {'messages': [{'role': 'user', 'text': 'hello'}]}, hdr={'X-Hipersign-Licence': lic('Busy Co', 'M9', 'K-BUSY'), 'X-Hipersign-Machine': 'M9'}, jar=False)[0] for _ in range(3)]
ok(codes == [200, 200, 429], 'a customer\'s questions are limited per hour', codes)
r('POST', '/api/support', {'perHour': 30})
s, x = r('POST', '/api/support', {'clientChat': False}); s, x = r('POST', '/support/client', msgs, hdr={'X-Hipersign-Licence': lic('Acme Mall', 'MACHINE-1'), 'X-Hipersign-Machine': 'MACHINE-1'}, jar=False)
ok(s == 503, 'the owner can turn the customers\' chat off', x); r('POST', '/api/support', {'clientChat': True})
# Requests: raise, approve, plan, release.
s, e = r('POST', '/api/requests', {'kind': 'feature', 'customer': 'billco', 'text': 'Show the weather in Fahrenheit'}); ok(s == 200 and e['source'] == 'engineer: Adipoly', 'an engineer raises a request', e)
s, x = r('POST', f"/api/requests/{first['id']}", {'status': 'approved'}); ok(s == 200 and x['status'] == 'approved', 'the owner approves')
s, x = r('POST', f"/api/requests/{e['id']}", {'status': 'planned', 'target': '0.9.240'}); ok(x['status'] == 'planned' and x['target'] == '0.9.240', 'and plans one for a version')
s, x = r('POST', '/api/requests/release', {'version': 'next', 'ids': [first['id']]}); ok(s == 400, 'a release needs a version number')
s, x = r('POST', '/api/requests/release', {'version': '0.9.240', 'ids': [first['id'], e['id']]}); ok(s == 200 and x['released'] == 2, 'releasing 0.9.240 marks both solved', x)
s, rq = r('GET', '/api/requests?status=released'); ok(len(rq) == 2 and all(q['target'] == '0.9.240' for q in rq), 'they show as released in 0.9.240', rq)
s, au = r('GET', '/api/audit'); w = ' | '.join(a['what'] for a in au); ok('Released 0.9.240' in w and AK not in w, 'it is all in the activity log (not the key)', w[:400])
print('FAILS', fails); sys.exit(1 if fails else 0)
