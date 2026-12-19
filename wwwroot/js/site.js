// Please see documentation at https://learn.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.

// Soft-navigation for Discovery / Menu tabs: fetches the target page and swaps <main>
// without doing a full browser reload, while keeping the URL and Back/Forward buttons in sync.
(function () {
    const mainEl = document.getElementById("se-main-content");
    const tabs = Array.from(document.querySelectorAll("[data-se-soft-tab]"));
    if (!mainEl || tabs.length === 0) return;

    let activeController = null;

    function isBrowsePage() {
        return tabs.some((tab) => tab.classList.contains("is-active"));
    }

    function setActiveTabByUrl(urlString) {
        const path = new URL(urlString, window.location.origin).pathname.toLowerCase();
        const activeTabName = path.startsWith("/menuitems") ? "menu" : "discovery";

        tabs.forEach((tab) => {
            const isActive = tab.dataset.seSoftTab === activeTabName;
            tab.classList.toggle("is-active", isActive);
            if (isActive) {
                tab.setAttribute("aria-current", "page");
            } else {
                tab.removeAttribute("aria-current");
            }
        });
    }

    // Keep logged-out Log in / Sign up returnUrl pointing to the current soft-navigated page
    function updateAuthReturnUrls(urlString) {
        const target = new URL(urlString, window.location.origin);
        const returnPath = target.pathname + target.search;

        document.querySelectorAll(".se-btn-login, .se-btn-signup").forEach((link) => {
            const href = link.getAttribute("href");
            if (!href) return;
            const authUrl = new URL(href, window.location.origin);
            authUrl.searchParams.set("returnUrl", returnPath);
            link.setAttribute("href", authUrl.pathname + authUrl.search);
        });
    }

    async function loadTab(urlString, pushHistory) {
        if (activeController) {
            activeController.abort();
        }
        activeController = new AbortController();
        mainEl.classList.add("se-main-loading");

        try {
            const response = await fetch(urlString, {
                headers: { "X-Requested-With": "XMLHttpRequest" },
                signal: activeController.signal
            });

            if (!response.ok) {
                window.location.href = urlString;
                return;
            }

            const html = await response.text();
            const doc = new DOMParser().parseFromString(html, "text/html");
            const nextMain = doc.getElementById("se-main-content");

            if (!nextMain) {
                window.location.href = urlString;
                return;
            }

            mainEl.innerHTML = nextMain.innerHTML;
            if (doc.title) {
                document.title = doc.title;
            }

            const finalUrl = response.url || urlString;
            setActiveTabByUrl(finalUrl);
            updateAuthReturnUrls(finalUrl);

            if (pushHistory) {
                window.history.pushState({ seSoftNav: true }, "", finalUrl);
            }
        } catch (err) {
            if (err && err.name === "AbortError") return;
            // Fallback to normal navigation if fetch fails
            window.location.href = urlString;
        } finally {
            mainEl.classList.remove("se-main-loading");
        }
    }

    tabs.forEach((tab) => {
        tab.addEventListener("click", (event) => {
            // Allow middle-click, Ctrl/Cmd-click, and Shift-click to open in a new tab normally
            if (event.defaultPrevented || event.button !== 0 || event.metaKey || event.ctrlKey || event.shiftKey || event.altKey) {
                return;
            }

            // Only soft-swap when already on Discovery or Menu; other pages navigate normally
            if (!isBrowsePage()) {
                return;
            }

            event.preventDefault();
            if (tab.classList.contains("is-active") && window.location.href === tab.href) {
                return;
            }

            loadTab(tab.href, true);
        });
    });

    // Support browser Back / Forward buttons after soft tab switches
    window.addEventListener("popstate", () => {
        const path = window.location.pathname.toLowerCase();
        if (path === "/" || path === "/stalls" || path === "/stalls/index" || path === "/menuitems" || path === "/menuitems/index") {
            loadTab(window.location.href, false);
        } else {
            window.location.reload();
        }
    });
})();

// Cross-browser password visibility toggle (replaces Edge's auto-hiding ::-ms-reveal)
document.addEventListener("click", (event) => {
    const button = event.target instanceof Element ? event.target.closest("[data-se-password-toggle]") : null;
    if (!button) return;

    const input = button.parentElement?.querySelector("input");
    if (!(input instanceof HTMLInputElement)) return;

    const isHidden = input.type === "password";
    input.type = isHidden ? "text" : "password";
    const icon = button.querySelector("i");
    if (icon) {
        icon.classList.toggle("bi-eye", !isHidden);
        icon.classList.toggle("bi-eye-slash", isHidden);
    }
    button.setAttribute("aria-label", isHidden ? "Hide password" : "Show password");
    button.setAttribute("aria-pressed", String(isHidden));
});

