// Makes the package that hipersign.com fetches: sign-pro-guide/guide.json and sign-pro-guide/img/*.
// Run from the root of this branch: node tools/build-guide.mjs
import fs from 'node:fs'; import vm from 'node:vm'; import crypto from 'node:crypto';
const win = {}, ctx = vm.createContext({ window: win });
for (const f of ['content.js', 'meta.js']) vm.runInContext(fs.readFileSync('source/' + f, 'utf8'), ctx);
const info = JSON.parse(fs.readFileSync('source/info.json', 'utf8')), bad = [], used = new Set(), ids = new Set();
const must = (ok, t) => { if (!ok) bad.push(t); };
must(/^\d+\.\d+\.\d+$/.test(info.version), 'version in info.json'); must(/^\d{4}-\d\d-\d\d$/.test(info.date), 'date in info.json');
const topics = win.GUIDE.flatMap((g) => g.topics);
topics.forEach((t) => { must(/^[a-z0-9-]+$/.test(t.id) && !ids.has(t.id), 'chapter id ' + t.id); ids.add(t.id); must(t.title && t.lead, 'title and lead of ' + t.id); });
topics.forEach((t) => {
  (t.shots || []).forEach((s) => { used.add(s.img); const m = (win.META[s.img] || {}).marks || []; must((s.pins || []).length <= m.length, `${t.id}: ${s.img} has ${(s.pins || []).length} texts but ${m.length} marks`); });
  (t.steps || []).forEach((s) => s[2] && used.add(s[2]));
  for (const m of JSON.stringify(t).matchAll(/href=\\?["']#([\w-]+)/g)) must(ids.has(m[1]), `${t.id}: link to missing chapter ${m[1]}`);
});
fs.rmSync('sign-pro-guide', { recursive: true, force: true }); fs.mkdirSync('sign-pro-guide/img', { recursive: true });
const images = {};
for (const n of [...used].sort()) {
  const f = `source/img/${n}.webp`; if (!fs.existsSync(f)) { bad.push('missing picture ' + n); continue; }
  const b = fs.readFileSync(f), sha = crypto.createHash('sha256').update(b).digest('hex'), file = `${n}.${sha.slice(0, 8)}.webp`, m = win.META[n] || {};
  // size from the picture itself (VP8, VP8L or VP8X)
  const k = b.toString('latin1', 12, 16); let w, h;
  if (k === 'VP8X') { w = 1 + b.readUIntLE(24, 3); h = 1 + b.readUIntLE(27, 3); } else if (k === 'VP8 ') { w = b.readUInt16LE(26) & 16383; h = b.readUInt16LE(28) & 16383; } else { const v = b.readUInt32LE(21); w = 1 + (v & 16383); h = 1 + ((v >> 14) & 16383); }
  fs.copyFileSync(f, 'sign-pro-guide/img/' + file); images[n] = { file, sha256: sha, size: b.length, w, h, marks: (m.marks || []).map(({ x, y, w, h }) => [x, y, w, h]) };
}
if (bad.length) { console.error('NOT BUILT:\n- ' + bad.join('\n- ')); process.exit(1); }
const out = { format: 1, ...info, groups: win.GUIDE.map((g) => ({ name: g.group, topics: g.topics.map(({ quick, flow, ...t }) => ({ ...t, ...(quick && { quick }), ...(flow && { flow }) })) })), images };
fs.writeFileSync('sign-pro-guide/guide.json', JSON.stringify(out, null, 1));
console.log(`${topics.length} chapters, ${Object.keys(images).length} pictures, ${(Object.values(images).reduce((a, i) => a + i.size, 0) / 1e6).toFixed(1)} MB, version ${info.version}`);
