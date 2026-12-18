# Architecture notes

## Product shape

USB Bridge is planned as two cooperating applications:

- **Windows companion:** captures local keyboard/mouse input only while the user explicitly enables a profile, provides configuration, and manages the USB session.
- **Android companion:** presents setup/connection status and handles only input paths that Android officially permits to third-party apps.

## USB reality check

A normal Windows laptop USB-A port operates as a USB host. Connecting it to an Android phone with a standard cable does not make the laptop appear as a USB keyboard/mouse device. Therefore, a direct USB-HID-emulation design cannot be assumed. The first prototype must validate a supported transport (for example, an explicitly authorized ADB session) before the UI is built around it.

## Android input constraints

Android has APIs for ordinary keyboard/mouse events and relative mouse motion (pointer capture) inside apps that implement them. A companion app cannot globally turn arbitrary PC mouse movement into relative camera input for every third-party game. Accessibility-based touch interaction, where applicable, is a separate path with user-visible enablement and limitations; it is not equivalent to a native raw mouse device.

## Prototype milestones

1. Verify device connection and transport on Windows 10 + Galaxy S25 Ultra.
2. Build an Android diagnostics screen showing received test events and connection state.
3. Build Windows input capture with a visible enable/disable toggle and emergency stop.
4. Add keyboard mapping and test text/key events in the companion app.
5. Evaluate relative mouse behavior in a purpose-built test screen before attempting any game-specific profile.
6. Document per-game compatibility honestly; do not promise universal support.

## Non-goals for the first prototype

- Root access.
- Hidden or unattended control.
- Bypassing Android or game security restrictions.
- Claiming Fortnite compatibility before real device testing.
