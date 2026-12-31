from pathlib import Path
from playwright.sync_api import sync_playwright
import shutil
root = Path(__file__).resolve().parents[1]
with sync_playwright() as p:
    browser = p.chromium.launch(args=['--apps-gallery-url=https://fixture.invalid/'], executable_path=shutil.which('chromium'))
    page = browser.new_page()
    page.set_content('<title>Example</title><nav>Menu</nav><article><h1>Example</h1>'+('<p>'+'Reading text. '*100+'</p>')*5+'</article>')
    assert page.evaluate((root/'reader.js').read_text()) == 'read'
    assert page.locator('#office-reader').count() == 1
    assert page.locator('nav').count() == 0
    assert 'Reading text.' in page.locator('#office-reader').inner_text()
    page.set_content('<main id="main"><aside>ad</aside><article>keep</article></main>')
    page.evaluate('window.chrome.webview={postMessage:s=>window.selector=s}')
    js=(root/'picker.js').read_text()
    page.evaluate(js)
    page.keyboard.press('Escape')
    page.locator('aside').click()
    assert page.evaluate('window.selector') is None
    page.evaluate(js)
    page.locator('aside').click()
    assert page.evaluate('document.querySelector(window.selector).textContent') == 'ad'
    page = browser.new_page()
    page.route('**/*', lambda route: route.fulfill(content_type='text/html', body='<button><span>Usar no Chrome</span></button>'))
    page.add_init_script(script="window.calls=[];window.chrome.webview={postMessage:s=>calls.push(s)};" + (root/'store.js').read_text() + "\n;window.addEventListener('click',()=>calls.push('site'));")
    for host in ['example.org', 'chromewebstore.google.com']:
        page.goto('https://' + host + '/detail/test/' + 'a'*32)
        page.locator('span').click()
        expected = 'site' if host == 'example.org' else 'search-store-install'
        assert page.evaluate('calls') == [expected]
    page.evaluate("document.querySelector('button').click();history.pushState(null,'','/detail/test/invalid')")
    page.locator('span').click()
    assert page.evaluate('calls') == [expected,'site','site']
    page.evaluate("history.pushState(null,'','/detail/test/'+'b'.repeat(32));document.querySelector('span').innerText='Add to Chrome'")
    page.locator('span').click()
    assert page.evaluate('calls') == [expected,'site','site',expected]
    page.goto('https://example.org/media')
    page.set_content('<video id="kept" disablepictureinpicture></video><video id="one"></video>')
    control=(root/'video.js').read_text()
    page.evaluate(control+'(true,false)')
    page.evaluate("document.body.append(document.createElement('video'))")
    page.wait_for_function("Array.from(document.querySelectorAll('video')).every(v=>v.disablePictureInPicture)")
    page.evaluate(control+'(false,false)')
    assert page.evaluate("Array.from(document.querySelectorAll('video'),v=>v.disablePictureInPicture)")==[True,False,False]
    page.evaluate(control+'(false,true)')
    page.evaluate(control+'(false,false)')
    script = (root/'replacements.js').read_text()
    cdp = page.context.new_cdp_session(page)
    cdp.send("Page.enable")
    cdp.send("Page.addScriptToEvaluateOnNewDocument", {"source":script+'([["omw","On my way!"]]);', "worldName":"SearchTextReplacements", "runImmediately":True})
    page.route("**/editor",lambda route: route.fulfill(content_type="text/html",body='<textarea spellcheck="false"></textarea><input type=password spellcheck="false"><div contenteditable spellcheck="false"></div>'))
    page.goto("https://example.org/editor")
    assert page.evaluate("typeof window.stopSearchReplacements")=="undefined"
    area=page.locator('textarea')
    area.press_sequentially('omw ')
    assert area.input_value()=='On my way! '
    area.fill("omw")
    area.press("Space")
    assert area.input_value()=="omw "
    page.locator('input').press_sequentially('omw ')
    assert page.locator('input').input_value()=='omw '
    page.locator('div').press_sequentially('omw ')
    assert page.locator('div').inner_text().strip()=='On my way!'
    cdp.send("Page.addScriptToEvaluateOnNewDocument", {"source":script+"([]);", "worldName":"SearchTextReplacements", "runImmediately":True})
    area.fill('')
    area.press_sequentially('omw ')
    assert area.input_value()=='omw '
    browser.close()
print('reader, cancel, picker, store, PiP and text replacements passed')
