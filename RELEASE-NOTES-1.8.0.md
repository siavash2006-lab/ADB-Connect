# ADB Connect 1.8.0
Adds an interactive serial terminal and a detachable, resizable Terminal window.

## Changes
- Select ADB Shell, ADB Command or Serial in the Terminal tab. Serial works independently of ADB.
- Discover COM ports, refresh the list, select a baud rate and configure data bits, parity, stop bits, flow control, DTR/RTS, UTF-8/ASCII, Enter and Backspace behavior.
- Save named serial profiles and remember the last successfully connected profile. Defaults are 115200 baud, 8N1, no flow control, DTR/RTS off, CR, DEL and UTF-8; match these to the working settings for your hardware.
- Send keystrokes immediately, including Ctrl+C, Tab and arrow keys. Multi-line paste requires confirmation; paste is capped at 8192 characters.
- Basic ANSI/VT100 handling: 16 colors, CR/backspace, line/screen erase, common cursor moves and saved cursor. Includes bounded scrollback, search, optional local echo and pause display.
- Optional raw received-data logging continues independently of paused or bounded display. Display overflow is reported; file/transport failures disconnect with an error.
- Open the same Terminal workspace in a separate window with maximize, resize and remembered bounds. Closing that window docks it without disconnecting.
- Confirm exit with an active terminal. Serial sessions block in-place application updates until disconnected.
- Existing ADB, screen capture, temperature and updater features remain available.

## Downloads
- ADB-Connect-1.8.0-x64-Setup.exe / ADB-Connect-1.8.0-x86-Setup.exe: installers.
- ADB-Connect-1.8.0-x64-Portable.zip / ADB-Connect-1.8.0-x86-Portable.zip: extract the entire ZIP and run ADB Connect.exe.
- ffmpeg-8.1.1.tar.xz and ffmpeg-7.1.1.tar.xz: corresponding FFmpeg sources for the bundled scrcpy runtimes.
- SHA256SUMS.txt: checksums for release assets.
- GitHub generates the application source ZIP/TAR.GZ from the release tag; no extra application Source.zip is required.

## Limits and validation
This is a basic serial shell/log terminal, not a complete SecureCRT emulator. Alternate screens, scroll regions, full-screen programs such as vi, transfer protocols, serial scripting and multiple simultaneous COM sessions are not supported. Window resize does not negotiate a remote terminal size. Serial exposes the console provided by device firmware; it does not add ADB or shell access where none exists. Adapter drivers are provided separately.

Automated tests cover simulated serial transport, decoding, raw logging under display overflow, unplug/error paths, key sequences, ANSI parsing and docking with a live simulated session. Both themes are rendered. Physical adapters/TVs, native 32-bit Windows and elevated installation/upgrade have not been comprehensively tested. Windows packages are unsigned.