// Scope auth and profile form validation to only fields that have been edited (until submit)
(function () {
    const authForms = document.querySelectorAll(".se-auth-card form, .se-profile-wrapper form");
    if (authForms.length === 0) return;

    function configureForm(form) {
        // Preserve red highlights when the server re-renders validation errors after POST
        if (form.querySelector(".input-validation-error")) {
            form.classList.add("se-form-submitted");
        }

        const inputs = Array.from(form.querySelectorAll(".se-auth-input"));
        const isDirtyTracked = form.hasAttribute("data-se-dirty-form");
        const submitBtn = form.querySelector('button[type="submit"]');
        let initialValues = isDirtyTracked ? inputs.map((el) => el.value) : [];

        form.addEventListener("se:saved", () => {
            form.classList.remove("se-form-submitted");
            inputs.forEach((el) => el.classList.remove("se-edited"));
            if (isDirtyTracked) {
                initialValues = inputs.map((el) => el.value);
                syncSaveButton();
            }
        });

        function syncSaveButton() {
            if (!isDirtyTracked || !(submitBtn instanceof HTMLButtonElement)) return;
            const hasChanged = inputs.some((el, i) => el.value !== initialValues[i]);
            submitBtn.disabled = !hasChanged && !form.classList.contains("se-form-submitted");
        }

        inputs.forEach((input, index) => {
            input.addEventListener("input", () => {
                input.classList.add("se-edited");
                syncSaveButton();
                if (input.hasAttribute("data-se-password-input")) return;
                const validator = window.jQuery ? window.jQuery(form).data("validator") : null;
                if (validator && (input.value.length === 0 || input.classList.contains("input-validation-error"))) {
                    validator.element(input);
                }
            });

            // On Sign up and Profile forms, Enter moves to the next field instead of submitting early
            if (form.id === "registerForm" || isDirtyTracked) {
                input.addEventListener("keydown", (event) => {
                    if (event.key !== "Enter") return;
                    event.preventDefault();
                    const next = inputs[index + 1];
                    if (next instanceof HTMLElement) {
                        next.focus();
                    }
                });
            }
        });

        if (submitBtn) {
            submitBtn.addEventListener("click", () => {
                form.classList.add("se-form-submitted");
            });
        }

        syncSaveButton();

        const applyValidatorHooks = () => {
            const $ = window.jQuery;
            if (!$) return;
            const validator = $(form).data("validator");
            if (!validator || !validator.settings) return;

            validator.settings.onfocusout = function (element) {
                if (!element.classList.contains("se-edited") && !form.classList.contains("se-form-submitted")) {
                    return;
                }
                if (!this.checkable(element)) {
                    this.element(element);
                }
            };

            validator.settings.onkeyup = function (element, event) {
                if (event && (event.which === 9 || event.which === 16 || event.which === 17 || event.which === 18)) {
                    return;
                }
                if (!element.classList.contains("se-edited") && !form.classList.contains("se-form-submitted")) {
                    return;
                }
                if (element.name in this.submitted || element.name in this.invalid) {
                    this.element(element);
                }
            };
        };

        // Run after jquery.validate.unobtrusive finishes parsing on DOM ready
        window.setTimeout(applyValidatorHooks, 0);
    }

    if (document.readyState === "loading") {
        document.addEventListener("DOMContentLoaded", () => authForms.forEach(configureForm));
    } else {
        authForms.forEach(configureForm);
    }
})();

// Dynamically update the password validation message to list only missing requirements
(function () {
    const passwordInput = document.querySelector("[data-se-password-input]");
    if (!(passwordInput instanceof HTMLInputElement)) return;

    const fieldName = passwordInput.name;
    const errorSpan = document.querySelector(`[data-valmsg-for="${fieldName}"]`);

    function getMissingMessage(value) {
        if (value.length === 0) return "";
        const missing = [];
        if (value.length < 8) missing.push("at least 8 characters");
        if (!/[A-Z]/.test(value)) missing.push("an uppercase letter");
        if (!/[a-z]/.test(value)) missing.push("a lowercase letter");
        if (!/\d/.test(value)) missing.push("a number");
        if (!/[^A-Za-z0-9\s]/.test(value)) missing.push("a symbol (e.g. !@#$%)");

        if (missing.length === 0) return "";
        if (missing.length === 1) return `Password must include ${missing[0]}.`;
        const last = missing.pop();
        return `Password must include ${missing.join(", ")}, and ${last}.`;
    }

    function updatePasswordMessage() {
        const value = passwordInput.value;
        const message = getMissingMessage(value);
        const validator = window.jQuery && passwordInput.form
            ? window.jQuery(passwordInput.form).data("validator")
            : null;

        // Keep jQuery Validate's active messages in sync so blur/submit use the exact same text
        if (validator && validator.settings && validator.settings.messages && message) {
            validator.settings.messages[fieldName] = validator.settings.messages[fieldName] || {};
            validator.settings.messages[fieldName].regex = message;
            validator.settings.messages[fieldName].minlength = message;
            validator.settings.messages[fieldName].rangelength = message;
        }

        if (validator) {
            validator.element(passwordInput);
        } else if (errorSpan) {
            const fallback = value.length === 0 ? "Please enter a valid password." : message;
            errorSpan.textContent = fallback;
            errorSpan.classList.toggle("field-validation-error", fallback.length > 0);
            errorSpan.classList.toggle("field-validation-valid", fallback.length === 0);
            passwordInput.classList.toggle("input-validation-error", fallback.length > 0);
        }
    }

    passwordInput.addEventListener("input", updatePasswordMessage);
})();

