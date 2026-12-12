# ADB Connect 1.9.0
Adds a single Network/Serial connection selector and routes supported device operations through the active connection.

## Changes
- Choose Network (ADB) or Serial (COM) above the connection controls. Serial port, baud and profile controls are no longer duplicated in Terminal.
- Serial Terminal offers Shell only; network Terminal offers Shell and ADB. The detachable window keeps the same session.
- Serial Properties try standard/system tool paths and appropriate property aliases. Unsupported or empty results produce a readable explanation.
- Serial App Management tries compatible Package Manager/Activity Manager paths for user 0, including TV and standard launch activities. Uninstall results are verified against a refreshed installed-package list.
- Serial Logcat tries supported executable/format variants, supports display keyword and package PID filters, writes an independent log file and stops through confirmed Shell framing.
- Reboot/Recovery/Bootloader/Fastboot-mode requests try compatible Android Shell commands. A lost completion response is reported as unconfirmed, without sending further reboot methods.
- APK installation checks helper support and measures sample command latency. It shows exact size, baud and an estimated transfer duration before asking for confirmation. The estimate includes base64/framing and latency; device/flow-control delays can increase it.
- After confirmation, APK data transfers in acknowledged blocks, is decoded and SHA-256 checked, then installed. Only operation-owned staging files on the device are removed. The PC source APK is preserved. Cancellation or failure triggers best-effort cleanup; unconfirmed cleanup reports its path.
- Partial manual Terminal input blocks GUI device actions. Private automation framing is hidden from the interactive display. Unconfirmed Shell timeouts require a reconnect at the Android Shell prompt.
- No automatic root escalation, login, factory reset, flashing or security-setting changes.

## Limits
Serial automation requires an interactive POSIX-compatible Android Shell and sufficient permissions. A COM connection does not guarantee Shell access; bootloader-only and read-only serial consoles may reject the operations. Finish any foreground Terminal program and return to the prompt before using GUI actions. Switch connection type after disconnecting.

Live video, Windows capture of the mirrored image, ZIP bugreport and automatic CPU temperature polling remain ADB features. A request to enter Fastboot is not Fastboot protocol support over COM. Full-screen terminal emulation and multiple simultaneous serial ports are not included.

## Downloads
- ADB-Connect-1.9.0-x64-Setup.exe
- ADB-Connect-1.9.0-x86-Setup.exe
- ADB-Connect-1.9.0-x64-Portable.zip
- ADB-Connect-1.9.0-x86-Portable.zip
- ffmpeg-7.1.1.tar.xz, ffmpeg-8.1.1.tar.xz
- SHA256SUMS.txt

Extract the entire portable ZIP. GitHub generates application source ZIP/TAR.GZ from the release tag; no extra Source.zip is required. Packages are unsigned.

## Validation
Simulated serial tests cover framing across split input, exit status, real local POSIX-shell quoting/framing, fallbacks, denied operations, streaming, display-filter isolation, timeout quarantine, confirmation decline, exact APK bytes/SHA-256, corrupted-file rejection, cancellation and owned cleanup. UI routing, dark/light renders and existing regression workflows are checked. Physical serial adapters/TV firmware, native 32-bit Windows and elevated installer upgrades are not comprehensively tested.
