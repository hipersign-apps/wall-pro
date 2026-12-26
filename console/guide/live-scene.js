// 26 Dec 2026: the live guide's 3D rooms (three.js r170, MIT): a hotel lobby, a retail shop, a restaurant and a
// corporate office. Every screen in a room is a hole in the WebGL picture; under it, CSS3DRenderer places the real
// Sign Pro player (a Simulator virtual screen) at the same spot, so each screen shows exactly what a real one would.
// The picture is drawn only when something changes (the camera, the size), not 60 times a second. Without WebGL, a
// flat row of the same screens.
import * as THREE from 'three';
import { CSS3DRenderer, CSS3DObject } from '/vendor/three/CSS3DRenderer.js';

// Each screen: where it is, its size in metres, which way it faces (ry), and whether it stands upright (portrait).
export const VENUES = {
  lobby: {
    screens: { tv: { pos: [0, 2.3, -3.84], w: 1.92, h: 1.08, ry: 0 }, lift: { pos: [5.44, 2.05, 0.2], w: 1.3, h: 0.73, ry: -Math.PI / 2 }, gkiosk: { pos: [2.7, 1.32, 0.9], w: 0.95, h: 0.53, ry: -0.55, touch: true, stand: true } },
    wide: { pos: [0, 1.8, 3.7], at: [0.6, 1.65, -3] },
  },
  retail: {
    screens: { totem: { pos: [-2.6, 1.32, 0.4], w: 0.86, h: 1.53, ry: 0.35, portrait: true }, counter: { pos: [1.6, 2.45, -3.84], w: 1.6, h: 0.9, ry: 0 }, skiosk: { pos: [3.1, 1.32, 2.0], w: 0.86, h: 1.53, ry: -0.6, portrait: true, touch: true, stand: true } },
    wide: { pos: [0.2, 1.75, 4.4], at: [-0.2, 1.5, -2.5] },
  },
  restaurant: {
    screens: { b1: { pos: [-2.05, 2.75, -3.82], w: 1.8, h: 1.01, ry: 0.06 }, b2: { pos: [0, 2.75, -3.84], w: 1.8, h: 1.01, ry: 0 }, b3: { pos: [2.05, 2.75, -3.82], w: 1.8, h: 1.01, ry: -0.06 }, okiosk: { pos: [-4.3, 1.32, 2.6], w: 0.86, h: 1.53, ry: 0.8, portrait: true, touch: true, stand: true } },
    wide: { pos: [0, 1.7, 3.9], at: [0, 2.0, -3] },
  },
  office: {
    screens: { reception: { pos: [-1.3, 2.2, -3.84], w: 1.7, h: 0.96, ry: 0 }, meeting: { pos: [-5.44, 1.75, 0.3], w: 1.5, h: 0.84, ry: Math.PI / 2 }, newtv: { pos: [5.44, 1.95, -0.6], w: 1.4, h: 0.79, ry: -Math.PI / 2, real: true } },
    wide: { pos: [1.6, 1.75, 3.9], at: [-1.6, 1.6, -2.4] },
  },
  // The head office: the same office, for the administrators' lessons (users, approvals, ad sales, licence, log, system, API).
  admin: {
    screens: { reception: { pos: [-1.3, 2.2, -3.84], w: 1.7, h: 0.96, ry: 0 }, meeting: { pos: [-5.44, 1.75, 0.3], w: 1.5, h: 0.84, ry: Math.PI / 2 } },
    wide: { pos: [1.6, 1.75, 3.9], at: [-1.6, 1.6, -2.4] },
  },
};

function webgl() { try { const c = document.createElement('canvas'); return !!(c.getContext('webgl2') || c.getContext('webgl')); } catch (e) { return false; } }
// A portrait screen is a landscape panel turned on its side, as a real totem is: the player draws its picture turned
// a quarter, so the frame stays landscape (1920 × 1080) and is turned back a quarter here to stand upright.
function playerFrame() {
  const w = 1920, h = 1080;
  const f = document.createElement('iframe'); f.width = w; f.height = h; f.title = 'Screen'; f.setAttribute('tabindex', '-1');
  Object.assign(f.style, { width: w + 'px', height: h + 'px', border: '0', background: '#050608', pointerEvents: 'none' }); return f;
}
const standby = (T, portrait) => 'data:text/html;charset=utf-8,' + encodeURIComponent(`<body style="margin:0;height:100vh;display:grid;place-items:center;background:#07080c;color:#5d6380;font:600 54px system-ui;text-align:center"><div style="${portrait ? 'transform:rotate(90deg)' : ''}">${T.tvOff}</div></body>`);

