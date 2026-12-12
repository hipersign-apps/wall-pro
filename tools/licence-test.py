#!/usr/bin/env python3
"""Licence key v2 end-to-end test (10 Dec 2026): a running Wall Pro server and a running licence server.

  python licence-test.py --base http://127.0.0.1:8096 --ls http://127.0.0.1:8077 --ls-password PW --master hipersign-licence-private.pem

Uses the real master licence key (offline keys) and a licence server signing with the real online key, so it is run by
Hipersign on its own machine, never in CI. Checks: old keys map to products, v2 keys with product lines, a product
trial (once per PC), an order with product lines activated online and changed at check-in, door panels from Room
Booking, the AI add-on from a product line, and an ended Video Wall line marking the wall. Exits 1 on the first failure.
"""
import argparse, json, subprocess, sys, urllib.request, urllib.error, http.cookiejar, datetime, os

ap = argparse.ArgumentParser()
ap.add_argument("--base", default="http://127.0.0.1:8096"); ap.add_argument("--ls", default="http://127.0.0.1:8077")
ap.add_argument("--ls-password", required=True); ap.add_argument("--master", required=True)
A = ap.parse_args()
HERE = os.path.dirname(os.path.abspath(__file__))

def opener(): return urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
WP, LS = opener(), opener()
def req(op, base, method, path, body=None):
    r = urllib.request.Request(base + path, data=None if body is None else json.dumps(body).encode(), method=method, headers={"Content-Type": "application/json"})
    try:
        with op.open(r, timeout=30) as f: t = f.read().decode(); return f.status, (json.loads(t) if t[:1] in "[{" else t)
    except urllib.error.HTTPError as e:
        t = e.read().decode()
        try: return e.code, json.loads(t)
        except Exception: return e.code, t
wp = lambda m, p, b=None: req(WP, A.base, m, p, b)
ls = lambda m, p, b=None: req(LS, A.ls, m, p, b)

n = 0
def ok(cond, what, extra=""):
    global n
    if not cond: print(f"FAIL  {what} {extra}"); sys.exit(1)
    n += 1; print(f"ok    {what}")

def key(*args):
    out = subprocess.run([sys.executable, os.path.join(HERE, "make-licence.py"), "--key", A.master, "--machine", "*", *args], capture_output=True, text=True)
    if out.returncode: print(out.stderr); sys.exit(1)
    return out.stdout.strip()
def prods(): s, l = wp("GET", "/api/licence"); return {p["id"]: p for p in l["products"]}
def add(k): return wp("POST", "/api/licence", {"key": k})
day = lambda d: (datetime.date.today() + datetime.timedelta(days=d)).isoformat()

s, _ = wp("POST", "/api/login", {"username": "admin", "password": "admin"}); ok(s == 200, "signed in to Wall Pro")
s, _ = wp("PUT", "/api/licence/server", {"url": A.ls}); ok(s == 200, "Wall Pro uses the test licence server")
s, _ = ls("POST", "/admin/api/login", {"password": A.ls_password}); ok(s == 200, "signed in to the licence server")

# ---- no key: the 30-day trial covers every product ----
p = prods()
if p["videowall"]["state"] == "trial":
    ok(all(p[x]["state"] == "trial" for x in ("videowall", "rooms", "booking")) and p["signage"]["state"] == "soon", "no key: every product in the 30-day trial, Signage coming soon")
    s, l = wp("GET", "/api/licence"); ok(l["seats"]["operatorPcs"]["allowed"] == 0 and l["seats"]["displayNodes"]["allowed"] == 0, "the trial includes no operator PCs or display nodes (paid add-ons)", l["seats"])

# ---- an old key (Controller edition, 5 door panels) maps to products ----
s, r = add(key("--customer", "Old Co", "--edition", "controller", "--tier", "pro", "--displays", "8", "--doors", "5", "--ai", day(100))); ok(s == 200, "old key accepted", r)
s, l = wp("GET", "/api/licence"); ok(l["seats"]["operatorPcs"]["allowed"] == 0 and l["seats"]["displayNodes"]["allowed"] == 0, "old Pro key: operator PCs and nodes are now add-ons too", l["seats"])
ok(l["seats"]["share"] is True, "old Controller key: wireless share comes with its Meeting Rooms", l["seats"])
p = prods()
ok(p["videowall"]["state"] == "licensed" and p["videowall"]["qty"] == 8, "old Controller key: Video Wall with 8 displays", p["videowall"])
ok(p["rooms"]["state"] == "licensed", "old Controller key: Meeting Rooms")
ok(p["booking"]["state"] == "licensed" and p["booking"]["qty"] == 5, "old key with doors: Room Booking with 5 panels", p["booking"])
s, l = wp("GET", "/api/licence"); ok(l["ai"]["state"] == "active", "old key: the AI add-on still counts", l["ai"])

