# Runtime provenance: 1.10.0

Official primary release: https://github.com/Genymobile/scrcpy/releases/tag/v5.1
Official stable ADB source archive: https://github.com/Genymobile/scrcpy/releases/tag/v5.0.1

| Archive | Publisher SHA-256 |
| --- | --- |
| scrcpy-win32-v5.1.zip | cc2a110e7caa93f32aa2c9a0cc2d5e8158fabfb07e30e38a276f04839986b641 |
| scrcpy-win64-v5.1.zip | c605b06a5875f54dcceecc499dcee0eca0e3102ecfacf738660c12dbcbdc78d4 |
| scrcpy-win32-v5.0.1.zip | 0cb65ebf1bce892fa4d1502d699af0c7a1a7f24d7febcb9ef72894e3f23fc2ad |
| scrcpy-win64-v5.0.1.zip | b12a2c4ee8be317422451fc7dcf8ee20a71b5ea7ef9ad73ddd825a25316227a5 |

Primary scrcpy: 5.1; SDL 3.4.22; FFmpeg 9.1; libusb 1.0.30; dav1d 1.5.5.
Compatibility: scrcpy 3.3.4 and its original matching DLL/server set.

ADB 37.0.1-15733141 replaces the canary 37.0.4 triplet in the primary runtime and supplies the app platform-tools. Latest stable 37.0.3 is documented by Google but its archive could not be retrieved here; direct SDK endpoints returned 404. The downloaded scrcpy distributions were verified against publisher digests before extraction.

FFmpeg 9.1 source: https://ffmpeg.org/releases/ffmpeg-9.1.tar.xz
SHA-256: 1a4d394ae63d190a526cd052eb4415c156b5c5e2df37efab41a7de0b8fde2433

Build references: https://github.com/Genymobile/scrcpy/tree/v5.1/app/deps

SDK NOTICE baseline is retained from the installed official SDK 37.0.0 notice set. The workspace SDK utilities outside the published ADB triplet retain their original versions.

| Published ADB file | SHA-256 |
| --- | --- |
| adb.exe | b4a6b455702684652cccf7b46258b29e653538904359a58fd4931cf3ef286b3f |
| AdbWinApi.dll | c1d653030b4bde65d3e07e4d0b0979e17be56df1436cdd15528630f27808050d |
| AdbWinUsbApi.dll | 0710e894d9b40f71a670c13c694079d564c92c1279da382cfe4850983aaebe1b |
