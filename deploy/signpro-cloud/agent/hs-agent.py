#!/usr/bin/env python3
"""Hipersign cloud host agent (16 Dec 2026).

The only thing the Hipersign portal may ask the host to do. Runs as root (systemd: hs-agent.service), listens on a Unix
socket that only the portal container gets (/run/hipersign/agent.sock), and knows a short list of operations:
  list, create, suspend, resume, remove, call (GET/POST to a customer's /api/cloud/* only), host
Each request carries the agent token (/etc/hipersign/agent.token). Names, companies and time zones are checked here
again, whatever the portal sent. The portal never gets Docker or a shell.
Protocol: one JSON object per connection, newline-terminated; one JSON reply.
"""
import json, os, re, socket, subprocess, threading, urllib.request, hmac, time

HERE = os.path.dirname(os.path.abspath(__file__))
KIT = os.environ.get("HS_AGENT_KIT") or os.path.dirname(HERE)   # deploy/signpro-cloud (tests: another folder)
CUST_PORT = int(os.environ.get("HS_AGENT_CUST_PORT", "8080"))
SOCK = os.environ.get("HS_AGENT_SOCK", "/run/hipersign/agent.sock")
TOKEN_FILE = os.environ.get("HS_AGENT_TOKEN_FILE", "/etc/hipersign/agent.token")
NAME = re.compile(r"^[a-z0-9][a-z0-9-]{1,28}[a-z0-9]$")
RESERVED = {"www", "portal", "admin", "api", "mail", "licence", "license", "support", "status", "app", "demo-portal"}
LOCK = threading.Lock()

def token():
    with open(TOKEN_FILE) as f: return f.read().strip()

def envfile(name):
    p = os.path.join(KIT, "customers", name + ".env"); d = {}
    if not os.path.exists(p): return None
    for line in open(p):
        if "=" in line:
            k, v = line.rstrip("\n").split("=", 1); d[k] = v.strip('"')
    return d

def run(args, timeout=600):
    r = subprocess.run(args, cwd=KIT, capture_output=True, text=True, timeout=timeout, env=dict(os.environ, YES="1"))
    return r.returncode, (r.stdout + r.stderr)[-2000:]

def docker_json(args):
    r = subprocess.run(["docker"] + args, capture_output=True, text=True, timeout=60)
    return r.stdout

def customers():
    out = []; stats = {}
    for line in docker_json(["stats", "--no-stream", "--format", "{{json .}}"]).splitlines():
        try: j = json.loads(line); stats[j["Name"]] = j
        except Exception: pass
    for f in sorted(os.listdir(os.path.join(KIT, "customers"))):
        if not f.endswith(".env"): continue
        n = f[:-4]; e = envfile(n) or {}; c = "signpro-" + n
        st = docker_json(["inspect", "-f", "{{.State.Status}}", c]).strip() or "missing"
        s = stats.get(c, {})
        out.append({"name": n, "company": e.get("COMPANY", ""), "tz": e.get("CUST_TZ", ""), "created": e.get("CREATED", ""),
                    "image": e.get("CUST_IMAGE", ""), "state": st, "mem": s.get("MemUsage", "").split("/")[0].strip(), "cpu": s.get("CPUPerc", "")})
    return out

def host():
    m = open("/proc/meminfo").read()
    tot = int(re.search(r"MemTotal:\s+(\d+)", m).group(1)) // 1024; av = int(re.search(r"MemAvailable:\s+(\d+)", m).group(1)) // 1024
    st = os.statvfs("/"); disk_tot = st.f_blocks * st.f_frsize // 2**30; disk_free = st.f_bavail * st.f_frsize // 2**30
    env = {}
    for line in open(os.path.join(KIT, "host.env")):
        if "=" in line and not line.startswith("#"): k, v = line.rstrip("\n").split("=", 1); env[k] = v.strip('"')
    return {"memMb": tot, "memUsedMb": tot - av, "diskGb": disk_tot, "diskFreeGb": disk_free, "domain": env.get("CUSTOMER_DOMAIN", ""), "region": env.get("REGION", ""),
            "load": os.getloadavg()[0]}

