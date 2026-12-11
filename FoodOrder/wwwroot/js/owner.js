// Module Chủ quán: hỏi lại trước khi thao tác + khóa nút khi submit để chống bấm 2 lần
(function () {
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

        // Form có validation phía client (jQuery Validate) mà còn lỗi thì không khóa nút
        if (window.jQuery && jQuery(form).data('validator') && !jQuery(form).valid()) {
            return;
        }

        var button = e.submitter || form.querySelector('button[type="submit"]');
        if (button) {
            // disable sau khi trình duyệt đã gom dữ liệu form (setTimeout 0)
            button.style.minWidth = button.offsetWidth + 'px';
            button.innerHTML = '<span class="spinner-border spinner-border-sm me-2" role="status" aria-hidden="true"></span>Đang xử lý...';
            setTimeout(function () { button.disabled = true; }, 0);
        }
    });

    // Bật/tắt còn món: tự submit khi gạt công tắc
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

    // Xem trước ảnh khi chọn file hoặc dán link
    function preview(input) {
        var target = document.getElementById(input.getAttribute('data-preview'));
        if (!target) {
            return;
        }
        if (input.type === 'file') {
            if (input.files && input.files[0]) {
                target.src = URL.createObjectURL(input.files[0]);
                target.classList.remove('d-none');
            }
        } else if (input.value.trim()) {
            target.src = input.value.trim();
            target.classList.remove('d-none');
        }
    }
    document.addEventListener('change', function (e) {
        if (e.target.matches('[data-preview]')) {
            preview(e.target);
        }
    });
})();
