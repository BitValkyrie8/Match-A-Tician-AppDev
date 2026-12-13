/* deck.js — swipe deck: Pointer Events drag, MATCH/PASS stamps, buttons, keyboard (#24, #25)
   Runs against wwwroot/data/deck.mock.json when #deckRoot[data-mock="true"], else the live /api/deck. */
(function () {
  'use strict';

  var root = document.getElementById('deckRoot');
  if (!root) return;

  var USE_MOCK = root.getAttribute('data-mock') === 'true';
  var SWIPE_THRESHOLD = 90;      // px, same as prototype
  var FLY_MS = 220;

  var stage    = document.getElementById('deckStage');
  var passBtn  = document.getElementById('deckPassBtn');
  var matchBtn = document.getElementById('deckMatchBtn');
  var profBtn  = document.getElementById('deckProfBtn');
  var toastEl  = document.getElementById('deckToast');

  var state = { candidates: [], counts: { pres: 0, vp: 0, sen: 0 }, pos: '', busy: false };
  var LIMITS = { pres: 1, vp: 1, sen: 12 };

  /* ---------------- tiny helpers ---------------- */
  function el(tag, cls, text) {
    var n = document.createElement(tag);
    if (cls) n.className = cls;
    if (text !== undefined && text !== null) n.textContent = text;   // textContent = XSS-safe
    return n;
  }
  function initials(name) {
    return String(name || '?').trim().split(/\s+/).slice(0, 2).map(function (p) { return p.charAt(0).toUpperCase(); }).join('');
  }
  var toastTimer;
  function toast(msg) {
    toastEl.textContent = msg; toastEl.hidden = false;
    clearTimeout(toastTimer);
    toastTimer = setTimeout(function () { toastEl.hidden = true; }, 2600);
  }
  function sleep(ms) { return new Promise(function (r) { setTimeout(r, ms); }); }
  function posKey(position) { return position === 'President' ? 'pres' : position === 'Vice President' ? 'vp' : 'sen'; }

  /* ---------------- data source (mock or live) ---------------- */
  var Mock = (function () {
    var cache = null, picks = { President: [], 'Vice President': [], Senator: [] }, decided = {};
    function counts() { return { pres: picks.President.length, vp: picks['Vice President'].length, sen: picks.Senator.length }; }
    return {
      getDeck: async function (position) {
        if (!cache) cache = await (await fetch('/data/deck.mock.json')).json();
        var list = cache.candidates.filter(function (c) { return !decided[c.id] && (!position || c.position === position); });
        return { counts: counts(), candidates: list };
      },
      decide: async function (id, decision) {
        await sleep(80); // pretend network
        var c = cache.candidates.find(function (x) { return x.id === id; });
        if (decision === 'Match') {
          var k = posKey(c.position);
          if (counts()[k] >= LIMITS[k]) {   // simulate the server's 409
            throw new Api.ApiError(409, {
              message: c.position + ' slots are full.',
              position: c.position,
              existingPicks: picks[c.position].map(function (p) { return { id: p.id, name: p.name, party: p.party }; })
            });
          }
          picks[c.position].push(c);
        }
        decided[id] = decision;
        return { counts: counts() };
      }
    };
  })();

  var Source = USE_MOCK ? Mock : Api;

  /* ---------------- rendering ---------------- */
  function updateCounts() {
    var c = state.counts;
    setPill('pres', c.pres + '/1', c.pres >= 1);
    setPill('vp',   c.vp   + '/1', c.vp   >= 1);
    setPill('sen',  c.sen >= 12 ? '✓ 12/12 Full' : c.sen + '/12', c.sen >= 12);
  }
  function setPill(key, text, full) {
    var badge = root.querySelector('[data-count="' + key + '"]');
    if (!badge) return;
    badge.textContent = text;
    badge.closest('.pos-pill').classList.toggle('is-full', full);
  }

  function buildCard(c, layer) {
    var card = el('div', 'swipe-card ' + (layer === 0 ? 'is-active' : layer === 1 ? 'is-peek-1' : 'is-peek-2'));
    if (layer === 0) card.id = 'activeSwipeCard';

    card.appendChild(el('div', 'swipe-card-initials', initials(c.name))).setAttribute('aria-hidden', 'true');
    if (c.photoUrl) {
      var img = el('img', 'swipe-card-photo'); img.src = c.photoUrl; img.alt = c.name;
      img.onerror = function () { img.remove(); };
      card.appendChild(img);
    }

    var top = el('div', 'swipe-card-top');
    top.appendChild(el('span', 'deck-pos-badge', c.position));
    if (layer === 0) {
      var info = el('button', 'deck-info-btn', 'i');
      info.type = 'button'; info.setAttribute('aria-label', 'View full profile');
      info.addEventListener('click', function (e) { e.stopPropagation(); openProfile(); });
      top.appendChild(info);
    }
    card.appendChild(top);

    var ov = el('div', 'swipe-card-overlay');
    ov.appendChild(el('span', 'deck-integrity-chip', c.integrityStatus || 'Not verified'));
    ov.appendChild(el('div', 'swipe-card-name', c.name));
    ov.appendChild(el('div', 'swipe-card-sub', c.party || 'Independent'));
    ov.appendChild(el('p', 'swipe-card-bio', c.bio || ''));
    var chips = el('div', 'chip-row');
    (c.platforms || []).slice(0, 3).forEach(function (t) { chips.appendChild(el('span', 'deck-overlay-chip', t)); });
    ov.appendChild(chips);
    card.appendChild(ov);

    card.appendChild(el('div', 'swipe-stamp match', 'MATCH'));
    card.appendChild(el('div', 'swipe-stamp pass', 'PASS'));
    return card;
  }

  function renderDeck() {
    stage.innerHTML = '';
    var pile = state.candidates;
    var has = pile.length > 0;

    if (!has) {
      var empty = el('div', 'deck-empty');
      empty.appendChild(el('strong', null, 'No more candidates here'));
      empty.appendChild(el('span', null, 'Try another position tab, or review your ballot.'));
      stage.appendChild(empty);
    } else {
      // paint back-to-front so the active card is on top
      for (var i = Math.min(2, pile.length - 1); i >= 0; i--) stage.appendChild(buildCard(pile[i], i));
      bindDrag(document.getElementById('activeSwipeCard'));
    }
    passBtn.disabled = matchBtn.disabled = profBtn.disabled = !has;
    updateCounts();
  }

  /* ---------------- pointer-events drag (ported from prototype) ---------------- */
  function resetCard() {
    var card = document.getElementById('activeSwipeCard');
    if (!card) return;
    card.classList.remove('dragging', 'flying');
    card.style.transform = '';
    card.querySelectorAll('.swipe-stamp').forEach(function (s) { s.style.opacity = '0'; });
  }

  function bindDrag(card) {
    if (!card) return;
    var startX = 0, dx = 0, dragging = false;
    var matchStamp = card.querySelector('.swipe-stamp.match');
    var passStamp  = card.querySelector('.swipe-stamp.pass');

    card.addEventListener('pointerdown', function (e) {
      if (state.busy || e.target.closest('button')) return;
      dragging = true; startX = e.clientX; dx = 0;
      card.classList.add('dragging');
      try { card.setPointerCapture(e.pointerId); } catch (err) {}
    });
    card.addEventListener('pointermove', function (e) {
      if (!dragging) return;
      dx = e.clientX - startX;
      card.style.transform = 'translateX(' + dx + 'px) rotate(' + (dx * 0.05) + 'deg)';
      var ratio = Math.min(1, Math.abs(dx) / SWIPE_THRESHOLD);
      matchStamp.style.opacity = dx >  12 ? String(ratio) : '0';
      passStamp.style.opacity  = dx < -12 ? String(ratio) : '0';
    });
    function end() {
      if (!dragging) return;
      dragging = false;
      card.classList.remove('dragging');
      if (dx > SWIPE_THRESHOLD)       decide('Match');
      else if (dx < -SWIPE_THRESHOLD) decide('Pass');
      else                            resetCard();
    }
    card.addEventListener('pointerup', end);
    card.addEventListener('pointercancel', end);
  }

  /* ---------------- decisions ---------------- */
  async function decide(decision) {
    if (state.busy || !state.candidates.length) return;
    state.busy = true;
    var cand = state.candidates[0];

    try {
      var result = await Source.decide(cand.id, decision);   // server first, then animate
      if (result && result.counts) state.counts = result.counts;

      var card = document.getElementById('activeSwipeCard');
      if (card) {
        card.classList.add('flying');
        var isMatch = decision === 'Match';
        card.querySelector('.swipe-stamp.' + (isMatch ? 'match' : 'pass')).style.opacity = '1';
        card.style.transform = isMatch ? 'translateX(420px) rotate(18deg)' : 'translateX(-420px) rotate(-18deg)';
        await sleep(FLY_MS);
      }
      state.candidates.shift();
      toast((decision === 'Match' ? 'Matched ' : 'Passed ') + cand.name);
      renderDeck();
    } catch (err) {
      resetCard();
      if (err && err.status === 409) {
        // TODO #31: atomic replace modal built from err.body.existingPicks + Api.replace(...)
        toast((err.body && err.body.message) || 'That slot is full.');
        console.info('409 existingPicks:', err.body && err.body.existingPicks);
      } else {
        toast('Something went wrong. Please try again.');
        console.error(err);
      }
    } finally {
      state.busy = false;
    }
  }

  function openProfile() {
    var cand = state.candidates[0];
    if (!cand) return;
    // hannahmaeva's _ProfileModal (#17) can expose window.openCandidateProfile(id)
    if (typeof window.openCandidateProfile === 'function') window.openCandidateProfile(cand.id);
    else toast('Profile modal is coming from #17.');
  }

  /* ---------------- load ---------------- */
  async function load() {
    try {
      var data = await Source.getDeck(state.pos);
      state.candidates = data.candidates || [];
      if (data.counts) state.counts = data.counts;
      renderDeck();
    } catch (err) {
      console.error(err);
      stage.innerHTML = '';
      var e = el('div', 'deck-empty'); e.appendChild(el('strong', null, 'Could not load the deck.'));
      stage.appendChild(e);
    }
  }

  /* ---------------- wiring ---------------- */
  passBtn.addEventListener('click',  function () { decide('Pass'); });
  matchBtn.addEventListener('click', function () { decide('Match'); });
  profBtn.addEventListener('click',  openProfile);

  root.querySelectorAll('.pos-pill').forEach(function (pill) {
    pill.addEventListener('click', function () {
      if (state.busy) return;
      state.pos = pill.getAttribute('data-pos') || '';
      root.querySelectorAll('.pos-pill').forEach(function (p) { p.classList.toggle('active', p === pill); });
      load();
    });
  });

  document.addEventListener('keydown', function (e) {
    var tag = (e.target && e.target.tagName) || '';
    if (tag === 'INPUT' || tag === 'TEXTAREA' || tag === 'SELECT') return;
    if (e.ctrlKey || e.metaKey || e.altKey) return;
    if (e.key === 'ArrowLeft')  { e.preventDefault(); decide('Pass'); }
    else if (e.key === 'ArrowRight') { e.preventDefault(); decide('Match'); }
    else if (e.key === 'i' || e.key === 'I') { e.preventDefault(); openProfile(); }
  });

  load();
})();