(() => {
    if (window !== window.top) return;
    const send = chrome.webview.postMessage.bind(chrome.webview);
    let previous = false;
    function update() {
        let node = document.activeElement;
        while (node?.shadowRoot?.activeElement) node = node.shadowRoot.activeElement;
        // Embedded editors can be cross-origin. Leave editing chords to the
        // focused frame without accessing its document or any field values.
        const editing = !!node && (node.isContentEditable ||
            node.matches('iframe,frame,textarea,input:not([type]),[role="textbox"],[role="searchbox"]') ||
            (node.localName === 'input' && /^(text|search|tel|url|email|password|number)$/.test(node.type)));
        if (editing === previous) return;
        previous = editing;
        send(editing ? 'search-editor:on' : 'search-editor:off');
    }
    window.addEventListener('focusin', update, true);
    window.addEventListener('focusout', () => queueMicrotask(update), true);
    window.addEventListener('blur', () => setTimeout(update, 0), true);
    window.addEventListener('pageshow', () => { previous = false; update(); });
})();
