// 28 Dec 2026: the Way Pro live guide's 3D shopping mall (three.js r170, MIT, console/vendor/three): a bright concourse
// with shop fronts, an escalator, plants and benches, the wayfinding kiosk in the middle and a visitor's phone on a stand
// beside it. The kiosk and the phone are holes in the WebGL picture with the real pages under them (/way/kiosk and the
// phone map /way/m/… of the guide's own venue, placed with CSS3DRenderer), so they show exactly what Way Pro does. At
// the map desk and in the control room a desk is drawn in front. Without WebGL: the kiosk and the phone, flat.
import * as THREE from 'three';
import { CSS3DRenderer, CSS3DObject } from '/vendor/three/CSS3DRenderer.js';

function webgl() { try { const c = document.createElement('canvas'); return !!(c.getContext('webgl2') || c.getContext('webgl')); } catch (e) { return false; } }
const SIZES = { kiosk: [1080, 1920], phone: [400, 860] };
function frameOf(src, kind) {
  const [w, h] = SIZES[kind], f = document.createElement('iframe'); f.width = w; f.height = h; f.title = kind; f.setAttribute('tabindex', '-1'); if (src) f.src = src;
  Object.assign(f.style, { width: w + 'px', height: h + 'px', border: '0', background: '#1b1340', pointerEvents: 'none' }); return f;
}

function flat(host, srcs) {
  const box = document.createElement('div'); box.className = 'flat'; host.appendChild(box);
  Object.assign(box.style, { display: 'flex', gap: '4%', alignItems: 'center', justifyContent: 'center', padding: '0 2%' });
  const fr = ['kiosk', 'phone'].map(k => { const [w, h] = SIZES[k], tv = document.createElement('div'); tv.className = 'tv';
    Object.assign(tv.style, { aspectRatio: `${w}/${h}`, height: k === 'kiosk' ? '92%' : '70%', overflow: 'hidden', position: 'relative', borderRadius: k === 'phone' ? '14px' : '6px' });
    const f = frameOf(srcs[k], k); f.style.transformOrigin = '0 0'; tv.appendChild(f); box.appendChild(tv); return { tv, f, w }; });
  const fit = () => fr.forEach(({ tv, f, w }) => { f.style.transform = `scale(${tv.clientWidth / w})`; }); fit();
  return { frames: () => fr.map(x => x.f), view() { }, resize: fit, dispose() { box.remove(); }, flat: true };
}

function canvasTex(w, h, paint) { const c = document.createElement('canvas'); c.width = w; c.height = h; paint(c.getContext('2d'), w, h); const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace; t.anisotropy = 4; return t; }
const M = (color, o = {}) => new THREE.MeshStandardMaterial({ color, roughness: .8, metalness: 0, ...o });

