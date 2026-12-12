# Validation — 1.10.1

Prepared on 2026-12-12. This patch retains the 1.10.0 test coverage and adds:

- Hidden gauges before numeric data, visible gauges after valid readings, and complete disappearance after unavailable readings even when the connection badge refreshes.
- One-second telemetry timer scheduling; existing foreground/Serial serialization and non-overlap guards retained.
- Application menu gutter disabled; screenshots of the telemetry/app screens in dark and light themes for visual spacing review.
- Primary scrcpy command selects software decoding for exact frame dimensions, while legacy compatibility arguments exclude the new option. The installed primary binary's help/version output accepts the option without contacting a device.
- Runner-to-host texture metadata delivery enables both capture buttons; changed stream dimensions update the host; missing dimensions disable capture. All toolbar buttons keep automatic hints disabled.
- Existing active-image crop geometry, JPEG frames, AVI RIFF/index finalization and host shutdown checks.

The regression suite and WinForms workflow suite run locally without Android devices. Workflows also run as self-contained win-x86 on this 64-bit Windows host. Release checks cover product versions, PE architecture, portable contents, source manifest/current-source equality and SHA-256 asset checksums.

Not covered: a physical TV/GPU showing scrcpy video, real COM adapters, native 32-bit Windows, and elevated clean-install/upgrade scenarios. The hardware-decoder issue is addressed through the software decoding launch configuration and metadata/control tests; physical capture must still be confirmed on the user's target. Software decoding can increase PC CPU usage. Screen capture requires a visible, uncovered TV Control window and records video only. Packages are unsigned.
