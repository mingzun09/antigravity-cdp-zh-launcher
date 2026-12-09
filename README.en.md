<div align="center">

# Antigravity CDP Lossless Chinese Launcher

[简体中文](README.md) | **English** | [繁體中文](README.zh-TW.md)

[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)
[![Platform: Windows](https://img.shields.io/badge/Platform-Windows%2010%2F11-0078D6.svg)](#quick-start)
[![Zero Patch](https://img.shields.io/badge/Binary-Zero%20Modification-brightgreen.svg)](#security-principles)

A single-file, lossless Chinese UI launcher for **Google Antigravity** on Windows. Double-click to localize the entire UI without modifying official installation files or breaking digital signatures, with dynamic path discovery across different PCs.

</div>

---

## Key Features

- **Zero Binary Modification & Signature-Safe**: Never unpacks, patches, or replaces `resources\app.asar` or any official binary. Preserves official digital signatures and localizes the UI purely through the local `127.0.0.1:58321` Chrome DevTools Protocol (CDP) at runtime.
- **Windowless Tray Mode & Process Decoupling**: Compiled as a Windows GUI application with a lightweight system tray icon—zero console window pops up on launch. Launches the client as a fully detached process (`DETACHED_PROCESS | CREATE_NEW_PROCESS_GROUP`), so exiting the tray watcher **never closes Antigravity**.
- **Standalone Single Executable (with Custom Icon)**: Embeds a multi-resolution `.ico` icon, overlay scripts, and dictionaries into a single ~0.62 MB `.exe`. No Node.js, Python, or Go runtime is required on target machines.
- **Dynamic Cross-PC Path Discovery**: Zero hardcoded usernames or drive letters. Locates `Antigravity.exe` dynamically in order:
  1. Running `Antigravity` process path (`MainModule.FileName`);
  2. Dynamic environment directories (`%LOCALAPPDATA%`, `%ProgramFiles%`, `%ProgramFiles(x86)%`, `%USERPROFILE%`);
  3. Windows Registry (`App Paths` and `Uninstall` entries);
  4. Standard Windows file picker fallback if installed in a custom location.
- **Strict Content Isolation**: Translates only UI chrome (menus, sidebars, settings, permission dialogs) while skipping code editors, input fields, and AI responses. Includes a titlebar toggle to switch between Chinese and English anytime.

---

## Security Principles

1. **100% Local Execution**: Neither the launcher nor the injected overlay makes any external network requests or accesses credentials, tokens, or cookies.
2. **Fully Reversible**: Close the launcher and start Antigravity normally to return to the untouched English client with zero leftover files.
3. **Verifiable Builds**: Fully auditable source code. Built using the built-in Windows .NET Framework 4.x compiler (`csc.exe`) with SHA-256 checksums published in `SHA256SUMS.txt`.

---

## Quick Start

### Option 1: Download Prebuilt Binary (Recommended)

1. Download `Antigravity-Hans-Launcher.exe` from [Releases](../../releases/latest).
2. Verify its integrity against `SHA256SUMS.txt`.
3. **Double-click** `Antigravity-Hans-Launcher.exe`:
   - Runs quietly with a system tray icon (no terminal window);
   - If Antigravity is already running without a debug port, the launcher gracefully closes and relaunches it with `--remote-debugging-port=58321`;
   - Right-click the tray icon to exit the watcher anytime while keeping Antigravity open; once Antigravity exits completely, the tray watcher exits automatically.

### Option 2: Build from Source (No External Compiler Needed)

Windows 10/11 includes the .NET Framework 4.x C# compiler (`csc.exe`) out of the box:

```powershell
powershell -ExecutionPolicy Bypass -File .\build-exe.ps1
```

Or double-click `build-exe.bat`. The executable and `SHA256SUMS.txt` will be output to `dist\`.

---

## Project Structure

```text
.
├── assets/
│   ├── app.ico                         # Multi-resolution executable & tray icon
│   ├── app.manifest                    # Windows DPI-awareness & execution manifest
│   └── generate-icon.ps1               # Offline icon generator script
├── src/
│   └── Program.cs                      # Windowless tray watcher & local CDP injector (C#)
├── resources/
│   ├── antigravity-hans-overlay.js     # Main UI DOM translation engine & dictionary
│   └── swarm-overlay.js                # Swarm panel localization script
├── build-exe.ps1                       # PowerShell build & SHA-256 script
├── build-exe.bat                       # One-click Windows batch wrapper
├── LICENSE                             # MIT License
└── THIRD_PARTY_NOTICES.md              # Third-party open-source attributions
```

---

## Acknowledgements & License

- Launcher source code is licensed under the **[MIT License](LICENSE)**.
- UI localization engine and dictionary are sourced from [yuexps/Antigravity-Hans](https://github.com/yuexps/Antigravity-Hans), including Microsoft VS Code Localization Packs (MIT License). See [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) for details.
