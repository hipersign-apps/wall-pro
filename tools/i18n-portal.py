# 24 Dec 2026: the cloud portal (signpro.hipersign.com, cloud-portal/) in Arabic and Chinese, like the console. It is a
# separate web server, so it gets a copy of console/i18n.js and dictionaries with only the words it uses, made from the
# console's dictionaries (console/i18n/ar.json, zh.json: one place for every translation).
#   python3 tools/i18n-portal.py           write cloud-portal/wwwroot/i18n.js and i18n/{ar,zh}.json
#   python3 tools/i18n-portal.py --check   fail if they are not up to date (the build runs this)
import importlib.util, json, os, re, sys
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
spec = importlib.util.spec_from_file_location('ex', os.path.join(ROOT, 'tools', 'i18n-extract.py')); ex = importlib.util.module_from_spec(spec); spec.loader.exec_module(ex)
found = set(); ex.from_html(open(os.path.join(ROOT, 'cloud-portal/wwwroot/index.html'), encoding='utf8').read(), found)
exact = {x for x in found if ex.HOLE not in x}; pats = {re.sub(ex.HOLE + '+', '{x}', x) for x in found if ex.HOLE in x}
out = {'cloud-portal/wwwroot/i18n.js': open(os.path.join(ROOT, 'console/i18n.js'), encoding='utf8').read()}
for l in ('ar', 'zh'):
    d = json.load(open(os.path.join(ROOT, 'console/i18n', l + '.json'), encoding='utf8'))
    e = {k: v for k, v in d['exact'].items() if k in exact}
    p = {k: v for k, v in d['patterns'].items() if k in pats}
    # a pattern's {x} value is also looked up in the exact words: keep the short ones the portal shows in patterns
    out['cloud-portal/wwwroot/i18n/' + l + '.json'] = json.dumps({'exact': dict(sorted(e.items())), 'patterns': dict(sorted(p.items()))}, ensure_ascii=False, indent=0)
bad = []
for f, t in out.items():
    path = os.path.join(ROOT, f)
    if '--check' in sys.argv:
        if not os.path.exists(path) or open(path, encoding='utf8').read() != t: bad.append(f)
    else:
        os.makedirs(os.path.dirname(path), exist_ok=True); open(path, 'w', encoding='utf8').write(t)
if bad: print('out of date (run python3 tools/i18n-portal.py):', ', '.join(bad)); sys.exit(1)
print('cloud portal languages ' + ('up to date' if '--check' in sys.argv else 'written'))
