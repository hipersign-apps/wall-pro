// 28 Dec 2026: the Queue Pro live guide's 3D waiting room (three.js r170, MIT, console/vendor/three): rows of seats, the
// waiting-room TV on the wall, the ticket kiosk by the entrance and a row of counters with a display above counter 1. The
// TV, the kiosk and the display are holes in the WebGL picture with the real screens under them (/queue/tv, /queue/kiosk,
// /queue/display of the guide's practice branch, placed with CSS3DRenderer), so they show exactly what Queue Pro does.
// The reception desk and the manager's office are drawn in front. Without WebGL: the three screens, flat.
import * as THREE from 'three';
import { CSS3DRenderer, CSS3DObject } from '/vendor/three/CSS3DRenderer.js';

function webgl() { try { const c = document.createElement('canvas'); return !!(c.getContext('webgl2') || c.getContext('webgl')); } catch (e) { return false; } }
const SIZES = { tv: [1920, 1080], kiosk: [1080, 1920], display: [1280, 720] };
function frameOf(src, kind) {
  const [w, h] = SIZES[kind], f = document.createElement('iframe'); f.width = w; f.height = h; f.title = kind; f.setAttribute('tabindex', '-1'); if (src) f.src = src;
  Object.assign(f.style, { width: w + 'px', height: h + 'px', border: '0', background: '#0b0d12', pointerEvents: 'none' }); return f;
}

function flat(host, srcs) {
  const box = document.createElement('div'); box.className = 'flat'; host.appendChild(box);
  Object.assign(box.style, { display: 'flex', gap: '2%', alignItems: 'center', justifyContent: 'center', padding: '0 2%' });
  const fr = ['kiosk', 'tv', 'display'].map(k => { const [w, h] = SIZES[k], tv = document.createElement('div'); tv.className = 'tv';
    Object.assign(tv.style, { aspectRatio: `${w}/${h}`, width: k === 'tv' ? '46%' : k === 'kiosk' ? '14%' : '28%', overflow: 'hidden', position: 'relative' });
    const f = frameOf(srcs[k], k); f.style.transformOrigin = '0 0'; tv.appendChild(f); box.appendChild(tv); return { tv, f, w }; });
  const fit = () => fr.forEach(({ tv, f, w }) => { f.style.transform = `scale(${tv.clientWidth / w})`; }); fit();
  return { frames: () => fr.map(x => x.f), view() { }, resize: fit, dispose() { box.remove(); }, flat: true };
}

function canvasTex(w, h, paint) { const c = document.createElement('canvas'); c.width = w; c.height = h; paint(c.getContext('2d'), w, h); const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace; t.anisotropy = 4; return t; }
const M = (color, o = {}) => new THREE.MeshStandardMaterial({ color, roughness: .8, metalness: 0, ...o });

