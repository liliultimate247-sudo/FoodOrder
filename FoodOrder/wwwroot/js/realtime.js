// FoodOrder Real-Time Engine: In-App Notification Bell + SignalR Live Tracking & Auto-Dispatch Countdown
(function () {
    const isAuth = document.body.dataset.authenticated === 'true';
    if (!isAuth) return;

    const bellBadges = document.querySelectorAll('[data-notif-badge]');
    const bellLists = document.querySelectorAll('[data-notif-list]');

    function esc(str) {
        return String(str ?? '')
            .replace(/&/g, '&amp;').replace(/</g, '&lt;')
            .replace(/>/g, '&gt;').replace(/"/g, '&quot;');
    }

    function getAntiForgeryToken() {
        const el = document.querySelector('input[name="__RequestVerificationToken"]');
        return el ? el.value : '';
    }

    function updateBadge(count) {
        bellBadges.forEach(b => {
            b.textContent = count > 99 ? '99+' : String(count);
            b.classList.toggle('d-none', count <= 0);
        });
    }

    async function loadRecentNotifications() {
        try {
            const res = await fetch('/Notifications/Recent', { headers: { 'X-Requested-With': 'XMLHttpRequest' } });
            if (!res.ok) return;
            const data = await res.json();
            updateBadge(data.unreadCount || 0);

            bellLists.forEach(list => {
                if (!data.items || !data.items.length) {
                    list.innerHTML = '<div class="text-center text-muted small py-3">Chưa có thông báo nào.</div>';
                    return;
                }
                list.innerHTML = data.items.map(n => `
                    <a href="/Notifications" class="d-block text-decoration-none p-2 rounded-3 mb-1 ${n.isRead ? 'text-muted' : 'bg-warning-subtle text-dark'}">
                        <div class="d-flex justify-content-between gap-2">
                            <span class="fw-semibold small text-truncate">${esc(n.title)}</span>
                            <span style="font-size:0.68rem;" class="text-muted text-nowrap">${esc(n.createdAt)}</span>
                        </div>
                        <div class="text-muted" style="font-size:0.74rem;display:-webkit-box;-webkit-line-clamp:2;-webkit-box-orient:vertical;overflow:hidden;">${esc(n.message)}</div>
                    </a>
                `).join('');
            });
        } catch { /* ignore transient */ }
    }

    document.querySelectorAll('[data-notif-trigger]').forEach(btn => {
        btn.addEventListener('click', loadRecentNotifications);
    });

    document.querySelectorAll('[data-notif-mark-all]').forEach(btn => {
        btn.addEventListener('click', async function (e) {
            e.preventDefault();
            e.stopPropagation();
            const token = getAntiForgeryToken();
            const fd = new FormData();
            if (token) fd.append('__RequestVerificationToken', token);
            try {
                await fetch('/Notifications/MarkAllRead', {
                    method: 'POST',
                    headers: { 'X-Requested-With': 'XMLHttpRequest' },
                    body: fd
                });
                loadRecentNotifications();
            } catch {}
        });
    });

    loadRecentNotifications();

    // SignalR Live Connection (if signalR client script loaded)
    if (typeof signalR === 'undefined') return;

    const connection = new signalR.HubConnectionBuilder()
        .withUrl('/hubs/tracking')
        .withAutomaticReconnect()
        .build();

    window.FoodOrderRealtime = {
        connection,
        joinOrder: async (orderId) => {
            try {
                if (connection.state === signalR.HubConnectionState.Connected) {
                    await connection.invoke('JoinOrderGroup', orderId);
                } else {
                    connection.onreconnected(() => connection.invoke('JoinOrderGroup', orderId).catch(() => {}));
                }
            } catch {}
        },
        sendDriverLocation: async (orderId, lat, lng) => {
            try {
                if (connection.state === signalR.HubConnectionState.Connected) {
                    await connection.invoke('UpdateDriverLocation', orderId, lat, lng);
                }
            } catch {}
        }
    };

    connection.on('NotificationReceived', (payload) => {
        loadRecentNotifications();
        if (window.FoodOrderUI && window.FoodOrderUI.toast) {
            window.FoodOrderUI.toast(`${payload.title}: ${payload.message}`, 'info', { label: 'Xem', href: '/Notifications' });
        }
    });

    connection.on('OrderStatusChanged', (payload) => {
        if (window.FoodOrderUI && window.FoodOrderUI.toast) {
            window.FoodOrderUI.toast(`Đơn #${payload.orderCode}: ${payload.statusLabel}`, 'success');
        }
        window.dispatchEvent(new CustomEvent('fo:order-status-changed', { detail: payload }));
    });

    connection.on('DriverLocationUpdated', (payload) => {
        window.dispatchEvent(new CustomEvent('fo:driver-location', { detail: payload }));
    });

    // Auto-Dispatch Offer Modal with 30-second countdown for Online Drivers
    let offerTimer = null;
    connection.on('ReceiveDispatchOffer', (offer) => {
        let modalEl = document.getElementById('foDispatchOfferModal');
        if (!modalEl) {
            modalEl = document.createElement('div');
            modalEl.id = 'foDispatchOfferModal';
            modalEl.className = 'modal fade';
            modalEl.tabIndex = -1;
            modalEl.innerHTML = `
                <div class="modal-dialog modal-dialog-centered">
                    <div class="modal-content border-0 rounded-4 shadow-lg overflow-hidden">
                        <div class="p-3 text-white d-flex justify-content-between align-items-center" style="background:linear-gradient(135deg,#e8281a,#f97316);">
                            <div class="fw-bold"><i class="fas fa-bolt me-2"></i>Điều phối đơn gần bạn!</div>
                            <span class="badge bg-white text-danger rounded-pill px-3 py-1 fw-bold" id="foOfferCountdown">30s</span>
                        </div>
                        <div class="modal-body p-4">
                            <div class="d-flex justify-content-between align-items-center mb-2">
                                <span class="fw-bold fs-5" id="foOfferCode"></span>
                                <span class="badge bg-success-subtle text-success rounded-pill px-3 py-2 fw-bold" id="foOfferFee"></span>
                            </div>
                            <div class="small text-muted mb-3" id="foOfferDist"></div>
                            <div class="bg-light rounded-3 p-3 small mb-3">
                                <div class="mb-2"><strong class="text-brand">Lấy tại:</strong> <span id="foOfferRest"></span></div>
                                <div><strong class="text-success">Giao đến:</strong> <span id="foOfferAddr"></span></div>
                            </div>
                            <div class="d-flex gap-2">
                                <form id="foOfferAcceptForm" method="post" class="flex-fill d-grid">
                                    <input type="hidden" name="__RequestVerificationToken" id="foOfferAcceptToken" />
                                    <button type="submit" class="btn btn-brand rounded-pill py-2 fw-bold">Nhận đơn ngay</button>
                                </form>
                                <form id="foOfferDeclineForm" method="post" class="d-grid">
                                    <input type="hidden" name="__RequestVerificationToken" id="foOfferDeclineToken" />
                                    <button type="submit" class="btn btn-outline-secondary rounded-pill px-3">Từ chối</button>
                                </form>
                            </div>
                        </div>
                    </div>
                </div>`;
            document.body.appendChild(modalEl);
        }

        document.getElementById('foOfferCode').textContent = '#' + offer.orderCode;
        document.getElementById('foOfferFee').textContent = '+' + Math.round(offer.deliveryFee).toLocaleString('vi-VN') + ' đ';
        document.getElementById('foOfferDist').textContent = `Khoảng cách đến quán: ~${offer.distanceKm} km · Tổng đơn: ${Math.round(offer.totalAmount).toLocaleString('vi-VN')} đ`;
        document.getElementById('foOfferRest').textContent = `${offer.restaurantName} (${offer.restaurantAddress})`;
        document.getElementById('foOfferAddr').textContent = offer.deliveryAddress;

        const token = getAntiForgeryToken();
        document.getElementById('foOfferAcceptForm').action = `/Driver/AcceptOrder/${offer.orderId}`;
        document.getElementById('foOfferAcceptToken').value = token;
        document.getElementById('foOfferDeclineForm').action = `/Driver/DeclineDispatch/${offer.orderId}`;
        document.getElementById('foOfferDeclineToken').value = token;

        const bsModal = bootstrap.Modal.getOrCreateInstance(modalEl);
        bsModal.show();

        let left = offer.countdownSeconds || 30;
        const cdEl = document.getElementById('foOfferCountdown');
        if (offerTimer) clearInterval(offerTimer);
        cdEl.textContent = left + 's';
        offerTimer = setInterval(() => {
            left--;
            cdEl.textContent = left + 's';
            if (left <= 0) {
                clearInterval(offerTimer);
                offerTimer = null;
                bsModal.hide();
            }
        }, 1000);
    });

    connection.start().then(() => {
        window.dispatchEvent(new CustomEvent('fo:signalr-ready'));
    }).catch(() => {});
})();
