# USB Bridge

A Windows + Android accessory project for using a PC keyboard and mouse with Android devices over USB, with a focus on low-latency input and future Samsung DeX support.

## Goals

- Use the Windows laptop's physical keyboard and mouse with an Android phone over a wired USB connection.
- Support keyboard and mouse as real system input devices, not just events displayed in a companion app.
- Keep a Windows dashboard for capture, connection status, and game profiles.
- No root requirement.

## Current implementation

### Windows desktop

- Dark WPF dashboard with explicit Start/Stop input capture.
- Explicitly enabled background Raw Input capture, so the bridge can receive the laptop's keyboard and mouse while another PC window is active.
- Full NKRO keyboard report bitmap for simultaneous standard keys, modifiers, F1-F24, and numeric keypad.
- Five-button mouse support (left, right, middle, X1, X2), relative movement, and vertical wheel.
- Typed, sequenced input events with monotonic timestamps.
- Per-game profile controls for horizontal/vertical sensitivity and Y inversion.
- Validated profile persistence under the current user's local application data.
- WinUSB interface enumeration, AOA negotiation, and accessory interface opening.
- AOA HID controller with separate standard keyboard and relative-mouse descriptors.
- Keyboard reports use an NKRO bitmap and include modifier keys plus simultaneous standard keys; mouse reports include five buttons, relative X/Y, and vertical wheel.
- Captured input is sent through AOA HID control requests to Android's system input stack.

### Android companion

- Optional dark Compose diagnostics app.
- Local keyboard and pointer-capture diagnostics.
- Optional AOA accessory stream receiver for protocol testing.
- The companion app is not required for AOA HID keyboard/mouse input delivery.

## How system input works

The intended path is Android Open Accessory (AOA) mode with AOA HID support:

1. Windows negotiates AOA with the phone.
2. The phone re-enumerates in accessory mode.
3. Windows opens the accessory interface using WinUSB.
4. For AOA protocol v2+, Windows registers a standard HID keyboard and a relative HID mouse.
5. Windows converts foreground Raw Input events into standard HID reports. Android receives those reports as system input devices, rather than relying on an Android app to inject events into other apps.

AOA HID requires protocol v2+ and a compatible WinUSB driver binding for the relevant USB interfaces. The project does not automatically replace device drivers.

## Important validation status

The AOA HID implementation is now present in the repository, but **physical operation has not yet been verified on the Samsung Galaxy S25 Ultra**. In particular, the initial WinUSB binding, AOA re-enumeration, AOA HID v2 support, and actual mouse/keyboard delivery still need testing with the phone and cable.

Successful CI compilation is not proof of successful hardware operation. Game compatibility and latency must also be tested on the real device; no universal Fortnite compatibility is claimed.

## Target test setup

- Samsung Galaxy S25 Ultra
- Windows 10 laptop
- USB-A to USB-C data cable

## Principles

- No root access.
- Clear, opt-in capture and transparent connection state.
- Keyboard is a first-class feature alongside the mouse.
- Prefer documented USB/Android behavior over fragile workarounds.
- Do not label mockups or untested hardware paths as finished functionality.
