// Page widgets are bound by enhancePage(), which runs on load and again after an in-site navigation
// swaps the page body. Handlers on the permanent header, footer and dialogs are bound once.
const jcOnce = (() => {
 const bound = new Set();
 return (name, bind) => { if (bound.has(name)) return; bound.add(name); bind(); };
})();
const jcLeaveHandlers = [];
const jcOnLeave = stop => jcLeaveHandlers.push(stop);
const runPageCleanup = () => jcLeaveHandlers.splice(0).forEach(stop => { try { stop(); } catch { /* the page may already be gone */ } });
// Anonymous first-party counting: a page path and a player start, no cookie and no identifier.
const jcTraffic = (() => {
 const seen = new Set();
 const send = (kind, path) => {
  try { if (navigator.sendBeacon) navigator.sendBeacon('/api/traffic', new Blob([JSON.stringify({ path, kind })], { type: 'application/json' })); } catch { /* counting must never disturb the page */ }
 };
 const skip = path => /^\/(?:admin|api)\b/i.test(path);
 return {
  view() { const path = location.pathname; if (skip(path) || seen.has('v:' + path)) return; seen.add('v:' + path); send('view', path); },
  play() { const path = location.pathname; if (skip(path)) return; send('play', path); }
 };
})();
const enhancePage = () => {
 jcTraffic.view();
 // The header is never swapped, so its handlers are bound once per page load.
 jcOnce('menu', () => {
 const menu = document.querySelector('.menu-toggle');
 const nav = document.getElementById('main-nav');
 if(menu && nav){
  menu.hidden=false;
  menu.addEventListener('click',()=>{ const open=menu.getAttribute('aria-expanded')!=='true'; menu.setAttribute('aria-expanded',String(open));nav.classList.toggle('is-open',open); });
  document.addEventListener('keydown',e=>{if(e.key==='Escape' && menu.getAttribute('aria-expanded')==='true'){menu.setAttribute('aria-expanded','false');nav.classList.remove('is-open');menu.focus();}});
 }
 });
 document.querySelectorAll('[data-player]').forEach(player => {
  // A docked player keeps its stream across page swaps, so it is never set up twice.
  if(player.dataset.playerReady) return; player.dataset.playerReady='1';
  const status = player.nextElementSibling, url = player.getAttribute('src') || '';
  let hls, retries = 0, retryTimer;
  const message = text => { if(status) status.textContent = text; };
  const retry = document.createElement('button');
  retry.type = 'button'; retry.className = 'button'; retry.textContent = 'Retry playback'; retry.hidden = true;
  status?.after(retry);
  const audioFallback = document.querySelector('[data-audio-fallback]');
  const fail = detail => {
   console.warn('JC Stream playback detail:', detail);
   message(/HTTP 412/.test(detail)
    ? 'The broadcast has not started yet. Please check back in a few minutes, or press Retry.'
    : 'We could not play the broadcast right now. Please check your connection and press Retry.');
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
  player.addEventListener('play', () => jcTraffic.play(), { once: true });
  window.addEventListener('pagehide', () => { clearTimeout(retryTimer); hls?.destroy(); }, {once:true});
  start();
 });
 document.querySelectorAll('[data-slideshow]').forEach(gallery => {
  gallery.setAttribute('role','region');
  if (!gallery.getAttribute('aria-label')) gallery.setAttribute('aria-label', 'Rotating church photos');
  const slides = [...gallery.querySelectorAll('.slide')];
  slides.forEach((slide,i) => { slide.hidden=i!==0; });
  if(slides.length < 2) return;
  let index = 0;
  let loading = false, disposed = false;
  const dots = document.createElement('div');
  dots.className = 'slideshow-dots';
  dots.setAttribute('role', 'group');
  dots.setAttribute('aria-label', 'Choose a slideshow photo');
  const dotButtons = slides.map((slide, i) => {
   const dot = document.createElement('button');
   dot.type = 'button';
   dot.className = 'slideshow-dot';
   dot.setAttribute('aria-label', `Show photo ${i + 1} of ${slides.length}`);
   dot.setAttribute('aria-current', i === 0 ? 'true' : 'false');
   dot.addEventListener('click', event => {
    event.stopPropagation();
    clearTimeout(timer);
    void show(i).then(() => { if (!disposed) scheduleNext(); });
   });
   dots.append(dot);
   return dot;
  });
  // The hero slideshow is painted behind the hero scrim, so its dots are mounted on the
  // hero itself; a slideshow that is not the hero keeps them inside its own frame.
  const dotsHost = gallery.classList.contains('hero-slides') ? gallery.parentElement : gallery;
  dotsHost.append(dots);
  const reduceMotion = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
  let holding = false; // the photos wait while a mouse points at them or a keyboard user is inside
  gallery.addEventListener('pointerenter', event => { if (event.pointerType === 'mouse') holding = true; });
  gallery.addEventListener('pointerleave', event => { if (event.pointerType === 'mouse') holding = false; });
  gallery.addEventListener('focusin', () => { holding = true; });
  gallery.addEventListener('focusout', () => { holding = false; });
  const show = async nextIndex => {
   if(document.hidden || loading || disposed || nextIndex === index) return;
   loading = true;
   const next = slides[nextIndex];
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
    dotButtons.forEach((dot, i) => dot.setAttribute('aria-current', i === index ? 'true' : 'false'));
   } catch { /* Keep the current image and retry the rotation on its next cycle. */ }
   finally { clearTimeout(decodeTimeout); loading = false; }
  };
  const advance = () => show((index + 1) % slides.length);
  let swipeStart = null;
  gallery.addEventListener('pointerdown', event => {
   if (event.pointerType === 'touch' && !event.target.closest('.slideshow-dots')) swipeStart = {x:event.clientX,y:event.clientY};
  });
  gallery.addEventListener('pointerup', event => {
   if (!swipeStart) return;
   const dx = event.clientX - swipeStart.x, dy = event.clientY - swipeStart.y;
   swipeStart = null;
   if (Math.abs(dx) < 40 || Math.abs(dx) < Math.abs(dy)) return;
   clearTimeout(timer);
   void show((index + (dx < 0 ? 1 : slides.length - 1)) % slides.length).then(() => { if (!disposed) scheduleNext(); });
  });
  gallery.addEventListener('pointercancel', () => { swipeStart = null; });
  let timer;
  const scheduleNext = () => {
   if (reduceMotion) return;
   const requestedDuration = Number(slides[index].dataset.durationMs);
   const duration = Number.isFinite(requestedDuration) && requestedDuration > 0 ? requestedDuration : 6000;
   timer = setTimeout(async () => {
    if (!holding) await advance();
    if (!disposed) scheduleNext();
   }, duration);
  };
  scheduleNext();
  jcOnLeave(() => { disposed = true; clearTimeout(timer); });
  window.addEventListener('pagehide', () => { disposed = true; clearTimeout(timer); }, {once:true});
 });


 // Password visibility is a local display choice; it does not change authentication.
 document.querySelectorAll('[data-password-toggle]').forEach(button => {
  const input = document.getElementById(button.getAttribute('aria-controls'));
  if (!input) return;
  button.addEventListener('click', () => {
   const visible = input.type === 'password';
   input.type = visible ? 'text' : 'password';
   button.setAttribute('aria-label', visible ? 'Hide password' : 'Show password');
   button.setAttribute('aria-pressed', String(visible));
   // Icons are <svg>; SVGElement has no .hidden property, so set the attribute.
   button.querySelector('.show-password-icon').toggleAttribute('hidden', visible);
   button.querySelector('.hide-password-icon').toggleAttribute('hidden', !visible);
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
  jcOnLeave(() => observer.disconnect());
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
  jcOnLeave(() => window.clearInterval(timer));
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
 const liveOptInPanel = document.querySelector('[data-live-notification-panel]');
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
    liveOptInPanel.hidden = true;
    return;
   }
   try {
    const registration = await navigator.serviceWorker.register('/sw.js');
    const subscription = await registration.pushManager.getSubscription();
    if (subscription) liveOptInPanel.hidden = false;
    else {
     const config = await fetch('/Live/PushConfig', {cache:'no-store'});
     if (!config.ok) { liveOptInPanel.hidden = true; return; }
     liveOptInPanel.hidden = false;
    }
    liveOptIn.textContent = subscription ? 'Turn off notifications' : 'Turn on notifications';
    if (subscription) liveStatus.textContent = 'This device is set to receive live service alerts.';
    else if (Notification.permission === 'denied') liveStatus.textContent = 'Notifications are blocked in your browser settings.';
    else liveStatus.textContent = 'Get an alert when the media team starts a live service.';
   } catch { liveOptInPanel.hidden = true; }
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

 // --- Live pulse badge next to the Watch Live navigation link -----------------
 jcOnce('live-pulse', () => {
  const pulse = document.querySelector('[data-live-pulse]');
  if (!pulse) return;
  const link = pulse.closest('a');
  const sync = async () => {
   try {
    const response = await fetch('/Live/Status', {cache: 'no-store'});
    if (!response.ok) return;
    const data = await response.json();
    pulse.hidden = !data.isLive;
    if (!link) return;
    link.classList.toggle('is-live', !!data.isLive);
    if (data.isLive) link.setAttribute('aria-label', 'Watch Live — a service is live now');
    else link.removeAttribute('aria-label');
   } catch { /* keep the last known state */ }
  };
  sync();
  const timer = window.setInterval(() => { if (!document.hidden) sync(); }, 60000);
  document.addEventListener('visibilitychange', () => { if (!document.hidden) sync(); });
  window.addEventListener('pagehide', () => window.clearInterval(timer), {once: true});
 });

 // --- Tabbed service schedule, with the next gathering highlighted ------------
 (() => {
  const root = document.querySelector('[data-service-tabs]');
  if (!root) return;
  const tabs = [...root.querySelectorAll('[role=tab]')];
  const panels = tabs.map(tab => document.getElementById(tab.getAttribute('aria-controls'))).filter(Boolean);
  const select = index => {
   tabs.forEach((tab, i) => { tab.setAttribute('aria-selected', String(i === index)); tab.tabIndex = i === index ? 0 : -1; });
   panels.forEach((panel, i) => {
    const current = i === index;
    panel.classList.toggle('is-current', current);
    if (current) panel.removeAttribute('hidden'); else panel.setAttribute('hidden', '');
   });
  };
  tabs.forEach((tab, i) => {
   tab.addEventListener('click', () => select(i));
   tab.addEventListener('keydown', event => {
    if (event.key !== 'ArrowRight' && event.key !== 'ArrowLeft') return;
    event.preventDefault();
    const next = (i + (event.key === 'ArrowRight' ? 1 : tabs.length - 1)) % tabs.length;
    select(next); tabs[next].focus();
   });
  });
  select(0);

  const data = document.getElementById('service-schedule');
  if (!data) return;
  let slots = [];
  try { slots = JSON.parse(data.textContent); } catch { return; }
  const nowWat = new Date(Date.now() + 60 * 60 * 1000); // WAT is UTC+1
  const badge = document.querySelector('[data-next-gathering]');
  const name = document.querySelector('[data-next-gathering-name]');
  const when = document.querySelector('[data-next-gathering-when]');
  for (let offset = 0; offset <= 35; offset++) {
   const day = new Date(Date.UTC(nowWat.getUTCFullYear(), nowWat.getUTCMonth(), nowWat.getUTCDate() + offset));
   for (const slot of slots) {
    if (day.getUTCDay() !== slot.day) continue;
    if (slot.nth && Math.floor((day.getUTCDate() - 1) / 7) + 1 !== slot.nth) continue;
    const start = new Date(Date.UTC(day.getUTCFullYear(), day.getUTCMonth(), day.getUTCDate(), slot.hour, slot.minute));
    if (start <= nowWat) continue;
    if (name) name.textContent = slot.name;
    if (when) when.textContent = '· ' + start.toLocaleString('en-GB', {weekday: 'short', day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit', timeZone: 'UTC'}) + ' WAT';
    badge?.removeAttribute('hidden');
    document.getElementById(slot.tab)?.classList.add('is-next');
    return;
   }
  }
 })();

 // --- Facebook / YouTube embed modal -----------------------------------------
 jcOnce('stream-modal', () => {
  const dialog = document.getElementById('stream-modal');
  if (!dialog || typeof dialog.showModal !== 'function') return;
  const stage = dialog.querySelector('[data-stream-stage]');
  const tabs = [...dialog.querySelectorAll('[data-stream-tab]')];
  const facebookPage = dialog.dataset.fbPage || '';
  const youtubeChannel = dialog.dataset.ytChannel || '';
  const sources = {facebook: '', youtube: ''};

  const youtubeId = value => {
   if (!value) return '';
   try {
    const url = new URL(value);
    if (/(^|\.)youtu\.be$/i.test(url.hostname)) return url.pathname.slice(1).split('/')[0];
    const param = url.searchParams.get('v');
    if (param) return param;
    const match = url.pathname.match(/\/(?:embed|live|shorts)\/([A-Za-z0-9_-]{6,20})/);
    return match ? match[1] : '';
   } catch { return ''; }
  };

  const render = platform => {
   tabs.forEach(tab => tab.setAttribute('aria-selected', String(tab.dataset.streamTab === platform)));
   const video = platform === 'youtube' ? sources.youtube : sources.facebook;
   const id = platform === 'youtube' ? youtubeId(video) : '';
   let html;
   if (platform === 'facebook' && video) {
    html = `<iframe src="https://www.facebook.com/plugins/video.php?href=${encodeURIComponent(video)}&show_text=false&width=1280" title="Service on Facebook" loading="lazy" allow="autoplay; clipboard-write; encrypted-media; picture-in-picture; web-share" referrerpolicy="strict-origin-when-cross-origin" allowfullscreen></iframe>`;
   } else if (platform === 'youtube' && id) {
    html = `<iframe src="https://www.youtube-nocookie.com/embed/${id}" title="Service on YouTube" loading="lazy" allow="accelerometer; autoplay; clipboard-write; encrypted-media; gyroscope; picture-in-picture; web-share" referrerpolicy="strict-origin-when-cross-origin" allowfullscreen></iframe><p class="subtle">If the player does not start, <a href="${video}" target="_blank" rel="noopener">watch the service on YouTube</a>.</p>`;
   } else {
    const fallback = platform === 'youtube' ? youtubeChannel : facebookPage;
    const label = platform === 'youtube' ? 'YouTube' : 'Facebook';
    const note = platform === 'youtube' ? 'We are not streaming on YouTube right now.' : 'We are not streaming on Facebook right now.';
    html = `<div class="stream-fallback"><p>${note} Open our page and you can watch the latest service there.</p><a class="button light" href="${fallback}" target="_blank" rel="noopener">Open ${label}</a></div>`;
   }
   stage.innerHTML = html;
  };

  tabs.forEach(tab => tab.addEventListener('click', () => render(tab.dataset.streamTab)));

  document.addEventListener('click', event => {
   const trigger = event.target.closest('[data-stream-open]');
   if (trigger) {
    event.preventDefault();
    sources.facebook = trigger.getAttribute('data-facebook') || '';
    sources.youtube = trigger.getAttribute('data-youtube') || '';
    render(trigger.getAttribute('data-default') || 'facebook');
    dialog.showModal();
    return;
   }
   if (!dialog.open) return;
   if (event.target.closest('[data-stream-close]') || event.target === dialog) dialog.close();
  });

  dialog.addEventListener('close', () => { stage.innerHTML = ''; });
 });

 // --- Live broadcast source switch (YouTube / Facebook) ----------------------
 (() => {
  const switches = [...document.querySelectorAll('[data-live-source]')];
  if (!switches.length) return;
  const panels = [...document.querySelectorAll('[data-live-source-panel]')];
  switches.forEach(button => button.addEventListener('click', () => {
   const name = button.dataset.liveSource;
   switches.forEach(b => b.setAttribute('aria-selected', String(b.dataset.liveSource === name)));
   panels.forEach(panel => {
    const active = panel.dataset.liveSourcePanel === name;
    panel.hidden = !active;
    // The platform player is fetched only when someone actually picks it.
    const frame = panel.querySelector('iframe[data-src]');
    if (active && frame && !frame.getAttribute('src')) frame.setAttribute('src', frame.dataset.src);
   });
  }));
 })();

 // --- Message playback: watch the video or listen to the audio only ------------
 // Switching to the video pauses the audio, so the sermon is never heard twice at once.
 (() => {
  const buttons = [...document.querySelectorAll('[data-message-mode]')];
  if (!buttons.length) return;
  const panels = [...document.querySelectorAll('[data-message-mode-panel]')];
  const audio = document.querySelector('[data-message-mode-panel="listen"] audio');
  buttons.forEach(button => button.addEventListener('click', () => {
   const name = button.dataset.messageMode;
   buttons.forEach(b => b.setAttribute('aria-selected', String(b.dataset.messageMode === name)));
   panels.forEach(panel => { panel.hidden = panel.dataset.messageModePanel !== name; });
   if (name !== 'listen' && audio) audio.pause();
  }));
 })();

 // --- Media Session: lock-screen and car controls for the audio stream ---------
 // Progressive enhancement only: browsers without the API keep a working player. A live stream reports an
 // infinite duration, so no position state is set (it would throw on Infinity).
 (() => {
  const player = document.querySelector('audio[data-player]');
  if (!player || !('mediaSession' in navigator) || typeof MediaMetadata === 'undefined') return;
  const title = player.dataset.mediaTitle || document.title;
  try {
   navigator.mediaSession.metadata = new MediaMetadata({
    title,
    artist: 'RCCG Jesus Covenant',
    album: 'Church audio',
    artwork: [{ src: '/images/rccg-logo-circle.png', sizes: '512x512', type: 'image/png' }]
   });
  } catch { return; }
  const handler = (action, fn) => { try { navigator.mediaSession.setActionHandler(action, fn); } catch { /* action unsupported */ } };
  handler('play', () => player.play());
  handler('pause', () => player.pause());
 })();

 // --- Hero word rotator -------------------------------------------------------
 // Only the active word sits in the flow, so the sentence hugs it; the others are stacked behind and
 // the box width animates between them instead of the word snapping.
 (() => {
  const rotator = document.querySelector('[data-rotator]');
  if (!rotator) return;
  const words = [...rotator.querySelectorAll('span')];
  if (words.length < 2) return;
  if (window.matchMedia('(prefers-reduced-motion: reduce)').matches) return;
  let index = 0;
  const advance = () => {
   const current = words[index];
   index = (index + 1) % words.length;
   const next = words[index];
   const from = current.getBoundingClientRect().width;
   current.classList.remove('is-active');
   next.classList.add('is-active');
   rotator.style.width = from + 'px';
   const to = next.getBoundingClientRect().width;
   requestAnimationFrame(() => { rotator.style.width = to + 'px'; });
  };
  let timer = window.setInterval(advance, 3000);
  // A fixed pixel width would clip the word after a resize, so let the active word size it again.
  window.addEventListener('resize', () => { rotator.style.width = ''; }, {passive: true});
  const onVisibility = () => {
   window.clearInterval(timer);
   if (!document.hidden) timer = window.setInterval(advance, 3000);
  };
  document.addEventListener('visibilitychange', onVisibility);
  jcOnLeave(() => { window.clearInterval(timer); document.removeEventListener('visibilitychange', onVisibility); });
  window.addEventListener('pagehide', () => window.clearInterval(timer), {once: true});
 });

 // Cards and steps fade up once as they scroll into view. The initial hiding is applied
 // inline so a browser without IntersectionObserver (or without JS) simply shows them.
 (() => {
  const items = [...document.querySelectorAll('[data-reveal]')];
  if (!items.length || !('IntersectionObserver' in window)) return;
  if (window.matchMedia('(prefers-reduced-motion: reduce)').matches) return;

  const ease = 'opacity .55s ease, transform .55s cubic-bezier(.2,.7,.3,1)';
  const observer = new IntersectionObserver(entries => {
   entries.forEach(entry => {
    if (!entry.isIntersecting) return;
    const el = entry.target;
    el.style.opacity = '1';
    el.style.transform = 'none';
    observer.unobserve(el);
   });
  }, { rootMargin: '0px 0px -6% 0px', threshold: 0.1 });

  items.forEach(item => {
   const group = [...(item.parentElement?.children || [])].filter(node => node.hasAttribute('data-reveal'));
   const position = Math.max(group.indexOf(item), 0);
   if (item.getBoundingClientRect().top > window.innerHeight * 0.92) {
    item.style.transition = ease;
    item.style.transitionDelay = Math.min(position, 4) * 70 + 'ms';
    item.style.opacity = '0';
    item.style.transform = 'translateY(16px)';
   }
   observer.observe(item);
  });
  jcOnLeave(() => observer.disconnect());

  // A direct link like /#new-life scrolls after this script runs, so reveal anything that
  // ends up on screen without an intersection callback.
  const revealInView = () => {
   items.forEach(item => {
    if (item.style.opacity !== '0') return;
    const rect = item.getBoundingClientRect();
    if (rect.top < window.innerHeight && rect.bottom > 0) {
     item.style.opacity = '1';
     item.style.transform = 'none';
    }
   });
  };
  window.addEventListener('load', revealInView, { once: true });
  window.addEventListener('hashchange', () => window.setTimeout(revealInView, 80));
  window.setTimeout(revealInView, 1200);
 })();
};

enhancePage();

// --- Keep the church audio playing across in-site navigation -----------------
// A page load destroys the document, so a live stream cannot survive one. While the stream is playing or
// docked, same-site links are followed with fetch and only the page body is replaced: the audio stage is
// moved into a small dock instead of being re-created, so playback continues. Links to other sites, forms
// and reloads still unload the page, which is what stops the audio when the member leaves the site.
(() => {
 const stage = document.querySelector('[data-audio-slot]');
 const audio = stage ? stage.querySelector('audio[data-player]') : null;
 if (!audio) return;
 let dock = null;
 const docked = () => dock !== null && dock.contains(stage);
 const carrying = () => !audio.paused || docked();
 const ensureDock = () => {
  if (!dock) {
   dock = document.createElement('aside');
   dock.className = 'audio-dock';
   dock.setAttribute('aria-label', 'Church audio continues playing');
   const link = document.createElement('a');
   link.className = 'audio-dock-link';
   link.href = '/Live/Listen';
   link.textContent = 'Listen page';
   dock.append(link);
   document.body.append(dock);
  }
  return dock;
 };
 const park = () => { ensureDock().prepend(stage); dock.hidden = false; document.body.classList.add('has-audio-dock'); };
 const restore = () => { if (!dock) return; dock.hidden = true; document.body.classList.remove('has-audio-dock'); };
 const sectionOf = path => path.replace(/\/+$/, '').toLowerCase();
 const markNav = () => {
  const here = sectionOf(location.pathname);
  document.querySelectorAll('#main-nav a').forEach(link => {
   const target = sectionOf(new URL(link.href, location.href).pathname);
   link.classList.toggle('active', target === here || (target !== '' && here.startsWith(target + '/')));
  });
 };
 const follow = async (url, mode) => {
  let response;
  try { response = await fetch(url, { credentials: 'same-origin', headers: { 'X-Requested-With': 'soft-navigation' } }); }
  catch { location.href = url; return; }
  if (!response.ok || !/text\/html/i.test(response.headers.get('content-type') || '')) { location.href = url; return; }
  const current = document.getElementById('main');
  let next;
  try { next = new DOMParser().parseFromString(await response.text(), 'text/html'); }
  catch { location.href = url; return; }
  const nextMain = next.getElementById('main');
  if (!current || !nextMain) { location.href = url; return; }
  const here = new URL(url, location.href);
  // The destination page draws its own stage when it has audio to offer; that stage is our landing slot.
  const slotSource = nextMain.querySelector('[data-audio-slot] audio[data-player]')?.getAttribute('src');
  let carried = true;
  if (slotSource && slotSource !== audio.getAttribute('src')) {
   // The destination has a stream of its own, so this one stops rather than playing twice.
   carried = false;
   audio.pause();
   stage.remove();
   dock?.remove();
   dock = null;
   document.body.classList.remove('has-audio-dock');
  }
  runPageCleanup();
  const landed = response.url || here.href;
  if (mode === 'push') history.pushState({ jc: true }, '', landed);
  else if (mode === 'replace') history.replaceState({ jc: true }, '', landed);
  current.replaceChildren(...nextMain.childNodes);
  if (next.title) document.title = next.title;
  if (carried) {
   // The stage is moved inside this document only. The fetched page belongs to another document, and
   // adopting the media element into it would reset the stream.
   const slot = current.querySelector('[data-audio-slot]');
   if (slot) { slot.replaceWith(stage); if (dock) restore(); } else park();
  }
  document.querySelector('.menu-toggle')?.setAttribute('aria-expanded', 'false');
  document.getElementById('main-nav')?.classList.remove('is-open');
  markNav();
  const anchor = here.hash ? current.querySelector(here.hash) : null;
  if (anchor) anchor.scrollIntoView(); else window.scrollTo(0, 0);
  current.tabIndex = -1;
  current.focus({ preventScroll: true });
  enhancePage();
 };
 const internal = link => {
  if (!link || (link.target && link.target !== '_self') || link.hasAttribute('download')) return null;
  if (link.dataset.softNav === 'off') return null;
  const url = new URL(link.href, location.href);
  if (url.origin !== location.origin || url.protocol !== location.protocol) return null;
  if (url.pathname === location.pathname && url.search === location.search) return null;
  if (sectionOf(url.pathname).startsWith('/admin')) return null;
  return url;
 };
 document.addEventListener('click', event => {
  if (event.defaultPrevented || event.button !== 0 || event.metaKey || event.ctrlKey || event.shiftKey || event.altKey) return;
  if (!carrying() || !event.target.closest) return;
  const url = internal(event.target.closest('a[href]'));
  if (!url) return;
  event.preventDefault();
  void follow(url.href, 'push');
 });
 window.addEventListener('popstate', () => { if (carrying()) void follow(location.href, 'none'); });
})();
