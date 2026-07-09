$(document).ready(function () {
    // Toggle mobile navigation menu
    $('.nav-toggle').on('click', function (e) {
        e.stopPropagation();
        $('.nav-links').toggleClass('show');
    });

    // Handle dropdown toggling on click (all screen sizes)
    $('.dropdown-toggle').on('click', function (e) {
        e.preventDefault();
        e.stopPropagation();

        const $parent = $(this).parent('.dropdown');
        
        // Close other dropdowns
        $('.dropdown').not($parent).removeClass('active')
            .find('.dropdown-toggle').attr('aria-expanded', 'false');
        
        // Toggle current dropdown
        $parent.toggleClass('active');
        const isOpen = $parent.hasClass('active');
        $(this).attr('aria-expanded', isOpen ? 'true' : 'false');
    });

    // Close menus when clicking outside
    $(document).on('click', function (e) {
        if (!$(e.target).closest('.nav-links, .nav-toggle').length) {
            $('.nav-links').removeClass('show');
        }
        if (!$(e.target).closest('.dropdown').length) {
            $('.dropdown').removeClass('active')
                .find('.dropdown-toggle').attr('aria-expanded', 'false');
        }
    });
});
