// 26 Dec 2026: the Wall Pro live guide's 3D rooms (three.js r170, MIT, console/vendor/three): a security control room,
// an operations centre and the IT office. The video wall in each room is a hole in the WebGL picture with the real
// virtual wall under it (simulator.html?view=wall, the Simulator's wall engine, placed with CSS3DRenderer), so the wall
// shows exactly what Wall Pro sends it. Its size follows the controller's wall (columns × rows of displays), with the
// display frames drawn over it. The picture is drawn only when something changes. Without WebGL: the wall, flat.
import * as THREE from 'three';
import { CSS3DRenderer, CSS3DObject } from '/vendor/three/CSS3DRenderer.js';

export const ROOMS = ['control', 'ops', 'admin'];
function webgl() { try { const c = document.createElement('canvas'); return !!(c.getContext('webgl2') || c.getContext('webgl')); } catch (e) { return false; } }
const FW = 1920;   // the wall page is drawn 1920 pixels wide; its height follows the wall's shape
function wallFrame(src, fh) {
  const f = document.createElement('iframe'); f.width = FW; f.height = fh; f.title = 'Video wall'; f.setAttribute('tabindex', '-1'); f.src = src;
  Object.assign(f.style, { width: FW + 'px', height: fh + 'px', border: '0', background: '#000', pointerEvents: 'none' }); return f;
}

function flat(host, wall, src) {
  const box = document.createElement('div'); box.className = 'flat'; host.appendChild(box);
  const fh = Math.round(FW * wall.rows * wall.dh / (wall.cols * wall.dw));
  const tv = document.createElement('div'); tv.className = 'tv'; tv.style.aspectRatio = `${FW}/${fh}`; tv.style.maxWidth = '92%'; const f = wallFrame(src, fh); tv.appendChild(f); box.appendChild(tv);
  const fit = () => { f.style.transform = `scale(${tv.clientWidth / FW})`; }; fit();
  return { frame: () => f, view() { }, resize: fit, dispose() { box.remove(); }, flat: true };
}

function canvasTex(w, h, paint) { const c = document.createElement('canvas'); c.width = w; c.height = h; paint(c.getContext('2d'), w, h); const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace; t.anisotropy = 4; return t; }
const M = (color, o = {}) => new THREE.MeshStandardMaterial({ color, roughness: .8, metalness: 0, ...o });

