#!/usr/bin/env python3
"""Pretend Microsoft 365 (Graph), Google Calendar and a published ICS calendar, for testing Wall Pro room booking.

  python calendar-mock.py [--port 8098]

Point Wall Pro at it with environment variables:
  WALLPRO_MSLOGIN_URL=http://127.0.0.1:8098/ms   WALLPRO_GRAPH_URL=http://127.0.0.1:8098/graph
  WALLPRO_GOOGLE_URL=http://127.0.0.1:8098/google WALLPRO_GOOGLE_TOKEN_URL=http://127.0.0.1:8098/google/token
Microsoft 365: any tenant, client secret "s3cret", mailbox boardroom@contoso.com.
Google: any service account key, calendar ID boardroom@group.calendar.google.com.
ICS: http://127.0.0.1:8098/room.ics.  GET /state shows every event; POST /reset reseeds.
"""
import argparse, base64, datetime as dt, json, re, uuid
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from urllib.parse import urlparse, parse_qs, unquote

ap = argparse.ArgumentParser(); ap.add_argument("--port", type=int, default=8098); A = ap.parse_args()
UTC = dt.timezone.utc
MAILBOX, GCAL = "boardroom@contoso.com", "boardroom@group.calendar.google.com"
events = {}   # id -> dict(subject, start, end, organizer, email, private, cancelled, declined)
others = {}   # 1.9 RoomBook: more room mailboxes (any name@contoso.com except nobody@), each its own calendar, empty at first
calls = []

def now(): return dt.datetime.now(UTC).replace(second=0, microsecond=0)
def seed():
    events.clear(); n = now()
    def add(subj, a, b, org="Priya Nair", email="priya@contoso.com", private=False):
        i = uuid.uuid4().hex[:12]; events[i] = dict(subject=subj, start=n + dt.timedelta(minutes=a), end=n + dt.timedelta(minutes=b), organizer=org, email=email, private=private, cancelled=False, declined=False)
    add("Weekly sales review", -20, 25)
    add("Product demo for Gulf Trading", 60, 90, "Arun Menon", "arun@contoso.com")
    add("HR one-to-one", 120, 150, "Sara Ali", "sara@contoso.com", private=True)
    add("Board meeting", 200, 260, "Mohammed Faheem", "faheem@contoso.com")
seed()

def iso(t): return t.strftime("%Y-%m-%dT%H:%M:%S.0000000")
def parse_t(s):
    s = s.rstrip("Z")
    for f in ("%Y-%m-%dT%H:%M:%S.%f", "%Y-%m-%dT%H:%M:%S"):
        try: return dt.datetime.strptime(s[:26], f).replace(tzinfo=UTC)
        except ValueError: pass
    return dt.datetime.fromisoformat(s).astimezone(UTC)

