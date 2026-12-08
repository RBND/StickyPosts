# StickyPosts: Project Handoff

> **Last Updated**: 2026-12-08

## Current State

- Ground-up rewrite to **C# / .NET 10 (WPF)** completed across Phases 0-8.
- Legacy PyQt6 codebase tagged as `legacy-pyqt6` (pushed to `origin`) and removed from `main`.
- Clean Release build configured with deterministic path mapping and no embedded PDB paths.

## Automated Verification Results

- `dotnet build StickyPosts.sln -c Debug`: **Passed** (0 errors; 0 nullable warnings in `Core/` and `Services/StorageService.cs`; `WFO0003` warning from `PerMonitorV2` in `app.manifest` with `UseWindowsForms=true`).
- `dotnet build StickyPosts.sln -c Release`: **Passed** (0 errors; 0 nullable warnings).
- `dotnet test StickyPosts.sln --verbosity normal`: **Passed** (`Total tests: 38, Passed: 38`).
- `dotnet publish src/StickyPosts/StickyPosts.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o publish`: **Passed** (`publish\StickyPosts.exe` produced).

## Manual Verification Checklist (Windows 11)

1. First run: **Not run**
2. Look (shadow, strip, folded corner, toolbar fade, 5 colors): **Not run**
3. Global hotkey (`Ctrl+Alt+N`): **Not run**
4. Focused shortcuts (`Ctrl+D`, `Ctrl+P`, `Ctrl+Shift+Delete`, `Ctrl+Delete` word-delete): **Not run**
5. Delete (empty immediate, non-empty prompt above pinned note): **Not run**
6. Lock (freeze move/resize/edit/delete; copy, pin, color, unlock): **Not run**
7. Idle transparency (hover/active/menu/Settings live preview & Cancel revert): **Not run**
8. Settings hotkeys (suspend global, reject invalid, block duplicates, conflict error): **Not run**
9. Last note deleted keeps tray running: **Not run**
10. Tray (Hide/Show All, double-click, Exit removes icon): **Not run**
11. Persistence across restart: **Not run**
12. Corruption recovery (`.corrupt-*`, `.bak`, balloon): **Not run**
13. Shutdown flush on Windows sign-out: **Not run**
14. Off-screen recovery: **Not run**
15. Second launch brings new note in front without second tray icon: **Not run**
16. Startup registry toggle (`HKCU\...\Run`): **Not run**

## Next Steps

- Run `dotnet run --project src/StickyPosts` (or download/run `StickyPosts.exe` from the `v2.0.0` release) on Windows 11 and work through the manual checklist above.
- Update the checklist statuses in this file after manual testing.
