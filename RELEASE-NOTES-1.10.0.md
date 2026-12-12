# ADB Connect 1.10.0

Device telemetry, file transfer and a redesigned application list for Network (ADB) and Serial (COM) connections.

## Changes
- Read CPU temperature over Serial using the same discovered sensor methods as ADB. Unsupported temperature readings remain hidden.
- Add analog CPU and RAM usage gauges in the header. Measurements refresh approximately every five seconds when the connection is available; unavailable or stale readings show a dash.
- Show package names and installed versions in separate columns. Use each row's three-dot menu to run, stop, uninstall or export its APK. Enable Batch actions to select multiple packages with one click.
- Export installed APKs over either connection. Split packages are saved together with their base APK and installation instructions. Transfers verify size and SHA-256 before completing the destination file.
- Send a PC file to a browsable, user-selected device directory. Confirm replacements and estimated Serial duration before uploading; verify the uploaded file and clean up operation-owned temporary files.
- Add Clear to the Properties output panel and show a success message after a confirmed APK installation.
- Remove scrcpy toolbar tooltips, including the Record/Save button.
- Update the primary scrcpy runtime to 5.1 and support its changed display-list format. Retain the 3.3.4 compatibility runtime.

## Connection requirements
Serial features require an Android POSIX Shell and permission to access the requested data. Complete login and return to the Shell prompt first. CPU/RAM polling starts after a confirmed Shell command or an explicit gauge click and pauses during interactive Terminal use, Logcat and foreground operations. The first CPU percentage needs two counter samples. RAM percentage uses MemAvailable, with a cached-memory fallback. See [the feature guide](UPDATE-1.10.0-EN.md).

Serial file transfer requires readable/writable paths, SHA-256 and Base64 helpers. It can take substantially longer than ADB. Protected app APKs and device folders may be inaccessible without additional device permissions; the app reports the failure and does not elevate privileges automatically.

## Bundled tools
Primary scrcpy: **5.1**. Effective ADB runtime: **37.0.1-15733141 stable**, replacing 36.0.0. At preparation time Google's release notes listed stable Platform-Tools 37.0.3, but its download endpoints returned HTTP 404. The app therefore uses the verified stable ADB triplet from the official scrcpy 5.0.1 archives, rather than the 37.0.4 canary bundled with scrcpy 5.1. This is not a complete Platform-Tools 37.0.3 distribution. Provenance and checksums are recorded in [the runtime manifest](LICENSES/TOOL-RUNTIMES-1.10.0.md).

## Downloads
- `ADB-Connect-1.10.0-x64-Setup.exe` / `ADB-Connect-1.10.0-x86-Setup.exe`: installers.
- `ADB-Connect-1.10.0-x64-Portable.zip` / `ADB-Connect-1.10.0-x86-Portable.zip`: extract the entire ZIP and run `ADB Connect.exe`.
- `ffmpeg-9.1.tar.xz` and `ffmpeg-7.1.1.tar.xz`: corresponding unmodified FFmpeg sources for the primary and compatibility runtimes.
- `SHA256SUMS.txt`: checksums of the attached assets. Application source is available through GitHub's automatic source archives.

Windows packages are unsigned. Automated checks cover transport framing, file integrity/cancellation, telemetry parsing, app metadata and WinForms workflows. They do not replace testing on physical TVs, actual COM adapters, native 32-bit Windows or elevated installation/upgrade scenarios. See [validation](VALIDATION-1.10.0.md).
