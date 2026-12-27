// 27 Dec 2026: the Book Pro live guide's 3D corridor (three.js r170, MIT, console/vendor/three): three meeting rooms with
// glass fronts along an office corridor, each with its door panel beside the door. The panels are a hole in the WebGL
// picture with the real door page under it (/door of the guide's virtual panels, placed with CSS3DRenderer), so they show
// exactly what Book Pro sends: green free, red in use, amber starting soon. The office manager's desk and the IT office
// are drawn in front of the same corridor. Made from the Meet Pro guide's rooms (../meet/live-scene.js). Without WebGL:
// the three panels, flat.
import * as THREE from 'three';
import { CSS3DRenderer, CSS3DObject } from '/vendor/three/CSS3DRenderer.js';

function webgl() { try { const c = document.createElement('canvas'); return !!(c.getContext('webgl2') || c.getContext('webgl')); } catch (e) { return false; } }
const PW = 1280, PH = 800;   // a 10-inch door panel, landscape
function panelFrame(src, title) {
  const f = document.createElement('iframe'); f.width = PW; f.height = PH; f.title = title; f.setAttribute('tabindex', '-1'); if (src) f.src = src;
  Object.assign(f.style, { width: PW + 'px', height: PH + 'px', border: '0', background: '#0b0d12', pointerEvents: 'none' }); return f;
}

function flat(host, doors) {
  const box = document.createElement('div'); box.className = 'flat'; host.appendChild(box);
  Object.assign(box.style, { display: 'flex', gap: '2%', alignItems: 'center', justifyContent: 'center', padding: '0 2%' });
  const fr = doors.map(d => { const tv = document.createElement('div'); tv.className = 'tv'; Object.assign(tv.style, { aspectRatio: `${PW}/${PH}`, width: '31%', maxWidth: '31%', overflow: 'hidden', position: 'relative' });
    const f = panelFrame(d.src, d.name); f.style.transformOrigin = '0 0'; tv.appendChild(f); box.appendChild(tv); return { tv, f }; });
  const fit = () => fr.forEach(({ tv, f }) => { f.style.transform = `scale(${tv.clientWidth / PW})`; }); fit();
  return { frames: () => fr.map(x => x.f), view() { }, resize: fit, dispose() { box.remove(); }, flat: true };
}

function canvasTex(w, h, paint) { const c = document.createElement('canvas'); c.width = w; c.height = h; paint(c.getContext('2d'), w, h); const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace; t.anisotropy = 4; return t; }
const M = (color, o = {}) => new THREE.MeshStandardMaterial({ color, roughness: .8, metalness: 0, ...o });

