# Validation — 1.10.0

Prepared on 2026-12-12. This record distinguishes local automated checks from physical-device validation.

## Automated coverage
- Regression suite: process execution, cancellation, command construction, raw logging, update logic and CPU-temperature parsing.
- WinForms workflow suite: global connection routing, Serial Shell framing and cleanup, app metadata table, one-click batch checkboxes, per-row menu, Properties Clear, compact messages, theme/dropdown behavior and updater badge.
- Telemetry: aggregate CPU deltas, guest counter exclusion, reset/invalid samples, MemAvailable and fallback RAM calculations, and Serial temperature discovery with simulated device responses.
- Files: empty and multi-block Serial APK downloads, split APK paths, network transfer delegates, upload acceptance/decline, size/SHA-256 verification, staging cleanup, corruption, cancellation, overwrite and destination-race protection. These checks use simulated Shell/network responses, not physical hardware.
- scrcpy: toolbar tooltips remain disabled; display-size parsing accepts both the legacy format and the 5.1 DPI/type/name format.
- Workflow checks execute as the normal development process and as a self-contained win-x86 build on this 64-bit Windows host. Native 32-bit Windows is not covered.
- Primary scrcpy 5.1 and effective stable ADB 37.0.1 version/help output and PE architecture checked for both packages. Publisher archive SHA-256 digests and local binary hashes recorded in LICENSES/TOOL-RUNTIMES-1.10.0.md.
- Final release checks: x64/x86 product version and PE architecture, portable contents against published files, staged source against its manifest/current source, and release asset SHA-256 checksums.

## Still requires device/user validation
- Actual CPU sensors, /proc permissions and installed-version metadata on each target firmware.
- COM adapters, baud rates, login prompts, interactive Shell programs, transfer duration and physical disconnects.
- APK export/reinstallation including split packages; successful/failed APK installation and confirmation on actual TVs.
- scrcpy 5.1 video, active-image screenshots and recording across target GPUs/devices, plus the 3.3.4 compatibility path.
- Device-folder browsing and write permissions, protected packages/directories and large-file transfer.
- Clean installation and upgrade/uninstall scenarios with administrator/UAC behavior; native 32-bit Windows.

No device was connected, installed, uninstalled or rebooted by the automated release checks. Packages are unsigned. Platform-Tools 37.0.3 download endpoints returned HTTP 404 during preparation; effective ADB is the verified stable 37.0.1 triplet, not the latest advertised complete SDK distribution or 37.0.4 canary.
