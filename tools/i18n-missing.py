#!/usr/bin/env python3
"""Lists the English text Wall Pro shows that has no translation yet in console/i18n/<lang>.json.

Run a Wall Pro server (admin/admin) on http://127.0.0.1:8080, then: python tools/i18n-missing.py ar
Needs: pip install playwright requests && playwright install chromium.
Prints each untranslated sentence once; data (source and layout names) is skipped by the console itself only when it
matches no entry, so check the list by eye. Add translations to console/i18n/<lang>.json ("exact" or "patterns")."""
import asyncio, sys
from playwright.async_api import async_playwright
B = 'http://127.0.0.1:8080'
LANG = sys.argv[1] if len(sys.argv) > 1 else 'ar'
PAGES = ['wall', 'routing', 'sources', 'layouts', 'displays', 'audio', 'room', 'users', 'alarms', 'recordings', 'logs', 'sites', 'system', 'api']
PUBLIC = ['/share', '/room', '/connect', '/room-welcome.html', '/room-receiver.html']

async def main():
    missing = set()
    async with async_playwright() as pw:
        b = await pw.chromium.launch(); c = await (await b.new_context(viewport={'width': 1500, 'height': 1000})).new_page()
        await c.goto(B + '/'); await c.evaluate(f"localStorage.setItem('wp-lang','{LANG}')"); await c.reload(); await c.wait_for_timeout(1200)
        await c.fill('#lu', 'admin'); await c.fill('#lp', 'admin'); await c.click('#loginForm .btn.pri'); await c.wait_for_timeout(1500)
        for p in PAGES:
            await c.goto(B + '/#' + p); await c.wait_for_timeout(1800)
            missing |= set(await c.evaluate('I18N.report()'))
        for u in PUBLIC:
            await c.goto(B + u); await c.wait_for_timeout(1500)
            missing |= set(await c.evaluate('window.I18N ? I18N.report() : []'))
        await b.close()
    print('\n'.join(sorted(missing))); print(f'\n{len(missing)} untranslated', file=sys.stderr)

asyncio.run(main())
