# ADB Connect 1.7.0 guide

## TV Control capture
Screenshot and Record use the visible Windows desktop framebuffer, cropped to the active video rectangle calculated from scrcpy texture dimensions. The window background/letterboxing is excluded without detecting black pixels in real video content. Wait for the stream dimensions before capture.

Record / Save in the TV window saves AVI/MJPEG at a target 10 fps, video only (no audio). Keep the TV window visible and uncovered. Moving/resizing is supported; output dimensions stay fixed for the recording. Minimize/capture errors stop and finalize the recording; closing the TV or main application also waits for finalization. The classic AVI size limit is capped at 1.8 GB. A gap longer than 10 seconds stops capture. This is visible-window capture, not background or device-side recording.

## Terminal
A fifth tab after TV Control provides Shell and ADB modes, streamed stdout/stderr, inline Enter-to-run, Stop, Clear and Save output. Commands bind to the selected device snapshot. Shell mode accepts Android shell syntax; ADB mode accepts adb arguments, optionally beginning with adb. Quoted paths are supported. Global target overrides and connection/server operations belong to the existing connection UI. Input is command-based, not an interactive PTY; stdin is closed. Stop cancels only the local client and does not undo changes already made on the device. A command has a five-minute limit. Displayed output is bounded; Save exports retained output, not a complete unbounded archive.

## CPU temperature
For the selected connected device, sample every five seconds when a working method is available. Discovery tries:
1. CPU-labelled /sys/class/thermal thermal zones.
2. CPU-labelled /sys/class/hwmon sensors.
3. Current CPU readings from dumpsys thermalservice.
4. /vendor/bin/rtk_system_info: Thermal section, divided by 1000 as in the supplied Realtek script.

Use the hottest accepted CPU sensor in the chosen method. Battery/GPU/skin readings, unnamed zones, stale cached HAL-only data and implausible values are rejected. The Realtek unit is an assumption inherited from the supplied script, not independently calibrated. Hover over the connection status to see the source. The working method is cached per device in this application session. On a failed sample, hide the temperature and rediscover; completely unsupported devices retry discovery after 60 seconds. Read timeout is 2.5 seconds per method, so initial discovery can take longer than five seconds. No root, thermal configuration changes or device-wide resets are used. There is no universal ADB CPU sensor API: vendor-specific unreadable/unlabelled sensors remain hidden.

References: https://www.kernel.org/doc/html/latest/driver-api/thermal/sysfs-api.html and the supplied CPU_Temperature_v3.ps1.

## Local validation / next checks
Automated checks cover crop geometry, AVI indexing/JPEG frames, quoted terminal paths/device binding and sensor parsing/discovery/cache isolation. The synthetic AVI was decoded independently with FFmpeg via PyAV (20 frames, 160x90, 10 fps, 2 seconds). Existing regressions and both-theme UI renders pass. Real TV capture, native 32-bit Windows and each vendor sensor still need hardware testing.

Run publish/v1.7.0/x64/ADB Connect.exe (or x86), or use the release/v1.7.0 packages. Keep bundled folders beside the executable.

## Console and save behavior
- Enter commands directly at the console prompt; Enter executes, Up/Down recalls history and Ctrl+C cancels when no text is selected. The separate command field and Run button are removed. Transcript text remains protected.
- The explanatory hint under TV Control controls is hidden.
- Record starts immediately into an app-owned temporary AVI and changes to Save. Save stops/finalizes first and then asks for the destination. Cancelling leaves the recording under LocalAppData/ADB Connect/Recordings; click Save again while the window is open. If the window is closed after cancelling, that file remains available in this folder.
- Screenshot remembers the last successfully used destination folder across windows and app restarts.
- Updated runnable outputs: publish/v1.7.0/x64 and x86.