export function room(host, { room: kind, tv, kiosk, display, reduced, T }) {
  const srcs = { tv, kiosk, display };
  if (!webgl()) return flat(host, srcs);
  const W = () => host.clientWidth, H = () => host.clientHeight;
  const css = new CSS3DRenderer(); css.domElement.className = 'css'; host.appendChild(css.domElement);
  const cssScene = new THREE.Scene();
  const gl = new THREE.WebGLRenderer({ antialias: true, alpha: true }); gl.setPixelRatio(Math.min(devicePixelRatio, 2));
  gl.shadowMap.enabled = true; gl.shadowMap.type = THREE.PCFSoftShadowMap; gl.outputColorSpace = THREE.SRGBColorSpace; gl.toneMapping = THREE.ACESFilmicToneMapping; gl.toneMappingExposure = 1.05;
  gl.setClearColor(0x141724, 1); host.appendChild(gl.domElement);
  const scene = new THREE.Scene(); scene.fog = new THREE.Fog(0x141724, 18, 32);
  const cam = new THREE.PerspectiveCamera(45, 1, 0.05, 60);
  const add = (geo, mat, x, y, z, o = {}) => { const m = new THREE.Mesh(geo, mat); m.position.set(x, y, z); m.castShadow = o.cast ?? true; m.receiveShadow = o.recv ?? true; if (o.ry) m.rotation.y = o.ry; if (o.rx) m.rotation.x = o.rx; (o.to || scene).add(m); return m; };
  const label = (text, w, h, bg, fg, font) => canvasTex(w, h, g => { g.fillStyle = bg; g.fillRect(0, 0, w, h); g.fillStyle = fg; g.font = font; g.textAlign = 'center'; g.textBaseline = 'middle'; g.fillText(text, w / 2, h / 2 + 4); });
  const glow = (c, i = .9) => new THREE.MeshStandardMaterial({ color: c, emissive: c, emissiveIntensity: i, roughness: .4 });
  const screens = [];
  const screen = (k, x, y, z, w, ry = 0, frameCol = 0x0b0c10) => {   // a real Queue Pro screen in the room
    const [pw, ph] = SIZES[k], h = w * ph / pw;
    add(new THREE.BoxGeometry(w + 0.08, h + 0.08, 0.05), M(frameCol, { roughness: .3, metalness: .2 }), x - Math.sin(ry) * 0.03, y, z - Math.cos(ry) * 0.03, { cast: false, ry });
    const hole = new THREE.Mesh(new THREE.PlaneGeometry(w, h), new THREE.MeshBasicMaterial({ color: 0, opacity: 0, transparent: false, blending: THREE.NoBlending, side: THREE.DoubleSide })); hole.position.set(x, y, z); hole.rotation.y = ry; scene.add(hole);
    const f = frameOf(srcs[k], k), el = document.createElement('div'); el.appendChild(f); screens.push(f);
    const o = new CSS3DObject(el); o.position.set(x, y, z); o.rotation.y = ry; o.scale.set(w / pw, h / ph, 1); cssScene.add(o);
    return { x, y, z, w, h, ry };
  };

  // ---- the room: a light floor, walls, ceiling lights ----
  const floorTex = canvasTex(1024, 1024, (g, w, h) => { g.fillStyle = '#d9dde3'; g.fillRect(0, 0, w, h); g.strokeStyle = 'rgba(0,0,0,.07)'; g.lineWidth = 3; for (let i = 0; i <= 8; i++) { g.beginPath(); g.moveTo(i * 128, 0); g.lineTo(i * 128, h); g.stroke(); g.beginPath(); g.moveTo(0, i * 128); g.lineTo(w, i * 128); g.stroke(); } });
  floorTex.wrapS = floorTex.wrapT = THREE.RepeatWrapping; floorTex.repeat.set(5, 5);
  add(new THREE.PlaneGeometry(20, 16), M(0xffffff, { map: floorTex, roughness: .7 }), 0, 0, 1, { rx: -Math.PI / 2, cast: false });
  add(new THREE.PlaneGeometry(20, 3.4), M(0xe8edf4), 0, 1.7, -5, { cast: false });
  add(new THREE.PlaneGeometry(16, 3.4), M(0xf1f3f7), -8, 1.7, 1, { ry: Math.PI / 2, cast: false });
  add(new THREE.PlaneGeometry(16, 3.4), M(0xf1f3f7), 8, 1.7, 1, { ry: -Math.PI / 2, cast: false });
  add(new THREE.PlaneGeometry(20, 16), M(0xfafbfc), 0, 3.4, 1, { rx: Math.PI / 2, cast: false });
  for (const x of [-4, 0, 4]) for (const z of [-2, 2]) add(new THREE.BoxGeometry(1.4, 0.04, 0.4), glow(0xffffff, .7), x, 3.37, z, { cast: false });
  add(new THREE.BoxGeometry(20, 0.12, 0.02), M(0x5b4bd6), 0, 1.0, -4.98, { cast: false });   // a coloured band on the wall
  add(new THREE.PlaneGeometry(4.2, 0.4), new THREE.MeshStandardMaterial({ map: label(T.room, 1600, 150, '#e8edf4', '#3b2fb0', '700 80px system-ui') }), -4.6, 2.95, -4.97, { cast: false });
  // ---- the waiting-room TV on the back wall ----
  const tvS = screen('tv', 0.6, 2.05, -4.95, 2.6);
  // ---- seats: four rows facing the TV ----
  const seat = (x, z, col) => { const g = new THREE.Group(); g.position.set(x, 0, z); scene.add(g);
    add(new THREE.BoxGeometry(0.5, 0.06, 0.48), M(col), 0, 0.45, 0, { to: g }); add(new THREE.BoxGeometry(0.5, 0.48, 0.06), M(col), 0, 0.72, 0.22, { to: g });
    add(new THREE.BoxGeometry(0.04, 0.45, 0.04), M(0x6b7280, { metalness: .6 }), -0.2, 0.22, 0, { to: g }); add(new THREE.BoxGeometry(0.04, 0.45, 0.04), M(0x6b7280, { metalness: .6 }), 0.2, 0.22, 0, { to: g }); };
  for (let r = 0; r < 3; r++) for (let i = 0; i < 6; i++) seat(-1.0 + i * 0.6, -1.6 + r * 1.15, r % 2 ? 0x2563eb : 0x7c3aed);
  // ---- the ticket kiosk by the entrance (left) ----
  const kx = -6.2, kz = 0.6, kry = Math.PI / 2.6;
  add(new THREE.BoxGeometry(0.72, 1.9, 0.32), M(0xf8fafc, { roughness: .4 }), kx - 0.12 * Math.sin(kry), 0.95, kz - 0.12 * Math.cos(kry), { ry: kry });
  const kS = screen('kiosk', kx + 0.05 * Math.sin(kry), 1.25, kz + 0.05 * Math.cos(kry), 0.52, kry, 0x1f2937);
  add(new THREE.BoxGeometry(0.3, 0.04, 0.12), M(0x111827), kx + 0.06 * Math.sin(kry), 0.42, kz + 0.06 * Math.cos(kry), { ry: kry });   // the ticket slot
  // ---- the counters along the right wall, a display above counter 1 ----
  const cx = 7.0, czs = [-3.4, -1.6, 0.2];
  czs.forEach((z, i) => {
    add(new THREE.BoxGeometry(1.0, 1.05, 1.5), M(0xe5e7eb, { roughness: .35 }), cx, 0.53, z);
    add(new THREE.BoxGeometry(1.1, 0.04, 1.6), M(0x6d28d9, { roughness: .35 }), cx, 1.07, z);
    add(new THREE.BoxGeometry(0.03, 0.7, 1.4), new THREE.MeshPhysicalMaterial({ color: 0xdbeafe, transparent: true, opacity: .25, roughness: .05 }), cx - 0.4, 1.45, z, { cast: false });
    add(new THREE.PlaneGeometry(0.9, 0.22), new THREE.MeshStandardMaterial({ map: label(`${T.counterWord} ${i + 1}`, 600, 150, '#6d28d9', '#ffffff', '700 80px system-ui') }), cx - 0.02, 2.95, z, { ry: -Math.PI / 2, cast: false });
    if (i > 0) add(new THREE.BoxGeometry(0.06, 0.5, 0.9), M(0x111827), cx + 0.05, 2.35, z);
  });
  const dS = screen('display', cx - 0.02, 2.35, czs[0], 0.9, -Math.PI / 2);
  // ---- in front: the reception desk, or the manager's desk ----
  const desk = (x, z, ry, col = 0xe5e7eb, w = 2.0) => { const g = new THREE.Group(); g.position.set(x, 0, z); g.rotation.y = ry; scene.add(g);
    add(new THREE.BoxGeometry(w, 1.0, 0.7), M(col, { roughness: .35 }), 0, 0.5, 0, { to: g }); add(new THREE.BoxGeometry(w + 0.1, 0.04, 0.8), M(0x6d28d9), 0, 1.02, 0, { to: g });
    add(new THREE.BoxGeometry(0.5, 0.32, 0.03), M(0x0b0c10, { roughness: .3 }), 0.4, 1.25, 0.15, { to: g }); add(new THREE.PlaneGeometry(0.46, 0.28), glow(0x5b4bd6, .6), 0.4, 1.25, 0.167, { to: g, cast: false }); };
  if (kind === 'reception') desk(-3.6, 3.0, 0);
  if (kind === 'office') { desk(2.8, 3.6, Math.PI, 0xf3f4f6, 1.6); }
  for (const p of [[-7.3, -4.3], [7.4, 3.4]]) { add(new THREE.CylinderGeometry(0.3, 0.24, 0.6, 24), M(0xd9cfc0), p[0], 0.3, p[1]); for (let i = 0; i < 7; i++) { const a = i / 7 * Math.PI * 2; add(new THREE.SphereGeometry(0.26, 16, 12), M(i % 2 ? 0x3f7d4e : 0x2f6b40), p[0] + Math.cos(a) * 0.17, 0.85 + (i % 3) * 0.22, p[1] + Math.sin(a) * 0.17); } }
  scene.add(new THREE.HemisphereLight(0xfff6ea, 0x5b4a3a, 1.2));
  const key = new THREE.DirectionalLight(0xfff1dc, 1.1); key.position.set(3, 6, 6); key.castShadow = true; key.shadow.mapSize.set(1024, 1024);
  Object.assign(key.shadow.camera, { left: -10, right: 10, top: 7, bottom: -5 }); key.shadow.bias = -0.0008; scene.add(key);

  // ---- the camera: the room, the TV, the kiosk, counter 1, the desk ----
  const front = (s, d) => [s.x + Math.sin(s.ry) * d, s.y, s.z + Math.cos(s.ry) * d];
  const views = {
    wide: { pos: [-0.5, 2.1, 7.2], at: [0.4, 1.5, -4] },
    tv: { pos: front(tvS, 2.9), at: [tvS.x, tvS.y, tvS.z] },
    kiosk: { pos: front(kS, 1.35), at: [kS.x, kS.y, kS.z] },
    counter: { pos: [cx - 2.4, 1.9, czs[0] + 0.3], at: [cx, 2.1, czs[0]] },
    desk: { pos: kind === 'reception' ? [-3.6, 1.7, 5.2] : kind === 'office' ? [2.6, 1.7, 5.6] : [3.6, 1.65, 0.6], at: kind === 'counter' ? [-2, 1.6, -3] : [0.4, 1.6, -4] },
  };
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
  return { frames: () => screens, view, resize, flat: false, dispose() { ro.disconnect(); cancelAnimationFrame(anim); gl.dispose(); gl.domElement.remove(); css.domElement.remove(); } };
}
