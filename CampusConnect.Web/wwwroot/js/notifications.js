// Live notifications: an unread badge that refreshes on arrival, and a toast.
// The server pushes over SignalR; the badge is then re-fetched rather than incremented
// locally. Trusting a local "+1" would drift from the real count every time a push arrived
// while the page was closed.
(function () {
    'use strict';

    const host = document.querySelector('[data-notification-bell]');

    if (!host) {
        return;
    }

    function setCount(count) {
        // Looked up at call time, not captured at load: the bell markup arrives from the fetch
        // below, so a reference taken before that would be null forever and the badge would
        // never appear.
        const badge = document.getElementById('notifBadge');

        if (!badge) {
            return;
        }

        if (count > 0) {
            badge.textContent = count > 99 ? '99+' : String(count);
            badge.classList.remove('d-none');
            badge.setAttribute('aria-label', count + ' unread notifications');
        } else {
            badge.textContent = '';
            badge.classList.add('d-none');
        }
    }

    function refresh() {
        fetch('/Notifications/UnreadCount', { credentials: 'same-origin' })
            .then((r) => (r.ok ? r.json() : null))
            .then((data) => { if (data) { setCount(data.count); } })
            .catch(() => { /* offline: the badge keeps its last known value */ });
    }

    function toast(title, message, actionUrl) {
        const tray = document.getElementById('notificationToasts');
        if (!tray) {
            return;
        }

        const el = document.createElement('div');
        el.className = 'notification-toast alert alert-info';
        el.setAttribute('role', 'status');

        const strong = document.createElement('strong');
        strong.textContent = title;

        const body = document.createElement('p');
        body.className = 'mb-1';
        body.textContent = message;

        const link = document.createElement('a');
        link.href = actionUrl || '/Notifications';
        link.className = 'small';
        link.textContent = 'View';

        const dismiss = document.createElement('button');
        dismiss.type = 'button';
        dismiss.className = 'btn-close';
        dismiss.setAttribute('aria-label', 'Dismiss');
        dismiss.addEventListener('click', () => el.remove());

        el.append(strong, body, link, dismiss);
        tray.appendChild(el);

        window.setTimeout(() => el.remove(), 8000);
    }

    // The bell markup is fetched so the unread count is a live query rather than a value
    // rendered into every page. Until it arrives the page is still fully usable: the badge
    // simply appears a moment later.
    fetch('/Notifications/Feed', { credentials: 'same-origin' })
        .then((r) => (r.ok ? r.text() : null))
        .then((html) => {
            if (html) {
                host.innerHTML = html;
                refresh();
            }
        })
        .catch(() => { /* leave the topbar without a bell rather than breaking the page */ });

    // The SignalR client is only present when the library was served. If it failed to load the
    // page still works: the badge is correct on load and refreshes on navigation.
    if (window.signalR) {
        const connection = new signalR.HubConnectionBuilder()
            .withUrl('/hubs/notifications')
            .withAutomaticReconnect()
            .build();

        connection.on('receiveNotification', (payload) => {
            toast(payload.title, payload.message, payload.actionUrl);
            refresh();
        });

        connection.onreconnected(() => refresh());

        connection.start()
            .catch(() => { /* no live connection; the badge still loads server-side */ });
    }
})();