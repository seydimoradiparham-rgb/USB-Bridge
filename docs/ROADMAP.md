# Roadmap

## Phase 0 — Feasibility
- [x] Create repository and document goals.
- [x] Record USB host/device and Android input constraints.
- [x] Select Android Open Accessory as the no-root transport candidate.
- [ ] Verify accessory mode on the target Samsung phone and validate driver compatibility.
- [ ] Validate a Windows USB backend/driver.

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
- [x] Bidirectional stream transport abstraction.
- [x] Per-game profile model, settings UI, and JSON persistence.
- [x] Connect the Windows capture pipeline to the transport session.\n- [x] Add Windows UI for USB scan, AOA negotiation, accessory re-scan, and bulk-channel opening.\n- [x] Add Android hello and Windows message reception logging.

## Phase 3 — USB and Android receiver
- [x] Implement AOA control-request sequence behind a USB backend interface.
- [x] Add SetupAPI USB interface enumeration and WinUSB session/control/bulk-stream wrappers.
- [x] Android accessory receiver and manual scan/connect UI.
- [x] Android accessory attach intent registration.
- [ ] Validate WinUSB driver binding and select the target phone interface.
- [ ] Handle accessory-mode re-enumeration and select the new accessory interface.
- [ ] Connect the Windows bulk stream to the event pipeline and exchange protocol frames end-to-end.
- [ ] Add robust reconnect, timeout, and error recovery.

## Phase 4 — Compatibility
- [ ] Test Samsung DeX separately.
- [ ] Test supported games individually.
- [ ] Measure latency, jitter, and dropped events.
- [ ] Publish known limitations and supported configurations.
