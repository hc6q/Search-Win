(() => {
    if (window !== top || location.origin !== "https://chromewebstore.google.com") return;
    // The store navigates between listings without reloading the document.
    const add = /^(?:add to (?:chrome|edge|microsoft edge)|usar no chrome|adicionar (?:ao|a) (?:chrome|edge|microsoft edge)|añadir a chrome|agregar a chrome|ajouter à chrome|hinzufügen|zu chrome hinzufügen|aggiungi a chrome)$/i;
    window.addEventListener("click", event => {
        if (!event.isTrusted || event.button !== 0 || !/^\/detail\/(?:[^/]+\/)?[a-p]{32}\/?$/.test(location.pathname)) return;
        const control = event.composedPath().find(el => el.matches?.('button,[role="button"]'));
        if (!control || control.disabled || control.getAttribute('aria-disabled') === 'true') return;
        if (![control.innerText,control.getAttribute("aria-label")].some(label => label && add.test(label.trim().replace(/\s+/g," ")))) return;
        if (!window.chrome?.webview?.postMessage) return;
        event.preventDefault();
        event.stopImmediatePropagation();
        window.chrome.webview.postMessage("search-store-install");
    }, true);
})();
