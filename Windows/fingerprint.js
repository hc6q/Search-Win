// Runs at document creation, before page scripts. This reduces the surface
// exposed to ordinary scripts, but cannot isolate workers or every JS realm.
((exceptions) => {
    if (!/^https?:$/.test(location.protocol)) return;
    const ancestors = location.ancestorOrigins;
    const root = ancestors?.length ? ancestors[ancestors.length - 1] : location.origin;
    if (root !== 'null' && exceptions.includes(new URL(root).hostname)) return;

    function replace(proto, name, method) {
        if (!proto) return;
        const descriptor = Object.getOwnPropertyDescriptor(proto, name);
        if (!descriptor?.configurable || typeof descriptor.value !== 'function') return;
        Object.defineProperty(proto, name, { ...descriptor, value: method(descriptor.value) });
    }
    function blocked() {
        throw new DOMException('Pixel readback is disabled in Site Information.', 'SecurityError');
    }
    for (const proto of [window.CanvasRenderingContext2D?.prototype, window.OffscreenCanvasRenderingContext2D?.prototype])
        replace(proto, 'getImageData', () => blocked);
    for (const name of ['toDataURL', 'toBlob'])
        replace(window.HTMLCanvasElement?.prototype, name, () => blocked);
    replace(window.OffscreenCanvas?.prototype, 'convertToBlob', () => async function () { blocked(); });

    const debug = 'webgl_debug_renderer_info';
    for (const proto of [window.WebGLRenderingContext?.prototype, window.WebGL2RenderingContext?.prototype]) {
        replace(proto, 'readPixels', () => blocked);
        replace(proto, 'getExtension', original => function (name) {
            return String(name).toLowerCase() === debug ? null : original.apply(this, arguments);
        });
        replace(proto, 'getSupportedExtensions', original => function () {
            return original.call(this)?.filter(x => x.toLowerCase() !== debug) ?? null;
        });
    }
})
