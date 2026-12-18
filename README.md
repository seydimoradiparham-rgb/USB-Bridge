# USB Bridge

A Windows + Android companion project for using a PC keyboard and mouse with Android devices over USB, with a focus on low-latency input and future Samsung DeX support.

## Goals

- Windows desktop companion for input capture, connection status, and game profiles.
- Android companion app for USB accessory reception and diagnostics.
- Keyboard mapping and mouse configuration profiles.
- USB transport with diagnostics and safe disconnect handling.\n- Windows USB scan, AOA negotiation, accessory endpoint opening, and input forwarding workflow.
- No root requirement.

## Current implementation

### Windows desktop

- Dark WPF dashboard with explicit Start/Stop input capture.
- Foreground-only Raw Input capture for keyboard, mouse movement, buttons, and wheel.
- Typed, sequenced input events with monotonic timestamps.
- Per-game profile controls for horizontal/vertical sensitivity and Y inversion.
- Validated profile persistence under the current user's local application data.
- Protocol v1 JSON envelope encoder, profile-aware key mapping/sensitivity, and bounded stream framing.

### Android companion

- Dark Compose companion UI with a live remote-input test surface.\n- Received Windows mouse movement updates an on-screen cursor; mouse buttons update button state.\n- Received keyboard events update pressed-key state and a text preview (letters, digits, space, backspace, enter).\n- These actions execute only inside the companion app test surface; they are not system-wide input injection.
- Pointer capture toggle; Escape and app pause release pointer capture.
- USB accessory scan/connect/disconnect controls.
- Android Open Accessory stream receiver for length-prefixed UTF-8 JSON messages.
- Optional accessory feature declaration and attach intent filter.

### USB status — important

The repository now includes SetupAPI USB interface enumeration, WinUSB device/interface wrappers, bulk endpoint stream handling, the AOA control-request sequence, a Windows dashboard flow for USB scan/AOA/accessory opening, Windows input-event forwarding when a transport is active, and an Android accessory receiver with protocol hello. **Physical end-to-end USB operation is not yet verified.** The code paths now include Windows accessory transport and Android-side processing of received events in the companion app test surface, but the target phone still needs a compatible WinUSB driver binding and a successful AOA re-enumeration/accessory session. No successful physical USB session has been confirmed on the Samsung Galaxy S25 Ultra.

## Important compatibility notes

Android pointer capture is scoped to the app that owns focus. A companion app cannot automatically force every third-party game to accept captured mouse motion or arbitrary touch injection. Compatibility must be tested per game and device; universal Fortnite compatibility is not claimed.

A normal Windows laptop USB-A port is a USB host. The no-root approach being developed uses Android Open Accessory mode, where Windows must perform the AOA control handshake, detect the phone's re-enumeration, and open the accessory bulk endpoints. A compatible Windows USB backend/driver is still required.

## Target test setup

- Samsung Galaxy S25 Ultra
- Windows 10 laptop
- USB-A to USB-C data cable

## Principles

- No root access.
- Clear, opt-in capture and transparent connection state.
- Keep keyboard input as a first-class feature alongside mouse input.
- Prefer documented Android APIs and predictable behavior over fragile workarounds.
- Do not label UI mockups as working USB connectivity.
