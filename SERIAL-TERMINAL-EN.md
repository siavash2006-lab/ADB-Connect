# Serial terminal
1. Open Terminal and choose Serial. Use your existing serial adapter and its Windows driver.
2. Select the COM port, click Refresh if needed, and enter the baud rate used by the device. Match the working SecureCRT settings.
3. Open Settings to set 8N1 or the device-specific framing, flow control, DTR/RTS, Enter, Backspace and encoding. Enter a profile name and Save. Saved profiles are selectable in the Profile list.
4. Optionally select Record RX log before connecting and choose a NEW log filename. Logging captures received bytes, including terminal escape sequences, without timestamps or outgoing keystrokes. A .log file may contain private console output. An existing file is never overwritten.
5. Connect. Type directly in the console; keys are sent immediately. Ctrl+C is sent unless text is selected, in which case it copies. Ctrl+V/right-click Paste sends clipboard text; multi-line text is confirmed before sending. Maximum paste: 8192 characters.
6. Local Echo should normally be off when the device echoes typing. Enable it only if required. Enter can send CR, LF or CRLF; Backspace can send DEL or BS.
7. Pause display stops repainting while reception and optional logging continue. The live display retains at most 1000 lines; raw logging is independent. Clear clears the displayed history, not the log file. Save output exports the bounded rendered text; it is not the raw session archive. Find searches the displayed text.
8. Click the diagonal arrow to detach the workspace. Resize, maximize or move to another monitor. The return arrow or window Close docks the same console and connection. Disconnect closes the serial port. Main application exit confirms an active session.
9. If the port is busy, disconnect it in SecureCRT or other software first. If output is unreadable, verify baud/framing/encoding. If Enter or Backspace behaves incorrectly, change its setting while disconnected.

Only one serial session is supported. ADB tools in other tabs can still be used while serial is connected. Serial settings are locked until disconnect. Switching terminal mode is blocked while a session/ADB command is active. No serial commands or baud probes are sent automatically. DTR/RTS may affect attached hardware; use the known working configuration.

Profiles: %LOCALAPPDATA%/ADB Connect/serial-profiles.json
Window bounds: %LOCALAPPDATA%/ADB Connect/terminal-window.json
No passwords or keystroke history are stored by the serial profile system.

ANSI support is deliberately limited to common text/color/cursor operations. No alternate screen, full-screen editor, scroll-region emulation, device-response negotiation, serial file transfer or automatic command scripting is claimed.