def container_ip(name):
    return docker_json(["inspect", "-f", "{{.NetworkSettings.Networks.signpro.IPAddress}}", "signpro-" + name]).strip()

def call(name, method, path, body):
    if not path.startswith("/api/cloud/") or method not in ("GET", "POST"): return {"error": "not allowed"}
    e = envfile(name); ip = container_ip(name)
    if not e or not e.get("CLOUD_TOKEN") or not ip: return {"error": "customer not running"}
    req = urllib.request.Request(f"http://{ip}:{CUST_PORT}{path}", method=method, data=json.dumps(body or {}).encode() if method == "POST" else None,
                                 headers={"Authorization": "Bearer " + e["CLOUD_TOKEN"], "Content-Type": "application/json"})
    try:
        with urllib.request.urlopen(req, timeout=20) as r: return {"status": r.status, "body": json.loads(r.read() or b"null")}
    except urllib.error.HTTPError as x:
        try: b = json.loads(x.read() or b"null")
        except Exception: b = None
        return {"status": x.code, "body": b}
    except Exception as x: return {"error": str(x)[:200]}

def handle(req):
    if not hmac.compare_digest(str(req.get("token", "")), token()): return {"error": "denied"}
    op = req.get("op"); n = str(req.get("name", ""))
    if op == "list": return {"customers": customers(), "host": host()}
    if op == "host": return {"host": host()}
    if op in ("create", "suspend", "resume", "remove", "call"):
        if not NAME.match(n): return {"error": "Name: 3 to 30 of a-z, 0-9 and -, not starting or ending with -"}
    if op == "create":
        if n in RESERVED: return {"error": "That name is reserved."}
        company = str(req.get("company", "")).strip(); tz = str(req.get("tz", "Asia/Kolkata"))
        if not company or len(company) > 80 or any(ch in company for ch in '"\\$`\n'): return {"error": "Give the company name (no quotes)."}
        if not re.match(r"^[A-Za-z_]+(/[A-Za-z0-9_+-]+){0,2}$", tz) or not os.path.exists("/usr/share/zoneinfo/" + tz): return {"error": "Unknown time zone."}
        if envfile(n) is not None: return {"error": "That name is taken."}
        with LOCK: rc, out = run(["./new-customer.sh", n, company, tz])
        return {"ok": rc == 0, "log": out} if rc == 0 else {"error": out.strip().splitlines()[-1] if out.strip() else "failed"}
    if op in ("suspend", "resume"):
        if envfile(n) is None: return {"error": "No such customer."}
        with LOCK: rc, out = run(["./suspend-customer.sh", n] + (["resume"] if op == "resume" else []))
        return {"ok": rc == 0, "log": out}
    if op == "remove":
        if envfile(n) is None: return {"error": "No such customer."}
        if req.get("confirm") != n: return {"error": "Confirm with the customer's name."}
        with LOCK: rc, out = run(["./remove-customer.sh", n])
        return {"ok": rc == 0, "log": out}
    if op == "call": return call(n, str(req.get("method", "GET")), str(req.get("path", "")), req.get("body"))
    return {"error": "unknown operation"}

def serve(conn):
    try:
        conn.settimeout(30); data = b""
        while not data.endswith(b"\n") and len(data) < 65536:
            chunk = conn.recv(4096)
            if not chunk: break
            data += chunk
        try: reply = handle(json.loads(data or b"{}"))
        except Exception as x: reply = {"error": "bad request: " + str(x)[:120]}
        conn.sendall(json.dumps(reply).encode() + b"\n")
    finally: conn.close()

def main():
    os.makedirs(os.path.dirname(SOCK), exist_ok=True)
    if os.path.exists(SOCK): os.unlink(SOCK)
    s = socket.socket(socket.AF_UNIX, socket.SOCK_STREAM); s.bind(SOCK); os.chmod(SOCK, 0o660)
    try: os.chown(SOCK, 0, int(os.environ.get("HS_AGENT_GID", "1654")))   # the portal container's group
    except Exception: pass
    s.listen(16)
    while True:
        c, _ = s.accept(); threading.Thread(target=serve, args=(c,), daemon=True).start()

if __name__ == "__main__": main()
