# StickyPosts: Project Handoff

> **Last Updated**: 2026-12-08

## Current State

- Ground-up rewrite to **C# / .NET 10 (WPF)** at version **2.0.1**.
- Added multi-resolution folded-paper application icon (`src/StickyPosts/Assets/StickyPosts.ico`) embedded in `StickyPosts.exe`, `SettingsWindow`, `InstallPromptWindow`, and `TrayIconService`.
- Added `InstallService` and `InstallPromptWindow`: first launch outside `%LocalAppData%\Programs\StickyPosts\` prompts to install (moves single-file exe to AppData, creates Start Menu `.lnk` shortcut, and relaunches) or stay portable, with a **Show StickyPosts in Start Menu** toggle in Settings.
- Legacy PyQt6 codebase tagged as `legacy-pyqt6` (pushed to `origin`) and removed from `main`.
- Release builds use deterministic path mapping and strip embedded PDB paths (`DebugType=none`).

## Automated Verification Results

- `dotnet build StickyPosts.sln -c Debug`: **Passed** (0 errors; 0 nullable warnings in `Core/`, `Services/StorageService.cs`, and `Services/InstallService.cs`).
- `dotnet build StickyPosts.sln -c Release`: **Passed** (0 errors; 0 nullable warnings).
- `dotnet test StickyPosts.sln --verbosity normal`: **Passed** (`Total tests: 42, Passed: 42`).
- `dotnet publish src/StickyPosts/StickyPosts.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o publish`: **Passed** (`publish\StickyPosts.exe`, `279,737` bytes, SHA-256 `3B20EC224ED76FDE9FF650D1C609BF7F27CB4E819306FF181C8BE348BE9BE8E1`, verified Win32 icon present and zero local path leaks; published at `https://github.com/RBND/StickyPosts/releases/tag/v2.0.1`).

## Manual Verification Checklist (Windows 11)

1. First run (install vs. portable prompt, AppData move, Start Menu entry, exe icon): **Not run**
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
16. Startup registry toggle (`HKCU\...\Run`) and Start Menu shortcut toggle: **Not run**

## Next Steps

- Run `publish\StickyPosts.exe` on Windows 11 to test the first-launch Install vs. Portable prompt, Start Menu shortcut, and embedded icon, and work through the manual checklist above.
