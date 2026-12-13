// Demo checkout card fields stay in the browser and are never included in the payment request.
(function () {
    const method = document.querySelector('[data-payment-method]');
    const form = document.querySelector('form[action*="Checkout"]');
    const cardFields = document.querySelector('[data-card-fields]');
    if (!method || !form || !cardFields) return;

    const number = cardFields.querySelector('[data-card-number]');
    const expiry = cardFields.querySelector('[data-card-expiry]');
    const cvv = cardFields.querySelector('[data-card-cvv]');

    function setError(input, selector, message) {
        cardFields.querySelector(selector).textContent = message;
        input.setAttribute('aria-invalid', message ? 'true' : 'false');
    }

    function clearCardFields() {
        number.value = '';
        expiry.value = '';
        cvv.value = '';
        setError(number, '[data-card-number-error]', '');
        setError(expiry, '[data-card-expiry-error]', '');
        setError(cvv, '[data-card-cvv-error]', '');
    }

    function updateVisibility() {
        const cardSelected = method.value === 'Card';
        cardFields.hidden = !cardSelected;
        if (!cardSelected) clearCardFields();
    }

    function validateCard() {
        const digits = number.value.replace(/\D/g, '');
        const numberValid = digits.length >= 12 && digits.length <= 19;
        const now = new Date();
        const currentMonth = `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}`;
        const expiryValid = /^\d{4}-(0[1-9]|1[0-2])$/.test(expiry.value) && expiry.value >= currentMonth;
        const cvvValid = /^\d{3,4}$/.test(cvv.value);

        setError(number, '[data-card-number-error]', numberValid ? '' : 'Enter a valid card number.');
        setError(expiry, '[data-card-expiry-error]', expiryValid ? '' : 'Enter a valid expiry month that has not passed.');
        setError(cvv, '[data-card-cvv-error]', cvvValid ? '' : 'Enter the 3- or 4-digit security code.');

        if (!numberValid) number.focus();
        else if (!expiryValid) expiry.focus();
        else if (!cvvValid) cvv.focus();
        return numberValid && expiryValid && cvvValid;
    }

    number.addEventListener('input', function () {
        const digits = this.value.replace(/\D/g, '').slice(0, 19);
        this.value = digits.replace(/(.{4})/g, '$1 ').trim();
        setError(number, '[data-card-number-error]', '');
    });
    expiry.addEventListener('input', function () {
        setError(expiry, '[data-card-expiry-error]', '');
    });
    cvv.addEventListener('input', function () {
        this.value = this.value.replace(/\D/g, '').slice(0, 4);
        setError(cvv, '[data-card-cvv-error]', '');
    });

    method.addEventListener('change', updateVisibility);
    form.addEventListener('submit', function (event) {
        if (method.value === 'Card' && !validateCard()) {
            event.preventDefault();
            return;
        }
        clearCardFields();
    });

    updateVisibility();
})();
