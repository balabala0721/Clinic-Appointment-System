// Shared helpers for every page (loaded by _Layout).
// Rule used everywhere: put server/AI/user text on the page with .text(), never .html(),
// so a name or AI reply containing <script> can't run (XSS).
//
//   Clinic.postJson(url, data)          AJAX POST with the anti-forgery token
//   Clinic.busy($btn, true|false)       loading state: spinner + disabled
//   Clinic.toast(message, ok)           small notice, top-right (bottom on phones)
//   Clinic.inline($el, message, ok)     message right next to the control that failed
//   Clinic.toastAfterReload(message)    toast that appears after location.reload()
//   Clinic.confirm({...})               confirmation modal -> promise (never confirm())
//   Clinic.loadSlots(...)               time chips grouped Morning / Afternoon / Evening
//   Clinic.fmtTime('14:30')             "2:30 PM"  (same format as Ui.Time in C#)
//   Clinic.statusBadge('NoShow')        <span class="status-badge status-noshow">No-show</span>
//
// Markup-only helpers (no page script needed):
//   [data-password-toggle]   Show / Hide button inside .password-field
//   [data-list-filter], [data-list-group]   instant search / group tabs over table rows
//
// Plain (non-AJAX) forms get two behaviours for free:
//   data-confirm="message" on a form or submit button  -> confirmation modal first
//     optional: data-confirm-title, data-confirm-ok (button text), data-confirm-danger="false"
//   every submit button shows a spinner and is disabled while the page posts.

