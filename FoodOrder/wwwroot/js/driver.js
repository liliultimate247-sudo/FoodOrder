// Xác nhận + trạng thái loading cho các nút thao tác của tài xế (chống bấm 2 lần).
document.querySelectorAll('form.driver-action').forEach(function (form) {
    form.addEventListener('submit', function (e) {
        var msg = form.dataset.confirm;
        if (msg && !confirm(msg)) { e.preventDefault(); return; }
        var btn = form.querySelector('button[type=submit]');
        if (btn) {
            btn.disabled = true;
            btn.innerHTML = '<span class="spinner-border spinner-border-sm me-2" role="status"></span>Đang xử lý...';
        }
    });
});
