# Samsung DeX mode

USB Bridge exposes Samsung DeX as an optional desktop-input profile. It is intentionally separate from the standard Android mode.

## Important distinction

DeX is a Samsung Android desktop environment, not a separate USB transport. USB Bridge continues to register the same AOA HID keyboard and mouse devices in both modes. The phone itself enters or exits DeX using Samsung's supported display connection or wireless DeX workflow; this Windows toggle does not launch DeX or force a non-DeX phone to support it.

## Current behavior

- The DeX checkbox is optional and off by default.
- Enabling it selects a separate desktop pointer preset (X/Y sensitivity 1.0, vertical inversion off).
- Disabling it restores the saved standard Android profile.
- The USB/AOA HID connection and normal Android mode do not depend on DeX detection or availability.
- Users can still adjust the pointer sensitivity after selecting the DeX preset.

## Validation still required

The UI and profile selection are implemented, but actual pointer feel, keyboard shortcuts, multi-window behavior, and external-display DeX behavior must be tested on a physical supported Samsung device. The toggle is a profile selector; it is not proof that DeX is currently running.