const Clinic = {
    slotsUrl: '/Appointments/Slots',

    // ------------------------------------------------------------------ AJAX

    // Anti-forgery token rendered once in _Layout. ASP.NET reads it from this header.
    token() {
        return $('input[name="__RequestVerificationToken"]').first().val();
    },

    postJson(url, data) {
        return $.ajax({
            url: url,
            method: 'POST',
            contentType: 'application/json',
            data: JSON.stringify(data),
            headers: { 'RequestVerificationToken': Clinic.token() }
        });
    },

    errorMessage(xhr) {
        if (xhr.status === 429) return 'Too many requests. Please wait a minute and try again.';
        if (xhr.status === 401 || xhr.status === 403) return 'Your session has ended or you don\'t have access. Please log in again.';
        if (xhr.status === 0) return 'Can\'t reach the server. Check your connection and try again.';
        return 'Something went wrong. Please try again.';
    },

    // --------------------------------------------------------------- feedback

    // Button loading state. Keeps the original content and restores it after.
    busy($btn, on, busyText) {
        $btn = $($btn);
        if (on) {
            if ($btn.data('busy')) return;
            $btn.data('busy', true).data('restore', $btn.contents().clone());
            const $spin = $('<span class="spinner-border" role="status" aria-hidden="true">');
            $btn.empty().append($spin);
            $btn.append(document.createTextNode(busyText || $btn.data('busyText') || 'Please wait...'));
            $btn.prop('disabled', true).addClass('is-busy').attr('aria-busy', 'true');
        } else {
            if (!$btn.data('busy')) return;
            $btn.empty().append($btn.data('restore'));
            $btn.removeData('busy').removeData('restore')
                .prop('disabled', false).removeClass('is-busy').removeAttr('aria-busy');
        }
    },

    toast(message, ok) {
        ok = ok !== false;
        const $stack = $('#toast-stack');
        const $toast = $('<div class="toast" role="status" aria-live="polite" aria-atomic="true">')
            .addClass(ok ? 'is-ok' : 'is-error');
        const $body = $('<div class="toast-body">').appendTo($toast);
        $('<i aria-hidden="true">').addClass(ok ? 'bi bi-check-circle-fill' : 'bi bi-exclamation-circle-fill').appendTo($body);
        $('<div>').text(message).appendTo($body);
        $('<button type="button" class="btn-close" data-bs-dismiss="toast" aria-label="Close">').appendTo($body);
        $toast.appendTo($stack);
        const t = new bootstrap.Toast($toast[0], { delay: ok ? 4000 : 7000 });
        $toast.on('hidden.bs.toast', function () { $toast.remove(); });
        t.show();
    },

    // Toast shown on the next page load (for actions that reload the page)
    toastAfterReload(message) {
        try { sessionStorage.setItem('clinic:toast', message); } catch (e) { /* storage blocked - skip */ }
    },

    // Message under/next to a control. $el is an element with class "inline-msg".
    inline($el, message, ok) {
        $($el).removeClass('is-error is-ok').addClass(ok ? 'is-ok' : 'is-error')
              .attr('role', ok ? 'status' : 'alert').text(message || '');
    },

    // Success -> toast. Failure -> inline next to the action when $where is given,
    // otherwise the page-level message box under the page title.
    showAlert(message, ok, $where) {
        if (ok) { Clinic.toast(message, true); return; }
        if ($where && $($where).length) { Clinic.inline($where, message, false); return; }
        const $box = $('#ajax-alert');
        if ($box.length) {
            $box.removeClass('d-none alert-success').addClass('alert-danger').attr('role', 'alert').text(message);
            $box[0].scrollIntoView({ behavior: 'smooth', block: 'center' });
        } else {
            Clinic.toast(message, false);
        }
    },

    // Confirmation modal. Resolves when the user confirms; nothing happens on cancel.
    //   Clinic.confirm({ title, message, confirmText, cancelText, danger }).then(...)
    confirm(opts) {
        opts = opts || {};
        const d = $.Deferred();
        const $m = $('#confirm-modal');
        $m.find('.modal-title').text(opts.title || 'Are you sure?');
        $m.find('.confirm-message').text(opts.message || '');
        $m.find('.confirm-cancel').text(opts.cancelText || 'Go back');
        const $ok = $m.find('.confirm-ok').text(opts.confirmText || 'Confirm')
            .removeClass('btn-primary btn-danger').addClass(opts.danger === false ? 'btn-primary' : 'btn-danger');

        const modal = bootstrap.Modal.getOrCreateInstance($m[0]);
        let confirmed = false;
        $ok.off('click.confirm').on('click.confirm', function () { confirmed = true; modal.hide(); });
        $m.off('hidden.bs.modal.confirm').on('hidden.bs.modal.confirm', function () {
            if (confirmed) d.resolve(); else d.reject();
        });
        modal.show();
        return d.promise();
    },

    // ------------------------------------------------------------- formatting

    // "14:30" or "14:30:00" -> "2:30 PM"
    fmtTime(hhmm) {
        const parts = String(hhmm || '').split(':');
        const h = parseInt(parts[0], 10), m = parts[1] || '00';
        if (isNaN(h)) return hhmm;
        return ((h % 12) || 12) + ':' + m + ' ' + (h < 12 ? 'AM' : 'PM');
    },

    // "2026-11-25" -> "25/11/2026"
    fmtDate(iso) {
        const p = String(iso || '').split('-');
        return p.length === 3 ? p[2] + '/' + p[1] + '/' + p[0] : iso;
    },

    statusLabel(status) {
        return { CheckedIn: 'Checked in', NoShow: 'No-show', PartiallyPaid: 'Partly paid' }[status] || status;
    },

    statusBadge(status) {
        return $('<span class="status-badge">').addClass('status-' + String(status).toLowerCase())
            .text(Clinic.statusLabel(status));
    },

    // ------------------------------------------------------------------ slots

    // Loads free slots and renders them as chips inside $container, grouped
    // Morning (<12), Afternoon (12-17) and Evening (17+).
    // onPick(value, label) runs when the user picks one. Returns the jqXHR.
    loadSlots(doctorId, date, $container, onPick) {
        $container.empty().attr('aria-busy', 'false');
        if (!doctorId || !date) return null;

        $container.attr('aria-busy', 'true');
        const $skeleton = $('<div class="slot-chips" aria-hidden="true">');
        for (let i = 0; i < 6; i++) $('<span class="skeleton skeleton-chip">').appendTo($skeleton);
        $container.append($('<span class="visually-hidden">').text('Loading available times...'), $skeleton);

        return $.getJSON(Clinic.slotsUrl, { doctorId: doctorId, date: date })
            .done(function (slots) {
                $container.empty();
                if (slots.length === 0) {
                    Clinic.emptyState($container, 'bi-calendar-x', 'No free times on this day',
                        'Try another date - the doctor may be fully booked or not working that day.', true);
                    return;
                }
                const groups = { Morning: [], Afternoon: [], Evening: [] };
                slots.forEach(function (s) {
                    const h = parseInt(String(s.value).split(':')[0], 10);
                    groups[h < 12 ? 'Morning' : h < 17 ? 'Afternoon' : 'Evening'].push(s);
                });
                const icons = { Morning: 'bi-sunrise', Afternoon: 'bi-sun', Evening: 'bi-moon' };
                Object.keys(groups).forEach(function (name) {
                    if (groups[name].length === 0) return;
                    const $group = $('<div class="slot-group" role="group">').attr('aria-label', name);
                    $('<div class="slot-group-title">')
                        .append($('<i aria-hidden="true">').addClass('bi ' + icons[name]))
                        .append(document.createTextNode(name + ' (' + groups[name].length + ')'))
                        .appendTo($group);
                    const $chips = $('<div class="slot-chips">').appendTo($group);
                    groups[name].forEach(function (s) {
                        const label = Clinic.fmtTime(s.label);
                        $('<button type="button" class="slot-chip slot-btn" aria-pressed="false">')
                            .text(label)
                            .on('click', function () {
                                $container.find('.slot-btn').removeClass('active').attr('aria-pressed', 'false');
                                $(this).addClass('active').attr('aria-pressed', 'true');
                                onPick(s.value, label);
                            })
                            .appendTo($chips);
                    });
                    $group.appendTo($container);
                });
            })
            .fail(function (xhr) {
                $container.empty();
                $('<p class="inline-msg is-error mb-0" role="alert">')
                    .text('Could not load times. ' + Clinic.errorMessage(xhr)).appendTo($container);
            })
            .always(function () { $container.attr('aria-busy', 'false'); });
    },

    // Small empty state built safely (all text via .text()).
    emptyState($into, icon, title, text, compact) {
        const $e = $('<div class="empty-state">').toggleClass('is-compact', !!compact);
        $('<div class="empty-icon" aria-hidden="true">').append($('<i>').addClass('bi ' + icon)).appendTo($e);
        $('<div class="empty-title">').text(title).appendTo($e);
        if (text) $('<p class="empty-text">').text(text).appendTo($e);
        return $e.appendTo($into);
    }
};

