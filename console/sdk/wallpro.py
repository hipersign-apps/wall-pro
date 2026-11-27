"""Hipersign Wall Pro control API client for Python 3.8+ (standard library only).

    from wallpro import WallPro
    wall = WallPro("192.168.1.50", api_key="paste the key from System > Control")
    print(wall.status())
    wall.recall("Morning shift")
    wall.command('WINDOW ADD cam-lobby DISPLAY 2')
    wall.screens(on=True)
    wall.snapshot("wall.jpg")

Or sign in as a person:  WallPro("192.168.1.50", username="operator", password="…")
Every call raises WallProError with the controller's message when something is refused.
Full API description: http://<controller>:8080/api/openapi.json
"""
import json
import ssl
import urllib.error
import urllib.parse
import urllib.request

__all__ = ["WallPro", "WallProError"]
__version__ = "0.8"


class WallProError(Exception):
    def __init__(self, status, message):
        super().__init__(f"{status}: {message}")
        self.status, self.message = status, message


class WallPro:
    def __init__(self, host, api_key=None, username=None, password=None, port=None, https=False, timeout=15):
        """host: "192.168.1.50" or a full base URL. https=True uses port 8443 (self-signed certificate, not checked)."""
        if host.startswith("http"):
            self.base = host.rstrip("/")
        else:
            self.base = f"{'https' if https else 'http'}://{host}:{port or (8443 if https else 8080)}"
        self.timeout, self.api_key, self.token = timeout, api_key, None
        self._ctx = ssl._create_unverified_context() if self.base.startswith("https") else None
        if username:
            self.login(username, password or "")

    # ---------- plumbing ----------
    def request(self, method, path, body=None, raw=False):
        headers = {"Accept": "application/json"}
        if self.api_key: headers["X-Api-Key"] = self.api_key
        if self.token: headers["Authorization"] = "Bearer " + self.token
        data = None
        if body is not None:
            data = json.dumps(body).encode(); headers["Content-Type"] = "application/json"
        req = urllib.request.Request(self.base + path, data=data, headers=headers, method=method)
        try:
            with urllib.request.urlopen(req, timeout=self.timeout, context=self._ctx) as r:
                content = r.read()
                if raw: return content
                return json.loads(content) if content else None
        except urllib.error.HTTPError as e:
            try: msg = json.loads(e.read()).get("error") or e.reason
            except Exception: msg = e.reason
            raise WallProError(e.code, msg) from None

    def login(self, username, password, code=None):
        r = self.request("POST", "/api/login", {"username": username, "password": password})
        if r.get("needCode"):
            if not code: raise WallProError(401, "This account uses two-step sign-in: pass code=")
            r = self.request("POST", "/api/login/code", {"ticket": r["ticket"], "code": code})
        self.token = r["token"]
        return r

    # ---------- status ----------
    def status(self): return self.request("GET", "/api/status")
    def health(self): return self.request("GET", "/api/health")
    def state(self): return self.request("GET", "/api/state")
    def layouts(self): return self.state()["layouts"]
    def sources(self): return self.state()["sources"]
    def logs(self, q=None, cat=None, limit=100):
        qs = urllib.parse.urlencode({k: v for k, v in {"q": q, "cat": cat, "limit": limit}.items() if v is not None})
        return self.request("GET", "/api/logs?" + qs)

    def snapshot(self, path=None, width=1280):
        """JPEG of the whole wall; saved to path if given, else returned as bytes."""
        b = self.request("GET", f"/api/engine/snapshot?w={int(width)}", raw=True)
        if path:
            with open(path, "wb") as f: f.write(b)
        return b

    def source_picture(self, source_id, path=None, width=1280):
        b = self.request("GET", f"/api/sources/{urllib.parse.quote(source_id)}/picture?w={int(width)}", raw=True)
        if path:
            with open(path, "wb") as f: f.write(b)
        return b

    # ---------- control ----------
    def command(self, line):
        """Any Telnet/RS232 command, e.g. 'LAYOUT RECALL 3' or 'AUDIO VOLUME 40'. Returns the reply text."""
        return self.request("POST", "/api/command", {"cmd": line})["reply"]

    def recall(self, layout):
        """Put a layout on the wall, by name or id."""
        return self.request("POST", "/api/recall", {"layout": layout, "id": layout})

    def tour(self, on, layouts=None, seconds=None):
        b = {"on": on}
        if layouts is not None: b["layouts"] = layouts
        if seconds is not None: b["sec"] = seconds
        return self.request("PUT", "/api/tour", b)

    def audio(self, volume=None, mute=None):
        b = {}
        if volume is not None: b["volume"] = volume
        if mute is not None: b["mute"] = mute
        return self.request("PUT", "/api/audio", b)

    def screens(self, on, ids=None):
        b = {"on": on}
        if ids: b["ids"] = ids
        return self.request("POST", "/api/screens/power", b)["results"]

    def pdf_page(self, source_id, page=None, delta=0):
        b = {"delta": delta}
        if page is not None: b["page"] = page
        return self.request("POST", f"/api/sources/{urllib.parse.quote(source_id)}/page", b)

    # ---------- layouts and sources ----------
    def create_layout(self, name, windows, desc=""):
        """windows: [{"src": "<source id>", "x": 0, "y": 0, "w": 1920, "h": 1080}, ...] in wall pixels."""
        return self.request("POST", "/api/layouts", {"name": name, "desc": desc, "wins": windows})

    def save_layout(self, layout): return self.request("PUT", f"/api/layouts/{urllib.parse.quote(layout['id'])}", layout)
    def delete_layout(self, layout_id): return self.request("DELETE", f"/api/layouts/{urllib.parse.quote(layout_id)}")
    def add_source(self, name, type, addr="", **fields): return self.request("POST", "/api/sources", {"name": name, "type": type, "addr": addr, **fields})
    def delete_source(self, source_id): return self.request("DELETE", f"/api/sources/{urllib.parse.quote(source_id)}")

    # ---------- meeting room ----------
    def room(self): return self.request("GET", "/api/room")
    def end_meeting(self): return self.request("POST", "/api/room/end")
    def new_code(self): return self.request("POST", "/api/room/code")
    def stop_share(self, slot=-1): return self.request("POST", "/api/room/stop", {"slot": slot})
    def approve(self, presenter_id, ok=True): return self.request("POST", "/api/room/approve", {"id": presenter_id, "ok": ok})


if __name__ == "__main__":
    import sys
    if len(sys.argv) < 3:
        sys.exit("usage: python wallpro.py <controller> <api key> [command...]   e.g.  python wallpro.py 192.168.1.50 KEY STATUS?")
    w = WallPro(sys.argv[1], api_key=sys.argv[2])
    print(w.command(" ".join(sys.argv[3:]) or "STATUS?"))
