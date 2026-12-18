/* deck.js — swipe deck: Pointer Events drag, MATCH/PASS stamps, filters, progress,
   Ballot Summary, Candidate Quick Glance, Slot-Full Replace Modal, and Undo/Re-match (#24, #25, #26, #31)
   Runs against wwwroot/data/deck.mock.json when #deckRoot[data-mock="true"], else the live /api/deck. */
(function () {
    'use strict';

    var root = document.getElementById('deckRoot');
    if (!root) return;

    var USE_MOCK = root.getAttribute('data-mock') === 'true';
    var SWIPE_THRESHOLD = 90;      // px, same as prototype
    var FLY_MS = 220;

    var stage = document.getElementById('deckStage');
    var undoBtn = document.getElementById('deckUndoBtn');
    var passBtn = document.getElementById('deckPassBtn');
    var matchBtn = document.getElementById('deckMatchBtn');
    var profBtn = document.getElementById('deckProfBtn');
    var toastEl = document.getElementById('deckToast');
    var quickGlanceEl = document.getElementById('quickGlanceCard');

    /* Filter & progress controls */
    var filterBtn = document.getElementById('deckFilterBtn');
    var filterPopover = document.getElementById('deckFilterPopover');
    var filterBadge = document.getElementById('deckFilterBadge');
    var filterReset = document.getElementById('deckFilterReset');
    var partySelect = document.getElementById('deckPartyFilter');
    var verifiedOnlyCb = document.getElementById('deckVerifiedOnly');

    var progressText = document.getElementById('deckProgressText');
    var progressFill = document.getElementById('deckProgressFill');
    var passedBtn = document.getElementById('deckPassedBtn');
    var passedPopover = document.getElementById('deckPassedPopover');
    var passedCountEl = document.getElementById('deckPassedCount');
    var passedListEl = document.getElementById('deckPassedList');

    /* Ballot summary & CTA elements */
    var totalSelEl = document.getElementById('deckTotalSelected');
    var sideTotalEl = document.getElementById('sideBallotTotal');
    var sidePresEl = document.getElementById('sidePresCount');
    var sideVpEl = document.getElementById('sideVpCount');
    var sideSenEl = document.getElementById('sideSenCount');
    var sidePresBox = document.getElementById('sidePresBox');
    var sideVpBox = document.getElementById('sideVpBox');
    var sideSenBox = document.getElementById('sideSenBox');
    var sideFillEl = document.getElementById('sideBallotFill');

    /* Ticket #31: Slot-Full Replace Modal elements */
    var replaceModal = document.getElementById('deckReplaceModal');
    var replaceModalBadge = document.getElementById('replaceModalBadge');
    var replaceModalTitle = document.getElementById('replaceModalTitle');
    var replaceModalSub = document.getElementById('replaceModalSubtitle');
    var replaceModalList = document.getElementById('replaceModalList');
    var replaceModalError = document.getElementById('replaceModalError');
    var replaceModalClose = document.getElementById('replaceModalClose');
    var replaceModalCancel = document.getElementById('replaceModalCancel');
    var replaceModalConfirm = document.getElementById('replaceModalConfirm');

    var state = {
        allCandidates: [],
        candidates: [],
        counts: { pres: 0, vp: 0, sen: 0 },
        pos: '',
        partyFilter: '',
        verifiedOnly: false,
        reviewedCount: 0,
        totalCount: 0,
        passedList: [],
        passedCount: 0,
        canUndo: false,
        busy: false
    };

    var replaceState = {
        open: false,
        incoming: null,
        existingPicks: [],
        selectedRemoveId: null,
        submitting: false,
        lastFocused: null
    };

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
        toastTimer = setTimeout(function () { toastEl.hidden = true; }, 2800);
    }
    function sleep(ms) { return new Promise(function (r) { setTimeout(r, ms); }); }
    function posKey(position) {
        var p = String(position || '').toLowerCase();
        if (p === 'president') return 'pres';
        if (p === 'vice president' || p === 'vicepresident') return 'vp';
        return 'sen';
    }
    function formatPositionLabel(position) {
        return position === 'VicePresident' ? 'Vice President' : (position || '');
    }
    function matchesSelectedPosition(cand, selectedPos) {
        if (!selectedPos) return true;
        var candPos = formatPositionLabel(cand && cand.position).toLowerCase();
        var targetPos = formatPositionLabel(selectedPos).toLowerCase();
        return candPos === targetPos;
    }

    function isVerifiedIntegrity(status) {
        var s = String(status || '').toLowerCase();
        return s.indexOf('verified') !== -1 && s.indexOf('not verified') === -1 && s.indexOf('unverified') === -1;
    }

    function formatIntegrityStatus(status) {
        if (!status) return 'Not Yet Reviewed';
        if (status === 'NotYetReviewed') return 'Not Yet Reviewed';
        return String(status).replace(/([a-z])([A-Z])/g, '$1 $2');
    }

    /* ---------------- data source (mock or live) ---------------- */
    var Mock = (function () {
        var cache = null, picks = { President: [], 'Vice President': [], Senator: [] }, decided = {}, history = [];
        function counts() { return { pres: picks.President.length, vp: picks['Vice President'].length, sen: picks.Senator.length }; }
        function passedCandidates() {
            if (!cache) return [];
            return cache.candidates.filter(function (c) { return decided[c.id] === 'Pass'; });
        }
        return {
            getDeck: async function (position) {
                if (!cache) cache = await (await fetch('/data/deck.mock.json')).json();
                var list = cache.candidates.filter(function (c) { return !decided[c.id] && (!position || formatPositionLabel(c.position) === position); });
                return {
                    slots: counts(),
                    reviewedCount: Object.keys(decided).length,
                    totalCount: cache.candidates.length,
                    passedCount: passedCandidates().length,
                    canUndo: history.length > 0,
                    candidates: list
                };
            },
            decide: async function (id, decision) {
                await sleep(80); // pretend network
                var c = cache.candidates.find(function (x) { return x.id === id; });
                if (decision === 'Match') {
                    var posLabel = formatPositionLabel(c.position);
                    var k = posKey(posLabel);
                    if (counts()[k] >= LIMITS[k]) {   // simulate the server's 409
                        throw new Api.ApiError(409, {
                            message: posLabel + ' slots are full.',
                            position: posLabel,
                            existingPicks: picks[posLabel].map(function (p) { return { id: p.id, name: p.name, party: p.party }; })
                        });
                    }
                    picks[posLabel].push(c);
                }
                decided[id] = decision;
                history.push({ candidateId: id, candidateName: c.name, decision: decision, replacedCandidateId: null });
                return {
                    slots: counts(),
                    reviewedCount: Object.keys(decided).length,
                    passedCount: passedCandidates().length,
                    canUndo: history.length > 0
                };
            },
            replace: async function (newCandidateId, removeCandidateId) {
                await sleep(100);
                var newCand = cache.candidates.find(function (x) { return String(x.id) === String(newCandidateId); });
                if (!newCand) throw new Api.ApiError(404, { message: 'Candidate not found.' });

                var posLabel = formatPositionLabel(newCand.position);
                var slotList = picks[posLabel] || [];
                var idx = slotList.findIndex(function (p) { return String(p.id) === String(removeCandidateId); });
                if (idx === -1) throw new Api.ApiError(400, { message: 'Selected pick was not found in this slot.' });

                var removed = slotList.splice(idx, 1)[0];
                delete decided[removed.id];

                slotList.push(newCand);
                decided[newCand.id] = 'Match';
                history.push({ candidateId: newCand.id, candidateName: newCand.name, decision: 'Match', replacedCandidateId: removed.id });
                return {
                    slots: counts(),
                    reviewedCount: Object.keys(decided).length,
                    passedCount: passedCandidates().length,
                    canUndo: history.length > 0
                };
            },
            undo: async function () {
                await sleep(80);
                if (!history.length) throw new Api.ApiError(400, { message: 'No recent decision to undo.' });
                var last = history.pop();
                delete decided[last.candidateId];
                var c = cache.candidates.find(function (x) { return x.id === last.candidateId; });
                if (last.decision === 'Match' && c) {
                    var posLabel = formatPositionLabel(c.position);
                    picks[posLabel] = picks[posLabel].filter(function (p) { return p.id !== last.candidateId; });
                    if (last.replacedCandidateId) {
                        var restored = cache.candidates.find(function (x) { return x.id === last.replacedCandidateId; });
                        if (restored) {
                            picks[posLabel].push(restored);
                            decided[restored.id] = 'Match';
                        }
                    }
                }
                return {
                    undone: true,
                    candidateId: last.candidateId,
                    candidateName: last.candidateName,
                    decision: last.decision,
                    slots: counts(),
                    reviewedCount: Object.keys(decided).length,
                    passedCount: passedCandidates().length,
                    canUndo: history.length > 0
                };
            },
            getPassed: async function () {
                return {
                    passedCount: passedCandidates().length,
                    candidates: passedCandidates()
                };
            },
            restorePassed: async function (candidateId) {
                if (decided[candidateId] === 'Pass') delete decided[candidateId];
                history = history.filter(function (h) { return !(h.candidateId === candidateId && h.decision === 'Pass'); });
                return {
                    restored: true,
                    candidateId: candidateId,
                    slots: counts(),
                    reviewedCount: Object.keys(decided).length,
                    passedCount: passedCandidates().length,
                    canUndo: history.length > 0
                };
            }
        };
    })();

    var Source = USE_MOCK ? Mock : Api;

    function syncMetaFromResponse(data) {
        if (!data) return;
        var slotObj = data.slots || data.counts;
        if (slotObj) state.counts = slotObj;
        if (typeof data.reviewedCount === 'number') state.reviewedCount = data.reviewedCount;
        if (typeof data.totalCount === 'number') state.totalCount = data.totalCount;
        if (typeof data.passedCount === 'number') state.passedCount = data.passedCount;
        if (typeof data.canUndo === 'boolean') state.canUndo = data.canUndo;
    }

    /* ---------------- filtering & progress ---------------- */
    function populatePartyOptions() {
        if (!partySelect) return;
        var current = state.partyFilter;
        var parties = {};
        state.allCandidates.forEach(function (c) {
            var p = c.party || 'Independent';
            parties[p] = true;
        });

        partySelect.innerHTML = '';
        partySelect.appendChild(el('option', null, 'All parties')).value = '';
        Object.keys(parties).sort().forEach(function (p) {
            var opt = el('option', null, p);
            opt.value = p;
            partySelect.appendChild(opt);
        });
        partySelect.value = parties[current] ? current : '';
        state.partyFilter = partySelect.value;
    }

    function applyFilters() {
        state.candidates = state.allCandidates.filter(function (c) {
            if (!matchesSelectedPosition(c, state.pos)) return false;
            var party = c.party || 'Independent';
            if (state.partyFilter && party !== state.partyFilter) return false;
            if (state.verifiedOnly && !isVerifiedIntegrity(c.integrityStatus || c.integrityShort)) return false;
            return true;
        });

        var activeFilters = (state.partyFilter ? 1 : 0) + (state.verifiedOnly ? 1 : 0);
        if (filterBadge) {
            filterBadge.textContent = String(activeFilters);
            filterBadge.hidden = activeFilters === 0;
        }
    }

    function updateProgressAndPassed() {
        var total = Math.max(state.totalCount, state.reviewedCount + state.allCandidates.length);
        var reviewed = state.reviewedCount;
        var pct = total > 0 ? Math.min(100, Math.round((reviewed / total) * 100)) : 0;

        if (progressText) progressText.textContent = reviewed + ' of ' + total + ' reviewed';
        if (progressFill) progressFill.style.width = pct + '%';

        var displayPassedCount = Math.max(state.passedCount, state.passedList.length);
        if (passedCountEl) passedCountEl.textContent = String(displayPassedCount);

        if (passedListEl) {
            passedListEl.innerHTML = '';
            if (!state.passedList.length) {
                passedListEl.appendChild(el('p', 'deck-popover-empty', 'No candidates passed yet.'));
            } else {
                state.passedList.slice().reverse().forEach(function (c) {
                    var item = el('div', 'deck-passed-item');
                    item.style.display = 'flex';
                    item.style.alignItems = 'center';
                    item.style.justifyContent = 'space-between';
                    item.style.gap = '0.5rem';

                    var meta = el('div');
                    meta.appendChild(el('strong', null, c.name));
                    meta.appendChild(el('span', null, ' · ' + formatPositionLabel(c.position) + ' · ' + (c.party || 'Independent')));

                    var actions = el('div');
                    actions.style.display = 'flex';
                    actions.style.gap = '0.35rem';

                    var rematchBtn = el('button', 'deck-link-btn', 'Re-match');
                    rematchBtn.type = 'button';
                    rematchBtn.title = 'Add ' + c.name + ' to your ballot';
                    rematchBtn.addEventListener('click', function (e) {
                        e.stopPropagation();
                        rematchPassedCandidate(c);
                    });

                    actions.appendChild(rematchBtn);
                    item.appendChild(meta);
                    item.appendChild(actions);
                    passedListEl.appendChild(item);
                });
            }
        }
    }

    async function refreshPassedList() {
        try {
            var res = await Source.getPassed();
            if (res) {
                state.passedList = res.candidates || [];
                if (typeof res.passedCount === 'number') state.passedCount = res.passedCount;
                updateProgressAndPassed();
            }
        } catch (err) {
            console.error(err);
        }
    }

    function updateCounts() {
        var c = state.counts;
        var totalSelected = (c.pres || 0) + (c.vp || 0) + (c.sen || 0);

        setPill('pres', c.pres + '/1', c.pres >= 1);
        setPill('vp', c.vp + '/1', c.vp >= 1);
        setPill('sen', c.sen >= 12 ? '✓ 12/12 Full' : c.sen + '/12', c.sen >= 12);

        if (totalSelEl) totalSelEl.textContent = String(totalSelected);
        if (sideTotalEl) sideTotalEl.textContent = String(totalSelected);
        if (sidePresEl) sidePresEl.textContent = c.pres + '/1';
        if (sideVpEl) sideVpEl.textContent = c.vp + '/1';
        if (sideSenEl) sideSenEl.textContent = c.sen + '/12';

        var navCountEl = document.getElementById('navBallotCount');
        if (navCountEl) navCountEl.textContent = String(totalSelected);

        if (sidePresBox) sidePresBox.classList.toggle('is-full', c.pres >= 1);
        if (sideVpBox) sideVpBox.classList.toggle('is-full', c.vp >= 1);
        if (sideSenBox) sideSenBox.classList.toggle('is-full', c.sen >= 12);

        if (sideFillEl) {
            var pct = Math.min(100, Math.round((totalSelected / 14) * 100));
            sideFillEl.style.width = pct + '%';
        }
    }

    function setPill(key, text, full) {
        var badge = root.querySelector('[data-count="' + key + '"]');
        if (!badge) return;
        badge.textContent = text;
        badge.closest('.pos-pill').classList.toggle('is-full', full);
    }

    /* ---------------- right-hand Candidate Quick Glance ---------------- */
    function renderQuickGlance(cand) {
        if (!quickGlanceEl) return;
        quickGlanceEl.innerHTML = '';

        if (!cand) {
            var empty = el('div', 'qg-empty');
            empty.appendChild(el('strong', null, 'No active candidate'));
            empty.appendChild(el('p', null, 'Switch position tabs, clear active filters, or review your selected ballot.'));
            quickGlanceEl.appendChild(empty);
            return;
        }

        var posLabel = formatPositionLabel(cand.position);
        var eyebrowRow = el('div', 'qg-eyebrow-row');
        eyebrowRow.appendChild(el('span', 'qg-eyebrow', 'Candidate Quick Glance'));
        eyebrowRow.appendChild(el('span', 'qg-pos-tag', posLabel));
        quickGlanceEl.appendChild(eyebrowRow);

        quickGlanceEl.appendChild(el('h3', 'qg-name', cand.name));
        quickGlanceEl.appendChild(el('p', 'qg-party', cand.party || 'Independent'));

        /* Integrity badge + ? tooltip */
        var statusText = formatIntegrityStatus(cand.integrityStatus || cand.integrityShort);
        var integrityRow = el('div', 'qg-integrity-row');
        var pill = el('span', 'qg-integrity-pill' + (isVerifiedIntegrity(statusText) ? ' is-verified' : ''), statusText);
        integrityRow.appendChild(pill);

        var helpBtn = el('button', 'qg-help-btn', '?');
        helpBtn.type = 'button';
        helpBtn.setAttribute('aria-label', 'About integrity status');
        helpBtn.setAttribute('aria-expanded', 'false');

        var tooltip = el('div', 'qg-tooltip',
            'Integrity statuses reflect publicly filed SALN disclosures, audit clearances, and verified court/ombudsman records reviewed by Match-A-Tician.');
        tooltip.hidden = true;

        helpBtn.addEventListener('click', function (e) {
            e.stopPropagation();
            var next = tooltip.hidden;
            tooltip.hidden = !next;
            helpBtn.setAttribute('aria-expanded', String(next));
        });

        integrityRow.appendChild(helpBtn);
        integrityRow.appendChild(tooltip);
        quickGlanceEl.appendChild(integrityRow);

        /* Full un-clamped bio */
        quickGlanceEl.appendChild(el('span', 'qg-section-label', 'Background & Bio'));
        quickGlanceEl.appendChild(el('p', 'qg-bio', cand.bio || 'No biography provided for this candidate yet.'));

        /* All platform tags */
        var platforms = cand.platforms || [];
        if (platforms.length) {
            quickGlanceEl.appendChild(el('span', 'qg-section-label', 'Key Platforms'));
            var platWrap = el('div', 'qg-platforms');
            platforms.forEach(function (t) {
                platWrap.appendChild(el('span', 'qg-platform-chip', t));
            });
            quickGlanceEl.appendChild(platWrap);
        }

        var fullBtn = el('button', 'qg-profile-btn', 'Open Full Profile & Promises →');
        fullBtn.type = 'button';
        fullBtn.addEventListener('click', openProfile);
        quickGlanceEl.appendChild(fullBtn);
    }

    /* ---------------- swipe cards ---------------- */
    function buildCard(c, layer) {
        var posLabel = formatPositionLabel(c.position);
        var card = el('div', 'swipe-card ' + (layer === 0 ? 'is-active' : layer === 1 ? 'is-peek-1' : 'is-peek-2'));
        if (layer === 0) card.id = 'activeSwipeCard';

        card.appendChild(el('div', 'swipe-card-initials', initials(c.name))).setAttribute('aria-hidden', 'true');
        if (c.photoUrl) {
            var img = el('img', 'swipe-card-photo'); img.src = c.photoUrl; img.alt = c.name;
            img.onerror = function () { img.remove(); };
            card.appendChild(img);
        }

        var top = el('div', 'swipe-card-top');
        top.appendChild(el('span', 'deck-pos-badge', posLabel));
        if (layer === 0) {
            var info = el('button', 'deck-info-btn', 'i');
            info.type = 'button'; info.setAttribute('aria-label', 'View full profile');
            info.addEventListener('click', function (e) { e.stopPropagation(); openProfile(); });
            top.appendChild(info);
        }
        card.appendChild(top);

        var ov = el('div', 'swipe-card-overlay');
        ov.appendChild(el('span', 'deck-integrity-chip', formatIntegrityStatus(c.integrityStatus || c.integrityShort)));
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
            empty.appendChild(el('span', null, 'Try another position tab, clear filters, or review your ballot.'));
            stage.appendChild(empty);
        } else {
            // paint back-to-front so the active card is on top
            for (var i = Math.min(2, pile.length - 1); i >= 0; i--) stage.appendChild(buildCard(pile[i], i));
            bindDrag(document.getElementById('activeSwipeCard'));
        }

        if (undoBtn) undoBtn.disabled = !state.canUndo;
        passBtn.disabled = matchBtn.disabled = profBtn.disabled = !has;
        updateCounts();
        updateProgressAndPassed();
        renderQuickGlance(has ? pile[0] : null);
    }

    /* ---------------- pointer-events drag ---------------- */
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
        var passStamp = card.querySelector('.swipe-stamp.pass');

        card.addEventListener('pointerdown', function (e) {
            if (state.busy || replaceState.open || e.target.closest('button')) return;
            dragging = true; startX = e.clientX; dx = 0;
            card.classList.add('dragging');
            try { card.setPointerCapture(e.pointerId); } catch (err) { }
        });
        card.addEventListener('pointermove', function (e) {
            if (!dragging) return;
            dx = e.clientX - startX;
            card.style.transform = 'translateX(' + dx + 'px) rotate(' + (dx * 0.05) + 'deg)';
            var ratio = Math.min(1, Math.abs(dx) / SWIPE_THRESHOLD);
            matchStamp.style.opacity = dx > 12 ? String(ratio) : '0';
            passStamp.style.opacity = dx < -12 ? String(ratio) : '0';
        });
        function end() {
            if (!dragging) return;
            dragging = false;
            card.classList.remove('dragging');
            if (dx > SWIPE_THRESHOLD) decide('Match');
            else if (dx < -SWIPE_THRESHOLD) decide('Pass');
            else resetCard();
        }
        card.addEventListener('pointerup', end);
        card.addEventListener('pointercancel', end);
    }

    /* ---------------- Ticket #31: Slot-Full Replace Modal ---------------- */
    function selectReplacePick(pickId) {
        replaceState.selectedRemoveId = pickId;
        if (!replaceModalList) return;

        replaceModalList.querySelectorAll('.replace-pick-item').forEach(function (btn) {
            var isSel = btn.getAttribute('data-pick-id') === String(pickId);
            btn.classList.toggle('is-selected', isSel);
            btn.setAttribute('aria-checked', String(isSel));
        });

        if (replaceModalConfirm) replaceModalConfirm.disabled = false;
        if (replaceModalError) replaceModalError.hidden = true;
    }

    function openReplaceModal(cand, body) {
        if (!replaceModal) {
            toast((body && body.message) || 'That slot is full.');
            return;
        }

        replaceState.lastFocused = document.activeElement;
        replaceState.open = true;
        replaceState.incoming = cand;
        replaceState.existingPicks = (body && body.existingPicks) || [];
        replaceState.selectedRemoveId = null;
        replaceState.submitting = false;

        var posName = formatPositionLabel((body && body.position) || cand.position || 'Ballot');
        var limit = LIMITS[posKey(posName)] || 1;

        if (replaceModalBadge) replaceModalBadge.textContent = posName + ' Slot Full (' + limit + '/' + limit + ')';
        if (replaceModalTitle) replaceModalTitle.textContent = 'Swap in ' + cand.name + '?';

        if (replaceModalSub) {
            replaceModalSub.innerHTML = '';
            replaceModalSub.appendChild(document.createTextNode('Your '));
            replaceModalSub.appendChild(el('strong', null, posName));
            replaceModalSub.appendChild(document.createTextNode(
                limit === 1
                    ? ' slot is already filled. Choose your current pick below to swap them out for '
                    : ' slots are full (' + limit + ' of ' + limit + '). Select one current pick below to replace with '
            ));
            replaceModalSub.appendChild(el('strong', null, cand.name));
            replaceModalSub.appendChild(document.createTextNode(':'));
        }

        if (replaceModalList) {
            replaceModalList.innerHTML = '';
            if (!replaceState.existingPicks.length) {
                replaceModalList.appendChild(el('p', 'deck-popover-empty', 'Could not load your current picks for this slot.'));
            } else {
                replaceState.existingPicks.forEach(function (pick) {
                    var item = el('button', 'replace-pick-item');
                    item.type = 'button';
                    item.setAttribute('role', 'radio');
                    item.setAttribute('aria-checked', 'false');
                    item.setAttribute('data-pick-id', String(pick.id));

                    var info = el('div', 'replace-pick-info');
                    info.appendChild(el('span', 'replace-pick-name', pick.name));
                    info.appendChild(el('span', 'replace-pick-party', pick.party || 'Independent'));

                    var radio = el('span', 'replace-pick-radio');
                    radio.setAttribute('aria-hidden', 'true');

                    item.appendChild(info);
                    item.appendChild(radio);
                    item.addEventListener('click', function () {
                        if (!replaceState.submitting) selectReplacePick(pick.id);
                    });
                    replaceModalList.appendChild(item);
                });

                // Auto-select when there is only 1 slot (President / Vice President)
                if (replaceState.existingPicks.length === 1) {
                    selectReplacePick(replaceState.existingPicks[0].id);
                }
            }
        }

        if (replaceModalError) {
            replaceModalError.hidden = true;
            replaceModalError.textContent = '';
        }
        if (replaceModalConfirm) {
            replaceModalConfirm.textContent = 'Replace Pick';
            replaceModalConfirm.disabled = !replaceState.selectedRemoveId;
        }
        if (replaceModalCancel) replaceModalCancel.disabled = false;
        if (replaceModalClose) replaceModalClose.disabled = false;

        replaceModal.hidden = false;

        var firstFocusable = replaceModalList && replaceModalList.querySelector('.replace-pick-item');
        if (firstFocusable) firstFocusable.focus();
        else if (replaceModalClose) replaceModalClose.focus();
    }

    function closeReplaceModal() {
        if (!replaceModal || replaceState.submitting) return;
        replaceState.open = false;
        replaceState.incoming = null;
        replaceState.existingPicks = [];
        replaceState.selectedRemoveId = null;
        replaceModal.hidden = true;
        resetCard();

        if (replaceState.lastFocused && typeof replaceState.lastFocused.focus === 'function') {
            replaceState.lastFocused.focus();
        }
    }

    async function confirmReplace() {
        if (!replaceState.open || replaceState.submitting || !replaceState.incoming || !replaceState.selectedRemoveId) return;

        replaceState.submitting = true;
        if (replaceModalConfirm) {
            replaceModalConfirm.disabled = true;
            replaceModalConfirm.textContent = 'Replacing…';
        }
        if (replaceModalCancel) replaceModalCancel.disabled = true;
        if (replaceModalClose) replaceModalClose.disabled = true;
        if (replaceModalError) replaceModalError.hidden = true;

        var incomingCand = replaceState.incoming;
        var removeId = replaceState.selectedRemoveId;
        var removedPick = replaceState.existingPicks.find(function (p) { return String(p.id) === String(removeId); });

        try {
            var result = await Source.replace(incomingCand.id, removeId);
            syncMetaFromResponse(result);

            replaceState.submitting = false;
            if (replaceModalCancel) replaceModalCancel.disabled = false;
            if (replaceModalClose) replaceModalClose.disabled = false;
            closeReplaceModal();

            state.busy = true;
            var card = document.getElementById('activeSwipeCard');
            if (card && state.candidates[0] && state.candidates[0].id === incomingCand.id) {
                card.classList.add('flying');
                card.querySelector('.swipe-stamp.match').style.opacity = '1';
                card.style.transform = 'translateX(420px) rotate(18deg)';
                await sleep(FLY_MS);
            }

            state.allCandidates = state.allCandidates.filter(function (c) { return c.id !== incomingCand.id; });
            state.passedList = state.passedList.filter(function (c) { return c.id !== incomingCand.id; });

            applyFilters();
            toast('Replaced ' + (removedPick ? removedPick.name : 'previous pick') + ' with ' + incomingCand.name);
            renderDeck();
        } catch (err) {
            replaceState.submitting = false;
            if (replaceModalConfirm) {
                replaceModalConfirm.disabled = false;
                replaceModalConfirm.textContent = 'Replace Pick';
            }
            if (replaceModalCancel) replaceModalCancel.disabled = false;
            if (replaceModalClose) replaceModalClose.disabled = false;

            if (replaceModalError) {
                replaceModalError.textContent = (err && err.body && err.body.message) || 'Could not swap candidates. Please try again.';
                replaceModalError.hidden = false;
            }
            console.error(err);
        } finally {
            state.busy = false;
        }
    }

    if (replaceModalClose) replaceModalClose.addEventListener('click', closeReplaceModal);
    if (replaceModalCancel) replaceModalCancel.addEventListener('click', closeReplaceModal);
    if (replaceModalConfirm) replaceModalConfirm.addEventListener('click', confirmReplace);
    if (replaceModal) {
        replaceModal.addEventListener('click', function (e) {
            if (e.target === replaceModal) closeReplaceModal();
        });
    }

    /* ---------------- decisions, undo & passed re-match (#26) ---------------- */
    async function decide(decision) {
        if (state.busy || replaceState.open || !state.candidates.length) return;
        state.busy = true;
        var cand = state.candidates[0];

        try {
            var result = await Source.decide(cand.id, decision);   // server first, then animate
            syncMetaFromResponse(result);

            var card = document.getElementById('activeSwipeCard');
            if (card) {
                card.classList.add('flying');
                var isMatch = decision === 'Match';
                card.querySelector('.swipe-stamp.' + (isMatch ? 'match' : 'pass')).style.opacity = '1';
                card.style.transform = isMatch ? 'translateX(420px) rotate(18deg)' : 'translateX(-420px) rotate(-18deg)';
                await sleep(FLY_MS);
            }

            state.allCandidates = state.allCandidates.filter(function (c) { return c.id !== cand.id; });
            if (decision === 'Pass') {
                if (!state.passedList.some(function (c) { return c.id === cand.id; })) {
                    state.passedList.push(cand);
                }
            } else {
                state.passedList = state.passedList.filter(function (c) { return c.id !== cand.id; });
            }

            applyFilters();
            toast((decision === 'Match' ? 'Matched ' : 'Passed ') + cand.name);
            renderDeck();
        } catch (err) {
            resetCard();
            if (err && err.status === 409) {
                openReplaceModal(cand, err.body);
            } else {
                toast((err && err.body && err.body.message) || 'Something went wrong. Please try again.');
                console.error(err);
            }
        } finally {
            state.busy = false;
        }
    }

    async function undoLastDecision() {
        if (state.busy || replaceState.open || !state.canUndo) return;
        state.busy = true;
        if (undoBtn) undoBtn.disabled = true;

        try {
            var result = await Source.undo();
            syncMetaFromResponse(result);

            // Reload current deck & passed list so the undone candidate reappears at the top
            await load({ preserveToast: true });
            toast('Undid ' + (result.decision || 'decision') + ' for ' + (result.candidateName || 'candidate'));
        } catch (err) {
            toast((err && err.body && err.body.message) || 'Could not undo last decision.');
            console.error(err);
        } finally {
            state.busy = false;
            if (undoBtn) undoBtn.disabled = !state.canUndo;
        }
    }

    async function rematchPassedCandidate(cand) {
        if (state.busy || replaceState.open || !cand) return;
        state.busy = true;

        try {
            var result = await Source.decide(cand.id, 'Match');
            syncMetaFromResponse(result);

            state.passedList = state.passedList.filter(function (c) { return c.id !== cand.id; });
            state.allCandidates = state.allCandidates.filter(function (c) { return c.id !== cand.id; });

            applyFilters();
            renderDeck();
            toast('Re-matched ' + cand.name + ' to your ballot');
        } catch (err) {
            if (err && err.status === 409) {
                closePopovers();
                openReplaceModal(cand, err.body);
            } else {
                toast((err && err.body && err.body.message) || 'Could not re-match candidate.');
                console.error(err);
            }
        } finally {
            state.busy = false;
        }
    }

    function openProfile() {
        var cand = state.candidates[0];
        if (!cand || replaceState.open) return;
        if (typeof window.openCandidateProfile === 'function') {
            window.openCandidateProfile(cand.id, {
                mode: 'deck',
                candidate: cand,
                onPass: function () { decide('Pass'); },
                onMatch: function () { decide('Match'); }
            });
        } else {
            toast('Profile modal is unavailable.');
        }
    }

    /* ---------------- load ---------------- */
    async function load() {
        try {
            var data = await Source.getDeck(state.pos);
            state.allCandidates = data.candidates || [];
            syncMetaFromResponse(data);

            populatePartyOptions();
            applyFilters();
            renderDeck();
            await refreshPassedList();
        } catch (err) {
            console.error(err);
            stage.innerHTML = '';
            var e = el('div', 'deck-empty'); e.appendChild(el('strong', null, 'Could not load the deck.'));
            stage.appendChild(e);
        }
    }

    /* ---------------- popovers & outside-click handling ---------------- */
    function closePopovers() {
        if (filterPopover && filterBtn) {
            filterPopover.hidden = true;
            filterBtn.setAttribute('aria-expanded', 'false');
        }
        if (passedPopover && passedBtn) {
            passedPopover.hidden = true;
            passedBtn.setAttribute('aria-expanded', 'false');
        }
    }

    if (filterBtn && filterPopover) {
        filterBtn.addEventListener('click', function (e) {
            e.stopPropagation();
            var open = filterPopover.hidden;
            closePopovers();
            filterPopover.hidden = !open;
            filterBtn.setAttribute('aria-expanded', String(open));
        });
        filterPopover.addEventListener('click', function (e) { e.stopPropagation(); });
    }

    if (passedBtn && passedPopover) {
        passedBtn.addEventListener('click', function (e) {
            e.stopPropagation();
            var open = passedPopover.hidden;
            closePopovers();
            passedPopover.hidden = !open;
            passedBtn.setAttribute('aria-expanded', String(open));
            if (open) refreshPassedList();
        });
        passedPopover.addEventListener('click', function (e) { e.stopPropagation(); });
    }

    if (partySelect) {
        partySelect.addEventListener('change', function () {
            state.partyFilter = partySelect.value;
            applyFilters();
            renderDeck();
        });
    }

    if (verifiedOnlyCb) {
        verifiedOnlyCb.addEventListener('change', function () {
            state.verifiedOnly = verifiedOnlyCb.checked;
            applyFilters();
            renderDeck();
        });
    }

    if (filterReset) {
        filterReset.addEventListener('click', function () {
            state.partyFilter = '';
            state.verifiedOnly = false;
            if (partySelect) partySelect.value = '';
            if (verifiedOnlyCb) verifiedOnlyCb.checked = false;
            applyFilters();
            renderDeck();
        });
    }

    document.addEventListener('click', closePopovers);

    /* ---------------- wiring ---------------- */
    if (undoBtn) undoBtn.addEventListener('click', undoLastDecision);
    passBtn.addEventListener('click', function () { decide('Pass'); });
    matchBtn.addEventListener('click', function () { decide('Match'); });
    profBtn.addEventListener('click', openProfile);

    root.querySelectorAll('.pos-pill').forEach(function (pill) {
        pill.addEventListener('click', function () {
            if (state.busy || replaceState.open) return;
            state.pos = pill.getAttribute('data-pos') || '';
            root.querySelectorAll('.pos-pill').forEach(function (p) { p.classList.toggle('active', p === pill); });
            closePopovers();
            load();
        });
    });

    document.addEventListener('keydown', function (e) {
        if (replaceState.open) {
            if (e.key === 'Escape') { e.preventDefault(); closeReplaceModal(); }
            return;
        }
        var tag = (e.target && e.target.tagName) || '';
        if (tag === 'INPUT' || tag === 'TEXTAREA' || tag === 'SELECT') return;
        if (e.ctrlKey || e.metaKey || e.altKey) return;
        if (e.key === 'Escape') { closePopovers(); return; }
        if (e.key === 'ArrowLeft') { e.preventDefault(); decide('Pass'); }
        else if (e.key === 'ArrowRight') { e.preventDefault(); decide('Match'); }
        else if (e.key === 'z' || e.key === 'Z') { e.preventDefault(); undoLastDecision(); }
        else if (e.key === 'i' || e.key === 'I') { e.preventDefault(); openProfile(); }
    });

    load();
})();