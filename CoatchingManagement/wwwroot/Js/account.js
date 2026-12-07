window.togglePasswordVisibility = function (inputId, btn) {
    const input = document.getElementById(inputId);
    if (!input) return;

    const icon = btn.querySelector('i');
    if (input.type === 'password') {
        input.type = 'text';
        if (icon) {
            icon.classList.remove('bi-eye');
            icon.classList.add('bi-eye-slash');
        }
    } else {
        input.type = 'password';
        if (icon) {
            icon.classList.remove('bi-eye-slash');
            icon.classList.add('bi-eye');
        }
    }
};

document.addEventListener("DOMContentLoaded", function () {
    const alerts = document.querySelectorAll('.auto-dispose-alert');
    alerts.forEach(function (alertEl) {
        setTimeout(function () {
            alertEl.style.transition = "opacity 0.3s ease, transform 0.3s ease";
            alertEl.style.opacity = "0";
            alertEl.style.transform = "translateX(15px)";
            setTimeout(() => alertEl.remove(), 300);
        }, 5000);
    });
});