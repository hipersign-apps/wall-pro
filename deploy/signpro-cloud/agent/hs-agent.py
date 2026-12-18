#!/usr/bin/env python3
"""Hipersign cloud host agent (16 Dec 2026).

The only thing the Hipersign portal may ask the host to do. Runs as root (systemd: hs-agent.service), listens on a Unix
socket that only the portal container gets (/run/hipersign/agent.sock), and knows a short list of operations:
  list, create, suspend, resume, remove, call (GET/POST to a customer's /api/cloud/* only), host
Each request carries the agent token (/etc/hipersign/agent.token). Names, companies and time zones are checked here
again, whatever the portal sent. The portal never gets Docker or a shell.
Protocol: one JSON object per connection, newline-terminated; one JSON reply.
"""
import json, os, re, socket, subprocess, threading, urllib.request, hmac, time, shutil, shlex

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
        out.append({"name": n, "company": e.get("COMPANY", ""), "tz": e.get("CUST_TZ", ""), "created": e.get("CREATED", ""), "plan": e.get("PLAN", "paid"), "asleep": st == "exited" and e.get("PLAN") == "free" and not e.get("SUSPENDED"),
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
    # 18 Dec 2026: the portal's "Upgrade the cloud" button. upgrade.sh restarts this agent and the portal, so it runs
    # as its own systemd unit (not a child of the agent); its output goes to a log the portal reads back.
    if op == "upgrade": return upgrade_start()
    if op == "upgrade-status": return upgrade_status()
    if op in ("create", "suspend", "resume", "remove", "call", "plan", "company"):
        if not NAME.match(n): return {"error": "Name: 3 to 30 of a-z, 0-9 and -, not starting or ending with -"}
    if op == "create":
        if n in RESERVED: return {"error": "That name is reserved."}
        company = str(req.get("company", "")).strip(); tz = str(req.get("tz", "Asia/Kolkata"))
        if not company or len(company) > 80 or any(ch in company for ch in '"\\$`\n'): return {"error": "Give the company name (no quotes)."}
        if not re.match(r"^[A-Za-z_]+(/[A-Za-z0-9_+-]+){0,2}$", tz) or not os.path.exists("/usr/share/zoneinfo/" + tz): return {"error": "Unknown time zone."}
        if envfile(n) is not None: return {"error": "That name is taken."}
        plan = "free" if req.get("plan") == "free" else "paid"
        with LOCK: rc, out = run(["./new-customer.sh", n, company, tz, plan])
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
    # 16 Dec 2026 (R1): a customer moves between the free plan and a paid one (the container is made again, data kept).
    # 18 Dec 2026: the company name shown in the portal can be corrected.
    if op == "company":
        f = os.path.join(KIT, "customers", n + ".env")
        if not os.path.isfile(f): return {"error": "No such customer."}
        company = str(req.get("company", "")).strip()
        if not (2 <= len(company) <= 80) or any(ch in company for ch in '"\\$`\n\r'): return {"error": "Company name: 2 to 80 characters, without quotes."}
        with LOCK:
            lines = [l for l in open(f).read().splitlines() if not l.startswith("COMPANY=")]
            open(f, "w").write("\n".join(['COMPANY="%s"' % company] + lines) + "\n")
        return {"ok": True}
    if op == "plan":
        if envfile(n) is None: return {"error": "No such customer."}
        plan = "free" if req.get("plan") == "free" else "paid"
        with LOCK: rc, out = run(["./set-plan.sh", n, plan])
        return {"ok": rc == 0, "log": out} if rc == 0 else {"error": out.strip().splitlines()[-1] if out.strip() else "failed"}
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

# ---------- 16 Dec 2026 (R1): free accounts sleep when nobody uses them, and wake on the next visit ----------
# Memory, not disk, is what a customer costs: each is its own container. A free customer's container is stopped after
# SLEEP_AFTER minutes with no screen and no person connected (its /api/cloud/status says how long), and Caddy sends the
# next visit to the wake socket below, which starts it again (a few seconds; screens keep playing from their cache).
SLEEP_AFTER = int(os.environ.get("HS_SLEEP_AFTER_MIN", "1440"))
WAKE_SOCK = os.environ.get("HS_WAKE_SOCK", "/run/hipersign-wake/wake.sock")
_woke = {}

def sleeper():
    while True:
        time.sleep(int(os.environ.get("HS_SLEEP_CHECK_SEC", "600")))
        try:
            for f in os.listdir(os.path.join(KIT, "customers")):
                if not f.endswith(".env"): continue
                n = f[:-4]; e = envfile(n) or {}
                if e.get("PLAN") != "free" or e.get("SUSPENDED"): continue
                if docker_json(["inspect", "-f", "{{.State.Status}}", "signpro-" + n]).strip() != "running": continue
                if time.time() - _woke.get(n, 0) < 3600: continue       # just woken: give it an hour
                st = call(n, "GET", "/api/cloud/status", None)
                idle = ((st.get("body") or {}).get("idleMinutes")) if st.get("status") == 200 else None
                if isinstance(idle, int) and idle >= SLEEP_AFTER:
                    subprocess.run(["docker", "stop", "-t", "20", "signpro-" + n], capture_output=True, timeout=120)
        except Exception: pass

WAKE_PAGE = """<!doctype html><meta charset="utf-8"><meta http-equiv="refresh" content="6"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>Starting Sign Pro…</title><body style="font:18px system-ui,sans-serif;display:grid;place-items:center;height:90vh;margin:0;color:#0f2a5c">
<div style="text-align:center"><div style="font-size:42px">⏳</div><h1 style="font-size:24px">Your Sign Pro is starting</h1><p>It was resting after a day without use. This page opens by itself in a few seconds.</p></div>"""

def wake_serve(conn):
    try:
        conn.settimeout(10); data = b""
        while b"\r\n\r\n" not in data and len(data) < 16384:
            ch = conn.recv(4096)
            if not ch: break
            data += ch
        head = data.split(b"\r\n\r\n")[0].decode("latin-1", "replace")
        name = ""
        for line in head.split("\r\n")[1:]:
            k, _, v = line.partition(":")
            if k.strip().lower() == "x-hs-wake": name = v.strip()
        ok = False
        if NAME.match(name):
            e = envfile(name)
            if e and e.get("PLAN") == "free" and not e.get("SUSPENDED") and time.time() - _woke.get(name, 0) > 15:
                _woke[name] = time.time()
                subprocess.Popen(["docker", "start", "signpro-" + name], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL); ok = True
            elif e: ok = True
        api = " /api/" in head.split("\r\n")[0] or " /signage/api/" in head.split("\r\n")[0]
        body = (json.dumps({"error": "Starting, try again in a few seconds.", "starting": True}) if api else WAKE_PAGE).encode() if ok else b"Not found"
        status = "503 Service Unavailable" if ok else "404 Not Found"
        conn.sendall((f"HTTP/1.1 {status}\r\nContent-Type: {'application/json' if api else 'text/html; charset=utf-8'}\r\nRetry-After: 5\r\nCache-Control: no-store\r\n"
                      f"Content-Length: {len(body)}\r\nConnection: close\r\n\r\n").encode() + body)
    except Exception: pass
    finally: conn.close()

def waker():
    os.makedirs(os.path.dirname(WAKE_SOCK), exist_ok=True)
    if os.path.exists(WAKE_SOCK): os.unlink(WAKE_SOCK)
    w = socket.socket(socket.AF_UNIX, socket.SOCK_STREAM); w.bind(WAKE_SOCK); os.chmod(WAKE_SOCK, 0o666)   # only "start this free customer", nothing else
    w.listen(32)
    while True:
        c, _ = w.accept(); threading.Thread(target=wake_serve, args=(c,), daemon=True).start()

UPG_LOG = os.environ.get("HS_UPGRADE_LOG", "/var/log/hipersign-upgrade.log")
UPG_UNIT = "hs-upgrade"

def upgrade_running():
    try:
        if re.search(r"EXIT \d+\s*$", open(UPG_LOG).read()[-200:]): return False
    except Exception: pass
    if shutil.which("systemctl") and not os.environ.get("HS_UPGRADE_NO_SYSTEMD"):
        r = subprocess.run(["systemctl", "is-active", UPG_UNIT], capture_output=True, text=True)
        if r.stdout.strip() in ("active", "activating"): return True
    try:
        pid = int(open(UPG_LOG + ".pid").read().strip()); os.kill(pid, 0); return True
    except Exception: return False

def upgrade_start():
    if upgrade_running(): return {"ok": True, "already": True}
    open(UPG_LOG, "w").write("Upgrade asked %s\n" % time.strftime("%Y-%m-%d %H:%M:%S"))
    cmd = "cd %s && ./upgrade.sh >> %s 2>&1; echo \"EXIT $?\" >> %s" % (shlex.quote(KIT), shlex.quote(UPG_LOG), shlex.quote(UPG_LOG))
    if shutil.which("systemd-run") and not os.environ.get("HS_UPGRADE_NO_SYSTEMD"):
        subprocess.run(["systemctl", "reset-failed", UPG_UNIT], capture_output=True)
        r = subprocess.run(["systemd-run", "--unit=" + UPG_UNIT, "--collect", "--quiet", "/bin/bash", "-c", cmd], capture_output=True, text=True)
        if r.returncode != 0: return {"error": "Could not start the upgrade: " + (r.stderr or r.stdout).strip()[-300:]}
    else:   # tests (no systemd): a separate session, so it outlives the agent
        p = subprocess.Popen(["/bin/bash", "-c", cmd], start_new_session=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        open(UPG_LOG + ".pid", "w").write(str(p.pid)); threading.Thread(target=p.wait, daemon=True).start()
    return {"ok": True}

def upgrade_status():
    try: text = open(UPG_LOG).read()[-6000:]
    except Exception: text = ""
    m = re.findall(r"EXIT (\d+)", text)
    running = upgrade_running() and not m       # the last line "EXIT n" means the script ended
    done = "UPGRADE-DONE" in text
    return {"running": running, "done": done, "failed": (not running) and bool(m) and m[-1] != "0", "log": text}

def main():
    threading.Thread(target=sleeper, daemon=True).start()
    threading.Thread(target=waker, daemon=True).start()
    os.makedirs(os.path.dirname(SOCK), exist_ok=True)
    if os.path.exists(SOCK): os.unlink(SOCK)
    s = socket.socket(socket.AF_UNIX, socket.SOCK_STREAM); s.bind(SOCK); os.chmod(SOCK, 0o660)
    try: os.chown(SOCK, 0, int(os.environ.get("HS_AGENT_GID", "1654")))   # the portal container's group
    except Exception: pass
    s.listen(16)
    while True:
        c, _ = s.accept(); threading.Thread(target=serve, args=(c,), daemon=True).start()

if __name__ == "__main__": main()
