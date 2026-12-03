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
        form.addEventListener('submit', function () {
            var button = form.querySelector('button[type="submit"]');
            if (!button || button.disabled) {
                return;
            }

            button.disabled = true;
            button.dataset.originalHtml = button.innerHTML;
            button.innerHTML = '<span class="spinner-border spinner-border-sm me-1" role="status" aria-hidden="true"></span>Memproses...';
        });
    });
})();
