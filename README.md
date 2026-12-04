<p align="center">
  <img src="assets/logo.png" alt="Last Copy Logo" width="560" />
</p>

# Last Copy

A fast, lightweight Windows system tray clipboard history app built as a standalone native `.NET 8` desktop executable (`LastCopy.exe`) with a dark-mode popup window, live search, pinning, global hotkey, and custom tray/app icons.

---

## Features

- **Real Windows Executable (`LastCopy.exe`)** — Single-file desktop app with an embedded multi-resolution icon (`assets/app.ico`) and no console window.
- **Instant Clipboard Capture** — Uses native Windows clipboard notifications (`WM_CLIPBOARDUPDATE`) instead of polling, with automatic deduplication.
- **Quick Popup Window** — Left-click the tray icon or press **`Ctrl+Shift+V`** to open the floating dark-themed clipboard history popup near your tray.
- **Live Search** — Start typing immediately when the popup opens to filter saved clips.
- **Pin Important Clips** — Pin (`★`) snippets so they stay at the top and are never evicted or removed by **Clear unpinned**.
- **Pause / Resume Capture** — Temporarily pause recording sensitive copies from the popup header or tray menu.
- **Configurable History & Hotkey** — Adjust unpinned history limit (`5–50`, default `15`), choose global shortcut (`Ctrl+Shift+V`, `Ctrl+Alt+V`, `Alt+Shift+V`, or `Disabled`), toggle auto-paste, and toggle **Start with Windows** from **Settings & About...**
- **Local JSON Persistence** — Saves clipboard entries (`history.json`) and preferences (`settings.json`) next to `LastCopy.exe`, both excluded from Git.

---

## Quick Start

1. Double-click **`LastCopy.exe`** (it requires the [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0), already included on most Windows 11 machines with `.NET 8`).
2. Copy text normally anywhere in Windows (`Ctrl+C`).
3. **Left-click** the tray icon or press **`Ctrl+Shift+V`** to open the popup window, or **right-click** the tray icon for the quick menu.
4. Click an item (or press **`Enter`** / keys **`1`–`9`**) to copy it back and paste into your previous window.

### Keyboard Shortcuts (Popup Window)

| Shortcut | Action |
|---|---|
| `Ctrl+Shift+V` | Toggle popup window globally (configurable in Settings) |
| `Type anywhere` | Filter clipboard history |
| `Up` / `Down` | Move selection |
| `Enter` | Paste selected item (or copy if auto-paste is off) |
| `Shift+Enter` | Copy selected item without pasting |
| `1` – `9` | Quick-paste item 1–9 (when search is empty, or `Alt+1`–`Alt+9` anytime) |
| `Ctrl+P` | Pin / unpin selected item |
| `Delete` | Remove selected item (when search is empty, or `Ctrl+Delete` anytime) |
| `Esc` | Clear search, or close popup |

---

## Files

| File / Folder | Description |
|---|---|
| `LastCopy.exe` | Compiled Windows desktop application |
| `assets/logo.png` | Brand banner image (also embedded in Settings & About) |
| `assets/logo-icon.png` | App icon artwork (512x512 squircle PNG) |
| `assets/app.ico` | Multi-resolution Windows icon embedded in `LastCopy.exe` |
| `src/LastCopy/` | C# `.NET 8` WinForms source project |
| `build.ps1` | Rebuilds `LastCopy.exe` from `src/LastCopy` |
| `history.json` | Saved clipboard entries (created locally next to `LastCopy.exe`, ignored by Git) |
| `settings.json` | Saved app preferences (created locally when settings are saved, ignored by Git) |

---

## Building from Source

Requires the **.NET 8 SDK** on Windows:

```powershell
.\build.ps1
```

To run the built-in self-test suite (verifies embedded logo assets, legacy `history.json` migration, deduplication, pinning, and settings persistence in an isolated temporary directory):

```powershell
.\LastCopy.exe --self-test
```

---

## Notes & Limits

- **Text only** — Images, files, and rich formatting are not captured.
- **Auto-paste** sends `Ctrl+V` to the previously focused window; if an app intercepts `Ctrl+V` differently (such as some games or remote desktop sessions), hold `Shift` while clicking/pressing `Enter` (or disable auto-paste in Settings) and paste manually.
