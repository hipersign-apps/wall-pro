// 28 Dec 2026: the Net Pro live guide's 3D IT room (three.js r170, MIT): a big wall screen on the back wall, the IT desk
// with its monitors in front of it, and a server rack with the switches, the firewall and the Net Pro box, their lights
// blinking. The wall screen is a hole in the WebGL picture with Net Pro's real wall screen page under it (/wall/{token},
// placed with CSS3DRenderer), so it shows exactly what Net Pro sees. Without WebGL: the wall screen, flat.
// three.js is loaded from ../three/ (Net Pro serves the guide and three.js itself: no other server, no inline import map).
import * as THREE from '../three/three.module.min.js';
import { CSS3DRenderer, CSS3DObject } from '../three/CSS3DRenderer.js';

function webgl() { try { const c = document.createElement('canvas'); return !!(c.getContext('webgl2') || c.getContext('webgl')); } catch (e) { return false; } }
const SIZE = [1920, 1080];
function frameOf(src) {
  const [w, h] = SIZE, f = document.createElement('iframe'); f.width = w; f.height = h; f.title = 'Net Pro wall screen'; f.setAttribute('tabindex', '-1'); if (src) f.src = src;
  Object.assign(f.style, { width: w + 'px', height: h + 'px', border: '0', background: '#0b0d12', pointerEvents: 'none' }); return f;
}
function blank(T) {   // no wall screen link (not an administrator): a calm placeholder
  const d = document.createElement('div'); Object.assign(d.style, { width: SIZE[0] + 'px', height: SIZE[1] + 'px', background: 'linear-gradient(135deg,#0b1430,#1b1f4a)', color: '#c9d2ff', display: 'grid', placeItems: 'center', font: '600 64px system-ui', textAlign: 'center' });
  d.textContent = T.noWall; return d;
}

function flat(host, src, T) {
  const box = document.createElement('div'); box.className = 'flat'; host.appendChild(box);
  const tv = document.createElement('div'); tv.className = 'tv'; box.appendChild(tv);
  const f = src ? frameOf(src) : blank(T); f.style.transformOrigin = '0 0'; tv.appendChild(f);
  const fit = () => { f.style.transform = `scale(${tv.clientWidth / SIZE[0]})`; }; fit();
  return { view() { }, resize: fit, dispose() { box.remove(); }, flat: true };
}

function canvasTex(w, h, paint) { const c = document.createElement('canvas'); c.width = w; c.height = h; paint(c.getContext('2d'), w, h); const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace; t.anisotropy = 4; return t; }
const M = (color, o = {}) => new THREE.MeshStandardMaterial({ color, roughness: .8, metalness: 0, ...o });

