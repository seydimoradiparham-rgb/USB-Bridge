# USB Bridge

A Windows + Android companion project for using a PC keyboard and mouse with Android devices over USB, with a focus on low-latency input and future Samsung DeX support.

## Goals

- Windows desktop companion for connection status, input configuration, and game profiles.
- Android companion app for receiving and translating supported input events.
- Keyboard mapping and mouse configuration profiles.
- USB transport with diagnostics and safe disconnect handling.
- No root requirement.

## Current implementation

The Android app now contains a first **local input diagnostics** screen:

- Dark gaming-oriented Compose UI.
- Live key down/up event log while the app has focus.
- Pointer capture toggle using Android's documented pointer-capture API.
- Relative mouse delta and mouse-button diagnostics where the Android device and mouse report them.
- Escape key releases pointer capture.
- Bounded event log with a clear action.

This is an on-device test bench only. It does **not** yet receive the Windows laptop's built-in keyboard/mouse over USB. The Windows desktop is still a UI prototype, and no APK/EXE release has been built or verified yet.

## Important compatibility and hardware notes

Android exposes standard keyboard/mouse input APIs, including pointer capture for the app that owns focus. A companion app cannot automatically force every third-party game to accept captured mouse motion or arbitrary touch injection. Compatibility must be tested per game and device; universal Fortnite compatibility is not claimed.

A normal Windows laptop USB-A port operates as a USB host and cannot simply pretend to be a USB keyboard/mouse peripheral to the phone. A no-root USB implementation needs a deliberate transport design (for example Android Open Accessory with a suitable Windows-side USB interface, or an external USB HID-capable bridge). The transport must be implemented and tested before the apps can exchange input events.

## Target test setup

- Samsung Galaxy S25 Ultra
- Windows 10 laptop
- USB-A to USB-C data cable

## Principles

- No root access.
- Clear, opt-in permissions and transparent explanations.
- Keep keyboard input as a first-class feature alongside mouse input.
- Prefer documented Android APIs and predictable behavior over fragile workarounds.
- Do not label UI mockups as working USB connectivity.
