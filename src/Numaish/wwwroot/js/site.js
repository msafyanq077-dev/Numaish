// Numaish — progressive enhancement (CSP-clean, zero console noise).
(() => {
    "use strict";

    // Upload & Edit Artwork: toggle Fixed Price input when Contact for Price is selected.
    const priceTypeSelect = document.getElementById("priceTypeSelect");
    const fixedPriceGroup = document.getElementById("fixedPriceGroup");
    const priceInput = document.getElementById("priceInput");

    if (priceTypeSelect && fixedPriceGroup && priceInput) {
        const syncPriceState = () => {
            const isContact = priceTypeSelect.value === "ContactForPrice";
            fixedPriceGroup.classList.toggle("is-hidden", isContact);
            priceInput.disabled = isContact;
            if (isContact) {
                priceInput.value = "";
            }
        };

        priceTypeSelect.addEventListener("change", syncPriceState);
        syncPriceState();
    }

    // Upload Artwork: populate cover-photo dropdown from selected files.
    const imagesInput = document.getElementById("artworkImagesInput");
    const primarySelect = document.getElementById("primaryImageSelect");

    if (imagesInput && primarySelect) {
        imagesInput.addEventListener("change", () => {
            const files = imagesInput.files;
            primarySelect.innerHTML = "";

            if (!files || files.length === 0) {
                const opt = document.createElement("option");
                opt.value = "0";
                opt.textContent = "First photo";
                primarySelect.appendChild(opt);
                return;
            }

            const count = Math.min(files.length, 5);
            for (let i = 0; i < count; i++) {
                const opt = document.createElement("option");
                opt.value = String(i);
                opt.textContent = `Photo ${i + 1}: ${files[i].name}`;
                primarySelect.appendChild(opt);
            }
        });
    }

    // Dashboard: confirm destructive actions without inline onclick handlers.
    document.querySelectorAll("form[data-confirm-message]").forEach((form) => {
        form.addEventListener("submit", (event) => {
            const message = form.getAttribute("data-confirm-message");
            if (message && !window.confirm(message)) {
                event.preventDefault();
            }
        });
    });
})();
