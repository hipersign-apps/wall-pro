#!/usr/bin/env python3
"""Hipersign Wall Pro update packages (.wpu) and install manifests.

A .wpu is a zip:
  manifest.json   product, version, built, files [{path, sha256, size}] with paths as installed under the
                  Wall Pro folder (server/..., engine/..., console/...)
  manifest.sig    base64 ECDSA P-256 / SHA-256 signature of manifest.json's bytes, raw r||s (as the licence keys)
  files/<path>    the files

The Wall Pro helper service checks the signature with Hipersign's public update key, and every file against the
manifest, before it installs anything. Build:

  python make-update.py --dist dist --version 0.9.82 --out HipersignWallPro-0.9.82.wpu --key hipersign-update-private.pem
  python make-update.py --dist dist --version 0.9.82 --manifest-only   # writes dist/manifest.json (+ .sig with --key)
  python make-update.py --sign HipersignWallPro-0.9.82.wpu --key hipersign-update-private.pem   # sign a built package

1.6 AI pack (.wpa): the meeting-room AI's programs (whisper/, llama/, samples/), installed from the Meeting room
page into the data folder. Same format, product "Hipersign Wall Pro AI", every file of the folder:

  python make-update.py --ai-pack ai-runtime --version 1.6.0 --out HipersignWallPro-AI-1.6.0.wpa --key hipersign-update-private.pem

22 Dec 2026 support-files pack (.wsf): the installers of the software a V-Server needs besides Wall Pro (Microsoft
C++ runtime, GStreamer, WebView2, LibreOffice...), for sites without internet. Loaded on System -> Support; the helper
service runs a file from it only when the signature and the file's SHA-256 match. Same format, product
"Hipersign Support Files", every file of the folder:

  python make-update.py --support-pack support-files --version 2026.12.22 --out HipersignSupportFiles-2026.12.22.wsf --key hipersign-update-private.pem

Never put the private key in the repository or on a customer PC.
"""
import argparse, base64, datetime, hashlib, io, json, os, sys, zipfile

# build folder -> installed folder (as installer/WallPro.iss lays it out)
LAYOUT = [("server", "server"), ("engine", "engine"), ("console", "console"), ("airplay", "airplay"),
          ("android", "android"), ("connect-setup", "connect"), ("operator", "operator"),
          ("signplayer-setup", "connect")]   # with Room Connect: servers before 0.9.199 accept only their known folders
SINGLE = [("THIRD-PARTY-NOTICES.md", "THIRD-PARTY-NOTICES.md")]


