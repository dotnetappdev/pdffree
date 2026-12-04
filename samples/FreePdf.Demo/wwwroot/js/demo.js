// Download and open generated PDFs. Blazor passes byte[] as a Uint8Array.
window.freePdfDemo = {
    blob(bytes) {
        return new Blob([bytes], { type: "application/pdf" });
    },
    download(fileName, bytes) {
        const url = URL.createObjectURL(this.blob(bytes));
        const a = document.createElement("a");
        a.href = url;
        a.download = fileName;
        document.body.appendChild(a);
        a.click();
        a.remove();
        setTimeout(() => URL.revokeObjectURL(url), 10000);
    },
    open(bytes) {
        const url = URL.createObjectURL(this.blob(bytes));
        window.open(url, "_blank");
        setTimeout(() => URL.revokeObjectURL(url), 60000);
    }
};
