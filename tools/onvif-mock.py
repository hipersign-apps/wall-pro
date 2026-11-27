#!/usr/bin/env python3
"""A pretend ONVIF pan/tilt/zoom camera for testing Wall Pro (no real video).

  python onvif-mock.py [--port 8099] [--user admin] [--password cam123]

Answers WS-Discovery probes on UDP 3702 (multicast and unicast) and the ONVIF device, media and PTZ calls
Wall Pro uses, checking the WS-Security password digest. GET /state shows the camera's position as JSON.
"""
import argparse, base64, datetime, hashlib, json, re, socket, struct, threading, uuid
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

ap = argparse.ArgumentParser()
ap.add_argument("--port", type=int, default=8099)
ap.add_argument("--user", default="admin")
ap.add_argument("--password", default="cam123")
ap.add_argument("--host", default="127.0.0.1")
A = ap.parse_args()
BASE = f"http://{A.host}:{A.port}"
STATE = {"pan": 0.0, "tilt": 0.0, "zoom": 0.0, "moving": None, "presets": {"1": "Door", "2": "Stage"}, "calls": [], "home": 0, "auth_fail": 0}

def env(body):
    return ('<?xml version="1.0" encoding="UTF-8"?><s:Envelope xmlns:s="http://www.w3.org/2003/05/soap-envelope" '
            'xmlns:tt="http://www.onvif.org/ver10/schema" xmlns:tds="http://www.onvif.org/ver10/device/wsdl" '
            'xmlns:trt="http://www.onvif.org/ver10/media/wsdl" xmlns:tptz="http://www.onvif.org/ver20/ptz/wsdl">'
            f'<s:Body>{body}</s:Body></s:Envelope>')

def fault(text, code=400):
    return code, env(f'<s:Fault><s:Code><s:Value>s:Sender</s:Value><s:Subcode><s:Value>ter:NotAuthorized</s:Value></s:Subcode></s:Code>'
                     f'<s:Reason><s:Text xml:lang="en">{text}</s:Text></s:Reason></s:Fault>')

def authorised(xml):
    m = lambda tag: (re.search(rf"<(?:\w+:)?{tag}[^>]*>([^<]*)</", xml) or [None, None])[1]
    user, digest, nonce, created = m("Username"), m("Password"), m("Nonce"), m("Created")
    if not user: return False
    want = base64.b64encode(hashlib.sha1(base64.b64decode(nonce) + created.encode() + A.password.encode()).digest()).decode()
    return user == A.user and digest == want