def sha256(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def collect(dist):
    out = []
    for src, dst in LAYOUT:
        root = os.path.join(dist, src)
        if not os.path.isdir(root):
            continue
        for dp, dns, fns in os.walk(root):
            dns[:] = [d for d in dns if d != "__pycache__"]   # Python caches are never part of an installation
            for fn in sorted(fns):
                full = os.path.join(dp, fn)
                rel = os.path.relpath(full, root).replace(os.sep, "/")
                out.append((full, f"{dst}/{rel}"))
    for src, dst in SINGLE:
        if os.path.isfile(os.path.join(dist, src)):
            out.append((os.path.join(dist, src), dst))
    return sorted(out, key=lambda x: x[1])


def sign(data, keyfile):
    from cryptography.hazmat.primitives import hashes, serialization
    from cryptography.hazmat.primitives.asymmetric import ec
    from cryptography.hazmat.primitives.asymmetric.utils import decode_dss_signature
    key = serialization.load_pem_private_key(open(keyfile, "rb").read(), None)
    r, s = decode_dss_signature(key.sign(data, ec.ECDSA(hashes.SHA256())))
    return base64.b64encode(r.to_bytes(32, "big") + s.to_bytes(32, "big")).decode()


def manifest_bytes(files, version, product="Hipersign Wall Pro"):
    m = {"product": product, "version": version,
         "built": datetime.datetime.now(datetime.timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ"),
         "files": [{"path": p, "sha256": sha256(f), "size": os.path.getsize(f)} for f, p in files]}
    return json.dumps(m, indent=1).encode()


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--dist"); ap.add_argument("--version"); ap.add_argument("--out"); ap.add_argument("--key")
    ap.add_argument("--manifest-only", action="store_true"); ap.add_argument("--sign", metavar="PACKAGE")
    ap.add_argument("--security", action="store_true", help="mark the package as a security update: it installs even when the customer's support plan has ended")
    ap.add_argument("--ai-pack", metavar="DIR", help="make an AI pack (.wpa) of every file in DIR")
    ap.add_argument("--support-pack", metavar="DIR", help="make a support-files pack (.wsf) of every file in DIR")
    a = ap.parse_args()

    if a.support_pack:
        if not a.version: sys.exit("--support-pack needs --version")
        files = []
        for dp, dns, fns in os.walk(a.support_pack):
            for fn in sorted(fns):
                full = os.path.join(dp, fn)
                files.append((full, os.path.relpath(full, a.support_pack).replace(os.sep, "/")))
        files.sort(key=lambda x: x[1])
        if not files: sys.exit("the support-files folder is empty")
        mb = manifest_bytes(files, a.version, "Hipersign Support Files")
        out = a.out or f"HipersignSupportFiles-{a.version}.wsf"
        with zipfile.ZipFile(out, "w", zipfile.ZIP_STORED) as z:   # installers are compressed already
            z.writestr("manifest.json", mb)
            if a.key: z.writestr("manifest.sig", sign(mb, a.key))
            for f, p in files: z.write(f, "files/" + p)
        print(f"{out}: {len(files)} files, {os.path.getsize(out) // 1048576} MB, version {a.version}{', signed' if a.key else ', NOT signed'}")
        return

    if a.ai_pack:
        if not a.version: sys.exit("--ai-pack needs --version")
        files = []
        for dp, dns, fns in os.walk(a.ai_pack):
            for fn in sorted(fns):
                full = os.path.join(dp, fn)
                files.append((full, os.path.relpath(full, a.ai_pack).replace(os.sep, "/")))
        files.sort(key=lambda x: x[1])
        if not any(p.startswith("whisper/") for _, p in files) or not any(p.startswith("llama/") for _, p in files):
            sys.exit("an AI pack needs whisper/ and llama/ folders")
        mb = manifest_bytes(files, a.version, "Hipersign Wall Pro AI")
        out = a.out or f"HipersignWallPro-AI-{a.version}.wpa"
        with zipfile.ZipFile(out, "w", zipfile.ZIP_DEFLATED, compresslevel=6) as z:
            z.writestr("manifest.json", mb)
            if a.key: z.writestr("manifest.sig", sign(mb, a.key))
            for f, p in files: z.write(f, "files/" + p)
        print(f"{out}: {len(files)} files, {os.path.getsize(out) // 1048576} MB, version {a.version}{', signed' if a.key else ', NOT signed'}")
        return

    if a.sign:
        if not a.key: sys.exit("--sign needs --key")
        with zipfile.ZipFile(a.sign) as z:
            items = {n: z.read(n) for n in z.namelist() if n != "manifest.sig"}
        if a.security:   # 15 Dec 2026: security updates install without a support plan
            m = json.loads(items["manifest.json"]); m["security"] = True; items["manifest.json"] = json.dumps(m, indent=1).encode()
        sig = sign(items["manifest.json"], a.key)
        tmp = a.sign + ".tmp"
        with zipfile.ZipFile(tmp, "w", zipfile.ZIP_DEFLATED) as z:
            z.writestr("manifest.json", items.pop("manifest.json")); z.writestr("manifest.sig", sig)
            for n, b in items.items(): z.writestr(n, b)
        os.replace(tmp, a.sign)
        print("signed", a.sign + (" (security update)" if a.security else "")); return

    if not a.dist or not a.version: sys.exit("--dist and --version are needed")
    files = collect(a.dist)
    if not files: sys.exit("nothing to package in " + a.dist)
    mb = manifest_bytes(files, a.version)
    if a.manifest_only:
        open(os.path.join(a.dist, "manifest.json"), "wb").write(mb)
        if a.key: open(os.path.join(a.dist, "manifest.sig"), "w").write(sign(mb, a.key))
        print(f"manifest for {len(files)} files, version {a.version}{', signed' if a.key else ''}"); return
    out = a.out or f"HipersignWallPro-{a.version}.wpu"
    with zipfile.ZipFile(out, "w", zipfile.ZIP_DEFLATED, compresslevel=6) as z:
        z.writestr("manifest.json", mb)
        if a.key: z.writestr("manifest.sig", sign(mb, a.key))
        for f, p in files: z.write(f, "files/" + p)
    print(f"{out}: {len(files)} files, {os.path.getsize(out) // 1048576} MB, version {a.version}{', signed' if a.key else ', NOT signed'}")


if __name__ == "__main__":
    main()
