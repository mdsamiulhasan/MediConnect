// MediConnect shell interactions: responsive sidebar + mobile public navigation.
// The menu tree itself is rendered on the server; this file never handles tokens.
(function () {
    "use strict";

    var body = document.body;
    var toggle = document.getElementById("sidebarToggle");
    var backdrop = document.getElementById("sidebarBackdrop");
    var sidebar = document.getElementById("appSidebar");

    var publicToggle = document.getElementById("publicNavToggle");
    var publicPanel = document.getElementById("appPublicNavPanel");
    var publicBackdrop = document.getElementById("publicNavBackdrop");

    function closeSidebar() {
        body.classList.remove("sidebar-open");
        if (toggle) {
            toggle.setAttribute("aria-expanded", "false");
        }
    }

    function closePublicNav() {
        body.classList.remove("public-nav-open");
        if (publicToggle) {
            publicToggle.setAttribute("aria-expanded", "false");
        }
        if (publicPanel) {
            publicPanel.hidden = true;
        }
    }

    function openPublicNav() {
        if (!publicPanel) return;
        closeSidebar();
        publicPanel.hidden = false;
        body.classList.add("public-nav-open");
        if (publicToggle) {
            publicToggle.setAttribute("aria-expanded", "true");
        }
    }

    if (toggle) {
        toggle.addEventListener("click", function () {
            closePublicNav();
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

    if (publicToggle && publicPanel) {
        publicToggle.addEventListener("click", function (event) {
            event.stopPropagation();
            if (publicPanel.hidden) {
                openPublicNav();
            } else {
                closePublicNav();
            }
        });

        publicPanel.addEventListener("click", function (event) {
            var target = event.target;
            if (target && target.closest && target.closest("a")) {
                closePublicNav();
            }
        });

        document.addEventListener("click", function (event) {
            if (publicPanel.hidden) return;
            var target = event.target;
            if (target && ((publicPanel.contains && publicPanel.contains(target)) || (publicToggle.contains && publicToggle.contains(target)))) {
                return;
            }
            closePublicNav();
        });
    }

    if (publicBackdrop) {
        publicBackdrop.addEventListener("click", closePublicNav);
    }

    document.addEventListener("keydown", function (event) {
        if (event.key === "Escape") {
            closeSidebar();
            closePublicNav();
        }
    });

    window.addEventListener("resize", function () {
        if (window.innerWidth >= 992) {
            closeSidebar();
            closePublicNav();
        }
    });
})();