function flat(host, venue, T) {
  const box = document.createElement('div'); box.className = 'flat'; host.appendChild(box); const frames = {};
  for (const [k, s] of Object.entries(VENUES[venue].screens)) {
    const tv = document.createElement('div'); tv.className = 'tv' + (s.portrait ? ' p' : ''); const f = playerFrame(); f.src = standby(T, s.portrait); if (s.touch) f.style.pointerEvents = 'auto'; tv.appendChild(f); box.appendChild(tv); frames[k] = { f, tv, s };
  }
  const fit = () => { for (const { f, tv, s } of Object.values(frames)) f.style.transform = s.portrait ? `translateY(${tv.clientHeight}px) rotate(-90deg) scale(${tv.clientHeight / 1920})` : `scale(${tv.clientWidth / 1920})`; }; fit();
  return { screen(k, src) { if (frames[k] && frames[k].f.dataset.src !== (src || '')) { frames[k].f.dataset.src = src || ''; frames[k].f.src = src || standby(T, frames[k].s.portrait); } }, frame: k => frames[k]?.f, view() { }, resize: fit, dispose() { box.remove(); }, flat: true };
}

function canvasTex(w, h, paint) { const c = document.createElement('canvas'); c.width = w; c.height = h; paint(c.getContext('2d'), w, h); const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace; t.anisotropy = 4; return t; }
const M = (color, o = {}) => new THREE.MeshStandardMaterial({ color, roughness: .8, metalness: 0, ...o });