class H(BaseHTTPRequestHandler):
    def log_message(self, *a): pass
    def do_GET(self):
        b = json.dumps(STATE).encode()
        self.send_response(200); self.send_header("Content-Type", "application/json"); self.send_header("Content-Length", str(len(b))); self.end_headers(); self.wfile.write(b)
    def do_POST(self):
        xml = self.rfile.read(int(self.headers.get("Content-Length", 0))).decode()
        op = re.search(r"<s:Body>\s*<(?:\w+:)?(\w+)", xml) or re.search(r"Body>\s*<(?:\w+:)?(\w+)", xml)
        op = op.group(1) if op else "?"
        STATE["calls"].append(op)
        code, out = 200, None
        if op != "GetSystemDateAndTime" and not authorised(xml):
            STATE["auth_fail"] += 1
            code, out = fault("Sender not authorized", 400)
        elif op == "GetSystemDateAndTime":
            n = datetime.datetime.now(datetime.timezone.utc)
            out = env(f'<tds:GetSystemDateAndTimeResponse><tds:SystemDateAndTime><tt:UTCDateTime><tt:Time><tt:Hour>{n.hour}</tt:Hour><tt:Minute>{n.minute}</tt:Minute><tt:Second>{n.second}</tt:Second></tt:Time>'
                      f'<tt:Date><tt:Year>{n.year}</tt:Year><tt:Month>{n.month}</tt:Month><tt:Day>{n.day}</tt:Day></tt:Date></tt:UTCDateTime></tds:SystemDateAndTime></tds:GetSystemDateAndTimeResponse>')
        elif op == "GetDeviceInformation":
            out = env('<tds:GetDeviceInformationResponse><tds:Manufacturer>Mockvision</tds:Manufacturer><tds:Model>PTZ-4K</tds:Model><tds:FirmwareVersion>1.0</tds:FirmwareVersion><tds:SerialNumber>MV0001</tds:SerialNumber><tds:HardwareId>1</tds:HardwareId></tds:GetDeviceInformationResponse>')
        elif op == "GetCapabilities":
            out = env(f'<tds:GetCapabilitiesResponse><tds:Capabilities><tt:Device><tt:XAddr>{BASE}/onvif/device_service</tt:XAddr></tt:Device><tt:Media><tt:XAddr>{BASE}/onvif/media</tt:XAddr></tt:Media><tt:PTZ><tt:XAddr>{BASE}/onvif/ptz</tt:XAddr></tt:PTZ></tds:Capabilities></tds:GetCapabilitiesResponse>')
        elif op == "GetProfiles":
            prof = lambda t, n, w, h, ptz: (f'<trt:Profiles token="{t}" fixed="true"><tt:Name>{n}</tt:Name><tt:VideoEncoderConfiguration token="v{t}"><tt:Name>v</tt:Name><tt:Encoding>H264</tt:Encoding>'
                                           f'<tt:Resolution><tt:Width>{w}</tt:Width><tt:Height>{h}</tt:Height></tt:Resolution></tt:VideoEncoderConfiguration>'
                                           + ('<tt:PTZConfiguration token="ptz0"><tt:Name>ptz</tt:Name></tt:PTZConfiguration>' if ptz else '') + '</trt:Profiles>')
            out = env('<trt:GetProfilesResponse>' + prof("main", "MainStream", 3840, 2160, True) + prof("sub", "SubStream", 640, 360, True) + '</trt:GetProfilesResponse>')
        elif op == "GetStreamUri":
            t = re.search(r"ProfileToken>([^<]+)<", xml).group(1)
            out = env(f'<trt:GetStreamUriResponse><trt:MediaUri><tt:Uri>rtsp://{A.host}:8554/{t}</tt:Uri><tt:InvalidAfterConnect>false</tt:InvalidAfterConnect><tt:InvalidAfterReboot>false</tt:InvalidAfterReboot><tt:Timeout>PT0S</tt:Timeout></trt:MediaUri></trt:GetStreamUriResponse>')
        elif op == "GetSnapshotUri":
            out = env(f'<trt:GetSnapshotUriResponse><trt:MediaUri><tt:Uri>{BASE}/snap.jpg</tt:Uri></trt:MediaUri></trt:GetSnapshotUriResponse>')
        elif op == "ContinuousMove":
            pt = re.search(r'PanTilt[^>]*x="([-\d.]+)"[^>]*y="([-\d.]+)"', xml); z = re.search(r'Zoom[^>]*x="([-\d.]+)"', xml)
            STATE["moving"] = {"pan": float(pt.group(1)) if pt else 0, "tilt": float(pt.group(2)) if pt else 0, "zoom": float(z.group(1)) if z else 0}
            STATE["pan"] += STATE["moving"]["pan"]; STATE["tilt"] += STATE["moving"]["tilt"]; STATE["zoom"] += STATE["moving"]["zoom"]
            out = env('<tptz:ContinuousMoveResponse/>')
        elif op == "Stop":
            STATE["moving"] = None; out = env('<tptz:StopResponse/>')
        elif op == "GetPresets":
            out = env('<tptz:GetPresetsResponse>' + ''.join(f'<tptz:Preset token="{k}"><tt:Name>{v}</tt:Name></tptz:Preset>' for k, v in STATE["presets"].items()) + '</tptz:GetPresetsResponse>')
        elif op == "GotoPreset":
            t = re.search(r"PresetToken>([^<]+)<", xml).group(1)
            if t not in STATE["presets"]: code, out = fault("No such preset", 400)
            else: STATE["preset"] = t; out = env('<tptz:GotoPresetResponse/>')
        elif op == "SetPreset":
            name = re.search(r"PresetName>([^<]*)<", xml).group(1); tok = str(len(STATE["presets"]) + 1)
            STATE["presets"][tok] = name; out = env(f'<tptz:SetPresetResponse><tptz:PresetToken>{tok}</tptz:PresetToken></tptz:SetPresetResponse>')
        elif op == "GotoHomePosition":
            STATE["home"] += 1; STATE["pan"] = STATE["tilt"] = STATE["zoom"] = 0.0; out = env('<tptz:GotoHomePositionResponse/>')
        else:
            code, out = 400, env(f'<s:Fault><s:Code><s:Value>s:Receiver</s:Value></s:Code><s:Reason><s:Text xml:lang="en">Action {op} not supported</s:Text></s:Reason></s:Fault>')
        b = out.encode()
        self.send_response(code); self.send_header("Content-Type", "application/soap+xml; charset=utf-8"); self.send_header("Content-Length", str(len(b))); self.end_headers(); self.wfile.write(b)

def discovery():
    s = socket.socket(socket.AF_INET, socket.SOCK_DGRAM, socket.IPPROTO_UDP)
    s.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
    s.bind(("", 3702))
    try: s.setsockopt(socket.IPPROTO_IP, socket.IP_ADD_MEMBERSHIP, struct.pack("4sl", socket.inet_aton("239.255.255.250"), socket.INADDR_ANY))
    except OSError: pass
    while True:
        data, addr = s.recvfrom(65535)
        if b"Probe" not in data: continue
        rel = (re.search(rb"MessageID>([^<]+)<", data) or [b"", b""])[1].decode()
        reply = ('<?xml version="1.0" encoding="UTF-8"?><e:Envelope xmlns:e="http://www.w3.org/2003/05/soap-envelope" xmlns:w="http://schemas.xmlsoap.org/ws/2004/08/addressing" '
                 'xmlns:d="http://schemas.xmlsoap.org/ws/2005/04/discovery" xmlns:dn="http://www.onvif.org/ver10/network/wsdl"><e:Header>'
                 f'<w:MessageID>uuid:{uuid.uuid4()}</w:MessageID><w:RelatesTo>{rel}</w:RelatesTo><w:Action>http://schemas.xmlsoap.org/ws/2005/04/discovery/ProbeMatches</w:Action></e:Header>'
                 '<e:Body><d:ProbeMatches><d:ProbeMatch><w:EndpointReference><w:Address>urn:uuid:0d1e2f30-mock-cam-0001</w:Address></w:EndpointReference><d:Types>dn:NetworkVideoTransmitter</d:Types>'
                 '<d:Scopes>onvif://www.onvif.org/type/video_encoder onvif://www.onvif.org/name/Lobby_PTZ onvif://www.onvif.org/hardware/PTZ-4K onvif://www.onvif.org/Profile/Streaming</d:Scopes>'
                 f'<d:XAddrs>{BASE}/onvif/device_service</d:XAddrs><d:MetadataVersion>1</d:MetadataVersion></d:ProbeMatch></d:ProbeMatches></e:Body></e:Envelope>')
        s.sendto(reply.encode(), addr)

threading.Thread(target=discovery, daemon=True).start()
print(f"Mock ONVIF camera at {BASE}/onvif/device_service (user {A.user})", flush=True)
ThreadingHTTPServer(("0.0.0.0", A.port), H).serve_forever()
