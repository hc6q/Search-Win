from pathlib import Path
import shutil
from playwright.sync_api import sync_playwright
with sync_playwright() as p:
    browser=p.chromium.launch(executable_path=shutil.which('chromium'),args=['--autoplay-policy=no-user-gesture-required'])
    page=browser.new_page(viewport={'width':720,'height':500})
    page.route('**/*',lambda route:route.fulfill(content_type='text/html',body='<button>Start</button><video width=320 height=180 muted playsinline></video><main style="height:1800px"></main>'))
    page.goto('https://fixture.test/')
    page.evaluate("""() => {
      const v=document.querySelector('video'), c=document.createElement('canvas');
      c.width=320;c.height=180;
      const ctx=c.getContext('2d');
      setInterval(()=>ctx.fillRect(0,0,320,180),80);
      v.srcObject=c.captureStream(12);
      document.querySelector('button').onclick=()=>v.play();
    }""")
    # Keep real Chromium PiP, delaying only completion of its promise.
    page.evaluate("""()=>{
        const v=document.querySelector('video'), open=v.requestPictureInPicture.bind(v);
        v.requestPictureInPicture=async()=>{
            const result=await open();
            await new Promise(resolve=>setTimeout(resolve,300));
            return result;
        };
    }""")
    page.evaluate((Path(__file__).resolve().parents[1]/"video.js").read_text()+'(false,true)')
    page.click('button')
    page.wait_for_function('document.querySelector("video").readyState>=2')
    print(page.evaluate('({pip:document.pictureInPictureEnabled,active:navigator.userActivation.isActive})'))
    page.evaluate('scrollTo(0,700)')
    page.wait_for_function("!!document.pictureInPictureElement",timeout=3000)
    page.evaluate('scrollTo(0,0)')
    page.wait_for_function("!document.pictureInPictureElement",timeout=3000)
    print("Automatic PiP entered and exited")
    page.evaluate("""() => {
        const video=document.querySelector('video');
        document.querySelector('button').onclick=()=>video.requestPictureInPicture();
    }""")
    page.click('button')
    page.wait_for_function("!!document.pictureInPictureElement",timeout=3000)
    page.evaluate('scrollTo(0,700)')
    page.wait_for_timeout(400)
    page.evaluate('scrollTo(0,0)')
    page.wait_for_timeout(400)
    assert page.evaluate('!!document.pictureInPictureElement')
    page.evaluate('document.exitPictureInPicture()')
    print("Manual PiP remained open after scrolling")
    browser.close()
