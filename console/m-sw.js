// 13 Dec 2026: Sign Pro phone page. The page opens from the home screen without a network round trip for its own
// files; everything else (the API) always comes from the controller.
const C = 'hs-m-1';
self.addEventListener('install', e => e.waitUntil(caches.open(C).then(c => c.addAll(['/m', '/m.webmanifest', '/brand/hipersign-mark-192.png'])).then(() => self.skipWaiting())));
self.addEventListener('activate', e => e.waitUntil(caches.keys().then(k => Promise.all(k.filter(x => x !== C).map(x => caches.delete(x)))).then(() => self.clients.claim())));
self.addEventListener('fetch', e => {
  const u = new URL(e.request.url);
  if (e.request.method !== 'GET' || u.origin !== location.origin || u.pathname.startsWith('/api/')) return;
  if (u.pathname === '/m' || u.pathname === '/m.webmanifest' || u.pathname.startsWith('/brand/'))
    e.respondWith(fetch(e.request).then(r => { const cp = r.clone(); caches.open(C).then(c => c.put(e.request, cp)); return r; }).catch(() => caches.match(e.request)));
});
