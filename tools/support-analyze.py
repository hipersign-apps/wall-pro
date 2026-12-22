#!/usr/bin/env python3
"""Hipersign support analyzer (22 Dec 2026).

Reads a diagnose file (System -> Support -> Run diagnose) or a Support Pack (Start menu -> Hipersign Support Pack)
and prints what support needs: the machine, what is out of date, the engine crashes and their modules, the Windows
events, health peaks, inputs losing their signal, and the likely causes with what to do.

    python3 tools/support-analyze.py hipersign-diagnose-PC-20261222-0855.zip [--json]
"""
import json, re, sys, zipfile, collections, os

HERE = os.path.dirname(os.path.abspath(__file__))
CATALOGUE = os.path.join(HERE, '..', 'server', 'support', 'versions.json')


ALIAS = {}   # Windows PowerShell 5.1 (Compress-Archive) writes folder names with backslashes


def read(z, name):
    return z.read(ALIAS.get(name, name))


def load(z, name):
    try:
        return json.loads(read(z, name).decode('utf-8-sig'))
    except Exception:
        return None


def ver_cmp(a, b):
    if a.lower().startswith('0x') and b.lower().startswith('0x'):
        try:
            return (int(a, 16) > int(b, 16)) - (int(a, 16) < int(b, 16))
        except ValueError:
            pass
    x = [int(n) for n in re.findall(r'\d+', a)]; y = [int(n) for n in re.findall(r'\d+', b)]
    n = max(len(x), len(y)); x += [0] * (n - len(x)); y += [0] * (n - len(y))
    return (x > y) - (x < y)


def friendly(ver, fmt):
    if fmt != 'nvidia' or '.' not in ver:
        return ver
    d = ver.replace('.', '')
    return f"{int(d[-5:-2])}.{d[-2:]}" if len(d) >= 5 else ver


def check(m, cat):
    """The same rules as the server's VersionCheck (for packs made without the server)."""
    out = []
    for kind in ('graphics', 'capture'):
        seen = set()
        for d in m.get(kind) or []:
            name, ver, inf = d.get('name') or '', d.get('driver') or '', d.get('inf') or ''
            if (name, ver) in seen:
                continue
            seen.add((name, ver))
            rule = next((r for r in cat.get('drivers', []) if r['match'].get('kind') == kind and (
                re.search(r['match'].get('name') or '^$', name, re.I) or (r['match'].get('inf') and re.search(r['match']['inf'], inf, re.I)))), None)
            if not rule:
                continue
            cur = friendly(ver, rule.get('format'))
            if rule.get('status') == 'fail':
                out.append(('fail', kind, name, cur, None, rule.get('why', '')))
            elif rule.get('latest') and ver:
                out.append(('update' if ver_cmp(cur, rule['latest']) < 0 else 'ok', kind, name, cur, rule['latest'], rule.get('url', '')))
    cpu = (m.get('processor') or [{}])[0]
    for r in cat.get('processors', []):
        if re.search(r['match'], cpu.get('name') or '', re.I):
            mc = cpu.get('microcode') or ''
            mb = m.get('motherboard') or {}; bv = (m.get('bios') or {}).get('version') or ''
            bd = next((b for b in cat.get('boards', []) if (b.get('model') or '').lower() == (mb.get('model') or '').lower()), None)
            if not mc and bd and bd.get('microcodeFrom') and bv and ver_cmp(bv, bd['microcodeFrom']['bios']) >= 0:
                mc = bd['microcodeFrom']['microcode'] + ' (from BIOS ' + bv + ')'
            out.append(('warn' if not mc else 'fail' if ver_cmp(mc.split()[0], r['minMicrocode']) < 0 else 'ok', 'processor', cpu.get('name'), mc or '?', r['minMicrocode'], r['why']))
    return out


