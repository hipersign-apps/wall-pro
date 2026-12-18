# 18 Dec 2026 (Sign Pro R3): single sign-on without a real Microsoft or Google account. A fake OpenID Connect provider
# (its own RSA key, discovery, JWKS and token endpoint) and a fake SAML provider (assertions signed with its own
# certificate) on 127.0.0.1:8195. Checks the good sign-ins (groups → role, e-mail domain → default role) and that bad
# answers are refused: wrong signature, audience, nonce, expired, replayed state, wrong domain, tampered or wrapped
# SAML, unsigned SAML, answer to another request. Needs a server on --base (admin/admin) and: pip install signxml.
import argparse, base64, http.cookiejar, http.server, json, threading, time, urllib.parse, urllib.request, zlib, sys, datetime, copy
from cryptography.hazmat.primitives.asymmetric import rsa
from cryptography.hazmat.primitives import hashes, serialization
from cryptography.hazmat.primitives.asymmetric import padding
from cryptography import x509
from cryptography.x509.oid import NameOID
from lxml import etree
from signxml import XMLSigner, methods

ap = argparse.ArgumentParser(); ap.add_argument('--base', default='http://127.0.0.1:8096'); A = ap.parse_args(); B = A.base
P = 'http://127.0.0.1:8195'
fails = 0
def ok(c, what, extra=None):
    global fails
    print(("ok   " if c else "FAIL ") + what + ("" if c else f"  {extra}")); fails += 0 if c else 1
b64u = lambda b: base64.urlsafe_b64encode(b).rstrip(b'=').decode()

key = rsa.generate_private_key(public_exponent=65537, key_size=2048)
other = rsa.generate_private_key(public_exponent=65537, key_size=2048)
pub = key.public_key().public_numbers()
JWKS = {'keys': [{'kty': 'RSA', 'kid': 'k1', 'alg': 'RS256', 'use': 'sig', 'n': b64u(pub.n.to_bytes(256, 'big')), 'e': b64u(pub.e.to_bytes(3, 'big'))}]}
CLIENT = 'wallpro-test-client'
def jwt(claims, k=key, kid='k1'):
    h = b64u(json.dumps({'alg': 'RS256', 'kid': kid, 'typ': 'JWT'}).encode()); b = b64u(json.dumps(claims).encode())
    return h + '.' + b + '.' + b64u(k.sign((h + '.' + b).encode(), padding.PKCS1v15(), hashes.SHA256()))
NEXT = {}          # what the token endpoint answers next: a function of the code request
SEEN = {}
class H(http.server.BaseHTTPRequestHandler):
    def log_message(self, *a): pass
    def j(self, o, code=200):
        d = json.dumps(o).encode(); self.send_response(code); self.send_header('Content-Type', 'application/json'); self.send_header('Content-Length', str(len(d))); self.end_headers(); self.wfile.write(d)
    def do_GET(self):
        if self.path == '/.well-known/openid-configuration': return self.j({'issuer': P, 'authorization_endpoint': P + '/authorize', 'token_endpoint': P + '/token', 'jwks_uri': P + '/jwks'})
        if self.path == '/jwks': return self.j(JWKS)
        self.j({}, 404)
    def do_POST(self):
        f = dict(urllib.parse.parse_qsl(self.rfile.read(int(self.headers['Content-Length'])).decode()))
        SEEN.update(f)
        if self.path == '/token': return self.j(NEXT['fn'](f))
        self.j({}, 404)
srv = http.server.ThreadingHTTPServer(('127.0.0.1', 8195), H); threading.Thread(target=srv.serve_forever, daemon=True).start()

class NoRedir(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, *a, **k): return None
def opener(): return urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()), NoRedir())
admin = opener()
def r(o, m, p, b=None, form=None):
    data = json.dumps(b).encode() if b is not None else (urllib.parse.urlencode(form).encode() if form is not None else None)
    hdr = {'Content-Type': 'application/json'} if b is not None else ({'Content-Type': 'application/x-www-form-urlencoded'} if form is not None else {})
    try:
        x = o.open(urllib.request.Request(B + p, data=data, method=m, headers=hdr)); t = x.read()
        return x.status, x.headers, t
    except urllib.error.HTTPError as e: return e.code, e.headers, e.read()
def J(t):
    try: return json.loads(t)
    except Exception: return None