export function room(host, { venue, reduced, T }) {
  if (!webgl()) return flat(host, venue, T);
  const V = VENUES[venue];
  const W = () => host.clientWidth, H = () => host.clientHeight;
  const css = new CSS3DRenderer(); css.domElement.className = 'css'; host.appendChild(css.domElement);
  const cssScene = new THREE.Scene(); const frames = {};
  const gl = new THREE.WebGLRenderer({ antialias: true, alpha: true }); gl.setPixelRatio(Math.min(devicePixelRatio, 2));
  gl.shadowMap.enabled = true; gl.shadowMap.type = THREE.PCFSoftShadowMap; gl.outputColorSpace = THREE.SRGBColorSpace; gl.toneMapping = THREE.ACESFilmicToneMapping; gl.toneMappingExposure = 1.05;
  gl.setClearColor(0x1d2033, 1); host.appendChild(gl.domElement);
  const scene = new THREE.Scene(); scene.fog = new THREE.Fog(0x1d2033, 14, 26);
  const cam = new THREE.PerspectiveCamera(45, 1, 0.05, 60);
  const add = (geo, mat, x, y, z, o = {}) => { const m = new THREE.Mesh(geo, mat); m.position.set(x, y, z); m.castShadow = o.cast ?? true; m.receiveShadow = o.recv ?? true; if (o.ry) m.rotation.y = o.ry; if (o.rx) m.rotation.x = o.rx; (o.to || scene).add(m); return m; };
  const label = (text, w, h, bg, fg, font) => canvasTex(w, h, (g) => { g.fillStyle = bg; g.fillRect(0, 0, w, h); g.fillStyle = fg; g.font = font; g.textAlign = 'center'; g.textBaseline = 'middle'; g.fillText(text, w / 2, h / 2 + 4); });

  // ---- the shell every room shares: floor, walls ----
  const floorTex = (base, stripe) => { const t = canvasTex(1024, 1024, (g, w, h) => { g.fillStyle = base; g.fillRect(0, 0, w, h); for (let i = 0; i < 16; i++) { g.fillStyle = stripe(i); g.fillRect(0, i * 64, w, 62); g.fillStyle = 'rgba(0,0,0,.10)'; g.fillRect((i * 397) % w, i * 64, 3, 62); } }); t.wrapS = t.wrapT = THREE.RepeatWrapping; t.repeat.set(3, 3); return t; };
  const shell = ({ floor, wall, side }) => {
    add(new THREE.PlaneGeometry(16, 16), M(0xffffff, { map: floor, roughness: .55 }), 0, 0, 0, { rx: -Math.PI / 2, cast: false });
    add(new THREE.PlaneGeometry(16, 5), M(wall), 0, 2.5, -4, { cast: false });
    add(new THREE.PlaneGeometry(9, 5), M(side), -5.5, 2.5, 0.5, { ry: Math.PI / 2, cast: false });
    add(new THREE.PlaneGeometry(9, 5), M(side), 5.5, 2.5, 0.5, { ry: -Math.PI / 2, cast: false });
    add(new THREE.BoxGeometry(16, 0.3, 0.6), M(0xf6f1e8), 0, 4.85, -3.7, { cast: false });
  };
  const plant = (x, z, s = 1) => {
    add(new THREE.CylinderGeometry(0.28 * s, 0.22 * s, 0.6 * s, 24), M(0xd9cfc0, { roughness: .5 }), x, 0.3 * s, z);
    for (let i = 0; i < 7; i++) { const a = i / 7 * Math.PI * 2; add(new THREE.SphereGeometry(0.26 * s, 16, 12), M(i % 2 ? 0x3f7d4e : 0x2f6b40), x + Math.cos(a) * 0.17 * s, (0.85 + (i % 3) * 0.22) * s, z + Math.sin(a) * 0.17 * s); }
  };
  const pendant = (x, z, y = 3.45, c = 0xffd9a0) => { add(new THREE.CylinderGeometry(0.006, 0.006, 4.8 - y - 0.15), M(0x111111), x, (4.8 + y) / 2, z, { cast: false }); const b = add(new THREE.SphereGeometry(0.16, 20, 14), new THREE.MeshStandardMaterial({ color: 0xfff1d6, emissive: c, emissiveIntensity: 1.4 }), x, y, z, { cast: false }); b.castShadow = false; const p = new THREE.PointLight(c, 3.5, 5, 2); p.position.set(x, y - 0.15, z); scene.add(p); };
  const chair = (x, z, ry, col = 0x2b2f3d) => { const g = new THREE.Group(); g.position.set(x, 0, z); g.rotation.y = ry; scene.add(g); add(new THREE.BoxGeometry(0.46, 0.06, 0.46), M(col), 0, 0.46, 0, { to: g }); add(new THREE.BoxGeometry(0.46, 0.5, 0.05), M(col), 0, 0.72, -0.21, { to: g }); for (const [a, b] of [[-.2, -.2], [.2, -.2], [-.2, .2], [.2, .2]]) add(new THREE.CylinderGeometry(0.02, 0.02, 0.46), M(0x777777, { metalness: .6 }), a, 0.23, b, { to: g }); };

  // ---- the rooms ----
  if (venue === 'lobby') {
    shell({ floor: floorTex('#b48a62', i => `hsl(28,${30 + (i * 7) % 14}%,${44 + (i * 13) % 10}%)`), wall: 0xf0e9de, side: 0xefe6d8 });
    add(new THREE.BoxGeometry(6.4, 4.2, 0.06), M(0x2f3446, { roughness: .6 }), 0, 2.1, -3.98, { cast: false });
    for (let i = -15; i <= 15; i++) add(new THREE.BoxGeometry(0.06, 4.2, 0.05), M(0x3a4057, { roughness: .5 }), i * 0.2, 2.1, -3.92, { cast: false });
    add(new THREE.BoxGeometry(4.4, 1.05, 0.9), M(0xf7f3ec, { roughness: .4 }), 0, 0.525, -2.55);
    add(new THREE.BoxGeometry(4.5, 0.06, 1.0), M(0x2b2f3d, { roughness: .3, metalness: .2 }), 0, 1.08, -2.55);
    add(new THREE.BoxGeometry(4.42, 0.04, 0.02), M(0xc9a45c, { metalness: .8, roughness: .3 }), 0, 0.2, -2.09, { cast: false });
    add(new THREE.PlaneGeometry(2.4, 0.3), new THREE.MeshStandardMaterial({ map: label(T.hotel, 1024, 128, '#f7f3ec', '#9b7a3c', '600 58px Georgia, serif'), roughness: .5 }), 0, 0.68, -2.095, { cast: false });
    add(new THREE.BoxGeometry(1.6, 2.6, 0.08), M(0xb9a27a, { metalness: .7, roughness: .3 }), 5.46, 1.3, 2.2, { ry: -Math.PI / 2 });   // the lift doors
    add(new THREE.BoxGeometry(0.02, 2.6, 0.09), M(0x6b5a3e), 5.42, 1.3, 2.2, { ry: -Math.PI / 2 });
    plant(-3.6, -3.2, 1.2); plant(3.6, -3.2, 1.2); plant(-4.6, 2.6);
    const sofa = M(0x5a6a8c, { roughness: .9 });
    add(new THREE.BoxGeometry(2.4, 0.42, 0.9), sofa, -3.4, 0.21, 1.0, { ry: Math.PI / 2 }); add(new THREE.BoxGeometry(2.4, 0.5, 0.2), sofa, -3.8, 0.62, 1.0, { ry: Math.PI / 2 });
    add(new THREE.BoxGeometry(0.9, 0.36, 0.9), M(0x2b2f3d, { roughness: .35 }), -2.2, 0.18, 1.0);
    pendant(-1.4, -2.4); pendant(1.4, -2.4);
  } else if (venue === 'retail') {
    shell({ floor: floorTex('#d9d6cf', i => `hsl(40,6%,${80 + (i * 13) % 8}%)`), wall: 0xf7f5f1, side: 0xf1eee8 });
    add(new THREE.PlaneGeometry(16, 1.0), new THREE.MeshStandardMaterial({ map: label(T.shop, 2048, 128, '#111827', '#f5f5f5', '700 70px system-ui'), roughness: .5 }), 0, 4.1, -3.97, { cast: false });
    const shelf = (x, z, ry) => { const g = new THREE.Group(); g.position.set(x, 0, z); g.rotation.y = ry; scene.add(g); add(new THREE.BoxGeometry(2.2, 2.0, 0.5), M(0xece7df), 0, 1.0, 0, { to: g });
      const cols = [0xe76f51, 0x2a9d8f, 0xe9c46a, 0x264653, 0xf4a261, 0x8ab17d]; for (let r = 0; r < 3; r++) for (let i = 0; i < 6; i++) add(new THREE.BoxGeometry(0.28, 0.42, 0.3), M(cols[(i + r * 2) % 6], { roughness: .6 }), -0.9 + i * 0.36, 0.42 + r * 0.6, 0.12, { to: g }); };
    shelf(-1.6, -3.6, 0); shelf(4.9, -1.2, -Math.PI / 2); shelf(4.9, 1.4, -Math.PI / 2);
    add(new THREE.BoxGeometry(2.6, 1.0, 0.8), M(0x1f2937, { roughness: .35 }), 1.6, 0.5, -2.5);   // the counter
    add(new THREE.BoxGeometry(2.7, 0.05, 0.9), M(0xd1d5db, { roughness: .2, metalness: .3 }), 1.6, 1.02, -2.5);
    add(new THREE.BoxGeometry(0.3, 0.25, 0.3), M(0x111318), 1.2, 1.17, -2.5);
    // The entrance totem: a slim white stand around the portrait screen.
    const s = V.screens.totem; const tg = new THREE.Group(); tg.position.set(s.pos[0], 0, s.pos[2]); tg.rotation.y = s.ry; scene.add(tg);
    add(new THREE.BoxGeometry(s.w + 0.14, 2.15, 0.12), M(0xf4f4f5, { roughness: .35 }), 0, 1.075, -0.075, { to: tg });
    add(new THREE.BoxGeometry(0.7, 0.04, 0.45), M(0xd4d4d8), 0, 0.02, -0.05, { to: tg });
    add(new THREE.PlaneGeometry(s.w, 0.16), new THREE.MeshStandardMaterial({ map: label(T.shopShort, 512, 96, '#f4f4f5', '#111827', '700 46px system-ui') }), 0, 0.36, -0.012, { to: tg, cast: false });
    for (const x of [-1.5, 0, 1.5]) add(new THREE.BoxGeometry(0.8, 0.04, 0.12), new THREE.MeshStandardMaterial({ color: 0xffffff, emissive: 0xffffff, emissiveIntensity: .8 }), x, 4.62, -1, { cast: false });
    plant(-4.7, -3.2);
  } else if (venue === 'restaurant') {
    shell({ floor: floorTex('#7a5a43', i => `hsl(22,${32 + (i * 7) % 12}%,${30 + (i * 13) % 8}%)`), wall: 0x2b2b30, side: 0xe9dfd1 });
    const brick = canvasTex(1024, 512, (g, w, h) => { g.fillStyle = '#7d3c2a'; g.fillRect(0, 0, w, h); g.fillStyle = '#5c2a1d'; for (let r = 0; r < 16; r++) { g.fillRect(0, r * 32, w, 3); for (let c = 0; c < 9; c++) g.fillRect(((c * 128) + (r % 2) * 64) % w, r * 32, 3, 32); } });
    brick.wrapS = brick.wrapT = THREE.RepeatWrapping; brick.repeat.set(2, 1.4);
    add(new THREE.PlaneGeometry(8, 1.9), M(0xffffff, { map: brick }), 0, 0.95, -3.97, { cast: false });
    add(new THREE.BoxGeometry(7.0, 1.05, 0.9), M(0x3b2f2a, { roughness: .5 }), 0, 0.525, -2.6);   // the counter
    add(new THREE.BoxGeometry(7.1, 0.06, 1.0), M(0xd8cfc2, { roughness: .25 }), 0, 1.08, -2.6);
    for (let i = -3; i <= 3; i++) { add(new THREE.CylinderGeometry(0.2, 0.2, 0.05, 24), M(0x1f1f1f), i * 0.95, 0.78, -1.75); add(new THREE.CylinderGeometry(0.03, 0.03, 0.76), M(0x9ca3af, { metalness: .7 }), i * 0.95, 0.39, -1.75); }
    for (const [x, z] of [[-3, 1.2], [3, 1.2]]) { add(new THREE.CylinderGeometry(0.55, 0.55, 0.05, 32), M(0xd8cfc2, { roughness: .3 }), x, 0.75, z); add(new THREE.CylinderGeometry(0.05, 0.05, 0.74), M(0x333333), x, 0.37, z); chair(x - 0.8, z, Math.PI / 2, 0x8b5e3c); chair(x + 0.8, z, -Math.PI / 2, 0x8b5e3c); }
    add(new THREE.PlaneGeometry(3, 0.5), new THREE.MeshStandardMaterial({ map: label(T.cafe, 1024, 160, '#2b2b30', '#f2c14e', '700 86px Georgia, serif') }), 0, 4.4, -3.97, { cast: false });
    pendant(-2.6, -1.4, 3.3, 0xffc27a); pendant(-0.9, -1.4, 3.3, 0xffc27a); pendant(0.9, -1.4, 3.3, 0xffc27a); pendant(2.6, -1.4, 3.3, 0xffc27a);
  } else {   // office (and the head office)
    shell({ floor: floorTex('#9aa1a9', i => `hsl(210,6%,${58 + (i * 13) % 8}%)`), wall: 0xf3f4f6, side: 0xeef0f3 });
    add(new THREE.BoxGeometry(5, 4.2, 0.06), M(0x1e3a5f, { roughness: .6 }), -1.3, 2.1, -3.98, { cast: false });
    add(new THREE.PlaneGeometry(2.6, 0.4), new THREE.MeshStandardMaterial({ map: label(T.company, 1024, 160, '#1e3a5f', '#ffffff', '700 80px system-ui') }), -1.3, 3.35, -3.94, { cast: false });
    add(new THREE.BoxGeometry(3.0, 1.05, 0.8), M(0xffffff, { roughness: .35 }), -1.3, 0.525, -2.4);
    add(new THREE.BoxGeometry(3.1, 0.05, 0.9), M(0x9ca3af, { roughness: .3, metalness: .3 }), -1.3, 1.07, -2.4);
    // A glass meeting room on the left, its screen on the wall.
    add(new THREE.BoxGeometry(0.03, 2.6, 4.2), new THREE.MeshPhysicalMaterial({ color: 0xdbeafe, transparent: true, opacity: 0.18, roughness: 0.05 }), -3.2, 1.3, 0.3, { cast: false });
    add(new THREE.BoxGeometry(1.2, 0.05, 2.4), M(0xf8fafc, { roughness: .3 }), -4.4, 0.74, 0.3); add(new THREE.BoxGeometry(0.1, 0.72, 0.1), M(0x666666), -4.4, 0.37, 0.3);
    for (const z of [-0.5, 0.3, 1.1]) chair(-3.65, z, -Math.PI / 2, 0x374151);
    chair(2.4, 1.0, 0.4, 0x2563eb); chair(3.2, 1.0, -0.4, 0x2563eb); add(new THREE.CylinderGeometry(0.35, 0.35, 0.04, 24), M(0xffffff), 2.8, 0.5, 1.4); add(new THREE.CylinderGeometry(0.04, 0.04, 0.5), M(0x666666), 2.8, 0.25, 1.4);
    plant(3.6, -3.2, 1.2); plant(1.4, -3.3);
    for (const x of [-2.5, 0, 2.5]) add(new THREE.BoxGeometry(1.4, 0.04, 0.2), new THREE.MeshStandardMaterial({ color: 0xffffff, emissive: 0xffffff, emissiveIntensity: .7 }), x, 4.62, -0.5, { cast: false });
  }
  scene.add(new THREE.HemisphereLight(0xfff6ea, 0x5b4a3a, venue === 'restaurant' ? 0.9 : 1.1));
  const key = new THREE.DirectionalLight(0xfff1dc, 1.5); key.position.set(3, 6, 4); key.castShadow = true; key.shadow.mapSize.set(1024, 1024);
  Object.assign(key.shadow.camera, { left: -7, right: 7, top: 6, bottom: -4 }); key.shadow.bias = -0.0008; scene.add(key);

  // ---- the screens: a frame, a hole, and the player under it ----
  const views = { wide: V.wide };
  for (const [k, s] of Object.entries(V.screens)) {
    const g = new THREE.Group(); g.position.set(...s.pos); g.rotation.y = s.ry; scene.add(g);
    add(new THREE.BoxGeometry(s.w + 0.07, s.h + 0.07, 0.05), M(0x0b0c10, { roughness: .35, metalness: .4 }), 0, 0, -0.03, { to: g });
    const hole = new THREE.Mesh(new THREE.PlaneGeometry(s.w, s.h), new THREE.MeshBasicMaterial({ color: 0, opacity: 0, transparent: false, blending: THREE.NoBlending, side: THREE.DoubleSide })); g.add(hole);
    if (s.stand) {   // a touch kiosk: a slim stand with a base under the screen
      add(new THREE.BoxGeometry((s.portrait ? s.w : s.w * 0.6) + 0.14, s.pos[1] + s.h / 2 + 0.06, 0.12), M(0xe5e7eb, { roughness: .35 }), 0, -(s.pos[1] - (s.pos[1] + s.h / 2 + 0.06) / 2) , -0.08, { to: g });
      add(new THREE.BoxGeometry(0.7, 0.04, 0.5), M(0xd4d4d8), 0, -s.pos[1] + 0.02, -0.08, { to: g });
    }
    const f = playerFrame(); f.src = standby(T, s.portrait); if (s.touch) { f.style.pointerEvents = 'auto'; f.title = 'Touch screen'; } const el = document.createElement('div'); el.appendChild(f);
    const o = new CSS3DObject(el); o.position.set(...s.pos);
    if (s.portrait) { o.rotation.set(0, s.ry, Math.PI / 2); o.scale.set(s.h / 1920, s.w / 1080, 1); } else { o.rotation.y = s.ry; o.scale.set(s.w / 1920, s.h / 1080, 1); }
    cssScene.add(o); frames[k] = f;
    // A close-up of each screen: straight in front of it, far enough to see all of it and a little of the room.
    const n = new THREE.Vector3(Math.sin(s.ry), 0, Math.cos(s.ry)), d = (Math.max(s.w, s.h * 1.6) * 1.45 + 0.4) * (s.touch ? 0.72 : 1);
    const p = new THREE.Vector3(...s.pos).addScaledVector(n, d); p.y = Math.max(1.5, s.pos[1] - 0.1);
    views[k] = { pos: p.toArray(), at: s.pos };
  }

  const cur = { pos: new THREE.Vector3(...V.wide.pos), at: new THREE.Vector3(...V.wide.at) }; let anim = null;
  const draw = () => { cam.position.copy(cur.pos); cam.lookAt(cur.at); gl.render(scene, cam); css.render(cssScene, cam); };
  const resize = () => { const w = W(), h = H(); if (!w || !h) return; gl.setSize(w, h); css.setSize(w, h); cam.aspect = w / h; cam.fov = w / h < 1.3 ? 58 : 45; cam.updateProjectionMatrix(); draw(); };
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
  return {
    screen(k, src) { if (frames[k] && frames[k].dataset.src !== (src || '')) { frames[k].dataset.src = src || ''; frames[k].src = src || standby(T, V.screens[k].portrait); } }, frame: k => frames[k], view, resize, flat: false,
    dispose() { ro.disconnect(); cancelAnimationFrame(anim); gl.dispose(); gl.domElement.remove(); css.domElement.remove(); },
  };
}
