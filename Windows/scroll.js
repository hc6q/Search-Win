// Report only settled positions. Private views never register this script.
(() => {
  if (window !== top || !/^https?:$/.test(location.protocol)) return;
  const save = () => chrome.webview.postMessage('search-scroll:' + Math.round(scrollY));
  addEventListener('scrollend', save, {passive:true});
  document.addEventListener('visibilitychange', () => {
    if (document.hidden) save();
  });
  // KeptScroll.swift preserves sites using manual restoration in the back-forward cache.
  let kept;
  addEventListener('pagehide', e => {
    kept = e.persisted && history.scrollRestoration === 'manual' ? [scrollX,scrollY] : null;
  });
  addEventListener('pageshow', e => {
    if (e.persisted && kept && !scrollX && !scrollY) scrollTo(...kept);
    kept = null;
  });
})();
