(function () {
    'use strict';

    var body = document.body;

    function closeSidebar() {
        body.classList.remove('sidebar-open');
    }

    var toggle = document.getElementById('sidebarToggle');
    if (toggle) {
        toggle.addEventListener('click', function () {
            body.classList.toggle('sidebar-open');
        });
    }

    var backdrop = document.getElementById('sidebarBackdrop');
    if (backdrop) {
        backdrop.addEventListener('click', closeSidebar);
    }

    document.addEventListener('keydown', function (event) {
        if (event.key === 'Escape') {
            closeSidebar();
        }
    });

    // Highlight the most specific sidebar link that matches the current path.
    var path = normalise(window.location.pathname);
    var best = null;

    document.querySelectorAll('.sidebar-link').forEach(function (link) {
        var url;
        try {
            url = new URL(link.href, window.location.origin);
        } catch (error) {
            return;
        }

        var target = normalise(url.pathname);
        if (target === '/' || target === path || path.indexOf(target + '/') === 0) {
            if (!best || target.length > best.length) {
                best = { link: link, length: target.length };
            }
        }
    });

    if (best) {
        best.link.classList.add('active');
    }

    function normalise(value) {
        var result = (value || '/').toLowerCase().replace(/\/+$/, '');
        return result || '/';
    }

    // Auto-dismiss flash messages.
    window.setTimeout(function () {
        document.querySelectorAll('.alert-dismissible').forEach(function (alert) {
            if (window.bootstrap && window.bootstrap.Alert) {
                window.bootstrap.Alert.getOrCreateInstance(alert).close();
            }
        });
    }, 6000);

    // Prevent double submits: disable the submit button while the form posts.
    document.querySelectorAll('form[data-disable-on-submit]').forEach(function (form) {
        form.addEventListener('submit', function (event) {
            if (form.dataset.confirm && !window.confirm(form.dataset.confirm)) {
                event.preventDefault();
                return;
            }

            var button = form.querySelector('button[type="submit"]');
            if (!button || button.disabled) {
                return;
            }

            button.disabled = true;
            button.dataset.originalHtml = button.innerHTML;
            button.innerHTML = '<span class="spinner-border spinner-border-sm me-1" role="status" aria-hidden="true"></span>Memproses...';
        });
    });

    // Confirmation for actions that are not part of a disable-on-submit form.
    document.querySelectorAll('form[data-confirm]').forEach(function (form) {
        if (form.hasAttribute('data-disable-on-submit')) {
            return;
        }

        form.addEventListener('submit', function (event) {
            if (!window.confirm(form.dataset.confirm)) {
                event.preventDefault();
            }
        });
    });
    document.querySelectorAll('[data-filter-select]').forEach(function (input) {
        var select = document.getElementById(input.dataset.filterSelect);
        if (!select) {
            return;
        }

        var options = Array.from(select.options);
        input.addEventListener('input', function () {
            var term = input.value.trim().toLowerCase();
            options.forEach(function (option) {
                if (!option.value) {
                    return;
                }

                option.hidden = term.length > 0 && option.text.toLowerCase().indexOf(term) === -1;
            });
        });
    });

    // ---------- Edit add-on form ----------
    var editForm = document.getElementById('editItemsForm');
    if (editForm) {
        (function () {
            var rows = document.getElementById('editItemRows');
            var template = document.getElementById('editItemRowTemplate');
            var addButton = document.getElementById('editAddItem');
            var totalElement = document.getElementById('editItemsTotal');

            if (!rows || !template) {
                return;
            }

            var nextIndex = parseInt(rows.dataset.nextIndex || '0', 10);
            var formatter = new Intl.NumberFormat('id-ID', { maximumFractionDigits: 0 });

            function formatRupiah(value) {
                return 'Rp ' + formatter.format(Math.max(0, Math.round(value || 0)));
            }

            function refresh() {
                var total = 0;

                rows.querySelectorAll('.item-row').forEach(function (row) {
                    var select = row.querySelector('.item-product');
                    var option = select.selectedIndex >= 0 ? select.options[select.selectedIndex] : null;
                    var price = option && option.dataset.price ? parseFloat(option.dataset.price) : 0;
                    var quantity = parseInt(row.querySelector('.item-qty').value, 10) || 0;
                    var subtotal = price * Math.max(0, quantity);

                    row.querySelector('.item-subtotal').textContent = formatRupiah(subtotal);
                    total += subtotal;
                });

                totalElement.textContent = formatRupiah(total);
            }

            function addRow() {
                var index = nextIndex++;
                var fragment = template.content.cloneNode(true);
                var row = fragment.querySelector('.item-row');

                row.querySelectorAll('[name]').forEach(function (element) {
                    element.name = element.name.replace('__index__', index);
                });

                rows.appendChild(fragment);
                refresh();
            }

            addButton.addEventListener('click', addRow);

            rows.addEventListener('click', function (event) {
                var button = event.target.closest('.remove-item');
                if (!button) {
                    return;
                }

                button.closest('.item-row').remove();
                refresh();
            });

            rows.addEventListener('input', refresh);
            rows.addEventListener('change', refresh);

            editForm.addEventListener('submit', function () {
                rows.querySelectorAll('.item-row').forEach(function (row) {
                    if (!row.querySelector('.item-product').value) {
                        row.remove();
                    }
                });
            });

            if (rows.children.length === 0) {
                addRow();
            }

            refresh();
        })();
    }

    // ---------- Dashboard auto refresh ----------
    var dashboardToasts = document.getElementById('dashboardToasts');
    if (dashboardToasts) {
        (function () {
            var refreshMs = 30000;
            var initialScript = document.getElementById('dashboardInitialRunning');
            var previous = {};

            try {
                var seeded = initialScript ? JSON.parse(initialScript.textContent) : [];
                seeded.forEach(function (item) {
                    previous[item.id] = item;
                });
            } catch (error) {
                previous = {};
            }

            var rupiah = new Intl.NumberFormat('id-ID', { maximumFractionDigits: 0 });

            function formatRupiah(value) {
                return 'Rp ' + rupiah.format(Math.max(0, Math.round(value || 0)));
            }

            function setText(name, value) {
                document.querySelectorAll('[data-stat="' + name + '"]').forEach(function (element) {
                    element.textContent = value;
                });
            }

            function setStamp(text) {
                var stamp = document.querySelector('[data-stat="lastUpdated"]');
                if (stamp) {
                    stamp.textContent = text;
                }
            }

            function nowLabel() {
                return 'Diperbarui ' + new Date().toLocaleTimeString('id-ID', {
                    hour: '2-digit',
                    minute: '2-digit',
                    second: '2-digit'
                });
            }

            function showToast(message) {
                if (!window.bootstrap || !window.bootstrap.Toast) {
                    return;
                }

                var toast = document.createElement('div');
                toast.className = 'toast align-items-center text-bg-success border-0';
                toast.setAttribute('role', 'alert');
                toast.setAttribute('aria-live', 'assertive');
                toast.setAttribute('aria-atomic', 'true');
                toast.innerHTML = '<div class="d-flex">'
                    + '<div class="toast-body"><i class="bi bi-check2-circle me-1"></i>' + message + '</div>'
                    + '<button type="button" class="btn-close btn-close-white me-2 m-auto" data-bs-dismiss="toast" aria-label="Tutup"></button>'
                    + '</div>';
                dashboardToasts.appendChild(toast);
                toast.addEventListener('hidden.bs.toast', function () {
                    toast.remove();
                });
                new window.bootstrap.Toast(toast, { delay: 8000 }).show();
            }

            function apply(data) {
                setText('availableMachines', data.availableMachines);
                setText('inUseMachines', data.inUseMachines);
                setText('inUseSummary', data.inUseMachines);
                setText('outOfServiceMachines', data.outOfServiceMachines);
                setText('todayTransactions', data.todayTransactions);
                setText('runningCountText', data.running.length);
                setText('runningCount', data.running.length + ' aktif');

                var revenue = document.querySelector('[data-stat="todayRevenue"]');
                if (revenue) {
                    revenue.dataset.value = data.todayRevenue;
                    revenue.textContent = formatRupiah(data.todayRevenue);
                }

                var current = {};
                data.running.forEach(function (item) {
                    current[item.transactionId] = {
                        id: item.transactionId,
                        code: item.code,
                        machineCode: item.machineCode
                    };
                });

                Object.keys(previous).forEach(function (id) {
                    if (!current[id]) {
                        var done = previous[id];
                        showToast('Mesin ' + done.machineCode + ' selesai (' + done.code + ').');
                    }
                });

                previous = current;
                setStamp(nowLabel());
                window.dispatchEvent(new CustomEvent('dashboard:updated', { detail: data }));
            }

            function poll() {
                fetch('/api/v1/dashboard/summary', {
                    headers: { Accept: 'application/json' },
                    credentials: 'same-origin'
                })
                    .then(function (response) {
                        if (!response.ok) {
                            throw new Error('HTTP ' + response.status);
                        }

                        return response.json();
                    })
                    .then(apply)
                    .catch(function () {
                        setStamp('Gagal memperbarui, mencoba lagi...');
                    })
                    .finally(function () {
                        window.setTimeout(poll, refreshMs);
                    });
            }

            setStamp(nowLabel());
            window.setTimeout(poll, refreshMs);
        })();
    }

    // ---------- New transaction form ----------
    var transactionForm = document.getElementById('transactionForm');
    if (!transactionForm) {
        return;
    }

    var itemRows = document.getElementById('itemRows');
    var itemTemplate = document.getElementById('itemRowTemplate');
    var emptyItems = document.getElementById('emptyItems');
    var addItemButton = document.getElementById('addItem');
    var machineSelect = document.getElementById('MachineId');
    var serviceSelect = document.getElementById('ServiceId');
    var paymentMethod = document.getElementById('PaymentMethod');
    var paymentAmount = document.getElementById('PaymentAmount');
    var nextItemIndex = 0;

    if (!itemRows || !itemTemplate) {
        return;
    }

    var nf = new Intl.NumberFormat('id-ID', { maximumFractionDigits: 0 });

    function formatRupiah(value) {
        return 'Rp ' + nf.format(Math.max(0, Math.round(value || 0)));
    }

    function selectedOption(select) {
        return select && select.selectedIndex >= 0 ? select.options[select.selectedIndex] : null;
    }

    function formatTime(date) {
        return ('0' + date.getHours()).slice(-2) + '.' + ('0' + date.getMinutes()).slice(-2);
    }

    function servicePrice() {
        var option = selectedOption(serviceSelect);
        return option && option.dataset.price ? parseFloat(option.dataset.price) : 0;
    }

    function refreshSummary() {
        var itemsTotal = 0;

        itemRows.querySelectorAll('.item-row').forEach(function (row) {
            var product = row.querySelector('.item-product');
            var quantity = parseInt(row.querySelector('.item-qty').value, 10) || 0;
            var option = selectedOption(product);
            var price = option && option.dataset.price ? parseFloat(option.dataset.price) : 0;
            var subtotal = price * Math.max(0, quantity);

            row.querySelector('.item-subtotal').textContent = formatRupiah(subtotal);
            itemsTotal += subtotal;
        });

        var price = servicePrice();
        var total = price + itemsTotal;

        document.getElementById('summaryService').textContent = formatRupiah(price);
        document.getElementById('summaryItems').textContent = formatRupiah(itemsTotal);
        document.getElementById('summaryTotal').textContent = formatRupiah(total);

        var serviceOption = selectedOption(serviceSelect);
        var duration = serviceOption && serviceOption.dataset.duration
            ? parseInt(serviceOption.dataset.duration, 10)
            : 0;
        var start = new Date();
        document.getElementById('summaryStart').textContent = formatTime(start);
        document.getElementById('summaryEnd').textContent = duration > 0
            ? formatTime(new Date(start.getTime() + duration * 60000))
            : '-';

        var amount = parseFloat(paymentAmount.value) || 0;
        var method = paymentMethod.value;
        var change = 0;
        var hint = 'Kembalian otomatis dihitung dari total tagihan.';
        var hintClass = 'small text-muted mb-3';

        if (amount > 0) {
            if (amount > total) {
                change = amount - total;
                if (method === 'Cash') {
                    hint = 'Kembalian ' + formatRupiah(change) + '.';
                } else {
                    hint = 'Pembayaran non-tunai tidak boleh melebihi total.';
                    hintClass = 'small text-danger mb-3';
                    change = 0;
                }
            } else if (amount < total) {
                hint = 'Pembayaran sebagian, sisa ' + formatRupiah(total - amount) + '.';
            } else {
                hint = 'Pembayaran pas.';
            }
        }

        document.getElementById('summaryChange').textContent = formatRupiah(change);
        var hintElement = document.getElementById('paymentHint');
        hintElement.textContent = hint;
        hintElement.className = hintClass;

        if (emptyItems) {
            emptyItems.style.display = itemRows.children.length === 0 ? '' : 'none';
        }
    }

    function addItemRow(productId, quantity) {
        var index = nextItemIndex++;
        var fragment = itemTemplate.content.cloneNode(true);
        var row = fragment.querySelector('.item-row');

        row.querySelectorAll('[name]').forEach(function (element) {
            element.name = element.name.replace('__index__', index);
        });

        itemRows.appendChild(fragment);

        if (productId) {
            row.querySelector('.item-product').value = String(productId);
        }

        if (quantity) {
            row.querySelector('.item-qty').value = String(quantity);
        }

        refreshSummary();
    }

    function filterServices() {
        var machineOption = selectedOption(machineSelect);
        var type = machineOption && machineOption.dataset.machineType ? machineOption.dataset.machineType : '';
        var current = serviceSelect.value;
        var stillValid = false;

        Array.from(serviceSelect.options).forEach(function (option) {
            if (!option.value) {
                return;
            }

            var matches = !type || option.dataset.machineType === type;
            option.hidden = !matches;
            option.disabled = !matches;

            if (matches && option.value === current) {
                stillValid = true;
            }
        });

        if (!stillValid) {
            serviceSelect.value = '';
        }

        refreshSummary();
    }

    if (addItemButton) {
        addItemButton.addEventListener('click', function () {
            addItemRow(null, 1);
        });
    }

    itemRows.addEventListener('click', function (event) {
        var button = event.target.closest('.remove-item');
        if (!button) {
            return;
        }

        button.closest('.item-row').remove();
        refreshSummary();
    });

    itemRows.addEventListener('input', refreshSummary);
    itemRows.addEventListener('change', refreshSummary);
    serviceSelect.addEventListener('change', refreshSummary);
    machineSelect.addEventListener('change', filterServices);
    paymentMethod.addEventListener('change', refreshSummary);
    paymentAmount.addEventListener('input', refreshSummary);

    transactionForm.addEventListener('submit', function () {
        itemRows.querySelectorAll('.item-row').forEach(function (row) {
            if (!row.querySelector('.item-product').value) {
                row.remove();
            }
        });
    });

    var initialItemsElement = document.getElementById('initialItems');
    if (initialItemsElement) {
        try {
            var initialItems = JSON.parse(initialItemsElement.textContent);
            (initialItems || []).forEach(function (item) {
                addItemRow(item.productId || item.ProductId, item.quantity || item.Quantity);
            });
        } catch (error) {
            // Ignore malformed initial rows; the server remains the source of truth.
        }
    }

    filterServices();
})();
