// Installed only in a separate WebView2 script world. Match prefixes of
// configured shortcuts, never post typed text or the map to the page.
(entries => {
  if (window !== top || !/^https?:$/.test(location.protocol)) return;
  globalThis.stopSearchReplacements?.();
  if (!entries.length) return;
  const phrases = new Map(entries);
  const prefixes = new Set();
  for (const [key] of entries)
    for (let i=1; i<=key.length; ++i) prefixes.add(key.slice(0,i));
  const abort = new AbortController();
  const options = {capture:true,signal:abort.signal};
  let prefix='', expires=0, field=null, timer;
  const clear = () => {
    clearTimeout(timer);
    prefix=''; field=null; expires=0;
  };
  globalThis.stopSearchReplacements = () => { clear(); abort.abort(); };
  for (const event of ['blur','pointerdown','paste','cut','drop','compositionstart'])
    addEventListener(event,clear,options);
  function eligible(el) {
    if (!(el instanceof HTMLElement) || el !== document.activeElement ||
        el.spellcheck || el.closest('[autocomplete],[aria-secret=true]')) return false;
    return el instanceof HTMLTextAreaElement || (el instanceof HTMLInputElement && el.type==='text')
      || el.isContentEditable;
  }
  addEventListener('keydown', e => {
    if (!e.isTrusted || e.isComposing || e.ctrlKey || e.metaKey || e.altKey ||
        e.defaultPrevented || !eligible(e.target)) { clear(); return; }
    if (field!==e.target || performance.now()>expires) clear();
    if (e.key==='Shift') return;
    if (e.key!==' ' && e.key!=='Enter') {
      if (e.key.length!==1 || !prefixes.has(prefix+e.key)) { clear(); return; }
      prefix+=e.key;
      field=e.target;
      expires=performance.now()+2000;
      clearTimeout(timer);
      timer=setTimeout(clear,2000);
      return;
    }
    const word=prefix, phrase=phrases.get(word), el=field;
    clear();
    if (!phrase || !el) return;
    const endsWord = s => s.endsWith(word) && (s.length===word.length || /\s/.test(s.at(-1-word.length)));
    if (el.isContentEditable) {
      const sel=getSelection(), node=sel?.anchorNode, end=sel?.anchorOffset;
      if (!sel?.isCollapsed || node?.nodeType!==3 || !el.contains(node) || !endsWord(node.data.slice(0,end))) return;
      sel.setBaseAndExtent(node,end-word.length,node,end);
      if(!document.execCommand('insertText',false,phrase)) sel.collapse(node,end);
    } else {
      const end=el.selectionEnd;
      if (el.selectionStart!==end || !endsWord(el.value.slice(0,end)) ||
          (el.maxLength>=0 && el.value.length-word.length+phrase.length>el.maxLength)) return;
      el.setSelectionRange(end-word.length,end);
      if (!document.execCommand('insertText',false,phrase)) el.setSelectionRange(end,end);
    }
  },options);
})
