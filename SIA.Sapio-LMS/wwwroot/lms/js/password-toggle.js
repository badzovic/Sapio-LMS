// Dodaje "oko" za prikaz/sakrivanje lozinke na svako
// polje <input type="password"> u aplikaciji.
//
// Polje se može isključiti atributom data-no-toggle.
(function () {
    // Ugrađene SVG ikone (ne zavise od Font Awesome kita).
    var EYE =
        '<svg xmlns="http://www.w3.org/2000/svg" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">' +
        '<path d="M1 12s4-8 11-8 11 8 11 8-4 8-11 8-11-8-11-8z"/><circle cx="12" cy="12" r="3"/></svg>';

    var EYE_OFF =
        '<svg xmlns="http://www.w3.org/2000/svg" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">' +
        '<path d="M17.94 17.94A10.07 10.07 0 0 1 12 20c-7 0-11-8-11-8a18.45 18.45 0 0 1 5.06-5.94"/>' +
        '<path d="M9.9 4.24A9.12 9.12 0 0 1 12 4c7 0 11 8 11 8a18.5 18.5 0 0 1-2.16 3.19"/>' +
        '<path d="M14.12 14.12a3 3 0 1 1-4.24-4.24"/><line x1="1" y1="1" x2="23" y2="23"/></svg>';

    function addToggle(input) {
        if (input.dataset.toggleReady === 'true' ||
            input.hasAttribute('data-no-toggle')) {
            return;
        }

        input.dataset.toggleReady = 'true';

        var wrapper = document.createElement('div');
        wrapper.className = 'password-toggle-wrap';
        input.parentNode.insertBefore(wrapper, input);
        wrapper.appendChild(input);

        var btn = document.createElement('button');
        btn.type = 'button';
        btn.className = 'password-toggle-btn';
        btn.setAttribute('aria-label', 'Prikaži lozinku');
        btn.setAttribute('title', 'Prikaži lozinku');
        btn.tabIndex = -1;
        btn.innerHTML = EYE;

        btn.addEventListener('click', function () {
            var show = input.type === 'password';
            input.type = show ? 'text' : 'password';

            var label = show ? 'Sakrij lozinku' : 'Prikaži lozinku';
            btn.setAttribute('aria-label', label);
            btn.setAttribute('title', label);
            btn.innerHTML = show
                ? EYE_OFF
                : EYE;

            input.focus();
        });

        wrapper.appendChild(btn);
    }

    function init() {
        var style = document.createElement('style');
        style.textContent =
            '.password-toggle-wrap{position:relative;}' +
            '.password-toggle-wrap input{padding-right:2.75rem !important;}' +
            '.password-toggle-btn{position:absolute;right:.5rem;top:50%;' +
            'transform:translateY(-50%);border:0;background:transparent;' +
            'color:#8392ab;padding:.25rem .4rem;cursor:pointer;line-height:0;z-index:5;display:flex;align-items:center;}' +
            '.password-toggle-btn:hover{color:#5e72e4;}';
        document.head.appendChild(style);

        document
            .querySelectorAll('input[type="password"]')
            .forEach(addToggle);
    }

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', init);
    } else {
        init();
    }
})();