export function room(host, { room: kind, wall, src, reduced, T }) {
  if (!webgl()) return flat(host, wall, src);
  const W = () => host.clientWidth, H = () => host.clientHeight;
  const css = new CSS3DRenderer(); css.domElement.className = 'css'; host.appendChild(css.domElement);
  const cssScene = new THREE.Scene();
  const gl = new THREE.WebGLRenderer({ antialias: true, alpha: true }); gl.setPixelRatio(Math.min(devicePixelRatio, 2));
  gl.shadowMap.enabled = true; gl.shadowMap.type = THREE.PCFSoftShadowMap; gl.outputColorSpace = THREE.SRGBColorSpace; gl.toneMapping = THREE.ACESFilmicToneMapping; gl.toneMappingExposure = kind === 'control' ? 1.25 : 1.05;   // 31 Dec 2026: the control room was too dark
  gl.setClearColor(kind === 'control' ? 0x1e2333 : 0x141724, 1); host.appendChild(gl.domElement);
  const scene = new THREE.Scene(); scene.fog = new THREE.Fog(0x141724, 14, 28);
  const cam = new THREE.PerspectiveCamera(45, 1, 0.05, 60);
  const add = (geo, mat, x, y, z, o = {}) => { const m = new THREE.Mesh(geo, mat); m.position.set(x, y, z); m.castShadow = o.cast ?? true; m.receiveShadow = o.recv ?? true; if (o.ry) m.rotation.y = o.ry; if (o.rx) m.rotation.x = o.rx; (o.to || scene).add(m); return m; };
  const label = (text, w, h, bg, fg, font) => canvasTex(w, h, g => { g.fillStyle = bg; g.fillRect(0, 0, w, h); g.fillStyle = fg; g.font = font; g.textAlign = 'center'; g.textBaseline = 'middle'; g.fillText(text, w / 2, h / 2 + 4); });
  const glow = (c, i = .9) => new THREE.MeshStandardMaterial({ color: c, emissive: c, emissiveIntensity: i, roughness: .4 });

  // ---- the shell ----
  const dark = kind === 'control';
  const floorTex = canvasTex(1024, 1024, (g, w, h) => { g.fillStyle = dark ? '#3a4152' : '#a7adb6'; g.fillRect(0, 0, w, h); g.strokeStyle = dark ? 'rgba(255,255,255,.05)' : 'rgba(0,0,0,.08)'; g.lineWidth = 3; for (let i = 0; i <= 8; i++) { g.beginPath(); g.moveTo(i * 128, 0); g.lineTo(i * 128, h); g.stroke(); g.beginPath(); g.moveTo(0, i * 128); g.lineTo(w, i * 128); g.stroke(); } });
  floorTex.wrapS = floorTex.wrapT = THREE.RepeatWrapping; floorTex.repeat.set(4, 4);
  add(new THREE.PlaneGeometry(18, 18), M(0xffffff, { map: floorTex, roughness: .6 }), 0, 0, 0, { rx: -Math.PI / 2, cast: false });
  const wallCol = dark ? 0x3a4258 : kind === 'ops' ? 0xe8ecf2 : 0xf3f4f6, sideCol = dark ? 0x434b62 : 0xeef1f5;
  add(new THREE.PlaneGeometry(18, 5), M(wallCol), 0, 2.5, -4, { cast: false });
  add(new THREE.PlaneGeometry(10, 5), M(sideCol), -6, 2.5, 1, { ry: Math.PI / 2, cast: false });
  add(new THREE.PlaneGeometry(10, 5), M(sideCol), 6, 2.5, 1, { ry: -Math.PI / 2, cast: false });
  add(new THREE.PlaneGeometry(18, 10), M(dark ? 0x2a3040 : 0xf8fafc), 0, 4.9, 1, { rx: Math.PI / 2, cast: false });

  // ---- the video wall: its shape is the controller's wall ----
  const ww = wall.cols * wall.dw, wh = wall.rows * wall.dh;
  let vw = 5.6, vh = vw * wh / ww; if (vh > 2.7) { vh = 2.7; vw = vh * ww / wh; }
  const cy = 0.85 + vh / 2 + 0.25, wz = -3.86;
  add(new THREE.BoxGeometry(vw + 0.5, vh + 0.4, 0.12), M(dark ? 0x0d0f16 : 0x2b303c, { roughness: .5 }), 0, cy, wz - 0.09, { cast: false });   // the wall's mount
  const hole = new THREE.Mesh(new THREE.PlaneGeometry(vw, vh), new THREE.MeshBasicMaterial({ color: 0, opacity: 0, transparent: false, blending: THREE.NoBlending, side: THREE.DoubleSide })); hole.position.set(0, cy, wz); scene.add(hole);
  const bez = M(0x05060a, { roughness: .4, metalness: .3 }), bw = 0.012;   // the display frames (bezels), drawn over the picture
  for (let c = 1; c < wall.cols; c++) add(new THREE.PlaneGeometry(bw, vh), bez, -vw / 2 + c * vw / wall.cols, cy, wz + 0.004, { cast: false, recv: false });
  for (let r = 1; r < wall.rows; r++) add(new THREE.PlaneGeometry(vw, bw), bez, 0, cy - vh / 2 + r * vh / wall.rows, wz + 0.004, { cast: false, recv: false });
  for (const [x, y, w, h] of [[0, cy + vh / 2 + 0.02, vw + 0.06, 0.04], [0, cy - vh / 2 - 0.02, vw + 0.06, 0.04], [-vw / 2 - 0.02, cy, 0.04, vh], [vw / 2 + 0.02, cy, 0.04, vh]]) add(new THREE.PlaneGeometry(w, h), bez, x, y, wz + 0.004, { cast: false, recv: false });
  const fh = Math.round(FW * wh / ww), f = wallFrame(src, fh), el = document.createElement('div'); el.appendChild(f);
  const o = new CSS3DObject(el); o.position.set(0, cy, wz); o.scale.set(vw / FW, vh / fh, 1); cssScene.add(o);
  // A strip of light under the wall, and the wall's controller rack at the side.
  add(new THREE.BoxGeometry(vw + 0.5, 0.03, 0.05), glow(dark ? 0x3d6bff : 0x60a5fa, dark ? 1.2 : .6), 0, cy - vh / 2 - 0.22, wz, { cast: false });
  const rack = new THREE.Group(); rack.position.set(5.2, 0, -3.2); scene.add(rack);
  add(new THREE.BoxGeometry(0.7, 2.0, 0.8), M(0x111318, { roughness: .4, metalness: .4 }), 0, 1.0, 0, { to: rack });
  for (let i = 0; i < 6; i++) add(new THREE.BoxGeometry(0.6, 0.09, 0.02), M(0x22262f), 0, 0.35 + i * 0.25, 0.41, { to: rack, cast: false });
  for (let i = 0; i < 6; i++) add(new THREE.BoxGeometry(0.02, 0.02, 0.01), glow(i % 3 ? 0x22c55e : 0x3d6bff, 1.5), 0.22, 0.36 + i * 0.25, 0.42, { to: rack, cast: false });
  add(new THREE.PlaneGeometry(0.62, 0.12), new THREE.MeshStandardMaterial({ map: label('V-SERVER', 512, 96, '#111318', '#9aa6c2', '700 52px system-ui') }), 0, 1.86, 0.415, { to: rack, cast: false });

  // ---- the operators' desks ----
  const desk = (x, z, ry, n = 2) => {
    const g = new THREE.Group(); g.position.set(x, 0, z); g.rotation.y = ry; scene.add(g);
    add(new THREE.BoxGeometry(2.2, 0.06, 0.85), M(dark ? 0x2a2f3c : 0xe5e7eb, { roughness: .35 }), 0, 0.75, 0, { to: g });
    add(new THREE.BoxGeometry(2.2, 0.7, 0.05), M(dark ? 0x1b1f29 : 0xcfd4dc), 0, 0.38, 0.38, { to: g });
    for (let i = 0; i < n; i++) {   // the operator's monitors, glowing towards the room's back
      const mx = (i - (n - 1) / 2) * 0.62;
      add(new THREE.BoxGeometry(0.56, 0.34, 0.03), M(0x0b0c10, { roughness: .3 }), mx, 1.08, -0.22, { to: g });
      add(new THREE.PlaneGeometry(0.52, 0.3), glow(i % 2 ? 0x1e3a8a : 0x0f766e, .55), mx, 1.08, -0.204, { to: g, cast: false });
      add(new THREE.BoxGeometry(0.04, 0.28, 0.04), M(0x333333), mx, 0.9, -0.24, { to: g });
    }
    const ch = new THREE.Group(); ch.position.set(0, 0, 0.75); g.add(ch);
    add(new THREE.BoxGeometry(0.5, 0.08, 0.5), M(0x1f2937), 0, 0.5, 0, { to: ch }); add(new THREE.BoxGeometry(0.5, 0.6, 0.07), M(0x1f2937), 0, 0.85, 0.24, { to: ch });
    add(new THREE.CylinderGeometry(0.03, 0.03, 0.45), M(0x6b7280, { metalness: .6 }), 0, 0.25, 0, { to: ch });
  };
  if (kind === 'control') {
    desk(-2.5, 0.2, 0.18, 3); desk(0, -0.1, 0, 3); desk(2.5, 0.2, -0.18, 3);
    desk(-1.3, 2.3, 0.08, 2); desk(1.3, 2.3, -0.08, 2);
    add(new THREE.PlaneGeometry(3.4, 0.36), new THREE.MeshStandardMaterial({ map: label(T.room.control, 1400, 150, '#1f2330', '#cbd5e1', '700 74px system-ui') }), 0, 4.45, -3.97, { cast: false });
    for (const x of [-3, 0, 3]) { add(new THREE.BoxGeometry(1.6, 0.04, 0.24), glow(0xdfe7ff, .9), x, 4.86, 0.6, { cast: false }); const cl = new THREE.PointLight(0xdfe7ff, 5, 9, 1.5); cl.position.set(x, 4.6, 1.2); scene.add(cl); }   // ceiling lights that light the desks
  } else {
    desk(-1.6, 0.6, 0.1, 2); desk(1.6, 0.6, -0.1, 2);
    add(new THREE.BoxGeometry(3.6, 0.05, 1.1), M(0xffffff, { roughness: .3 }), 0, 0.74, 2.7); add(new THREE.BoxGeometry(0.12, 0.72, 0.12), M(0x6b7280), 0, 0.37, 2.7);   // a meeting table
    for (const x of [-1.2, 0, 1.2]) for (const z of [2.05, 3.35]) { const ch = new THREE.Group(); ch.position.set(x, 0, z); scene.add(ch); add(new THREE.BoxGeometry(0.46, 0.06, 0.46), M(0x2563eb), 0, 0.46, 0, { to: ch }); add(new THREE.BoxGeometry(0.46, 0.5, 0.05), M(0x2563eb), 0, 0.72, z > 2.7 ? 0.21 : -0.21, { to: ch }); }
    add(new THREE.PlaneGeometry(3.4, 0.36), new THREE.MeshStandardMaterial({ map: label(T.room[kind], 1400, 150, kind === 'ops' ? '#e8ecf2' : '#f3f4f6', '#1e3a5f', '700 74px system-ui') }), 0, 4.45, -3.97, { cast: false });
    for (const p of [[-4.8, -3.2], [4.0, 3.2]]) { add(new THREE.CylinderGeometry(0.3, 0.24, 0.6, 24), M(0xd9cfc0), p[0], 0.3, p[1]); for (let i = 0; i < 7; i++) { const a = i / 7 * Math.PI * 2; add(new THREE.SphereGeometry(0.26, 16, 12), M(i % 2 ? 0x3f7d4e : 0x2f6b40), p[0] + Math.cos(a) * 0.17, 0.85 + (i % 3) * 0.22, p[1] + Math.sin(a) * 0.17); } }
    for (const x of [-3, 0, 3]) add(new THREE.BoxGeometry(1.6, 0.04, 0.24), glow(0xffffff, .7), x, 4.86, 0.6, { cast: false });
  }
  scene.add(new THREE.HemisphereLight(dark ? 0xd6deff : 0xfff6ea, dark ? 0x2a3040 : 0x5b4a3a, dark ? 1.15 : 1.1));
  const key = new THREE.DirectionalLight(dark ? 0xe6ecff : 0xfff1dc, dark ? 1.3 : 1.4); key.position.set(3, 6, 5); key.castShadow = true; key.shadow.mapSize.set(1024, 1024);
  Object.assign(key.shadow.camera, { left: -8, right: 8, top: 6, bottom: -4 }); key.shadow.bias = -0.0008; scene.add(key);
  if (dark) { const wl = new THREE.PointLight(0x6d8cff, 6, 9, 1.6); wl.position.set(0, cy, -2.6); scene.add(wl); }

  // ---- the camera: the room, the wall close up, an operator's seat ----
  const views = {
    wide: { pos: [0, 2.3, 6.2], at: [0, cy - 0.2, -3] },
    wall: { pos: [0, cy, Math.max(1.2, vw * 0.95 - 3.86 + 1.1)], at: [0, cy, wz] },
    desk: { pos: [0.1, 1.25, kind === 'control' ? 0.95 : 1.5], at: [0, cy, wz] },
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
  return { frame: () => f, view, resize, flat: false, dispose() { ro.disconnect(); cancelAnimationFrame(anim); gl.dispose(); gl.domElement.remove(); css.domElement.remove(); } };
}
