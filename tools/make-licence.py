#!/usr/bin/env python3
"""Hipersign Wall Pro licence keys. For Hipersign staff only: it needs Hipersign's private licence key.

Make a key for one customer PC:
  python make-licence.py --key hipersign-licence-private.pem --customer "Acme Control Room" \
      --machine ABCDE-FGHIJ-KLMNO-PQRST --edition controller --tier pro --displays 16
  add --expires 2027-12-31 for a time-limited licence; leave it out for a permanent one.
  add --ai 2027-12-31 for the yearly meeting-room AI add-on (its last day).

Licence key v2 (10 Dec 2026): one key for every Hipersign product the customer bought, one --product each:
  python make-licence.py --key hipersign-licence-private.pem --customer "Acme" --machine ABCDE-FGHIJ-KLMNO-PQRST \
      --product videowall:pro:16:2027-12-31:ai=2027-12-31 --product booking:pro:20
  PRODUCT:TIER:QTY[:LAST-DAY][:ai=LAST-DAY][:sup=LAST-DAY][:ops=N][:nodes=N][:share]
    videowall  standard|pro             QTY = displays (0 = any). Paid add-ons (none included in Standard or Pro):
                                        ops = operator PCs, nodes = display nodes (-1 = any), share = wireless share
    rooms      standard|pro             QTY = rooms
    booking    standard|pro|workplace   QTY = door panels
    signage    standard|pro|enterprise  QTY = players   ("pro" is shown as Plus)
    queue      standard|pro             QTY = counters open at the same time
  The old fields (edition, tier, displays, expires, ai, doors) are filled in from the products for older controllers.

A 90-day trial key of one product for a site without internet (normally the licence server gives these):
  python make-licence.py --key ... --machine ABCDE-FGHIJ-KLMNO-PQRST --trial rooms [--days 90]

Check a key:
  python make-licence.py --check "HWP1...."

Needs: pip install cryptography
The customer's Machine ID is on the System page of their console (System > Licence).
Keep the private key file off customer PCs and out of the code repository.
"""
import argparse, base64, datetime, json, re, sys, uuid

from cryptography.hazmat.primitives import hashes, serialization
from cryptography.hazmat.primitives.asymmetric import ec
from cryptography.hazmat.primitives.asymmetric.utils import decode_dss_signature, encode_dss_signature

PUBLIC = "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEbumdbFWVDwYj3qY1u//BIDRKojx2uebkhNlxQ7XIByo17P6aqz5fTNQ5BYUv3EZETqFw3lyTnfv+nRxp/B9Vnw=="

TIERS = {"videowall": ["standard", "pro"], "rooms": ["standard", "pro"], "booking": ["standard", "pro", "workplace"], "signage": ["standard", "pro", "enterprise"], "queue": ["standard", "pro"], "wayfinding": ["standard", "pro", "enterprise"], "network": ["standard", "pro", "enterprise"]}

def b64u(b): return base64.urlsafe_b64encode(b).decode().rstrip("=")
def unb64u(s): return base64.urlsafe_b64decode(s + "=" * (-len(s) % 4))