# ---- a v2 key: Video Wall only ----
s, r = add(key("--customer", "New Co", "--product", f"videowall:standard:16:{day(365)}")); ok(s == 200, "v2 key accepted", r)
p = prods()
ok(p["videowall"]["state"] == "licensed" and p["videowall"]["tier"] == "standard" and p["videowall"]["qty"] == 16, "v2 key: Video Wall Standard, 16 displays", p["videowall"])
ok(p["rooms"]["state"] == "off" and p["rooms"]["canTry"], "v2 key without Meeting Rooms: off, and can be tried", p["rooms"])
ok(p["booking"]["state"] == "off", "v2 key without Room Booking: off")
s, l = wp("GET", "/api/licence"); ok(l["tier"] == "standard" and not l["pro"], "the old tier field follows the Video Wall line (Standard turns Pro features off)")
s, st = wp("GET", "/api/state"); ok([x for x in st["products"] if x["id"] == "rooms"][0]["state"] == "off", "the console's state lists the products")
ok({k: v for k, v in st["addons"].items() if k != "shareInfo"} == {"operatorPcs": 0, "displayNodes": 0, "share": False} and st["addons"]["shareInfo"]["from"] == "", "Video Wall Standard alone: no add-ons, no wireless share", st.get("addons"))
s, ft = wp("GET", "/api/licence/features"); vw = next(x for x in ft["products"] if x["id"] == "videowall"); pro = {x["id"]: x["status"] for x in vw["pro"]}; ad = {x["id"]: x for x in vw["addons"]}
ok(s == 200 and vw["tier"] == "Standard" and set(pro.values()) == {"not"} and ad["operatorPcs"]["status"] == "not" and ad["operatorPcs"]["quote"], "Licence & features: Standard shows Pro and add-ons as not purchased, with a quote button", vw)

# ---- note 26: operator PCs and display nodes counted on the Video Wall line ----
s, l = wp("GET", "/api/licence")
ok(l["seats"]["operatorPcs"]["allowed"] == 0 and l["seats"]["displayNodes"]["allowed"] == 0, "Standard Video Wall: no operator PC or display node included", l["seats"])
import websocket
w0 = None
def hello(machine):
    w = websocket.create_connection(A.base.replace("http", "ws") + "/ws/operator", header=["Authorization: Bearer " + tok], timeout=10); w.recv()
    w.send(json.dumps({"t": "hello", "machine": machine, "version": "test"})); return w
s, lg = req(opener(), A.base, "POST", "/api/login", {"username": "admin", "password": "admin"})
tok = lg["token"]; wsu = A.base.replace("http", "ws") + "/ws/operator"
w0 = hello("OPS-PC-0"); m = json.loads(w0.recv()); ok(m.get("t") == "denied" and "add-on" in m.get("text", ""), "without the add-on even the first operator PC is refused", m)
try: w0.close()
except Exception: pass
s, r = add(key("--customer", "New Co", "--product", f"videowall:standard:16:{day(365)}:ops=1"))
w1 = websocket.create_connection(wsu, header=["Authorization: Bearer " + tok], timeout=10); w1.recv()
w1.send(json.dumps({"t": "hello", "machine": "OPS-PC-1", "version": "test"}))
import time; time.sleep(0.5)
w2 = websocket.create_connection(wsu, header=["Authorization: Bearer " + tok], timeout=10); w2.recv()
w2.send(json.dumps({"t": "hello", "machine": "OPS-PC-2", "version": "test"}))
m = json.loads(w2.recv()); ok(m.get("t") == "denied" and "1 operator PC" in m.get("text", ""), "a second operator PC is refused when the key allows 1", m)
w3 = websocket.create_connection(wsu, header=["Authorization: Bearer " + tok], timeout=10); w3.recv()
w3.send(json.dumps({"t": "hello", "machine": "OPS-PC-1", "version": "test"})); time.sleep(0.5)
s, l = wp("GET", "/api/licence"); ok(l["seats"]["operatorPcs"]["used"] == 1, "the same PC connecting twice counts once", l["seats"])
for w in (w1, w2, w3):
    try: w.close()
    except Exception: pass
s, r = add(key("--customer", "New Co", "--product", f"videowall:pro:16:{day(365)}")); p = prods()
s, l = wp("GET", "/api/licence"); ok(l["seats"]["operatorPcs"]["allowed"] == 0 and l["seats"]["displayNodes"]["allowed"] == 0 and not l["seats"]["share"], "Pro Video Wall: no add-ons included", l["seats"])
s, r = add(key("--customer", "New Co", "--product", f"videowall:pro:16:{day(365)}:ops=6:nodes=-1:share")); s, l = wp("GET", "/api/licence")
ok(l["seats"]["operatorPcs"]["allowed"] == 6 and l["seats"]["displayNodes"]["allowed"] > 100000 and l["seats"]["share"], "add-ons on the key: 6 operator PCs, any number of nodes, wireless share", l["seats"])
s, r = add(key("--customer", "New Co", "--product", f"videowall:standard:16:{day(365)}"))

