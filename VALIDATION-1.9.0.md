# Validation: 1.9.0
Existing regression suite: update selection/checksum/replacement, CPU probes, process cancellation, raw Logcat display/archive separation.
Windows workflow checks:
- Global connection UI routing: serial Shell only vs network Shell/ADB, app/property actions route to COM, live video disabled on serial, connection type locked while connected.
- ANSI console, detach/dock, both themes, pairing wizard, compact messages, video geometry and AVI close/index behavior.
- Framed serial replies across fragmented input; echoed commands and unrelated boot text excluded; exit codes captured.
- Actual local POSIX Shell validates generated printf markers, quote escaping and subshell exit status (optional Git Bash check).
- Property aliases, Package Manager fallbacks with user 0, TV activity resolution/start, denied reboot failures.
- Streaming Logcat, Ctrl+C completion, keyword-filter isolation, raw file finalization.
- Confirmation decline creates no remote staging/payload; estimate reflects exact APK length, serial framing and sampled latency.
- Acknowledged base64 blocks preserve a non-multiple-of-768 input; SHA-256 gates install; exact bytes installed in the simulated device.
- Corrupt APK rejection, partial-transfer cancellation, owned temporary-file cleanup and preservation of the original PC APK.
- Unconfirmed timeout quarantines the Shell and prevents follow-up commands.
No real Android/serial hardware is contacted by these tests. Physical adapters, vendor Shell behavior/privileges, native 32-bit Windows and elevated installer upgrades remain outside the comprehensive test scope. A request to change boot mode without a completion reply is deliberately not reported as confirmed success.
The complete workflow suite passed both in the normal Windows test host and as a self-contained win-x86 process on x64 Windows (WOW64). This includes partial APK cancellation and global UI/log routing. Native 32-bit Windows remains untested.
