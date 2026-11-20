document.addEventListener('submit', e => {
    const message = e.target.getAttribute('data-confirm');
    if (message && !window.confirm(message)) e.preventDefault();
});

// The admin shell loads only this file, so the sign-in password reveal lives here rather than in site.js.
document.querySelectorAll('[data-password-toggle]').forEach(button => {
    const input = document.getElementById(button.getAttribute('aria-controls'));
    if (!input) return;
    button.addEventListener('click', () => {
        const visible = input.type === 'password';
        input.type = visible ? 'text' : 'password';
        button.setAttribute('aria-label', visible ? 'Hide password' : 'Show password');
        button.setAttribute('aria-pressed', String(visible));
        const showIcon = button.querySelector('.show-password-icon');
        const hideIcon = button.querySelector('.hide-password-icon');
        // These are <svg>, so toggle the attribute: SVGElement has no .hidden property.
        if (showIcon) showIcon.toggleAttribute('hidden', visible);
        if (hideIcon) hideIcon.toggleAttribute('hidden', !visible);
    });
});
