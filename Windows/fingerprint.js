// Runs at document creation, before page scripts. This reduces the surface
// exposed to ordinary scripts, but cannot isolate workers or every JS realm.
((exceptions) => {
    const ancestors = location.ancestorOrigins;
    const root = ancestors?.length ? ancestors[ancestors.length - 1] : location.origin;
    if (!/^https?:/.test(root)) return;
    if (!/^https?:$/.test(location.protocol) && !['about:blank','about:srcdoc','blob:'].some(prefix=>location.href.startsWith(prefix))) return;
    if (exceptions.includes(new URL(root).hostname)) return;

    function replace(proto, name, method) {
        if (!proto) return;
        const descriptor = Object.getOwnPropertyDescriptor(proto, name);
        if (!descriptor?.configurable || typeof descriptor.value !== 'function') return;
        Object.defineProperty(proto, name, { ...descriptor, value: method(descriptor.value) });
    }
    function blocked() {
        throw new DOMException('Pixel readback is disabled in Site Information.', 'SecurityError');
    }
    const seen = new WeakSet();
    function protect(realm) {
        // A same-origin empty or sandboxed frame can expose a separate set
        // of prototypes before its document-created script has run.
        if (!realm || !realm.document || seen.has(realm.document)) return;
        seen.add(realm.document);
        const frame = realm.HTMLIFrameElement?.prototype;
        for (const key of ['contentWindow', 'contentDocument']) {
            const descriptor = frame && Object.getOwnPropertyDescriptor(frame, key);
            if (!descriptor?.configurable || !descriptor.get) continue;
            Object.defineProperty(frame, key, { ...descriptor, get() {
                const result = descriptor.get.call(this);
                try { protect(key === 'contentWindow' ? result : result?.defaultView); }
                catch { /* Cross-origin documents remain isolated. */ }
                return result;
            }});
        }

        for (const proto of [realm.CanvasRenderingContext2D?.prototype, realm.OffscreenCanvasRenderingContext2D?.prototype])
            replace(proto, 'getImageData', () => blocked);
        for (const name of ['toDataURL', 'toBlob'])
            replace(realm.HTMLCanvasElement?.prototype, name, () => blocked);
        replace(realm.OffscreenCanvas?.prototype, 'convertToBlob', () => async function () { blocked(); });

        const debug = 'webgl_debug_renderer_info';
        for (const proto of [realm.WebGLRenderingContext?.prototype, realm.WebGL2RenderingContext?.prototype]) {
            replace(proto, 'readPixels', () => blocked);
            replace(proto, 'getExtension', original => function (name) {
                return String(name).toLowerCase() === debug ? null : original.apply(this, arguments);
            });
            replace(proto, 'getSupportedExtensions', original => function () {
                return original.call(this)?.filter(x => x.toLowerCase() !== debug) ?? null;
            });
        }
    }
    protect(window);
})