# ---- a 90-day trial of Meeting Rooms, once per PC ----
s, r = wp("POST", "/api/licence/trial", {"product": "rooms"}); ok(s == 200 and r["state"] == "trial" and 88 <= r["daysLeft"] <= 90, "Meeting Rooms 90-day trial started", r)
p = prods(); ok(p["rooms"]["state"] == "trial" and p["videowall"]["state"] == "licensed", "the trial sits beside the licence key")
s, l = wp("GET", "/api/licence"); ok(l["seats"]["share"] is True, "wireless share comes with the Meeting Rooms trial", l["seats"])
si = l["seats"]["shareInfo"]; ok(si["from"] == "rooms-trial" and "not part of Video Wall" in si["note"], "wireless share says it rests on the Meeting Rooms trial, not Video Wall", si)
s, si2 = wp("GET", "/share/info"); ok(s == 200 and isinstance(si2.get("trial"), int), "the sharing page is told it is a trial", si2)
s, r = wp("POST", "/api/licence/trial", {"product": "rooms"}); ok(s == 400, "a second trial of the same product is refused here", r)
s, l = wp("GET", "/api/licence"); ok(l["ai"]["state"] == "trial", "the AI can be tried during the Meeting Rooms trial", l["ai"])
s, t = ls("GET", "/admin/api/trials"); ok(any(x["product"] == "rooms" for x in t["trials"]), "the licence server recorded the trial")
s, r = ls("POST", "/v1/trial", {"machine": l["machine"], "product": "rooms"}); ok(s == 200 and r.get("again"), "asking again during the trial gives the same key back (reinstall)")
s, r = wp("POST", "/api/licence/trial", {"product": "signage"}); ok(s == 400, "no trial of Signage yet")

# ---- Room Booking trial: door panels any number ----
s, r = wp("POST", "/api/licence/trial", {"product": "booking"}); ok(s == 200 and r["state"] == "trial", "Room Booking trial started")
s, rb = wp("GET", "/api/spaces"); ok(s == 200, "Room Booking page works during the trial")

# ---- an order with product lines, activated online ----
s, o = ls("POST", "/admin/api/orders", {"customer": "Suite Co", "seats": 1, "products": [
    {"p": "videowall", "tier": "pro", "qty": 24, "until": day(365), "ai": day(365), "ops": 5, "nodes": 10, "share": True}, {"p": "booking", "tier": "pro", "qty": 12}], "partner": {"name": "Gulf AV", "phone": "+971 50 123 4567", "email": ""}})
ok(s == 200, "order with two product lines created", o)
code = o["order"]["code"]
s, r = ls("POST", "/admin/api/orders", {"customer": "Bad", "products": [{"p": "booking", "tier": "gold", "qty": 1}]}); ok(s == 400, "an unknown tier is refused")
s, r = wp("POST", "/api/licence/activate", {"code": code}); ok(s == 200, "activated online with the code", r)
p = prods()
ok(p["videowall"]["state"] == "licensed" and p["videowall"]["qty"] == 24 and p["videowall"]["tier"] == "pro", "online key: Video Wall Pro, 24 displays", p["videowall"])
ok(p["booking"]["state"] == "licensed" and p["booking"]["qty"] == 12, "online key: Room Booking, 12 panels", p["booking"])
ok(p["rooms"]["state"] == "trial", "the Meeting Rooms trial is still running beside the new licence")
s, l = wp("GET", "/api/licence"); ok(l["ai"]["state"] == "active", "AI add-on from the Video Wall line", l["ai"])
ok(l["seats"]["operatorPcs"]["allowed"] == 5 and l["seats"]["displayNodes"]["allowed"] == 10, "online order: 5 operator PCs and 10 display nodes", l["seats"])
ok(l["seats"]["share"] is True, "online order: wireless share add-on", l["seats"])
s, c = wp("GET", "/api/licence/contact"); ok(c["company"] == "Gulf AV" and c["whatsapp"] == "971501234567", "online order: the partner set on the order is the renewal contact", c)

# ---- the order changes: more panels and Meeting Rooms added; the controller gets it at check-in ----
s, r = ls("PUT", "/admin/api/orders/" + o["order"]["id"], {"products": [
    {"p": "videowall", "tier": "pro", "qty": 24, "until": day(365)}, {"p": "rooms", "tier": "standard", "qty": 1}, {"p": "booking", "tier": "workplace", "qty": 30}]})
