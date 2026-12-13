#!/usr/bin/env python3
"""Stand-in for the internet in widget tests (12 Dec 2026): Open-Meteo forecast and geocoding, a news feed, a CSV table.
  python3 tools/feeds-mock.py --port 8099   (start the server with WALLPRO_OPENMETEO / WALLPRO_GEOCODE = http://127.0.0.1:8099)"""
import argparse, json
from http.server import ThreadingHTTPServer, BaseHTTPRequestHandler
ap = argparse.ArgumentParser(); ap.add_argument('--port', type=int, default=8099); A = ap.parse_args()
hits = {'forecast': 0, 'wa': []}
class H(BaseHTTPRequestHandler):
    def log_message(self, *a): pass
    def send(self, code, body, ct):
        b = body.encode() if isinstance(body, str) else body
        self.send_response(code); self.send_header('Content-Type', ct); self.send_header('Content-Length', str(len(b))); self.end_headers(); self.wfile.write(b)
    def do_GET(self):
        p = self.path
        if p.startswith('/v1/forecast'):
            hits['forecast'] += 1
            self.send(200, json.dumps({'current': {'temperature_2m': 31.4, 'relative_humidity_2m': 74, 'weather_code': 2, 'wind_speed_10m': 11.2},
                'daily': {'time': ['2026-12-12', '2026-12-13', '2026-12-14', '2026-12-15'], 'weather_code': [2, 61, 3, 0], 'temperature_2m_max': [32, 30, 31, 33], 'temperature_2m_min': [24, 23, 24, 25]}}), 'application/json')
        elif p.startswith('/v1/search'):
            self.send(200, json.dumps({'results': [{'name': 'Kochi', 'admin1': 'Kerala', 'country': 'India', 'latitude': 9.93988, 'longitude': 76.26022}]}), 'application/json')
        elif p.startswith('/hits'): self.send(200, json.dumps(hits), 'application/json')
        elif p.startswith('/wa'):
            from urllib.parse import urlparse, parse_qs
            q = parse_qs(urlparse(p).query); hits['wa'].append({'to': q.get('to', [''])[0], 'text': q.get('text', [''])[0]}); self.send(200, '{"ok":true}', 'application/json')
        elif p.startswith('/news.xml'):
            self.send(200, '<?xml version="1.0"?><rss version="2.0"><channel><title>Test news</title>' + ''.join(f'<item><title>Headline {i}</title><pubDate>Sat, 12 Dec 2026 10:0{i}:00 GMT</pubDate></item>' for i in range(1, 8)) + '</channel></rss>', 'application/rss+xml')
        elif p.startswith('/prices.csv'):
            self.send(200, 'Item,Price,Note\r\nDosa,"₹70","with chutney, sambar"\r\n"Say ""hi""",₹10,\r\nTea,₹20,"two\nlines"\r\n', 'text/csv; charset=utf-8')
        else: self.send(404, 'no', 'text/plain')
    def do_POST(self):
        n = int(self.headers.get('Content-Length') or 0); b = self.rfile.read(n)
        if self.path.startswith('/wa'): hits['wa'].append(json.loads(b)); self.send(200, '{"ok":true}', 'application/json')
        else: self.send(404, 'no', 'text/plain')
print('feeds mock on', A.port, flush=True)
ThreadingHTTPServer(('127.0.0.1', A.port), H).serve_forever()
