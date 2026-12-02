# ADB Connect 1.7.0

## Changes
- Record visible TV Control video using Record / Save. Save stops capture and asks for the destination.
- AVI/MJPEG video-only capture at a target 10 fps; screenshots and recordings exclude the surrounding window margins.
- Remember the last successful screenshot destination across app restarts.
- Terminal tab with inline command entry, Enter to execute, history with Up/Down, Ctrl+C/Stop, streamed output and export.
- CPU temperature beside the connection status: sample every five seconds when supported; discover CPU-labelled sysfs/hwmon sensors, current Android thermal HAL readings or Realtek rtk_system_info. Hide unsupported or invalid readings.
- Remove the TV Control explanatory hint; preserve light/dark themes and in-place update support.

## Downloads
Choose x64 for 64-bit Windows, x86 for 32-bit Windows. Use Setup.exe to install, or extract the entire Portable.zip before running ADB Connect.exe. Keep bundled platform-tools and scrcpy directories beside the executable.
Application source is available through GitHub's automatic Source code ZIP/TAR.GZ for the release tag. The attached FFmpeg source archives correspond to the bundled third-party runtimes. SHA256SUMS.txt covers uploaded assets.

## Capture and terminal notes
Keep the TV window visible and uncovered. Recording is video only, limited to 1.8 GB per AVI; no background capture or audio recording is claimed. Cancelling Save retains the AVI under LocalAppData/ADB Connect/Recordings. Terminal executes commands, not a full interactive PTY; output history is bounded. CPU detection depends on device permissions and vendor support; the Realtek millidegree conversion follows the supplied device script.

Packages are unsigned. Automated checks and independent decoding passed; actual hardware coverage and native 32-bit Windows/elevated installer testing are not claimed. See VALIDATION-1.7.0.md.
