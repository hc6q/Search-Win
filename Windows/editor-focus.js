(() => {
    if (window !== window.top) return;
    const send = chrome.webview.postMessage.bind(chrome.webview);
    let previous = false;
    // Focus changes between siblings in one shadow tree can be invisible
    // outside it. Observe only roots reached by focus, without retaining them.
    const observed = new WeakSet();
    function afterBlur() { queueMicrotask(update); }
    function observe(root) {
        if (observed.has(root)) return;
        observed.add(root);
        root.addEventListener('focusin', update, true);
        root.addEventListener('focusout', afterBlur, true);
    }
    function update() {
        let node = document.activeElement;
        while (node?.shadowRoot) {
            const root = node.shadowRoot;
            observe(root);
            if (!root.activeElement) break;
            node = root.activeElement;
        }
        // Embedded editors can be cross-origin. Leave editing chords to the
        // focused frame without accessing its document or any field values.
        const editing = !!node && (node.isContentEditable ||
            node.matches('iframe,frame,textarea,input:not([type]),[role="textbox"],[role="searchbox"]') ||
            (node.localName === 'input' && /^(text|search|tel|url|email|password|number)$/.test(node.type)));
        if (editing === previous) return;
        previous = editing;
        send(editing ? 'search-editor:on' : 'search-editor:off');
    }
    observe(window);
    window.addEventListener('blur', () => setTimeout(update, 0), true);
    window.addEventListener('pageshow', () => { previous = false; update(); });
})();