// Submit Profile / Email / Password / Delete forms via fetch so saving never reloads
// the page or clears fields in other sections (or password inputs on validation error).
(function () {
    const ajaxForms = document.querySelectorAll("form[data-se-ajax-form]");
    if (ajaxForms.length === 0) return;

    function showFlash(message, isError) {
        const mainEl = document.getElementById("se-main-content");
        if (!mainEl) return;
        mainEl.querySelectorAll("[data-se-ajax-alert]").forEach((el) => el.remove());

        const alert = document.createElement("div");
        alert.setAttribute("data-se-ajax-alert", "true");
        alert.setAttribute("role", "alert");
        alert.className = `alert alert-${isError ? "danger" : "success"} alert-dismissible fade show`;
        alert.textContent = message;

        const closeBtn = document.createElement("button");
        closeBtn.type = "button";
        closeBtn.className = "btn-close";
        closeBtn.setAttribute("data-bs-dismiss", "alert");
        closeBtn.setAttribute("aria-label", "Close");
        alert.appendChild(closeBtn);

        mainEl.prepend(alert);
    }

    function setFieldError(form, fieldName, message) {
        const span = form.querySelector(`[data-valmsg-for="${fieldName}"]`);
        const input = form.querySelector(`[name="${fieldName}"]`);
        if (span) {
            span.textContent = message;
            span.classList.toggle("field-validation-error", Boolean(message));
            span.classList.toggle("field-validation-valid", !message);
        }
        if (input) {
            input.classList.toggle("input-validation-error", Boolean(message));
            if (message) input.classList.add("se-edited");
        }
    }

    ajaxForms.forEach((form) => {
        const submitBtn = form.querySelector('button[type="submit"]');
        const formErrorEl = form.querySelector("[data-se-form-error]");

        form.addEventListener("submit", async (event) => {
            event.preventDefault();
            if (formErrorEl) formErrorEl.textContent = "";

            const $ = window.jQuery;
            if ($ && $.fn.valid && !$(form).valid()) {
                return;
            }

            if (submitBtn instanceof HTMLButtonElement) {
                submitBtn.disabled = true;
            }

            try {
                const response = await fetch(form.action, {
                    method: "POST",
                    headers: { "X-Requested-With": "XMLHttpRequest" },
                    body: new FormData(form)
                });

                const contentType = response.headers.get("content-type") || "";
                if (!contentType.includes("application/json")) {
                    window.location.reload();
                    return;
                }

                const data = await response.json();
                if (response.ok && data.ok) {
                    if (data.redirectUrl) {
                        window.location.href = data.redirectUrl;
                        return;
                    }

                    form.querySelectorAll("[data-valmsg-for]").forEach((span) => {
                        setFieldError(form, span.getAttribute("data-valmsg-for"), "");
                    });

                    if (data.displayName) {
                        const headerName = document.querySelector(".se-account-name");
                        if (headerName) headerName.textContent = data.displayName;
                    }

                    // Notify dirty tracker to update baseline values to current inputs
                    form.dispatchEvent(new CustomEvent("se:saved"));
                    if (data.message) showFlash(data.message, false);
                } else {
                    if (data.errors) {
                        Object.entries(data.errors).forEach(([field, msg]) => {
                            setFieldError(form, field, msg);
                        });
                    }
                    if (data.message) {
                        if (formErrorEl) {
                            formErrorEl.textContent = data.message;
                        } else {
                            showFlash(data.message, true);
                        }
                    }
                    if (submitBtn instanceof HTMLButtonElement) {
                        submitBtn.disabled = false;
                    }
                }
            } catch {
                showFlash("Unable to save right now. Please try again.", true);
                if (submitBtn instanceof HTMLButtonElement) {
                    submitBtn.disabled = false;
                }
            }
        });
    });
})();

