# Bundled component sources
Current app: ADB Connect 1.10.0. The complete runtime provenance, original archive
publisher hashes and ADB override hashes are in TOOL-RUNTIMES-1.10.0.md.

## Primary scrcpy 5.1
| Component | Version | Source |
| --- | --- | --- |
| scrcpy | 5.1 | https://github.com/Genymobile/scrcpy/releases/tag/v5.1 |
| FFmpeg | 9.1 | https://ffmpeg.org/releases/ffmpeg-9.1.tar.xz |
| SDL | 3.4.22 | https://github.com/libsdl-org/SDL/releases/tag/release-3.4.22 |
| libusb | 1.0.30 | https://github.com/libusb/libusb/releases/tag/v1.0.30 |
| dav1d | 1.5.5 | https://downloads.videolan.org/pub/videolan/dav1d/1.5.5/ |
Build definitions with pinned source checksums: https://github.com/Genymobile/scrcpy/tree/v5.1/app/deps

FFmpeg 9.1 SHA-256:
1a4d394ae63d190a526cd052eb4415c156b5c5e2df37efab41a7de0b8fde2433

## Compatibility scrcpy 3.3.4
| Component | Version | Source |
| --- | --- | --- |
| scrcpy | 3.3.4 | https://github.com/Genymobile/scrcpy/releases/tag/v3.3.4 |
| FFmpeg | 7.1.1 | https://ffmpeg.org/releases/ffmpeg-7.1.1.tar.xz |
| SDL | 2.32.8 | https://github.com/libsdl-org/SDL/releases/tag/release-2.32.8 |
| libusb | 1.0.29 | https://github.com/libusb/libusb/releases/tag/v1.0.29 |
| dav1d | 1.5.0 | https://code.videolan.org/videolan/dav1d/-/tags/1.5.0 |

FFmpeg 7.1.1 SHA-256:
733984395e0dbbe5c046abda2dc49a5544e7e0e1e2366bba849222ae9e3a03b1

Both corresponding unmodified FFmpeg source archives accompany binary releases.
The effective app ADB runtime is 37.0.1, from the official scrcpy 5.0.1 archives.
The primary runtime's bundled canary ADB is replaced; compatibility scrcpy is
launched with the same app-controlled ADB executable.
