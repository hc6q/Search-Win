// Runs at document creation, before page scripts. This reduces the surface
// exposed to ordinary scripts, but cannot isolate workers or every JS realm.
((rules) => {
    const ancestors = location.ancestorOrigins;
    const root = ancestors?.length ? ancestors[ancestors.length - 1] : location.origin;
    if (!/^https?:/.test(root)) return;
    if (!/^https?:$/.test(location.protocol) && !['about:blank','about:srcdoc','blob:'].some(prefix=>location.href.startsWith(prefix))) return;
    const host = new URL(root).hostname;
    const pixels = rules.pixels && !rules.pixels.includes(host);
    const fonts = rules.fonts && !rules.fonts.includes(host);
    if (!pixels && !fonts) return;

    function replace(proto, name, method) {
        if (!proto) return;
        const descriptor = Object.getOwnPropertyDescriptor(proto, name);
        if (!descriptor?.configurable || typeof descriptor.value !== 'function') return;
        Object.defineProperty(proto, name, { ...descriptor, value: method(descriptor.value) });
    }
    function blocked() {
        throw new DOMException('Pixel readback is disabled in Site Information.', 'SecurityError');
    }
    // Bound distinct font stacks measured from inline CSS and Canvas without
    // changing the layout engine's font choice or returning invented sizes.
    function limitFonts(realm) {
        const measured = new Set();
        const generic = new Set(['serif','sans-serif','monospace','system-ui','cursive','fantasy','math','ui-serif','ui-sans-serif','ui-monospace','ui-rounded']);
        const deny = () => { throw new realm.DOMException('Font enumeration restricted by Search.', 'NotAllowedError'); };
        function check(stack) {
            if (!stack) return;
            const key = stack.trim().toLowerCase();
            if (generic.has(key) || measured.has(key)) return;
            if (measured.size >= 24) {
                // A loaded document font remains usable even after the limit.
                const first = key.split(',')[0].trim().replace(/^['"]|['"]$/g, '');
                for (const face of realm.document.fonts)
                    if (face.status === 'loaded' && face.family.toLowerCase().replace(/^['"]|['"]$/g, '') === first) return;
                deny();
            }
            measured.add(key);
        }
        function checkElement(node) {
            if (node.hasAttribute('style')) check(node.style?.fontFamily);
        }
        for (const [proto, names] of [
            [realm.HTMLElement.prototype, ['offsetWidth','offsetHeight']],
            [realm.Element.prototype, ['clientWidth','clientHeight','scrollWidth','scrollHeight']]
        ]) {
            for (const name of names) {
                const prop = Object.getOwnPropertyDescriptor(proto,name);
                if (!prop?.configurable || !prop.get) continue;
                Object.defineProperty(proto,name,{...prop,get() {
                    checkElement(this);
                    return prop.get.call(this);
                }});
            }
        }
        for (const name of ['getBoundingClientRect','getClientRects'])
            replace(realm.Element.prototype, name, original => function () {
                checkElement(this);
                return original.apply(this,arguments);
            });

        const parsed = realm.document.createElement('span').style;
        let lastFont;
        function checkFont(font) {
            if (typeof font !== 'string') return;
            if (lastFont !== font) {
                parsed.font = '';
                parsed.font = font;
                lastFont = font;
            }
            check(parsed.fontFamily);
        }
        for (const proto of [realm.CanvasRenderingContext2D?.prototype,realm.OffscreenCanvasRenderingContext2D?.prototype])
            replace(proto,'measureText',original => function () {
                checkFont(this.font);
                return original.apply(this,arguments);
            });
        replace(realm.FontFaceSet?.prototype,'check',original => function (font) {
            checkFont(font);
            return original.apply(this,arguments);
        });
        replace(realm,'queryLocalFonts',()=>async function () { deny(); });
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

        if (fonts) limitFonts(realm);
        if (!pixels) return;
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