// Instant Discovery filtering & search: swaps only #se-stall-results via fetch so typing focus
// and the mobile Bootstrap offcanvas drawer stay open. Uses document delegation so it keeps
// working after soft-switching between Discovery and Menu tabs.
(function () {
    let activeController = null;
    let debounceTimer = null;

    function getElements() {
        const root = document.querySelector("[data-se-discovery-root]");
        if (!root) return null;
        return {
            root,
            filterForm: root.querySelector("form[data-se-live-filter]"),
            searchInput: root.querySelector("input[data-se-live-search]"),
            hiddenSearch: root.querySelector("input[data-se-hidden-search]"),
            clearSearchBtn: root.querySelector(".se-search-bar [data-se-clear-search]"),
            resultsEl: root.querySelector("[data-se-live-results]") || document.getElementById("se-stall-results"),
            clearFilterLinks: Array.from(root.querySelectorAll(".se-filter-offcanvas [data-se-clear-filters]")),
            filterCountBadge: document.querySelector("[data-se-filter-count]")
        };
    }

    function getActiveFilterCount(filterForm) {
        if (!filterForm) return 0;
        let count = 0;
        const sort = filterForm.querySelector('input[name="sortBy"]:checked');
        if (sort && sort.value !== "relevance") count++;
        const priceSort = filterForm.querySelector('input[name="priceSort"]:checked');
        if (priceSort) count++;
        const availability = filterForm.querySelector('input[name="availability"]:checked');
        if (availability && availability.value !== "all") count++;
        const location = filterForm.querySelector('select[name="location"]');
        if (location && location.value.trim() !== "") count++;
        if (filterForm.querySelectorAll('input[name="selectedCuisines"]:checked').length > 0) count++;
        const minPrice = filterForm.querySelector('input[name="minPrice"]');
        const maxPrice = filterForm.querySelector('input[name="maxPrice"]');
        if ((minPrice && minPrice.value.trim() !== "") || (maxPrice && maxPrice.value.trim() !== "")) count++;
        return count;
    }

    function buildQueryUrl(els) {
        const basePath = els.filterForm?.getAttribute("action") || "/Stalls";
        const params = new URLSearchParams();

        const searchValue = els.searchInput ? els.searchInput.value.trim() : "";
        if (els.hiddenSearch) els.hiddenSearch.value = searchValue;
        if (searchValue !== "") params.set("searchQuery", searchValue);

        if (els.filterForm) {
            const data = new FormData(els.filterForm);
            for (const [key, rawValue] of data.entries()) {
                if (key === "searchQuery") continue;
                const value = String(rawValue).trim();
                if (value === "") continue;
                if (key === "sortBy" && value === "relevance") continue;
                if (key === "availability" && value === "all") continue;
                params.append(key, value);
            }
        }

        const qs = params.toString();
        return qs ? `${basePath}?${qs}` : basePath;
    }

    function syncFilterIndicators(els) {
        const activeCount = getActiveFilterCount(els.filterForm);
        const searchValue = els.searchInput ? els.searchInput.value.trim() : "";
        const basePath = els.filterForm?.getAttribute("action") || "/Stalls";
        const resetHref = searchValue
            ? `${basePath}?${new URLSearchParams({ searchQuery: searchValue }).toString()}`
            : basePath;

        els.clearFilterLinks.forEach((link) => {
            link.classList.toggle("d-none", activeCount === 0);
            link.setAttribute("href", resetHref);
        });

        if (els.filterCountBadge) {
            els.filterCountBadge.textContent = String(activeCount);
            els.filterCountBadge.classList.toggle("d-none", activeCount === 0);
        }

        if (els.clearSearchBtn) {
            els.clearSearchBtn.classList.toggle("d-none", searchValue === "");
        }
    }

    async function fetchResults() {
        const els = getElements();
        if (!els || !els.resultsEl) return;

        syncFilterIndicators(els);
        const url = buildQueryUrl(els);

        if (activeController) activeController.abort();
        activeController = new AbortController();
        els.resultsEl.classList.add("se-results-loading");

        try {
            const response = await fetch(url, {
                headers: { "X-Requested-With": "XMLHttpRequest" },
                signal: activeController.signal
            });
            if (!response.ok) {
                window.location.href = url;
                return;
            }

            const html = await response.text();
            const doc = new DOMParser().parseFromString(html, "text/html");
            const nextResults = doc.getElementById(els.resultsEl.id);
            if (!nextResults) {
                window.location.href = url;
                return;
            }

            els.resultsEl.innerHTML = nextResults.innerHTML;
            window.history.replaceState({ seSoftNav: true }, "", url);
        } catch (err) {
            if (err && err.name === "AbortError") return;
            window.location.href = url;
        } finally {
            els.resultsEl.classList.remove("se-results-loading");
        }
    }

    function scheduleFetch(delayMs) {
        window.clearTimeout(debounceTimer);
        debounceTimer = window.setTimeout(fetchResults, delayMs);
    }

    document.addEventListener("change", (event) => {
        const target = event.target;
        if (!(target instanceof Element)) return;
        if (target.closest("form[data-se-live-filter]")) {
            window.clearTimeout(debounceTimer);
            fetchResults();
        }
    });

    document.addEventListener("input", (event) => {
        const target = event.target;
        if (!(target instanceof HTMLInputElement)) return;

        if (target.hasAttribute("data-se-live-search")) {
            const els = getElements();
            if (els) syncFilterIndicators(els);
            scheduleFetch(260);
            return;
        }

        if (target.closest("form[data-se-live-filter]") && target.type === "number") {
            const els = getElements();
            if (els) syncFilterIndicators(els);
            scheduleFetch(350);
        }
    });

    document.addEventListener("submit", (event) => {
        const form = event.target;
        if (!(form instanceof HTMLFormElement)) return;
        if (form.hasAttribute("data-se-live-filter") || form.hasAttribute("data-se-live-search-form")) {
            event.preventDefault();
            window.clearTimeout(debounceTimer);
            fetchResults();
        }
    });

    document.addEventListener("click", (event) => {
        const target = event.target instanceof Element ? event.target : null;
        if (!target) return;

        const clearFilters = target.closest("[data-se-clear-filters]");
        if (clearFilters) {
            const els = getElements();
            if (!els || !els.filterForm) return;
            event.preventDefault();

            const defaultSort = els.filterForm.querySelector('input[name="sortBy"][value="relevance"]');
            if (defaultSort instanceof HTMLInputElement) defaultSort.checked = true;
            els.filterForm.querySelectorAll('input[name="priceSort"]').forEach((rb) => {
                if (rb instanceof HTMLInputElement) rb.checked = false;
            });
            const defaultAvailability = els.filterForm.querySelector('input[name="availability"][value="all"]');
            if (defaultAvailability instanceof HTMLInputElement) defaultAvailability.checked = true;
            const location = els.filterForm.querySelector('select[name="location"]');
            if (location instanceof HTMLSelectElement) location.value = "";
            els.filterForm.querySelectorAll('input[name="selectedCuisines"]').forEach((cb) => {
                if (cb instanceof HTMLInputElement) cb.checked = false;
            });
            els.filterForm.querySelectorAll('input[name="minPrice"], input[name="maxPrice"]').forEach((input) => {
                if (input instanceof HTMLInputElement) input.value = "";
            });

            window.clearTimeout(debounceTimer);
            fetchResults();
            return;
        }

        const clearSearch = target.closest("[data-se-clear-search]");
        if (clearSearch) {
            const els = getElements();
            if (!els || !els.searchInput) return;
            event.preventDefault();
            els.searchInput.value = "";
            els.searchInput.focus();
            window.clearTimeout(debounceTimer);
            fetchResults();
        }
    });
})();

