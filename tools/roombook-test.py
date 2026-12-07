#!/usr/bin/env python3
"""1.9 RoomBook end-to-end test against a running Wall Pro server and tools/calendar-mock.py.

  python roombook-test.py [--base http://127.0.0.1:8080] [--mock http://127.0.0.1:8098]

Adds three bookable rooms (Wall Pro calendar, Microsoft 365 mailbox, published ICS link), pairs a door panel to each
the way RoomBook Panel does (/panel/pair, code typed in the console), then books, extends, checks in and ends from the
door, checks a booking is released when nobody checks in, that a door panel cannot reach anything else, and that a
removed room unpairs its panels. Prints one line per check; exits 1 on the first failure.
"""
import argparse, json, sys, time, urllib.request, urllib.error, http.cookiejar

ap = argparse.ArgumentParser(); ap.add_argument("--base", default="http://127.0.0.1:8080"); ap.add_argument("--mock", default="http://127.0.0.1:8098")
A = ap.parse_args()
jar = http.cookiejar.CookieJar(); opener = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(jar))

def req(method, path, body=None, key=None, admin=True, base=None):
    url = (base or A.base) + path
    data = None if body is None else json.dumps(body).encode()
    r = urllib.request.Request(url, data=data, method=method, headers={"Content-Type": "application/json"})
    if key: r.add_header("X-Panel-Key", key)
    try:
        with (opener if admin and not key else urllib.request.build_opener()).open(r, timeout=30) as f:
            t = f.read().decode(); return f.status, (json.loads(t) if t and t[0] in "[{" else t)
    except urllib.error.HTTPError as e:
        t = e.read().decode()
        try: return e.code, json.loads(t)
        except Exception: return e.code, t

n = 0
def ok(cond, what, extra=""):
    global n
    if not cond: print(f"FAIL  {what} {extra}"); sys.exit(1)
    n += 1; print(f"ok    {what}")

s, _ = req("POST", "/api/login", {"username": "admin", "password": "admin"})
ok(s == 200, "signed in")
req("GET", "/clear", base=A.mock)

# ---- accounts: the shared Microsoft 365 app for every room ----
s, acc = req("PUT", "/api/spaces-accounts", {"msTenant": "contoso.onmicrosoft.com", "msClient": "11111111-2222", "msSecret": "s3cret", "lengths": [15, 30, 60]})
ok(s == 200 and acc["msSecretSet"], "calendar accounts saved (secret kept on the server only)")

# ---- rooms ----
s, local = req("POST", "/api/spaces", {"name": "Huddle 1", "site": "Kochi HQ", "floor": "2nd floor", "capacity": 4, "equipment": ["screen", "video"], "source": "local", "checkInMin": 1})
ok(s == 200 and local["state"] == "free", "added a room on the Wall Pro calendar", str(local))
s, err = req("POST", "/api/spaces", {"name": "Bad", "source": "ms365", "mailbox": "not-an-address"})
ok(s == 400, "a Microsoft 365 room without a mailbox address is refused")
req("GET", "/add?subject=Design%20review&from=-5&to=40&mailbox=training@contoso.com", base=A.mock)
s, ms = req("POST", "/api/spaces", {"name": "Training room", "site": "Kochi HQ", "floor": "3rd floor", "capacity": 20, "source": "ms365", "mailbox": "training@contoso.com", "equipment": ["projector"]})
ok(s == 200 and ms["state"] == "busy" and ms["now"]["title"] == "Design review", "Microsoft 365 room shows its meeting from its own mailbox", str(ms.get("now")))
s, ics = req("POST", "/api/spaces", {"name": "Boardroom B", "site": "Dubai", "source": "ics", "ics": A.mock + "/room.ics"})
ok(s == 200 and ics.get("error") is None, "published calendar (ICS) room reads its calendar", str(ics.get("error")))
s, bad = req("POST", "/api/spaces", {"name": "Ghost room", "source": "ms365", "mailbox": "nobody@contoso.com"})
s2, t = req("POST", f"/api/spaces/{bad['id']}/test")
ok(s2 == 200 and not t["ok"] and "mailbox" in (t["error"] or ""), "an unknown mailbox gives a plain error", str(t))
req("DELETE", f"/api/spaces/{bad['id']}")

# ---- pairing a door panel the way the app does ----
def pair(space_id, name):
    s, p = req("POST", "/panel/pair", admin=False); assert s == 200, p
    s, r = req("POST", "/api/panels", {"code": p["code"], "name": name, "mode": "door", "space": space_id}); assert s == 200, r
    s, q = req("GET", "/panel/pair/" + p["id"], admin=False); assert q["state"] == "paired", q
    return q["key"]
k1 = pair(local["id"], "Huddle 1 door"); k2 = pair(ms["id"], "Training door"); k3 = pair(ics["id"], "Boardroom B door")
ok(all([k1, k2, k3]), "three door panels paired by code")

