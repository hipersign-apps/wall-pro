#!/usr/bin/env python3
# 19 Dec 2026: lists every English phrase the console and the public pages can show, so the Arabic and Chinese
# dictionaries can be checked for gaps (tools/i18n-check.py) and filled.
#
# It reads the JavaScript and HTML the way the browser builds the screens: string and template literals are scanned
# (templates inside ${…} too), HTML in them is split into text pieces the same way the DOM splits them (each piece
# between tags is one text node, which is what i18n.js translates), and placeholder / title / aria-label values are
# taken too. A piece with ${…} in it becomes a pattern ({x}). Plain strings count when they look like words for people
# (a space or a capital letter, no code characters). Server messages come from Bad("…"), Deny/Error texts in the C#.
import json, re, sys, os, html

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
JS = ['console/app.js', 'console/design.js', 'console/sim-rooms.js']
PAGES = ['cloud-portal/wwwroot/index.html', 'console/signage.html', 'console/m.html', 'console/api.html', 'console/simulator.html', 'console/index.html', 'console/share.html', 'console/connect.html', 'console/room.html', 'console/room-welcome.html',
         'console/room-receiver.html', 'console/panel.html', 'console/byom-room.html', 'console/draw.html', 'console/trust.html']
CS = 'server'
HOLE = '\u0000'

def scan(src):
    """Yields (kind, text) for every string literal; templates give text with HOLE where ${…} was."""
    out = []; i = 0; n = len(src)
    def template(i):
        buf = []
        while i < n:
            c = src[i]
            if c == '\\': buf.append(src[i:i + 2]); i += 2; continue
            if c == '`': return ''.join(buf), i + 1
            if c == '$' and i + 1 < n and src[i + 1] == '{':
                buf.append(HOLE); i = expr(i + 2); continue
            buf.append(c); i += 1
        return ''.join(buf), i
    def expr(i):
        depth = 1
        while i < n:
            c = src[i]
            if c in '\'"': s, i = quoted(i); out.append(('s', s)); continue
            if c == '`': t, i = template(i + 1); out.append(('t', t)); continue
            if c == '/' and i + 1 < n and src[i + 1] == '/': i = src.find('\n', i); i = n if i < 0 else i; continue
            if c == '/' and i + 1 < n and src[i + 1] == '*': i = src.find('*/', i) + 2; continue
            if c == '{': depth += 1
            elif c == '}':
                depth -= 1
                if depth == 0: return i + 1
            i += 1
        return i
    def quoted(i):
        q = src[i]; j = i + 1; buf = []
        while j < n and src[j] != q:
            if src[j] == '\\': buf.append(src[j:j + 2]); j += 2; continue
            if src[j] == '\n': break
            buf.append(src[j]); j += 1
        return ''.join(buf), j + 1
    prev = ''
    while i < n:
        c = src[i]
        if c == '/' and i + 1 < n and src[i + 1] == '/': j = src.find('\n', i); i = n if j < 0 else j; continue
        if c == '/' and i + 1 < n and src[i + 1] == '*': i = src.find('*/', i) + 2; continue
        if c == '/' and prev in '(,=:[!&|?{};' :   # a regular expression
            j = i + 1; cls = False
            while j < n and (src[j] != '/' or cls):
                if src[j] == '\\': j += 2; continue
                if src[j] == '[': cls = True
                elif src[j] == ']': cls = False
                elif src[j] == '\n': break
                j += 1
            i = j + 1; prev = 'r'; continue
        if c in '\'"': s, i = quoted(i); out.append(('s', s)); prev = 'x'; continue
        if c == '`': t, i = template(i + 1); out.append(('t', t)); prev = 'x'; continue
        if not c.isspace(): prev = c
        i += 1
    return out

def unesc(s):
    try: return json.loads('"' + s.replace('"', '\\"').replace("\\'", "'").replace('\\`', '`').replace('\\$', '$') + '"')
    except Exception: return s

TAG = re.compile(r'<(/?)([a-zA-Z][\w-]*)((?:[^>"\']|"[^"]*"|\'[^\']*\')*)>|<!--.*?-->', re.S)
ATTR = re.compile(r'\b(placeholder|title|aria-label|alt)\s*=\s*("([^"]*)"|\'([^\']*)\')', re.S)
SKIPTAGS = {'script', 'style', 'code', 'textarea', 'pre', 'svg'}
WORDY = re.compile(r'[A-Za-z]{2,}')

def norm(t):
    t = html.unescape(t).replace('\u00a0', ' ')
    t = re.sub(r'\s+', ' ', t).strip()
    return t

def keep(t, loose=False):
    if not t or not WORDY.search(t.replace(HOLE, '')): return False
    core = t.replace(HOLE, '')
    if len(core.strip()) < 2: return False
    if re.fullmatch(r'[\W\d_]*', core): return False
    if HOLE in t and len(re.sub(r'[^A-Za-z]', '', core)) < 3: return False
    if re.search(r'[{};=]|=>|\(\)|\$\(|\.\w+\(|^\w+[.#]\w|^[.#][\w-]+|^https?:|^/\w|\\[nrt]|&&|\|\||px\b|%;', core): return False
    if re.fullmatch(r'[a-z0-9_.:/-]+', core.strip()): return False          # ids, keys, paths, css classes
    if re.fullmatch(r'[a-z][a-z0-9]*([A-Z][a-z0-9]*)+', core.strip()): return False   # camelCase names
    if re.fullmatch(r'[A-Z0-9_]{2,}', core.strip()) and core.strip() not in ('OK',): return False
    if not loose and ' ' not in core.strip() and not re.match(r'[A-Z][a-z]', core.strip()): return False
    return True