def make(a):
    with open(a.key, "rb") as f:
        priv = serialization.load_pem_private_key(f.read(), password=None)
    machine = a.machine.strip().upper()
    if machine != "*" and not re.fullmatch(r"[A-Z0-9]{5}(-[A-Z0-9]{5}){3}", machine):
        sys.exit("The Machine ID looks like ABCDE-FGHIJ-KLMNO-PQRST (or * for any PC).")
    if a.trial:
        until = (datetime.date.today() + datetime.timedelta(days=a.days - 1)).isoformat()
        tier = {"booking": "workplace"}.get(a.trial, "pro")
        a.product = [f"{a.trial}:{tier}:0:{until}" + (f":ai={until}" if a.trial in ("videowall", "rooms") else "") + f":sup={until}"]
        a.customer = a.customer or "Trial"
    lines = {}
    for spec in a.product or []:
        parts = spec.split(":")
        if len(parts) < 3: sys.exit(f"--product {spec}: use PRODUCT:TIER:QTY[:LAST-DAY][:ai=LAST-DAY]")
        p, tier, qty = parts[0], parts[1], int(parts[2])
        if p not in TIERS or tier not in TIERS[p]: sys.exit(f"--product {spec}: {p} takes tier {' or '.join(TIERS.get(p, []))}")
        line = {"tier": tier, "qty": qty}
        for extra in parts[3:]:
            if extra.startswith("ai="): datetime.date.fromisoformat(extra[3:]); line["ai"] = extra[3:]
            elif extra.startswith("sup="): datetime.date.fromisoformat(extra[4:]); line["sup"] = extra[4:]
            elif extra.startswith("ops=") or extra.startswith("nodes="):
                if p != "videowall": sys.exit("ops= and nodes= go on the videowall line.")
                k, v = extra.split("=", 1); line[k] = int(v)
            elif extra == "share":
                if p != "videowall": sys.exit("share goes on the videowall line (Meeting Rooms includes it).")
                line["share"] = True
            elif extra == "all" and p == "signage": line["ed"] = 0   # every feature in every edition, as sold before 31 Dec 2026
            elif extra: datetime.date.fromisoformat(extra); line["until"] = extra
        if "ai" in line and p not in ("videowall", "rooms"): sys.exit("Only videowall and rooms have the AI add-on.")
        # 15 Dec 2026: the support and updates plan included with a purchase: 1 year for Standard, Plus and Workplace, 3 years for
        # Enterprise, from today (sup=LAST-DAY sets it; renewals add a year at 15% of the licence price).
        if "sup" not in line and "until" in line: line["sup"] = line["until"]   # annual licence: support while renewed
        if "sup" not in line:
            t = datetime.date.today(); y = 3 if tier == "enterprise" else 1
            try: end = t.replace(year=t.year + y)
            except ValueError: end = t.replace(year=t.year + y, day=28)   # 29 Feb
            line["sup"] = (end - datetime.timedelta(days=1)).isoformat()
        if p == "signage" and "ed" not in line: line["ed"] = 1   # 31 Dec 2026: the Sign Pro edition split
        lines[p] = line
    if a.expires: datetime.date.fromisoformat(a.expires)
    if a.ai: datetime.date.fromisoformat(a.ai)
    body = {"id": "L-" + uuid.uuid4().hex[:10].upper(), "customer": a.customer, "edition": a.edition, "tier": a.tier,
            "displays": a.displays, "expires": a.expires, "machine": machine,
            "issued": datetime.date.today().isoformat(), "since": datetime.date.today().isoformat()}
    if lines:
        body["products"] = lines
        if a.trial: body["trial"] = 1
        wall, rooms, book = lines.get("videowall"), lines.get("rooms"), lines.get("booking")
        untils = [l.get("until") for l in lines.values()]
        body.update({"edition": "controller" if wall else "room", "tier": "standard" if (wall or rooms or {}).get("tier") == "standard" else "pro",
                     "displays": (wall or {}).get("qty", 0), "expires": None if None in untils else max(untils)})
        if book: body["doors"] = book["qty"]
        ais = [l["ai"] for l in (wall, rooms) if l and l.get("ai")]
        if ais: body["ai"] = max(ais)
    if a.brand: body["brand"] = a.brand
    if a.partner:
        n, ph, em = (a.partner.split("|") + ["", "", ""])[:3]
        body["partner"] = {k: v.strip() for k, v in (("name", n), ("phone", ph), ("email", em)) if v.strip()}
    if a.ai: body["ai"] = a.ai
    if a.doors: body["doors"] = a.doors
    data = json.dumps(body, separators=(",", ":")).encode()
    r, s = decode_dss_signature(priv.sign(data, ec.ECDSA(hashes.SHA256())))
    sig = r.to_bytes(32, "big") + s.to_bytes(32, "big")   # IEEE P1363, as .NET expects
    print("HWP1." + b64u(data) + "." + b64u(sig))
    print(json.dumps(body, indent=2), file=sys.stderr)

def check(text):
    pub = serialization.load_der_public_key(base64.b64decode(PUBLIC))
    p = re.sub(r"\s", "", text).split(".")
    if len(p) != 3 or p[0] != "HWP1": sys.exit("Not a Wall Pro licence key.")
    data, sig = unb64u(p[1]), unb64u(p[2])
    pub.verify(encode_dss_signature(int.from_bytes(sig[:32], "big"), int.from_bytes(sig[32:], "big")), data, ec.ECDSA(hashes.SHA256()))
    print("Valid:", json.dumps(json.loads(data), indent=2))

ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
ap.add_argument("--key", help="Hipersign's private licence key (PEM)")
ap.add_argument("--customer"); ap.add_argument("--machine", help="the customer's Machine ID, or * for any PC")
ap.add_argument("--edition", choices=["controller", "room"], default="controller")
ap.add_argument("--tier", choices=["standard", "pro"], default="pro",
                help="pro adds wall ownership, routing matrix, Operator app, central console and recording")
ap.add_argument("--brand", help="white-label partner id (its branding package is used on this PC)")
ap.add_argument("--partner", help='the partner who supplied it, "Name|phone|email" (shown on a locked product\'s page for renewal)')
ap.add_argument("--displays", type=int, default=0, help="most displays allowed (0 = any)")
ap.add_argument("--expires", help="last day, yyyy-mm-dd (leave out for permanent)")
ap.add_argument("--ai", help="last day of the yearly meeting-room AI add-on, yyyy-mm-dd")
ap.add_argument("--doors", type=int, default=0, help="RoomBook door panels for other rooms (1.9)")
ap.add_argument("--product", action="append", help="licence key v2: PRODUCT:TIER:QTY[:LAST-DAY][:ai=LAST-DAY], once per product")
ap.add_argument("--trial", choices=["videowall", "rooms", "booking", "signage", "queue", "wayfinding", "network"], help="make a trial key of one product")
ap.add_argument("--days", type=int, default=90, help="length of a --trial key (default 90)")
ap.add_argument("--check", metavar="KEY", help="check a key instead of making one")
a = ap.parse_args()
if a.check: check(a.check)
elif a.key and a.machine and (a.customer or a.trial): make(a)
else: ap.error("give --key, --customer and --machine (or --trial PRODUCT, or --check KEY)")
