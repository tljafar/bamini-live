# Bamini Live (v1.0.0)

System-wide **Bamini → Tamil Unicode** live keyboard typer, **Two-Way Converter (Bamini ⇄ Unicode)**, and **Per-App Auto-Toggle** utility for Windows — designed for **Adobe Illustrator** and works everywhere (Photoshop, Chrome, Office, WhatsApp, Notepad, etc.).

## Features
- **Live System-Wide Bamini Typing:** Type in Bamini directly on the Adobe Illustrator canvas or any Windows app and output clean Tamil Unicode in real time.
- **Instant Global Toggle:** Press **`F9`** or **`Ctrl+Shift+B`** (or click the Floating Mini-Bar / tray icon) to switch between **தமிழ்** and **English**.
- **Floating Mini-Bar:** Draggable, translucent pill (`● தமிழ் | Illustrator | ⇄ | ✕`) that stays on top without stealing focus from Illustrator's Type Tool and remembers its screen position.
- **Per-App Auto-Toggle:** Remembers Tamil/English state per application (e.g., stays ON in Adobe Illustrator, switches OFF in Chrome/VS Code).
- **Two-Way Converter:** Built-in **Bamini → Unicode** and **Unicode → Bamini** converter with one-click copy.
- **Start with Windows:** Optional per-user startup toggle (no admin rights needed).
- **Zero Dependencies:** Tiny standalone native Windows `.exe` with HiDPI (`PerMonitorV2`) support.

## One-Time Adobe Illustrator Setup
To render Tamil Unicode vowel signs cleanly in Illustrator:
1. **Edit → Preferences → Type...** → check **Show Indic Options** → click **OK** and restart Illustrator.
2. Open the **Paragraph** panel (`Ctrl+Alt+T`) → top-right menu (`☰`) → select **Middle Eastern & South Asian Single-Line Composer** (or *Every-Line Composer*).
3. Select a Tamil Unicode font (*Noto Sans Tamil*, *Nirmala UI*, *Latha*, *Anek Tamil*), press **`F9`**, and type with the Type Tool (`T`).

## Build & Release
- **Build & Test:**
  ```powershell
  powershell -ExecutionPolicy Bypass -File .\build.ps1
  ```
- **Create Production Release (`dist\BaminiLive-v1.0.0-Portable.zip` + `Setup.exe`):**
  ```powershell
  powershell -ExecutionPolicy Bypass -File .\release.ps1
  ```
  *(To also build `BaminiLive-Setup-v1.0.0.exe`, install Inno Setup 6 via `winget install JRSoftware.InnoSetup` and re-run `release.ps1`.)*

## Public Distribution Tip (Code Signing)
Because Bamini Live uses a low-level Windows keyboard hook (`WH_KEYBOARD_LL`), sign `BaminiLive.exe` and `BaminiLive-Setup-v1.0.0.exe` with a trusted code-signing certificate (e.g., Microsoft Azure Trusted Signing) before publishing publicly so Windows SmartScreen doesn't flag unsigned downloads.

## Settings & Logs
- User preferences: `%APPDATA%\BaminiLive\settings.txt`
- Error log: `%APPDATA%\BaminiLive\error.log`
