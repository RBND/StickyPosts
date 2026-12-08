# StickyPosts

A lightweight, native Windows 10/11 desktop sticky-notes app built with **C# / .NET 10 (WPF)**, designed to look and behave like real paper notes without taskbar clutter, brand logos, or bloat.

## Features

- **Authentic paper look**: Soft drop shadow, darker adhesive top drag strip, folded bottom-right resize corner, and hover-only toolbar controls.
- **5 pastel paper colors**: Yellow (default), Mint, Sky Blue, Blush Pink, and Warm Peach via the right-click menu.
- **Core note actions**: Create, Duplicate (`+24, +24` offset), Pin Always on Top, Lock Note, and Delete (deletes immediately if empty/whitespace; asks Yes/No confirmation if it has text).
- **Full-freeze Lock**: Locking a note freezes its position, size, text editing (text remains selectable/copyable), and blocks deletion until unlocked. Pinning, changing paper color, and duplicating remain allowed.
- **Idle transparency**: Optional setting to smoothly fade notes to a configured opacity (`20%`–`95%`) when not hovered, not active, and no context menu or dialog is open.
- **System tray integration & Start Menu**: Notes stay off the taskbar and Alt+Tab; manage everything from the tray icon (**New Note**, **Show/Hide All Notes**, **Settings…**, **Exit**). On first launch outside `%LocalAppData%\Programs\StickyPosts\`, StickyPosts offers to install itself to AppData and create a Start Menu shortcut, or stay portable (with both **Launch when Windows starts** and **Show StickyPosts in Start Menu** toggles available in Settings).

## Default Keyboard Shortcuts

| Scope | Action | Default Shortcut |
|---|---|---|
| Global (system-wide) | New Note | `Ctrl+Alt+N` |
| Focused Note | Duplicate Note | `Ctrl+D` |
| Focused Note | Pin / Unpin Always on Top | `Ctrl+P` |
| Focused Note | Delete Note | `Ctrl+Shift+Delete` |

> **Why `Ctrl+Shift+Delete`?** `Ctrl+Delete` is the standard Windows text-box shortcut to delete the next word, so `Ctrl+Shift+Delete` avoids interfering with normal editing.

All four shortcuts can be customized in **Settings…** (`Tray Icon -> Settings…` or right-click a note).

## Build, Run, Test, and Publish

Requires Windows 10/11 and the **.NET 10 SDK**.

```powershell
# Build Debug and Release
dotnet build StickyPosts.sln -c Debug
dotnet build StickyPosts.sln -c Release

# Run unit tests
dotnet test StickyPosts.sln --verbosity normal

# Run the desktop app
dotnet run --project src/StickyPosts

# Publish a single-file executable
dotnet publish src/StickyPosts/StickyPosts.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o publish
```

## Data Storage & Crash Safety

Notes and settings are stored as indented camelCase JSON under `%LocalAppData%\StickyPosts\`:

- `notes.json`: Saved sticky notes (`SchemaVersion = 1`).
- `settings.json`: Idle transparency and shortcut preferences (`SchemaVersion = 1`).
- `*.bak`: Previous valid snapshot updated atomically via `File.Replace` on each save.
- `*.corrupt-<timestamp>.json`: If a file cannot be parsed on startup, it is renamed (never overwritten or deleted), recovered from `.bak` if valid, and reported via a tray notification.

---

*Note: The previous PyQt6 version is preserved in Git history under the `legacy-pyqt6` tag; its legacy data format is not migrated.*
