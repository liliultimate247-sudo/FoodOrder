// FoodOrder × Sarab Premium Interactive Engine
(function () {
    const FAV_KEY = 'fo_favorites_v1';
    const formatVnd = (n) => Math.round(Number(n) || 0).toLocaleString('vi-VN') + ' đ';

    // ------------------------------------------------------------------
    // 1. AOS + Sticky Navbar + Scroll Progress Bar
    // ------------------------------------------------------------------
    if (window.AOS && !window.matchMedia('(prefers-reduced-motion: reduce)').matches) {
        window.AOS.init({ duration: 600, once: true, offset: 36 });
    }

    const nav = document.getElementById('nav');
    const scrollBar = document.getElementById('foScrollProgress');
    window.addEventListener('scroll', function () {
        if (nav) nav.classList.toggle('scrolled', window.scrollY > 24);
        if (scrollBar) {
            const docH = document.documentElement.scrollHeight - window.innerHeight;
            const pct = docH > 0 ? Math.min(100, Math.max(0, (window.scrollY / docH) * 100)) : 0;
            scrollBar.style.width = pct + '%';
        }
    }, { passive: true });

    // ------------------------------------------------------------------
    // 2. Search Overlay Popup (+ '/' hotkey) -> confirms search to /Menu
    // ------------------------------------------------------------------
    const searchBtn = document.getElementById('navSearchBtn');
    const searchOv = document.getElementById('searchOv');
    const searchClose = document.getElementById('searchClose');
    const searchInput = document.getElementById('searchInput');

    function openSearch() {
        if (!searchOv) return;
        searchOv.classList.add('open');
        if (searchInput) setTimeout(() => searchInput.focus(), 90);
    }
    function closeSearch() {
        if (searchOv) searchOv.classList.remove('open');
    }

    if (searchBtn) searchBtn.addEventListener('click', openSearch);
    if (searchClose) searchClose.addEventListener('click', closeSearch);
    if (searchOv) {
        searchOv.addEventListener('click', (e) => { if (e.target === searchOv) closeSearch(); });
    }
    document.addEventListener('keydown', (e) => {
        if (e.key === 'Escape') closeSearch();
        if (e.key === '/' && !/INPUT|TEXTAREA|SELECT/.test(document.activeElement?.tagName || '')) {
            e.preventDefault();
            openSearch();
        }
    });

    // ------------------------------------------------------------------
    // 3. Live Toast Notifications
    // ------------------------------------------------------------------
    function showToast(message, type = 'success', action = null) {
        const container = document.getElementById('foLiveToastContainer');
        if (!container || !message) return;

        const iconMap = {
            success: 'fa-check-circle text-success',
            error: 'fa-exclamation-circle text-danger',
            info: 'fa-heart text-warning'
        };
        const card = document.createElement('div');
        card.className = `fo-toast-card is-${type}`;
        card.innerHTML = `
            <i class="fas ${iconMap[type] || iconMap.success} fs-5 flex-shrink-0"></i>
            <div class="flex-grow-1 small">${escapeHtml(message)}</div>
            ${action ? `<a href="${action.href}" class="btn btn-sm btn-warning rounded-pill px-2 py-0 fw-semibold flex-shrink-0" style="font-size:0.75rem;">${escapeHtml(action.label)}</a>` : ''}
            <button type="button" class="btn-close btn-close-white btn-sm flex-shrink-0" aria-label="Đóng"></button>
        `;
        const dismiss = () => {
            if (card.classList.contains('is-leaving')) return;
            card.classList.add('is-leaving');
            setTimeout(() => card.remove(), 250);
        };
        card.querySelector('.btn-close')?.addEventListener('click', dismiss);
        container.appendChild(card);
        setTimeout(dismiss, 3600);
    }

    function escapeHtml(str) {
        return String(str ?? '')
            .replace(/&/g, '&amp;')
            .replace(/</g, '&lt;')
            .replace(/>/g, '&gt;')
            .replace(/"/g, '&quot;');
    }

    // ------------------------------------------------------------------
    // 4. Connected Fly-to-Cart Arc Animation & Live Navbar Cart Sync
    // ------------------------------------------------------------------
    function updateNavbarCart(totalQuantity, subTotal) {
        const link = document.getElementById('navCartLink');
        const badge = document.getElementById('navCartBadge');
        const totalEl = document.getElementById('navCartTotal');
        if (!link || !badge) return;

        badge.textContent = String(totalQuantity);
        badge.classList.toggle('d-none', totalQuantity <= 0);
        if (totalEl) {
            totalEl.textContent = formatVnd(subTotal);
            totalEl.classList.toggle('d-none', totalQuantity <= 0);
        }
        link.classList.remove('fo-cart-bump');
        void link.offsetWidth;
        link.classList.add('fo-cart-bump');
    }

    function flyToCart(sourceEl, imgSrc) {
        const cartEl = document.getElementById('navCartLink');
        if (!cartEl || !sourceEl || window.matchMedia('(prefers-reduced-motion: reduce)').matches) return;

        const srcRect = sourceEl.getBoundingClientRect();
        const dstRect = cartEl.getBoundingClientRect();
        if (srcRect.width === 0 || dstRect.width === 0) return;

        const clone = document.createElement('img');
        clone.src = imgSrc || '/images/sarab/menu/1.jpg';
        clone.className = 'fo-fly-clone';
        const startX = srcRect.left + srcRect.width / 2 - 29;
        const startY = srcRect.top + srcRect.height / 2 - 29;
        const endX = dstRect.left + dstRect.width / 2 - 29;
        const endY = dstRect.top + dstRect.height / 2 - 29;

        clone.style.left = startX + 'px';
        clone.style.top = startY + 'px';
        document.body.appendChild(clone);

        const midX = (startX + endX) / 2;
        const midY = Math.min(startY, endY) - 90;
        const duration = 620;
        const startTime = performance.now();

        function step(now) {
            const t = Math.min(1, (now - startTime) / duration);
            const ease = 1 - Math.pow(1 - t, 3);
            const inv = 1 - ease;
            const x = inv * inv * startX + 2 * inv * ease * midX + ease * ease * endX;
            const y = inv * inv * startY + 2 * inv * ease * midY + ease * ease * endY;
            const scale = 1 - ease * 0.65;
            const rot = ease * 340;

            clone.style.left = x + 'px';
            clone.style.top = y + 'px';
            clone.style.transform = `scale(${scale}) rotate(${rot}deg)`;
            clone.style.opacity = String(1 - ease * 0.25);

            if (t < 1) {
                requestAnimationFrame(step);
            } else {
                clone.remove();
            }
        }
        requestAnimationFrame(step);
    }

    // ------------------------------------------------------------------
    // 5. Real AJAX Add-to-Cart Handler (.fo-ajax-cart-form)
    // ------------------------------------------------------------------
    document.addEventListener('submit', async function (e) {
        const form = e.target.closest('form.fo-ajax-cart-form');
        if (!form) return;
        e.preventDefault();

        const submitBtn = form.querySelector('button[type="submit"]');
        const originalHtml = submitBtn ? submitBtn.innerHTML : '';
        if (submitBtn) {
            submitBtn.disabled = true;
            submitBtn.classList.add('is-loading');
            submitBtn.innerHTML = '<span class="spinner-border spinner-border-sm me-1"></span>Đang thêm...';
        }

        try {
            const resp = await fetch(form.action, {
                method: 'POST',
                headers: {
                    'X-Requested-With': 'XMLHttpRequest',
                    'Accept': 'application/json'
                },
                body: new FormData(form)
            });

            // Unauthenticated or non-Customer redirect
            if (resp.redirected && (resp.url.includes('/Account/Login') || resp.url.includes('/Account/AccessDenied'))) {
                const isDenied = resp.url.includes('AccessDenied');
                showToast(
                    isDenied
                        ? 'Chỉ tài khoản Khách hàng mới có thể thêm món vào giỏ.'
                        : 'Vui lòng đăng nhập tài khoản Khách hàng để đặt món.',
                    'info'
                );
                setTimeout(() => { window.location.href = resp.url; }, 750);
                return;
            }

            const contentType = resp.headers.get('content-type') || '';
            if (!contentType.includes('application/json')) {
                window.location.reload();
                return;
            }

            const data = await resp.json();
            if (!resp.ok || !data.success) {
                showToast(data.message || 'Không thể thêm món vào giỏ hàng.', 'error');
                return;
            }

            // Source image for fly-to-cart
            const card = form.closest('.fo-dish-card, .card, .modal-content');
            const imgEl = card ? card.querySelector('img') : submitBtn;
            flyToCart(imgEl || submitBtn, data.itemImage || imgEl?.src);

            // Close bootstrap modal if inside one
            const openModalEl = form.closest('.modal.show');
            if (openModalEl && window.bootstrap) {
                window.bootstrap.Modal.getInstance(openModalEl)?.hide();
            }

            setTimeout(() => updateNavbarCart(data.totalQuantity, data.subTotal), 280);
            showToast(data.message, 'success', { label: 'Xem giỏ', href: '/Cart' });
        } catch {
            showToast('Có lỗi kết nối. Vui lòng thử lại.', 'error');
        } finally {
            if (submitBtn) {
                submitBtn.disabled = false;
                submitBtn.classList.remove('is-loading');
                submitBtn.innerHTML = originalHtml;
            }
        }
    });

    // ------------------------------------------------------------------
    // 6. Real AJAX Cart Quantity / Remove Handler on /Cart (.fo-ajax-cart-qty)
    // ------------------------------------------------------------------
    document.addEventListener('submit', async function (e) {
        const form = e.target.closest('form.fo-ajax-cart-qty');
        if (!form) return;
        e.preventDefault();

        const btn = form.querySelector('button[type="submit"]');
        if (btn) btn.disabled = true;

        try {
            const resp = await fetch(form.action, {
                method: 'POST',
                headers: {
                    'X-Requested-With': 'XMLHttpRequest',
                    'Accept': 'application/json'
                },
                body: new FormData(form)
            });
            const data = await resp.json();
            if (!resp.ok || !data.success) {
                showToast(data.message || 'Không thể cập nhật giỏ hàng.', 'error');
                return;
            }

            updateNavbarCart(data.totalQuantity, data.subTotal);

            if (data.isEmpty) {
                window.location.reload();
                return;
            }

            const row = document.querySelector(`[data-cart-line="${CSS.escape(data.lineId)}"]`);
            if (data.removed && row) {
                row.style.transition = 'opacity 0.25s ease, transform 0.25s ease';
                row.style.opacity = '0';
                row.style.transform = 'translateX(20px)';
                setTimeout(() => row.remove(), 260);
            } else if (row) {
                const qtyEl = row.querySelector('[data-line-qty]');
                const lineTotalEl = row.querySelector('[data-line-total]');
                const incBtn = row.querySelector('[data-inc-btn]');
                if (qtyEl) qtyEl.textContent = String(data.lineQuantity);
                if (lineTotalEl) {
                    lineTotalEl.textContent = formatVnd(data.lineTotal);
                    lineTotalEl.classList.remove('fo-price-flash');
                    void lineTotalEl.offsetWidth;
                    lineTotalEl.classList.add('fo-price-flash');
                }
                if (incBtn) incBtn.disabled = data.lineQuantity >= data.maxQuantity;
            }

            // Update summary numbers live
            const sumQty = document.getElementById('cartSummaryQty');
            const sumHeaderQty = document.getElementById('cartHeaderQty');
            const sumSub = document.getElementById('cartSummarySubTotal');
            const sumTotal = document.getElementById('cartSummaryTotal');
            if (sumQty) sumQty.textContent = String(data.totalQuantity);
            if (sumHeaderQty) sumHeaderQty.textContent = `${data.totalQuantity} món`;
            if (sumSub) sumSub.textContent = formatVnd(data.subTotal);
            if (sumTotal) {
                sumTotal.textContent = formatVnd(data.total);
                sumTotal.classList.remove('fo-price-flash');
                void sumTotal.offsetWidth;
                sumTotal.classList.add('fo-price-flash');
            }

            if (data.message) showToast(data.message, 'info');
        } catch {
            showToast('Có lỗi khi cập nhật giỏ hàng.', 'error');
        } finally {
            if (btn) btn.disabled = false;
        }
    });

    // ------------------------------------------------------------------
    // 7. Dish Quick-View Modal Engine (.fo-quick-view-btn)
    // ------------------------------------------------------------------
    const qvModalEl = document.getElementById('foQuickViewModal');
    let qvBasePrice = 0;

    function recalcQvTotal() {
        const qtyInput = document.getElementById('foQvQty');
        const totalSpan = document.getElementById('foQvTotalBtn');
        if (!qtyInput || !totalSpan) return;

        let qty = parseInt(qtyInput.value || '1', 10);
        if (isNaN(qty) || qty < 1) qty = 1;
        if (qty > 99) qty = 99;
        qtyInput.value = qty;

        let add = 0;
        document.querySelectorAll('#foQvOptionsList input[type="checkbox"]:checked').forEach((cb) => {
            add += parseFloat(cb.dataset.addPrice || '0');
        });
        totalSpan.textContent = formatVnd((qvBasePrice + add) * qty);
    }

    document.getElementById('foQvMinus')?.addEventListener('click', () => {
        const input = document.getElementById('foQvQty');
        if (input) {
            input.value = Math.max(1, parseInt(input.value || '1', 10) - 1);
            recalcQvTotal();
        }
    });
    document.getElementById('foQvPlus')?.addEventListener('click', () => {
        const input = document.getElementById('foQvQty');
        if (input) {
            input.value = Math.min(99, parseInt(input.value || '1', 10) + 1);
            recalcQvTotal();
        }
    });

    document.addEventListener('click', async function (e) {
        const trigger = e.target.closest('.fo-quick-view-btn');
        if (!trigger || !qvModalEl || !window.bootstrap) return;
        e.preventDefault();

        const foodId = trigger.dataset.foodId;
        if (!foodId) return;

        const modal = window.bootstrap.Modal.getOrCreateInstance(qvModalEl);
        const loading = document.getElementById('foQvLoading');
        const content = document.getElementById('foQvContent');
        loading?.classList.remove('d-none');
        content?.classList.add('d-none');
        modal.show();

        try {
            const resp = await fetch(`/Food/QuickViewData/${encodeURIComponent(foodId)}`, {
                headers: { 'Accept': 'application/json' }
            });
            if (!resp.ok) throw new Error('Not found');
            const d = await resp.json();

            qvBasePrice = Number(d.price) || 0;
            document.getElementById('foQvImg').src = d.imageUrl;
            document.getElementById('foQvImg').alt = d.name;
            document.getElementById('foQvCategory').textContent = d.categoryName;
            document.getElementById('foQvRating').innerHTML = `<i class="fas fa-star me-1"></i>${Number(d.rating || 4.5).toFixed(1)}`;
            document.getElementById('foQvTitle').textContent = d.name;
            document.getElementById('foQvRestaurant').innerHTML = `<i class="fas fa-store text-brand me-1"></i>${escapeHtml(d.restaurantName)}`;
            document.getElementById('foQvPrice').textContent = formatVnd(d.price);
            document.getElementById('foQvDesc').textContent = d.description;
            document.getElementById('foQvMenuItemId').value = d.id;
            document.getElementById('foQvQty').value = '1';
            document.getElementById('foQvNote').value = '';
            document.getElementById('foQvDetailsLink').href = d.detailsUrl;

            const statusBadge = document.getElementById('foQvStatusBadge');
            statusBadge.className = `badge rounded-pill position-absolute top-0 start-0 m-3 ${d.canOrder ? 'bg-success' : 'bg-secondary'}`;
            statusBadge.textContent = d.canOrder ? 'Sẵn sàng giao' : (!d.isAvailable ? 'Hết món' : 'Quán đóng cửa');

            const optWrap = document.getElementById('foQvOptionsWrap');
            const optList = document.getElementById('foQvOptionsList');
            optList.innerHTML = '';
            if (Array.isArray(d.options) && d.options.length > 0) {
                optWrap.classList.remove('d-none');
                d.options.forEach((opt) => {
                    const label = document.createElement('label');
                    label.className = 'fo-option-tile';
                    label.innerHTML = `
                        <span class="d-flex align-items-center gap-2">
                            <input type="checkbox" class="form-check-input m-0" name="OptionIds" value="${opt.id}" data-add-price="${opt.additionalPrice}" />
                            <span>${escapeHtml(opt.name)}</span>
                        </span>
                        <span class="text-muted small fw-semibold">${opt.additionalPrice > 0 ? '+' + formatVnd(opt.additionalPrice) : 'Miễn phí'}</span>
                    `;
                    label.querySelector('input').addEventListener('change', recalcQvTotal);
                    optList.appendChild(label);
                });
            } else {
                optWrap.classList.add('d-none');
            }

            const submitBtn = document.getElementById('foQvSubmitBtn');
            submitBtn.disabled = !d.canOrder;
            recalcQvTotal();

            loading?.classList.add('d-none');
            content?.classList.remove('d-none');
        } catch {
            modal.hide();
            showToast('Không thể tải chi tiết món ăn.', 'error');
        }
    });

    // ------------------------------------------------------------------
    // 8. Real Favorites System (LocalStorage + Offcanvas Drawer)
    // ------------------------------------------------------------------
    function loadFavorites() {
        try {
            const raw = localStorage.getItem(FAV_KEY);
            const parsed = raw ? JSON.parse(raw) : [];
            return Array.isArray(parsed) ? parsed : [];
        } catch {
            return [];
        }
    }

    function saveFavorites(list) {
        try { localStorage.setItem(FAV_KEY, JSON.stringify(list)); } catch { /* ignore */ }
    }

    function syncFavoritesUI() {
        const list = loadFavorites();
        const keys = new Set(list.map((x) => x.key));

        document.querySelectorAll('.fo-fav-btn[data-fav-key]').forEach((btn) => {
            const active = keys.has(btn.dataset.favKey);
            btn.classList.toggle('is-fav', active);
            btn.setAttribute('aria-pressed', active ? 'true' : 'false');
            const icon = btn.querySelector('i');
            if (icon) {
                icon.className = active ? 'fas fa-heart' : 'far fa-heart';
            }
        });

        const navBadge = document.getElementById('navFavBadge');
        const navBtn = document.getElementById('navFavBtn');
        if (navBadge) {
            navBadge.textContent = String(list.length);
            navBadge.classList.toggle('d-none', list.length === 0);
        }
        if (navBtn) {
            const icon = navBtn.querySelector('i');
            if (icon) icon.className = list.length > 0 ? 'fas fa-heart text-brand' : 'far fa-heart';
        }

        const listEl = document.getElementById('foFavList');
        const countLabel = document.getElementById('foFavCountLabel');
        const clearBtn = document.getElementById('foFavClearBtn');
        if (countLabel) countLabel.textContent = `${list.length} mục đã lưu`;
        if (clearBtn) clearBtn.classList.toggle('d-none', list.length === 0);

        if (listEl) {
            if (list.length === 0) {
                listEl.innerHTML = `
                    <div class="text-center py-5 text-muted">
                        <i class="far fa-heart fa-2x text-brand opacity-50 mb-3"></i>
                        <div class="fw-semibold text-dark mb-1">Chưa có mục yêu thích nào</div>
                        <p class="small mb-0">Nhấn biểu tượng trái tim trên nhà hàng hoặc món ăn để lưu lại xem nhanh sau này.</p>
                    </div>`;
            } else {
                listEl.innerHTML = list.map((item) => `
                    <div class="d-flex align-items-center gap-3 p-2 rounded-3 border bg-white shadow-sm">
                        <img src="${escapeHtml(item.img || '/images/sarab/category/1.jpg')}" alt="${escapeHtml(item.name)}"
                             class="rounded-3 object-fit-cover flex-shrink-0" style="width:56px;height:56px;" />
                        <div class="flex-grow-1 min-w-0">
                            <span class="badge bg-light text-muted border mb-1" style="font-size:0.68rem;">${item.type === 'food' ? 'Món ăn' : 'Nhà hàng'}</span>
                            <a href="${escapeHtml(item.url)}" class="d-block fw-bold text-dark text-decoration-none text-truncate small">${escapeHtml(item.name)}</a>
                            ${item.sub ? `<div class="text-brand fw-semibold" style="font-size:0.78rem;">${escapeHtml(item.sub)}</div>` : ''}
                        </div>
                        <button type="button" class="btn btn-sm btn-link text-danger p-1 fo-fav-remove" data-fav-key="${escapeHtml(item.key)}" title="Bỏ yêu thích">
                            <i class="fas fa-trash-alt"></i>
                        </button>
                    </div>
                `).join('');
            }
        }
    }

    document.addEventListener('click', function (e) {
        const favBtn = e.target.closest('.fo-fav-btn[data-fav-key]');
        if (favBtn) {
            e.preventDefault();
            e.stopPropagation();
            const key = favBtn.dataset.favKey;
            const list = loadFavorites();
            const idx = list.findIndex((x) => x.key === key);
            if (idx >= 0) {
                const removed = list.splice(idx, 1)[0];
                saveFavorites(list);
                syncFavoritesUI();
                showToast(`Đã bỏ "${removed.name}" khỏi yêu thích.`, 'info');
            } else {
                const item = {
                    key,
                    type: favBtn.dataset.favType || 'restaurant',
                    name: favBtn.dataset.favName || 'Mục yêu thích',
                    sub: favBtn.dataset.favSub || '',
                    img: favBtn.dataset.favImg || '',
                    url: favBtn.dataset.favUrl || '/'
                };
                list.unshift(item);
                saveFavorites(list.slice(0, 30));
                syncFavoritesUI();
                showToast(`Đã lưu "${item.name}" vào danh sách yêu thích!`, 'info');
            }
            return;
        }

        const remBtn = e.target.closest('.fo-fav-remove[data-fav-key]');
        if (remBtn) {
            const key = remBtn.dataset.favKey;
            saveFavorites(loadFavorites().filter((x) => x.key !== key));
            syncFavoritesUI();
        }
    });

    document.getElementById('foFavClearBtn')?.addEventListener('click', () => {
        saveFavorites([]);
        syncFavoritesUI();
        showToast('Đã xóa danh sách yêu thích.', 'info');
    });

    syncFavoritesUI();

    // ------------------------------------------------------------------
    // 9. Interactive Hero Dish Switcher (Home page)
    // ------------------------------------------------------------------
    const heroImg = document.getElementById('foHeroMainImg');
    const heroCircle = document.getElementById('foHeroCircle');
    const heroCaption = document.getElementById('foHeroCaptionText');
    const heroThumbs = Array.from(document.querySelectorAll('.fo-hero-thumb'));
    let heroIdx = 0;

    function selectHeroDish(idx) {
        if (!heroImg || heroThumbs.length === 0) return;
        heroIdx = (idx + heroThumbs.length) % heroThumbs.length;
        const activeBtn = heroThumbs[heroIdx];
        heroThumbs.forEach((b, i) => b.classList.toggle('active', i === heroIdx));

        heroImg.classList.add('is-swapping');
        setTimeout(() => {
            heroImg.src = activeBtn.dataset.img || heroImg.src;
            heroImg.alt = activeBtn.dataset.title || heroImg.alt;
            if (heroCaption) heroCaption.textContent = activeBtn.dataset.title || '';
            heroImg.classList.remove('is-swapping');
        }, 180);
    }

    heroThumbs.forEach((btn, i) => btn.addEventListener('click', () => selectHeroDish(i)));
    if (heroCircle && heroThumbs.length > 1) {
        heroCircle.addEventListener('click', () => selectHeroDish(heroIdx + 1));
    }

    // Subtle mouse parallax depth on Hero dish stage (desktop only, respects reduced motion)
    const heroStage = document.getElementById('foHeroStage');
    if (heroStage && !window.matchMedia('(prefers-reduced-motion: reduce)').matches) {
        const parallaxItems = heroStage.querySelectorAll('[data-parallax]');
        heroStage.addEventListener('mousemove', (e) => {
            if (window.innerWidth < 992) return;
            const rect = heroStage.getBoundingClientRect();
            const nx = (e.clientX - rect.left) / rect.width - 0.5;
            const ny = (e.clientY - rect.top) / rect.height - 0.5;
            if (heroCircle) {
                heroCircle.style.transform = `rotateY(${(nx * 6).toFixed(2)}deg) rotateX(${(-ny * 6).toFixed(2)}deg)`;
            }
            parallaxItems.forEach((el) => {
                const depth = parseFloat(el.dataset.parallax || '10');
                el.style.transform = `translate3d(${(nx * depth).toFixed(1)}px, ${(ny * depth).toFixed(1)}px, 0)`;
            });
        });
        heroStage.addEventListener('mouseleave', () => {
            if (heroCircle) heroCircle.style.transform = '';
            parallaxItems.forEach((el) => { el.style.transform = ''; });
        });
    }

    // ------------------------------------------------------------------
    // 10. Instant Menu Search & Active Category Pills on Restaurant Details
    // ------------------------------------------------------------------
    const menuSearchInput = document.getElementById('foRestaurantMenuSearch');
    if (menuSearchInput) {
        const itemCols = Array.from(document.querySelectorAll('.fo-menu-item-col'));
        const emptyEl = document.getElementById('foMenuSearchEmpty');
        menuSearchInput.addEventListener('input', function () {
            const q = this.value.trim().toLowerCase();
            let visible = 0;
            itemCols.forEach((col) => {
                const hay = (col.dataset.searchText || '').toLowerCase();
                const match = !q || hay.includes(q);
                col.classList.toggle('is-filtered-out', !match);
                if (match) visible++;
            });
            if (emptyEl) emptyEl.classList.toggle('d-none', visible > 0);
        });
    }

    const catPills = document.querySelectorAll('.fo-rest-cat-pill');
    catPills.forEach((pill) => {
        pill.addEventListener('click', function () {
            catPills.forEach((p) => p.classList.remove('active'));
            this.classList.add('active');
        });
    });

    // ------------------------------------------------------------------
    // 11. Frosted Hover Mega-Dropdown for "Thực đơn" (with hover-intent delay)
    // ------------------------------------------------------------------
    const megaWrap = document.querySelector('.fo-menu-mega-wrap');
    const megaPanel = megaWrap ? megaWrap.querySelector('.fo-menu-mega-panel') : null;
    if (megaWrap && megaPanel) {
        let closeTimer = null;

        const openMega = () => {
            if (closeTimer) {
                clearTimeout(closeTimer);
                closeTimer = null;
            }
            megaWrap.classList.add('is-open');
        };

        const scheduleCloseMega = () => {
            if (closeTimer) clearTimeout(closeTimer);
            closeTimer = setTimeout(() => {
                megaWrap.classList.remove('is-open');
                closeTimer = null;
            }, 320);
        };

        megaWrap.addEventListener('mouseenter', openMega);
        megaWrap.addEventListener('mouseleave', scheduleCloseMega);
        megaPanel.addEventListener('mouseenter', openMega);
        megaPanel.addEventListener('mouseleave', scheduleCloseMega);

        document.addEventListener('keydown', (e) => {
            if (e.key === 'Escape') megaWrap.classList.remove('is-open');
        });
        document.addEventListener('click', (e) => {
            if (!megaWrap.contains(e.target)) {
                megaWrap.classList.remove('is-open');
            }
        });
    }

    window.FoodOrderUI = { toast: showToast, flyToCart, updateNavbarCart };
})();
