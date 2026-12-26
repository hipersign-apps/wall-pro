// 26 Dec 2026: the live guide's 3D hotel lobby (three.js r170, MIT). The TV behind reception is a hole in the WebGL
// picture; under it, CSS3DRenderer places the real Sign Pro player (a Simulator virtual screen) at the same spot, so
// the TV shows exactly what a real screen would. The picture is drawn only when something changes (the camera, the
// size), not 60 times a second. Without WebGL, a flat picture of the lobby with the same player in its TV.
import * as THREE from 'three';
import { CSS3DRenderer, CSS3DObject } from '/vendor/three/CSS3DRenderer.js';

const TVW = 1.92, TVH = 1.08, TVPOS = new THREE.Vector3(0, 2.3, -3.84);
const VIEWS = { wide: { pos: [0, 1.8, 3.7], at: [0, 1.65, -3] }, desk: { pos: [2.6, 1.6, 1.4], at: [0, 1.7, -3.2] }, close: { pos: [0, 2.15, -0.35], at: [0, 2.2, -3.84] } };

function webgl() { try { const c = document.createElement('canvas'); return !!(c.getContext('webgl2') || c.getContext('webgl')); } catch (e) { return false; } }
function playerFrame(src) {
  const f = document.createElement('iframe'); f.width = 1920; f.height = 1080; f.title = 'Lobby TV';
  Object.assign(f.style, { width: '1920px', height: '1080px', border: '0', background: '#050608', pointerEvents: 'none' });
  f.setAttribute('tabindex', '-1'); if (src) f.src = src; return f;
}
function standby(T) { return 'data:text/html;charset=utf-8,' + encodeURIComponent(`<body style="margin:0;height:100vh;display:grid;place-items:center;background:#07080c;color:#5d6380;font:600 54px system-ui">${T.tvOff}</body>`); }

function flat(host, T) {
  const box = document.createElement('div'); box.className = 'flat'; const tv = document.createElement('div'); tv.className = 'tv';
  const f = playerFrame(standby(T)); tv.appendChild(f); box.appendChild(tv); host.appendChild(box);
  const fit = () => { f.style.transform = `scale(${tv.clientWidth / 1920})`; }; fit();
  return { screen(src) { f.src = src || standby(T); }, view() { }, resize: fit, flat: true };
}

function canvasTex(w, h, paint) { const c = document.createElement('canvas'); c.width = w; c.height = h; paint(c.getContext('2d'), w, h); const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace; t.anisotropy = 4; return t; }

