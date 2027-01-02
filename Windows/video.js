// Per-document controls. Private exceptions are supplied by the owning tab only.
((disabled, automatic) => {
  if (window !== top || !/^https?:$/.test(location.protocol)) return;
  const key = Symbol.for('Search.videoControls');
  if (typeof window[key] === 'function') window[key]();
  if (!disabled && !automatic) return;
  const changed = new Set();
  let floating, busy = false, disposed = false;
  function restrict(v) {
    if (v.disablePictureInPicture) return;
    v.disablePictureInPicture = true;
    changed.add(v);
  }
  async function check(v) {
    if (disposed || busy || document.hidden || document.fullscreenElement) return;
    if (floating && document.pictureInPictureElement !== floating) floating = null;
    const box = v.getBoundingClientRect();
    if (box.width < 120 || box.height < 70) return;
    busy = true;
    try {
      if (floating === v && box.bottom > 0 && box.top < innerHeight) {
        await document.exitPictureInPicture();
        floating = null;
      } else if (!document.pictureInPictureElement && !v.disablePictureInPicture &&
                 !v.paused && !v.ended && box.bottom <= 0 && navigator.userActivation.isActive) {
        await v.requestPictureInPicture();
        // Intersection callbacks can arrive while the native PiP request
        // is pending. Recheck the viewport before claiming this window.
        if (document.pictureInPictureElement !== v) return;
        const latest = v.getBoundingClientRect();
        if (disposed || !v.isConnected || (latest.bottom > 0 && latest.top < innerHeight))
          await document.exitPictureInPicture();
        else floating = v;
      }
    } catch { /* WebView2 may require a more recent user activation. */ }
    finally { busy = false; }
  }
  const visibility = disabled ? null : new IntersectionObserver(entries => {
    for (const entry of entries) check(entry.target);
  });
  function register(v) { if (disabled) restrict(v); else visibility.observe(v); }
  function scan(node, add) {
    if (node.nodeType !== 1) return;
    function visit(v) {
      if (add) register(v);
      else {
        visibility?.unobserve(v);
        if (changed.delete(v)) v.disablePictureInPicture = false;
      }
    }
    if (node.matches('video')) visit(node);
    node.querySelectorAll('video').forEach(visit);
  }
  const changes = new MutationObserver(records => {
    for (const change of records) {
      change.removedNodes.forEach(n => scan(n,false));
      change.addedNodes.forEach(n => scan(n,true));
    }
  });
  changes.observe(document,{subtree:true,childList:true});
  document.querySelectorAll('video').forEach(register);
  if (disabled && document.pictureInPictureElement) document.exitPictureInPicture().catch(()=>{});
  window[key] = () => {
    disposed = true;
    changes.disconnect();
    visibility?.disconnect();
    for (const v of changed) v.disablePictureInPicture = false;
    if (floating && document.pictureInPictureElement===floating) document.exitPictureInPicture().catch(()=>{});
    delete window[key];
  };
})
