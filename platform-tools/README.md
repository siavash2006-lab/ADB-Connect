# ADB runtime
The application uses adb.exe, AdbWinApi.dll and AdbWinUsbApi.dll from this directory.
Effective ADB runtime: 37.0.1-15733141, extracted from the hash-verified official
Genymobile scrcpy v5.0.1 Windows archive. These three files support x86 Windows
and are also used by the x64 application.

The official Google revision page lists stable 37.0.3 and canary 37.0.4 at the time
of preparation. Direct Google SDK archive/metadata endpoints returned HTTP 404 in
this environment. The stable verified 37.0.1 runtime was selected rather than
the canary 37.0.4 copy bundled in scrcpy 5.1.

Other SDK utilities and source.properties left in the developer workspace are
historical and are not included in the application's published platform-tools.
The application distribution is not a complete SDK Platform-Tools installation.
See LICENSES/TOOL-RUNTIMES-1.10.0.md and THIRD_PARTY_NOTICES.md for provenance.
