// The header menus are <details> elements, which stay open until their heading is clicked again. Close them
// on a click or focus elsewhere, on Escape, and when a link in them is followed. The listeners are on the
// document, so they keep working when Blazor replaces the page.
(function () {
    const openMenus = () => document.querySelectorAll("details.menu[open], details.mobile-nav[open]");

    function closeAllBut(target) {
        openMenus().forEach(menu => {
            if (!menu.contains(target)) {
                menu.open = false;
            }
        });
    }

    document.addEventListener("pointerdown", e => closeAllBut(e.target));
    document.addEventListener("focusin", e => closeAllBut(e.target));

    document.addEventListener("click", e => {
        if (e.target.closest("details.menu a, details.mobile-nav a")) {
            closeAllBut(null);
        }
    });

    document.addEventListener("keydown", e => {
        if (e.key === "Escape") {
            openMenus().forEach(menu => {
                const hadFocus = menu.contains(document.activeElement);
                menu.open = false;
                if (hadFocus) {
                    menu.querySelector("summary").focus();
                }
            });
        }
    });
})();

// The show and hide button beside a password box.
document.addEventListener("click", e => {
    const button = e.target.closest("button[data-toggle-password]");
    const input = button && document.getElementById(button.dataset.togglePassword);
    if (input) {
        const show = input.type === "password";
        input.type = show ? "text" : "password";
        button.textContent = show ? button.dataset.hide : button.dataset.show;
        button.setAttribute("aria-pressed", String(show));
    }
});
