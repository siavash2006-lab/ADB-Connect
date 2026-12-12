# License files

This directory contains the license texts, notices and source references for
third-party components used in ADB Connect all-in-one releases.

| File | Component |
| --- | --- |
| `scrcpy-Apache-2.0.txt` | scrcpy 5.1 and 3.3.4 |
| `FFmpeg-LGPL-2.1.txt` | FFmpeg 9.1 and 7.1.1 |
| `SDL3-zlib.txt` | SDL 3.4.22 |
| `SDL2-zlib.txt` | SDL 2.32.8 |
| `libusb-LGPL-2.1.txt` | libusb 1.0.30 and 1.0.29 |
| `dav1d-BSD-2-Clause.txt` | dav1d 1.5.5 and 1.5.0 |
| `zlib.txt` | zlib |
| `Android-Platform-Tools-37.0.0-NOTICE.txt` | Platform-Tools used by scrcpy 4.0 |
| `Android-Platform-Tools-36.0.0-NOTICE.txt` | Platform-Tools used by scrcpy 3.3.4 |
| `Android-ADB-37.0.1-NOTICE-baseline.txt` | Installed SDK 37.0.0 NOTICE baseline retained for the stable ADB override; see runtime provenance |
| `dotnet-MIT.txt` | Microsoft .NET |
| `dotnet-THIRD-PARTY-NOTICES.txt` | .NET third-party notices; generated from the installed SDK at publish time and not tracked |
| `Inno-Setup.txt` | Inno Setup |
| `BUNDLED_COMPONENT_SOURCES.md` | Exact source versions, URLs and hashes |

The Apache License 2.0 at the repository root applies to ADB Connect itself.
The release workflow also includes the SDK `NOTICE.txt` baseline described in
the runtime provenance and publishes the two exact FFmpeg source archives beside
the binary release assets.

Current runtime provenance and ADB override: [TOOL-RUNTIMES-1.10.0.md](TOOL-RUNTIMES-1.10.0.md). Historical SDK notices are retained; they are not current runtime version declarations.
