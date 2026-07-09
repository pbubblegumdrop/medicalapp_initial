document.addEventListener('DOMContentLoaded', function () {
    const navToggle = document.querySelector('.nav-toggle');
    const navLinks = document.querySelector('.nav-links');
    const dropdowns = document.querySelectorAll('.dropdown');

    // Toggle mobile navigation menu
    if (navToggle && navLinks) {
        navToggle.addEventListener('click', function (e) {
            e.stopPropagation();
            navLinks.classList.toggle('show');
        });
    }

    // Handle dropdown toggling on click (particularly important for mobile/tablets)
    dropdowns.forEach(dropdown => {
        const toggle = dropdown.querySelector('.dropdown-toggle');
        if (toggle) {
            toggle.addEventListener('click', function (e) {
                // Only intercept clicks if we are on a mobile viewport or if explicitly clicked
                if (window.innerWidth <= 992) {
                    e.preventDefault();
                    e.stopPropagation();

                    // Close other dropdowns
                    dropdowns.forEach(d => {
                        if (d !== dropdown) {
                            d.classList.remove('active');
                        }
                    });

                    dropdown.classList.toggle('active');
                }
            });
        }
    });

    // Close menus when clicking outside
    document.addEventListener('click', function (e) {
        if (navLinks && navLinks.classList.contains('show') && !navLinks.contains(e.target) && !navToggle.contains(e.target)) {
            navLinks.classList.remove('show');
        }
        
        dropdowns.forEach(d => {
            if (!d.contains(e.target)) {
                d.classList.remove('active');
            }
        });
    });
});
