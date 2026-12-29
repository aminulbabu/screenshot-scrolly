# Rules for updating Screenshot Scrolly

With every update:

1. Raise the version by 0.01 in `src/Program.cs`: `Program.Version` (for example "0.02") and `AssemblyVersion` (0.2.0.0).
2. Add the new version, the date and what changed at the top of `CHANGELOG.md`.
3. Rebuild `out/ScreenshotScrolly.exe` (see `build.sh`) and run `test/run-tests.ps1`. Ask the owner to check that the exe runs (see Testing rules).
4. Commit as `Version 0.02: short summary`, push, and publish a GitHub release with tag `v0.02` and the new exe attached.

Keep the tool simple: no extra options unless the owner asks for them.

# Testing rules

Run all tests in the background, so the owner can keep using the PC: `powershell -NoProfile -ExecutionPolicy Bypass -File test/run-tests.ps1`

1. Never control the owner's real mouse, keyboard or screen for testing. Do not use computer use or the owner's own Chrome browser.
2. For web pages, use Playwright in headless mode with its own separate browser profile.
3. Test the desktop app without real mouse or keyboard input first (unit tests). Keep test windows hidden or unfocused.
4. Do not use the clipboard or anything that depends on which window is active.
5. Save screenshots of failures to the `test-results` folder.
6. If a test cannot run this way, do not run it. List it and say why, so the owner can run it when away from the PC.

Only the owner runs these:

- Starting the exe: it takes the shortcuts and shows a notification.
- `Ctrl+Shift+1` / `Ctrl+Shift+2` and selecting an area: needs the real keyboard and mouse.
- A full scrolling screenshot of a real window, such as Chrome or `test/ScrollApp.cs`: the tool moves the mouse and reads the screen.
- Copy to clipboard: replaces what the owner copied.
- The arrow editor and the shortcuts window: they come to the front by themselves.
