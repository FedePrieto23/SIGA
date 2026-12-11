const CACHE = 'siga-campo-v2';
const SHELL = [
  '/campo/',
  '/campo/index.html',
  '/campo/campo.js',
  '/campo/campo-store.js',
  '/campo/campo.css',
  '/campo/manifest.webmanifest',
  '/campo/icon.svg',
  '/app.css',
];
self.addEventListener('install', (event) =>
  event.waitUntil(
    caches
      .open(CACHE)
      .then((cache) => cache.addAll(SHELL))
      .then(() => self.skipWaiting()),
  ),
);
self.addEventListener('activate', (event) =>
  event.waitUntil(
    caches
      .keys()
      .then((keys) =>
        Promise.all(
          keys.filter((k) => k.startsWith('siga-campo-') && k !== CACHE).map((k) => caches.delete(k)),
        ),
      )
      .then(() => self.clients.claim()),
  ),
);
// Solo se guarda la pantalla pública. Nunca se almacenan sesiones, API ni fotos ajenas en la caché común.
self.addEventListener('fetch', (event) => {
  const u = new URL(event.request.url);
  if (event.request.method !== 'GET' || u.origin !== location.origin || !SHELL.includes(u.pathname)) return;
  event.respondWith(
    fetch(event.request)
      .then((response) => {
        if (response.ok) {
          const copy = response.clone();
          event.waitUntil(caches.open(CACHE).then((c) => c.put(event.request, copy)));
        }
        return response;
      })
      .catch(() => caches.match(event.request).then((r) => r || caches.match('/campo/'))),
  );
});
