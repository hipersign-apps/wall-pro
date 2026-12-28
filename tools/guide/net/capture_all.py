# 28 Dec 2026: takes the pictures of the Net Pro user guide (console/guide/net/) from Net Pro's own sample network
# (netpro -demo: "Sample Trading Co.", invented devices, incidents and traffic; nothing in it is real). Every picture is
# Net Pro's real page, in the guide's language. Each picture records where its numbered call-outs are (meta.json); a
# call-out that no longer finds its button fails the check.
# Usage (from capture.sh): GUIDE_PRODUCT=net GUIDE_LANG=en python3 tools/guide/net/capture_all.py [picture names]
import sys, os, json
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
sys.path.insert(0, os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'book'))
import cap
from cap import *
from shots import clip_shot, Box
B = os.environ.get('NETPRO_URL', 'http://127.0.0.1:9095'); FRESH = os.environ.get('NETPRO_FRESH', 'http://127.0.0.1:9096')
STR = {}
for line in open(os.environ.get('NETPRO_STRINGS', '/home/claude/net-pro/web/strings.txt'), encoding='utf-8'):
    p = line.rstrip('\n').split('|')
    if len(p) >= 4: STR[p[0]] = p[1:4]
DEMO = [s.replace("'", "\\'") for s in STR['ui.demo']]
SCRUB = """() => { const d = %s; document.querySelectorAll('p.demo').forEach(e => { if (d.includes(e.textContent.trim())) e.remove() });
  const w = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);   // the invented server's own address, as a customer's server would show it
  for (let n; (n = w.nextNode());) { const t = n.nodeValue.replace(/(https?:\\/\\/)(127\\.0\\.0\\.1|localhost):\\d+/g, 'https://10.20.1.9:8443'); if (t !== n.nodeValue) n.nodeValue = t; }
  document.querySelectorAll('[data-copy]').forEach(e => e.dataset.copy = e.dataset.copy.replace(/(127\\.0\\.0\\.1|localhost):\\d+/, '10.20.1.9:8443')); }""" % json.dumps(STR['ui.demo'], ensure_ascii=False)
def S(pg): pg.evaluate(SCRUB)
def ngo(pg, h, wait=2200):
    pg.set_viewport_size({'width': 1440, 'height': 900}); pg.evaluate("h => { if (location.hash === '#' + h) location.hash = ''; location.hash = h }", h); pg.wait_for_timeout(wait); pg.mouse.move(2, 2); S(pg)
def full(pg, name, sels, cap_h=2400):   # the whole page, as tall as it is, so nothing is cut and no empty space is left below
    h = pg.evaluate("() => Math.ceil(document.querySelector('main').scrollHeight)")
    pg.set_viewport_size({'width': 1440, 'height': max(900, min(h, cap_h))}); pg.wait_for_timeout(700); S(pg); pg.mouse.move(2, 2); shot(pg, name, sels); pg.set_viewport_size({'width': 1440, 'height': 900})
def page(pg, name, sels): S(pg); shot(pg, name, sels)
def dlg(pg, name, sels):
    pg.wait_for_timeout(700); pg.evaluate("() => { document.activeElement && document.activeElement.blur(); const d = document.querySelector('dialog[open]'); d.style.maxHeight = 'none'; d.style.overflow = 'visible'; d.querySelectorAll('*').forEach(e => { if (getComputedStyle(e).overflowY === 'auto') { e.style.maxHeight = 'none'; e.style.overflow = 'visible' } }) }")
    h = pg.evaluate("() => document.querySelector('dialog[open]').getBoundingClientRect().height")
    if h + 80 > pg.viewport_size['height']: pg.set_viewport_size({'width': 1440, 'height': int(h + 120)}); pg.wait_for_timeout(500)
    S(pg); pg.add_style_tag(content='dialog::backdrop{background:#e9ecf3!important}'); pg.wait_for_timeout(200)
    clip_shot(pg, name, pg.locator('dialog[open]'), sels, pad=16); pg.keyboard.press('Escape'); pg.wait_for_timeout(400); pg.set_viewport_size({'width': 1440, 'height': 900})
