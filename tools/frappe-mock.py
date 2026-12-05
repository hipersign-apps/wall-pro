"""A stand-in for Hipersign ERP (Frappe) for the AI test: the three calls Wall Pro makes.
Prints each ToDo or Task it receives; checks the API token."""
import json, sys
from http.server import BaseHTTPRequestHandler, HTTPServer

TOKEN = "token testkey:testsecret"
made = []

class H(BaseHTTPRequestHandler):
    def log_message(self, *a): pass
    def reply(self, code, obj):
        b = json.dumps(obj).encode(); self.send_response(code); self.send_header("Content-Type", "application/json"); self.send_header("Content-Length", str(len(b))); self.end_headers(); self.wfile.write(b)
    def ok(self): return self.headers.get("Authorization") == TOKEN
    def do_GET(self):
        if not self.ok(): return self.reply(401, {"exc_type": "AuthenticationError"})
        if self.path.startswith("/api/method/frappe.auth.get_logged_user"): return self.reply(200, {"message": "wallpro@hipersign.test"})
        if self.path.startswith("/api/resource/User"): return self.reply(200, {"data": []})
        if self.path.startswith("/made"): return self.reply(200, made)
        self.reply(404, {})
    def do_POST(self):
        if not self.ok(): return self.reply(401, {})
        n = int(self.headers.get("Content-Length", 0)); body = json.loads(self.rfile.read(n) or b"{}")
        if self.path.startswith("/api/resource/"):
            name = f"TODO-{len(made) + 1:04d}"; made.append({"doctype": self.path.split("/")[-1], "name": name, **body})
            print("ERP got", self.path.split("/")[-1], json.dumps(body)[:300], flush=True)
            return self.reply(200, {"data": {"name": name}})
        self.reply(200, {"message": "ok"})

HTTPServer(("127.0.0.1", int(sys.argv[1]) if len(sys.argv) > 1 else 8098), H).serve_forever()