export function lobby(host, { reduced, T }) {
  if (!webgl()) return flat(host, T);
  const W = () => host.clientWidth, H = () => host.clientHeight;
  // The player, in its own CSS 3D layer under the WebGL picture.
  const css = new CSS3DRenderer(); css.domElement.className = 'css'; host.appendChild(css.domElement);
  const frame = playerFrame(standby(T)); const tvEl = document.createElement('div'); tvEl.appendChild(frame);
  const tvObj = new CSS3DObject(tvEl); tvObj.position.copy(TVPOS); tvObj.scale.set(TVW / 1920, TVH / 1080, 1);
  const cssScene = new THREE.Scene(); cssScene.add(tvObj);

  const gl = new THREE.WebGLRenderer({ antialias: true, alpha: true }); gl.setPixelRatio(Math.min(devicePixelRatio, 2));
  gl.shadowMap.enabled = true; gl.shadowMap.type = THREE.PCFSoftShadowMap; gl.outputColorSpace = THREE.SRGBColorSpace; gl.toneMapping = THREE.ACESFilmicToneMapping; gl.toneMappingExposure = 1.05;
  gl.setClearColor(0x1d2033, 1); host.appendChild(gl.domElement);
  const scene = new THREE.Scene(); scene.fog = new THREE.Fog(0x1d2033, 14, 26);
  const cam = new THREE.PerspectiveCamera(45, 1, 0.05, 60);

  const M = (color, o = {}) => new THREE.MeshStandardMaterial({ color, roughness: .8, metalness: 0, ...o });
  const add = (geo, mat, x, y, z, o = {}) => { const m = new THREE.Mesh(geo, mat); m.position.set(x, y, z); m.castShadow = o.cast ?? true; m.receiveShadow = o.recv ?? true; if (o.ry) m.rotation.y = o.ry; if (o.rx) m.rotation.x = o.rx; scene.add(m); return m; };

  // Room: a warm wooden floor, cream walls, a dark feature wall behind reception.
  const wood = canvasTex(1024, 1024, (g, w, h) => { g.fillStyle = '#b48a62'; g.fillRect(0, 0, w, h); for (let i = 0; i < 16; i++) { g.fillStyle = `hsl(28,${30 + (i * 7) % 14}%,${44 + (i * 13) % 10}%)`; g.fillRect(0, i * 64, w, 62); g.fillStyle = 'rgba(0,0,0,.12)'; g.fillRect(((i * 397) % w), i * 64, 3, 62); } });
  wood.wrapS = wood.wrapT = THREE.RepeatWrapping; wood.repeat.set(3, 3);
  add(new THREE.PlaneGeometry(16, 16), M(0xffffff, { map: wood, roughness: .55 }), 0, 0, 0, { rx: -Math.PI / 2, cast: false });
  add(new THREE.PlaneGeometry(16, 5), M(0xf0e9de), 0, 2.5, -4, { cast: false });
  add(new THREE.PlaneGeometry(9, 5), M(0xefe6d8), -5.5, 2.5, 0.5, { ry: Math.PI / 2, cast: false });
  add(new THREE.PlaneGeometry(9, 5), M(0xefe6d8), 5.5, 2.5, 0.5, { ry: -Math.PI / 2, cast: false });
  const slat = M(0x2f3446, { roughness: .6 });
  add(new THREE.BoxGeometry(6.4, 4.2, 0.06), slat, 0, 2.1, -3.98, { cast: false });
  for (let i = -15; i <= 15; i++) add(new THREE.BoxGeometry(0.06, 4.2, 0.05), M(0x3a4057, { roughness: .5 }), i * 0.2, 2.1, -3.92, { cast: false });
  add(new THREE.BoxGeometry(16, 0.3, 0.6), M(0xf6f1e8), 0, 4.85, -3.7, { cast: false });   // ceiling edge

  // The TV: a thin black frame and a "hole" that lets the real player show through.
  add(new THREE.BoxGeometry(TVW + 0.08, TVH + 0.08, 0.05), M(0x0b0c10, { roughness: .35, metalness: .4 }), TVPOS.x, TVPOS.y, TVPOS.z - 0.03);
  const hole = new THREE.Mesh(new THREE.PlaneGeometry(TVW, TVH), new THREE.MeshBasicMaterial({ color: 0x000000, opacity: 0, transparent: false, blending: THREE.NoBlending, side: THREE.DoubleSide }));
  hole.position.copy(TVPOS); scene.add(hole);

  // Reception desk with a brass line and the hotel's name.
  const name = canvasTex(1024, 128, (g, w, h) => { g.fillStyle = '#f7f3ec'; g.fillRect(0, 0, w, h); g.fillStyle = '#9b7a3c'; g.font = '600 58px Georgia, serif'; g.textAlign = 'center'; g.textBaseline = 'middle'; g.fillText(T.hotel, w / 2, h / 2 + 4); });
  add(new THREE.BoxGeometry(4.4, 1.05, 0.9), M(0xf7f3ec, { roughness: .4 }), 0, 0.525, -2.55);
  add(new THREE.BoxGeometry(4.5, 0.06, 1.0), M(0x2b2f3d, { roughness: .3, metalness: .2 }), 0, 1.08, -2.55);
  add(new THREE.BoxGeometry(4.42, 0.04, 0.02), M(0xc9a45c, { metalness: .8, roughness: .3 }), 0, 0.2, -2.09, { cast: false });
  add(new THREE.PlaneGeometry(2.4, 0.3), new THREE.MeshStandardMaterial({ map: name, roughness: .5 }), 0, 0.68, -2.095, { cast: false });
  add(new THREE.BoxGeometry(0.34, 0.24, 0.02), M(0x111318, { roughness: .3 }), -1.2, 1.25, -2.7, { ry: .3 });   // a monitor on the desk
  add(new THREE.CylinderGeometry(0.1, 0.13, 0.05, 20), M(0x222), -1.2, 1.13, -2.7);

  // Plants, a sofa and two pendant lights, so it reads as a lobby at a glance.
  const plant = (x, z, s = 1) => {
    add(new THREE.CylinderGeometry(0.28 * s, 0.22 * s, 0.6 * s, 24), M(0xd9cfc0, { roughness: .5 }), x, 0.3 * s, z);
    for (let i = 0; i < 7; i++) { const a = i / 7 * Math.PI * 2; add(new THREE.SphereGeometry(0.26 * s, 16, 12), M(i % 2 ? 0x3f7d4e : 0x2f6b40), x + Math.cos(a) * 0.17 * s, (0.85 + (i % 3) * 0.22) * s, z + Math.sin(a) * 0.17 * s); }
  };
  plant(-3.6, -3.2, 1.2); plant(3.6, -3.2, 1.2); plant(-4.6, 1.4);
  const sofa = M(0x5a6a8c, { roughness: .9 });
  add(new THREE.BoxGeometry(2.4, 0.42, 0.9), sofa, 3.4, 0.21, 1.3, { ry: -Math.PI / 2 });
  add(new THREE.BoxGeometry(2.4, 0.5, 0.2), sofa, 3.8, 0.62, 1.3, { ry: -Math.PI / 2 });
  add(new THREE.BoxGeometry(0.9, 0.36, 0.9), M(0x2b2f3d, { roughness: .35 }), 2.2, 0.18, 1.3);
  for (const x of [-1.4, 1.4]) { add(new THREE.CylinderGeometry(0.006, 0.006, 1.2), M(0x111), x, 4.1, -2.4, { cast: false }); const b = add(new THREE.SphereGeometry(0.16, 20, 14), new THREE.MeshStandardMaterial({ color: 0xfff1d6, emissive: 0xffd9a0, emissiveIntensity: 1.4 }), x, 3.45, -2.4, { cast: false }); b.castShadow = false; }

  // Light: soft sky light, a warm key light with shadows, and the pendants' glow.
  scene.add(new THREE.HemisphereLight(0xfff6ea, 0x5b4a3a, 1.1));
  const key = new THREE.DirectionalLight(0xfff1dc, 1.6); key.position.set(3, 6, 4); key.castShadow = true; key.shadow.mapSize.set(1024, 1024);
  Object.assign(key.shadow.camera, { left: -7, right: 7, top: 6, bottom: -4 }); key.shadow.bias = -0.0008; scene.add(key);
  for (const x of [-1.4, 1.4]) { const p = new THREE.PointLight(0xffd9a0, 4, 5, 2); p.position.set(x, 3.3, -2.4); scene.add(p); }

  // The camera and its viewpoints (no free flying: fixed places that always look right).
  const cur = { pos: new THREE.Vector3(...VIEWS.wide.pos), at: new THREE.Vector3(...VIEWS.wide.at) };
  let anim = null;
  const draw = () => { cam.position.copy(cur.pos); cam.lookAt(cur.at); gl.render(scene, cam); css.render(cssScene, cam); };
  const resize = () => { const w = W(), h = H(); if (!w || !h) return; gl.setSize(w, h); css.setSize(w, h); cam.aspect = w / h; cam.fov = w / h < 1.3 ? 58 : 45; cam.updateProjectionMatrix(); draw(); };
  function view(name) {
    const v = VIEWS[name]; if (!v) return; views.querySelectorAll('button').forEach(b => b.classList.toggle('on', b.dataset.v === name));
    const p0 = cur.pos.clone(), a0 = cur.at.clone(), p1 = new THREE.Vector3(...v.pos), a1 = new THREE.Vector3(...v.at);
    if (reduced) { cur.pos.copy(p1); cur.at.copy(a1); return draw(); }
    const t0 = performance.now(), dur = 1400; cancelAnimationFrame(anim);
    const stepF = t => { const k = Math.min(1, (t - t0) / dur), e = k < .5 ? 4 * k * k * k : 1 - Math.pow(-2 * k + 2, 3) / 2; cur.pos.lerpVectors(p0, p1, e); cur.at.lerpVectors(a0, a1, e); draw(); if (k < 1) anim = requestAnimationFrame(stepF); };
    anim = requestAnimationFrame(stepF);
  }
  const views = host.querySelector('.views') || host;
  views.innerHTML = Object.keys(VIEWS).map(k => `<button type="button" data-v="${k}">${T.views[k]}</button>`).join('');
  views.querySelectorAll('button').forEach(b => b.onclick = () => view(b.dataset.v));
  new ResizeObserver(resize).observe(host); resize(); view('wide');
  return { screen(src) { frame.src = src || standby(T); }, view, resize, flat: false };
}
