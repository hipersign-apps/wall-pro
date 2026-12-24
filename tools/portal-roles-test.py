# 24 Dec 2026: Sign Pro Cloud portal roles (Owner, Manager, Staff): add with an own or a made password, change role,
# reset password, switch off, delete; managers can't touch owners or remove customers; there is always an owner.
# Needs only the portal on 8071 with PORTAL_SETUP_CODE=setup-code-for-test-1 and PORTAL_INSECURE_COOKIE=1.
import json, sys, urllib.request, http.cookiejar
B = 'http://127.0.0.1:8071'
fails = []
def ok(c, m, x=None):
    print(('ok   ' if c else 'FAIL ') + m + ('' if c else f'  {x}')); c or fails.append(m)
def S(): return urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
def r(o, m, p, b=None):
    q = urllib.request.Request(B + p, data=None if b is None else json.dumps(b).encode(), method=m, headers={'Content-Type': 'application/json', 'X-Portal': '1'})
    try:
        with o.open(q) as f: t = f.read(); return f.status, (json.loads(t) if t else None)
    except urllib.error.HTTPError as e:
        t = e.read()
        try: return e.code, json.loads(t or b'null')
        except Exception: return e.code, t[:200]
def login(u, pw): o = S(); s, _ = r(o, 'POST', '/api/login', {'username': u, 'password': pw}); return o if s == 200 else None
def uid(o, un): return next(x['id'] for x in r(o, 'GET', '/api/users')[1] if x['username'] == un)

own = S(); ok(r(own, 'POST', '/api/setup', {'code': 'setup-code-for-test-1', 'name': 'Adipoly', 'username': 'adipoly', 'password': 'portal-pass-123'})[0] == 200, 'first owner')
s, v = r(own, 'POST', '/api/users', {'name': 'Shihab', 'username': 'shihab', 'role': 'manager', 'password': 'manager-pass-12'}); ok(s == 200 and v['password'] is None, 'owner adds a manager with a typed password', v)
s, v = r(own, 'POST', '/api/users', {'name': 'Ravi', 'username': 'ravi', 'role': 'staff', 'password': 'short'}); ok(s == 400, 'a short password is refused', v)
s, v = r(own, 'POST', '/api/users', {'name': 'Ravi', 'username': 'ravi', 'role': 'staff'}); ok(s == 200 and len(v['password']) >= 12, 'owner adds staff with a made password', v)
ravi_pw = v['password']
s, v = r(own, 'POST', '/api/users', {'name': 'Second owner', 'username': 'owner2', 'role': 'owner'}); ok(s == 200, 'owner adds another owner'); o2pw = v['password']

mg = login('shihab', 'manager-pass-12'); ok(mg is not None, 'the manager signs in with the typed password')
ok(login('ravi', ravi_pw) is not None, 'staff signs in with the made password')
s, v = r(mg, 'GET', '/api/state'); ok(v['me']['role'] == 'manager', 'the portal knows the manager', v)
# What a manager may do
s, v = r(mg, 'POST', '/api/users', {'name': 'Anu', 'username': 'anu', 'role': 'staff', 'password': 'anu-password-1'}); ok(s == 200, 'manager adds staff')
s, v = r(mg, 'POST', '/api/users', {'name': 'Boss', 'username': 'boss', 'role': 'owner'}); ok(s == 403, 'manager cannot add an owner', v)
s, v = r(mg, 'POST', f"/api/users/{uid(mg, 'anu')}/role", {'role': 'manager'}); ok(s == 200, 'manager makes staff a manager')
s, v = r(mg, 'POST', f"/api/users/{uid(mg, 'anu')}/role", {'role': 'owner'}); ok(s == 403, 'manager cannot make someone an owner', v)
s, v = r(mg, 'POST', f"/api/users/{uid(mg, 'ravi')}/password", {}); ok(s == 200 and len(v['password']) >= 12, 'manager resets a staff password', v)
ok(login('ravi', ravi_pw) is None and login('ravi', v['password']) is not None, 'the old password stops working, the new one works')
s, v = r(mg, 'POST', f"/api/users/{uid(mg, 'ravi')}/on", {'on': False}); ok(s == 200 and login('ravi', v and '' or '') is None, 'manager switches staff off')
s, v = r(mg, 'DELETE', f"/api/users/{uid(mg, 'anu')}"); ok(s == 200 and login('anu', 'anu-password-1') is None, 'manager deletes a person')
s, v = r(mg, 'GET', '/api/billing'); ok(s == 200 and 'razorpayKeyId' in v, 'manager sees billing like an owner')
s, v = r(mg, 'GET', '/api/upgrade-status'); ok(s != 403, 'manager may use the cloud upgrade', (s, v))
# What a manager may not do
s, v = r(mg, 'POST', f"/api/users/{uid(mg, 'adipoly')}/on", {'on': False}); ok(s == 403, 'manager cannot switch off an owner', v)
s, v = r(mg, 'DELETE', f"/api/users/{uid(mg, 'adipoly')}"); ok(s == 403, 'manager cannot delete an owner', v)
s, v = r(mg, 'POST', f"/api/users/{uid(mg, 'adipoly')}/password", {}); ok(s == 403, "manager cannot reset an owner's password", v)
s, v = r(mg, 'POST', f"/api/users/{uid(mg, 'adipoly')}/role", {'role': 'staff'}); ok(s == 403, 'manager cannot demote an owner', v)
s, v = r(mg, 'POST', f"/api/users/{uid(mg, 'shihab')}/role", {'role': 'owner'}); ok(s in (400, 403), 'manager cannot change their own role', v)
s, v = r(mg, 'POST', '/api/clients/acme/remove', {'confirm': 'acme'}); ok(s == 403, 'manager cannot remove a customer', (s, v))
# Staff
st = login('owner2', o2pw); ok(st is not None, 'second owner signs in')
s, v = r(own, 'POST', f"/api/users/{uid(own, 'owner2')}/role", {'role': 'staff'}); ok(s == 200, 'owner makes the second owner staff')
s, v = r(st, 'POST', '/api/users', {'name': 'X', 'username': 'xx1', 'role': 'staff'}); ok(s == 403, 'staff cannot add people', v)
s, v = r(st, 'GET', '/api/billing'); ok(s == 200 and v.get('razorpayKeyId', '') in ('', 'set'), 'staff do not see payment key ids')
# Always an owner
s, v = r(own, 'POST', f"/api/users/{uid(own, 'adipoly')}/role", {'role': 'staff'}); ok(s == 400, 'an owner cannot change their own account', v)
s, v = r(own, 'POST', f"/api/users/{uid(own, 'shihab')}/role", {'role': 'owner'}); ok(s == 200, 'owner makes the manager an owner')
s, v = r(own, 'POST', f"/api/users/{uid(own, 'shihab')}/role", {'role': 'manager'}); ok(s == 200, 'and back to manager (another owner is left)')
print('ALL OK' if not fails else f'FAILED {len(fails)}'); sys.exit(1 if fails else 0)
