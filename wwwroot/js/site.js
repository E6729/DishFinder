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
        const initialValues = isDirtyTracked ? inputs.map((el) => el.value) : [];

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
