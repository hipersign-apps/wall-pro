# Sign Pro user guide for hipersign.com

This branch holds only the public user guide of Hipersign Sign Pro. It has no program code of Sign Pro and never merges into `main`.
The Hipersign website reads `sign-pro-guide/guide.json` from here once a day and installs a new version by itself.

## What is where
- `source/content.js`: all texts, chapter by chapter.
- `source/meta.js`: size of each picture and the place of its numbered marks, in percent.
- `source/img/*.webp`: real console pictures (main pages at 1440 x 900, windows cropped).
- `source/info.json`: Sign Pro version, date, and the commit of `main` that the guide describes.
- `tools/build-guide.mjs`: checks everything and makes `sign-pro-guide/`. Never edit `sign-pro-guide/` by hand.

## Monthly update
1. Find the released version: file `VERSION` on branch `player-apps`. The message of its newest commit names the code of `main`
   it was built from ("code 1234567"). Compare with `version` and `commit` in `source/info.json`. Same version: stop.
   Otherwise list what changed for the customer: `git log <old commit>..<new commit> -- console server player-app` and the
   difference of the console's own files in `console/`.
2. Nothing a customer sees has changed: only set the new version, date and commit (step 5).
3. Otherwise change the chapters concerned in `source/content.js`. Describe only what is in the released code, never plans.
   Keep chapter ids: they are web addresses. A new page of the console gets a new chapter.
4. A picture that no longer looks like the console is taken again: run the control server and console from `main` in the Sign Pro
   Cloud role with an invented demo company (Lumen Coffee), 1440 x 900, new look, English. Update its marks in `source/meta.js`.
   Blank keys, Machine IDs, addresses and server names. Never use a real customer site.
   If a picture cannot be taken, keep the old one, and say so in the report.
5. Set version, date and commit in `source/info.json`, run `node tools/build-guide.mjs`. It stops when a link, a picture or a mark is missing.
6. Commit and push to `website-guide` only.

## Rules
- The branch is public: demo data only, no keys, no customer names, no internal notes.
- Simple English, short sentences.
- HTML in the texts: only `a` (to `#chapter-id`), `b`, `p`, `h3`, `ul`, `ol`, `li`, `kbd`, `div`, `span`. The website removes anything else.
