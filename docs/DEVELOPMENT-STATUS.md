# Development status

Last updated: 2026-12-18

## Implemented in repository

- Android Compose diagnostic screen with dark gaming-oriented styling.
- Android key down/up event log while the app is focused.
- Android pointer-capture toggle, relative mouse diagnostics, and Escape/app-pause release.
- Android USB accessory scan, connect, disconnect, and attach-intent handling.
- Android accessory stream receiver with bounded four-byte big-endian length-prefixed JSON frames.
- Windows WPF diagnostics dashboard with explicit Start/Stop Capture controls.
- Foreground-only Windows Raw Input capture for keyboard, relative mouse movement, buttons, and wheel.
- Typed, sequenced Windows input events with monotonic microsecond timestamps.
- Release-all event emitted when capture stops.
- Protocol v1 envelope encoder with saved key mapping and mouse sensitivity/inversion support.
- Bounded length-prefixed UTF-8 JSON stream framing (64 KiB maximum frame).
- Bidirectional stream transport session abstraction.
- AOA 1.x control-request handshake and WinUSB control-transfer adapter.
- SetupAPI enumeration of present USB interface paths, WinUSB interface initialization, and bulk IN/OUT stream wrapper.
- Per-game profile model, settings UI, validation, and atomic JSON persistence.
- Version 1 JSON Schema for input event messages.
- AOA implementation notes and per-game compatibility test plan.
- GitHub Actions workflow for Android and Windows builds, with build artifact upload configured.

## Not implemented yet

- Tested WinUSB-compatible driver binding and device-specific USB validation.
- Windows UI/workflow to select the initial phone, run AOA negotiation, handle re-enumeration, and select the accessory interface.
- Wiring the discovered Windows accessory bulk stream into the input event pipeline.
- Wiring Windows Raw Input events into the live USB transport.
- End-to-end accessory data exchange with the target phone.
- Translating received events into input for other Android apps or games.
- Game-specific compatibility and latency measurements.
- DeX validation, signed installers, and production releases.

## Validation status

- A Windows desktop build passed after the stream framing and profile-persistence layers were added.
- An Android debug build passed after aligning Java and Kotlin to JVM 17 and replacing an unavailable Material icon.
- Newer Android accessory integration, profile UI, AOA/WinUSB layers, and bulk-stream code are awaiting a fresh CI result.
- No physical USB connection or game compatibility has been verified on the Samsung Galaxy S25 Ultra.

This repository remains an active development prototype, not a production-ready bridge.
