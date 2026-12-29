// For browsers without file dialogs of their own for web apps, such as Firefox and Safari. Used by FilePickerPlatform.cs.
globalThis.FilePicker = {
    hasSaveDialog: () => "showSaveFilePicker" in globalThis,

    download: (name, content) => {
        const link = document.createElement("a");
        link.href = URL.createObjectURL(new Blob([content]));
        link.download = name;
        link.click();
        setTimeout(() => URL.revokeObjectURL(link.href), 60_000);
    },
};

// They open files with <input type="file">, and Uno 7.0 ignores its "cancel" event: the picker never returns.
// A "change" event without files counts as cancelled.
(() => {
    const click = HTMLInputElement.prototype.click;
    HTMLInputElement.prototype.click = function () {
        if (this.type === "file") {
            this.addEventListener("cancel", () => this.dispatchEvent(new Event("change")), { once: true });
        }
        click.call(this);
    };
})();
