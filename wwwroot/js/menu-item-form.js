(() => {
    "use strict";

    // Image preview
    const imageInput = document.getElementById("imageInput");
    const previewContainer = document.getElementById("imagePreviewContainer");
    const imagePreview = document.getElementById("imagePreview");

    if (
        imageInput instanceof HTMLInputElement &&
        previewContainer instanceof HTMLDivElement &&
        imagePreview instanceof HTMLImageElement
    ) {
        imageInput.addEventListener("change", () => {
            const file = imageInput.files?.[0];

            if (file) {
                imagePreview.src = URL.createObjectURL(file);
                previewContainer.style.display = "block";
            } else {
                imagePreview.removeAttribute("src");
                previewContainer.style.display = "none";
            }
        });
    }

    // Serving options
    const optionsContainer = document.getElementById("optionsContainer");
    const addOptionButton = document.getElementById("addOptionButton");
    const noOptionsMessage = document.getElementById("noOptionsMessage");

    if (!(optionsContainer instanceof HTMLDivElement)) {
        return;
    }

    function updateOptionIndexes() {
        const rows = optionsContainer.querySelectorAll(".menu-option-row");

        rows.forEach((element, index) => {
            if (!(element instanceof HTMLDivElement)) {
                return;
            }

            const row = element;
            row.dataset.index = String(index);

            const idInput = row.querySelector('input[name$=".Id"]');
            const orderInput = row.querySelector(".display-order-input");
            const nameInput = row.querySelector(".option-name");
            const priceInput = row.querySelector(".option-price");

            if (idInput instanceof HTMLInputElement) {
                idInput.name = `Options[${index}].Id`;
            }

            if (orderInput instanceof HTMLInputElement) {
                orderInput.name = `Options[${index}].DisplayOrder`;
                orderInput.value = String(index + 1);
            }

            if (nameInput instanceof HTMLInputElement) {
                nameInput.name = `Options[${index}].Name`;
            }

            if (priceInput instanceof HTMLInputElement) {
                priceInput.name = `Options[${index}].Price`;
            }
        });

        if (noOptionsMessage instanceof HTMLDivElement) {
            noOptionsMessage.style.display = rows.length === 0 ? "block" : "none";
        }
    }

    /** @param {HTMLDivElement} row */
    function attachRemoveButton(row) {
        const button = row.querySelector(".remove-option");

        if (!(button instanceof HTMLButtonElement)) {
            return;
        }

        button.addEventListener("click", () => {
            row.remove();
            updateOptionIndexes();
        });
    }

    function createOptionRow() {
        const index = optionsContainer.querySelectorAll(".menu-option-row").length;
        const row = document.createElement("div");

        row.className = "menu-option-row";
        row.innerHTML = `
            <input type="hidden"
                   name="Options[${index}].Id"
                   value="0" />

            <input type="hidden"
                   name="Options[${index}].DisplayOrder"
                   value="${index + 1}"
                   class="display-order-input" />

            <div class="option-field">
                <label>Option</label>
                <input type="text"
                       name="Options[${index}].Name"
                       class="premium-input option-name"
                       placeholder="Half, Full, Plate" />
            </div>

            <div class="option-field">
                <label>Price</label>
                <div class="price-wrapper">
                    <span class="currency-symbol">₹</span>
                    <input type="number"
                           name="Options[${index}].Price"
                           class="premium-input price-input option-price"
                           placeholder="0.00"
                           step="0.01"
                           min="0.01" />
                </div>
            </div>

            <button type="button" class="remove-option">Remove</button>
        `;

        optionsContainer.appendChild(row);
        attachRemoveButton(row);
        updateOptionIndexes();
    }

    if (addOptionButton instanceof HTMLButtonElement) {
        addOptionButton.addEventListener("click", createOptionRow);
    }

    optionsContainer.querySelectorAll(".menu-option-row").forEach((element) => {
        if (element instanceof HTMLDivElement) {
            attachRemoveButton(element);
        }
    });

    updateOptionIndexes();
})();
