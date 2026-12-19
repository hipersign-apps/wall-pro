#!/usr/bin/env python3
# 19 Dec 2026: fails when the console or a public page has an English phrase with no Arabic or Chinese translation.
# Phrases that should stay as they are (names, addresses, code, search keywords, sample data) are listed in
# console/i18n/keep-english.json. When this fails: add the phrase to console/i18n/ar.json and zh.json ("exact", or
# "patterns" with {x} for a changing part), or, if it must stay in English, to keep-english.json.
import json, os, sys, importlib.util
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
spec = importlib.util.spec_from_file_location('ex', os.path.join(ROOT, 'tools', 'i18n-extract.py')); ex = importlib.util.module_from_spec(spec); spec.loader.exec_module(ex)
exact, pats = ex.collect()
keep = json.load(open(os.path.join(ROOT, 'console/i18n/keep-english.json'), encoding='utf8'))
keep = set(keep['exact']) | set(keep['patterns'])
fails = 0
for lang in ('ar', 'zh'):
    d = json.load(open(os.path.join(ROOT, f'console/i18n/{lang}.json'), encoding='utf8'))
    miss = [x for x in exact if x not in d['exact'] and x not in keep] + [x for x in pats if x not in d['patterns'] and x not in keep]
    print(f'{lang}: {len(exact) + len(pats) - len(miss)} of {len(exact) + len(pats)} phrases covered ({len(d["exact"])} words and {len(d["patterns"])} patterns in the dictionary)')
    for x in miss[:40]: print(f'  missing in {lang}: {x!r}')
    if len(miss) > 40: print(f'  … and {len(miss) - 40} more')
    fails += len(miss)
print('ALL OK' if not fails else f'{fails} untranslated'); sys.exit(1 if fails else 0)
