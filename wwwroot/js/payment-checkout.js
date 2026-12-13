// Demo card details remain in the browser; saving sends only display metadata, never a PAN or CVV.
(function () {
    const method = document.querySelector('[data-payment-method]');
    const form = document.querySelector('form[action*="Checkout"]');
    const cardFields = document.querySelector('[data-card-fields]');
    const savedCardSelect = document.querySelector('[data-saved-card-select]');
    const savedCard = document.querySelector('[data-saved-card]');
    const saveCard = document.querySelector('[data-save-card]');
    if (!method || !form || !cardFields || !savedCardSelect || !savedCard || !saveCard) return;

    const number = cardFields.querySelector('[data-card-number]');
    const expiry = cardFields.querySelector('[data-card-expiry]');
    const expiryMonthSelect = cardFields.querySelector('[data-card-expiry-month-select]');
    const expiryYearSelect = cardFields.querySelector('[data-card-expiry-year-select]');
    const cvv = cardFields.querySelector('[data-card-cvv]');
    const brandField = form.querySelector('[data-card-brand]');
    const lastFourField = form.querySelector('[data-card-last-four]');
    const expiryMonthField = form.querySelector('[data-card-expiry-month]');
    const expiryYearField = form.querySelector('[data-card-expiry-year]');

    function setError(input, selector, message) {
        cardFields.querySelector(selector).textContent = message;
        input.setAttribute('aria-invalid', message ? 'true' : 'false');
    }

    function clearCardFields() {
        number.value = '';
        expiry.value = '';
        expiryMonthSelect.value = '';
        expiryYearSelect.value = '';
        cvv.value = '';
        setError(number, '[data-card-number-error]', '');
        setError(expiry, '[data-card-expiry-error]', '');
        setError(cvv, '[data-card-cvv-error]', '');
    }

    function clearMetadata() {
        brandField.value = '';
        lastFourField.value = '';
        expiryMonthField.value = '';
        expiryYearField.value = '';
    }

    function updateVisibility() {
        const cardSelected = method.value === 'Card';
        const usingSavedCard = cardSelected && savedCard.value !== '';
        savedCardSelect.hidden = !cardSelected || savedCard.options.length < 2;
        cardFields.hidden = !cardSelected || usingSavedCard;
        if (!cardSelected || usingSavedCard) {
            clearCardFields();
            saveCard.checked = false;
        }
        if (!cardSelected || usingSavedCard) clearMetadata();
    }

    function getCardBrand(digits) {
        if (/^4/.test(digits)) return 'Visa';
        const firstTwo = Number(digits.slice(0, 2));
        const firstFour = Number(digits.slice(0, 4));
        if ((firstTwo >= 51 && firstTwo <= 55) || (firstFour >= 2221 && firstFour <= 2720)) return 'Mastercard';
        return '';
    }

    function validateCard() {
        const digits = number.value.replace(/\D/g, '');
        const numberValid = digits.length >= 12 && digits.length <= 19;
        const now = new Date();
        const currentMonth = `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}`;
        const expiryValid = /^\d{4}-(0[1-9]|1[0-2])$/.test(expiry.value) && expiry.value >= currentMonth;
        const cvvValid = /^\d{3,4}$/.test(cvv.value);

        setError(number, '[data-card-number-error]', numberValid ? '' : 'Enter a valid card number.');
        setError(expiry, '[data-card-expiry-error]', expiryValid ? '' : 'Choose an expiry month and year that have not passed.');
        setError(cvv, '[data-card-cvv-error]', cvvValid ? '' : 'Enter the 3- or 4-digit security code.');

        if (!numberValid) number.focus();
        else if (!expiryValid) expiryMonthSelect.focus();
        else if (!cvvValid) cvv.focus();
        return numberValid && expiryValid && cvvValid;
    }

    number.addEventListener('input', function () {
        const digits = this.value.replace(/\D/g, '').slice(0, 19);
        this.value = digits.replace(/(.{4})/g, '$1 ').trim();
        setError(number, '[data-card-number-error]', '');
    });
    function syncExpiry() {
        expiry.value = expiryMonthSelect.value && expiryYearSelect.value
            ? expiryYearSelect.value + '-' + expiryMonthSelect.value
            : '';
        setError(expiry, '[data-card-expiry-error]', '');
    }
    expiryMonthSelect.addEventListener('change', syncExpiry);
    expiryYearSelect.addEventListener('change', syncExpiry);
    cvv.addEventListener('input', function () {
        this.value = this.value.replace(/\D/g, '').slice(0, 4);
        setError(cvv, '[data-card-cvv-error]', '');
    });

    method.addEventListener('change', updateVisibility);
    savedCard.addEventListener('change', updateVisibility);
    form.addEventListener('submit', function (event) {
        clearMetadata();
        if (method.value !== 'Card' || savedCard.value !== '') {
            clearCardFields();
            return;
        }
        if (!validateCard()) {
            event.preventDefault();
            return;
        }
        if (saveCard.checked) {
            const digits = number.value.replace(/\D/g, '');
            const brand = getCardBrand(digits);
            if (!brand) {
                event.preventDefault();
                setError(number, '[data-card-number-error]', 'Only Visa or Mastercard can be saved in the demo.');
                number.focus();
                return;
            }
            const [year, month] = expiry.value.split('-');
            brandField.value = brand;
            lastFourField.value = digits.slice(-4);
            expiryMonthField.value = month;
            expiryYearField.value = year;
        }
        clearCardFields();
    });

    updateVisibility();
})();