// --------------------------------------------------------------------------
// Page-wide behaviour for normal (non-AJAX) forms
// --------------------------------------------------------------------------
$(function () {
    // Decorative icons (e.g. on teammates' pages) are hidden from screen readers when the
    // parent already has visible text. Icon-only controls must carry their own aria-label.
    $('i.bi:not([aria-hidden])').each(function () {
        if ($.trim($(this).parent().text()).length > 0) this.setAttribute('aria-hidden', 'true');
    });

    function updateCharacterCount(field) {
        const counter = field.parentElement.querySelector('[data-character-count]');
        if (!counter) return;
        const limit = Number(field.getAttribute('data-character-limit'));
        counter.textContent = field.value.length + ' / ' + limit + ' characters';
    }
    $('[data-character-limit]').each(function () {
        updateCharacterCount(this);
        this.addEventListener('input', () => updateCharacterCount(this));
    });

    // Confirmation for destructive form posts: <button data-confirm="..."> or <form data-confirm="...">
    $(document).on('submit', 'form', function (e) {
        const form = this;
        const submitter = (e.originalEvent && e.originalEvent.submitter) || null;
        const source = submitter && submitter.hasAttribute('data-confirm') ? submitter
                     : form.hasAttribute('data-confirm') ? form : null;

        if (source && form.dataset.confirmed !== '1') {
            e.preventDefault();
            Clinic.confirm({
                title: source.getAttribute('data-confirm-title') || 'Are you sure?',
                message: source.getAttribute('data-confirm'),
                confirmText: source.getAttribute('data-confirm-ok') || 'Confirm',
                danger: source.getAttribute('data-confirm-danger') !== 'false'
            }).then(function () {
                form.dataset.confirmed = '1';
                if (form.requestSubmit) form.requestSubmit(submitter || undefined);
                else { if (submitter && submitter.name) $('<input type="hidden">').attr('name', submitter.name).val(submitter.value).appendTo(form); form.submit(); }
            });
            return;
        }
        delete form.dataset.confirmed;

        // Loading state - after other handlers (e.g. client validation) had their say,
        // and after the browser has read the submit button's name/value.
        setTimeout(function () {
            if (e.isDefaultPrevented()) return;
            const $btn = submitter ? $(submitter) : $(form).find('button[type="submit"], button:not([type])').first();
            if ($btn.length && !$btn.is('[data-no-busy]')) Clinic.busy($btn, true, $btn.data('busyText') || 'Please wait...');
        }, 0);
    });

    // Keep the user's input when the server redirects back with an error.
    // <form data-keep-input="unique-key">: values are saved on submit and put back only if
    // the next page shows a server error (_Alerts renders [data-server-error]).
    // Anti-forgery tokens and hidden fields are never stored.
    const KEEP = 'clinic:keep:';
    $(document).on('submit', 'form[data-keep-input]', function () {
        const values = $(this).find('input:not([type=hidden]):not([type=password]), select, textarea').serializeArray();
        try { sessionStorage.setItem(KEEP + this.getAttribute('data-keep-input'), JSON.stringify(values)); } catch (e) { /* storage blocked */ }
    });
    const hadError = $('[data-server-error]').length > 0;
    $('form[data-keep-input]').each(function () {
        const key = KEEP + this.getAttribute('data-keep-input');
        let saved = null;
        try { saved = sessionStorage.getItem(key); sessionStorage.removeItem(key); } catch (e) { /* storage blocked */ }
        if (!saved || !hadError) return;
        const form = this;
        JSON.parse(saved).forEach(function (f) {
            $(form.elements[f.name]).val(f.value);
        });
    });

    // Show / Hide for password inputs:
    // <div class="password-field"><input type="password"><button data-password-toggle>Show</button></div>
    $(document).on('click', '[data-password-toggle]', function () {
        const $input = $(this).closest('.password-field').find('input').first();
        const show = $input.attr('type') === 'password';
        $input.attr('type', show ? 'text' : 'password');
        $(this).text(show ? 'Hide' : 'Show').attr('aria-pressed', show ? 'true' : 'false');
    });

    // Instant list filter (no page reload):
    //   <input data-list-filter="#users-table tbody tr">       text search over each row's text
    //   <button data-list-group="Doctor" data-list-target="#users-table tbody tr">  matches row[data-group]
    //   rows hidden by either filter stay hidden; [data-list-empty] shows when nothing matches.
    function applyListFilter(rowsSelector) {
        const $rows = $(rowsSelector);
        const text = ($('[data-list-filter="' + rowsSelector + '"]').val() || '').toString().trim().toLowerCase();
        const group = $('[data-list-target="' + rowsSelector + '"].active').attr('data-list-group') || '';
        let shown = 0;
        $rows.each(function () {
            const okText = !text || $(this).text().toLowerCase().indexOf(text) >= 0;
            const okGroup = !group || $(this).attr('data-group') === group;
            $(this).toggle(okText && okGroup);
            if (okText && okGroup) shown++;
        });
        $('[data-list-empty="' + rowsSelector + '"]').prop('hidden', shown > 0);
        $('[data-list-count="' + rowsSelector + '"]').text(shown);
    }
    $(document).on('input', '[data-list-filter]', function () { applyListFilter($(this).attr('data-list-filter')); });
    $(document).on('click', '[data-list-group]', function () {
        const target = $(this).attr('data-list-target');
        $('[data-list-target="' + target + '"]').removeClass('active').attr('aria-pressed', 'false');
        $(this).addClass('active').attr('aria-pressed', 'true');
        applyListFilter(target);
    });

    // Coming back with the browser's Back button must not leave buttons spinning
    $(window).on('pageshow', function () {
        $('.btn.is-busy').each(function () { Clinic.busy($(this), false); });
    });

    try {
        const pending = sessionStorage.getItem('clinic:toast');
        if (pending) { sessionStorage.removeItem('clinic:toast'); Clinic.toast(pending, true); }
    } catch (e) { /* storage blocked */ }

    // Server messages after a redirect (TempData) also appear as toasts
    $('[data-toast]').each(function () {
        Clinic.toast($(this).attr('data-toast'), $(this).attr('data-toast-ok') !== 'false');
    });
});

// Phone fields: people type "012-345 6789", but the server only accepts digits (and a leading +).
// Remove spaces and dashes when the field is left and just before the form is checked/sent.
(function () {
    function tidy(input) { if (input.value) input.value = input.value.replace(/[\s-]/g, ''); }
    document.addEventListener('change', function (e) {
        if (e.target.matches && e.target.matches('input[type="tel"]')) tidy(e.target);
    }, true);
    document.addEventListener('submit', function (e) {
        e.target.querySelectorAll('input[type="tel"]').forEach(tidy);
    }, true);
    document.querySelectorAll('form input[type="tel"]').forEach(tidy);   // values from the database
})();
