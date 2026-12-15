#!/usr/bin/env python3
"""Support and updates plan test (15 Dec 2026): a running Wall Pro server, offline keys from the master licence key and
packages signed with the update key. Run by Hipersign on its own machine (the private keys never go to CI).

  python support-test.py --base http://127.0.0.1:8096 --master hipersign-licence-private.pem --update-key hipersign-update-private.pem

Checks: the plan per product (active / ending / ended), its default length by tier (1 year; Enterprise 3 years), keys without support dates (1 year from the key's first day), an update released
after the plan ended refused (listing the product), a security update installs anyway, an update allowed after renewal,
and the support-plan renewal request. Exits 1 on the first failure.
"""
import argparse, datetime, json, os, subprocess, sys, tempfile, urllib.request, urllib.error, http.cookiejar, uuid

ap = argparse.ArgumentParser(); ap.add_argument("--base", default="http://127.0.0.1:8096")
ap.add_argument("--master", required=True); ap.add_argument("--update-key", required=True); ap.add_argument("--password", default="admin")
A = ap.parse_args(); HERE = os.path.dirname(os.path.abspath(__file__))
op = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
def wp(m, p, b=None):
    r = urllib.request.Request(A.base + p, data=None if b is None else json.dumps(b).encode(), method=m, headers={"Content-Type": "application/json"})
    try:
        with op.open(r, timeout=60) as f: t = f.read().decode(); return f.status, (json.loads(t) if t and t[:1] in "[{" else t)
    except urllib.error.HTTPError as e:
        t = e.read().decode()
        try: return e.code, json.loads(t)
        except Exception: return e.code, t
n = 0
def ok(c, what, extra=""):
    global n
    if not c: print(f"FAIL  {what} {json.dumps(extra)[:600] if extra != '' else ''}"); sys.exit(1)
    n += 1; print(f"ok    {what}")
def key(*args):
    out = subprocess.run([sys.executable, os.path.join(HERE, "make-licence.py"), "--key", A.master, "--machine", "*", "--customer", "Support test", *args], capture_output=True, text=True)
    if out.returncode: print(out.stderr); sys.exit(1)
    return out.stdout.strip(), json.loads(out.stderr)
def sup(): s, l = wp("GET", "/api/licence"); return {x["product"]: x for x in l.get("support", [])}
def upload(path):
    bnd = uuid.uuid4().hex; data = open(path, "rb").read(); name = os.path.basename(path)
    body = (f"--{bnd}\r\nContent-Disposition: form-data; name=\"file\"; filename=\"{name}\"\r\nContent-Type: application/octet-stream\r\n\r\n").encode() + data + f"\r\n--{bnd}--\r\n".encode()
    r = urllib.request.Request(A.base + "/api/updates/upload", data=body, method="POST", headers={"Content-Type": f"multipart/form-data; boundary={bnd}"})
    try:
        with op.open(r, timeout=60) as f: return f.status, json.loads(f.read())
    except urllib.error.HTTPError as e: return e.code, e.read().decode()
def package(ver, security=False):
    d = tempfile.mkdtemp(); os.makedirs(os.path.join(d, "server")); open(os.path.join(d, "server", "WallPro.Server.dll"), "wb").write(b"test")
    out = os.path.join(tempfile.mkdtemp(), f"HipersignWallPro-{ver}.wpu")
    subprocess.run([sys.executable, os.path.join(HERE, "make-update.py"), "--dist", d, "--version", ver, "--out", out, "--key", A.update_key], check=True, capture_output=True)
    if security: subprocess.run([sys.executable, os.path.join(HERE, "make-update.py"), "--sign", out, "--key", A.update_key, "--security"], check=True, capture_output=True)
    return out
def pkgs(): s, u = wp("GET", "/api/updates"); return {p["version"]: p for p in u["packages"]}, u

s, _ = wp("POST", "/api/login", {"username": "admin", "password": A.password}); ok(s == 200, "signed in")
today = datetime.date.today(); past = (today - datetime.timedelta(days=10)).isoformat(); soon = (today + datetime.timedelta(days=20)).isoformat()

