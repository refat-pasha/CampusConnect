// CampusConnect — shared UI behaviour
(function () {
    'use strict';

    // ---- Responsive sidebar drawer -------------------------------------
    const sidebar = document.getElementById('appSidebar');
    const backdrop = document.querySelector('[data-sidebar-backdrop]');
    const toggle = document.querySelector('[data-sidebar-toggle]');

    if (sidebar && toggle && backdrop) {
        const setOpen = (open) => {
            sidebar.classList.toggle('is-open', open);
            backdrop.hidden = !open;
            toggle.setAttribute('aria-expanded', String(open));
            document.body.style.overflow = open ? 'hidden' : '';
        };

        toggle.addEventListener('click', () => {
            setOpen(!sidebar.classList.contains('is-open'));
        });

        backdrop.addEventListener('click', () => setOpen(false));

        // Close on Escape, and return focus to the toggle for keyboard users.
        document.addEventListener('keydown', (e) => {
            if (e.key === 'Escape' && sidebar.classList.contains('is-open')) {
                setOpen(false);
                toggle.focus();
            }
        });

        // Resizing back to desktop must not leave the page scroll-locked.
        window.addEventListener('resize', () => {
            if (window.innerWidth >= 992 && sidebar.classList.contains('is-open')) {
                setOpen(false);
            }
        });
    }

    // ---- Bootstrap form validation --------------------------------------
    // Client-side validation only; every rule is re-checked on the server.
    document.querySelectorAll('form.needs-validation').forEach((form) => {
        form.addEventListener('submit', (event) => {
            if (!form.checkValidity()) {
                event.preventDefault();
                event.stopPropagation();
            }
            form.classList.add('was-validated');
        }, false);
    });

    // ---- Destructive action confirmation --------------------------------
    document.querySelectorAll('[data-confirm]').forEach((element) => {
        element.addEventListener('click', (event) => {
            if (!window.confirm(element.getAttribute('data-confirm'))) {
                event.preventDefault();
            }
        });
    });
})();