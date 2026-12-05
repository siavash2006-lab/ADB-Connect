# Validation: 1.8.0
Automated Windows workflow checks cover:
- Serial framing validation, direct key mapping, fragmented UTF-8 decoding, raw RX byte equality.
- Error/unplug cleanup, busy-port guidance, no writes after disconnect.
- Bounded display overflow with the entire received byte stream preserved in the raw log.
- ANSI split sequences, colors, CR overwrite, erase/home, backspace, ignored OSC and bounded scrollback.
- Serial availability without ADB, responsive detached workspace, same session and text through detach/dock, Close returns to tab, pause continues receiving.
- Dark/light renders and settings dialog layout.
- Existing video recording finalization, crop geometry, inline ADB terminal, pairing wizard, messages and update badge.
Existing regression suite covers update selection/checksums/replacement, CPU probing, process cancellation and Logcat.

Physical serial adapters/TV consoles, native x86 Windows, monitor/DPI combinations and elevated installer upgrades are not comprehensively tested. ANSI/VT100 support is a documented subset, not full terminal emulation. No real device commands are used by automated tests.
The workflow suite also passed as a self-contained win-x86 process on the x64 Windows host (WOW64), including COM enumeration and simulated serial sessions. This does not substitute for testing native 32-bit Windows.
