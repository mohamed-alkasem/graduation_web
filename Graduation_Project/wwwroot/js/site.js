document.addEventListener("DOMContentLoaded", () => {
    const alerts = document.querySelectorAll(".app-alert");
    alerts.forEach((alertEl) => {
        setTimeout(() => {
            alertEl.classList.add("fade");
            alertEl.classList.remove("show");
        }, 4000);
    });

    const confirmForms = document.querySelectorAll("form[data-confirm]");
    confirmForms.forEach((form) => {
        form.addEventListener("submit", (event) => {
            const message = form.getAttribute("data-confirm") || "Bu islemi onayliyor musunuz?";
            if (!window.confirm(message)) {
                event.preventDefault();
            }
        });
    });

    const forms = document.querySelectorAll("form");
    forms.forEach((form) => {
        form.addEventListener("submit", () => {
            const submitBtn = form.querySelector("button[type='submit']");
            if (!submitBtn) return;
            submitBtn.disabled = true;
            submitBtn.dataset.originalText = submitBtn.innerHTML;
            submitBtn.innerHTML = "Isleniyor...";
            form.classList.add("loading");
        });
    });
});