export function room(host, { room: kind, wall, reduced, T }) {
  if (!webgl()) return flat(host, wall, T);
  const W = () => host.clientWidth, H = () => host.clientHeight;
  const css = new CSS3DRenderer(); css.domElement.className = 'css'; host.appendChild(css.domElement);
  const cssScene = new THREE.Scene();
  const gl = new THREE.WebGLRenderer({ antialias: true, alpha: true }); gl.setPixelRatio(Math.min(devicePixelRatio, 2));
  gl.shadowMap.enabled = true; gl.shadowMap.type = THREE.PCFSoftShadowMap; gl.outputColorSpace = THREE.SRGBColorSpace; gl.toneMapping = THREE.ACESFilmicToneMapping; gl.toneMappingExposure = 1.0;
  gl.setClearColor(0x0f1220, 1); host.appendChild(gl.domElement);
  const scene = new THREE.Scene(); scene.fog = new THREE.Fog(0x0f1220, 16, 30);
  const cam = new THREE.PerspectiveCamera(45, 1, 0.05, 60);
  const add = (geo, mat, x, y, z, o = {}) => { const m = new THREE.Mesh(geo, mat); m.position.set(x, y, z); m.castShadow = o.cast ?? true; m.receiveShadow = o.recv ?? true; if (o.ry) m.rotation.y = o.ry; if (o.rx) m.rotation.x = o.rx; (o.to || scene).add(m); return m; };
  const label = (text, w, h, bg, fg, font) => canvasTex(w, h, g => { g.fillStyle = bg; g.fillRect(0, 0, w, h); g.fillStyle = fg; g.font = font; g.textAlign = 'center'; g.textBaseline = 'middle'; g.fillText(text, w / 2, h / 2 + 4); });
  const glow = (c, i = .9) => new THREE.MeshStandardMaterial({ color: c, emissive: c, emissiveIntensity: i, roughness: .4 });

  // ---- the room: a dark floor, blue-grey walls, strip lights ----
  const floorTex = canvasTex(1024, 1024, (g, w, h) => { g.fillStyle = '#3a4152'; g.fillRect(0, 0, w, h); g.strokeStyle = 'rgba(255,255,255,.06)'; g.lineWidth = 3; for (let i = 0; i <= 8; i++) { g.beginPath(); g.moveTo(i * 128, 0); g.lineTo(i * 128, h); g.stroke(); g.beginPath(); g.moveTo(0, i * 128); g.lineTo(w, i * 128); g.stroke(); } });
  floorTex.wrapS = floorTex.wrapT = THREE.RepeatWrapping; floorTex.repeat.set(5, 5);
  add(new THREE.PlaneGeometry(20, 16), M(0xffffff, { map: floorTex, roughness: .6 }), 0, 0, 1, { rx: -Math.PI / 2, cast: false });
  add(new THREE.PlaneGeometry(20, 3.6), M(0x2a3045), 0, 1.8, -5, { cast: false });
  add(new THREE.PlaneGeometry(16, 3.6), M(0x30364b), -8, 1.8, 1, { ry: Math.PI / 2, cast: false });
  add(new THREE.PlaneGeometry(16, 3.6), M(0x30364b), 8, 1.8, 1, { ry: -Math.PI / 2, cast: false });
  add(new THREE.PlaneGeometry(20, 16), M(0x22273a), 0, 3.6, 1, { rx: Math.PI / 2, cast: false });
  for (const x of [-4, 0, 4]) add(new THREE.BoxGeometry(2.4, 0.04, 0.12), glow(0xdfe8ff, .8), x, 3.56, 0.5, { cast: false });
  add(new THREE.BoxGeometry(20, 0.05, 0.02), glow(0x6c5cff, .9), 0, 0.35, -4.98, { cast: false });   // a violet light along the wall
  add(new THREE.PlaneGeometry(4.2, 0.4), new THREE.MeshStandardMaterial({ map: label(T.room, 1600, 150, '#2a3045', '#b9b2ff', '700 80px system-ui') }), -5.0, 3.15, -4.97, { cast: false });

  // ---- the big wall screen: Net Pro's real wall screen page ----
  const ws = { x: 0.4, y: 1.95, z: -4.95, w: 4.6 }; ws.h = ws.w * SIZE[1] / SIZE[0];
  add(new THREE.BoxGeometry(ws.w + 0.12, ws.h + 0.12, 0.06), M(0x07080c, { roughness: .3, metalness: .3 }), ws.x, ws.y, ws.z - 0.04, { cast: false });
  const hole = new THREE.Mesh(new THREE.PlaneGeometry(ws.w, ws.h), new THREE.MeshBasicMaterial({ color: 0, opacity: 0, transparent: false, blending: THREE.NoBlending, side: THREE.DoubleSide })); hole.position.set(ws.x, ws.y, ws.z); scene.add(hole);
  const el = document.createElement('div'); el.appendChild(wall ? frameOf(wall) : blank(T));
  const o = new CSS3DObject(el); o.position.set(ws.x, ws.y, ws.z); o.scale.set(ws.w / SIZE[0], ws.h / SIZE[1], 1); cssScene.add(o);

  // ---- the IT desk: a long desk, two chairs, three monitors with charts ----
  const dz = 1.6;
  add(new THREE.BoxGeometry(4.4, 0.06, 1.0), M(0xd7dbe4, { roughness: .4 }), 0.4, 0.76, dz);
  for (const x of [-1.7, 2.5]) add(new THREE.BoxGeometry(0.06, 0.74, 0.9), M(0x4b5263, { metalness: .5 }), x, 0.37, dz);
  const monTex = (n) => canvasTex(512, 300, (g, w, h) => { g.fillStyle = '#0d1226'; g.fillRect(0, 0, w, h); g.strokeStyle = '#6c8cff'; g.lineWidth = 5; g.beginPath(); for (let i = 0; i <= 40; i++) { const x = i / 40 * w, y = h * (.65 - .25 * Math.sin(i / 5 + n) - .1 * Math.sin(i * 1.7 + n)); i ? g.lineTo(x, y) : g.moveTo(x, y); } g.stroke();
    for (let i = 0; i < 12; i++) { g.fillStyle = i === 5 + n ? '#ff5d5d' : i % 4 === 1 ? '#ffb020' : '#22c55e'; g.fillRect(20 + i * 40, 24, 30, 30); } });
  [-0.9, 0.4, 1.7].forEach((x, i) => { const ry = (0.4 - x) * 0.18;
    add(new THREE.BoxGeometry(1.1, 0.66, 0.04), M(0x0b0c10, { roughness: .3 }), x, 1.22, dz - 0.25, { ry });
    add(new THREE.PlaneGeometry(1.04, 0.6), new THREE.MeshStandardMaterial({ map: monTex(i), emissive: 0xffffff, emissiveMap: monTex(i), emissiveIntensity: .55 }), x + Math.sin(ry) * 0.022, 1.22, dz - 0.25 + Math.cos(ry) * 0.022, { ry, cast: false });
    add(new THREE.BoxGeometry(0.08, 0.36, 0.08), M(0x30343f, { metalness: .5 }), x, 0.95, dz - 0.27); });
  const chair = (x, z) => { const g = new THREE.Group(); g.position.set(x, 0, z); scene.add(g);
    add(new THREE.BoxGeometry(0.55, 0.08, 0.55), M(0x3b3f8f), 0, 0.5, 0, { to: g }); add(new THREE.BoxGeometry(0.55, 0.6, 0.08), M(0x3b3f8f), 0, 0.85, 0.27, { to: g });
    add(new THREE.CylinderGeometry(0.04, 0.04, 0.45, 12), M(0x6b7280, { metalness: .6 }), 0, 0.25, 0, { to: g }); add(new THREE.CylinderGeometry(0.3, 0.3, 0.04, 20), M(0x2b2f3a), 0, 0.03, 0, { to: g }); };
  chair(-0.3, dz + 0.9); chair(1.2, dz + 0.9);

  // ---- the server rack (right): switches, the firewall, the Net Pro box, blinking lights ----
  const rx = 5.6, rz = -2.6, rry = -Math.PI / 5;
  const rack = new THREE.Group(); rack.position.set(rx, 0, rz); rack.rotation.y = rry; scene.add(rack);
  add(new THREE.BoxGeometry(0.9, 2.2, 1.0), M(0x16181f, { roughness: .4, metalness: .4 }), 0, 1.1, 0, { to: rack });
  const leds = [];
  const unit = (y, col, name, n) => { add(new THREE.BoxGeometry(0.8, 0.16, 0.05), M(col, { roughness: .4, metalness: .3 }), 0, y, 0.5, { to: rack });
    if (name) add(new THREE.PlaneGeometry(0.34, 0.08), new THREE.MeshStandardMaterial({ map: label(name, 512, 120, '#00000000', '#e5e7eb', '700 64px system-ui'), transparent: true }), -0.18, y, 0.53, { to: rack, cast: false });
    for (let i = 0; i < n; i++) { const m = add(new THREE.BoxGeometry(0.02, 0.02, 0.01), glow(0x22c55e, 1.4), 0.08 + i * 0.035, y, 0.53, { to: rack, cast: false }); leds.push(m); } };
  unit(1.95, 0x7f1d1d, T.rackFw, 6); unit(1.7, 0x1f2937, T.rackSw, 8); unit(1.48, 0x1f2937, T.rackSw, 8); unit(1.2, 0x3b2fb0, 'Net Pro', 4); unit(0.95, 0x111827, T.rackSrv, 5); unit(0.7, 0x111827, T.rackSrv, 5); unit(0.4, 0x374151, 'UPS', 3);
  // the Net Pro box on the desk end, small, with its violet light
  add(new THREE.BoxGeometry(0.28, 0.07, 0.22), M(0x1b1d26, { metalness: .5, roughness: .3 }), 2.3, 0.83, dz + 0.1);
  add(new THREE.BoxGeometry(0.1, 0.012, 0.005), glow(0x8b7bff, 1.5), 2.3, 0.84, dz + 0.212, { cast: false });
  for (const p of [[-7.2, -4.3], [-7.2, 4.0]]) { add(new THREE.CylinderGeometry(0.3, 0.24, 0.6, 24), M(0x9aa1b3), p[0], 0.3, p[1]); for (let i = 0; i < 7; i++) { const a = i / 7 * Math.PI * 2; add(new THREE.SphereGeometry(0.26, 16, 12), M(i % 2 ? 0x3f7d4e : 0x2f6b40), p[0] + Math.cos(a) * 0.17, 0.85 + (i % 3) * 0.22, p[1] + Math.sin(a) * 0.17); } }
  scene.add(new THREE.HemisphereLight(0xdfe6ff, 0x2a2f40, 1.0));
  const key = new THREE.DirectionalLight(0xffffff, 1.0); key.position.set(3, 6, 6); key.castShadow = true; key.shadow.mapSize.set(1024, 1024);
  Object.assign(key.shadow.camera, { left: -10, right: 10, top: 7, bottom: -5 }); key.shadow.bias = -0.0008; scene.add(key);
  const rim = new THREE.PointLight(0x6c5cff, 6, 9); rim.position.set(0.4, 2.4, -3.8); scene.add(rim);

  // ---- the camera: the room, the wall screen, the desk, the rack ----
  const rackFront = [rx + Math.sin(rry) * 2.7, 1.5, rz + Math.cos(rry) * 2.7];
  const views = {
    wide: { pos: [-0.4, 2.2, 7.6], at: [0.4, 1.6, -4] },
    wall: { pos: [ws.x, ws.y, ws.z + 4.3], at: [ws.x, ws.y, ws.z] },
    desk: { pos: [0.4, 1.75, dz + 2.6], at: [0.4, 1.1, dz - 0.4] },
    rack: { pos: rackFront, at: [rx, 1.2, rz] },
  };
  const cur = { pos: new THREE.Vector3(...views.wide.pos), at: new THREE.Vector3(...views.wide.at) }; let anim = null, blink = null;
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
  if (!reduced) blink = setInterval(() => { for (const m of leds) if (Math.random() < .3) m.material.emissiveIntensity = Math.random() < .5 ? .2 : 1.6; draw(); }, 450);   // the rack's lights
  if (bar) { bar.innerHTML = Object.keys(views).map(k => `<button type="button" data-v="${k}">${T.views[k] || k}</button>`).join(''); bar.querySelectorAll('button').forEach(b => b.onclick = () => view(b.dataset.v)); }
  const ro = new ResizeObserver(resize); ro.observe(host); resize(); view(kind === 'admin' ? 'rack' : 'wide');
  return { view, resize, flat: false, dispose() { ro.disconnect(); cancelAnimationFrame(anim); clearInterval(blink); gl.dispose(); gl.domElement.remove(); css.domElement.remove(); } };
}
