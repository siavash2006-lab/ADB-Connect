# ADB Connect 1.10.1

Maintenance update for telemetry layout and TV Control capture.

- Separate CPU Usage / RAM Usage captions from their gauge arcs. Hide the entire gauge until its own numeric reading is valid, including the first CPU sample and unavailable/stale data.
- Schedule temperature and CPU/RAM polling every one second, without overlapping requests. Sampling still pauses during busy operations and interactive Serial use; a slow device/transport can take longer than one second.
- Remove the unused image/check gutter and white strip from application context menus, with matching menu colors in both themes.
- Fix Screenshot/Record failing with “Video dimensions are not available yet” after the scrcpy 5.1 update. Its default hardware decoder reports `Texture (D3D11VA)` GPU surface sizes, which can include padding. The primary runtime now uses `--hwdec=disabled` to retain exact software frame metadata for active-area Windows captures. This may increase PC decoding CPU use compared with hardware acceleration, particularly for high resolutions. The 3.3.4 compatibility runtime receives no unsupported flag.
- Cache current frame dimensions in the runner, recover them when embedding the native window, and enable capture buttons only after both the window and dimensions are ready. Keep dimensions updated when resolution changes.
- Keep toolbar hints disabled for Screenshot, Record/Save and Stop.

The screenshot and recording method remains Windows desktop capture of the visible active video area. Keep the TV Control window visible and uncovered. Recording remains video-only AVI/MJPEG.

Dependencies are unchanged from 1.10.0: scrcpy 5.1, compatibility 3.3.4 and stable ADB 37.0.1. See [runtime provenance](LICENSES/TOOL-RUNTIMES-1.10.0.md). GPU surface/frame differences can be seen in the [official scrcpy implementation](https://github.com/Genymobile/scrcpy/blob/v5.1/app/src/interop/interop_d3d11va.c).

Downloads: x64/x86 Setup installers and Portable ZIPs, the corresponding FFmpeg 9.1/7.1.1 source archives, and SHA256SUMS.txt. Use GitHub's automatic source archives for application source. Windows packages are unsigned. Automated checks and their limits are recorded in [validation](VALIDATION-1.10.1.md); physical TV/GPU/COM verification remains necessary.