export function room(host, { room: kind, kiosk, phone, reduced, T }) {
  const srcs = { kiosk, phone };
  if (!webgl()) return flat(host, srcs);
  const W = () => host.clientWidth, H = () => host.clientHeight;
  const css = new CSS3DRenderer(); css.domElement.className = 'css'; host.appendChild(css.domElement);
  const cssScene = new THREE.Scene();
  const gl = new THREE.WebGLRenderer({ antialias: true, alpha: true }); gl.setPixelRatio(Math.min(devicePixelRatio, 2));
  gl.shadowMap.enabled = true; gl.shadowMap.type = THREE.PCFSoftShadowMap; gl.outputColorSpace = THREE.SRGBColorSpace; gl.toneMapping = THREE.ACESFilmicToneMapping; gl.toneMappingExposure = 1.05;
  gl.setClearColor(0x151230, 1); host.appendChild(gl.domElement);
  const scene = new THREE.Scene(); scene.fog = new THREE.Fog(0x151230, 20, 36);
  const cam = new THREE.PerspectiveCamera(45, 1, 0.05, 70);
  const add = (geo, mat, x, y, z, o = {}) => { const m = new THREE.Mesh(geo, mat); m.position.set(x, y, z); m.castShadow = o.cast ?? true; m.receiveShadow = o.recv ?? true; if (o.ry) m.rotation.y = o.ry; if (o.rx) m.rotation.x = o.rx; if (o.rz) m.rotation.z = o.rz; (o.to || scene).add(m); return m; };
  const label = (text, w, h, bg, fg, font) => canvasTex(w, h, g => { g.fillStyle = bg; g.fillRect(0, 0, w, h); g.fillStyle = fg; g.font = font; g.textAlign = 'center'; g.textBaseline = 'middle'; g.fillText(text, w / 2, h / 2 + 4); });
  const glow = (c, i = .9) => new THREE.MeshStandardMaterial({ color: c, emissive: c, emissiveIntensity: i, roughness: .4 });
  const glass = () => new THREE.MeshPhysicalMaterial({ color: 0xcfe3ff, transparent: true, opacity: .28, roughness: .05 });
  const screens = [];
  const screen = (k, x, y, z, w, ry = 0, rx = 0) => {   // a real Way Pro page in the mall
    const [pw, ph] = SIZES[k], h = w * ph / pw;
    const hole = new THREE.Mesh(new THREE.PlaneGeometry(w, h), new THREE.MeshBasicMaterial({ color: 0, opacity: 0, transparent: false, blending: THREE.NoBlending, side: THREE.DoubleSide })); hole.position.set(x, y, z); hole.rotation.set(rx, ry, 0, 'YXZ'); scene.add(hole);
    const f = frameOf(srcs[k], k), el = document.createElement('div'); el.appendChild(f); screens.push(f);
    const o = new CSS3DObject(el); o.position.set(x, y, z); o.rotation.set(rx, ry, 0, 'YXZ'); o.scale.set(w / pw, h / ph, 1); cssScene.add(o);
    return { x, y, z, w, h, ry };
  };

  // ---- the concourse: a polished floor, the shop fronts, a glass roof ----
  const floorTex = canvasTex(1024, 1024, (g, w, h) => { g.fillStyle = '#ece9f3'; g.fillRect(0, 0, w, h); g.strokeStyle = 'rgba(60,40,120,.08)'; g.lineWidth = 3; for (let i = 0; i <= 8; i++) { g.beginPath(); g.moveTo(i * 128, 0); g.lineTo(i * 128, h); g.stroke(); g.beginPath(); g.moveTo(0, i * 128); g.lineTo(w, i * 128); g.stroke(); } });
  floorTex.wrapS = floorTex.wrapT = THREE.RepeatWrapping; floorTex.repeat.set(6, 5);
  add(new THREE.PlaneGeometry(24, 18), M(0xffffff, { map: floorTex, roughness: .35, metalness: .05 }), 0, 0, 1, { rx: -Math.PI / 2, cast: false });
  add(new THREE.PlaneGeometry(24, 6), M(0xf4f2f8), 0, 3, -6, { cast: false });
  add(new THREE.PlaneGeometry(18, 6), M(0xf4f2f8), -10, 3, 1, { ry: Math.PI / 2, cast: false });
  add(new THREE.PlaneGeometry(18, 6), M(0xf4f2f8), 10, 3, 1, { ry: -Math.PI / 2, cast: false });
  add(new THREE.PlaneGeometry(24, 18), M(0xdfe8ff, { emissive: 0xdfe8ff, emissiveIntensity: .25 }), 0, 6, 1, { rx: Math.PI / 2, cast: false });
  for (const x of [-6, 0, 6]) add(new THREE.BoxGeometry(0.12, 0.12, 18), M(0xb9b4d0), x, 5.95, 1, { cast: false });
  // the shop fronts on the back wall: the sample shops of Lumen Mall
  const shops = (T.shops || []).slice(0, 5), colors = ['#7c3aed', '#f59e0b', '#0ea5e9', '#10b981', '#ec4899'];
  shops.forEach((n, i) => {
    const x = -8 + i * 4;
    add(new THREE.BoxGeometry(3.6, 3.0, 0.1), glass(), x, 1.5, -5.9, { cast: false });
    add(new THREE.BoxGeometry(3.8, 0.12, 0.3), M(0x3b2f6b), x, 3.06, -5.85);
    add(new THREE.PlaneGeometry(3.4, 0.55), new THREE.MeshStandardMaterial({ map: label(n, 1200, 200, colors[i % 5], '#ffffff', '700 96px system-ui'), emissive: 0xffffff, emissiveIntensity: .08 }), x, 3.5, -5.88, { cast: false });
    for (let r = 0; r < 3; r++) add(new THREE.BoxGeometry(2.6, 0.04, 0.5), M(0xe5e7eb), x, 0.6 + r * 0.7, -5.4);
    for (let r = 0; r < 3; r++) for (let j = 0; j < 5; j++) add(new THREE.BoxGeometry(0.3, 0.32, 0.3), M(new THREE.Color(colors[(i + j + r) % 5]).getHex()), x - 1.0 + j * 0.5, 0.8 + r * 0.7, -5.4);
  });
  // the escalator to Level 1 on the right
  const esc = new THREE.Group(); esc.position.set(7.2, 0, -1.5); esc.rotation.y = -Math.PI / 2; scene.add(esc);
  add(new THREE.BoxGeometry(1.4, 0.3, 6), M(0x9ca3af, { metalness: .5, roughness: .3 }), 0, 1.6, 0, { rx: -0.5, to: esc });
  for (const s of [-0.75, 0.75]) add(new THREE.BoxGeometry(0.08, 1.0, 6.1), glass(), s, 2.1, 0, { rx: -0.5, to: esc, cast: false });
  add(new THREE.PlaneGeometry(1.3, 0.34), new THREE.MeshStandardMaterial({ map: label(T.level1 || 'Level 1', 600, 160, '#5b4bd6', '#ffffff', '700 70px system-ui') }), 7.2 - 0.02, 3.3, 1.7, { ry: -Math.PI / 2 + Math.PI, cast: false });
  // plants and benches
  const plant = (x, z) => { add(new THREE.CylinderGeometry(0.34, 0.28, 0.6, 24), M(0xd9cfc0), x, 0.3, z); for (let i = 0; i < 8; i++) { const a = i / 8 * Math.PI * 2; add(new THREE.SphereGeometry(0.28, 16, 12), M(i % 2 ? 0x3f7d4e : 0x2f6b40), x + Math.cos(a) * 0.18, 0.9 + (i % 3) * 0.22, z + Math.sin(a) * 0.18); } };
  [[-8.6, -3.8], [-8.6, 3.8], [5.0, 4.4], [-3.4, 4.6]].forEach(p => plant(...p));
  const bench = (x, z, ry = 0) => { const g = new THREE.Group(); g.position.set(x, 0, z); g.rotation.y = ry; scene.add(g); add(new THREE.BoxGeometry(1.8, 0.08, 0.5), M(0xb7815a), 0, 0.46, 0, { to: g }); for (const s of [-0.75, 0.75]) add(new THREE.BoxGeometry(0.08, 0.46, 0.46), M(0x374151, { metalness: .5 }), s, 0.23, 0, { to: g }); };
  bench(-5.6, 1.2, Math.PI / 2); bench(4.2, -2.6);
  // ---- the wayfinding kiosk in the middle: a slim totem, the real kiosk page as its screen ----
  const kx = -1.2, kz = 0.4;
  add(new THREE.BoxGeometry(1.14, 2.25, 0.26), M(0x1e1846, { roughness: .35, metalness: .25 }), kx, 1.2, kz - 0.14);
  add(new THREE.BoxGeometry(0.9, 0.08, 0.6), M(0x1e1846, { metalness: .3 }), kx, 0.04, kz - 0.1);
  add(new THREE.PlaneGeometry(0.9, 0.12), new THREE.MeshStandardMaterial({ map: label('Hipersign', 600, 80, '#1e1846', '#a78bfa', '700 54px system-ui') }), kx, 0.18, kz - 0.005, { cast: false });
  const kS = screen('kiosk', kx, 1.36, kz, 0.98);
  // ---- a visitor's phone on a stand beside it ----
  const px = 1.15, pz = 1.1, pry = -0.35;
  add(new THREE.CylinderGeometry(0.05, 0.07, 1.05, 16), M(0x6b7280, { metalness: .6 }), px, 0.53, pz);
  add(new THREE.BoxGeometry(0.29, 0.58, 0.03), M(0x0b0c10, { roughness: .25 }), px - Math.sin(pry) * 0.02, 1.3, pz - Math.cos(pry) * 0.02, { ry: pry });
  const pS = screen('phone', px, 1.3, pz + 0.001, 0.25, pry);
  // ---- in front: the map desk or the control room desk ----
  const desk = (x, z, ry, col = 0xe5e7eb, w = 2.2) => { const g = new THREE.Group(); g.position.set(x, 0, z); g.rotation.y = ry; scene.add(g);
    add(new THREE.BoxGeometry(w, 1.0, 0.75), M(col, { roughness: .35 }), 0, 0.5, 0, { to: g }); add(new THREE.BoxGeometry(w + 0.1, 0.04, 0.85), M(0x5b4bd6), 0, 1.02, 0, { to: g });
    for (const s of [-0.45, 0.45]) { add(new THREE.BoxGeometry(0.6, 0.38, 0.03), M(0x0b0c10, { roughness: .3 }), s, 1.3, 0.12, { to: g }); add(new THREE.PlaneGeometry(0.56, 0.34), glow(kind === 'control' && s > 0 ? 0xdc2626 : 0x5b4bd6, .6), s, 1.3, 0.137, { to: g, cast: false }); } };
  if (kind === 'desk') desk(3.6, 4.4, Math.PI);
  if (kind === 'control') desk(-4.0, 4.4, Math.PI, 0xf3f4f6);
  scene.add(new THREE.HemisphereLight(0xfff6ea, 0x5b4a6a, 1.25));
  const key = new THREE.DirectionalLight(0xfff1dc, 1.1); key.position.set(3, 8, 6); key.castShadow = true; key.shadow.mapSize.set(1024, 1024);
  Object.assign(key.shadow.camera, { left: -12, right: 12, top: 8, bottom: -6 }); key.shadow.bias = -0.0008; scene.add(key);

  // ---- the camera: the mall, the kiosk, the phone, the shops, the desk ----
  const views = {
    wide: { pos: [-0.2, 2.4, 8.2], at: [-0.4, 1.4, -3] },
    kiosk: { pos: [kS.x, kS.y + 0.05, kS.z + 2.05], at: [kS.x, kS.y, kS.z] },
    phone: { pos: [pS.x - Math.sin(pry) * 0.62, pS.y + 0.05, pS.z + Math.cos(pry) * 0.62], at: [pS.x, pS.y, pS.z] },
    shops: { pos: [0, 2.2, 2.6], at: [0, 2.0, -6] },
    desk: { pos: kind === 'control' ? [-4.0, 1.75, 6.4] : kind === 'desk' ? [3.6, 1.75, 6.4] : [4.5, 1.7, 5.0], at: kind === 'kiosk' ? [kx, 1.3, kz] : [kx, 1.4, -2] },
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
