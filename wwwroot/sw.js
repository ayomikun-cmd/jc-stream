const offlineCache = 'jc-stream-offline-v2';
self.addEventListener('install', event => {
  event.waitUntil(caches.open(offlineCache).then(cache => cache.add('/offline.html')));
});
self.addEventListener('activate', event => {
  event.waitUntil(caches.keys().then(keys => Promise.all(keys.filter(key => key.startsWith('jc-stream-offline-') && key !== offlineCache).map(key => caches.delete(key)))));
});
self.addEventListener('fetch', event => {
  const url = new URL(event.request.url);
  // Never cache admin pages, credentials, live feeds or service listings.
  if (event.request.method !== 'GET' || event.request.mode !== 'navigate' || url.origin !== self.location.origin || /^\/admin(?:\/|$)/i.test(url.pathname)) return;
  event.respondWith(fetch(event.request).catch(() => caches.match('/offline.html')));
});
self.addEventListener('push', event => {
  let message = {};
  try { message = event.data ? event.data.json() : {}; } catch { message = {body: event.data?.text() || ''}; }
  event.waitUntil(self.registration.showNotification(message.title || 'RCCG Jesus Covenant is live', {
    body: message.body || 'Join the live service now.',
    icon: '/images/rccg-logo.jpg',
    badge: '/images/rccg-logo.jpg',
    tag: message.tag || 'rccgjc-live-service',
    data: {url: message.url || '/Live/Watch'},
    renotify: true
  }));
});
self.addEventListener('notificationclick', event => {
  event.notification.close();
  const target = new URL(event.notification.data?.url || '/Live/Watch', self.location.origin).href;
  event.waitUntil(clients.matchAll({type: 'window', includeUncontrolled: true}).then(windows => {
    const existing = windows.find(client => new URL(client.url).origin === self.location.origin);
    return existing ? existing.navigate(target).then(() => existing.focus()) : clients.openWindow(target);
  }));
});