r(admin, 'POST', '/api/login', {'username': 'admin', 'password': 'admin'})
s, _, t = r(admin, 'GET', '/api/login/sso'); ok(s == 200 and J(t)['on'] is False, 'no single sign-on button before it is set up', t)
s, _, t = r(admin, 'PUT', '/api/security', {'sso': {'on': True, 'kind': 'oidc', 'preset': 'entra', 'issuer': 'ftp://x', 'clientId': ''}}); ok(s == 400, 'an issuer without https is refused', t)
s, _, t = r(admin, 'PUT', '/api/security', {'sso': {'on': True, 'kind': 'oidc', 'preset': 'entra', 'name': '', 'issuer': P, 'clientId': CLIENT, 'clientSecret': 'test-secret-1', 'groupsClaim': 'groups', 'domains': 'hipersign.com', 'defaultRole': '', 'only': False}})
ok(s == 200, 'OpenID settings saved', t)
s, _, t = r(admin, 'POST', '/api/groups', {'directory': 'grp-wall-operators', 'name': 'Wall operators', 'role': 'Operator'}); ok(s == 200, 'a sign-on group (Operator)', t)
s, _, t = r(admin, 'POST', '/api/groups', {'directory': 'grp-signage-editors', 'name': 'Signage editors', 'role': 'Editor'}); ok(s == 200, 'a sign-on group (Editor)', t)
s, _, t = r(admin, 'GET', '/api/login/sso'); j = J(t); ok(j['on'] and j['button'] == 'Sign in with Microsoft' and j['preset'] == 'entra', 'the sign-in page shows "Sign in with Microsoft"', j)
s, _, t = r(admin, 'GET', '/api/state'); j = J(t) or {}
sec = j.get('security') or {}; so = (sec or {}).get('sso') or {}
ok(so.get('hasSecret') and so.get('issuer') == P and 'test-secret-1' not in json.dumps(j), 'the client secret is kept, never sent back', so)

def start(o):
    s, h, _ = r(o, 'GET', '/auth/sso/start')
    loc = h.get('Location', ''); q = dict(urllib.parse.parse_qsl(urllib.parse.urlparse(loc).query))
    return s, loc, q
def claims(q, **kw):
    now = int(time.time())
    c = {'iss': P, 'aud': CLIENT, 'sub': 'sub-123', 'exp': now + 600, 'iat': now, 'nonce': q.get('nonce'), 'email': 'priya@hipersign.com', 'name': 'Priya Nair', 'groups': ['grp-wall-operators']}
    c.update(kw); return {k: v for k, v in c.items() if v is not None}
def oidc(make, label_q=None):
    o = opener(); s, loc, q = start(o)
    NEXT['fn'] = lambda f: make(q, f)
    s, h, t = r(o, 'GET', '/auth/sso/callback?' + urllib.parse.urlencode({'code': 'c0de', 'state': q.get('state', '')}))
    return o, q, s, h.get('Location', '')
def me(o):
    s, _, t = r(o, 'GET', '/api/state'); j = J(t) or {}
    return s, j.get('me') or {}

o, q, s, loc = oidc(lambda q, f: {'id_token': jwt(claims(q))})
ok(q.get('code_challenge_method') == 'S256' and len(q.get('code_challenge', '')) == 43 and q.get('client_id') == CLIENT and q.get('redirect_uri') == B + '/auth/sso/callback' and 'openid' in q.get('scope', ''), 'the provider is asked with PKCE, the client ID and this console\'s callback', q)
ok(SEEN.get('code_verifier') and b64u(__import__('hashlib').sha256(SEEN['code_verifier'].encode()).digest()) == q['code_challenge'] and SEEN.get('client_secret') == 'test-secret-1', 'the code is exchanged with the PKCE verifier and the client secret')
ok(s == 302 and loc == '/', 'a good OpenID sign-in goes to the console', (s, loc))
s, m = me(o); ok(s == 200 and m.get('name') == 'Priya Nair' and m.get('role') == 'Operator', 'Priya is in, as Operator (from her group)', m)
def users():
    s, _, t = r(admin, 'GET', '/api/users'); us = J(t) if s == 200 else (J(r(admin, 'GET', '/api/state')[2]) or {}).get('users', [])
    return us.get('users', []) if isinstance(us, dict) else us
