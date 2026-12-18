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

    const input = button.previousElementSibling;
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

// Live password checklist on Sign up (matches server-side RegisterModel regex)
(function () {
    const passwordInput = document.querySelector("[data-se-password-input]");
    const checklist = document.querySelector("[data-se-password-checklist]");
    if (!(passwordInput instanceof HTMLInputElement) || !checklist) return;

    const rules = {
        length: (v) => v.length >= 8,
        upper: (v) => /[A-Z]/.test(v),
        lower: (v) => /[a-z]/.test(v),
        number: (v) => /\d/.test(v),
        symbol: (v) => /[^A-Za-z0-9\s]/.test(v)
    };

    function updateChecklist() {
        const value = passwordInput.value;
        checklist.classList.toggle("d-none", value.length === 0);
        checklist.querySelectorAll("li[data-rule]").forEach((item) => {
            const check = rules[item.dataset.rule];
            if (!check) return;
            const passed = check(value);
            item.classList.toggle("is-valid", passed);
            const icon = item.querySelector("i");
            if (icon) {
                icon.classList.toggle("bi-check-circle-fill", passed);
                icon.classList.toggle("bi-circle", !passed);
            }
        });
    }

    passwordInput.addEventListener("input", updateChecklist);
    updateChecklist();
})();
