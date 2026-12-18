# Phase C portal test (16 Dec 2026). Needs: licence server on 8077 with LICENCE_ADMIN_API_KEY, hs-agent with a test kit
# (HS_AGENT_KIT, fake docker, HS_AGENT_CUST_PORT=8098), and the portal on 8071 with PORTAL_SETUP_CODE=setup-code-for-test-1.
import json, urllib.request, http.cookiejar, time
B='http://127.0.0.1:8071'
cj=http.cookiejar.CookieJar(); op=urllib.request.build_opener(urllib.request.HTTPCookieProcessor(cj))
def r(m,p,b=None,hdr=True,base=B,o=None):
    h={'Content-Type':'application/json'}; 
    if hdr: h['X-Portal']='1'
    q=urllib.request.Request(base+p,data=json.dumps(b).encode() if b is not None else None,method=m,headers=h)
    try:
        with (o or op).open(q) as x: return x.status, json.loads(x.read() or b'null')
    except urllib.error.HTTPError as e:
        t=e.read(); 
        try: return e.code, json.loads(t or b'null')
        except Exception: return e.code, t[:200]
ok=lambda c,w,x=None: print(('PASS ' if c else 'FAIL ')+w+('' if c else '  -> '+str(x)[:300]))
s,v=r('POST','/api/setup',{'code':'wrong','name':'A','username':'adipoly','password':'x'*12}); ok(s==400,'setup refuses a wrong code',v)
s,v=r('GET','/api/clients'); ok(s==401,'customers need sign-in',v)
s,v=r('POST','/api/setup',{'code':'setup-code-for-test-1','name':'Adipoly','username':'adipoly','password':'portal-pass-123'},hdr=False); ok(s==403,'POST without X-Portal header refused',v)
s,v=r('POST','/api/setup',{'code':'setup-code-for-test-1','name':'Adipoly','username':'adipoly','password':'portal-pass-123'}); ok(s==200,'first owner created',v)
s,v=r('POST','/api/setup',{'code':'setup-code-for-test-1','name':'X','username':'x2','password':'portal-pass-123'}); ok(s==400,'setup only once',v)
s,v=r('GET','/api/clients'); ok(s==200 and v['clients']==[] and v['host']['region']=='test-1','empty list with host facts',v)
s,v=r('POST','/api/clients',{'name':'Bad Name','company':'Acme','tz':'Asia/Dubai','tier':'pro','screens':5,'until':'2027-12-31','companyPhone':'+971 4 123 4567','companyEmail':'info@acme.test','phone':'+971 50 123 4567','contact':'Ravi','email':'ravi@acme.test'}); ok(s==400,'bad name refused by the agent',v)
s,v=r('POST','/api/clients',{'name':'acme','company':'Acme "Foods"','tz':'Asia/Dubai','tier':'pro','screens':5,'until':'2027-12-31','companyPhone':'+971 4 123 4567','companyEmail':'info@acme.test','phone':'+971 50 123 4567','contact':'Ravi','email':'ravi@acme.test'}); ok(s==400,'quotes in company refused',v)
s,v=r('POST','/api/clients',{'name':'acme','company':'Acme Foods','tz':'Mars/Base','tier':'pro','screens':5,'until':'2027-12-31','companyPhone':'+971 4 123 4567','companyEmail':'info@acme.test','phone':'+971 50 123 4567','contact':'Ravi','email':'ravi@acme.test'}); ok(s==400,'unknown time zone refused',v)
# 18 Dec 2026: every detail is compulsory, and there is no free plan any more.
s,v=r('POST','/api/clients',{'name':'acme','company':'Acme Foods','tz':'Asia/Dubai','tier':'pro','screens':5,'until':'2027-12-31','contact':'Ravi','email':'ravi@acme.test'}); ok(s==400 and 'contact number' in str(v),'the company number is compulsory',v)
s,v=r('POST','/api/clients',{'name':'acme','company':'Acme Foods','tz':'Asia/Dubai','tier':'pro','screens':5,'until':'2027-12-31','companyPhone':'+971 4 123 4567','companyEmail':'info@acme.test','phone':'0501234567','contact':'Ravi','email':'ravi@acme.test'}); ok(s==400 and 'mobile' in str(v),'a mobile number needs the country code',v)
s,v=r('POST','/api/clients',{'name':'acme','company':'Acme Foods','tz':'Asia/Dubai','tier':'free','screens':3,'until':'','companyPhone':'+971 4 123 4567','companyEmail':'info@acme.test','phone':'+971 50 123 4567','contact':'Ravi','email':'ravi@acme.test'}); ok(s==400,'no free plan',v)
t=time.time(); s,c=r('POST','/api/clients',{'name':'acme','company':'Acme Foods','tz':'Asia/Dubai','tier':'pro','screens':5,'until':'2027-12-31','companyPhone':'+971 4 123 4567','companyEmail':'info@acme.test','phone':'+971 50 123 4567','contact':'Ravi','email':'ravi@acme.test'})
ok(s==200 and c['url']=='https://acme.signpro.test' and c['password'] and len(c['password'])==14 and c['code'],'customer created with a first password and a licence order (%.0fs)'%(time.time()-t),c)
print('  notes:',c.get('notes'))
# customer server: admin/admin no longer works, the new password does (must change)
cj2=http.cookiejar.CookieJar(); op2=urllib.request.build_opener(urllib.request.HTTPCookieProcessor(cj2)); C='http://127.0.0.1:8098'
s,v=r('POST','/api/login',{'username':'admin','password':'admin'},base=C,o=op2); ok(s!=200 or not v.get('ok',True),'customer: admin/admin no longer signs in',v)
s,v=r('POST','/api/login',{'username':'admin','password':c['password']},base=C,o=op2); ok(s==200,'customer: the first password signs in',v)
# status through the agent
s,v=r('POST','/api/clients/acme/details',{'company':'Acme Foods LLC','companyPhone':'+971 4 765 4321','companyEmail':'office@acme.test','contact':'Ravi K','phone':'+971 50 765 4321','email':'ravi.k@acme.test'}); ok(s==200 and v['emailChanged'],'details can be corrected later',v)
s,v=r('POST','/api/clients/acme/details',{'company':'Acme Foods LLC','companyPhone':'','companyEmail':'office@acme.test','contact':'Ravi K','phone':'+971 50 765 4321','email':'ravi.k@acme.test'}); ok(s==400,'and stay compulsory',v)
s,v=r('GET','/api/clients'); a=[x for x in v['clients'] if x['name']=='acme'][0]; ok(a['company']=='Acme Foods LLC' and a['plan']['companyEmail']=='office@acme.test','the corrected details are kept',a)
s,v=r('GET','/api/clients/acme/status'); ok(s==200 and v['screens']==0 and v['version'] and v['timeZone'],'status from the customer server',v)
# cloud endpoints refuse without the token
s,v=r('GET','/api/cloud/status',base=C,o=op2); ok(s==404,'customer /api/cloud/status refuses without the token',v)
# point the customer at the test licence server and activate from the portal
s,v=r('GET','/api/clients/acme/status')
s,v=r('POST','/api/me/password',{'current':c['password'],'next':'Customer-pass-1234'},base=C,o=op2); ok(s==200,'customer chooses own password',v)
s,v=r('PUT','/api/licence/server',{'url':'http://127.0.0.1:8077'},base=C,o=op2); ok(s==200,'(test) customer uses the local licence server',v)
s,v=r('POST','/api/clients/acme/activate',{}); ok(s==200,'portal activates the licence with the stored code',v)
s,v=r('GET','/api/clients/acme/status'); ok(v['licence']['signage'] and v['licence']['signage']['tier']=='pro' and v['licence']['signage']['qty']==5,'customer has Sign Pro Plus, 5 screens',v['licence'])
s,v=r('POST','/api/clients/acme/plan',{'tier':'enterprise','screens':12,'until':'2028-03-31'}); ok(s==200,'plan changed on the licence order',v)
s,v=r('POST','/api/clients/acme/activate',{}); s,v=r('GET','/api/clients/acme/status'); ok(v['licence']['signage']['qty']==12 and v['licence']['signage']['tier']=='enterprise','after re-activate: Enterprise, 12 screens',v['licence'])
s,v=r('POST','/api/clients/acme/open'); ok(s==200 and '/cloud-sso?t=' in v['url'],'open console gives a one-time link',v)
path=v['url'].split('signpro.test')[1]
cj3=http.cookiejar.CookieJar(); 
class NoRedir(urllib.request.HTTPRedirectHandler):
    def redirect_request(self,*a,**k): return None