ok(s == 200, "order changed")
s, r = wp("POST", "/api/licence/checkin"); ok(s == 200 and "updated" in r["changed"], "check-in brought the new key", r)
p = prods()
ok(p["booking"]["qty"] == 30 and p["booking"]["tier"] == "workplace", "Room Booking now Workplace with 30 panels", p["booking"])
ok(p["rooms"]["state"] == "licensed" and p["rooms"]["tier"] == "standard", "Meeting Rooms now licensed (Standard)", p["rooms"])

# ---- withdrawn ----
s, r = ls("PUT", "/admin/api/orders/" + o["order"]["id"], {"revoked": True}); ok(s == 200, "order withdrawn")
s, r = wp("POST", "/api/licence/checkin"); ok("withdrew" in r["changed"], "check-in removed the withdrawn licence", r)

# ---- an ended Video Wall line marks the wall ----
s, r = add(key("--customer", "Late Co", "--product", f"videowall:pro:4:{day(-3)}", "--product", f"booking:pro:2:{day(200)}")); ok(s == 200, "key with an ended Video Wall line")
s, l = wp("GET", "/api/licence"); ok(l["state"] == "expired" and l["watermark"], "an ended Video Wall line: the wall shows Licence expired", l["state"])
p = prods(); ok(p["videowall"]["state"] == "expired" and p["booking"]["state"] == "licensed", "the other products keep their own dates")
# 11 Dec 2026: an ended product is locked at once (its changes refused), the others keep working.
s, r = wp("POST", "/api/route", {}); ok(s == 403 and r.get("locked") == "Video Wall", "ended Video Wall: routing changes are refused (locked)", (s, r))
s, r = wp("POST", "/api/operators/x/kick", {}); ok(s == 403 and r.get("locked"), "ended Video Wall: operator PC changes are refused", (s, r))
s, r = wp("GET", "/api/state"); ok(s == 200 and "layouts" in r, "ended Video Wall: reading still works")
s, r = wp("PUT", "/api/booking/signage", {"items": []}); ok(s == 200, "Room Booking, still licensed, keeps working", (s, r))
s, l = wp("GET", "/api/licence")
ok(l["seats"]["operatorPcs"]["allowed"] == 0, "ended Video Wall: no operator PCs", l["seats"])
s, r = wp("POST", "/api/licence/renewal", {"product": "videowall", "contact": "Test person, +91 90000 00000", "note": "renew one year"}); ok(s == 200, "renewal request sent", (s, r))
s, rq = ls("GET", "/admin/api/renewals"); last = rq["renewals"][0]
ok(last["product"] == "videowall" and last["machine"] == l["machine"] and last["customer"] == "Late Co" and last["state"] == "expired" and not last["done"], "the request is on the admin page with the customer and Machine ID", last)
s, r = ls("POST", f"/admin/api/renewals/{last['id']}/done"); s, rq = ls("GET", "/admin/api/renewals"); ok(rq["renewals"][0]["done"], "request marked done")
s, c = wp("GET", "/api/licence/contact"); ok(s == 200 and not c["whatsapp"] and not c["email"], "no supplier on the key: no contact links (never Hipersign's own)", c)
s, r = add(key("--customer", "Late Co", "--partner", "Kerala AV Partners|+91 98470 12345|sales@keralaav.example", "--product", f"videowall:pro:4:{day(-3)}", "--product", f"booking:pro:2:{day(200)}"))
s, c = wp("GET", "/api/licence/contact"); ok(c == {"company": "Kerala AV Partners", "phone": "+91 98470 12345", "whatsapp": "919847012345", "email": "sales@keralaav.example"}, "the supplying partner on the key is the renewal contact", c)
s, l = wp("GET", "/api/licence"); ok((l.get("supplier") or {}).get("name") == "Kerala AV Partners", "System > Licence shows the supplier", l.get("supplier"))

# ---- an offline trial key (made by Hipersign) ----
s, l = wp("GET", "/api/licence")
s, t = ls("POST", "/admin/api/trials", {"machine": l["machine"], "product": "videowall", "days": 30, "note": "test"}); ok(s == 200, "offline trial key made on the admin page")
s, r = add(t["key"]); ok(s == 200, "offline trial key added")
p = prods(); ok(p["videowall"]["state"] == "trial", "the ended Video Wall falls back to its trial", p["videowall"])
s, l = wp("GET", "/api/licence"); ok(l["state"] != "expired", "no Licence expired mark during the trial", l["state"])
s, r = wp("POST", "/api/route", {}); ok(not (s == 403 and isinstance(r, dict) and r.get("locked")), "during the trial Video Wall is unlocked again", (s, r))

print(f"All licence checks passed ({n})")
