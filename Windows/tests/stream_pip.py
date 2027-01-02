"""Exercise automatic PiP with the lab's synthetic HLS and DASH streams."""
from pathlib import Path
import shutil
import sys
from urllib.parse import urlsplit

from playwright.sync_api import sync_playwright

here = Path(__file__).resolve().parent
assets = here / "streams"
players = Path(sys.argv[1]) if len(sys.argv)>1 else assets
script = (here.parent / "video.js").read_text()


def serve(route):
    url = urlsplit(route.request.url)
    name = Path(url.path).name
    folder = players if name in ("dash.all.min.js", "hls.min.js") else assets
    if url.hostname != "streams.test" or not (folder / name).is_file():
        route.abort()
        return
    route.fulfill(path=folder / name)


with sync_playwright() as p:
    browser = p.chromium.launch(executable_path=shutil.which("chromium"))
    for fmt in ("hls", "dash"):
        page = browser.new_page(viewport={"width": 720, "height": 500})
        page.route("**/*", serve)
        page.set_default_timeout(8000)
        page.goto("https://streams.test/index.html?" + fmt)
        page.wait_for_function("video.currentTime > 0 && !video.paused")
        page.add_style_tag(content="body {height: 1800px} video {width: 320px}")
        page.evaluate(script + "(false,true)")
        page.locator("video").click()
        page.evaluate("scrollTo(0,700)")
        page.wait_for_function("document.pictureInPictureElement === video")
        page.evaluate("scrollTo(0,0)")
        page.wait_for_function("!document.pictureInPictureElement")
        assert page.evaluate("!video.error && !video.paused")
        print(fmt, "entered PiP and returned during playback")
        page.close()
    browser.close()
