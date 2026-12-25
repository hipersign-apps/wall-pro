#!/usr/bin/env python3
"""Hipersign Wall Pro white-label: makes a partner's branding package (.hwb). For Hipersign staff only (it needs
Hipersign's private licence key).

  python make-brand.py --key hipersign-licence-private.pem --id acme --product "Acme VisionWall" --company "Acme AV" \
      --accent "#e4572e" --logo acme-logo.png --email support@acme.example --phone "+971 4 000 0000" \
      --url https://acme.example --about "Acme VisionWall by Acme AV." --out acme.hwb

The partner installs the .hwb on each controller (System -> Branding). It is used only while that controller's licence
carries the same brand (make-licence.py --brand acme, or "Brand" on the licence server's order), or during the trial.
Optional app names: --app-share "Acme Share" --app-room-connect "Acme Room Connect" --app-operator "Acme Operator"
(only when the partner ships those apps under those names). The logo is a PNG, ideally square or wide, up to 512 px.
Needs: pip install cryptography
"""
import argparse, base64, hashlib, io, json, re, sys, zipfile

from cryptography.hazmat.primitives import hashes, serialization
from cryptography.hazmat.primitives.asymmetric import ec
from cryptography.hazmat.primitives.asymmetric.utils import decode_dss_signature

ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
ap.add_argument("--key", required=True); ap.add_argument("--id", required=True, help="short partner id, also put in its licences")
ap.add_argument("--product", required=True); ap.add_argument("--company"); ap.add_argument("--accent", help="#rrggbb")
ap.add_argument("--logo", help="PNG file"); ap.add_argument("--email"); ap.add_argument("--phone"); ap.add_argument("--url"); ap.add_argument("--about")
ap.add_argument("--app-share"); ap.add_argument("--app-room-connect"); ap.add_argument("--app-operator"); ap.add_argument("--app-room-camera"); ap.add_argument("--app-network", help="the partner's name for Net Pro")
ap.add_argument("--out", required=True)
a = ap.parse_args()
if not re.fullmatch(r"[a-z0-9][a-z0-9-]{1,30}", a.id): sys.exit("--id: 2-31 small letters, digits or -")
if a.accent and not re.fullmatch(r"#[0-9a-fA-F]{6}", a.accent): sys.exit("--accent: like #e4572e")
logo = open(a.logo, "rb").read() if a.logo else None
if logo and logo[:8] != b"\x89PNG\r\n\x1a\n": sys.exit("--logo must be a PNG file")
apps = {k: v for k, v in {"share": a.app_share, "roomConnect": a.app_room_connect, "operator": a.app_operator, "roomCamera": a.app_room_camera, "network": a.app_network}.items() if v}
body = {"id": a.id, "product": a.product, "company": a.company or a.product, "accent": a.accent, "supportEmail": a.email, "supportPhone": a.phone,
        "supportUrl": a.url, "about": a.about, "apps": apps, "logoSha256": hashlib.sha256(logo).hexdigest().upper() if logo else None}
data = json.dumps({k: v for k, v in body.items() if v not in (None, {}, "")}, ensure_ascii=False, indent=1).encode()
priv = serialization.load_pem_private_key(open(a.key, "rb").read(), password=None)
r, s = decode_dss_signature(priv.sign(data, ec.ECDSA(hashes.SHA256())))
sig = base64.b64encode(r.to_bytes(32, "big") + s.to_bytes(32, "big"))   # IEEE P1363, as .NET expects
with zipfile.ZipFile(a.out, "w", zipfile.ZIP_DEFLATED) as z:
    z.writestr("brand.json", data); z.writestr("brand.sig", sig)
    if logo: z.writestr("logo.png", logo)
print(f"Made {a.out} for {a.product} (brand id {a.id}). Licences for this partner need the same brand id.")
