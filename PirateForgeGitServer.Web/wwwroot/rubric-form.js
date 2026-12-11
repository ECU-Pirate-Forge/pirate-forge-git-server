(() => {
    const configure = form => {
        const mode = form.querySelector('input[name="RubricMode"]:checked')?.value;

        for (const section of form.querySelectorAll("[data-rubric-section]")) {
            const active = section.dataset.rubricSection === mode;
            section.hidden = !active;
            for (const control of section.querySelectorAll("[data-required-when-active]")) {
                control.required = active;
            }
        }
    };

    document.addEventListener("change", event => {
        if (event.target.matches('input[name="RubricMode"]')) {
            configure(event.target.closest("form"));
        }
    });

    document.addEventListener("click", event => {
        const form = event.target.closest("form");
        if (!form) {
            return;
        }

        if (event.target.closest("[data-add-rubric-criterion]")) {
            const section = event.target.closest('[data-rubric-section="new"]');
            const template = section.querySelector("[data-rubric-criterion-template]");
            const rows = section.querySelector("[data-rubric-criteria]");
            rows.append(template.content.cloneNode(true));
            configure(form);
        }

        if (event.target.closest("[data-remove-rubric-criterion]")) {
            const section = event.target.closest('[data-rubric-section="new"]');
            const row = event.target.closest(".rubric-criterion-row");
            const rows = section.querySelector("[data-rubric-criteria]");
            if (rows.children.length === 1) {
                for (const input of row.querySelectorAll("input")) {
                    input.value = "";
                }
            } else {
                row.remove();
            }
        }
    });

    for (const form of document.querySelectorAll("form")) {
        if (form.querySelector('input[name="RubricMode"]')) {
            configure(form);
        }
    }
})();
