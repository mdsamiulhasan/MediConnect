// MediConnect shell interactions: responsive sidebar only.
// The menu tree itself is rendered on the server; this file never handles tokens.
(function () {
    "use strict";

    var body = document.body;
    var toggle = document.getElementById("sidebarToggle");
    var backdrop = document.getElementById("sidebarBackdrop");
    var sidebar = document.getElementById("appSidebar");

    function closeSidebar() {
        body.classList.remove("sidebar-open");
        if (toggle) {
            toggle.setAttribute("aria-expanded", "false");
        }
    }

    if (toggle) {
        toggle.addEventListener("click", function () {
            var isOpen = body.classList.toggle("sidebar-open");
            toggle.setAttribute("aria-expanded", isOpen ? "true" : "false");
        });
    }

    if (backdrop) {
        backdrop.addEventListener("click", closeSidebar);
    }

    if (sidebar) {
        sidebar.addEventListener("click", function (event) {
            var target = event.target;
            if (target && target.closest && target.closest("a.sidebar-link")) {
                closeSidebar();
            }
        });
    }

    document.addEventListener("keydown", function (event) {
        if (event.key === "Escape") {
            closeSidebar();
        }
    });

    window.addEventListener("resize", function () {
        if (window.innerWidth >= 992) {
            closeSidebar();
        }
    });
})();
