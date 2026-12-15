// Permite instalar Lista Express y avisa cuando no hay internet.
// No guarda pantallas ni datos de pedidos o alumnos en el celular: todo se pide siempre al servidor.
const CACHE = 'lista-express-1';
const FIJOS = ['/sin-conexion.html', '/app/icono-192.png'];

self.addEventListener('install', e => {
  e.waitUntil(caches.open(CACHE).then(c => c.addAll(FIJOS)).then(() => self.skipWaiting()));
});
self.addEventListener('activate', e => {
  e.waitUntil(caches.keys()
    .then(ks => Promise.all(ks.filter(k => k.startsWith('lista-express-') && k !== CACHE).map(k => caches.delete(k))))
    .then(() => self.clients.claim()));
});
self.addEventListener('fetch', e => {
  const ruta = new URL(e.request.url);
  if (e.request.method !== 'GET' || ruta.origin !== location.origin) return;
  if (e.request.mode === 'navigate')
    e.respondWith(fetch(e.request).catch(() => caches.match('/sin-conexion.html')));
  else if (FIJOS.includes(ruta.pathname))
    e.respondWith(fetch(e.request).catch(() => caches.match(ruta.pathname)));
});
