/**
 * Cascading dropdowns: department → program → batch.
 *
 * The parent's selected value filters the child's options by their data-parent attribute. Two
 * details matter and both are easy to get wrong:
 *
 *  1. Options are hidden, not removed. Rebuilding the option list from a saved copy works until
 *     a validation error redisplays the form, at which point the copy and the live list have
 *     diverged. Toggling `hidden` + `disabled` keeps the markup the server rendered as the single
 *     source of truth. A disabled option is not submitted and cannot be chosen, which is exactly
 *     the guarantee we want.
 *  2. On load the cascade runs without clearing anything, so an edit form keeps the values the
 *     server bound. Only a genuine user change resets the children.
 */
(function () {
    'use strict';

    function filterChild(parent, child, resetSelection) {
        var parentValue = parent.value;

        var visible = 0;
        var selectedIsVisible = false;

        Array.prototype.forEach.call(child.options, function (option) {
            if (!option.value) {
                // The "Select a…" placeholder always stays.
                option.hidden = false;
                option.disabled = false;
                return;
            }

            var owner = option.getAttribute('data-parent');
            var matches = !parentValue || !owner || owner === parentValue;

            option.hidden = !matches;
            option.disabled = !matches;

            if (matches) {
                visible++;
                if (option.selected) {
                    selectedIsVisible = true;
                }
            }
        });

        // If the chosen child no longer belongs to the parent, clear it rather than leaving a
        // selection the user cannot see — that would post a mismatched pair.
        if (resetSelection && !selectedIsVisible) {
            child.value = '';
        }

        child.dispatchEvent(new CustomEvent('dependent:filtered', {
            detail: { visibleCount: visible }
        }));
    }

    function wire(parent, child) {
        if (!parent || !child) {
            return;
        }

        parent.addEventListener('change', function () {
            filterChild(parent, child, true);
        });

        // Initial pass with resetSelection = false: preserves server-bound values on redisplay.
        filterChild(parent, child, false);
    }

    document.addEventListener('DOMContentLoaded', function () {
        var parents = document.querySelectorAll('[data-dependent]');

        Array.prototype.forEach.call(parents, function (parent) {
            var child = document.querySelector(parent.getAttribute('data-target'));

            if (!child) {
                return;
            }

            wire(parent, child);

            // A grandchild chain (department → program → batch) needs the middle select to
            // re-filter its own child when the parent changes it.
            if (child.hasAttribute('data-dependent')) {
                child.addEventListener('dependent:filtered', function () {
                    var grandchild = document.querySelector(child.getAttribute('data-target'));

                    if (grandchild) {
                        filterChild(child, grandchild, true);
                    }
                });
            }
        });
    });
})();
