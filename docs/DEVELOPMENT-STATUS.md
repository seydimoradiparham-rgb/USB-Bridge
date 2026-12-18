# Development status

Last updated: 2026-12-18

## Implemented in repository

- Android Compose diagnostic screen with dark gaming-oriented styling.
- Android key down/up event log while the app is focused.
- Android pointer-capture toggle, relative mouse diagnostics, and Escape/app-pause release.
- Android USB accessory scan, connect, disconnect, and attach-intent handling.
- Android accessory stream receiver with bounded four-byte big-endian length-prefixed JSON frames.
- Windows WPF diagnostics dashboard with explicit Start/Stop Capture controls.\n- Windows USB interface scan and selection UI.\n- Windows AOA negotiation action and accessory-mode re-scan workflow.\n- Windows accessory interface validation (18D1:2D00 / 18D1:2D01), bulk endpoint opening, and protocol session startup.\n- Foreground Raw Input forwarding through the active profile to the USB transport when connected.\n- Android-to-Windows protocol hello message and incoming envelope validation.
- Foreground-only Windows Raw Input capture for keyboard, relative mouse movement, buttons, and wheel.
- Typed, sequenced Windows input events with monotonic microsecond timestamps.
- Release-all event emitted when capture stops.
- Protocol v1 envelope encoder with saved key mapping and mouse sensitivity/inversion support.
- Bounded length-prefixed UTF-8 JSON stream framing (64 KiB maximum frame).
- Bidirectional stream transport session abstraction.
- AOA control-request handshake and WinUSB control-transfer adapter.
- AOA HID keyboard and relative-mouse registration (protocol v2+) with standard report descriptors.
- Background Windows Raw Input forwarding while capture is explicitly enabled.
- NKRO keyboard HID report bitmap with modifiers, F1-F24 and numeric keypad mappings.
- Five-button mouse HID reports including X1/X2 side buttons, relative motion, and wheel.
- SetupAPI enumeration of present USB interface paths, WinUSB interface initialization, and bulk IN/OUT stream wrapper.
- Per-game profile model, settings UI, validation, and atomic JSON persistence.
- Version 1 JSON Schema for input event messages.
- AOA implementation notes and per-game compatibility test plan.
- GitHub Actions workflow for Android and Windows builds, with build artifact upload configured.

## Not implemented yet

- Tested WinUSB-compatible driver binding and device-specific USB validation.
- Physical validation of the Windows UI workflow: select initial WinUSB interface, run AOA, rescan after re-enumeration, and select the accessory interface.
- Validating the discovered Windows accessory control interface and AOA HID report delivery on physical hardware.
- Physical end-to-end validation of Windows Raw Input forwarding through the USB transport.
- End-to-end accessory data exchange with the target phone (the code path is wired; hardware operation remains unverified).
- Physical verification of AOA HID keyboard and mouse delivery on the Samsung Galaxy S25 Ultra.
- Game-specific compatibility and latency measurements.
- DeX validation, signed installers, and production releases.

## Validation status

- Windows WPF Release build passed on commit `dcddf1f`.
- Android debug APK build passed on commit `dcddf1f`.
- CI uploaded `usb-bridge-windows-x64` and `usb-bridge-android-debug` artifacts for that commit.
- The build result validates compilation only; it does not validate USB hardware behavior.
- No physical USB connection, AOA HID input delivery, or game compatibility has been verified on the Samsung Galaxy S25 Ultra.

This repository remains an active development prototype, not a production-ready bridge.
