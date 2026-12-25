// 25 Dec 2026: every text of Queue Pro's pages and every message of its server code has an Arabic and a Chinese translation
// with the same {fields}. Run: node tools/queue-i18n-check.js
const fs = require('fs'), path = require('path'), vm = require('vm'), R = path.join(__dirname, '..'), rd = f => fs.readFileSync(path.join(R, f), 'utf8');
const c = vm.createContext({}); vm.runInContext(rd('console/queue/i18n.js') + ';globalThis.I=I18N;globalThis.H=HELP;globalThis.E=ERRS', c);
const js = ['core', 'public', 'staff'].map(f => rd(`console/queue/${f}.js`)).join('\n'), cs = rd('server/Queue.cs') + rd('server/QueueApi.cs'), need = new Set(), un = s => s.replace(/\\'/g, "'").replace(/\\"/g, '"');
for (const m of js.matchAll(/(?<![\w$.])te?\(\s*'((?:[^'\\]|\\.)*)'/g)) need.add(un(m[1]));
for (const m of js.matchAll(/\? t\('|: '((?:[A-Z][^'\\]{3,}|\\.)*)'/g)) if (m[1] && c.I[un(m[1])]) need.add(un(m[1]));
// Texts chosen by a value: lists in the code.
for (const m of js.matchAll(/(?:NAV|RL|KN|ALM|CARDS|why) = .*|\['(?:Who has|When will)[^\]]*\]|\['I am outside[^\]]*\]|\{ booked: 'Expected'[^}]*\}|\{ done: 'Finished'[^}]*\}|o\.push\(\['[^\]]*\]/g)) for (const s of m[0].matchAll(/'((?:[^'\\]|\\.)*)'/g)) if (/^[A-Z].*[a-z]/.test(s[1]) && !/[<>{}$]/.test(s[1])) need.add(un(s[1]));
for (const m of cs.matchAll(/(?<!store\.)Log\((?:[\w."]+|by\.Length > 0 \? by : ch), (?:c\.Pause \? |a == null \? )?"([A-Z][^"]+)"(?: : "([^"]+)")?/g)) [m[1], m[2]].forEach(x => x && !/^\$/.test(x) && need.add(x));
for (const m of cs.matchAll(/(?:QStop|Bad)\((?:[^;]*?\? )?(\$?)"((?:[^"\\]|\\.)*)"/g)) need.add(m[1] ? un(m[2]).replace(/\{[^}]+\}/g, '{x}') : un(m[2]));
for (const m of cs.matchAll(/return "((?:Choose|Name|Type|The) [^"]+)"/g)) need.add(m[1]);
const f = s => [...s.matchAll(/\{\w+\}/g)].map(x => x[0]).sort().join(); let bad = 0; const say = x => { console.log(x); bad++; };
for (const k of need) if (!c.I[k]) say('no translation: ' + k);
for (const k in c.I) c.I[k].forEach((x, i) => { if (!x) say('empty: ' + k); if (f(x) !== f(k)) say(`fields differ (${['ar', 'zh'][i]}): ${k}`); });
for (const q of c.H) for (const a of q) { if (a.length !== 3 || a.some(x => !x)) say('help not in three languages: ' + a[0]); if (new Set(a.map(x => x.split('¶').length)).size > 1) say('help paragraphs differ: ' + a[0].slice(0, 60)); if (new Set(a.map(f)).size > 1) say('help fields differ: ' + a[0].slice(0, 60)); }
console.log(`${need.size} texts, ${c.H.length} help pages, ${bad} problems`); process.exit(bad ? 1 : 0);