us = users()
pr = [u for u in us if u.get('username') == 'priya@hipersign.com']
ok(pr and pr[0].get('kind') == 'sso' and pr[0].get('group') == 'Wall operators', 'an account of kind "sso" in the group', pr)

o, q, s, loc = oidc(lambda q, f: {'id_token': jwt(claims(q, groups=['grp-wall-operators', 'grp-signage-editors']))})
s, m = me(o); ok(m.get('role') == 'Editor', 'in two groups: the higher role', m)
# refusals
bad = [
 ('a token signed with another key', lambda q, f: {'id_token': jwt(claims(q), k=other)}),
 ('a token for another application', lambda q, f: {'id_token': jwt(claims(q, aud='someone-else'))}),
 ('a token from another issuer', lambda q, f: {'id_token': jwt(claims(q, iss='https://evil.example'))}),
 ('a token with the wrong nonce', lambda q, f: {'id_token': jwt(claims(q, nonce='replayed'))}),
 ('an expired token', lambda q, f: {'id_token': jwt(claims(q, exp=int(time.time()) - 3600))}),
 ('someone from another e-mail domain', lambda q, f: {'id_token': jwt(claims(q, email='mallory@gmail.com'))}),
 ('someone in no group', lambda q, f: {'id_token': jwt(claims(q, email='raj@hipersign.com', groups=['grp-canteen']))}),
 ('a provider error', lambda q, f: {'error': 'invalid_grant'}),
]
for what, fn in bad:
    o, q, s, loc = oidc(fn); sm, m = me(o)
    ok(s == 302 and loc.startswith('/#sso=') and sm == 401, 'refused: ' + what, (s, loc, sm))
# the same state twice
o = opener(); s, loc, q = start(o); NEXT['fn'] = lambda f: {'id_token': jwt(claims(q))}
r(o, 'GET', '/auth/sso/callback?' + urllib.parse.urlencode({'code': 'x', 'state': q['state']}))
o2 = opener(); s, h, _ = r(o2, 'GET', '/auth/sso/callback?' + urllib.parse.urlencode({'code': 'x', 'state': q['state']}))
ok(h.get('Location', '').startswith('/#sso=') and me(o2)[0] == 401, 'a sign-in answer cannot be used twice')
o = opener(); s, h, _ = r(o, 'GET', '/auth/sso/callback?error=access_denied&state=zz'); ok('cancelled' in urllib.parse.unquote(h.get('Location', '')), 'a cancelled sign-in comes back with a message', h.get('Location'))
# default role for the domain
r(admin, 'PUT', '/api/security', {'sso': {'defaultRole': 'Operator'}})
o, q, s, loc = oidc(lambda q, f: {'id_token': jwt(claims(q, email='raj@hipersign.com', name='Raj', groups=[]))})
ok(me(o)[1].get('role') == 'Operator', 'with a default role, anyone from the domain comes in', me(o))
# a switched-off account stays out
us = users()
raj = [u for u in us if u.get('username') == 'raj@hipersign.com']
if raj: r(admin, 'POST', '/api/users', {'id': raj[0]['id'], 'on': False})
o, q, s, loc = oidc(lambda q, f: {'id_token': jwt(claims(q, email='raj@hipersign.com', name='Raj', groups=[]))})
ok(raj and me(o)[0] == 401 and 'switched off' in urllib.parse.unquote(loc), 'a switched-off account cannot sign in', loc)
# password sign-in is not possible for an sso account
s, _, t = r(opener(), 'POST', '/api/login', {'username': 'priya@hipersign.com', 'password': ''}); ok(s == 401, 'no password sign-in for a single sign-on account')
# "single sign-on only"
r(admin, 'PUT', '/api/security', {'sso': {'only': True}}); s, _, t = r(admin, 'GET', '/api/login/sso'); ok(J(t)['only'] is True, '"single sign-on only" is told to the sign-in page')
r(admin, 'PUT', '/api/security', {'sso': {'only': False}})

