#!/usr/bin/env python3
"""Hipersign Wall Pro licence keys. For Hipersign staff only: it needs Hipersign's private licence key.

Make a key for one customer PC:
  python make-licence.py --key hipersign-licence-private.pem --customer "Acme Control Room" \
      --machine ABCDE-FGHIJ-KLMNO-PQRST --edition controller --tier pro --displays 16
  add --expires 2027-12-31 for a time-limited licence; leave it out for a permanent one.
  add --ai 2027-12-31 for the yearly meeting-room AI add-on (its last day).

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

def b64u(b): return base64.urlsafe_b64encode(b).decode().rstrip("=")
def unb64u(s): return base64.urlsafe_b64decode(s + "=" * (-len(s) % 4))

def make(a):
    with open(a.key, "rb") as f:
        priv = serialization.load_pem_private_key(f.read(), password=None)
    machine = a.machine.strip().upper()
    if machine != "*" and not re.fullmatch(r"[A-Z0-9]{5}(-[A-Z0-9]{5}){3}", machine):
        sys.exit("The Machine ID looks like ABCDE-FGHIJ-KLMNO-PQRST (or * for any PC).")
    if a.expires: datetime.date.fromisoformat(a.expires)
    if a.ai: datetime.date.fromisoformat(a.ai)
    body = {"id": "L-" + uuid.uuid4().hex[:10].upper(), "customer": a.customer, "edition": a.edition, "tier": a.tier,
            "displays": a.displays, "expires": a.expires, "machine": machine,
            "issued": datetime.date.today().isoformat()}
    if a.brand: body["brand"] = a.brand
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
ap.add_argument("--displays", type=int, default=0, help="most displays allowed (0 = any)")
ap.add_argument("--expires", help="last day, yyyy-mm-dd (leave out for permanent)")
ap.add_argument("--ai", help="last day of the yearly meeting-room AI add-on, yyyy-mm-dd")
ap.add_argument("--doors", type=int, default=0, help="RoomBook door panels for other rooms (1.9)")
ap.add_argument("--check", metavar="KEY", help="check a key instead of making one")
a = ap.parse_args()
if a.check: check(a.check)
elif a.key and a.customer and a.machine: make(a)
else: ap.error("give --key, --customer and --machine (or --check KEY)")
