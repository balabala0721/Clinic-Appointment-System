// Add user / Edit user (Views/UsersManagement).
//  - Shows the section for the chosen account type: [data-role-section="Patient" | "Doctor"].
//    The role comes from the checked radio [name=Role] (Add) or [data-current-role] (Edit).
//    Sections marked data-disable-when-hidden also disable their inputs while hidden, so they
//    are not sent (Edit: doctor fields for non-doctors - same as before the redesign).
//  - Qualifications: "Add another" adds a row, the X removes one (at least one row stays).
(function () {
    const form = document.querySelector('[data-user-form]');
    if (!form) return;

    function currentRole() {
        const radio = form.querySelector('input[name="Role"]:checked');
        if (radio) return radio.value;
        const fixed = form.querySelector('[data-current-role]');
        return fixed ? fixed.getAttribute('data-current-role') : '';
    }

    function showSections() {
        const role = currentRole();
        form.querySelectorAll('[data-role-section]').forEach(function (section) {
            const show = section.getAttribute('data-role-section') === role;
            section.hidden = !show;
            if (section.hasAttribute('data-disable-when-hidden')) {
                section.querySelectorAll('input, select, textarea, button').forEach(function (el) { el.disabled = !show; });
            }
        });
        const hint = form.querySelector('[data-role-hint]');
        if (hint) hint.hidden = !!role;
    }
    form.querySelectorAll('input[name="Role"]').forEach(function (r) { r.addEventListener('change', showSections); });
    showSections();

    // Add: an unticked account type would silently become "Patient" on the server - ask first.
    // Capture phase, so this runs before clinic.js shows the busy spinner.
    form.addEventListener('submit', function (e) {
        const radios = form.querySelectorAll('input[name="Role"]');
        const role = currentRole();
        if (radios.length > 0 && !role) {
            e.preventDefault();
            e.stopImmediatePropagation();
            const err = form.querySelector('[data-valmsg-for="Role"]');
            if (err) { err.textContent = 'Choose the type of account.'; err.classList.add('field-validation-error'); }
            radios[0].focus();
            radios[0].closest('section').scrollIntoView({ behavior: 'smooth', block: 'start' });
            return;
        }

        if (role === 'Doctor') {
            form.querySelectorAll('[data-repeat-list]').forEach(function (list) {
                const rows = Array.from(list.querySelectorAll('.repeat-row'));
                const inputs = rows.map(function (row) {
                    return row.querySelector('input[name="Qualifications"]');
                }).filter(Boolean);
                const hasQualification = inputs.some(function (input) {
                    return input.value.trim() !== '';
                });
                const qualificationMsg = form.querySelector('[data-repeat-msg]');

                if (qualificationMsg) {
                    qualificationMsg.textContent = hasQualification ? '' : 'A doctor needs at least one qualification.';
                }
                inputs.forEach(function (input) {
                    input.classList.toggle('is-invalid', !hasQualification && input.value.trim() === '');
                });

                rows.forEach(function (row, index) {
                    const input = inputs[index];
                    if (!input) return;

                    if (input.value.trim() === '') {
                        if (hasQualification || index > 0) row.remove();
                    } else {
                        input.value = input.value.trim();
                    }
                });
            });
        }
    }, true);
    form.addEventListener('change', function (e) {
        if (e.target.name !== 'Role') return;
        const err = form.querySelector('[data-valmsg-for="Role"]');
        if (err) err.textContent = '';
    });

    // ---- qualifications list
    const list = form.querySelector('[data-repeat-list]');
    const addBtn = form.querySelector('[data-repeat-add]');
    const msg = form.querySelector('[data-repeat-msg]');
    if (!list || !addBtn) return;

    function renumber() {
        list.querySelectorAll('.repeat-row').forEach(function (row, i) {
            row.querySelector('input').setAttribute('aria-label', 'Qualification ' + (i + 1));
            row.querySelector('[data-repeat-remove]').setAttribute('aria-label', 'Remove qualification ' + (i + 1));
        });
    }

    addBtn.addEventListener('click', function () {
        const row = list.querySelector('.repeat-row').cloneNode(true);
        const input = row.querySelector('input');
        input.value = '';
        list.appendChild(row);
        renumber();
        if (msg) msg.textContent = '';
        input.focus();
    });

    list.addEventListener('input', function () {
        const inputs = Array.from(list.querySelectorAll('input[name="Qualifications"]'));
        const hasQualification = inputs.some(function (input) {
            return input.value.trim() !== '';
        });
        if (msg && hasQualification) msg.textContent = '';
        inputs.forEach(function (input) {
            input.classList.toggle('is-invalid', !hasQualification && input.value.trim() === '');
        });
    });

    list.addEventListener('click', function (e) {
        const btn = e.target.closest('[data-repeat-remove]');
        if (!btn) return;
        const rows = list.querySelectorAll('.repeat-row');
        if (rows.length <= 1) {
            rows[0].querySelector('input').value = '';
            if (msg) msg.textContent = 'A doctor needs at least one qualification.';
            rows[0].querySelector('input').focus();
            return;
        }
        const row = btn.closest('.repeat-row');
        const next = row.nextElementSibling || row.previousElementSibling;
        row.remove();
        renumber();
        if (next) next.querySelector('input').focus();
    });
    renumber();
})();