# ---------- SAML ----------
ck = rsa.generate_private_key(public_exponent=65537, key_size=2048)
nm = x509.Name([x509.NameAttribute(NameOID.COMMON_NAME, 'Fake IdP')])
cert = x509.CertificateBuilder().subject_name(nm).issuer_name(nm).public_key(ck.public_key()).serial_number(7).not_valid_before(datetime.datetime(2025, 1, 1)).not_valid_after(datetime.datetime(2035, 1, 1)).sign(ck, hashes.SHA256())
pem = cert.public_bytes(serialization.Encoding.PEM).decode()
ck2 = rsa.generate_private_key(public_exponent=65537, key_size=2048)
cert2 = x509.CertificateBuilder().subject_name(nm).issuer_name(nm).public_key(ck2.public_key()).serial_number(8).not_valid_before(datetime.datetime(2025, 1, 1)).not_valid_after(datetime.datetime(2035, 1, 1)).sign(ck2, hashes.SHA256())
s, _, t = r(admin, 'PUT', '/api/security', {'sso': {'on': True, 'kind': 'saml', 'preset': '', 'name': 'Sign in with Okta', 'samlUrl': 'http://127.0.0.1:8195/saml', 'samlIssuer': 'https://idp.example/fake', 'samlCert': pem, 'defaultRole': '', 'groupsClaim': 'groups'}})
ok(s == 200, 'SAML settings saved', t)
s, _, t = r(admin, 'GET', '/auth/saml/metadata'); ok(s == 200 and b'/auth/saml/acs' in t and b'entityID="' + B.encode() + b'/auth/saml/metadata"' in t, 'the console publishes its SAML metadata', t[:200])
NS = 'urn:oasis:names:tc:SAML:2.0:assertion'; NP = 'urn:oasis:names:tc:SAML:2.0:protocol'
def iso(dt): return dt.strftime('%Y-%m-%dT%H:%M:%SZ')
def assertion(req_id, email='anita@hipersign.com', groups=('grp-signage-editors',), aud=None, recip=None, mins=5, aid='_a1'):
    now = datetime.datetime.now(datetime.timezone.utc)
    attrs = ''.join(f'<saml:AttributeValue>{g}</saml:AttributeValue>' for g in groups)
    return f'''<saml:Assertion xmlns:saml="{NS}" ID="{aid}" Version="2.0" IssueInstant="{iso(now)}"><saml:Issuer>https://idp.example/fake</saml:Issuer><saml:Subject><saml:NameID Format="urn:oasis:names:tc:SAML:1.1:nameid-format:emailAddress">{email}</saml:NameID><saml:SubjectConfirmation Method="urn:oasis:names:tc:SAML:2.0:cm:bearer"><saml:SubjectConfirmationData InResponseTo="{req_id}" Recipient="{recip or B + '/auth/saml/acs'}" NotOnOrAfter="{iso(now + datetime.timedelta(minutes=mins))}"/></saml:SubjectConfirmation></saml:Subject><saml:Conditions NotBefore="{iso(now - datetime.timedelta(minutes=1))}" NotOnOrAfter="{iso(now + datetime.timedelta(minutes=mins))}"><saml:AudienceRestriction><saml:Audience>{aud or B + '/auth/saml/metadata'}</saml:Audience></saml:AudienceRestriction></saml:Conditions><saml:AuthnStatement AuthnInstant="{iso(now)}"/><saml:AttributeStatement><saml:Attribute Name="http://schemas.microsoft.com/identity/claims/displayname"><saml:AttributeValue>Anita Thomas</saml:AttributeValue></saml:Attribute><saml:Attribute Name="groups">{attrs}</saml:Attribute></saml:AttributeStatement></saml:Assertion>'''
def sign(el, k=ck, c=cert):
    return XMLSigner(method=methods.enveloped, signature_algorithm='rsa-sha256', digest_algorithm='sha256', c14n_algorithm='http://www.w3.org/2001/10/xml-exc-c14n#').sign(el, key=k, cert=[c], reference_uri='#' + el.get('ID'))
def response(asn_xml, sign_asn=True, k=ck, c=cert, tamper=None, wrap=False):
    a = etree.fromstring(asn_xml)
    if sign_asn: a = sign(a, k, c)
    if tamper: tamper(a)
    resp = etree.fromstring(f'<samlp:Response xmlns:samlp="{NP}" ID="_r1" Version="2.0" IssueInstant="{iso(datetime.datetime.now(datetime.timezone.utc))}"><samlp:Status><samlp:StatusCode Value="urn:oasis:names:tc:SAML:2.0:status:Success"/></samlp:Status></samlp:Response>')
    if wrap:   # signed original hidden in an extension, a forged copy with the same ID in its place
        ext = etree.SubElement(resp, '{%s}Extensions' % NP); ext.append(copy.deepcopy(a))
        evil = copy.deepcopy(a); evil.find('.//{%s}NameID' % NS).text = 'boss@hipersign.com'
        sig = evil.find('{http://www.w3.org/2000/09/xmldsig#}Signature'); evil.remove(sig); resp.append(evil)
    else: resp.append(a)
    return base64.b64encode(etree.tostring(resp)).decode()
