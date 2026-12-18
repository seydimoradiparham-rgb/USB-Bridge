# Development status

Last updated: 2026-12-18

## Implemented in repository

- Android Compose diagnostic screen with a dark gaming-oriented visual design.
- Android key down/up event log while the app is focused.
- Android pointer-capture toggle, relative mouse diagnostics, and Escape release.
- Bounded in-memory Android event history and clear action.
- Windows WPF diagnostics dashboard with explicit Start/Stop Capture controls.
- Foreground-only Windows Raw Input capture for keyboard, relative mouse movement, buttons, and wheel.
- Typed, sequenced Windows input events with monotonic microsecond timestamps.
- Release-all event emitted when capture stops.
- Protocol v1 envelope encoder for typed input events.
- Bounded length-prefixed UTF-8 JSON stream framing (64 KiB maximum frame).
- Per-game profile model and validated atomic JSON profile persistence.
- Version 1 JSON Schema for input event messages.
- USB transport investigation notes and per-game compatibility test plan.
- GitHub Actions workflow for Android and Windows builds.

## Not implemented yet

- Windows-to-Android USB transport.
- Android Open Accessory handshake and accessory-mode data exchange.
- Streaming encoded events over a live USB connection.
- Receiving and interpreting bridge events in the Android app.
- Translation of events into input for other Android apps or games.
- Game-specific compatibility and latency measurements.
- Profile editor UI and profile selection controls.
- Signed installers or release APK/EXE.

## Validation status

The Windows build passed before the latest protocol and profile additions. The Android build previously failed because Java and Kotlin JVM targets differed; both are now configured for JVM 17 and a fresh CI run is pending. The newest changes must pass CI before being considered build-verified. No USB connection or game compatibility has been verified on the target Samsung phone yet.

This repository is an active development prototype, not a production-ready bridge.