def tab(pg, t, wait=1300): ngo(pg, 'setup'); pg.click(f'[data-a="set:ss:{t}"]'); pg.wait_for_timeout(wait); pg.mouse.move(2, 2); S(pg)
def first_inc(pg, word):   # incident ids change at every start of the sample network
    ngo(pg, 'incidents'); return pg.evaluate("w => { const a = [...document.querySelectorAll('a.row[href^=\"#incident-\"]')].find(a => a.textContent.includes(w)); return a ? a.getAttribute('href').slice(1) : '' }", word)
def sign_in(pg):
    pg.goto(B + '/'); pg.evaluate(f"() => {{ localStorage.setItem('np.lang', '{LANG}'); localStorage.setItem('np.theme', 'light') }}"); pg.reload(); pg.wait_for_timeout(1500)
    pg.fill('input[name=Name]', 'demo'); pg.fill('input[name=Pass]', 'demo-demo-demo'); pg.keyboard.press('Enter'); pg.wait_for_timeout(2500)
only = sys.argv[1:]
def want(n): return not only or n in only
with sync_playwright() as p:
    b = p.chromium.launch(executable_path='/usr/bin/google-chrome', args=['--no-sandbox'])
    if want('signin'):
        c = b.new_context(viewport={'width': 1440, 'height': 900}); q = c.new_page()
        q.goto(B + '/'); q.evaluate(f"() => {{ localStorage.setItem('np.lang', '{LANG}'); localStorage.setItem('np.theme', 'light') }}"); q.reload(); q.wait_for_timeout(1800); S(q)
        clip_shot(q, 'signin', q.locator('form').first, [('Name', 'input[name=Name]'), ('Password', 'input[name=Pass]'), ('Language', 'form [data-l], form button[type=button] >> nth=0'), ('Sign in', 'form button.main, form button[type=submit] >> nth=-1')], pad=40); c.close()
    if want('first-start'):   # a Net Pro that was never set up (capture.sh starts one with an empty data folder)
        c = b.new_context(viewport={'width': 1440, 'height': 900}); q = c.new_page()
        q.goto(FRESH + '/'); q.evaluate(f"() => {{ localStorage.setItem('np.lang', '{LANG}'); localStorage.setItem('np.theme', 'light') }}"); q.reload(); q.wait_for_timeout(1800); S(q)
        clip_shot(q, 'first-start', q.locator('form').first, [('Language', '[data-l] >> nth=0'), ('Company name', 'input[name=Org]'), ('Kind of business', 'select[name=Industry]'), ('Your name', 'input[name=Name]'), ('Password', 'input[name=Pass]'), ('Start', 'form button.main, form button[type=submit] >> nth=-1')], pad=40); c.close()
    ctx = b.new_context(viewport={'width': 1440, 'height': 900}); pg = ctx.new_page(); pg.set_default_timeout(8000); pg.errs = []; pg.on('pageerror', lambda e: pg.errs.append(str(e)))
    sign_in(pg)
    if want('screens'):   # the home page and PDF cover picture
        ngo(pg, 'overview', 2600); page(pg, 'screens', [])
    if want('console'):
        ngo(pg, 'overview'); page(pg, 'console', [('The pages', 'a[href="#overview"]'), ('Ask about your network', 'input[name=q]'), ('Language', '[data-a=lang]'), ('Light or dark', '[data-a=theme]'), ('Your account', '[data-a=account]'),
            ('Today in one line', 'h1.brief'), ('Settings', 'nav a[href="#setup"], a[href="#setup"] >> nth=0'), ('Help', 'a[href="#help"] >> nth=0')])
    if want('overview'):
        ngo(pg, 'overview'); full(pg, 'overview', [('Online devices', '.figs a >> nth=0'), ('Open incidents', '.figs a >> nth=1'), ('Blocked addresses', '.figs a >> nth=2'), ('Security score', '.figs a >> nth=3'),
            ('Block or not', '[data-a^="approve:"] >> nth=0'), ('Open incidents', 'main a.row[href^="#incident-"] >> nth=0'), ('Sites and their devices', 'a.tile >> nth=0'), ('Looking ahead', 'h2 >> nth=3')])
    if want('incidents'):
        ngo(pg, 'incidents'); page(pg, 'incidents', [('Open, faults, security, closed', '[data-a="set:if:open"]'), ('An incident', 'a.row[href^="#incident-"] >> nth=0'), ('Export list', '[data-a="export:incidents"]')])
    if want('incident'):
        i = first_inc(pg, 'Accounts-PC-07'); ngo(pg, i); full(pg, 'incident', [('I am on it', '[data-a="inc:ack"]'), ('Close', '[data-a="inc:close"]'), ('Add a note', '[data-a="inc:note"]'), ('What it means', 'h2 >> nth=0'), ('What to do', 'h2 >> nth=1'),
            ('Block it, or not', '[data-a^="approve:"] >> nth=0'), ('Timeline', 'h2 >> nth=3'), ('The device', 'a.row[href^="#device-"] >> nth=0')])
    if want('incident-fault'):
        i = first_inc(pg, 'Camera-Gate-2'); ngo(pg, i); full(pg, 'incident-fault', [('I am on it', '[data-a="inc:ack"]'), ('What it means', 'h2 >> nth=0'), ('What to do', 'h2 >> nth=1'), ('The device', 'a.row[href^="#device-"] >> nth=0')])
    if want('devices'):
        ngo(pg, 'devices'); page(pg, 'devices', [('Search the network', '[data-a=scan]'), ('Add a device', '[data-a=adddev]'), ('Export list', '[data-a="export:devices"]'), ('Find a device', 'input.inp'), ('New, down, needs attention, kinds', '[data-a="set:df:new"]'),
            ('A device that does not answer', 'tr[data-a="go:device-d22"]'), ('A new device', 'tr[data-a="go:device-d30"]')])
    if want('device'):
        ngo(pg, 'device-d06', 2600); full(pg, 'device', [('Check now', '[data-a=checknow]'), ('Edit', '[data-a=editdev]'), ('Pause', '[data-a=pausedev]'), ('Delete', '[data-a=deldev]'), ('Readings', 'main [data-a^="set:dk:"] >> nth=0'), ('24 hours, 7 days, 30 days', '[data-a="set:dh:24"]'),
            ('Service checks', '[data-a=addcheck]'), ('Settings copies', '[data-a=copyconf]')])
    if want('device-new'):
        ngo(pg, 'device-d30', 2600); page(pg, 'device-new', [('Approve', '[data-a=approvedev]'), ('Edit', '[data-a=editdev]')])
    if want('add-device'):
        ngo(pg, 'devices'); pg.click('[data-a=adddev]'); dlg(pg, 'add-device', [('IP address', 'dialog [name=ip]'), ('Name', 'dialog [name=name]'), ('Type', 'dialog [name=type]'), ('Checked from', 'dialog [name=probe]'), ('Site', 'dialog [name=site]')])
    if want('edit-device'):
        ngo(pg, 'device-d02', 2600); pg.click('[data-a=editdev]'); pg.wait_for_timeout(800)
        pg.evaluate("() => { const s = document.querySelector('dialog [name=snmp], dialog [name=SNMP]'); if (s && s.tagName === 'SELECT') { s.value = [...s.options].map(o => o.value).find(v => /3/.test(v)) || s.value; s.dispatchEvent(new Event('change', {bubbles: true})) } }")
        dlg(pg, 'edit-device', [('Name', 'dialog [name=name]'), ('Important', 'dialog input[type=checkbox] >> nth=0'), ('SNMP', 'dialog select >> nth=1')])
    if want('add-check'):
        ngo(pg, 'device-d07', 2600); pg.click('[data-a=addcheck]'); dlg(pg, 'add-check', [('Kind of check', 'dialog select >> nth=0'), ('What to check', 'dialog input[type=text] >> nth=0')])
    if want('map'):
        ngo(pg, 'map', 2600); full(pg, 'map', [('Internet line', 'a[href="#device-d01"]'), ('Main switch', 'a[href="#device-d02"]'), ('A device that does not answer', 'a[href="#device-d22"]'), ('A new device', 'a[href="#device-d30"]'), ('Another site', 'a[href="#device-d26"]')], 1500)
    if want('security'):
        ngo(pg, 'security', 2600); full(pg, 'security', [('Check now', '[data-a=checkup]'), ('Report for the owner', '[data-a=checkrep]'), ('The score', 'main .card >> nth=0'), ('What to improve', 'h2 >> nth=0'), ('Doors open to the internet', 'h2 >> nth=1'), ('Attacks and suspicions', 'h2 >> nth=2')])
    if want('blocks'):
        ngo(pg, 'blocks'); page(pg, 'blocks', [('Block an address', '[data-a=addblock]'), ('Release all', '[data-a=releaseall]'), ('Waiting for you', '[data-a^="approve:"] >> nth=0'), ('Do not block', '[data-a^="dismiss:"] >> nth=0'), ('Release', '[data-a^="release:"] >> nth=0')])
    if want('block-address'):
        ngo(pg, 'blocks'); pg.click('[data-a=addblock]'); dlg(pg, 'block-address', [('IP address', 'dialog [name=IP]'), ('For how many hours', 'dialog [name=Hours]'), ('Reason', 'dialog [name=Reason]'), ('Block it', 'dialog button.main')])
    if want('traffic'):
        ngo(pg, 'traffic', 2600); full(pg, 'traffic', [('1 hour, 24 hours, 7 days', '[data-a="set:th:24"]'), ('Who', 'h2 >> nth=0'), ('For what', 'h2 >> nth=1'), ('Sent to the internet', 'h2 >> nth=2'), ('Largest connections', 'h2 >> nth=3')])
    if want('logs'):
        ngo(pg, 'logs', 2600); pg.set_viewport_size({'width': 1440, 'height': 1300}); pg.wait_for_timeout(600); S(pg)
        shot(pg, 'logs', [('Search in messages', 'input.inp'), ('All, or serious only', '[data-a="set:ls:4"]'), ('Where the messages come from', 'main .card >> nth=0'), ('A message', '.card.logs > div >> nth=0')]); pg.set_viewport_size({'width': 1440, 'height': 900})
    if want('reports'):
        ngo(pg, 'reports'); page(pg, 'reports', [('Make a report', '[data-a=makerep]'), ('Open', 'a[href^="#report-"]'), ('Delete', '[data-a^="delrep:"]')])
    if want('make-report'):
        ngo(pg, 'reports'); pg.click('[data-a=makerep]'); dlg(pg, 'make-report', [('Type', 'dialog [name=Kind]'), ('Report language', 'dialog [name=Lang]'), ('Make a report', 'dialog button.main')])
    if want('report'):
        ngo(pg, 'reports'); r = pg.get_attribute('a[href^="#report-"]', 'href'); ngo(pg, r[1:], 3500); page(pg, 'report', [('Back to reports', 'a[href="#reports"].btn'), ('The report', '#rep')])
    if want('ask'):
        ngo(pg, 'overview'); pg.fill('input[name=q]', STR['ask.s1'][['en', 'ar', 'zh'].index(LANG)]); pg.keyboard.press('Enter'); pg.wait_for_timeout(2500); pg.mouse.move(2, 2); S(pg)
        clip_shot(pg, 'ask', Box(240, 0, 1200, min(900, pg.evaluate("() => document.querySelector('#ans').getBoundingClientRect().bottom + 10"))), [('Your question', 'input[name=q]'), ('The answer', '#ans p >> nth=0'), ('Details', '#ans a.main'), ('Other questions', '#ans button[data-a^="ask:"] >> nth=0'), ('Done', '[data-a=closeans]')], pad=0)
        pg.click('[data-a=closeans]')
    S1 = [('This box, company, licence, sites', '[data-a="set:ss:box"]')]
    if want('set-box'):
        tab(pg, 'box'); full(pg, 'set-box', S1 + [('How the box is connected', 'select[name=mode]'), ('Ports', 'select[name=manage]'), ('Address', 'input[name=dhcp]'), ('Name and time zone', 'input[name=name]'), ('Use these settings', '[data-a=boxnet]'),
            ('Remote help', '[data-a=boxsupport]'), ('Restart, switch off', '[data-a="boxdo:restart"]')])
    if want('set-company'):
        tab(pg, 'company'); page(pg, 'set-company', [('Company name', 'input[name=org]'), ('Language', 'select[name=lang]'), ('Kind of business', 'select[name=industry]'), ('Save', '[data-a=saveset]')])
    if want('set-sites'):
        tab(pg, 'sites'); page(pg, 'set-sites', [('A site and its probe', '[data-a="editsite:p1"]'), ('New join code', '[data-a="sitecode:p1"]'), ('Add a site', '[data-a="editsite:"]')])
    if want('add-site'):
        tab(pg, 'sites'); pg.click('[data-a="editsite:"]'); dlg(pg, 'add-site', [('Name', 'dialog [name=Name]'), ('Networks to search', 'dialog [name=Nets]'), ('Address of this server', 'dialog [name=URL]')])
    if want('set-search'):
        tab(pg, 'search'); page(pg, 'set-search', [('Networks to search', 'main textarea >> nth=0'), ('Search again every', 'input[name="scan.every"]'), ('SNMP community words', 'input[name="scan.comms"]'), ('Gentle mode', 'input[name="scan.gentle"]')])
    if want('set-monitor'):
        tab(pg, 'monitor'); page(pg, 'set-monitor', [('Check every', 'input[name="monitor.every"]'), ('Misses before a warning', 'input[name="monitor.fails"]'), ('Processor, memory, storage', 'input[name="monitor.cpu"]'), ('Certificate days', 'input[name="monitor.certdays"]'), ('Keep history', 'input[name="monitor.keepdays"]')])
    if want('set-collect'):
        tab(pg, 'collect'); page(pg, 'set-collect', [('Logs (syslog)', 'input[name="collect.syslog"]'), ('NetFlow, IPFIX', 'input[name="collect.flow"]'), ('sFlow', 'input[name="collect.sflow"]'), ('SNMP traps', 'input[name="collect.trap"]'), ('Mirror port', 'input[name="collect.sniff"]')])
    if want('set-detect'):
        tab(pg, 'detect'); full(pg, 'set-detect', [('Scans', 'input[name="detect.scanports"]'), ('Password guessing', 'input[name="detect.logins"]'), ('Uploads, floods', 'input[name="detect.uploadmb"]'), ('What is switched on', 'h3 >> nth=0')])
    if want('set-blocking'):
        tab(pg, 'blocking'); full(pg, 'set-blocking', [('Only warn, suggest, automatic', 'select[name="block.mode"]'), ('How sure', 'input[name="block.conf"]'), ('How long', 'input[name="block.hours"]'), ('Never block', 'main textarea >> nth=0'), ('Block list link', '[data-a="token:feed"]')])
    if want('set-fw'):
        tab(pg, 'fw'); page(pg, 'set-fw', [('Test', '[data-a="testfw:fw1"]'), ('Edit', '[data-a="editfw:fw1"]'), ('Add a firewall', '[data-a="editfw:"]')])
    if want('add-fw'):
        tab(pg, 'fw'); pg.click('[data-a="editfw:"]'); dlg(pg, 'add-fw', [('Type', 'dialog [name=type]'), ('Address', 'dialog [name=url]'), ('Password or token', 'dialog [name=pass]'), ('Address group', 'dialog [name=list]')])
    if want('set-warn'):
        tab(pg, 'warn'); page(pg, 'set-warn', [('A channel', '[data-a="testch:ch1"]'), ('Add a channel', '[data-a="editch:"]'), ('Quiet hours', 'input[name="notify.quietfrom"]'), ('Tell the next person', 'input[name="notify.escalate"]')])
    if want('add-channel'):
        tab(pg, 'warn'); pg.click('[data-a="editch:"]'); dlg(pg, 'add-channel', [('Type', 'dialog [name=type]'), ('Mail server or webhook', 'dialog [name=host]'), ('Sign-in', 'dialog [name=user]'), ('To', 'dialog [name=to]'), ('From this severity', 'dialog [name=minsev]'),
            ('Language', 'dialog [name=lang]'), ('Quiet hours, only when nobody answered', 'dialog [name=quiet]')])
    if want('set-maint'):
        tab(pg, 'maint'); pg.click('[data-a=addmaint]'); pg.wait_for_timeout(700); dlg(pg, 'plan-work', [('Name', 'dialog [name=name]'), ('From', 'dialog [name=from]'), ('To', 'dialog [name=to]')])
    if want('set-ai'):
        tab(pg, 'ai'); page(pg, 'set-ai', [('Model address', 'input[name="ai.url"]'), ('Model name', 'input[name="ai.model"]'), ('Key', 'input[name="ai.key"]'), ('Test', '[data-a=testai]')])
    if want('set-reports'):
        tab(pg, 'reports'); page(pg, 'set-reports', [('Daily, weekly, monthly', 'input[name="report.daily"]'), ('At this hour', 'input[name="report.hour"]'), ('Language', 'select[name="report.lang"]')])
    if want('set-wall'):
        tab(pg, 'wall'); page(pg, 'set-wall', [('The wall screen link', 'main .linkrow .link'), ('New link', '[data-a="token:wall"]')])
    if want('wall'):
        tab(pg, 'wall'); url = pg.text_content('main .linkrow .link').strip()
        c = b.new_context(viewport={'width': 1920, 'height': 1080}); q = c.new_page(); q.goto(B + '/wall/' + url.split('/wall/')[1]); q.evaluate(f"() => localStorage.setItem('np.lang', '{LANG}')"); q.reload(); q.wait_for_timeout(4000); q.screenshot(path=f'{OUT}/wall.png'); META['wall'] = {'marks': [], 'w': 1920, 'h': 1080}; print('shot wall'); c.close()
    if want('set-users'):
        tab(pg, 'users'); page(pg, 'set-users', [('A person', '[data-a="apikey:demo"]'), ('Add a person', '[data-a=adduser]'), ('Two-step sign-in for everybody', 'input[name=twostep]')])
    if want('add-person'):
        tab(pg, 'users'); pg.click('[data-a=adduser]'); dlg(pg, 'add-person', [('Name', 'dialog [name=Name]'), ('Password', 'dialog [name=Pass]'), ('Role', 'dialog [name=Role]'), ('Language', 'dialog [name=Lang]')])
    if want('set-backup'):
        tab(pg, 'backup'); page(pg, 'set-backup', [('Make a backup', '[data-a=backup]'), ('Use a backup', '[data-a=restore]')])
    if want('set-licence'):
        tab(pg, 'licence'); page(pg, 'set-licence', [('Machine ID', 'h3 >> nth=0'), ('Activate online', '[data-a="lic:activate"]'), ('Add a licence key', '[data-a="lic:key"]'), ('No internet?', '[data-a="lic:request"]')])
    if want('set-update'):
        tab(pg, 'update'); page(pg, 'set-update', [('Choose an update file', '[data-a="pick:update"]')])
    if want('set-audit'):
        tab(pg, 'audit'); full(pg, 'set-audit', [('Who did what', 'h2 >> nth=0')], 1400)
    if want('help'):
        ngo(pg, 'help'); page(pg, 'help', [('User guide and live guide', 'main section.card a.main'), ('Topics', 'main details >> nth=0'), ('Open one', 'main details summary >> nth=1')])
    if pg.errs: print('PAGE ERRORS', pg.errs)
    save_meta()
