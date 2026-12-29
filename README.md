# Screenshot Scrolly - Scrolling Screenshot Tool for Windows

[![Latest version](https://img.shields.io/github/v/release/aminulbabu/screenshot-scrolly?label=version)](https://github.com/aminulbabu/screenshot-scrolly/releases/latest)

**Screenshot Scrolly** is a free, open source, lightweight screenshot tool for Windows 10 and 11. Take a normal screenshot or a
full page scrolling screenshot (long screenshot), point at things with a clear red arrow, and paste it anywhere.
It is one small portable `.exe` with no installation.

[![Download for Windows](https://img.shields.io/badge/Download-for%20Windows-d92d20?style=for-the-badge)](https://github.com/aminulbabu/screenshot-scrolly/releases/latest/download/ScreenshotScrolly.exe)

![Screenshot Scrolly takes a scrolling screenshot of a long page and adds a red arrow](docs/demo.gif)

## Features

- **Scrolling screenshot:** scrolls a web page or window by itself and joins everything into one long picture
- **Area or full screen capture** with a hotkey
- **Red arrow annotation:** drag to draw, nothing to set up
- **Auto save and copy to clipboard** as PNG
- **Custom shortcuts**
- **Lightweight and offline:** sits quietly in the system tray and never uploads anything

## Use

1. Download `ScreenshotScrolly.exe` from the [Releases](https://github.com/aminulbabu/screenshot-scrolly/releases/latest) page and double-click it. A red arrow icon appears near the clock.
2. Take a picture:

| Action | How |
|---|---|
| Screenshot | `Ctrl+Shift+1`, then drag an area. Click once for the full screen. |
| Scrolling screenshot | Go to the top of the page, press `Ctrl+Shift+2`, then click on the page. `Esc` stops early. |
| Red arrow | Drag on the opened picture. `Ctrl+Z` removes the last arrow. |
| Save and copy | `Esc`. Then paste anywhere with `Ctrl+V`. |

Pictures are saved in `Pictures\Screenshots`.
To change the shortcuts, right-click the icon and choose **Change shortcuts...**

## FAQ

**How do I take a scrolling screenshot on Windows 11 or Windows 10?**
Go to the top of the page, press `Ctrl+Shift+2` and click on the page. The tool scrolls to the end and opens the finished picture.

**How do I capture a full web page in Chrome, Edge or Firefox?**
The same way. No browser extension is needed.

**Does it need installation or internet?**
No. It is one portable file and works offline.

**Why does Windows show "Windows protected your PC"?**
The file is not code signed. The full source code is in this repository, so you can check it or build it yourself.

## Limits

- Pages with a lot of video or animation may stop a scrolling screenshot early.
- Side menus that stay in place are repeated in a scrolling screenshot.
- Arrows are saved into the same picture file; no copy without arrows is kept.

## Build

See `build.sh`. The joining logic has a test in `test/StitchTest.cs`.

## Versions

Every update raises the version by 0.01. See `CHANGELOG.md` for what changed.

## License

MIT. Free to use, change and share. See `LICENSE`.
