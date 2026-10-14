const menu = document.querySelector('.menu-toggle');
const nav = document.getElementById('main-nav');
if(menu && nav){
 menu.hidden=false;
 menu.addEventListener('click',()=>{ const open=menu.getAttribute('aria-expanded')!=='true'; menu.setAttribute('aria-expanded',String(open));nav.classList.toggle('is-open',open); });
 document.addEventListener('keydown',e=>{if(e.key==='Escape' && menu.getAttribute('aria-expanded')==='true'){menu.setAttribute('aria-expanded','false');nav.classList.remove('is-open');menu.focus();}});
}
document.querySelectorAll('[data-player]').forEach(player => {
 const status = player.nextElementSibling, url = player.getAttribute('src') || '';
 let hls, retries = 0, retryTimer;
 const message = text => { if(status) status.textContent = text; };
 const retry = document.createElement('button');
 retry.type = 'button'; retry.className = 'button'; retry.textContent = 'Retry playback'; retry.hidden = true;
 status?.after(retry);
 const audioFallback = document.querySelector('[data-audio-fallback]');
 const fail = detail => {
  const inactiveAtMux = /HTTP 412/.test(detail);
  message(inactiveAtMux
   ? 'Mux has not marked this stream as active yet (HTTP 412). Check that OBS is streaming and that Mux shows the live stream as active, then retry.'
   : `Unable to play the broadcast (${detail}). Check the encoder and connection, then try again.`);
  retry.hidden = false;
  if (audioFallback && player.tagName === 'AUDIO') audioFallback.hidden = false;
 };
 const start = () => {
  clearTimeout(retryTimer); hls?.destroy(); hls = undefined; retry.hidden = true;
  if (audioFallback) audioFallback.hidden = true;
  player.removeAttribute('src'); player.load();
  message('Connecting to the broadcast...');
  if(/\.m3u8(?:[?#]|$)/i.test(url) && window.Hls && Hls.isSupported()) {
   hls = new Hls(player.tagName === "AUDIO" ? {lowLatencyMode:false, liveSyncDurationCount:5, liveMaxLatencyDurationCount:10, maxBufferLength:60} : {});
   hls.on(Hls.Events.ERROR, (_, data) => {
    if(!data.fatal) return;
    const code = data.response?.code;
    const detail = `${data.details}${code ? `, HTTP ${code}` : ''}`;
    console.warn('JC Stream playback:', data.type, detail);
    if(data.type === Hls.ErrorTypes.NETWORK_ERROR && retries < 2) {
     retries++; message('The broadcast is not ready. Reconnecting...');
     retryTimer = setTimeout(start, 3000); return;
    }
    if(data.type === Hls.ErrorTypes.MEDIA_ERROR && retries < 2) {
     retries++; hls.recoverMediaError(); return;
    }
    fail(detail); hls.destroy();
   });
   hls.on(Hls.Events.MANIFEST_PARSED, () => message('Ready. Press play to join the service.'));
   hls.loadSource(url); hls.attachMedia(player);
  } else if(!/\.m3u8(?:[?#]|$)/i.test(url) || player.canPlayType('application/vnd.apple.mpegurl')) {
   player.src = url;
  } else fail('this browser does not support HLS');
 };
 retry.addEventListener('click', () => { retries = 0; start(); });
 player.addEventListener('error', () => { if(!hls) fail(`media error ${player.error?.code || 'unknown'}`); });
 player.addEventListener('playing', () => { retries = 0; message(''); retry.hidden = true; if (audioFallback) audioFallback.hidden = true; });
 window.addEventListener('pagehide', () => { clearTimeout(retryTimer); hls?.destroy(); }, {once:true});
 start();
});
document.querySelectorAll('[data-slideshow]').forEach(gallery => {
 gallery.querySelector('.slideshow-controls')?.remove();
 gallery.setAttribute('role','region');
 gallery.setAttribute('aria-label', 'Rotating church photos');
 // Older running builds may still render a different first photo.
 let original = gallery.querySelector('img[src="/images/church-sign-enhanced-2026.png"]');
 if(!original){original=document.createElement('img');original.className='slide';original.src='/images/church-sign-enhanced-2026.png';original.alt='The RCCG Jesus Covenant church sign against a freshly painted white wall';original.dataset.durationMs='8000';}
 gallery.prepend(original);
 gallery.querySelectorAll('img[src="/images/congregation-fellowship.png"], img[src="/images/congregation-fellowship.png?v=2"]').forEach(img => img.src="/images/congregation-fellowship.webp");
 const newPhotos = gallery.classList.contains("hero-slides") ? [{"src": "/images/congregation-wide.webp", "alt": "Our congregation gathered for a service"}, {"src": "/images/congregation-joy.webp", "alt": "Smiles and worship in our congregation"}, {"src": "/images/church-altar.webp", "unused": "/images/congregation-praise.webp", "alt": "The congregation worshipping together facing the altar"}] : [{"src": "/images/congregation-listening.webp", "alt": "Members listening during the service"}, {"src": "/images/congregation-fellowship.webp", "alt": "Our church family seated together"}, {"src": "/images/congregation-family.webp", "alt": "Members of the congregation during worship"}];
 if(!gallery.classList.contains("hero-slides")) newPhotos.push({src:"/images/church-thanksgiving.webp",alt:"Members gathered for thanksgiving"});
 newPhotos.forEach(photo => { if(!gallery.querySelector(`img[src="${photo.src}"]`)){const img=document.createElement("img");img.className="slide";img.src=photo.src;img.alt=photo.alt;img.loading="lazy";img.hidden=true;gallery.append(img);} });
 const slides = [...gallery.querySelectorAll('.slide')];
 slides.forEach((slide,i) => { slide.hidden=i!==0; });
 if(slides.length < 2) return;
 let index = 0;
 let loading = false, disposed = false;
 const advance = async () => {
  if(document.hidden || loading || disposed) return;
  loading = true;
  const nextIndex = (index + 1) % slides.length, next = slides[nextIndex];
  next.loading = 'eager';
  let decodeTimeout;
  try {
   // A slow download should not leave the slideshow permanently stuck on mobile.
   await Promise.race([
    next.decode(),
    new Promise((_, reject) => { decodeTimeout = setTimeout(() => reject(new Error('Photo is still loading')), 12000); })
   ]);
   if(disposed || document.hidden) return;
   const previous = slides[index];
   next.style.zIndex = '1';
   next.hidden = false;
   if(!window.matchMedia('(prefers-reduced-motion: reduce)').matches && next.animate)
    await next.animate([{opacity:0},{opacity:1}], {duration:650,easing:'ease-in-out'}).finished.catch(()=>{});
   previous.hidden = true;
   next.style.zIndex = '';
   index = nextIndex;
  } catch { /* Keep the current image and retry the rotation on its next cycle. */ }
  finally { clearTimeout(decodeTimeout); loading = false; }
 };
 gallery.addEventListener('click', () => {
  if (window.matchMedia('(hover: none)').matches) void advance();
 });
 let timer;
 const scheduleNext = () => {
  const requestedDuration = Number(slides[index].dataset.durationMs);
  const duration = Number.isFinite(requestedDuration) && requestedDuration > 0 ? requestedDuration : 6000;
  timer = setTimeout(async () => {
   await advance();
   if (!disposed) scheduleNext();
  }, duration);
 };
 scheduleNext();
 window.addEventListener('pagehide', () => { disposed = true; clearTimeout(timer); }, {once:true});
});

const headerBrand=document.querySelector(".header .brand > span");
if(headerBrand && !headerBrand.classList.contains("brand-lines")){headerBrand.className="brand-lines";headerBrand.innerHTML='<span class="brand-denomination">Redeem Christian Church of God</span><span class="brand-parish">Jesus Covenant</span><small>RCCG &nbsp; MEDIA</small>';}
const churchContact=document.querySelector('.header-contact');
if(churchContact){churchContact.href='https://wa.me/2348056051932';churchContact.target='_blank';churchContact.rel='noopener';churchContact.setAttribute('aria-label','Get in touch with the church on WhatsApp');}

// Password visibility is a local display choice; it does not change authentication.
document.querySelectorAll('[data-password-toggle]').forEach(button => {
 const input = document.getElementById(button.getAttribute('aria-controls'));
 if (!input) return;
 button.addEventListener('click', () => {
  const visible = input.type === 'password';
  input.type = visible ? 'text' : 'password';
  button.setAttribute('aria-label', visible ? 'Hide password' : 'Show password');
  button.setAttribute('aria-pressed', String(visible));
  button.querySelector('.show-password-icon').hidden = visible;
  button.querySelector('.hide-password-icon').hidden = !visible;
 });
});

if (typeof IntersectionObserver !== 'undefined' && !window.matchMedia('(prefers-reduced-motion: reduce)').matches) {
 const observer = new IntersectionObserver(entries => {
  entries.forEach(entry => {
   if (entry.isIntersecting) { entry.target.classList.add('is-revealed'); observer.unobserve(entry.target); }
  });
 }, {threshold: .08});
 document.querySelectorAll('.section-heading, .pathway, .story-copy, .photo-preview-grid > a, .community-card, .service-times-grid > article, .invitation-flyer').forEach(element => {
  if (element.getBoundingClientRect().top >= window.innerHeight) {
   element.classList.add('reveal-ready'); observer.observe(element);
   element.addEventListener('focusin', () => element.classList.add('is-revealed'));
  }
 });
}

document.querySelectorAll('[data-countdown]').forEach(clock => {
 const target = Date.parse(clock.dateTime);
 const update = () => {
  const remaining = target - Date.now();
  if (remaining <= 0) { clock.textContent = 'Service time now · check Watch Live'; return; }
  const days = Math.floor(remaining / 86400000);
  const hours = Math.floor(remaining / 3600000) % 24;
  const minutes = Math.floor(remaining / 60000) % 60;
  const seconds = Math.floor(remaining / 1000) % 60;
  clock.textContent = `${days ? `${days}d ` : ''}${String(hours).padStart(2,'0')}:${String(minutes).padStart(2,'0')}:${String(seconds).padStart(2,'0')} remaining`;
 };
 update();
 const timer = window.setInterval(update,1000);
 window.addEventListener('pagehide',()=>window.clearInterval(timer),{once:true});
});


document.querySelectorAll('[data-copy-account]').forEach(button => {
 button.addEventListener('click', async () => {
  const value = button.getAttribute('data-copy-account') || '';
  const status = button.parentElement?.nextElementSibling;
  try {
   await navigator.clipboard.writeText(value);
   if (status) status.textContent = 'Account number copied.';
  } catch {
   if (status) status.textContent = 'Copy is unavailable here. Please select the account number and copy it manually.';
  }
 });
});

// A browser push subscription lets the service worker receive live alerts
// even after the visitor closes this page.
const liveOptIn = document.querySelector('[data-live-notifications]');
const liveStatus = document.querySelector('[data-live-notification-status]');
const liveCsrfToken = document.querySelector('input[name="__RequestVerificationToken"]')?.value;
const pushBase64UrlBytes = value => {
 const padded = value.replace(/-/g, '+').replace(/_/g, '/').padEnd(Math.ceil(value.length / 4) * 4, '=');
 return Uint8Array.from(atob(padded), character => character.charCodeAt(0));
};
const postPushJson = async (path, body) => {
 const response = await fetch(path, {method:'POST', headers:{'Content-Type':'application/json','RequestVerificationToken':liveCsrfToken || ''}, body:JSON.stringify(body)});
 if (!response.ok) throw new Error(response.status === 503 ? 'Live alerts are not configured yet.' : 'Could not update this device’s alert settings. Please try again.');
};
if (liveOptIn) {
 const initLivePush = async () => {
  if (!('serviceWorker' in navigator) || !('PushManager' in window) || !('Notification' in window)) {
   liveStatus.textContent = 'Background notifications are not supported by this browser.';
   liveOptIn.disabled = true;
   return;
  }
  try {
   const registration = await navigator.serviceWorker.register('/sw.js');
   const subscription = await registration.pushManager.getSubscription();
   liveOptIn.textContent = subscription ? 'Turn off notifications' : 'Turn on notifications';
   if (subscription) liveStatus.textContent = 'This device is set to receive live service alerts.';
   else if (Notification.permission === 'denied') liveStatus.textContent = 'Notifications are blocked in your browser settings.';
   else {
    const config = await fetch('/Live/PushConfig', {cache:'no-store'});
    liveStatus.textContent = config.ok ? 'Get an alert when the media team starts a live service.' : 'Live alerts are being set up. You can still watch or listen here.';
   }
  } catch { liveStatus.textContent = 'Could not prepare notifications on this device.'; }
 };
 liveOptIn.addEventListener('click', async () => {
  liveOptIn.disabled = true;
  try {
   const registration = await navigator.serviceWorker.register('/sw.js');
   let subscription = await registration.pushManager.getSubscription();
   if (subscription) {
    await postPushJson('/Live/UnsubscribePush', {endpoint:subscription.endpoint});
    await subscription.unsubscribe();
    liveOptIn.textContent = 'Turn on notifications';
    liveStatus.textContent = 'Notifications are off for this device.';
    return;
   }
   const configResponse = await fetch('/Live/PushConfig', {cache:'no-store'});
   if (!configResponse.ok) throw new Error('Live alerts are being set up. Please try again later.');
   const config = await configResponse.json();
   const permission = Notification.permission === 'granted' ? 'granted' : await Notification.requestPermission();
   if (permission !== 'granted') throw new Error(permission === 'denied' ? 'Notifications are blocked in your browser settings.' : 'Notifications were not enabled.');
   subscription = await registration.pushManager.subscribe({userVisibleOnly:true, applicationServerKey:pushBase64UrlBytes(config.publicKey)});
   await postPushJson('/Live/SubscribePush', subscription.toJSON());
   liveOptIn.textContent = 'Turn off notifications';
   liveStatus.textContent = 'This device will receive an alert when the media team starts a service.';
  } catch (error) { liveStatus.textContent = error?.message || 'Could not enable notifications. Please try again.'; }
  finally { liveOptIn.disabled = false; }
 });
 initLivePush();
}