def saml(make):
    o = opener(); s, h, _ = r(o, 'GET', '/auth/sso/start'); loc = h.get('Location', '')
    q = dict(urllib.parse.parse_qsl(urllib.parse.urlparse(loc).query))
    req = zlib.decompress(base64.b64decode(q.get('SAMLRequest', '')), -15).decode() if q.get('SAMLRequest') else ''
    rid = etree.fromstring(req.encode()).get('ID') if req else ''
    s, h, _ = r(o, 'POST', '/auth/saml/acs', form={'SAMLResponse': make(rid), 'RelayState': q.get('RelayState', '')})
    return o, loc, req, s, h.get('Location', '')
o, loc, req, s, l2 = saml(lambda rid: response(assertion(rid)))
ok(loc.startswith('http://127.0.0.1:8195/saml?SAMLRequest=') and 'AssertionConsumerServiceURL="' + B + '/auth/saml/acs"' in req, 'the console sends a SAML request to the provider', loc[:80])
ok(s == 302 and l2 == '/', 'a signed SAML answer signs in', (s, l2))
s, m = me(o); ok(m.get('name') == 'Anita Thomas' and m.get('role') == 'Editor', 'Anita is in, as Editor (from her group)', m)
badsaml = [
 ('SAML: not signed', lambda rid: response(assertion(rid), sign_asn=False)),
 ('SAML: signed with another certificate', lambda rid: response(assertion(rid), k=ck2, c=cert2)),
 ('SAML: changed after signing', lambda rid: response(assertion(rid), tamper=lambda a: setattr(a.find('.//{%s}NameID' % NS), 'text', 'boss@hipersign.com'))),
 ('SAML: wrapped (signed assertion hidden, forged one read)', lambda rid: response(assertion(rid), wrap=True)),
 ('SAML: for another application', lambda rid: response(assertion(rid, aud='https://other.app/metadata'))),
 ('SAML: for another address', lambda rid: response(assertion(rid, recip='https://evil.example/acs'))),
 ('SAML: an answer to another request', lambda rid: response(assertion('_someoneelse'))),
 ('SAML: expired', lambda rid: response(assertion(rid, mins=-10))),
 ('SAML: someone in no group', lambda rid: response(assertion(rid, groups=('grp-canteen',)))),
]
for what, fn in badsaml:
    o, loc, req, s, l2 = saml(fn)
    ok(s == 302 and l2.startswith('/#sso=') and me(o)[0] == 401, 'refused: ' + what, (s, urllib.parse.unquote(l2)))
s, h, _ = r(opener(), 'POST', '/auth/saml/acs', form={'SAMLResponse': response(assertion('x')), 'RelayState': 'nope'}); ok(h.get('Location', '').startswith('/#sso='), 'SAML: an unasked answer is refused')
s, h, _ = r(opener(), 'POST', '/auth/saml/acs', form={'SAMLResponse': base64.b64encode(b'<!DOCTYPE x [<!ENTITY e SYSTEM "file:///etc/passwd">]><x>&e;</x>').decode(), 'RelayState': 'nope'}); ok(s == 302, 'SAML: XML with a DTD does not break the server')

# the log
s, _, t = r(admin, 'GET', '/api/logs?limit=300'); txt = t.decode(errors='ignore')
ok('Signed in with single sign-on (OpenID)' in txt and 'Signed in with single sign-on (SAML)' in txt and 'Single sign-on refused' in txt, 'sign-ins and refusals are in the event log', txt[:200])
r(admin, 'PUT', '/api/security', {'sso': {'on': False}})
s, _, t = r(admin, 'GET', '/api/login/sso'); ok(J(t)['on'] is False, 'switched off again')
print('PASS' if fails == 0 else f'{fails} FAILED'); sys.exit(1 if fails else 0)
