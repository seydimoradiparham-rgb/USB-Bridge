# Android Open Accessory implementation notes

## Implemented pieces

- `WinUsbDeviceEnumerator` enumerates present USB interface paths and extracts VID/PID when available.
- `WinUsbDeviceSession` opens a known device interface path and initializes its default WinUSB interface.
- `WinUsbControlChannel` adapts WinUSB control transfers to the AOA handshake interface.
- `AoaHandshake` performs the AOA control-request sequence and retains the negotiated protocol version.
- `AoaHidController` registers separate standard HID keyboard and relative-mouse descriptors through AOA HID requests 54–57, then sends keyboard and mouse reports directly to Android's system input stack.
- `WinUsbBulkStream` discovers and wraps the first bulk IN/OUT endpoint pair on the selected interface.
- `StreamInputTransport` exchanges bounded length-prefixed protocol envelopes over a duplex stream.
- Android `UsbAccessoryTransport` opens an accessory already exposed by Android and exchanges the same four-byte big-endian length-prefixed UTF-8 JSON frames.
- The Android manifest declares USB accessory support as optional, registers an accessory-attach filter, and the app offers scan/connect/disconnect controls.

## AOA control sequence

1. `GET_PROTOCOL` — vendor/device IN request `0xC0`, request `51`, read a two-byte little-endian protocol version.
2. `SEND_STRING` — vendor/device OUT request `0x40`, request `52`, send the six NUL-terminated identity strings at indexes 0 through 5.
3. `START_ACCESSORY` — vendor/device OUT request `0x40`, request `53`.
4. The Android device disconnects and re-enumerates in accessory mode. The host must detect the new interface path and reopen it through WinUSB.
5. For AOA protocol v2+, register a keyboard and a mouse using `REGISTER_HID` (54), upload descriptors with `SET_HID_REPORT_DESC` (56), and send reports with `SEND_HID_EVENT` (57). `UNREGISTER_HID` (55) is used during clean shutdown.
6. The optional Android companion can still open the accessory file descriptor for diagnostics; system-wide input does not depend on the companion app.

## Still required

- A tested WinUSB-compatible driver binding for the target Samsung phone in its initial USB mode and after accessory-mode re-enumeration.
- Windows UI/workflow to select the initial phone interface, run the handshake, wait for re-enumeration, and select the new accessory interface.
- Device-specific validation of the endpoint descriptors and data exchange on the Samsung Galaxy S25 Ultra.
- Verify AOA protocol v2 HID support and WinUSB access on the Samsung Galaxy S25 Ultra.
- Validate physical keyboard/mouse reports, modifier combinations, simultaneous keys, relative motion, wheel, disconnect cleanup, and long-running stability.
- Measure latency and test app/game compatibility on the actual device.

The Windows input path now targets AOA HID rather than trying to inject events from the Android companion app. AOA HID is designed to expose the accessory's registered keyboard and mouse as Android system input devices. Physical operation on the target Samsung phone remains unverified.

## Desktop UI flow added

The Windows dashboard now exposes three explicit actions:

1. **SCAN USB** — lists present USB device interface paths and any VID/PID parsed from them.
2. **START AOA** — opens the selected interface through WinUSB and sends the AOA control-request sequence. If accepted, the phone should disconnect and re-enumerate.
3. **ENABLE HID KEYBOARD + MOUSE** — after scanning again, accepts only the AOA accessory identifiers (VID 18D1 / PID 2D00 or 2D01), opens the accessory control interface, and registers the HID keyboard and relative mouse.

When HID registration succeeds, foreground Windows Raw Input events are converted to standard HID reports. Android receives them through its normal system input stack; the companion app is not required for typing or pointer delivery.

### Driver prerequisite and safety

The selected initial phone interface must already be accessible through WinUSB for **START AOA** to work. A device path appearing in the scan list does not mean WinUSB is installed or bound. This app deliberately does not install or replace USB drivers automatically. Driver binding can affect device functions such as MTP/file transfer, so verify the device's current driver and retain a way to restore it before changing anything.

The dashboard and AOA HID backend are implemented but still require physical validation. Successful compilation does not prove that the Samsung device exposes a WinUSB-compatible initial interface, supports AOA HID v2, or that every game accepts mouse/keyboard input.
