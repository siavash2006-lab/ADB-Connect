# scrcpy runtimes
Primary: official scrcpy 5.1 Windows (x64/x86), full matching DLL/server sets.
Compatibility: official scrcpy 3.3.4, retained for older affected TV firmware.
The primary archive's canary adb 37.0.4 is replaced by the verified stable 37.0.1
ADB triplet from official scrcpy 5.0.1. The application explicitly supplies its
own platform-tools/adb.exe to both primary and compatibility runtimes.
Do not mix SDL/FFmpeg DLLs between scrcpy releases.
See LICENSES/TOOL-RUNTIMES-1.10.0.md for archive hashes and source references.