def main():
    args = [a for a in sys.argv[1:] if not a.startswith('--')]
    if not args:
        print(__doc__); sys.exit(2)
    z = zipfile.ZipFile(args[0])
    for n in z.namelist():
        ALIAS[n.replace('\\', '/')] = n
    names = list(ALIAS)
    m = load(z, 'machine.json') or {}
    cat = json.load(open(CATALOGUE, encoding='utf-8')) if os.path.exists(CATALOGUE) else {}
    vc = load(z, 'version-check.json')
    findings = [(f['status'], f['area'], f['item'], f['current'], f.get('latest'), f['advice']) for f in vc] if vc else check(m, cat)
    logs = []
    for n in sorted(x for x in names if re.match(r'logs/support-.*\.log$', x)):
        logs += read(z, n).decode('utf-8', 'replace').splitlines()
    events = load(z, 'windows-events.json') or m.get('events') or []
    # files from 0.9.248 matched events by id only: drop the ones written by unrelated programs
    want_src = {'File system corrupt (NTFS)': 'ntfs', 'Disk: IO retried': 'disk', 'Disk: bad block': 'disk', 'Disk: paging error': 'disk'}
    events = [e for e in events if e.get('why') not in want_src or want_src[e['why']] in (e.get('source') or '').lower()]
    crashes = [load(z, n) for n in names if n.startswith('crash/') and n.endswith('.json')]
    crashes = [c for c in crashes if c]

    R = {'machine': {}, 'findings': findings, 'causes': []}
    P = print
    P('=' * 78); P('Hipersign support analysis:', os.path.basename(args[0])); P('=' * 78)
    if m:
        c = (m.get('processor') or [{}])[0]
        rows = [('PC', f"{m.get('computer', {}).get('maker', '')} {m.get('computer', {}).get('model', '')}"),
                ('Windows', f"{m.get('computer', {}).get('windows', '')} build {m.get('computer', {}).get('build', '')}"),
                ('Motherboard', f"{m.get('motherboard', {}).get('maker', '')} {m.get('motherboard', {}).get('model', '')}"),
                ('BIOS', f"{m.get('bios', {}).get('version', '')} ({m.get('bios', {}).get('date', '')})"),
                ('Processor', f"{c.get('name', '')} microcode {c.get('microcode', '?')}"),
                ('Memory', f"{m.get('computer', {}).get('memoryGb', '?')} GB")]
        rows += [('Graphics', f"{g.get('name')} {g.get('driver')} ({g.get('driverDate')})") for g in m.get('graphics') or []]
        rows += [('Capture', f"{g.get('name')} {g.get('driver')} ({g.get('driverDate')})") for g in {d.get('name'): d for d in m.get('capture') or []}.values()]
        for k, v in rows:
            P(f"  {k:<12} {v}"); R['machine'][k] = v
    else:
        P('  (no machine information in this file)')

    P('\nDrivers, BIOS, processor:')
    for st, area, item, cur, latest, adv in sorted(findings, key=lambda f: ['fail', 'update', 'warn', 'info', 'ok'].index(f[0]) if f[0] in ['fail', 'update', 'warn', 'info', 'ok'] else 9):
        P(f"  [{st.upper():6}] {area}: {item} {cur}{' -> ' + latest if latest else ''}")
        if st in ('fail', 'update', 'warn'):
            P(f"           {adv[:300]}")

    # Engine stops and crashes
    stops = [l for l in logs if 'Wall engine stopped' in l]
    codes = collections.Counter(re.search(r'exit code ([^;),]+)', l).group(1).split()[0] for l in stops if re.search(r'exit code ([^;),]+)', l))
    mods = collections.Counter(c.get('module') for c in crashes if c.get('module'))
    P(f"\nWall engine: {len(stops)} stop(s) in the support log" + (f", exit codes {dict(codes)}" if codes else ''))
    for c in crashes:
        P(f"  crash record {c.get('time')}: {c.get('code')} in {c.get('module')} +{c.get('offset')} {c.get('what') or ''} (engine {c.get('version')})")
        for l in (c.get('last') or [])[-5:]:
            P(f"     | {l}")
    # Memory dumps: the crashing module and the C++ runtime actually loaded (pip install minidump)
    dumpinfo = {}
    dumps = [n for n in names if n.startswith('crash/') and n.endswith('.dmp')]
    if dumps:
        try:
            import tempfile, struct
            from minidump.minidumpfile import MinidumpFile
            import logging; logging.disable(logging.ERROR)
            for n in dumps[:2]:
                with tempfile.NamedTemporaryFile(suffix='.dmp', delete=False) as t:
                    t.write(read(z, n)); tp = t.name
                md = MinidumpFile.parse(tp)
                dmods = [(x.baseaddress, x.baseaddress + x.size, x.name, x) for x in md.modules.modules]
                def at(a):
                    for b, e, nm, _ in dmods:
                        if b <= a < e:
                            return f"{nm.split(chr(92))[-1]}+{a - b:#x}"
                    return hex(a)
                def ver(x):
                    v = x.versioninfo
                    return f"{v.dwFileVersionMS >> 16}.{v.dwFileVersionMS & 0xffff}.{v.dwFileVersionLS >> 16}.{v.dwFileVersionLS & 0xffff}" if v else '?'
                ex = md.exception.exception_records[0] if md.exception else None
                P(f"  dump {n}: {ex.ExceptionRecord.ExceptionCode.name if ex else '?'} at {at(ex.ExceptionRecord.ExceptionAddress) if ex else '?'}")
                for b, e, nm, x in dmods:
                    if re.search(r'msvcp140\.dll$|vcruntime140\.dll$', nm, re.I):
                        P(f"     loaded {nm} {ver(x)}")
                        if nm.lower().endswith('msvcp140.dll'):
                            dumpinfo['msvcp140'] = ver(x); dumpinfo['msvcp140_path'] = nm
                    if re.search(r'gstmediafoundation', nm, re.I):
                        dumpinfo['mf_plugin'] = True
        except ImportError:
            P('  (install the python package "minidump" to read the memory dumps: pip install minidump)')
        except Exception as e:
            P(f'  (could not read the dump: {e})')
    restarts = [l for l in logs if 'RECOVERY MODE' in l or 'quick crashes' in l]
    if restarts:
        P(f"  control server recovery mode: {len(restarts)} time(s)")

    # Windows events
    evc = collections.Counter(e.get('why') for e in events)
    if evc:
        P('\nWindows events:')
        for why, n in evc.most_common():
            P(f"  {n:4} x {why}")
    app_crash = [e for e in events if str(e.get('id')) == '1000' and re.search('WallEngine|WallPro', e.get('message') or '', re.I)]
    fault_mods = collections.Counter()
    for e in app_crash:
        mm = re.search(r'(?:Faulting module name|Nom du module défaillant)[:\s]+([^,\s]+)', e.get('message') or '')
        if mm:
            fault_mods[mm.group(1)] += 1
    if fault_mods:
        P(f"  WallEngine / WallPro crashes by module: {dict(fault_mods)}")
    mods.update(fault_mods)

    # Health peaks and inputs
    temps_c = [float(x) for l in logs if ' HEALTH ' in l for x in re.findall(r'cpu \d+% (\d+)°C', l)]
    temps_g = [float(x) for l in logs if ' HEALTH ' in l for x in re.findall(r'gpu \d+% (\d+)°C', l)]
    mem = [float(x) for l in logs if ' HEALTH ' in l for x in re.findall(r'memory (\d+)%', l)]
    if temps_c or temps_g or mem:
        P(f"\nHealth peaks: CPU {max(temps_c, default=0):.0f} °C, GPU {max(temps_g, default=0):.0f} °C, memory {max(mem, default=0):.0f}%")
    lost = collections.Counter(re.search(r'INPUT\s+(.+?):', l).group(1) for l in logs if ' INPUT ' in l and re.search(r'→ (nosignal|error)', l) and re.search(r'INPUT\s+(.+?):', l))
    if lost:
        P('Inputs that lost their signal: ' + ', '.join(f"{k} x{v}" for k, v in lost.most_common(10)))
    hw = [l for l in logs if ' HW ' in l]
    if hw:
        P('Hardware and driver changes:'); [P('  ' + l) for l in hw[-10:]]

    # Likely causes
    C = R['causes']
    def cause(t):
        C.append(t)
    vcr = dumpinfo.get('msvcp140') or (m.get('software') or {}).get('vcRuntime') or ''
    if vcr and ver_cmp(vcr, '14.40') < 0 and (dumpinfo.get('mf_plugin') or any(re.search('msvcp140', k or '', re.I) for k in mods)):
        cause(f"The Microsoft C++ runtime in use is {vcr}{' (' + dumpinfo['msvcp140_path'] + ')' if dumpinfo.get('msvcp140_path') else ''}: too old for the GStreamer plugins (they need 14.40 or newer). "
              "This is the crash in MSVCP140.dll. Install the newest Visual C++ Redistributable x64 (https://aka.ms/vc14/vc_redist.x64.exe); Wall Pro 0.9.251 and newer also carry their own copy.")
    if any(f[0] == 'fail' and f[1] in ('Processor', 'processor') for f in findings):
        cause('Intel 13th/14th gen processor without microcode 0x12F: random access violations and crashes. Update the BIOS (Intel Default Settings); if crashes stay, ask Intel for a replacement processor.')
    if evc.get('Hardware error (processor, memory or PCIe)'):
        cause(f"{evc['Hardware error (processor, memory or PCIe)']} WHEA hardware error(s): processor, memory or a PCIe card (capture or graphics). Update the BIOS, reseat the cards, test the memory, check the PSU.")
    if evc.get('Unexpected restart or power loss (Kernel-Power 41)') or evc.get('Blue screen (BugCheck)'):
        cause('Unexpected restarts / blue screens: power supply, overheating, or a driver (often the capture or graphics driver). Check the UPS and PSU, update drivers and BIOS.')
    if evc.get('Display driver stopped responding and recovered (TDR)'):
        cause('The graphics driver reset itself (TDR): update the graphics driver; check the card is seated and its temperature.')
    if any(re.search(r'mw|magewell|procap', k or '', re.I) for k in mods):
        cause('Crashes inside the Magewell driver: install the newest Pro Capture driver and firmware; update the BIOS (Magewell KB: multi-channel cards and motherboards).')
    if any(re.search(r'^nv|nvwgf|nvd3d|nvldumd', k or '', re.I) for k in mods):
        cause('Crashes inside the NVIDIA driver: install the newest Production Branch driver (clean install).')
    if any(re.search(r'mfreadwrite|mfplat|mfcore|ksproxy', k or '', re.I) for k in mods):
        cause('Crashes in Windows Media Foundation (capture path): update the capture driver; close other programs using the card (OBS, Teams, Camera).')
    if any(re.search(r'^gst|libgst', k or '', re.I) for k in mods):
        cause('Crashes in GStreamer (video decoding): note which source was playing (last log lines) and send the file to Hipersign development.')
    if not any(c.startswith('The Microsoft C++ runtime') for c in C) and (any(re.search(r'WallEngine|ucrtbase|ntdll|KERNELBASE', k or '', re.I) for k in mods) or codes.get('0xC0000409')):
        cause('Crashes in the engine itself: send this file with the memory dumps (crash/*.dmp) to Hipersign development.')
    if max(temps_c, default=0) >= 95 or max(temps_g, default=0) >= 90:
        cause('Overheating: clean the fans and filters, check the rack airflow.')
    if lost and max(lost.values()) >= 10:
        cause('An input loses its signal often: check the HDMI cable and the source PC (sleep, resolution changes), and lock the input EDID (Sources → the input → EDID).')
    if any(f[0] == 'update' for f in findings):
        cause('Out-of-date drivers or BIOS (above): update them first; many crashes go away with the newest Magewell and graphics drivers and BIOS.')
    P('\nLikely causes and what to do:')
    for i, t in enumerate(C or ['Nothing stands out. Read the last lines of the support log around the problem time.'], 1):
        P(f"  {i}. {t}")
    if '--json' in sys.argv:
        print(json.dumps(R, indent=1))


if __name__ == '__main__':
    main()