// Cap stall sub-category checkboxes (max 4) and exclude the currently selected main category
(function () {
    function syncSubTags(form) {
        const group = form.querySelector("[data-se-subtags-group]");
        if (!group) return;
        const max = Number(group.getAttribute("data-se-max-subtags")) || 4;
        const mainSelect = form.querySelector("[data-se-main-category]");
        const mainValue = mainSelect instanceof HTMLSelectElement ? mainSelect.value : "";
        const boxes = Array.from(group.querySelectorAll("[data-se-subtag-checkbox]"))
            .filter((el) => el instanceof HTMLInputElement);

        boxes.forEach((box) => {
            if (mainValue && box.value === mainValue) {
                box.checked = false;
            }
        });

        const checkedCount = boxes.filter((box) => box.checked).length;
        boxes.forEach((box) => {
            const isMain = Boolean(mainValue && box.value === mainValue);
            box.disabled = isMain || (!box.checked && checkedCount >= max);
        });

        const counter = group.querySelector("[data-se-subtags-count]");
        if (counter) {
            counter.textContent = `${checkedCount} / ${max} selected`;
        }
    }

    document.addEventListener("change", (event) => {
        const target = event.target instanceof Element ? event.target : null;
        if (!target) return;
        if (target.matches("[data-se-main-category], [data-se-subtag-checkbox]")) {
            const form = target.closest("form");
            if (form) syncSubTags(form);
        }
    });

    const init = () => {
        document.querySelectorAll("[data-se-subtags-group]").forEach((group) => {
            const form = group.closest("form");
            if (form) syncSubTags(form);
        });
    };

    if (document.readyState === "loading") {
        document.addEventListener("DOMContentLoaded", init);
    } else {
        init();
    }
})();

// Instant client-side search & availability filter on the Stall Details menu grid
(function () {
    function applyStoreMenuFilter(root) {
        const searchInput = root.querySelector("[data-se-in-menu-search]");
        const clearBtn = root.querySelector("[data-se-in-menu-clear]");
        const activeTab = root.querySelector("[data-se-in-menu-filter].is-active");
        const cards = Array.from(root.querySelectorAll("[data-se-in-menu-card]"));
        const emptyEl = root.querySelector("[data-se-in-menu-empty]");
        const availableSection = root.querySelector('[data-se-in-menu-section="available"]');
        const soldOutSection = root.querySelector('[data-se-in-menu-section="sold-out"]');
        const soldOutCountEl = root.querySelector("[data-se-soldout-count]");
        const soldOutCollapse = root.querySelector("[data-se-soldout-collapse]");

        const query = searchInput instanceof HTMLInputElement ? searchInput.value.trim().toLowerCase() : "";
        const mode = activeTab?.getAttribute("data-se-in-menu-filter") || "all";

        if (clearBtn) {
            clearBtn.classList.toggle("d-none", query === "");
        }

        let visibleAvailable = 0;
        let visibleSoldOut = 0;
        cards.forEach((card) => {
            const haystack = card.getAttribute("data-se-search-text") || "";
            const isAvailable = card.getAttribute("data-se-available") === "true";
            const matchesMode = mode === "all"
                || (mode === "available" && isAvailable)
                || (mode === "sold-out" && !isAvailable);
            const matches = (query === "" || haystack.includes(query)) && matchesMode;
            card.classList.toggle("d-none", !matches);
            if (matches) {
                if (isAvailable) visibleAvailable++;
                else visibleSoldOut++;
            }
        });

        if (availableSection) {
            availableSection.classList.toggle("d-none", visibleAvailable === 0);
        }

        if (soldOutSection) {
            soldOutSection.classList.toggle("d-none", visibleSoldOut === 0);
        }

        if (soldOutCountEl) {
            soldOutCountEl.textContent = String(visibleSoldOut);
        }

        if (soldOutCollapse && visibleSoldOut > 0 && (mode === "sold-out" || query !== "") && !soldOutCollapse.classList.contains("show")) {
            window.bootstrap?.Collapse.getOrCreateInstance(soldOutCollapse, { toggle: false }).show();
        }

        if (emptyEl) {
            emptyEl.classList.toggle("d-none", visibleAvailable + visibleSoldOut > 0);
        }
    }

    document.addEventListener("input", (event) => {
        const target = event.target instanceof Element ? event.target : null;
        if (!target || !target.matches("[data-se-in-menu-search]")) return;
        const root = target.closest("[data-se-store-menu]");
        if (root) applyStoreMenuFilter(root);
    });

    document.addEventListener("click", (event) => {
        const target = event.target instanceof Element ? event.target : null;
        if (!target) return;

        const clearBtn = target.closest("[data-se-in-menu-clear]");
        if (clearBtn) {
            const root = clearBtn.closest("[data-se-store-menu]");
            const input = root?.querySelector("[data-se-in-menu-search]");
            if (root && input instanceof HTMLInputElement) {
                input.value = "";
                input.focus();
                applyStoreMenuFilter(root);
            }
            return;
        }

        const tab = target.closest("[data-se-in-menu-filter]");
        if (tab) {
            const root = tab.closest("[data-se-store-menu]");
            if (!root) return;
            root.querySelectorAll("[data-se-in-menu-filter]").forEach((btn) => {
                const isSelected = btn === tab;
                btn.classList.toggle("is-active", isSelected);
                btn.setAttribute("aria-selected", String(isSelected));
            });
            applyStoreMenuFilter(root);
        }
    });
})();

