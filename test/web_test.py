"""Scrolls test pages in an invisible browser and checks the joined picture against the full page.
Usage: python web_test.py <WebStitch.exe> <temp folder>"""
import asyncio, random, shutil, subprocess, sys
from pathlib import Path
import numpy as np
from PIL import Image
from playwright.async_api import async_playwright

W, H, SCALE = 1186, 686, 1.25
STITCH, TEMP = sys.argv[1], Path(sys.argv[2])
RESULTS = Path(__file__).parent.parent / "test-results"

rnd = random.Random(3)
def lines(n): return "".join(f"<p>Line {i} - {rnd.randrange(10**8)} lorem ipsum {rnd.randrange(10**6)}</p>" for i in range(n))
def color(): return f"rgb({rnd.randrange(256)},{rnd.randrange(256)},{rnd.randrange(256)})"
MENU = "<nav>" + "".join(f"<div>Menu item {i}</div>" for i in range(40)) + "</nav>"
PHOTOS = "".join(f"<div style='width:800px;height:420px;background:linear-gradient(135deg,{color()},{color()})'></div><p>Photo {i}</p>" for i in range(9))
FIXED = """<style>body{color:#fff;background:#1c2733} body::before{content:'';position:fixed;inset:0;z-index:-1;
background:radial-gradient(circle at 40% 10%,#1f6070,transparent 45%),radial-gradient(circle at 85% 40%,#4a2350,transparent 40%),#1c2733}</style>"""
# Only the name differs from row to row, and the row under the mouse changes its colour.
SIMILAR = "<style>.r{height:73px;padding:22px 10px;border-bottom:1px solid #ccc} .r:hover{background:#dde} .r b{display:inline-block;width:260px} .r i{margin-right:110px}</style>" + "".join(
    f"<div class=r><b>{''.join(rnd.choice('abcdefghiklmnoprstu') for _ in range(9))}.com</b><i>Dec 13, 2027</i><i>On</i><i>Private</i><i>Connect</i></div>" for _ in range(60))
PAGES = {
    "long": lines(110),
    "sticky_menu": "<header>STICKY MENU</header>" + lines(110),
    "side_menu": MENU + lines(110),
    "photos": PHOTOS,
    "bottom_scrollbar": MENU + lines(110),
    "fixed_background": FIXED + lines(110),
    "similar_rows": SIMILAR,
}
CSS = """<style>body{font:16px Segoe UI;margin:0 0 0 220px} p{margin:14px 0}
header{position:sticky;top:0;height:60px;background:#124;color:#fff}
nav{position:fixed;left:0;top:0;width:200px;height:100vh;overflow:hidden;background:#eee}</style>"""

# The invisible browser hides real scrollbars, so a horizontal one is drawn at the bottom of the window.
SCROLLBAR = """document.body.insertAdjacentHTML('beforeend', "<div style='position:fixed;left:0;right:0;bottom:0;height:15px;background:#ddd'><div style='width:60%;height:9px;margin:3px 15px;background:#666'></div></div>")"""

async def check(browser, name, body):
    folder = TEMP / name
    folder.mkdir(parents=True)
    page = await browser.new_page(viewport={"width": W, "height": H}, device_scale_factor=SCALE)
    await page.set_content("<!doctype html>" + CSS + body)
    await page.screenshot(path=folder / "full.png", full_page=True)
    if name == "bottom_scrollbar": await page.evaluate(SCROLLBAR)
    await page.mouse.move(600, 230)  # the browser's own virtual mouse, not the real one
    ys = []
    while len(ys) < 40:
        ys.append(await page.evaluate("scrollY"))
        await page.screenshot(path=folder / f"{len(ys) - 1:03}.png")
        await page.mouse.wheel(0, 300)
        for _ in range(20):  # wait until the scrolling has stopped
            before = await page.evaluate("scrollY")
            await page.wait_for_timeout(80)
            if await page.evaluate("scrollY") == before: break
        if before == ys[-1]: break
    await page.close()
    (folder / "y.txt").write_text("\n".join(str(round(y * SCALE)) for y in ys))

    run = await asyncio.to_thread(subprocess.run, [STITCH, str(folder)], capture_output=True, text=True, creationflags=subprocess.CREATE_NO_WINDOW)
    joined = np.asarray(Image.open(folder / "joined.png").convert("L")).astype(int)
    full = np.asarray(Image.open(folder / "full.png").convert("L")).astype(int)
    # Only the text column, below the sticky menu: menus stay in place on purpose.
    x0, x1, top = int(225 * SCALE), int(560 * SCALE), int(70 * SCALE)
    rows = min(len(joined), len(full)) - int(20 * SCALE)  # the very end may show the scrollbar
    wrong = int((np.abs(joined[top:rows, x0:x1] - full[top:rows, x0:x1]).max(1) > 90).sum())
    height_ok = abs(len(joined) - round(ys[-1] * SCALE) - round(H * SCALE)) <= 2
    ok = run.returncode == 0 and height_ok and wrong == 0 and len(ys) > 5
    print(f"{'PASS' if ok else 'FAIL'} {name} steps={len(ys) - 1} height={len(joined)} full={len(full)} wrong rows={wrong}\n{run.stdout}{run.stderr}", end="")
    if not ok:
        RESULTS.mkdir(exist_ok=True)
        shutil.copy(folder / "joined.png", RESULTS / f"web_{name}.png")
    return ok

async def main():
    async with async_playwright() as p:
        browser = await p.chromium.launch(headless=True)
        results = await asyncio.gather(*(check(browser, n, b) for n, b in PAGES.items()))
        await browser.close()
    print("failures", results.count(False))
    return results.count(False)

sys.exit(asyncio.run(main()))
