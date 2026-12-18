# Roadmap

## Phase 0 — Feasibility
- [x] Create repository and document goals.
- [x] Record USB host/device and Android input constraints.
- [ ] Verify available USB transport with the target phone.
- [ ] Choose a transport based on measured latency and reliability.

## Phase 1 — Input diagnostics
- [x] Windows connection/status dashboard prototype.
- [x] Android diagnostics screen.
- [x] Windows foreground keyboard and mouse capture.
- [x] Android key event test surface.
- [x] Mouse button, wheel, and relative-motion diagnostics.
- [ ] Verify all input classes on the user's actual laptop and phone.

## Phase 2 — Input and protocol foundation
- [x] Explicit Windows capture start/stop controls.
- [x] Typed, sequenced input event model.
- [x] Versioned protocol envelope encoder.
- [x] Bounded length-prefixed JSON framing.
- [x] Per-game profile model and JSON persistence.
- [ ] Profile editor and profile selection UI.
- [ ] USB transport and device discovery.
- [ ] Streaming, reconnect, timeout, and error handling.

## Phase 3 — Android receiver
- [ ] Implement and validate Android accessory-mode handshake.
- [ ] Receive and validate protocol frames.
- [ ] Add connection state, diagnostics, and disconnect handling.
- [ ] Verify which input behavior Android exposes to the app.

## Phase 4 — Compatibility
- [ ] Test Samsung DeX separately.
- [ ] Test supported games individually.
- [ ] Measure latency, jitter, and dropped events.
- [ ] Publish known limitations and supported configurations.
