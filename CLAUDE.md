# Rules for updating Screenshot Scrolly

With every update:

1. Raise the version by 0.01 in `src/Program.cs`: `Program.Version` (for example "0.02") and `AssemblyVersion` (0.2.0.0).
2. Add the new version, the date and what changed at the top of `CHANGELOG.md`.
3. Rebuild `out/ScreenshotScrolly.exe` (see `build.sh`) and check that it runs.
4. Commit as `Version 0.02: short summary`, push, and publish a GitHub release with tag `v0.02` and the new exe attached.

Keep the tool simple: no extra options unless the owner asks for them.