// Load and submit the centered Edit Menu Item modal via fetch
(function () {
    document.addEventListener("click", async (event) => {
        const trigger = event.target instanceof Element ? event.target.closest("a[data-se-edit-menu-trigger]") : null;
        if (!trigger) return;

        const modalEl = document.getElementById("seEditMenuItemModal");
        const bodyEl = modalEl?.querySelector("[data-se-edit-menu-body]");
        if (!modalEl || !bodyEl || !window.bootstrap) return;

        event.preventDefault();
        const url = trigger.getAttribute("href");
        if (!url) return;

        bodyEl.innerHTML = '<div class="modal-body text-center py-5 text-muted">Loading...</div>';
        const modal = window.bootstrap.Modal.getOrCreateInstance(modalEl);
        modal.show();

        try {
            const response = await fetch(url, { headers: { "X-Requested-With": "XMLHttpRequest" } });
            if (!response.ok) {
                bodyEl.innerHTML = '<div class="modal-header"><h2 class="modal-title h5 mb-0">Edit Menu Item</h2><button type="button" class="btn-close" data-bs-dismiss="modal" aria-label="Close"></button></div><div class="modal-body text-danger">Unable to load this menu item. Please refresh and try again.</div>';
                return;
            }
            bodyEl.innerHTML = await response.text();
            if (window.jQuery && window.jQuery.validator && window.jQuery.validator.unobtrusive) {
                window.jQuery.validator.unobtrusive.parse(bodyEl);
            }
        } catch {
            bodyEl.innerHTML = '<div class="modal-header"><h2 class="modal-title h5 mb-0">Edit Menu Item</h2><button type="button" class="btn-close" data-bs-dismiss="modal" aria-label="Close"></button></div><div class="modal-body text-danger">Unable to load this menu item. Please try again.</div>';
        }
    });

    document.addEventListener("submit", async (event) => {
        const form = event.target instanceof HTMLFormElement && event.target.matches("[data-se-edit-menu-form]")
            ? event.target
            : null;
        if (!form) return;

        event.preventDefault();
        const modalEl = document.getElementById("seEditMenuItemModal");
        const bodyEl = modalEl?.querySelector("[data-se-edit-menu-body]");
        const submitBtn = form.querySelector('button[type="submit"]');
        if (submitBtn instanceof HTMLButtonElement) {
            submitBtn.disabled = true;
            submitBtn.textContent = "Saving...";
        }

        try {
            const response = await fetch(form.action, {
                method: "POST",
                headers: { "X-Requested-With": "XMLHttpRequest" },
                body: new FormData(form)
            });

            const contentType = response.headers.get("content-type") || "";
            if (response.ok && contentType.includes("application/json")) {
                const data = await response.json();
                window.location.href = data.redirectUrl || window.location.href;
                return;
            }

            if (bodyEl) {
                bodyEl.innerHTML = await response.text();
                if (window.jQuery && window.jQuery.validator && window.jQuery.validator.unobtrusive) {
                    window.jQuery.validator.unobtrusive.parse(bodyEl);
                }
            }
        } catch {
            if (submitBtn instanceof HTMLButtonElement) {
                submitBtn.disabled = false;
                submitBtn.textContent = "Save Changes";
            }
        }
    });
})();

