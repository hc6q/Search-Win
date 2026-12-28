from pathlib import Path
from playwright.sync_api import sync_playwright
import shutil
root = Path(__file__).resolve().parents[1]
with sync_playwright() as p:
    browser = p.chromium.launch(executable_path=shutil.which('chromium'))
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
    browser.close()
print('reader, cancel and picker passed')
