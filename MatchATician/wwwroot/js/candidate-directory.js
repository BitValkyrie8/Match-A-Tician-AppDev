/* candidate-directory.js — Candidates > Directory page.
   Fetches all candidates once from /api/deck (same call the old controller used),
   then filters / sorts in the browser like the ideal design.
   Relies on site.js for: the profile modal ([data-profile-id]) and Add-to-ballot ([data-add-to-ballot]). */
(() => {
    "use strict";

    const page = document.querySelector("[data-candidate-directory]");
    if (!page) return;

    const resultsEl = page.querySelector("#dirResults");
    const headingCountEl = page.querySelector("#dirHeadingCount");
    const searchEl = page.querySelector("#dirSearch");
    const sortEl = page.querySelector("#dirSort");
    const tagsEl = page.querySelector("#dirTags");
    const noCasesEl = page.querySelector("#dirNoCases");
    const resetEl = page.querySelector("#dirReset");
    const tipBtn = page.querySelector("#dirTipBtn");
    const tipNote = page.querySelector("#dirTipNote");
    const seatTabs = [...page.querySelectorAll("[data-seat-tab]")];

    const VISIBLE_TAGS = 8;   // chips shown before "More tags…"
    const CARD_TAGS = 3;      // chips shown on a card before "+N"
    const POSITION_ORDER = { president: 0, vicepresident: 1, senator: 2 };

    const state = {
        all: [],
        allTags: [],
        seat: "",
        search: "",
        sort: "name",
        tags: new Set(),
        noCases: false,
        showAllTags: false
    };
    let searchTimer;

    /* ---------- helpers ---------- */
    const norm = value => String(value ?? "").replace(/\s+/g, "").toLowerCase();

    function h(tag, className, text) {
        const node = document.createElement(tag);
        if (className) node.className = className;
        if (text !== undefined && text !== null) node.textContent = text;
        return node;
    }

    function positionLabel(value) {
        return norm(value) === "vicepresident" ? "Vice President" : (value || "Candidate");
    }

    function initials(name) {
        return String(name || "?").trim().split(/\s+/).slice(0, 2)
            .map(part => part.charAt(0)).join("").toLocaleUpperCase() || "?";
    }

    function safeUrl(value) {
        if (!value) return null;
        if (/^data:image\/(jpeg|jpg|png|webp|gif);base64,/i.test(value)) return value;
        try {
            const url = new URL(value, window.location.origin);
            return url.protocol === "http:" || url.protocol === "https:" ? url.href : null;
        } catch { return null; }
    }

    function integrity(raw) {
        const key = norm(raw);
        if (key === "reviewednocasefound") return { label: "No recorded cases in verified sources", tone: "success", noCases: true };
        if (key === "dismissedoracquitted") return { label: "Dismissed or acquitted in official records", tone: "warning", noCases: false };
        if (!key || ["notyetreviewed", "unverified", "pendingverification"].includes(key)) {
            return { label: "Not yet reviewed", tone: "neutral", noCases: false };
        }
        const lower = String(raw).toLowerCase();
        if ((lower.includes("no case") || lower.includes("no recorded")) && !lower.includes("not")) {
            return { label: "No recorded cases in verified sources", tone: "success", noCases: true };
        }
        if (lower.includes("dismissed") || lower.includes("acquitted")) {
            return { label: String(raw), tone: "warning", noCases: false };
        }
        return { label: String(raw), tone: "neutral", noCases: false };
    }

    const integrityOf = c => integrity(c.integrityStatus ?? c.integrityShort);

    function hasFilters() {
        return Boolean(state.seat || state.search.trim() || state.noCases || state.tags.size);
    }

    /* ---------- filtering & sorting ---------- */
    function visibleCandidates() {
        const q = state.search.trim().toLowerCase();
        const list = state.all.filter(c => {
            if (state.seat && norm(c.position) !== norm(state.seat)) return false;
            if (q && !(c.name ?? "").toLowerCase().includes(q) && !(c.party || "Independent").toLowerCase().includes(q)) return false;
            if (state.noCases && !integrityOf(c).noCases) return false;
            if (state.tags.size && ![...state.tags].every(tag => (c.platforms ?? []).includes(tag))) return false;
            return true;
        });

        const byName = (a, b) => (a.name ?? "").localeCompare(b.name ?? "", undefined, { sensitivity: "base" });
        return list.sort((a, b) => {
            if (state.sort === "name_desc") return byName(b, a);
            if (state.sort === "party") return (a.party || "Independent").localeCompare(b.party || "Independent") || byName(a, b);
            if (state.sort === "position") {
                return (POSITION_ORDER[norm(a.position)] ?? 9) - (POSITION_ORDER[norm(b.position)] ?? 9) || byName(a, b);
            }
            return byName(a, b);
        });
    }

    /* ---------- rendering ---------- */
    function renderTags() {
        const all = state.allTags;
        const first = all.slice(0, VISIBLE_TAGS);
        const extraSelected = [...state.tags].filter(t => all.includes(t) && !first.includes(t))
            .sort((a, b) => a.localeCompare(b));
        const shown = state.showAllTags ? all : first.concat(extraSelected);

        tagsEl.replaceChildren();
        for (const tag of shown) {
            const selected = state.tags.has(tag);
            const chip = h("button", "dir-chip" + (selected ? " is-selected" : ""), tag);
            chip.type = "button";
            chip.dataset.tag = tag;
            chip.setAttribute("aria-pressed", String(selected));
            tagsEl.append(chip);
        }
        if (all.length > VISIBLE_TAGS) {
            const more = h("button", "dir-more-btn", state.showAllTags ? "Fewer tags" : "More tags…");
            more.type = "button";
            more.setAttribute("data-toggle-tags", "");
            tagsEl.append(more);
        }
        if (!all.length) tagsEl.append(h("span", "dir-muted", "No advocacy tags available."));
    }

    function buildCard(c) {
        const name = c.name ?? "Candidate";
        const info = integrityOf(c);
        const platforms = c.platforms ?? [];

        const card = h("article", "dir-card");
        card.setAttribute("data-candidate-card", "");

        const head = h("div", "dir-card-head");
        const avatar = h("span", "dir-avatar");
        avatar.setAttribute("aria-hidden", "true");
        avatar.append(h("span", null, initials(name)));
        const photoUrl = safeUrl(c.photoUrl);
        if (photoUrl) {
            const img = document.createElement("img");
            img.alt = `${name} profile photo`;
            img.hidden = true;
            img.addEventListener("load", () => {
                img.hidden = false;
            }, { once: true });
            img.addEventListener("error", () => {
                console.warn("Failed to load candidate photo:", photoUrl);
                img.hidden = true;
            }, { once: true });
            img.src = photoUrl;
            avatar.prepend(img);
        }
        const heading = h("div", "dir-card-heading");
        heading.append(h("h2", "dir-card-name", name));
        const meta = h("div", "dir-card-meta");
        meta.append(h("span", "dir-badge", positionLabel(c.position)), h("span", "dir-party", c.party || "Independent"));
        heading.append(meta);
        head.append(avatar, heading);

        const banner = h("div", `dir-integrity tone-${info.tone}`, info.label);

        const bio = h("p", "dir-bio", c.bio || "Candidate biography will be added soon.");

        const chips = h("div", "dir-card-tags");
        for (const tag of platforms.slice(0, CARD_TAGS)) chips.append(h("span", "dir-chip is-static", tag));
        if (platforms.length > CARD_TAGS) chips.append(h("span", "dir-chip is-static", `+${platforms.length - CARD_TAGS}`));

        const foot = h("div", "dir-card-foot");
        const profileBtn = h("button", "dir-btn dir-btn-outline", "View Profile");
        profileBtn.type = "button";
        profileBtn.dataset.profileId = String(c.id);
        profileBtn.setAttribute("aria-label", `View profile for ${name}`);

        const addBtn = h("button", "dir-btn dir-btn-primary", c.isInBallot ? "✓ In Ballot" : "+ Add to Ballot");
        addBtn.type = "button";
        addBtn.setAttribute("data-add-to-ballot", "");
        if (c.isInBallot) addBtn.disabled = true;

        const status = h("span", "dir-status", "In your sample ballot");
        status.setAttribute("data-ballot-status", "");
        status.hidden = true;

        const message = h("p", "dir-message", "");
        message.setAttribute("data-action-message", "");
        message.setAttribute("role", "status");
        message.hidden = true;

        foot.append(profileBtn, addBtn, status, message);
        card.append(head, banner, bio, chips, foot);
        return card;
    }

    function render() {
        const list = visibleCandidates();
        headingCountEl.textContent = `(${list.length})`;
        resetEl.hidden = !hasFilters();
        renderTags();

        resultsEl.replaceChildren();
        if (!list.length) {
            const empty = h("div", "dir-empty");
            empty.append(h("strong", null, "No candidates match your active filters"));
            empty.append(h("span", null, "Try clearing a tag or searching another candidate name."));
            const btn = h("button", "dir-btn dir-btn-primary", "Reset All Filters");
            btn.type = "button";
            btn.setAttribute("data-reset-all", "");
            empty.append(btn);
            resultsEl.append(empty);
        } else {
            const fragment = document.createDocumentFragment();
            for (const c of list) fragment.append(buildCard(c));
            resultsEl.append(fragment);
        }
        resultsEl.setAttribute("aria-busy", "false");
    }

    function syncSeatTabs() {
        for (const tab of seatTabs) {
            const active = tab.dataset.seatTab === state.seat;
            tab.classList.toggle("is-active", active);
            tab.setAttribute("aria-pressed", String(active));
        }
    }

    function resetAll() {
        state.seat = "";
        state.search = "";
        state.noCases = false;
        state.tags.clear();
        searchEl.value = "";
        noCasesEl.checked = false;
        syncSeatTabs();
        render();
    }

    /* ---------- data ---------- */
    async function load() {
        resultsEl.setAttribute("aria-busy", "true");
        const params = new URLSearchParams({
            position: "All",
            includePassed: "true",
            includePicked: "true",
            search: "",
            sortBy: "name"
        });
        try {
            const response = await fetch(`/api/deck?${params.toString()}`, { headers: { "Accept": "application/json" } });
            if (!response.ok) throw new Error("Candidate list could not be loaded.");
            const data = await response.json();
            state.all = data.candidates ?? [];
            state.allTags = [...new Set(state.all.flatMap(c => c.platforms ?? []))]
                .sort((a, b) => a.localeCompare(b));
            render();
        } catch {
            resultsEl.replaceChildren();
            const error = h("div", "dir-empty is-error", "Candidate information is unavailable right now. Please refresh to try again.");
            error.setAttribute("role", "alert");
            resultsEl.append(error);
            headingCountEl.textContent = "";
            resultsEl.setAttribute("aria-busy", "false");
        }
    }

    /* ---------- events ---------- */
    for (const tab of seatTabs) {
        tab.addEventListener("click", () => {
            state.seat = tab.dataset.seatTab ?? "";
            syncSeatTabs();
            render();
        });
    }

    searchEl.addEventListener("input", () => {
        window.clearTimeout(searchTimer);
        searchTimer = window.setTimeout(() => {
            state.search = searchEl.value;
            render();
        }, 120);
    });

    sortEl.addEventListener("change", () => {
        state.sort = sortEl.value;
        render();
    });

    noCasesEl.addEventListener("change", () => {
        state.noCases = noCasesEl.checked;
        render();
    });

    tagsEl.addEventListener("click", event => {
        const target = event.target instanceof Element ? event.target : null;
        if (!target) return;

        const toggle = target.closest("[data-toggle-tags]");
        if (toggle) {
            state.showAllTags = !state.showAllTags;
            renderTags();
            tagsEl.querySelector("[data-toggle-tags]")?.focus();
            return;
        }

        const chip = target.closest("[data-tag]");
        if (!chip) return;
        const tag = chip.dataset.tag;
        if (state.tags.has(tag)) state.tags.delete(tag); else state.tags.add(tag);
        render();
        [...tagsEl.querySelectorAll("[data-tag]")].find(b => b.dataset.tag === tag)?.focus();
    });

    resetEl.addEventListener("click", resetAll);
    resultsEl.addEventListener("click", event => {
        if (event.target instanceof Element && event.target.closest("[data-reset-all]")) resetAll();
    });

    tipBtn.addEventListener("click", () => {
        tipNote.hidden = !tipNote.hidden;
        tipBtn.setAttribute("aria-expanded", String(!tipNote.hidden));
    });

    load();
})();