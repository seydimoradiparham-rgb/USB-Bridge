# USB transport design

## Current constraint

The Windows laptop is the USB host when its USB-A port is connected to the phone. A normal desktop application cannot make that host port enumerate as a USB HID keyboard/mouse device. Android USB Host and Android Open Accessory (AOA) are different roles and must not be conflated.

## Candidate transport: Android Open Accessory (AOA)

AOA lets an Android device enter accessory mode while the external accessory remains the USB host. A Windows implementation would need to perform the AOA protocol handshake over a supported USB interface, then exchange framed data over the accessory bulk endpoints. The exact device/driver access path on Windows must be validated on the target Samsung firmware before committing to this route.

## Required proof-of-concept

1. Detect the connected Android device and read its USB descriptors.
2. Confirm whether the device supports AOA and can switch into accessory mode.
3. Re-enumerate and identify the accessory-mode interface.
4. Exchange a small versioned PING/PONG frame in both directions.
5. Handle unplug, permission/driver failures, and reconnect.
6. Only after transport is stable, stream keyboard and mouse events.

## Why this is not ordinary HID emulation

The phone is not expected to see the Windows laptop as a plug-and-play USB HID peripheral. The Android companion app participates in the accessory protocol and receives the data. A separate external HID-capable microcontroller would be another architecture, but is not the first implementation target.

## Security and reliability

- No root requirement.
- No hidden input capture: the desktop app must show when capture is active.
- Do not capture passwords or text from unrelated apps.
- Provide a visible stop/disconnect action.
- Use bounded message sizes, protocol versioning, and sequence numbers.
- Treat disconnects as normal and release all held keys/buttons.
- Never claim third-party game compatibility solely because the diagnostic app receives events.
