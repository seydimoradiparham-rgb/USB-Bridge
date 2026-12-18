# Game compatibility and input test plan

A successful USB connection does not imply that a game accepts mouse-look or keyboard mapping. Compatibility is a separate test result for each game, Android version, and control mode.

## Test stages

| Stage | What it proves | What it does not prove |
|---|---|---|
| Android diagnostics | The app receives physical mouse/key events while focused | That another game receives them |
| USB loopback | Windows and Android exchange framed messages | That input can be injected into other apps |
| Foreground input integration | A supported Android input path works in a controlled test app | Universal game compatibility |
| Per-game test | A specific game accepts the documented control path | Compatibility with future game updates |

## Compatibility labels

- **Not tested** — no device/game test has been performed.
- **Diagnostics only** — the USB Bridge test app receives the event.
- **Partial** — some controls work, but mouse-look or key mapping is incomplete.
- **Verified on device** — tested on a named device, Android version, and game version.

## Test record template

- Device:
- Android version:
- Game and version:
- USB transport mode:
- Keyboard keys tested:
- Mouse relative motion tested:
- Mouse buttons tested:
- Pointer behavior:
- Disconnect/reconnect result:
- Known limitations:

Do not advertise Fortnite or any other game as supported until a reproducible test record exists. Android pointer capture is scoped to the app that owns focus; it does not grant a companion app universal control over third-party games.