class H(BaseHTTPRequestHandler):
    def log_message(self, *a): pass
    def send(self, code, obj=None, ctype="application/json"):
        body = b"" if obj is None else (obj.encode() if isinstance(obj, str) else json.dumps(obj).encode())
        self.send_response(code); self.send_header("Content-Type", ctype); self.send_header("Content-Length", str(len(body))); self.end_headers(); self.wfile.write(body)
    def body(self):
        n = int(self.headers.get("Content-Length") or 0); raw = self.rfile.read(n).decode() if n else ""
        if "json" in (self.headers.get("Content-Type") or ""): return json.loads(raw or "{}")
        return {k: v[0] for k, v in parse_qs(raw).items()}
    def auth(self, tok):
        if self.headers.get("Authorization") != "Bearer " + tok: self.send(401, {"error": {"code": "InvalidAuthenticationToken", "message": "Access token is empty."}}); return False
        return True
    def route(self, method):
        u = urlparse(self.path); p = unquote(u.path); q = parse_qs(u.query); calls.append(f"{method} {p}")
        if p == "/state": return self.send(200, {k: {**v, "start": v["start"].isoformat(), "end": v["end"].isoformat()} for k, v in events.items()} | {"_calls": calls[-30:], "_others": {mb: {k: {**v, "start": v["start"].isoformat(), "end": v["end"].isoformat()} for k, v in e.items()} for mb, e in others.items()}})
        if p == "/reset": seed(); others.clear(); return self.send(200, {"ok": True})
        if p == "/add":   # /add?subject=X&from=<minutes from now>&to=<minutes>[&mailbox=room@contoso.com]
            i = uuid.uuid4().hex[:12]; n = now()
            mb = q.get("mailbox", [MAILBOX])[0].lower()
            (events if mb == MAILBOX else others.setdefault(mb, {}))[i] = dict(subject=q["subject"][0], start=n + dt.timedelta(minutes=float(q["from"][0])), end=n + dt.timedelta(minutes=float(q["to"][0])), organizer="Test", email="test@contoso.com", private=False, cancelled=False, declined=False)
            return self.send(200, {"id": i})
        if p == "/clear": events.clear(); others.clear(); return self.send(200, {"ok": True})
        # ---- Microsoft identity platform + Graph ----
        if re.fullmatch(r"/ms/[^/]+/oauth2/v2.0/token", p) and method == "POST":
            b = self.body()
            if b.get("client_secret") != "s3cret": return self.send(401, {"error": "invalid_client", "error_description": "AADSTS7000215: Invalid client secret provided."})
            return self.send(200, {"access_token": "ms-token", "expires_in": 3599, "token_type": "Bearer"})
        m = re.fullmatch(r"/graph/v1.0/users/([^/]+)/(calendarView|events)(?:/([^/]+))?(?:/(decline))?", p)
        if m:
            if not self.auth("ms-token"): return
            mbx = m.group(1).lower()
            if mbx != MAILBOX and (not mbx.endswith("@contoso.com") or mbx.startswith("nobody@")): return self.send(404, {"error": {"code": "ErrorInvalidUser", "message": "The requested user is invalid."}})
            ev = events if mbx == MAILBOX else others.setdefault(mbx, {})
            if m.group(2) == "calendarView":
                a, b = parse_t(q["startDateTime"][0]), parse_t(q["endDateTime"][0])
                val = [dict(id=i, subject=e["subject"], isCancelled=False, showAs="busy", sensitivity="private" if e["private"] else "normal",
                            organizer={"emailAddress": {"name": e["organizer"], "address": e["email"]}},
                            start={"dateTime": iso(e["start"]), "timeZone": "UTC"}, end={"dateTime": iso(e["end"]), "timeZone": "UTC"})
                       for i, e in sorted(ev.items(), key=lambda x: x[1]["start"]) if not e["cancelled"] and not e["declined"] and e["end"] > a and e["start"] < b]
                return self.send(200, {"value": val})
            eid = m.group(3)
            if method == "POST" and not eid:
                b = self.body(); i = uuid.uuid4().hex[:12]
                ev[i] = dict(subject=b["subject"], start=parse_t(b["start"]["dateTime"]), end=parse_t(b["end"]["dateTime"]), organizer="Boardroom", email=mbx, private=False, cancelled=False, declined=False)
                return self.send(201, {"id": i})
            if eid not in ev: return self.send(404, {"error": {"code": "ErrorItemNotFound", "message": "The specified object was not found in the store."}})
            if method == "PATCH":
                b = self.body()
                if "end" in b: ev[eid]["end"] = parse_t(b["end"]["dateTime"])
                return self.send(200, {"id": eid})
            if method == "DELETE": ev[eid]["cancelled"] = True; return self.send(204)
            if method == "POST" and m.group(4): ev[eid]["declined"] = True; return self.send(202)
        # ---- Google ----
        if p == "/google/token" and method == "POST":
            b = self.body()
            try: claims = json.loads(base64.urlsafe_b64decode(b["assertion"].split(".")[1] + "=="))
            except Exception: return self.send(400, {"error": "invalid_grant", "error_description": "Bad assertion"})
            if "calendar" not in claims.get("scope", ""): return self.send(400, {"error": "invalid_scope"})
            return self.send(200, {"access_token": "g-token", "expires_in": 3599, "token_type": "Bearer"})
        m = re.fullmatch(r"/google/calendar/v3/calendars/([^/]+)/events(?:/([^/]+))?", p)
        if m:
            if not self.auth("g-token"): return
            if m.group(1) != GCAL: return self.send(404, {"error": {"code": 404, "message": "Not Found"}})
            eid = m.group(2)
            def g(i, e): return dict(id=i, status="confirmed", summary=e["subject"], visibility="private" if e["private"] else "default", organizer={"email": e["email"], "displayName": e["organizer"]},
                                     start={"dateTime": e["start"].isoformat().replace("+00:00", "Z")}, end={"dateTime": e["end"].isoformat().replace("+00:00", "Z")})
            if method == "GET" and not eid:
                a, b = parse_t(q["timeMin"][0]), parse_t(q["timeMax"][0])
                return self.send(200, {"items": [g(i, e) for i, e in sorted(events.items(), key=lambda x: x[1]["start"]) if not e["cancelled"] and not e["declined"] and e["end"] > a and e["start"] < b]})
            if method == "POST":
                b = self.body(); i = uuid.uuid4().hex[:12]
                events[i] = dict(subject=b["summary"], start=parse_t(b["start"]["dateTime"]), end=parse_t(b["end"]["dateTime"]), organizer="Boardroom", email=GCAL, private=False, cancelled=False, declined=False)
                return self.send(200, g(i, events[i]))
            if eid not in events: return self.send(404, {"error": {"code": 404, "message": "Not Found"}})
            if method == "PATCH":
                b = self.body()
                if "end" in b: events[eid]["end"] = parse_t(b["end"]["dateTime"])
                return self.send(200, g(eid, events[eid]))
            if method == "DELETE": events[eid]["cancelled"] = True; return self.send(204)
        # ---- published ICS ----
        if p == "/room.ics":
            n = now(); f = lambda t: t.strftime("%Y%m%dT%H%M%SZ")
            out = ["BEGIN:VCALENDAR", "VERSION:2.0", "PRODID:-//Mock//Calendar//EN"]
            for i, e in events.items():
                if e["cancelled"] or e["declined"]: continue
                out += ["BEGIN:VEVENT", f"UID:{i}", f"DTSTART:{f(e['start'])}", f"DTEND:{f(e['end'])}", f"SUMMARY:{e['subject']}", f"ORGANIZER;CN={e['organizer']}:mailto:{e['email']}",
                        "CLASS:PRIVATE" if e["private"] else "CLASS:PUBLIC", "BEGIN:VALARM", "TRIGGER:-PT15M", "ACTION:DISPLAY", "END:VALARM", "END:VEVENT"]
            # a daily stand-up started last week at 09:30 local, 15 minutes, skipping weekends
            st = (n - dt.timedelta(days=7)).astimezone().replace(hour=9, minute=30, second=0, microsecond=0)
            out += ["BEGIN:VEVENT", "UID:standup", f"DTSTART:{f(st.astimezone(UTC))}", "DURATION:PT15M", "RRULE:FREQ=WEEKLY;BYDAY=MO,TU,WE,TH,FR", "SUMMARY:Daily stand-up", "END:VEVENT",
                    "BEGIN:VEVENT", "UID:holiday", "DTSTART;VALUE=DATE:" + n.strftime("%Y%m%d"), "SUMMARY:All-day thing (ignored)", "END:VEVENT", "END:VCALENDAR"]
            return self.send(200, "\r\n".join(out) + "\r\n", "text/calendar")
        self.send(404, {"error": {"code": "NotFound", "message": p}})
    def do_GET(self): self.route("GET")
    def do_POST(self): self.route("POST")
    def do_PATCH(self): self.route("PATCH")
    def do_DELETE(self): self.route("DELETE")

print(f"calendar mock on http://127.0.0.1:{A.port}")
ThreadingHTTPServer(("127.0.0.1", A.port), H).serve_forever()
