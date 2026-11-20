// Uploads the gallery photos one at a time so the page can show real progress and accept a whole event's
// photos, instead of one large request that has to stay under ten files. Falls back to the plain form post
// when JavaScript is unavailable.
(function () {
  var form = document.querySelector('[data-gallery-upload]');
  if (!form || !window.FormData || !window.XMLHttpRequest) return;

  var input = form.querySelector('input[type="file"]');
  var submit = form.querySelector('button[type="submit"]');
  var panel = form.querySelector('[data-gallery-progress]');
  var bar = panel ? panel.querySelector('progress') : null;
  var status = panel ? panel.querySelector('[data-gallery-status]') : null;
  var errorList = panel ? panel.querySelector('[data-gallery-errors]') : null;
  var token = form.querySelector('input[name="__RequestVerificationToken"]');
  var albumSelect = form.querySelector('select[name="albumId"]');
  var titleInput = form.querySelector('input[name="title"]');
  var dateInput = form.querySelector('input[name="date"]');
  var descriptionInput = form.querySelector('textarea[name="description"]');
  var endpoint = form.getAttribute('data-upload-one');
  var indexUrl = form.getAttribute('data-index') || form.action;

  function setStatus(text) { if (status) status.textContent = text; }
  function setPercent(value) { if (bar) bar.value = Math.max(0, Math.min(100, value)); }

  function uploadOne(file, albumId) {
    return new Promise(function (resolve) {
      var body = new FormData();
      body.append('albumId', albumId || '');
      body.append('title', titleInput ? titleInput.value : '');
      body.append('date', dateInput ? dateInput.value : '');
      body.append('description', descriptionInput ? descriptionInput.value : '');
      body.append('photo', file, file.name);
      if (token) body.append('__RequestVerificationToken', token.value);

      var xhr = new XMLHttpRequest();
      xhr.open('POST', endpoint, true);
      xhr.setRequestHeader('Accept', 'application/json');
      xhr.upload.addEventListener('progress', function (event) {
        if (event.lengthComputable && typeof resolve.onProgress === 'function') resolve.onProgress(event.loaded);
      });
      xhr.addEventListener('load', function () {
        var payload = null;
        try { payload = JSON.parse(xhr.responseText); } catch (e) { payload = null; }
        if (!payload) { resolve({ ok: false, error: 'The server did not answer with a result (HTTP ' + xhr.status + ').' }); return; }
        resolve(payload);
      });
      xhr.addEventListener('error', function () {
        resolve({ ok: false, error: 'The connection dropped before the photo finished uploading.' });
      });
      xhr.addEventListener('abort', function () {
        resolve({ ok: false, error: 'The upload was cancelled.' });
      });
      xhr.send(body);
    });
  }

  form.addEventListener('submit', function (event) {
    if (event.defaultPrevented) return;
    var files = input && input.files ? Array.prototype.slice.call(input.files) : [];
    if (files.length === 0) return; // Let the browser show its own "choose a file" message.

    event.preventDefault();
    if (panel) panel.hidden = false;
    if (errorList) errorList.innerHTML = '';
    if (submit) submit.disabled = true;

    var totalBytes = files.reduce(function (sum, file) { return sum + file.size; }, 0) || 1;
    var doneBytes = 0;
    var uploaded = 0;
    var albumId = albumSelect ? albumSelect.value : '';
    var problems = [];

    function next(i) {
      if (i >= files.length) {
        if (submit) submit.disabled = false;
        if (problems.length === 0) {
          setStatus('All ' + uploaded + ' photo' + (uploaded === 1 ? '' : 's') + ' uploaded. Opening the gallery…');
          setPercent(100);
          window.setTimeout(function () { window.location.href = indexUrl; }, 700);
        } else {
          setPercent((doneBytes / totalBytes) * 100);
          setStatus('Uploaded ' + uploaded + ' of ' + files.length + '. These could not be added:');
          if (errorList) {
            problems.forEach(function (problem) {
              var item = document.createElement('li');
              item.textContent = problem;
              errorList.appendChild(item);
            });
          }
        }
        return;
      }

      var file = files[i];
      var task = uploadOne(file, albumId);
      task.onProgress = function (loaded) {
        var percent = ((doneBytes + loaded) / totalBytes) * 100;
        setPercent(percent);
        setStatus('Uploading ' + (i + 1) + ' of ' + files.length + ' · ' + file.name + ' — ' + Math.round(percent) + '%');
      };
      task.then(function (result) {
        if (result.ok) {
          uploaded += 1;
          if (result.albumId) {
            albumId = result.albumId;
            if (albumSelect) {
              var option = albumSelect.querySelector('option[value="' + result.albumId + '"]');
              if (option) albumSelect.value = result.albumId;
            }
          }
        } else {
          problems.push(file.name + ': ' + (result.error || 'the photo was not saved.'));
        }
        doneBytes += file.size;
        setPercent((doneBytes / totalBytes) * 100);
        next(i + 1);
      });
    }

    setStatus('Starting ' + files.length + ' photo' + (files.length === 1 ? '' : 's') + '…');
    setPercent(0);
    next(0);
  });
})();
