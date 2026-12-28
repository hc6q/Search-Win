(() => {
  if (window.__searchPicking) return;
  window.__searchPicking = true;
  let previous, outline;
  function reset() {
    if (previous) previous.style.outline = outline;
  }
  function move(e) {
    reset();
    previous = e.target;
    outline = previous.style.outline;
    previous.style.outline = '3px solid #4581ff';
  }
  function end() {
    reset();
    window.__searchPicking = false;
    removeEventListener('mouseover', move, true);
    removeEventListener('click', click, true);
    removeEventListener('keydown', key, true);
  }
  function key(e) { if (e.key === 'Escape') end(); }
  function click(e) {
    e.preventDefault();
    e.stopImmediatePropagation();
    end();
    let node = e.target, path = [];
    while (node && node !== document.body && node !== document.documentElement) {
      if (/^[a-zA-Z_][\w-]*$/.test(node.id)) { path.unshift('#'+node.id); break; }
      const n = [...node.parentElement.children].indexOf(node)+1;
      path.unshift(node.localName+':nth-child('+n+')');
      node = node.parentElement;
    }
    if (path.length) chrome.webview.postMessage(path.join('>'));
  }
  addEventListener('mouseover', move, true);
  addEventListener('click', click, true);
  addEventListener('keydown', key, true);
})()
