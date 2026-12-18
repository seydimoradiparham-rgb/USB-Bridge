# Android Open Accessory implementation notes

## Implemented pieces

- `AoaHandshake` performs the AOA 1.x control-request sequence through an abstract USB control-transfer interface.
- `UsbAccessoryTransport` opens an accessory already exposed by Android, exchanges four-byte big-endian length-prefixed UTF-8 JSON frames, and enforces a 64 KiB frame limit.
- The Android manifest declares USB accessory support as optional and registers an accessory-attach filter.
- The Android app includes a manual accessory scan/connect control.

## AOA control sequence

1. `GET_PROTOCOL` — vendor/device IN request `0xC0`, request `51`, read a two-byte little-endian protocol version.
2. `SEND_STRING` — vendor/device OUT request `0x40`, request `52`, send the six NUL-terminated identity strings at indexes 0 through 5.
3. `START_ACCESSORY` — vendor/device OUT request `0x40`, request `53`.
4. The Android device disconnects and re-enumerates in accessory mode. The host must detect the new accessory device and open its bulk endpoints.
5. The Android companion opens the accessory file descriptor using `UsbManager.openAccessory`.

## Still required

- A concrete Windows USB backend implementing `IAoaControlChannel` and device enumeration.
- Handling the phone's disconnect/re-enumeration between the initial device and accessory-mode device.
- Opening and managing the accessory bulk endpoints on Windows.
- Device-specific validation on the Samsung Galaxy S25 Ultra.
- Latency, throughput, reconnect, and sustained-session testing.

The repository does not yet contain a complete Windows USB driver/backend. Therefore the AOA handshake code is a protocol implementation layer, not a working end-to-end USB connection.
