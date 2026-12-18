  /* ---------- Candidate form ---------- */
  function token() {
    var t = document.querySelector('#matTokenForm input[name="__RequestVerificationToken"]') ||
            document.querySelector('input[name="__RequestVerificationToken"]');
    return t ? t.value : '';
  }
  function api(url, data) {
    var body = new URLSearchParams();
    body.set('__RequestVerificationToken', token());
    Object.keys(data || {}).forEach(function (k) { body.set(k, data[k]); });
    return fetch(url, { method: 'POST', credentials: 'same-origin', body: body }).then(function (r) { return r.json(); });
  }
  function initials(name) {
    var parts = String(name || '').trim().split(/\s+/).filter(Boolean).slice(0, 2);
    return parts.length ? parts.map(function (p) { return p[0].toUpperCase(); }).join('') : '?';
  }

  // Integrity status shows/hides the source fields (both the Details and Integrity tabs)
  document.querySelectorAll('.int-status-sel').forEach(function (sel) {
    var target = document.getElementById(sel.getAttribute('data-target'));
    sel.addEventListener('change', function () {
      if (target) target.hidden = sel.value === 'NotYetReviewed';
    });
  });

  // Integrity tab validation
  var intForm = document.getElementById('adminIntegrityForm');
  if (intForm) {
    intForm.addEventListener('submit', function (e) {
      var status = document.getElementById('intStatus').value;
      var url = document.getElementById('intUrl').value.trim();
      var date = document.getElementById('intDate');
      var err = document.getElementById('intErr');
      var msg = '';
      if (status !== 'NotYetReviewed') {
        if (!url || !validHttp(url)) msg = 'Source URL is required (valid http:// or https://) for this integrity status.';
        else if (!date.value || date.value > date.getAttribute('max')) msg = 'Verified on date is required and cannot be in the future.';
      }
      if (msg) { e.preventDefault(); err.textContent = msg; err.hidden = false; } else { err.hidden = true; }
    });
  }

  // Promise add / edit validation
  document.querySelectorAll('.pr-form').forEach(function (form) {
    form.addEventListener('submit', function (e) {
      var txt = form.querySelector('.pr-text').value.trim();
      var src = form.querySelector('.pr-src').value.trim();
      var err = form.querySelector('.pr-err');
      var msg = '';
      if (!txt) msg = 'Promise text is required.';
      else if (src && !validHttp(src)) msg = 'Source URL must be a valid http:// or https:// URL.';
      if (msg) { e.preventDefault(); err.textContent = msg; err.hidden = false; } else { err.hidden = true; }
    });
  });

  // Promise delete confirmation
  document.querySelectorAll('.del-prom-btn').forEach(function (btn) {
    btn.addEventListener('click', function () {
      var url = btn.getAttribute('data-url');
      openModal(
        '<div class="modal-head"><h2>Delete promise?</h2><button type="button" class="modal-close" id="closeDelPromBtn" aria-label="Close">×</button></div>' +
        '<p class="small muted">Remove this campaign promise from <strong>' + esc(btn.getAttribute('data-name')) + '</strong>?</p>' +
        '<p class="small" style="margin:10px 0 14px; font-weight:600;">"' + esc(btn.getAttribute('data-text')) + '"</p>' +
        '<div class="modal-actions"><button type="button" class="btn btn-outline" id="cancelDelPromBtn">Cancel</button>' +
        '<button type="button" class="btn btn-danger" id="okDelPromBtn">Delete</button></div>',
        function (panel) {
          panel.querySelector('#closeDelPromBtn').addEventListener('click', closeModal);
          panel.querySelector('#cancelDelPromBtn').addEventListener('click', closeModal);
          panel.querySelector('#okDelPromBtn').addEventListener('click', function () { postTo(url); });
        }
      );
    });
  });

  // Details tab
  var detailsForm = document.getElementById('adminDetailsForm');
  if (detailsForm) {
    var nameInp = document.getElementById('edName');
    var urlInp = document.getElementById('edPhotoUrl');
    var fileInp = document.getElementById('edPhotoFile');
    var removeFlag = document.getElementById('edRemovePhoto');
    var photoErr = document.getElementById('edPhotoErr');
    var previewHost = document.getElementById('edPhotoPreviewHost');
    var formErr = document.getElementById('edFormErr');
    var intSel = document.getElementById('edIntStatus');
    var intUrl = document.getElementById('edIntUrl');
    var intDate = document.getElementById('edIntDate');
    var intErr = document.getElementById('edIntInlineErr');

    var existingImg = previewHost.querySelector('img');
    var photoDraft = existingImg ? existingImg.getAttribute('src') : '';

    function paintPhoto() {
      var inner = photoDraft
        ? '<img alt="" />'
        : esc(initials(nameInp.value.trim() || 'New Candidate'));
      previewHost.innerHTML = '<span class="avatar-photo-wrap avatar-lg">' + inner + '</span>';
      if (photoDraft) previewHost.querySelector('img').src = photoDraft;
    }
    nameInp.addEventListener('input', function () { if (!photoDraft) paintPhoto(); });

    urlInp.addEventListener('input', function () {
      photoErr.hidden = true;
      removeFlag.value = 'false';
      var raw = urlInp.value.trim();
      if (!raw) { photoDraft = ''; paintPhoto(); return; }
      if (validHttp(raw)) { photoDraft = raw; paintPhoto(); }
      else { photoErr.textContent = 'Enter a valid http:// or https:// image URL.'; photoErr.hidden = false; }
    });

    fileInp.addEventListener('change', function () {
      photoErr.hidden = true;
      var file = fileInp.files && fileInp.files[0];
      if (!file) return;
      if (['image/jpeg', 'image/png', 'image/webp'].indexOf(file.type) === -1) {
        photoErr.textContent = 'Invalid file type. Please choose a JPG, PNG, or WEBP image.';
        photoErr.hidden = false; fileInp.value = ''; return;
      }
      if (file.size > 2 * 1024 * 1024) {
        photoErr.textContent = 'Image exceeds 2 MB maximum size.';
        photoErr.hidden = false; fileInp.value = ''; return;
      }
      var reader = new FileReader();
      reader.onload = function (ev) {
        photoDraft = String(ev.target.result || '');
        urlInp.value = '';
        removeFlag.value = 'false';
        paintPhoto();
      };
      reader.readAsDataURL(file);
    });

    document.getElementById('edRemovePhotoBtn').addEventListener('click', function () {
      photoDraft = '';
      urlInp.value = '';
      fileInp.value = '';
      removeFlag.value = 'true';
      photoErr.hidden = true;
      paintPhoto();
    });

    detailsForm.addEventListener('submit', function (e) {
      formErr.hidden = true; intErr.hidden = true;
      var fail = function (el, msg) { e.preventDefault(); el.textContent = msg; el.hidden = false; };
      if (!nameInp.value.trim()) return fail(formErr, 'Full Name is required.');
      var raw = urlInp.value.trim();
      if (raw && !validHttp(raw)) return fail(photoErr, 'Enter a valid http:// or https:// image URL.');
      if (intSel.value !== 'NotYetReviewed') {
        if (!intUrl.value.trim() || !validHttp(intUrl.value.trim()))
          return fail(intErr, 'A valid http:// or https:// Source URL is required for this integrity status.');
        if (!intDate.value || intDate.value > intDate.getAttribute('max'))
          return fail(intErr, 'Verified on date is required and cannot be in the future.');
      }
    });

    /* ----- Advocacy tags ----- */
    var data = JSON.parse(document.getElementById('matTagData').textContent);
    var urls = data.urls;
    var allTags = data.tags.slice();
    var selected = data.selected.slice();
    var comboWrap = document.getElementById('edTagComboWrap');
    var comboInput = document.getElementById('edTagComboInput');
    var comboMenu = document.getElementById('edTagComboMenu');
    var chipHost = document.getElementById('edSelectedTagsHost');
    var hiddenHost = document.getElementById('edTagHidden');
    var tagErr = document.getElementById('edNewTagErr');
    var menuOpen = false;

    function byName(a, b) { return a.name.localeCompare(b.name); }
    function tagById(id) { return allTags.filter(function (t) { return t.id === id; })[0]; }

    function paintChips() {
      var chosen = selected.map(tagById).filter(Boolean).sort(byName);
      chipHost.innerHTML = chosen.length
        ? chosen.map(function (t) {
            return '<span class="chip">' + esc(t.name) + ' <button type="button" class="ed-rm-tag" data-id="' + t.id +
              '" aria-label="Remove ' + esc(t.name) + '" style="border:0; background:transparent; color:inherit; font-weight:800; cursor:pointer; padding:0 2px;">×</button></span>';
          }).join('')
        : '<span class="xs muted">No advocacy tags selected yet.</span>';
      hiddenHost.innerHTML = selected.map(function (id) {
        return '<input type="hidden" name="SelectedPlatformIds" value="' + id + '" />';
      }).join('');
      chipHost.querySelectorAll('.ed-rm-tag').forEach(function (b) {
        b.addEventListener('click', function () {
          var id = Number(b.getAttribute('data-id'));
          selected = selected.filter(function (x) { return x !== id; });
          paintChips(); paintMenu();
        });
      });
    }

    function select(id) {
      if (selected.indexOf(id) === -1) selected.push(id);
      comboInput.value = ''; tagErr.hidden = true;
      paintChips(); paintMenu();
    }

    function syncTags(tags) {
      allTags = tags.map(function (t) { return { id: t.id, name: t.name, count: t.count }; });
      selected = selected.filter(function (id) { return !!tagById(id); });
      paintChips();
      if (menuOpen) paintMenu();
    }

    function paintMenu() {
      var q = comboInput.value.trim(), qLow = q.toLowerCase();
      var matches = allTags.filter(function (t) {
        return selected.indexOf(t.id) === -1 && (!qLow || t.name.toLowerCase().indexOf(qLow) !== -1);
      }).sort(byName);
      var exact = allTags.some(function (t) { return t.name.toLowerCase() === qLow; });

      var html = matches.map(function (t) {
        return '<button type="button" class="tag-combo-item ed-combo-opt" role="option" data-id="' + t.id + '"><span>' + esc(t.name) + '</span><span class="xs muted">+ Add</span></button>';
      }).join('');
      if (q && !exact) {
        html += '<button type="button" class="tag-combo-item" id="edAddNewTagOpt" role="option" style="color:var(--primary); font-weight:700;"><span>+ Add "' + esc(q) + '" as new tag</span></button>';
      } else if (!matches.length) {
        html = '<div class="xs muted" style="padding:8px 10px;">No matching unselected tags.</div>';
      }
      html += '<div class="tag-combo-footer"><button type="button" class="btn-link" id="edManageTagsLink" style="padding:2px 6px; font-size:0.8rem;">Manage tags…</button></div>';
      comboMenu.innerHTML = html;

      comboMenu.querySelectorAll('.ed-combo-opt').forEach(function (b) {
        b.addEventListener('click', function () { select(Number(b.getAttribute('data-id'))); comboInput.focus(); });
      });
      var addNew = comboMenu.querySelector('#edAddNewTagOpt');
      if (addNew) addNew.addEventListener('click', function () {
        if (q.length < 2 || q.length > 30) { tagErr.textContent = 'New tag must be 2–30 characters.'; tagErr.hidden = false; return; }
        api(urls.create, { name: q }).then(function (res) {
          if (!res.ok) { tagErr.textContent = res.error; tagErr.hidden = false; return; }
          syncTags(res.tags);
          select(res.id);
          showToast('Added new tag "' + q + '".', 'success');
          comboInput.focus();
        });
      });
      comboMenu.querySelector('#edManageTagsLink').addEventListener('click', function () {
        closeMenu(); openManage();
      });
    }

    function openMenu() { menuOpen = true; comboMenu.hidden = false; comboInput.setAttribute('aria-expanded', 'true'); paintMenu(); }
    function closeMenu() { menuOpen = false; comboMenu.hidden = true; comboInput.setAttribute('aria-expanded', 'false'); }

    comboInput.addEventListener('focus', openMenu);
    comboInput.addEventListener('click', openMenu);
    comboInput.addEventListener('input', function () { tagErr.hidden = true; if (!menuOpen) openMenu(); else paintMenu(); });
    comboInput.addEventListener('keydown', function (e) {
      if (e.key === 'Escape') { e.preventDefault(); closeMenu(); }
      else if (e.key === 'Enter') {
        e.preventDefault();
        var first = comboMenu.querySelector('.ed-combo-opt, #edAddNewTagOpt');
        if (menuOpen && first) first.click();
      }
    });
    document.addEventListener('click', function (e) { if (!comboWrap.contains(e.target)) closeMenu(); });

    /* ----- Manage tags modal ----- */
    function openManage() {
      openModal(
        '<div class="modal-head"><h2>Manage Advocacy Tags (A–Z)</h2><button type="button" class="modal-close" id="closeManageTagsBtn" aria-label="Close">×</button></div>' +
        '<p class="small muted" style="margin-bottom:12px;">Rename, merge, or delete advocacy tags across all candidates.</p>' +
        '<div id="manageTagsModalBody"><p class="small muted">Loading…</p></div>' +
        '<div class="modal-actions"><button type="button" class="btn btn-primary btn-sm" id="doneManageTagsBtn">Done</button></div>',
        function (panel) {
          panel.querySelector('#closeManageTagsBtn').addEventListener('click', closeModal);
          panel.querySelector('#doneManageTagsBtn').addEventListener('click', closeModal);
          fetch(urls.list, { credentials: 'same-origin' }).then(function (r) { return r.json(); }).then(function (res) {
            syncTags(res.tags);
            paintManage(panel.querySelector('#manageTagsModalBody'));
          });
        }
      );
    }

    function paintManage(host) {
      var tags = allTags.slice().sort(byName);
      host.innerHTML = tags.length
        ? '<div class="table-wrap"><table class="data-table"><thead><tr><th>Tag Name</th><th>Candidates</th><th>Actions</th></tr></thead><tbody>' +
          tags.map(function (t) {
            return '<tr><td><strong>' + esc(t.name) + '</strong></td><td>' + t.count + '</td><td><div style="display:flex; flex-wrap:wrap; gap:6px;">' +
              '<button type="button" class="btn btn-outline btn-sm mt-ren" data-id="' + t.id + '">Rename</button>' +
              '<button type="button" class="btn btn-outline btn-sm mt-mrg" data-id="' + t.id + '">Merge</button>' +
              '<button type="button" class="btn btn-danger-outline btn-sm mt-del" data-id="' + t.id + '">Delete</button>' +
              '</div></td></tr>';
          }).join('') + '</tbody></table></div>'
        : '<p class="small muted">No active tags.</p>';

      host.querySelectorAll('.mt-ren').forEach(function (b) { b.addEventListener('click', function () { renameModal(tagById(Number(b.getAttribute('data-id')))); }); });
      host.querySelectorAll('.mt-mrg').forEach(function (b) { b.addEventListener('click', function () { mergeModal(tagById(Number(b.getAttribute('data-id')))); }); });
      host.querySelectorAll('.mt-del').forEach(function (b) { b.addEventListener('click', function () { deleteModal(tagById(Number(b.getAttribute('data-id')))); }); });
    }

    function subModal(title, bodyHtml, okLabel, okClass, onOk) {
      openModal(
        '<div class="modal-head"><h2>' + title + '</h2><button type="button" class="modal-close" id="subClose" aria-label="Close">×</button></div>' +
        bodyHtml +
        '<div class="modal-actions"><button type="button" class="btn btn-outline" id="subCancel">Cancel</button>' +
        '<button type="button" class="btn ' + okClass + '" id="subOk">' + okLabel + '</button></div>',
        function (panel) {
          panel.querySelector('#subClose').addEventListener('click', openManage);
          panel.querySelector('#subCancel').addEventListener('click', openManage);
          panel.querySelector('#subOk').addEventListener('click', function () { onOk(panel); });
        }
      );
    }

    function renameModal(tag) {
      if (!tag) return;
      subModal('Rename tag "' + esc(tag.name) + '"',
        '<div class="field"><label for="renameTagInput">New tag name (2–30 chars)</label><input class="input" id="renameTagInput" value="' + esc(tag.name) + '" maxlength="30" /></div>' +
        '<div id="renameTagErr" class="xs" style="color:var(--danger); font-weight:600;" hidden></div>',
        'Rename', 'btn-primary',
        function (panel) {
          var next = panel.querySelector('#renameTagInput').value.trim();
          var err = panel.querySelector('#renameTagErr');
          if (next.length < 2 || next.length > 30) { err.textContent = 'Tag must be 2–30 characters.'; err.hidden = false; return; }
          api(urls.rename, { id: tag.id, name: next }).then(function (res) {
            if (!res.ok) { err.textContent = res.error; err.hidden = false; return; }
            syncTags(res.tags);
            showToast('Renamed tag to "' + next + '".', 'success');
            openManage();
          });
        });
    }

    function mergeModal(tag) {
      if (!tag) return;
      var targets = allTags.filter(function (t) { return t.id !== tag.id; }).sort(byName);
      if (!targets.length) { showToast('No other tags available to merge into.', 'danger'); return; }
      subModal('Merge "' + esc(tag.name) + '"',
        '<p class="small muted" style="margin-bottom:12px;">Move all candidates tagged with <strong>' + esc(tag.name) + '</strong> into another tag, then archive <strong>' + esc(tag.name) + '</strong>.</p>' +
        '<div class="field"><label for="mergeTargetSel">Merge into</label><select class="select" id="mergeTargetSel">' +
        targets.map(function (t) { return '<option value="' + t.id + '">' + esc(t.name) + '</option>'; }).join('') + '</select></div>',
        'Merge Tag', 'btn-primary',
        function (panel) {
          var destId = panel.querySelector('#mergeTargetSel').value;
          var destName = panel.querySelector('#mergeTargetSel option:checked').textContent;
          api(urls.merge, { id: tag.id, targetId: destId }).then(function (res) {
            if (!res.ok) { showToast(res.error, 'danger'); return; }
            if (selected.indexOf(tag.id) !== -1 && selected.indexOf(Number(destId)) === -1) selected.push(Number(destId));
            syncTags(res.tags);
            showToast('Merged "' + tag.name + '" into "' + destName + '".', 'success');
            openManage();
          });
        });
    }

    function deleteModal(tag) {
      if (!tag) return;
      subModal('Delete tag "' + esc(tag.name) + '"?',
        '<p class="small muted" style="margin-bottom:12px;">Currently used by <strong>' + tag.count + '</strong> ' + (tag.count === 1 ? 'candidate' : 'candidates') +
        '. Deleting this tag will remove it from those candidates and archive it.</p>',
        'Delete Tag', 'btn-danger',
        function () {
          api(urls.del, { id: tag.id }).then(function (res) {
            if (!res.ok) { showToast(res.error, 'danger'); return; }
            syncTags(res.tags);
            showToast('Deleted tag "' + tag.name + '".', 'danger');
            openManage();
          });
        });
    }

    paintChips();
  }