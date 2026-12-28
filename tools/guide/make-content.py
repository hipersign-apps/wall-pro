# 24 Dec 2026: makes console/guide/content.ar.js and content.zh.js from tools/guide/src/content.<lang>.js.
# In the source, a console label is written in English between ⟦ and ⟧, for example ⟦Add screen⟧. It is replaced by the
# console's own translation of that label (console/i18n/<lang>.json, the same exact words and patterns the console
# uses), so the guide always says what the screen says. Labels with no translation stop the build and are listed.
# Usage: python3 tools/guide/make-content.py [--check]   (--check: fails if a made file is out of date)
import json, os, re, sys
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SRC = os.path.join(ROOT, 'tools', 'guide', 'src'); G = os.path.join(ROOT, 'console', 'guide'); I = os.path.join(ROOT, 'console', 'i18n')

def translator(lang):
    d = json.load(open(os.path.join(I, lang + '.json'), encoding='utf-8')); exact = d.get('exact', {}); pats = []
    for k, v in d.get('patterns', {}).items():   # the same matching as console/i18n.js
        parts = re.split(r'(\{n\}|\{x\})', k)
        rx = ''.join(r'([-+]?\d+(?:[.,:]\d+)*)' if p == '{n}' else '(.+?)' if p == '{x}' else re.escape(p) for p in parts)
        pats.append((re.compile('^' + rx + '$'), v, len(''.join(p for p in parts if p and p[0] != '{'))))
    pats.sort(key=lambda x: -x[2])
    def tr(s):
        if s in exact: return exact[s]
        for rx, out, _ in pats:
            m = rx.match(s)
            if m: return re.sub(r'\{(\d)\}', lambda g: exact.get(m.group(int(g.group(1))), m.group(int(g.group(1)))), out)
        return None
    return tr

# 28 Dec 2026: Queue Pro's pages have their own words (console/queue/i18n-queue.js, English -> [Arabic, Chinese]); its guide
# looks there first, then in the console's.
_Q = None
def queue_tr(lang, base):
    global _Q
    if _Q is None:
        import subprocess
        _Q = json.loads(subprocess.run(['node', '-e', "const fs=require('fs');eval(fs.readFileSync(process.argv[1],'utf8').replace('const I18NQ','globalThis.I18NQ'));console.log(JSON.stringify(I18NQ))", os.path.join(ROOT, 'console', 'queue', 'i18n-queue.js')], capture_output=True, text=True, check=True).stdout)
    i = 0 if lang == 'ar' else 1
    return lambda s: (_Q[s][i] if s in _Q and _Q[s][i] else base(s))

# 28 Dec 2026: Way Pro's pages and kiosk have their own words (console/way/admin-text.js and text.js, [en, ar, zh, ...] per
# word); its guide looks there first, then in the console's.
_W = None
def way_tr(lang, base):
    global _W
    if _W is None:
        import subprocess
        js = ("global.window=global;require(process.argv[1]);require(process.argv[2]);const o={};"
              "for(const v of Object.values(WayAdmin.A))if(v[0]&&!(v[0] in o))o[v[0]]=[v[1],v[2]];"
              "const K=WayText.K||{};for(const v of Object.values(K))if(Array.isArray(v)&&v[0]&&!(v[0] in o))o[v[0]]=[v[1],v[2]];console.log(JSON.stringify(o))")
        _W = json.loads(subprocess.run(['node', '-e', js, os.path.join(ROOT, 'console', 'way', 'admin-text.js'), os.path.join(ROOT, 'console', 'way', 'text.js')], capture_output=True, text=True, check=True).stdout)
    i = 0 if lang == 'ar' else 1
    return lambda s: (_W[s][i] if s in _W and _W[s][i] else base(s))

# 28 Dec 2026: Net Pro is a program of its own; its words are in its web/strings.txt (key|English|Arabic|Chinese), copied
# here as tools/guide/net/netpro-strings.txt by tools/guide/net/capture.sh. Its guide looks only there.
_N = None
def net_tr(lang, base):
    global _N
    if _N is None:
        _N = {}
        for line in open(os.path.join(ROOT, 'tools', 'guide', 'net', 'netpro-strings.txt'), encoding='utf-8'):
            p = line.rstrip('\n').split('|')
            if len(p) >= 4 and p[1] and p[1] not in _N: _N[p[1]] = [p[2], p[3]]
    i = 0 if lang == 'ar' else 1
    return lambda s: (_N[s][i] if s in _N and _N[s][i] else None)

check = '--check' in sys.argv; bad = []; stale = []
# 26 Dec 2026: every product's guide: tools/guide/src/content.<lang>.js → console/guide/, and
# tools/guide/src/wall/content.<lang>.js → console/guide/wall/ (Wall Pro).
# Also the Wall Pro live guide's words: tools/guide/src/wall/live-text.<lang>.js → console/guide/wall/live-text-<lang>.js.
JOBS = [(sub, lang, f'content.{lang}.js', f'content.{lang}.js') for sub in ('', 'wall', 'meet', 'book', 'queue', 'way', 'net') for lang in ('ar', 'zh')] + [(sub, lang, f'live-text.{lang}.js', f'live-text-{lang}.js') for sub in ('wall', 'meet', 'book', 'queue', 'way', 'net') for lang in ('ar', 'zh')]
for sub, lang, sname, dname in JOBS:
    src = os.path.join(SRC, sub, sname)
    if not os.path.exists(src): continue
    s = open(src, encoding='utf-8').read(); tr = translator(lang); tr = queue_tr(lang, tr) if sub == 'queue' else way_tr(lang, tr) if sub == 'way' else net_tr(lang, tr) if sub == 'net' else tr; miss = []
    def rep(m):
        k = m.group(1).replace("\\'", "'"); t = tr(k)
        if t is None: miss.append(k); return k
        return t.replace("'", "\\'")
    out = re.sub(r'⟦([^⟧]+)⟧', rep, s)
    rel = (sub + '/' if sub else '') + dname; srel = (sub + '/' if sub else '') + sname
    out = '// Made by tools/guide/make-content.py from tools/guide/src/' + srel + ': do not edit here.\n' + out
    if miss: bad += [f'{sub or "sign"} {lang}: no console translation for “{x}”' for x in sorted(set(miss))]
    dst = os.path.join(G, sub, dname)
    if check:
        if not os.path.exists(dst) or open(dst, encoding='utf-8').read() != out: stale.append(f'{lang}: console/guide/{rel} is out of date (run tools/guide/make-content.py)')
    elif not miss:
        open(dst, 'w', encoding='utf-8').write(out); print(f'{lang}: {rel} made')
print('\n'.join(bad + stale) or 'guide texts match the console labels')
sys.exit(1 if bad or stale else 0)
