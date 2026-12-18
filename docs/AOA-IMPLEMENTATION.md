# Android Open Accessory implementation notes

## Implemented pieces

- `WinUsbDeviceEnumerator` enumerates present USB interface paths and extracts VID/PID when available.
- `WinUsbDeviceSession` opens a known device interface path and initializes its default WinUSB interface.
- `WinUsbControlChannel` adapts WinUSB control transfers to the AOA handshake interface.
- `AoaHandshake` performs the AOA 1.x control-request sequence.
- `WinUsbBulkStream` discovers and wraps the first bulk IN/OUT endpoint pair on the selected interface.
- `StreamInputTransport` exchanges bounded length-prefixed protocol envelopes over a duplex stream.
- Android `UsbAccessoryTransport` opens an accessory already exposed by Android and exchanges the same four-byte big-endian length-prefixed UTF-8 JSON frames.
- The Android manifest declares USB accessory support as optional, registers an accessory-attach filter, and the app offers scan/connect/disconnect controls.

## AOA control sequence

1. `GET_PROTOCOL` — vendor/device IN request `0xC0`, request `51`, read a two-byte little-endian protocol version.
2. `SEND_STRING` — vendor/device OUT request `0x40`, request `52`, send the six NUL-terminated identity strings at indexes 0 through 5.
3. `START_ACCESSORY` — vendor/device OUT request `0x40`, request `53`.
4. The Android device disconnects and re-enumerates in accessory mode. The host must detect the new interface path and open its bulk endpoints.
5. The Android companion opens the accessory file descriptor using `UsbManager.openAccessory`.

## Still required

- A tested WinUSB-compatible driver binding for the target Samsung phone in its initial USB mode and after accessory-mode re-enumeration.
- Windows UI/workflow to select the initial phone interface, run the handshake, wait for re-enumeration, and select the new accessory interface.
- Device-specific validation of the endpoint descriptors and data exchange on the Samsung Galaxy S25 Ultra.
- Wire the Windows Raw Input capture callbacks into `StreamInputTransport.SendInputAsync` using the active profile.
- Validate Android frame reception, reconnect behavior, latency, throughput, and long-running stability.
- Confirm what input behavior the Android app can expose to other apps and games; the receiver alone does not grant system-wide input injection.

The USB plumbing now has reusable WinUSB and AOA layers, but the end-to-end Windows-to-phone connection is not yet verified or exposed as a working Connect button. Do not treat this as a finished USB bridge.

## Desktop UI flow added

The Windows dashboard now exposes three explicit actions:

1. **SCAN USB** — lists present USB device interface paths and any VID/PID parsed from them.
2. **START AOA** — opens the selected interface through WinUSB and sends the AOA control-request sequence. If accepted, the phone should disconnect and re-enumerate.
3. **OPEN ACCESSORY** — after scanning again, accepts only the AOA accessory identifiers (VID 18D1 / PID 2D00 or 2D01), opens the bulk IN/OUT endpoints, and starts the framed protocol session.

When the accessory stream is active, foreground Windows Raw Input events are serialized through the selected profile and sent to Android. The Android receiver sends a protocol hello message on connection; the Windows event log displays received message types.

### Driver prerequisite and safety

The selected initial phone interface must already be accessible through WinUSB for **START AOA** to work. A device path appearing in the scan list does not mean WinUSB is installed or bound. This app deliberately does not install or replace USB drivers automatically. Driver binding can affect device functions such as MTP/file transfer, so verify the device's current driver and retain a way to restore it before changing anything.

The dashboard is a connection workflow prototype. Successful compilation does not prove that the Samsung device exposes a WinUSB-compatible initial interface, that AOA re-enumeration will work with its driver configuration, or that a third-party game accepts the received input.
