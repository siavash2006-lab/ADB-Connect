# Device files, application list and telemetry

## Application management
Refresh loads the package list and installed version metadata. Unreadable versions display Unavailable. The three-dot menu at the end of a row acts on that exact package: Run, Stop, Uninstall or Get APK. Enable Batch actions to reveal checkboxes and the group action buttons. One click toggles a checkbox; filtering keeps the current selection. Refreshing or changing the connection clears selections.

Get APK asks for a PC destination. A single APK is saved as a file; split installations create a new folder containing every returned APK plus INSTALL.txt. Keep the complete set together and use `adb install-multiple` when reinstalling. The initial local destination is Downloads, then the last file location. Successful exports check size and SHA-256. A failed or cancelled download does not replace an existing PC destination.

## Send file
Choose Send file, select a PC file, then browse the device directory or type an absolute Android path and open it. Use this folder chooses the currently verified directory, for example `/sdcard/Download`. Confirm the destination, file size, replacement warning and estimated duration (Serial only). The original PC file is retained. The transfer uses unique staging files in the destination directory and verifies SHA-256 before the final move. Cancellation attempts to remove only its own staging files; any unconfirmed cleanup is reported in Device Logs.

Network uses ADB push/pull. Serial uses framed Shell commands and Base64 blocks, so large APKs can be slow. The Android Shell must provide the necessary file permissions, Base64 encoding/decoding and SHA-256. A protected directory or APK can be inaccessible; no automatic privilege elevation is attempted.

## CPU temperature and resource gauges
The header displays CPU and RAM percentage gauges for the active connection. The CPU value is calculated from changes in `/proc/stat`; two samples are required. RAM uses `/proc/meminfo` and includes reclaimable memory when available. Since 1.10.1, missing readings or readings older than fifteen seconds hide the entire affected gauge. Unsupported temperature is hidden; supported temperature is shown below CONNECTED.

Since 1.10.1 sampling is scheduled every one second when idle, without overlapping requests; a slow device or transport can take longer. Over Serial, finish login manually and return to an Android Shell first. A successful GUI Shell operation (for example reading a property) confirms the channel. An already visible gauge can also be clicked to request a sample; Enter/Space activates a focused gauge. Automatic Serial polling pauses while Terminal is visible/detached, a command is partially typed, Logcat is active or another operation owns the channel. This avoids mixing automation into interactive input. Unsupported or restricted devices can show no temperature or usage.

Clear in Properties clears only the displayed property result. It does not erase the device log buffer. Successful installations show a confirmation after the Package Manager result has been checked.