(() => {
    const getModalParts = () => {
        const modalEl = document.getElementById("seReviewsModal");
        const bodyEl = modalEl?.querySelector("[data-se-reviews-modal-body]");
        return { modalEl, bodyEl };
    };

    const renderModalError = (bodyEl, title, message) => {
        bodyEl.innerHTML =
            `<div class="modal-header border-bottom"><h2 class="modal-title h5 fw-bold text-dark mb-0" id="seReviewsModalLabel">${title}</h2>` +
            `<button type="button" class="btn-close" data-bs-dismiss="modal" aria-label="Close"></button></div>` +
            `<div class="modal-body text-danger small">${message}</div>`;
    };

    const loadReviewsModal = async (url, { showModal, title }) => {
        const { modalEl, bodyEl } = getModalParts();
        if (!modalEl || !bodyEl || !window.bootstrap || !url) return;

        if (showModal) {
            bodyEl.innerHTML = '<div class="modal-body text-center py-5 text-muted">Loading...</div>';
            window.bootstrap.Modal.getOrCreateInstance(modalEl).show();
        } else {
            const scrollBody = bodyEl.querySelector(".modal-body");
            if (scrollBody) scrollBody.style.opacity = "0.6";
        }

        try {
            const response = await fetch(url, { headers: { "X-Requested-With": "XMLHttpRequest" } });
            if (response.status === 401) {
                window.location.reload();
                return;
            }
            if (response.status === 403) {
                renderModalError(bodyEl, title, "Only customers with a completed order from this stall can leave a review.");
                return;
            }
            if (!response.ok) {
                renderModalError(bodyEl, title, "Unable to load reviews right now. Please try again.");
                return;
            }
            bodyEl.innerHTML = await response.text();
        } catch {
            renderModalError(bodyEl, title, "Unable to load reviews right now. Please try again.");
        }
    };

    const getCheckedRating = (picker) => {
        const checked = picker.querySelector('input[name="Rating"]:checked');
        const val = checked ? parseInt(checked.value, 10) : 0;
        return Number.isNaN(val) ? 0 : val;
    };

    const paintStarPicker = (picker, value) => {
        picker.querySelectorAll("[data-star-value]").forEach((btn) => {
            const starVal = parseInt(btn.getAttribute("data-star-value") || "0", 10);
            const active = starVal <= value;
            btn.classList.toggle("is-active", active);
            const icon = btn.querySelector("i");
            if (icon) {
                icon.classList.toggle("bi-star-fill", active);
                icon.classList.toggle("bi-star", !active);
            }
        });
        const label = picker.closest("form")?.querySelector("[data-se-star-label]");
        if (label) {
            label.textContent = value > 0
                ? `${value} of 5 ${value === 1 ? "star" : "stars"}`
                : "Select a rating";
        }
    };

    const validateReviewComment = (textarea) => {
        const trimmed = textarea.value.trim();
        if (trimmed.length === 0) return "Please enter a review comment.";
        if (trimmed.length < 3 || trimmed.length > 500) return "Comment must be between 3 and 500 characters.";
        return "";
    };

    document.addEventListener("click", (event) => {
        const target = event.target;
        if (!(target instanceof Element)) return;

        const openReviews = target.closest("[data-se-reviews-trigger]");
        if (openReviews) {
            event.preventDefault();
            loadReviewsModal(openReviews.getAttribute("data-url"), { showModal: true, title: "Reviews" });
            return;
        }

        const openForm = target.closest("[data-se-review-form-trigger]");
        if (openForm) {
            event.preventDefault();
            loadReviewsModal(openForm.getAttribute("data-url"), { showModal: true, title: "Review" });
            return;
        }

        const sortBtn = target.closest("[data-se-reviews-sort]");
        if (sortBtn) {
            event.preventDefault();
            loadReviewsModal(sortBtn.getAttribute("data-url"), { showModal: false, title: "Reviews" });
        }
    });

    document.addEventListener("mouseover", (event) => {
        const target = event.target;
        if (!(target instanceof Element)) return;
        const btn = target.closest("[data-se-star-picker] [data-star-value]");
        if (!btn) return;
        const picker = btn.closest("[data-se-star-picker]");
        const val = parseInt(btn.getAttribute("data-star-value") || "0", 10);
        if (picker && val > 0) paintStarPicker(picker, val);
    });

    document.addEventListener("mouseout", (event) => {
        const target = event.target;
        if (!(target instanceof Element)) return;
        const picker = target.closest("[data-se-star-picker]");
        if (!picker) return;
        if (event.relatedTarget instanceof Node && picker.contains(event.relatedTarget)) return;
        paintStarPicker(picker, getCheckedRating(picker));
    });

    document.addEventListener("change", (event) => {
        const target = event.target;
        if (!(target instanceof HTMLInputElement) || target.name !== "Rating") return;
        const picker = target.closest("[data-se-star-picker]");
        if (!picker) return;
        paintStarPicker(picker, getCheckedRating(picker));
        const err = picker.closest("form")?.querySelector("[data-se-rating-error]");
        if (err) err.textContent = "";
    });

    document.addEventListener("input", (event) => {
        const target = event.target;
        if (!(target instanceof HTMLTextAreaElement) || !target.matches("[data-se-review-comment]")) return;
        const form = target.closest("form");
        const counter = form?.querySelector("[data-se-review-counter]");
        if (counter) counter.textContent = `${target.value.length} / 500`;
        if (target.classList.contains("input-validation-error")) {
            const msg = validateReviewComment(target);
            target.classList.toggle("input-validation-error", Boolean(msg));
            const err = form?.querySelector("[data-se-comment-error]");
            if (err) err.textContent = msg;
        }
    });

    document.addEventListener("submit", async (event) => {
        const form = event.target;
        if (!(form instanceof HTMLFormElement) || !form.matches("[data-se-review-form]")) return;

        event.preventDefault();
        const picker = form.querySelector("[data-se-star-picker]");
        const textarea = form.querySelector("[data-se-review-comment]");
        const ratingErr = form.querySelector("[data-se-rating-error]");
        const commentErr = form.querySelector("[data-se-comment-error]");

        const rating = picker ? getCheckedRating(picker) : 0;
        const ratingMsg = rating >= 1 && rating <= 5 ? "" : "Please select a rating from 1 to 5 stars.";
        const commentMsg = textarea instanceof HTMLTextAreaElement ? validateReviewComment(textarea) : "";

        if (ratingErr) ratingErr.textContent = ratingMsg;
        if (commentErr) commentErr.textContent = commentMsg;
        if (textarea instanceof HTMLTextAreaElement) {
            textarea.classList.toggle("input-validation-error", Boolean(commentMsg));
        }

        if (ratingMsg) {
            picker?.querySelector('input[name="Rating"]')?.focus();
            return;
        }
        if (commentMsg && textarea instanceof HTMLTextAreaElement) {
            textarea.focus();
            return;
        }

        const submitBtn = form.querySelector('button[type="submit"]');
        const originalText = submitBtn instanceof HTMLButtonElement ? submitBtn.textContent : "";
        if (submitBtn instanceof HTMLButtonElement) {
            submitBtn.disabled = true;
            submitBtn.textContent = "Saving...";
        }

        const { bodyEl } = getModalParts();
        try {
            const response = await fetch(form.action, {
                method: "POST",
                headers: { "X-Requested-With": "XMLHttpRequest" },
                body: new FormData(form)
            });

            const contentType = response.headers.get("content-type") || "";
            if (response.ok && contentType.includes("application/json")) {
                const data = await response.json();
                window.location.href = data.redirectUrl || window.location.href;
                return;
            }

            if (response.status === 400 && bodyEl) {
                bodyEl.innerHTML = await response.text();
                return;
            }

            if (bodyEl) {
                renderModalError(bodyEl, "Review", "Unable to save your review right now. Please try again.");
            }
        } catch {
            if (submitBtn instanceof HTMLButtonElement) {
                submitBtn.disabled = false;
                submitBtn.textContent = originalText || "Submit review";
            }
        }
    });
})();