export function room(host, { room: kind, doors, reduced, T }) {
  if (!webgl()) return flat(host, doors);
  const W = () => host.clientWidth, H = () => host.clientHeight;
  const css = new CSS3DRenderer(); css.domElement.className = 'css'; host.appendChild(css.domElement);
  const cssScene = new THREE.Scene();
  const gl = new THREE.WebGLRenderer({ antialias: true, alpha: true }); gl.setPixelRatio(Math.min(devicePixelRatio, 2));
  gl.shadowMap.enabled = true; gl.shadowMap.type = THREE.PCFSoftShadowMap; gl.outputColorSpace = THREE.SRGBColorSpace; gl.toneMapping = THREE.ACESFilmicToneMapping; gl.toneMappingExposure = 1.05;
  gl.setClearColor(0x141724, 1); host.appendChild(gl.domElement);
  const scene = new THREE.Scene(); scene.fog = new THREE.Fog(0x141724, 16, 30);
  const cam = new THREE.PerspectiveCamera(45, 1, 0.05, 60);
  const add = (geo, mat, x, y, z, o = {}) => { const m = new THREE.Mesh(geo, mat); m.position.set(x, y, z); m.castShadow = o.cast ?? true; m.receiveShadow = o.recv ?? true; if (o.ry) m.rotation.y = o.ry; if (o.rx) m.rotation.x = o.rx; (o.to || scene).add(m); return m; };
  const label = (text, w, h, bg, fg, font) => canvasTex(w, h, g => { g.fillStyle = bg; g.fillRect(0, 0, w, h); g.fillStyle = fg; g.font = font; g.textAlign = 'center'; g.textBaseline = 'middle'; g.fillText(text, w / 2, h / 2 + 4); });
  const glow = (c, i = .9) => new THREE.MeshStandardMaterial({ color: c, emissive: c, emissiveIntensity: i, roughness: .4 });

  // ---- the corridor: a carpet, a ceiling with lights, the glass fronts of three meeting rooms at the back ----
  const floorTex = canvasTex(1024, 1024, (g, w, h) => { g.fillStyle = '#5b6170'; g.fillRect(0, 0, w, h); for (let i = 0; i < 4000; i++) { g.fillStyle = `rgba(255,255,255,${Math.random() * .05})`; g.fillRect(Math.random() * w, Math.random() * h, 2, 2); } });
  floorTex.wrapS = floorTex.wrapT = THREE.RepeatWrapping; floorTex.repeat.set(5, 5);
  add(new THREE.PlaneGeometry(24, 16), M(0xffffff, { map: floorTex, roughness: .95 }), 0, 0, 1, { rx: -Math.PI / 2, cast: false });
  add(new THREE.PlaneGeometry(24, 16), M(0xf8fafc), 0, 3.2, 1, { rx: Math.PI / 2, cast: false });
  add(new THREE.PlaneGeometry(16, 3.2), M(0xe5e7eb), -9, 1.6, 1, { ry: Math.PI / 2, cast: false });
  add(new THREE.PlaneGeometry(16, 3.2), M(0xe5e7eb), 9, 1.6, 1, { ry: -Math.PI / 2, cast: false });
  for (const x of [-5, 0, 5]) add(new THREE.BoxGeometry(1.8, 0.04, 0.3), glow(0xffffff, .75), x, 3.17, 1.4, { cast: false });
  const zf = -3;   // the meeting rooms' fronts
  const xs = [-5.4, 0, 5.4], RW = 5.2;
  // the rooms behind the glass: a back wall, a table and chairs, a screen
  add(new THREE.PlaneGeometry(18, 3.2), M(0xdfe5ee), 0, 1.6, zf - 4, { cast: false });
  add(new THREE.PlaneGeometry(18, 4), M(0xb9a38a, { roughness: .6 }), 0, 0.002, zf - 2, { rx: -Math.PI / 2, cast: false });
  for (const x of [-8.1, -2.7, 2.7, 8.1]) add(new THREE.BoxGeometry(0.12, 3.2, 4), M(0xcbd5e1), x, 1.6, zf - 2);
  const chair = (x, z, ry, col) => { const ch = new THREE.Group(); ch.position.set(x, 0, z); ch.rotation.y = ry; scene.add(ch);
    add(new THREE.BoxGeometry(0.46, 0.07, 0.46), M(col), 0, 0.47, 0, { to: ch }); add(new THREE.BoxGeometry(0.46, 0.56, 0.06), M(col), 0, 0.8, 0.22, { to: ch });
    add(new THREE.CylinderGeometry(0.03, 0.03, 0.42), M(0x6b7280, { metalness: .6 }), 0, 0.23, 0, { to: ch }); };
  const COLS = { board: 0x111827, huddle: 0x2563eb, training: 0x0f766e };
  doors.forEach((d, i) => {
    const x = xs[i], col = COLS[d.k] || 0x374151;
    if (d.k === 'training') { for (let r = 0; r < 2; r++) { add(new THREE.BoxGeometry(3.4, 0.05, 0.6), M(0xe7e5e4), x, 0.74, zf - 1.6 - r * 1.3); for (let c = 0; c < 4; c++) chair(x - 1.25 + c * 0.83, zf - 1.05 - r * 1.3, Math.PI, col); } }
    else if (d.k === 'huddle') { add(new THREE.CylinderGeometry(0.75, 0.75, 0.05, 40), M(0xe7e5e4), x, 0.74, zf - 2); add(new THREE.CylinderGeometry(0.1, 0.25, 0.72, 20), M(0x6b7280), x, 0.37, zf - 2); for (let c = 0; c < 4; c++) { const a = c / 4 * Math.PI * 2 + Math.PI / 4; chair(x + Math.sin(a) * 1.1, zf - 2 + Math.cos(a) * 1.1, a, col); } }
    else { add(new THREE.BoxGeometry(1.2, 0.06, 2.6), M(0x5b3a24, { roughness: .35 }), x, 0.75, zf - 2.1); for (let c = 0; c < 3; c++) { chair(x - 0.9, zf - 3 + c * 0.9, Math.PI / 2, col); chair(x + 0.9, zf - 3 + c * 0.9, -Math.PI / 2, col); } }
    add(new THREE.BoxGeometry(1.9, 1.07, 0.05), M(0x0b0c10, { roughness: .3 }), x, 1.7, zf - 3.95);
    add(new THREE.PlaneGeometry(1.82, 1.0), glow(0x1e3a8a, .35), x, 1.7, zf - 3.92, { cast: false });
  });
  // the glass fronts, the doors and the frames between them
  const glass = new THREE.MeshPhysicalMaterial({ color: 0xdbeafe, transparent: true, opacity: 0.18, roughness: 0.05, metalness: 0, side: THREE.DoubleSide });
  doors.forEach((d, i) => {
    const x = xs[i];
    add(new THREE.PlaneGeometry(RW, 3.2), glass, x, 1.6, zf, { cast: false, recv: false });
    add(new THREE.BoxGeometry(RW, 0.06, 0.08), M(0x9ca3af, { metalness: .5, roughness: .3 }), x, 3.15, zf, { cast: false });
    add(new THREE.BoxGeometry(1.0, 2.2, 0.05), M(0xd6c3a5, { roughness: .45 }), x + 1.2, 1.1, zf + 0.02);   // the door
    add(new THREE.BoxGeometry(0.04, 0.3, 0.06), M(0x9ca3af, { metalness: .7, roughness: .2 }), x + 0.8, 1.05, zf + 0.07);
    add(new THREE.PlaneGeometry(2.4, 0.26), new THREE.MeshStandardMaterial({ map: label(d.name, 1200, 130, '#1f2937', '#f8fafc', '600 64px system-ui'), transparent: false }), x - 1.0, 2.75, zf + 0.03, { cast: false });
  });
  for (const x of [-8.1, -2.7, 2.7, 8.1]) add(new THREE.BoxGeometry(0.1, 3.2, 0.12), M(0x9ca3af, { metalness: .5, roughness: .3 }), x, 1.6, zf);
  // ---- the door panels: beside each door, at eye height, the real door page ----
  const pw = 0.62, ph = pw * PH / PW, py = 1.45;
  const frames = [];
  doors.forEach((d, i) => {
    const px = xs[i] + 0.2, pz = zf + 0.06;
    add(new THREE.BoxGeometry(pw + 0.06, ph + 0.06, 0.04), M(0x0b0c10, { roughness: .3, metalness: .2 }), px, py, pz - 0.02, { cast: false });
    const hole = new THREE.Mesh(new THREE.PlaneGeometry(pw, ph), new THREE.MeshBasicMaterial({ color: 0, opacity: 0, transparent: false, blending: THREE.NoBlending, side: THREE.DoubleSide })); hole.position.set(px, py, pz + 0.002); scene.add(hole);
    const f = panelFrame(d.src, d.name), el = document.createElement('div'); el.appendChild(f); frames.push(f);
    const o = new CSS3DObject(el); o.position.set(px, py, pz + 0.002); o.scale.set(pw / PW, ph / PH, 1); cssScene.add(o);
  });
  // ---- in front: the office manager's desk, or the IT office's desks and rack ----
  const desk = (x, z, ry) => {
    const g = new THREE.Group(); g.position.set(x, 0, z); g.rotation.y = ry; scene.add(g);
    add(new THREE.BoxGeometry(1.8, 0.05, 0.8), M(0xe5e7eb, { roughness: .35 }), 0, 0.75, 0, { to: g });
    add(new THREE.BoxGeometry(1.8, 0.7, 0.04), M(0xcfd4dc), 0, 0.38, 0.36, { to: g });
    add(new THREE.BoxGeometry(0.62, 0.38, 0.03), M(0x0b0c10, { roughness: .3 }), 0, 1.1, -0.2, { to: g });
    add(new THREE.PlaneGeometry(0.58, 0.34), glow(0x1d4ed8, .55), 0, 1.1, -0.184, { to: g, cast: false });
    add(new THREE.BoxGeometry(0.04, 0.3, 0.04), M(0x333333), 0, 0.92, -0.22, { to: g });
    const ch = new THREE.Group(); ch.position.set(0, 0, 0.7); g.add(ch);
    add(new THREE.BoxGeometry(0.5, 0.08, 0.5), M(0x1f2937), 0, 0.5, 0, { to: ch }); add(new THREE.BoxGeometry(0.5, 0.6, 0.07), M(0x1f2937), 0, 0.85, 0.24, { to: ch });
  };
  if (kind === 'desk') desk(0, 3.2, Math.PI);
  if (kind === 'admin') {
    desk(-2.2, 3.4, Math.PI - 0.2); desk(2.2, 3.4, Math.PI + 0.2);
    const rack = new THREE.Group(); rack.position.set(7.6, 0, 3.4); scene.add(rack);
    add(new THREE.BoxGeometry(0.7, 2.0, 0.8), M(0x111318, { roughness: .4, metalness: .4 }), 0, 1.0, 0, { to: rack });
    for (let i = 0; i < 6; i++) add(new THREE.BoxGeometry(0.02, 0.02, 0.01), glow(i % 3 ? 0x22c55e : 0x3d6bff, 1.5), -0.36, 0.36 + i * 0.25, 0.2, { to: rack, cast: false });
    add(new THREE.PlaneGeometry(0.62, 0.12), new THREE.MeshStandardMaterial({ map: label('BOOK PRO', 512, 96, '#111318', '#9aa6c2', '700 52px system-ui') }), -0.355, 1.86, 0, { to: rack, cast: false, ry: -Math.PI / 2 });
  }
  if (kind === 'door') for (const p of [[-8.2, 0.2], [8.2, 0.2]]) { add(new THREE.CylinderGeometry(0.3, 0.24, 0.6, 24), M(0xd9cfc0), p[0], 0.3, p[1]); for (let i = 0; i < 7; i++) { const a = i / 7 * Math.PI * 2; add(new THREE.SphereGeometry(0.26, 16, 12), M(i % 2 ? 0x3f7d4e : 0x2f6b40), p[0] + Math.cos(a) * 0.17, 0.85 + (i % 3) * 0.22, p[1] + Math.sin(a) * 0.17); } }
  scene.add(new THREE.HemisphereLight(0xfff6ea, 0x5b4a3a, 1.15));
  const key = new THREE.DirectionalLight(0xfff1dc, 1.2); key.position.set(3, 6, 6); key.castShadow = true; key.shadow.mapSize.set(1024, 1024);
  Object.assign(key.shadow.camera, { left: -10, right: 10, top: 6, bottom: -4 }); key.shadow.bias = -0.0008; scene.add(key);

  // ---- the camera: the corridor, each door panel close up, the desk ----
  const views = { wide: { pos: [0, 1.75, kind === 'door' ? 6.5 : 7.4], at: [0, 1.35, zf] } };
  doors.forEach((d, i) => { views[d.k] = { pos: [xs[i] + 0.2, py + 0.02, zf + 1.05], at: [xs[i] + 0.2, py, zf] }; });
  if (kind !== 'door') views.desk = { pos: [0, 1.35, kind === 'desk' ? 4.6 : 5.1], at: [0, 1.2, zf] };
  const cur = { pos: new THREE.Vector3(...views.wide.pos), at: new THREE.Vector3(...views.wide.at) }; let anim = null;
  const draw = () => { cam.position.copy(cur.pos); cam.lookAt(cur.at); gl.render(scene, cam); css.render(cssScene, cam); };
  const resize = () => { const w = W(), h = H(); if (!w || !h) return; gl.setSize(w, h); css.setSize(w, h); cam.aspect = w / h; cam.fov = w / h < 1.3 ? 60 : 45; cam.updateProjectionMatrix(); draw(); };
  const bar = host.querySelector('.views');
  function view(name) {
    const v = views[name]; if (!v) return; bar?.querySelectorAll('button').forEach(b => b.classList.toggle('on', b.dataset.v === name));
    const p0 = cur.pos.clone(), a0 = cur.at.clone(), p1 = new THREE.Vector3(...v.pos), a1 = new THREE.Vector3(...v.at);
    if (reduced) { cur.pos.copy(p1); cur.at.copy(a1); return draw(); }
    const t0 = performance.now(), dur = 1400; cancelAnimationFrame(anim);
    const stepF = t => { const k = Math.min(1, (t - t0) / dur), e = k < .5 ? 4 * k * k * k : 1 - Math.pow(-2 * k + 2, 3) / 2; cur.pos.lerpVectors(p0, p1, e); cur.at.lerpVectors(a0, a1, e); draw(); if (k < 1) anim = requestAnimationFrame(stepF); };
    anim = requestAnimationFrame(stepF);
  }
  if (bar) { bar.innerHTML = Object.keys(views).map(k => `<button type="button" data-v="${k}">${T.views[k] || k}</button>`).join(''); bar.querySelectorAll('button').forEach(b => b.onclick = () => view(b.dataset.v)); }
  const ro = new ResizeObserver(resize); ro.observe(host); resize(); view('wide');
  return { frames: () => frames, view, resize, flat: false, dispose() { ro.disconnect(); cancelAnimationFrame(anim); gl.dispose(); gl.domElement.remove(); css.domElement.remove(); } };
}
