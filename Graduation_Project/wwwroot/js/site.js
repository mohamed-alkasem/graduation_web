document.addEventListener("DOMContentLoaded", () => {
    const showToast = (message, type = "success") => {
        const container = document.getElementById("appToastContainer");
        if (!container || !message) return;
        const toastEl = document.createElement("div");
        toastEl.className = `toast align-items-center border-0 text-bg-${type} mb-2`;
        toastEl.role = "alert";
        toastEl.ariaLive = "assertive";
        toastEl.ariaAtomic = "true";
        toastEl.innerHTML = `
            <div class="d-flex">
                <div class="toast-body">${message}</div>
                <button type="button" class="btn-close btn-close-white me-2 m-auto" data-bs-dismiss="toast"></button>
            </div>`;
        container.appendChild(toastEl);
        const toast = new bootstrap.Toast(toastEl, { delay: 4000 });
        toast.show();
        toastEl.addEventListener("hidden.bs.toast", () => toastEl.remove());
    };

    const alerts = document.querySelectorAll(".app-alert");
    alerts.forEach((alertEl) => {
        showToast(alertEl.textContent.trim(), alertEl.classList.contains("alert-danger") ? "danger" : "success");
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
            submitBtn.innerHTML = "<span class='spinner-border spinner-border-sm me-1'></span>Isleniyor...";
            form.classList.add("loading");
        });
    });
});
