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
    function integrityMeta(value) {
        const map = {
            ReviewedNoCaseFound: { label: "Reviewed · No case found", tone: "verified" },
            DismissedOrAcquitted: { label: "Dismissed / Acquitted", tone: "caution" },
            NotYetReviewed: { label: "Not yet reviewed", tone: "neutral" },
            Unverified: { label: "Pending verification", tone: "neutral" }
        };
        if (map[value]) return map[value];

        const raw = String(value || "").trim();
        const lower = raw.toLowerCase();
        if (!raw) return { label: "Pending verification", tone: "neutral" };
        if ((lower.includes("verified") || lower.includes("no case")) && !lower.includes("not") && !lower.includes("unverified")) {
            return { label: raw, tone: "verified" };
        }
        if (lower.includes("dismissed") || lower.includes("acquitted")) {
            return { label: raw, tone: "caution" };
        }
        return { label: raw, tone: "neutral" };
    }

    function positionLabel(value) {
        const labels = {
            President: "President",
            VicePresident: "Vice President",
            Senator: "Senator"
        };
        return labels[value] ?? value ?? "Candidate";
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
        if (/^data:image\/(jpeg|jpg|png|webp|gif);base64,/i.test(value)) return value;
        try {
            const url = new URL(value, window.location.origin);
            return url.protocol === "http:" || url.protocol === "https:" ? url.href : null;
        } catch {
            return null;
        }
    }

    function resolveCandidatePhotoUrl(profile) {
        const directUrl =
            profile?.photoUrl ??
            profile?.PhotoUrl ??
            profile?.imageUrl ??
            profile?.ImageUrl ??
            profile?.avatarUrl ??
            profile?.AvatarUrl;
        const safeDirect = safeWebUrl(directUrl);
        if (safeDirect) return safeDirect;

        if (profile?.id !== undefined && profile?.id !== null) {
            const matchingButton = document.querySelector(`[data-profile-id="${CSS.escape(String(profile.id))}"]`);
            const cardImg = matchingButton?.closest("[data-candidate-card]")?.querySelector("img");
            const safeCardSrc = safeWebUrl(cardImg?.currentSrc || cardImg?.getAttribute("src"));
            if (safeCardSrc) return safeCardSrc;
        }

        return null;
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

    // Global Candidate Profile Dossier Modal (shared across Discover & Swipe Deck)
    const profileModalElement = document.getElementById("candidateProfileModal");
    const profileModalContent = document.getElementById("profileModalContent");
    const profileModalTitle = document.getElementById("profileModalTitle");
    const profileModalFooter = document.getElementById("profileModalFooter");
    const profileModal = profileModalElement && window.bootstrap
        ? bootstrap.Modal.getOrCreateInstance(profileModalElement, { keyboard: true, focus: true })
        : null;

    function renderModalFooter(options = {}) {
        if (!profileModalFooter) return;
        profileModalFooter.replaceChildren();

        if (options.mode === "deck") {
            const passBtn = document.createElement("button");
            passBtn.type = "button";
            passBtn.className = "btn btn-outline-secondary";
            passBtn.textContent = "Pass";
            passBtn.addEventListener("click", () => {
                profileModal?.hide();
                if (typeof options.onPass === "function") options.onPass();
            });

            const matchBtn = document.createElement("button");
            matchBtn.type = "button";
            matchBtn.className = "btn btn-primary";
            matchBtn.textContent = "Add to Ballot";
            matchBtn.addEventListener("click", () => {
                profileModal?.hide();
                if (typeof options.onMatch === "function") options.onMatch();
            });

            profileModalFooter.append(passBtn, matchBtn);
            return;
        }

        appendText(profileModalFooter, "span", "swipe-hint", "Swipe down to close");
        const closeBtn = document.createElement("button");
        closeBtn.type = "button";
        closeBtn.className = "btn btn-outline-primary";
        closeBtn.setAttribute("data-bs-dismiss", "modal");
        closeBtn.textContent = "Close";
        profileModalFooter.append(closeBtn);
    }

    function renderProfile(profile) {
        if (!profileModalTitle || !profileModalContent) return;

        profileModalTitle.textContent = profile.name || "Candidate dossier";
        profileModalContent.replaceChildren();

        // 1. Dossier Header
        const intro = document.createElement("div");
        intro.className = "profile-intro";

        const avatar = document.createElement("div");
        avatar.className = "profile-avatar candidate-avatar";
        avatar.setAttribute("aria-hidden", "true");
        const fallbackInitials = appendText(avatar, "span", "", initials(profile.name));
        const photoUrl = resolveCandidatePhotoUrl(profile);
        if (photoUrl) {
            const image = document.createElement("img");
            image.alt = `${profile.name || "Candidate"} portrait`;
            image.hidden = true;
            image.style.width = "100%";
            image.style.height = "100%";
            image.style.objectFit = "cover";
            image.style.display = "block";
            image.addEventListener("load", () => {
                image.hidden = false;
                fallbackInitials.hidden = true;
            }, { once: true });
            image.addEventListener("error", () => {
                image.hidden = true;
                fallbackInitials.hidden = false;
            }, { once: true });
            image.src = photoUrl;
            avatar.prepend(image);
        }

        const introCopy = document.createElement("div");
        introCopy.className = "min-w-0";
        const badgeRow = document.createElement("div");
        badgeRow.className = "d-flex flex-wrap align-items-center gap-2 mb-1";
        appendText(badgeRow, "span", "seat-pill", positionLabel(profile.position));
        appendText(badgeRow, "span", "party-pill", profile.party || "Independent");
        introCopy.append(badgeRow);
        appendText(introCopy, "h3", "profile-name", profile.name || "Candidate");

        intro.append(avatar, introCopy);
        profileModalContent.append(intro);

        // 2. Public Record & Integrity Banner
        const integrity = integrityMeta(profile.integrityStatus);
        const integritySection = document.createElement("section");
        integritySection.className = `profile-section profile-records tone-${integrity.tone}`;
        appendText(integritySection, "h3", "profile-section-title", "Public Record & Integrity Review");

        const statusRow = document.createElement("div");
        statusRow.className = "d-flex flex-wrap align-items-center justify-content-between gap-2";
        appendText(statusRow, "span", `record-status tone-${integrity.tone}`, integrity.label);
        appendLink(statusRow, profile.integritySourceUrl, "View official source ↗");
        integritySection.append(statusRow);

        if (profile.verifiedOn) {
            const date = new Date(profile.verifiedOn);
            if (!Number.isNaN(date.valueOf())) {
                appendText(
                    integritySection,
                    "p",
                    "muted-note mt-2 mb-0",
                    `Last verified ${new Intl.DateTimeFormat(undefined, { dateStyle: "medium" }).format(date)}`
                );
            }
        }
        profileModalContent.append(integritySection);

        // 3. Biography
        const bioSection = document.createElement("section");
        bioSection.className = "profile-section";
        appendText(bioSection, "h3", "profile-section-title", "Background & Biography");
        appendText(bioSection, "p", "profile-bio", profile.bio || "No biography has been added yet.");
        profileModalContent.append(bioSection);

        // 4. Advocacy & Platforms
        const platformSection = document.createElement("section");
        platformSection.className = "profile-section";
        appendText(platformSection, "h3", "profile-section-title", "Advocacy & Platform Priorities");
        const tags = document.createElement("div");
        tags.className = "profile-platforms";
        for (const platform of profile.platforms ?? []) {
            appendText(tags, "span", "platform-tag", platform);
        }
        if (!(profile.platforms?.length)) {
            appendText(tags, "p", "muted-note mb-0", "No advocacy topics listed yet.");
        }
        platformSection.append(tags);
        profileModalContent.append(platformSection);

        // 5. Verified Credentials (if present on payload)
        const credentials = profile.credentials ?? [];
        if (credentials.length > 0) {
            const credSection = document.createElement("section");
            credSection.className = "profile-section";
            appendText(credSection, "h3", "profile-section-title", "Verified Credentials");
            const credList = document.createElement("ul");
            credList.className = "credential-list";
            for (const cred of credentials) {
                const text = typeof cred === "string" ? cred : (cred.title || cred.description || "");
                if (!text) continue;
                const item = appendText(credList, "li", "credential-item", "");
                appendText(item, "span", "credential-title", text);
                const metadata = document.createElement("div");
                metadata.className = "credential-meta";
                appendLink(metadata, cred.sourceUrl, "View source ↗");
                if (cred.verifiedOn) {
                    const date = new Date(cred.verifiedOn);
                    if (!Number.isNaN(date.valueOf())) {
                        appendText(metadata, "span", "muted-note", `Verified ${new Intl.DateTimeFormat(undefined, { dateStyle: "medium" }).format(date)}`);
                    }
                }
                item.append(metadata);
            }
            credSection.append(credList);
            profileModalContent.append(credSection);
        }

        // 6. Campaign Promises & Accountability
        const promiseSection = document.createElement("section");
        promiseSection.className = "profile-section";
        appendText(promiseSection, "h3", "profile-section-title", "Campaign Promises & Track Record");
        const promises = profile.promises ?? [];
        if (promises.length === 0) {
            appendText(promiseSection, "p", "muted-note mb-0", "No campaign promises have been recorded yet.");
        } else {
            const list = document.createElement("ul");
            list.className = "promise-list";
            for (const promise of promises) {
                const item = document.createElement("li");
                const topRow = document.createElement("div");
                topRow.className = "d-flex flex-wrap align-items-center justify-content-between gap-2 mb-1";
                const rawStatus = (promise.status || "Pending").replace(/([a-z])([A-Z])/g, "$1 $2");
                appendText(topRow, "span", "promise-status-pill", rawStatus);
                appendLink(topRow, promise.sourceUrl, "Campaign source ↗");
                appendLink(topRow, promise.evidenceUrl, "Evidence ↗");
                item.append(topRow);
                appendText(item, "p", "promise-description mb-0", promise.description || "Promise details unavailable.");
                if (promise.statusDate) {
                    const date = new Date(promise.statusDate);
                    if (!Number.isNaN(date.valueOf())) {
                        appendText(item, "p", "muted-note promise-date mb-0", `Status updated ${new Intl.DateTimeFormat(undefined, { dateStyle: "medium" }).format(date)}`);
                    }
                }
                list.append(item);
            }
            promiseSection.append(list);
        }
        profileModalContent.append(promiseSection);
    }

    async function openCandidateProfile(candidateId, triggerOrOptions = null) {
        if (!profileModal || !profileModalContent || !profileModalTitle) return;

        const isElement = triggerOrOptions instanceof Element;
        const options = !isElement && triggerOrOptions && typeof triggerOrOptions === "object"
            ? triggerOrOptions
            : {};
        const trigger = isElement ? triggerOrOptions : options.trigger ?? null;

        renderModalFooter(options);
        profileModalTitle.textContent = options.candidate?.name || "Loading candidate…";
        profileModalContent.replaceChildren();
        appendText(profileModalContent, "p", "discovery-state", "Loading verified dossier…");
        profileModal.show(trigger);

        try {
            const response = await fetch(`/api/candidates/${encodeURIComponent(candidateId)}`, {
                headers: { "Accept": "application/json" }
            });
            if (!response.ok) throw new Error("Profile unavailable");
            renderProfile(await response.json());
        } catch {
            if (options.candidate) {
                renderProfile(options.candidate);
                return;
            }
            profileModalContent.replaceChildren();
            appendText(profileModalContent, "p", "discovery-state discovery-error", "This candidate dossier is unavailable right now.");
        }
    }

    // Expose globally so Swipe Deck (deck.js) and any view can open the modal
    window.openCandidateProfile = openCandidateProfile;

    // Delegated click handler for any [data-profile-id] trigger across the site
    document.addEventListener("click", (event) => {
        if (!(event.target instanceof Element)) return;
        const profileButton = event.target.closest("[data-profile-id]");
        if (!profileButton) return;
        const id = profileButton.dataset.profileId;
        if (id) openCandidateProfile(id, profileButton);
    });

    document.addEventListener("click", async (event) => {
        if (!(event.target instanceof Element)) return;
        const button = event.target.closest("[data-add-to-ballot]");
        if (!button || button.disabled) return;

        if (document.body.dataset.authenticated !== "true") {
            const loginUrl = new URL(document.body.dataset.loginUrl || "/Account/Login", window.location.origin);
            loginUrl.searchParams.set("returnUrl", window.location.pathname + window.location.search + window.location.hash);
            window.location.assign(loginUrl.toString());
            return;
        }

        const card = button.closest("[data-candidate-card]");
        const candidateId = Number(card?.querySelector("[data-profile-id]")?.dataset.profileId);
        const message = card?.querySelector("[data-action-message]");
        if (!candidateId || !window.Api) return;

        button.disabled = true;
        button.textContent = "Adding…";
        if (message) message.hidden = true;
        try {
            await window.Api.decide(candidateId, "Match");
            button.textContent = "✓ In ballot";
            button.classList.replace("btn-primary", "btn-success");
            const ballotStatus = card.querySelector("[data-ballot-status]");
            if (ballotStatus) ballotStatus.hidden = false;
        } catch (error) {
            button.disabled = false;
            button.textContent = "Add to ballot";
            if (message) {
                const reason = error?.body?.message || error?.message || "Could not add this candidate right now.";
                message.textContent = `${reason} You can manage full ballot slots in the Swipe Deck.`;
                message.hidden = false;
            }
        }
    });

    // Mobile swipe-down-to-close on modal header
    const swipeHandle = profileModalElement?.querySelector("[data-modal-swipe-handle]");
    if (swipeHandle && profileModal) {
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
    }

    // Discover Page Controller
    const page = document.querySelector("[data-candidate-discovery]");
    if (!page) return;

    const results = document.getElementById("candidateResults");
    const countLabel = document.getElementById("candidateCount");
    const searchInput = document.getElementById("candidateSearch");
    const sortSelect = document.getElementById("candidateSort");
    const platformFilters = document.getElementById("platformFilters");
    const cardTemplate = document.getElementById("candidateCardTemplate");
    const seatTabs = [...page.querySelectorAll("[data-seat-tab]")];

    let searchTimer;
    let activeListRequest = 0;

    function syncSeatTabs(activeSeat) {
        for (const tab of seatTabs) {
            const isMatch = tab.dataset.seatTab === activeSeat;
            tab.classList.toggle("is-active", isMatch);
            tab.setAttribute("aria-pressed", isMatch ? "true" : "false");
        }
    }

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

    function renderCard(candidate) {
        const fragment = cardTemplate.content.cloneNode(true);
        const card = fragment.querySelector("[data-candidate-card]");
        const photo = card.querySelector("[data-photo]");
        const name = candidate.name ?? "Candidate";

        card.querySelector("[data-position]").textContent = positionLabel(candidate.position);
        card.querySelector("[data-name]").textContent = name;
        card.querySelector("[data-party]").textContent = candidate.party || "Independent";
        card.querySelector("[data-bio]").textContent = candidate.bio || "Candidate biography will be added soon.";
        card.querySelector("[data-initials]").textContent = initials(name);
        const credentialCount = card.querySelector("[data-credential-count]");
        if (Number(candidate.verifiedCredentialCount) > 0) {
            credentialCount.textContent = `${candidate.verifiedCredentialCount} verified ${candidate.verifiedCredentialCount === 1 ? "credential" : "credentials"}`;
            credentialCount.hidden = false;
        }

        const integrity = integrityMeta(candidate.integrityStatus ?? candidate.integrityShort);
        const integrityBadge = card.querySelector("[data-integrity]");
        if (integrityBadge) {
            integrityBadge.textContent = integrity.label;
            integrityBadge.classList.add(`tone-${integrity.tone}`);
        }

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
        const platforms = candidate.platforms ?? [];
        const visiblePlatforms = platforms.slice(0, 4);
        for (const platform of visiblePlatforms) {
            const tag = document.createElement("span");
            tag.className = "platform-tag";
            tag.textContent = platform;
            platformContainer.append(tag);
        }
        if (platforms.length > 4) {
            const more = document.createElement("span");
            more.className = "platform-tag platform-tag-more";
            more.textContent = `+${platforms.length - 4}`;
            platformContainer.append(more);
        }
        if (platforms.length === 0) {
            const emptyTag = document.createElement("span");
            emptyTag.className = "muted-note";
            emptyTag.textContent = "No advocacy tags listed";
            platformContainer.append(emptyTag);
        }

        const profileButton = card.querySelector("[data-profile-id]");
        profileButton.dataset.profileId = String(candidate.id);
        profileButton.setAttribute("aria-label", `View dossier for ${name}`);
        const ballotStatus = card.querySelector("[data-ballot-status]");
        if (ballotStatus) ballotStatus.hidden = !candidate.isInBallot;
        const addButton = card.querySelector("[data-add-to-ballot]");
        if (addButton && candidate.isInBallot) {
            addButton.textContent = "✓ In ballot";
            addButton.disabled = true;
            addButton.classList.replace("btn-primary", "btn-success");
        }
        return fragment;
    }

    function renderCandidates(candidates) {
        results.replaceChildren();
        if (!candidates.length) {
            const empty = document.createElement("div");
            empty.className = "col-12";
            empty.innerHTML = '<div class="discovery-state"><strong>No candidates match your filters.</strong><br />Try clearing a topic or selecting another seat.</div>';
            results.append(empty);
            return;
        }

        const sorted = [...candidates].sort((a, b) => {
            const byName = (a.name ?? "").localeCompare(b.name ?? "", undefined, { sensitivity: "base" });
            if (sortSelect.value === "platform") {
                return Number(b.platformMatchCount ?? 0) - Number(a.platformMatchCount ?? 0) || byName;
            }
            return sortSelect.value === "name_desc" ? -byName : byName;
        });

        const fragment = document.createDocumentFragment();
        for (const candidate of sorted) fragment.append(renderCard(candidate));
        results.append(fragment);
    }

    async function loadCandidates() {
        const requestId = ++activeListRequest;
        const activeSeat = seatTabs.find(tab => tab.classList.contains("is-active"))?.dataset.seatTab ?? "All";
        const params = new URLSearchParams({
            position: activeSeat,
            includePassed: "true",
            includePicked: "true",
            search: searchInput.value.trim(),
            sortBy: sortSelect.value === "platform" ? "platform" : "name"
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

    for (const tab of seatTabs) {
        tab.addEventListener("click", () => {
            syncSeatTabs(tab.dataset.seatTab);
            loadCandidates();
        });
    }

    searchInput.addEventListener("input", () => {
        window.clearTimeout(searchTimer);
        searchTimer = window.setTimeout(loadCandidates, 180);
    });
    sortSelect.addEventListener("change", loadCandidates);

    loadCandidates();
})();