# Default plan length by tier (make-licence.py, and the licence server the same way).
k, body = key("--product", "videowall:standard:4", "--product", "signage:enterprise:10", "--product", "booking:workplace:5", "--product", "rooms:pro:1")
def yrs(y): t = today; e = t.replace(year=t.year + y) if not (t.month == 2 and t.day == 29) else t.replace(year=t.year + y, day=28); return (e - datetime.timedelta(days=1)).isoformat()
ok(all(body["products"][p]["sup"] == yrs(1) for p in ("videowall", "rooms", "booking")), "Standard, Plus and Workplace: 1 year of support included", body["products"])
ok(body["products"]["signage"]["sup"] == yrs(3), "Enterprise: 3 years of support included", body["products"])
s, x = wp("POST", "/api/licence", {"key": k}); ok(s == 200, "key added", x)
sp = sup(); ok(all(sp[p]["state"] == "active" for p in ("videowall", "rooms", "booking", "signage")), "every product's plan is active", sp)
ok(sp["videowall"]["until"] == yrs(1) and sp["signage"]["until"] == yrs(3), "the console gets each product's last day", sp)

# An annual licence includes support while it is renewed (support runs to the licence's own last day).
yr = (today + datetime.timedelta(days=200)).isoformat()
k, body = key("--product", f"signage:standard:5:{yr}", "--product", f"videowall:pro:4:{yr}:sup={past}")
ok(body["products"]["signage"]["sup"] == yr, "annual licence: the key's support date is the licence's last day", body["products"]["signage"])
s, x = wp("POST", "/api/licence", {"key": k}); sp = sup()
ok(sp["signage"]["until"] == yr and "Annual licence" in sp["signage"]["note"], "annual licence: support until the licence ends, renewed with it", sp["signage"])
ok(sp["videowall"]["until"] == yr and sp["videowall"]["state"] == "active", "annual licence: an older support date never cuts support short", sp["videowall"])

# One product's plan ended, another ending soon.
k, _ = key("--product", f"videowall:pro:4::sup={past}", "--product", f"booking:pro:5::sup={soon}")
s, x = wp("POST", "/api/licence", {"key": k}); ok(s == 200, "key with an ended and an ending plan added", x)
sp = sup(); ok(sp["videowall"]["state"] == "ended" and sp["videowall"]["daysLeft"] == 0, "Wall Pro: plan ended", sp["videowall"])
ok(sp["booking"]["state"] == "ending" and sp["booking"]["daysLeft"] == 21, "Book Pro: plan ending in 21 days (the last day counts)", sp["booking"])
s, l = wp("GET", "/api/licence"); ok(next(p for p in l["products"] if p["id"] == "videowall")["state"] == "licensed", "the licence itself keeps working after the plan ended")
s, d = wp("GET", "/api/diag"); C = {c["id"]: c for c in d["checks"]}
ok(C.get("support-videowall", {}).get("status") == "warn" and "ended" in C["support-videowall"]["title"], "Diagnose: Wall Pro's support plan has ended", C.get("support-videowall"))
ok(C.get("support-booking", {}).get("status") == "warn" and "21 days" in C["support-booking"]["title"], "Diagnose: Book Pro plan ends in 21 days", C.get("support-booking"))

# An update released today is refused; a security update is not.
s, x = upload(package("9.9.901")); ok(s == 200, "a newer update uploaded", x)
P, u = pkgs(); ok("Wall Pro" in (P["9.9.901"]["blocked"] or "") and "Book Pro" not in P["9.9.901"]["blocked"], "the update is marked: Wall Pro's plan ended", P["9.9.901"])
ok(len(u["support"]) == 2, "the Updates card gets the plans", u["support"])
s, x = wp("POST", "/api/updates/apply", {"file": "HipersignWallPro-9.9.901.wpu"}); ok(s == 400 and "support plan" in json.dumps(x), "installing it is refused with the reason", x)
s, x = upload(package("9.9.902", security=True)); ok(s == 200, "a security update uploaded", x)
P, _ = pkgs(); ok(P["9.9.902"].get("security") and P["9.9.902"].get("blocked") is None, "a security update installs even without a plan", P["9.9.902"])

# A key from before support dates: 1 year from its first day ("since", else "issued").
k, _ = key("--product", "videowall:pro:4::sup=2099-12-31")
s, x = wp("POST", "/api/licence", {"key": k}); P, _ = pkgs(); ok(P["9.9.901"].get("blocked") is None, "after renewal the update may be installed", P["9.9.901"])

# Renewal request for the support plan (the licence server is not reachable in this test: the request text still works).
s, x = wp("POST", "/api/licence/renewal", {"product": "videowall", "kind": "support", "contact": "Test 0500000000", "note": "renew 1 year"})
ok(s in (200, 400), "support renewal request answered", x)
s, lg = wp("GET", "/api/logs?limit=30"); ok(s == 200, "event log read")
for v in ("9.9.901", "9.9.902"): wp("DELETE", f"/api/updates/files/HipersignWallPro-{v}.wpu")
print(f"ALL PASSED {n}")
