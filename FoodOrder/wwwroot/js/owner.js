// Module Chủ quán: Sidebar drawer, Live clock, Confirm submit guard, Auto-submit switch & Image preview
(function () {
    // 1. Mobile Sidebar Drawer
    var shell = document.getElementById('ownerShell');
    var btnOpen = document.getElementById('ownerSidebarOpen');
    var btnClose = document.getElementById('ownerSidebarClose');
    var backdrop = document.getElementById('ownerSidebarBackdrop');

    function setSidebar(open) {
        if (!shell) return;
        shell.classList.toggle('sidebar-open', open);
        document.body.style.overflow = open ? 'hidden' : '';
    }

    if (btnOpen) btnOpen.addEventListener('click', function () { setSidebar(true); });
    if (btnClose) btnClose.addEventListener('click', function () { setSidebar(false); });
    if (backdrop) backdrop.addEventListener('click', function () { setSidebar(false); });
    document.addEventListener('keydown', function (e) {
        if (e.key === 'Escape' && shell && shell.classList.contains('sidebar-open')) {
            setSidebar(false);
        }
    });

    // 2. Live Local Clock in Topbar
    var clockEl = document.getElementById('ownerLiveClock');
    if (clockEl) {
        function updateClock() {
            var now = new Date();
            var pad = function (n) { return String(n).padStart(2, '0'); };
            clockEl.textContent =
                pad(now.getHours()) + ':' + pad(now.getMinutes()) + ' · ' +
                pad(now.getDate()) + '/' + pad(now.getMonth() + 1) + '/' + now.getFullYear();
        }
        updateClock();
        setInterval(updateClock, 30000);
    }

    // 3. Form Submit Guard (confirm + loading state to prevent double-submit)
    document.addEventListener('submit', function (e) {
        var form = e.target;
        if (!form.matches('form[data-owner-form]')) {
            return;
        }

        var message = form.getAttribute('data-confirm');
        if (message && !window.confirm(message)) {
            e.preventDefault();
            return;
        }

        if (window.jQuery && jQuery(form).data('validator') && !jQuery(form).valid()) {
            return;
        }

        var button = e.submitter || form.querySelector('button[type="submit"]');
        if (button) {
            button.style.minWidth = button.offsetWidth + 'px';
            button.innerHTML = '<span class="spinner-border spinner-border-sm me-2" role="status" aria-hidden="true"></span>Đang xử lý...';
            setTimeout(function () { button.disabled = true; }, 0);
        }
    });

    // 4. Auto-submit switches (e.g., toggle menu item availability)
    document.addEventListener('change', function (e) {
        if (e.target.matches('[data-auto-submit]')) {
            var form = e.target.form;
            if (form.requestSubmit) {
                form.requestSubmit();
            } else {
                form.submit();
            }
        }
    });

    // 5. Image preview for file upload & external URL inputs
    function preview(input) {
        var targetId = input.getAttribute('data-preview');
        var target = document.getElementById(targetId);
        var placeholder = document.getElementById(targetId + 'Placeholder');
        if (!target) {
            return;
        }
        var url = null;
        if (input.type === 'file') {
            if (input.files && input.files[0]) {
                url = URL.createObjectURL(input.files[0]);
            }
        } else if (input.value.trim()) {
            url = input.value.trim();
        }
        if (url) {
            target.src = url;
            target.classList.remove('d-none');
            if (placeholder) placeholder.classList.add('d-none');
        }
    }

    document.addEventListener('change', function (e) {
        if (e.target.matches('[data-preview]')) {
            preview(e.target);
        }
    });
})();