s, d = req("POST", "/api/door/hello", {"app": "1.9.0 (1)", "device": "Philips 10BDL5051T", "os": "Android 13", "led": "philips"}, key=k1)
ok(s == 200 and d["ledDriver"] == "auto", "panel reports its app, device and LED bar")
s, st = req("GET", "/api/door", key=k1)
ok(s == 200 and st["room"]["name"] == "Huddle 1" and st["state"] == "free" and st["room"]["capacity"] == 4, "door state: room, seats, free")
ok(st["lengths"] == [15, 30, 60] and st["booking"]["canBook"], "door offers 15, 30 and 60 minutes")

# ---- book, extend, end at the door ----
s, st = req("POST", "/api/door/book", {"minutes": 30}, key=k1)
ok(s == 200 and st["state"] == "busy" and st["booking"].get("now") is not None, "booked now from the door: room in use")
end1 = st["booking"]["now"]["end"]
s, st = req("POST", "/api/door/extend", {"minutes": 15}, key=k1)
ok(s == 200 and st["booking"]["now"]["end"] > end1, "extended by 15 minutes")
s, e = req("POST", "/api/door/book", {"minutes": 30}, key=k1)
ok(s == 400, "a second booking while in use is refused", str(e))
s, st = req("POST", "/api/door/end", key=k1)
ok(s == 200 and st["state"] == "free", "ended from the door: free again")

# ---- Microsoft 365 room: extend writes back to its mailbox ----
s, st = req("POST", "/api/door/extend", {"minutes": 15}, key=k2)
ok(s == 200 and st["state"] in ("busy", "checkin"), "Microsoft 365 meeting extended from the door")
s, mock = req("GET", "/state", base=A.mock)
evs = list(mock["_others"]["training@contoso.com"].values())
ok(any(e["subject"] == "Design review" for e in evs), "the meeting is in the room's own mailbox (not the boardroom's)")
s, st = req("POST", "/api/door/end", key=k2)
s, mock = req("GET", "/state", base=A.mock)
import datetime as _dt
dr = [e for e in mock["_others"]["training@contoso.com"].values() if e["subject"] == "Design review"][0]
ok(s == 200 and (dr["cancelled"] or _dt.datetime.fromisoformat(dr["end"]) <= _dt.datetime.now(_dt.timezone.utc) + _dt.timedelta(minutes=1)), "ended early in Microsoft 365", str(dr))

# ---- read-only ICS room ----
s, st = req("GET", "/api/door", key=k3)
ok(s == 200 and not st["booking"]["canBook"] and st["booking"]["writable"] is False, "a published calendar room shows meetings but cannot be booked")

# ---- no-show release: a booking that nobody checks in to within a minute ----
s, _ = req("PUT", f"/api/spaces/{ms['id']}", {"checkInMin": 1})
ok(s == 200, "check-in required within 1 minute")
# A meeting that started before check-in was switched on is never released; add one starting now.
req("GET", "/add?subject=No-show%20meeting&from=0.1&to=30&mailbox=training@contoso.com", base=A.mock)
released = False
for i in range(14):
    time.sleep(10)
    s, mock = req("GET", "/state", base=A.mock)
    e = [e for e in mock["_others"]["training@contoso.com"].values() if e["subject"] == "No-show meeting"][0]
    if e["declined"] or e["cancelled"]: released = True; break
ok(released, "nobody checked in: the room declined the meeting and is free again")

# ---- check-in keeps a booking ----
req("GET", "/add?subject=Real%20meeting&from=0.1&to=30&mailbox=training@contoso.com", base=A.mock)
time.sleep(20)
s, st = req("GET", "/api/door", key=k2)
s, st = req("POST", "/api/door/checkin", key=k2)
ok(s == 200, "checked in at the door", str(st))
time.sleep(75)
s, mock = req("GET", "/state", base=A.mock)
e = [e for e in mock["_others"]["training@contoso.com"].values() if e["subject"] == "Real meeting"][0]
ok(not e["declined"] and not e["cancelled"], "a checked-in meeting is kept")

# ---- a door panel reaches only its own room ----
s, _ = req("GET", "/api/state", key=k1)
s2, _ = req("POST", "/api/room/start", {}, key=k1)
s3, _ = req("GET", "/api/spaces", key=k1)
ok(s in (401, 403) and s2 in (401, 403) and s3 in (401, 403), f"a door panel cannot reach walls, the meeting room or settings ({s}, {s2}, {s3})")
s, _ = req("GET", "/api/door", key="not-a-key")
ok(s == 401, "an unknown key is refused")

# ---- console list and removal ----
s, lst = req("GET", "/api/spaces")
ok(s == 200 and len(lst["spaces"]) == 3 and sum(len(x["panels"]) for x in lst["spaces"]) == 3, "console lists 3 rooms and 3 door panels")
hp = [x for x in lst["spaces"] if x["name"] == "Huddle 1"][0]["panels"][0]
ok(hp["online"] and hp["device"] == "Philips 10BDL5051T", "console shows the panel online with its device")
s, _ = req("DELETE", f"/api/spaces/{ics['id']}")
s, st = req("GET", "/api/door", key=k3)
ok(s == 401, "removing a room unpairs its door panel")
s, page = req("GET", "/door", admin=False)
ok(s == 200 and "RoomBook" in page, "the door page is served at /door")
print(f"All RoomBook checks passed ({n})")