op3=urllib.request.build_opener(urllib.request.HTTPCookieProcessor(cj3),NoRedir())
try: op3.open(C+path)
except urllib.error.HTTPError as e: ok(e.code==302 and 'Set-Cookie' in e.headers,'one-time link signs in and redirects',e.code)
try: x=op3.open(C+path).read().decode(); ok('expired' in x,'the link works only once')
except urllib.error.HTTPError as e: ok(False,'second use',e.code)
s,v=r('GET','/api/clients/acme/status'); 
s,ev=r('GET','/api/logs?limit=50',base=C,o=op2)
ok('Hipersign support' in json.dumps(ev),'customer event log shows the Hipersign support visit',str(ev)[:200])
s,v=r('POST','/api/login',{'username':'hipersign-support','password':''},base=C,o=urllib.request.build_opener()); ok(s!=200 or 'error' in json.dumps(v),'support account cannot sign in with a password',v)
s,v=r('POST','/api/clients/acme/suspend'); ok(s==200 and 'suspend acme' in open('/tmp/kit/ops.log').read(),'suspend goes to the agent',v)
s,v=r('POST','/api/clients/acme/remove',{'confirm':'acm'}); ok(s==400,'remove needs the exact name',v)
s,v=r('POST','/api/users',{'name':'Shihab','username':'shihab','role':'staff'}); ok(s==200 and v['password'],'owner adds staff',v)
cjs=http.cookiejar.CookieJar(); ops=urllib.request.build_opener(urllib.request.HTTPCookieProcessor(cjs))
s,v=r('POST','/api/login',{'username':'shihab','password':v['password']},o=ops); ok(s==200,'staff signs in',v)
s,v=r('POST','/api/clients/acme/remove',{'confirm':'acme'},o=ops); ok(s==403,'staff cannot remove a customer',v)
for i in range(9): s,v=r('POST','/api/login',{'username':'x','password':'y'},o=urllib.request.build_opener())
ok(s==429,'sign-in brake after repeated failures',v)
s,v=r('POST','/api/clients/acme/remove',{'confirm':'acme'}); ok(s==200 and 'removed acme YES=1' in open('/tmp/kit/ops.log').read(),'owner removes (agent runs remove without a prompt)',v)
# 18 Dec 2026: "Upgrade the cloud" from the portal (the fake kit's upgrade.sh takes 3 s).
s,v=r('POST','/api/upgrade'); ok(s==200 and v['ok'],'owner starts the cloud upgrade',v)
s,v=r('POST','/api/upgrade'); ok(s==200 and v.get('already'),'a second press while it runs does not start another',v)
for _ in range(20):
    s,v=r('GET','/api/upgrade')
    if v.get('done'): break
    time.sleep(1)
ok(v.get('done') and 'UPGRADE-DONE 0.9.230' in v['log'] and not v['running'],'the upgrade finishes and its log is shown',v)
s,v=r('GET','/api/audit'); ok(s==200 and len(v)>8,'activity log',len(v)); print('  ', [x['what'] for x in v][:6])
import socket; so=socket.socket(socket.AF_UNIX); so.connect('/tmp/hsrun/agent.sock'); so.sendall(b'{"op":"list","token":"wrong"}\n'); ok(b'denied' in so.recv(999),'agent refuses a wrong token')
so=socket.socket(socket.AF_UNIX); so.connect('/tmp/hsrun/agent.sock'); tok=open('/tmp/hsrun/agent.token').read().strip()
so.sendall(json.dumps({'op':'call','token':tok,'name':'acme','method':'POST','path':'/api/ds/players','body':{}}).encode()+b'\n'); ok(b'not allowed' in so.recv(999),'agent only calls /api/cloud/*')
