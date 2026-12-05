document.addEventListener("click", (event) => {
    if (!(event.target instanceof Element)) return;

    const protectedAction = event.target.closest("[data-requires-auth='true']");
    if (!protectedAction || document.body.dataset.authenticated === "true") return;

    event.preventDefault();
    const returnUrl = `${window.location.pathname}${window.location.search}${window.location.hash}`;
    const loginUrl = new URL(document.body.dataset.loginUrl, window.location.origin);
    loginUrl.searchParams.set("returnUrl", returnUrl);
    window.location.assign(loginUrl);
});

(() => {
    const page = document.querySelector("[data-candidate-discovery]");
    if (!page) return;

    const results = document.getElementById("candidateResults");
    const countLabel = document.getElementById("candidateCount");
    const searchInput = document.getElementById("candidateSearch");
    const positionFilter = document.getElementById("positionFilter");
    const sortSelect = document.getElementById("candidateSort");
    const platformFilters = document.getElementById("platformFilters");
    const cardTemplate = document.getElementById("candidateCardTemplate");
    const profileModalElement = document.getElementById("candidateProfileModal");
    const profileModalContent = document.getElementById("profileModalContent");
    const profileModalTitle = document.getElementById("profileModalTitle");
    const profileModal = bootstrap.Modal.getOrCreateInstance(profileModalElement, {
        keyboard: true,
        focus: true
    });

    let searchTimer;
    let activeListRequest = 0;

    function selectedPlatforms() {
        return [...platformFilters.querySelectorAll("input[name='platforms']:checked")]
            .map(input => input.value);
    }

    function addPlatformOptions(candidates) {
        const known = new Set(
            [...platformFilters.querySelectorAll("input[name='platforms']")].map(input => input.value)
        );
        const names = new Set(candidates.flatMap(candidate => candidate.platforms ?? []));
        const sortedNames = [...names].sort((a, b) => a.localeCompare(b));

        platformFilters.querySelector("[data-platform-loading]")?.remove();
        for (const name of sortedNames) {
            if (known.has(name)) continue;

            const label = document.createElement("label");
            label.className = "platform-option";

            const input = document.createElement("input");
            input.className = "form-check-input";
            input.type = "checkbox";
            input.name = "platforms";
            input.value = name;
            input.addEventListener("change", loadCandidates);

            const text = document.createElement("span");
            text.textContent = name;
            label.append(input, text);
            platformFilters.append(label);
        }
    }

    function integrityLabel(value) {
        const labels = {
            ReviewedNoCaseFound: "Reviewed · no case found",
            DismissedOrAcquitted: "Dismissed or acquitted",
            NotYetReviewed: "Not yet reviewed",
            Unverified: "Not yet verified"
        };
        return labels[value] ?? value ?? "Not yet verified";
    }

    function initials(name) {
        return (name ?? "?")
            .trim()
            .split(/\s+/)
            .slice(0, 2)
            .map(part => part.charAt(0))
            .join("")
            .toLocaleUpperCase();
    }

    function safeWebUrl(value) {
        if (!value) return null;
        try {
            const url = new URL(value, window.location.origin);
            return url.protocol === "http:" || url.protocol === "https:" ? url.href : null;
        } catch {
            return null;
        }
    }

    function renderCard(candidate) {
        const fragment = cardTemplate.content.cloneNode(true);
        const card = fragment.querySelector("[data-candidate-card]");
        const photo = card.querySelector("[data-photo]");
        const name = candidate.name ?? "Candidate";

        card.querySelector("[data-position]").textContent = candidate.position ?? "Position not listed";
        card.querySelector("[data-name]").textContent = name;
        card.querySelector("[data-party]").textContent = candidate.party || "Independent";
        card.querySelector("[data-bio]").textContent = candidate.bio || "Candidate information will be added soon.";
        card.querySelector("[data-initials]").textContent = initials(name);

        const photoUrl = safeWebUrl(candidate.photoUrl);
        if (photoUrl) {
            photo.src = photoUrl;
            photo.alt = `Portrait of ${name}`;
            photo.hidden = false;
            photo.addEventListener("error", () => {
                photo.hidden = true;
            }, { once: true });
        }

        const platformContainer = card.querySelector("[data-platforms]");
        for (const platform of candidate.platforms ?? []) {
            const tag = document.createElement("span");
            tag.className = "platform-tag";
            tag.textContent = platform;
            platformContainer.append(tag);
        }
        if (!(candidate.platforms?.length)) {
            platformContainer.textContent = "No platforms listed";
        }

        const matchCount = card.querySelector("[data-match-count]");
        const activeInterests = selectedPlatforms();
        const matchLabel = activeInterests.length > 0 ? "platform match" : "platform area";
        const matchCountValue = Number(candidate.platformMatchCount ?? 0);
        matchCount.textContent = `${matchCountValue} ${matchLabel}${matchCountValue === 1 ? "" : "s"}`;

        const profileButton = card.querySelector("[data-profile-id]");
        profileButton.dataset.profileId = String(candidate.id);
        profileButton.setAttribute("aria-label", `View profile for ${name}`);
        return fragment;
    }

    function renderCandidates(candidates) {
        results.replaceChildren();
        if (!candidates.length) {
            const empty = document.createElement("div");
            empty.className = "col-12";
            empty.innerHTML = '<div class="discovery-state"><strong>No candidates found.</strong><br />Try another name or position.</div>';
            results.append(empty);
            return;
        }

        const fragment = document.createDocumentFragment();
        for (const candidate of candidates) fragment.append(renderCard(candidate));
        results.append(fragment);
    }

    async function loadCandidates() {
        const requestId = ++activeListRequest;
        const params = new URLSearchParams({
            position: positionFilter.value,
            includePassed: "true",
            search: searchInput.value.trim(),
            sortBy: sortSelect.value
        });
        for (const platform of selectedPlatforms()) params.append("platforms", platform);

        results.setAttribute("aria-busy", "true");
        countLabel.textContent = "Loading candidates…";

        try {
            const response = await fetch(`/api/deck?${params.toString()}`, {
                headers: { "Accept": "application/json" }
            });
            if (!response.ok) throw new Error("Candidate list could not be loaded.");
            const data = await response.json();
            if (requestId !== activeListRequest) return;

            const candidates = data.candidates ?? [];
            addPlatformOptions(candidates);
            renderCandidates(candidates);
            const resultCount = Number(data.resultCount ?? candidates.length);
            countLabel.textContent = `${resultCount} ${resultCount === 1 ? "candidate" : "candidates"}`;
        } catch {
            if (requestId !== activeListRequest) return;
            const error = document.createElement("div");
            error.className = "col-12";
            error.innerHTML = '<div class="discovery-state discovery-error" role="alert">Candidate information is unavailable right now. Please refresh to try again.</div>';
            results.replaceChildren(error);
            countLabel.textContent = "Unable to load candidates";
        } finally {
            if (requestId === activeListRequest) results.setAttribute("aria-busy", "false");
        }
    }

    function appendText(parent, tagName, className, text) {
        const element = document.createElement(tagName);
        if (className) element.className = className;
        element.textContent = text;
        parent.append(element);
        return element;
    }

    function appendLink(parent, value, label) {
        const href = safeWebUrl(value);
        if (!href) return;
        const link = document.createElement("a");
        link.className = "profile-source-link";
        link.href = href;
        link.target = "_blank";
        link.rel = "noopener noreferrer";
        link.textContent = label;
        parent.append(link);
    }

    function renderProfile(profile) {
        profileModalTitle.textContent = profile.name || "Candidate profile";
        profileModalContent.replaceChildren();

        const intro = document.createElement("div");
        intro.className = "profile-intro";
        const avatar = document.createElement("div");
        avatar.className = "profile-avatar candidate-avatar";
        avatar.setAttribute("aria-hidden", "true");
        appendText(avatar, "span", "", initials(profile.name));
        const photoUrl = safeWebUrl(profile.photoUrl);
        if (photoUrl) {
            const image = document.createElement("img");
            image.src = photoUrl;
            image.alt = "";
            image.addEventListener("error", () => image.remove(), { once: true });
            avatar.prepend(image);
        }
        const introCopy = document.createElement("div");
        appendText(introCopy, "p", "eyebrow mb-1", profile.position || "Candidate");
        appendText(introCopy, "h3", "profile-name", profile.name || "Candidate");
        appendText(introCopy, "p", "candidate-party mb-0", profile.party || "Independent");
        intro.append(avatar, introCopy);
        profileModalContent.append(intro);

        const bioSection = document.createElement("section");
        bioSection.className = "profile-section";
        appendText(bioSection, "h3", "profile-section-title", "About");
        appendText(bioSection, "p", "profile-bio", profile.bio || "No biography has been added yet.");
        profileModalContent.append(bioSection);

        const platformSection = document.createElement("section");
        platformSection.className = "profile-section";
        appendText(platformSection, "h3", "profile-section-title", "Platforms");
        const tags = document.createElement("div");
        tags.className = "profile-platforms";
        for (const platform of profile.platforms ?? []) appendText(tags, "span", "platform-tag", platform);
        if (!(profile.platforms?.length)) appendText(tags, "p", "muted-note", "No platforms listed.");
        platformSection.append(tags);
        profileModalContent.append(platformSection);

        const integritySection = document.createElement("section");
        integritySection.className = "profile-section profile-records";
        appendText(integritySection, "h3", "profile-section-title", "Public record review");
        appendText(integritySection, "p", "record-status", integrityLabel(profile.integrityStatus));
        if (profile.verifiedOn) {
            const date = new Date(profile.verifiedOn);
            if (!Number.isNaN(date.valueOf())) {
                appendText(integritySection, "p", "muted-note", `Last verified ${new Intl.DateTimeFormat(undefined, { dateStyle: "medium" }).format(date)}`);
            }
        }
        appendLink(integritySection, profile.integritySourceUrl, "View source");
        profileModalContent.append(integritySection);

        const promiseSection = document.createElement("section");
        promiseSection.className = "profile-section";
        appendText(promiseSection, "h3", "profile-section-title", "Campaign promises");
        const promises = profile.promises ?? [];
        if (promises.length === 0) {
            appendText(promiseSection, "p", "muted-note", "No campaign promises have been added yet.");
        } else {
            const list = document.createElement("ul");
            list.className = "promise-list";
            for (const promise of promises) {
                const item = document.createElement("li");
                appendText(item, "p", "promise-description", promise.description || "Promise details unavailable.");
                appendText(item, "span", "promise-status", (promise.status || "Pending").replace(/([a-z])([A-Z])/g, "$1 $2"));
                appendLink(item, promise.evidenceUrl, "Evidence");
                list.append(item);
            }
            promiseSection.append(list);
        }
        profileModalContent.append(promiseSection);
    }

    async function openProfile(candidateId, trigger) {
        profileModalTitle.textContent = "Loading candidate…";
        profileModalContent.replaceChildren();
        appendText(profileModalContent, "p", "discovery-state", "Loading profile details…");
        profileModal.show(trigger);

        try {
            const response = await fetch(`/api/candidates/${encodeURIComponent(candidateId)}`, {
                headers: { "Accept": "application/json" }
            });
            if (!response.ok) throw new Error("Profile unavailable");
            renderProfile(await response.json());
        } catch {
            profileModalContent.replaceChildren();
            appendText(profileModalContent, "p", "discovery-state discovery-error", "This candidate profile is unavailable right now.");
        }
    }

    searchInput.addEventListener("input", () => {
        window.clearTimeout(searchTimer);
        searchTimer = window.setTimeout(loadCandidates, 180);
    });
    positionFilter.addEventListener("change", loadCandidates);
    sortSelect.addEventListener("change", loadCandidates);
    results.addEventListener("click", event => {
        if (!(event.target instanceof Element)) return;
        const profileButton = event.target.closest("[data-profile-id]");
        if (profileButton) openProfile(profileButton.dataset.profileId, profileButton);
    });

    const swipeHandle = profileModalElement.querySelector("[data-modal-swipe-handle]");
    let touchStart = null;
    swipeHandle.addEventListener("touchstart", event => {
        if (event.touches.length !== 1) return;
        touchStart = { x: event.touches[0].clientX, y: event.touches[0].clientY };
    }, { passive: true });
    swipeHandle.addEventListener("touchend", event => {
        if (!touchStart || event.changedTouches.length !== 1) return;
        const deltaY = event.changedTouches[0].clientY - touchStart.y;
        const deltaX = Math.abs(event.changedTouches[0].clientX - touchStart.x);
        if (deltaY > 64 && deltaX < 72) profileModal.hide();
        touchStart = null;
    }, { passive: true });
    swipeHandle.addEventListener("touchcancel", () => { touchStart = null; }, { passive: true });

    loadCandidates();
})();
