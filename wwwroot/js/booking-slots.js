function initBookingSlots(options) {
    const doctorField = document.querySelector(options.doctorSelector);
    const dateField = document.querySelector(options.dateSelector);
    const slotField = document.querySelector(options.slotSelector);
    const hiddenField = document.querySelector(options.hiddenSelector);
    const hintField = options.hintSelector ? document.querySelector(options.hintSelector) : null;

    if (!doctorField || !dateField || !slotField || !hiddenField) {
        return;
    }

    const loadSlots = async () => {
        const doctorId = doctorField.value;
        const date = dateField.value;
        hiddenField.value = '';

        if (!doctorId || !date) {
            slotField.innerHTML = '<option value="">Select a doctor and date first</option>';
            slotField.disabled = true;
            return;
        }

        slotField.disabled = true;
        slotField.innerHTML = '<option value="">Loading slots...</option>';

        try {
            const response = await fetch(`${options.slotsUrl}?doctorId=${doctorId}&date=${date}`);
            if (!response.ok) {
                throw new Error('Failed to load slots');
            }

            const slots = await response.json();
            if (!slots.length) {
                slotField.innerHTML = '<option value="">No available slots on this date</option>';
                if (hintField) {
                    hintField.textContent = 'Try another date or check the doctor\'s weekly schedule.';
                }
                return;
            }

            slotField.innerHTML = '<option value="">Select a time</option>';
            slots.forEach(slot => {
                const option = document.createElement('option');
                option.value = slot.value;
                option.textContent = slot.label;
                slotField.appendChild(option);
            });
            slotField.disabled = false;
            if (hintField) {
                hintField.textContent = `${slots.length} available slot(s) based on the doctor's clinic schedule.`;
            }
        } catch {
            slotField.innerHTML = '<option value="">Unable to load slots</option>';
        }
    };

    const syncHiddenDate = () => {
        hiddenField.value = slotField.value || '';
    };

    doctorField.addEventListener('change', loadSlots);
    dateField.addEventListener('change', loadSlots);
    slotField.addEventListener('change', syncHiddenDate);

    if (doctorField.value && dateField.value) {
        loadSlots();
    }
}
