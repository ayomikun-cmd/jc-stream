(function () {
  var dialog = document.getElementById('gallery-viewer');
  if (!dialog) return;
  var image = dialog.querySelector('.gallery-viewer-image');
  var caption = dialog.querySelector('.gallery-viewer-caption');
  var counter = dialog.querySelector('.gallery-viewer-count');
  var photos = [];
  var current = 0;

  function show(index) {
    if (!photos.length) return;
    current = (index + photos.length) % photos.length;
    var button = photos[current];
    image.src = button.dataset.full;
    image.alt = button.dataset.alt || '';
    caption.textContent = button.dataset.caption || '';
    counter.textContent = (current + 1) + ' of ' + photos.length;
    if (photos.length > 1) {
      var preload = new Image();
      preload.src = photos[(current + 1) % photos.length].dataset.full;
    }
  }

  document.addEventListener('click', function (event) {
    var photo = event.target.closest('.gallery-photo-button');
    if (photo) {
      photos = Array.from(photo.closest('.gallery-photo-grid').querySelectorAll('.gallery-photo-button'));
      show(photos.indexOf(photo));
      dialog.showModal();
      return;
    }
    if (!dialog.open) return;
    if (event.target.closest('.gallery-viewer-next')) show(current + 1);
    else if (event.target.closest('.gallery-viewer-prev')) show(current - 1);
    else if (event.target.closest('.gallery-viewer-close') || event.target === dialog) dialog.close();
  });

  dialog.addEventListener('keydown', function (event) {
    if (event.key === 'ArrowRight') show(current + 1);
    if (event.key === 'ArrowLeft') show(current - 1);
  });

  var touchStartX = null;
  dialog.addEventListener('touchstart', function (event) { touchStartX = event.touches[0].clientX; }, { passive: true });
  dialog.addEventListener('touchend', function (event) {
    if (touchStartX === null) return;
    var distance = event.changedTouches[0].clientX - touchStartX;
    if (Math.abs(distance) > 50) show(current + (distance < 0 ? 1 : -1));
    touchStartX = null;
  }, { passive: true });

  dialog.addEventListener('close', function () { image.removeAttribute('src'); });
})();