def pieces_from_html(t, found):
    """Text nodes and attribute values of an HTML-ish string (with HOLEs)."""
    pos = 0; stack = []
    for m in TAG.finditer(t):
        seg = t[pos:m.start()]; pos = m.end()
        if not any(s in SKIPTAGS for s in stack): add(norm(seg), found, True)
        if m.group(0).startswith('<!--'): continue
        close, name, attrs = m.group(1), (m.group(2) or '').lower(), m.group(3) or ''
        for a in ATTR.finditer(attrs):
            v = a.group(3) if a.group(3) is not None else a.group(4)
            add(norm(v), found, True)
        if name in SKIPTAGS:
            if close: stack = [s for s in stack if s != name]
            elif not attrs.rstrip().endswith('/'): stack.append(name)
    if not any(s in SKIPTAGS for s in stack): add(norm(t[pos:]), found, True)

def add(t, found, loose=False):
    if not keep(t, loose): return
    # a HOLE at either end belongs to the surrounding text in the DOM only if the value is text; keep it as a pattern
    t = t.strip()
    if HOLE in t:
        t2 = t.strip(HOLE + ' ·,:;-–')
        if HOLE not in t2: t = t2
        if not keep(t, loose): return
    found.add(t)

def from_js(src, found):
    for kind, raw in scan(src):
        s = unesc(raw) if kind == 's' else raw.replace('\\n', '\n').replace("\\'", "'").replace('\\`', '`').replace('\\\\', '\\')
        if '<' in s and re.search(r'</?[a-zA-Z]', s): pieces_from_html(s, found)
        else: add(norm(s), found, kind == 't')

def from_html(src, found):
    # inline scripts are JavaScript; the rest is HTML
    for m in re.finditer(r'<script\b[^>]*>(.*?)</script>', src, re.S): from_js(m.group(1), found)
    body = re.sub(r'<script\b[^>]*>.*?</script>|<style\b[^>]*>.*?</style>', '', src, flags=re.S)
    pieces_from_html(body, found)

def from_cs(found):
    for root, _, files in os.walk(os.path.join(ROOT, CS)):
        if '/bin' in root or '/obj' in root: continue
        for f in files:
            if not f.endswith('.cs'): continue
            src = open(os.path.join(root, f), encoding='utf8').read()
            for m in re.finditer(r'\b(?:Bad|Deny|Fail|Problem|NotFound|Conflict)\(\s*\$?"((?:[^"\\]|\\.)*)"', src):
                s = re.sub(r'\{[^}]+\}', HOLE, m.group(1)).replace('\\"', '"')
                add(norm(s), found, True)
            for m in re.finditer(r'(?:error|message|msg)\s*=\s*\$?"((?:[^"\\]|\\.)*)"', src):
                s = re.sub(r'\{[^}]+\}', HOLE, m.group(1)).replace('\\"', '"')
                add(norm(s), found, True)

def from_logs(found):
    # 24 Dec 2026: the event log is written by the server (store.Log(actor, category, text)) and shown in the console in
    # the reader's language; the support-files list (server/support/versions.json) explains each installer.
    for root, _, files in os.walk(os.path.join(ROOT, CS)):
        if '/bin' in root or '/obj' in root: continue
        for f in files:
            if not f.endswith('.cs'): continue
            src = open(os.path.join(root, f), encoding='utf8').read()
            for m in re.finditer(r'\.Log\([^;]*?,\s*"[^"]*",\s*\$?"((?:[^"\\]|\\.)*)"', src):
                s = re.sub(r'\{[^}]+\}', HOLE, m.group(1)).replace('\\"', '"')
                add(norm(s), found, True)
    # the checks the console shows (System → Diagnose, the hardware check, the clock): every sentence in these files
    for f in ('Diagnostics.cs', 'HwCheck.cs', 'Clock.cs', 'AiFeatures.cs', 'Ai.cs'):
        src = open(os.path.join(ROOT, CS, f), encoding='utf8').read()
        for m in re.finditer(r'\$?"((?:[^"\\]|\\.)*)"', src):
            s = m.group(1)
            if ' ' not in s or not re.search('[A-Za-z]{3}', s): continue
            s = re.sub(r'\{[^}]+\}', HOLE, s).replace('\\"', '"')
            add(norm(s), found, True)
    vj = os.path.join(ROOT, CS, 'support', 'versions.json')
    if os.path.exists(vj):
        def walk(o):
            if isinstance(o, dict):
                for k, x in o.items():
                    if k in ('why', 'also', 'for') and isinstance(x, str): add(norm(x), found, True)
                    else: walk(x)
            elif isinstance(o, list):
                for i in o: walk(i)
        walk(json.load(open(vj, encoding='utf8')))

def collect():
    found = set()
    for f in JS: from_js(open(os.path.join(ROOT, f), encoding='utf8').read(), found)
    for f in PAGES: from_html(open(os.path.join(ROOT, f), encoding='utf8').read(), found)
    from_cs(found)
    from_logs(found)
    exact = sorted(x for x in found if HOLE not in x)
    pats = sorted(set(re.sub(HOLE + '+', '{x}', x) for x in found if HOLE in x))
    return exact, pats

if __name__ == '__main__':
    e, p = collect()
    json.dump({'exact': e, 'patterns': p}, sys.stdout, ensure_ascii=False, indent=0)
    print(f'\n{len(e)} phrases, {len(p)} patterns', file=sys.stderr)
