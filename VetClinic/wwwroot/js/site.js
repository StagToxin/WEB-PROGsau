(function () {
    const THEME_KEY = "patiklinik_theme";

    function applyTheme(theme) {
        document.documentElement.setAttribute("data-bs-theme", theme);
        const label = document.getElementById("pkThemeLabel");
        if (label) {
            label.textContent = theme === "dark" ? "Açık Tema" : "Koyu Tema";
        }
    }

    const saved = localStorage.getItem(THEME_KEY) || "light";
    applyTheme(saved);

    document.addEventListener("DOMContentLoaded", function () {
        applyTheme(localStorage.getItem(THEME_KEY) || "light");

        document.querySelectorAll("[data-pk-toggle-theme]").forEach(function (btn) {
            btn.addEventListener("click", function () {
                const current = document.documentElement.getAttribute("data-bs-theme") || "light";
                const next = current === "dark" ? "light" : "dark";
                localStorage.setItem(THEME_KEY, next);
                applyTheme(next);
            });
        });

        // Kopyalama butonları (MCP Token ve yapılandırma)
        document.querySelectorAll("[data-pk-copy]").forEach(function (btn) {
            btn.addEventListener("click", function () {
                const targetId = btn.getAttribute("data-pk-copy");
                const el = document.getElementById(targetId);
                if (!el) return;
                const text = el.value !== undefined && el.tagName === "INPUT" ? el.value : el.textContent;
                navigator.clipboard.writeText(text.trim()).then(function () {
                    const orig = btn.textContent;
                    btn.textContent = "Kopyalandı!";
                    setTimeout(function () { btn.textContent = orig; }, 1800);
                });
            });
        });
    });
})();