(() => {
    const applyLiveFilter = (root) => {
        const input = root.querySelector("[data-se-filter-input]");
        const clearBtn = root.querySelector("[data-se-filter-clear]");
        const emptyEl = root.querySelector("[data-se-filter-empty]");
        const container = root.querySelector("[data-se-filter-container]");
        const groups = Array.from(root.querySelectorAll("[data-se-filter-group]"));
        const items = Array.from(root.querySelectorAll("[data-se-filter-item]"));

        const query = input instanceof HTMLInputElement ? input.value.trim().toLowerCase() : "";
        if (clearBtn) {
            clearBtn.classList.toggle("d-none", query === "");
        }

        let totalVisible = 0;
        items.forEach((item) => {
            const haystack = item.getAttribute("data-se-filter-text") || "";
            const matches = query === "" || haystack.includes(query);
            item.classList.toggle("d-none", !matches);
            if (matches) totalVisible++;
        });

        groups.forEach((group) => {
            const groupItems = Array.from(group.querySelectorAll("[data-se-filter-item]"));
            const visibleInGroup = groupItems.filter((el) => !el.classList.contains("d-none")).length;
            const keepEmptyWhenIdle = group.getAttribute("data-se-filter-keep-empty") === "true";
            const hideGroup = query !== ""
                ? visibleInGroup === 0
                : (visibleInGroup === 0 && !keepEmptyWhenIdle);

            group.classList.toggle("d-none", hideGroup);

            const countEl = group.querySelector("[data-se-filter-group-count]");
            if (countEl) {
                countEl.textContent = String(visibleInGroup);
            }

            const collapseEl = group.querySelector("[data-se-filter-collapse]");
            if (collapseEl && query !== "" && visibleInGroup > 0 && !collapseEl.classList.contains("show")) {
                window.bootstrap?.Collapse.getOrCreateInstance(collapseEl, { toggle: false }).show();
            }
        });

        if (container) {
            container.classList.toggle("d-none", query !== "" && totalVisible === 0);
        }

        if (emptyEl) {
            emptyEl.classList.toggle("d-none", !(query !== "" && totalVisible === 0));
        }
    };

    document.addEventListener("input", (event) => {
        const target = event.target;
        if (!(target instanceof HTMLInputElement) || !target.matches("[data-se-filter-input]")) return;
        const root = target.closest("[data-se-live-filter-root]");
        if (root) applyLiveFilter(root);
    });

    document.addEventListener("click", (event) => {
        const target = event.target;
        if (!(target instanceof Element)) return;
        const clearBtn = target.closest("[data-se-filter-clear]");
        if (!clearBtn) return;
        const root = clearBtn.closest("[data-se-live-filter-root]");
        const input = root?.querySelector("[data-se-filter-input]");
        if (root && input instanceof HTMLInputElement) {
            input.value = "";
            input.focus();
            applyLiveFilter(root);
        }
    });
})();

(() => {
    const resolveToggleRadio = (target) => {
        if (!(target instanceof Element)) return null;
        if (target instanceof HTMLInputElement && target.matches('input[type="radio"][data-se-toggle-radio]')) {
            return target;
        }
        const label = target.closest("label[for]");
        if (!label) return null;
        const id = label.getAttribute("for");
        if (!id) return null;
        const input = document.getElementById(id);
        return input instanceof HTMLInputElement && input.matches('input[type="radio"][data-se-toggle-radio]')
            ? input
            : null;
    };

    document.addEventListener("pointerdown", (event) => {
        const radio = resolveToggleRadio(event.target);
        if (radio) {
            radio.dataset.wasChecked = radio.checked ? "true" : "false";
        }
    });

    document.addEventListener("click", (event) => {
        const target = event.target;
        if (!(target instanceof HTMLInputElement) || !target.matches('input[type="radio"][data-se-toggle-radio]')) return;
        const wasChecked = target.dataset.wasChecked === "true";
        delete target.dataset.wasChecked;
        if (wasChecked) {
            target.checked = false;
            target.dispatchEvent(new Event("change", { bubbles: true }));
        }
    });
})();
