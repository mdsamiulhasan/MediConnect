(function () {
    function getPrintUrl() {
        var link = document.getElementById('btnPrintAppointments');
        if (!link) return '';
        return link.getAttribute('data-print-url') || link.getAttribute('href') || '';
    }

    function printAppointments() {
        var link = document.getElementById('btnPrintAppointments');
        if (link && (link.classList.contains('disabled') || link.getAttribute('aria-disabled') === 'true')) {
            return;
        }

        var url = getPrintUrl();
        if (!url) {
            window.print();
            return;
        }

        var printWindow = window.open(url, '_blank');
        if (!printWindow) {
            window.location.href = url;
        }
    }

    window.mcPrintAppointments = printAppointments;

    document.addEventListener('DOMContentLoaded', function () {
        // Prevent disabled Print/PDF/Excel controls from navigating when the filtered list is empty.
        document.querySelectorAll('a.btn.disabled').forEach(function (link) {
            link.addEventListener('click', function (event) {
                event.preventDefault();
                event.stopPropagation();
            });
        });

        // Basic client-side guard; the server also validates the custom range.
        var customForm = document.getElementById('customRangeForm');
        if (customForm) {
            customForm.addEventListener('submit', function (event) {
                var from = document.getElementById('appointmentFromDate');
                var to = document.getElementById('appointmentToDate');
                if (from && to && from.value && to.value && from.value > to.value) {
                    event.preventDefault();
                    alert('From Date cannot be after To Date.');
                }
            });
        }
    });
})();
