# USB Bridge

A Windows + Android companion project for using a PC keyboard and mouse with Android devices over USB, with a focus on low-latency input and future Samsung DeX support.

## Goals

- Windows desktop companion for connection status, input configuration, and game profiles.
- Android companion app for receiving and translating supported input events.
- Keyboard mapping and mouse configuration profiles.
- USB transport with diagnostics and safe disconnect handling.
- No root requirement.

## Important compatibility note

Android exposes standard keyboard and mouse input APIs, including relative mouse motion and pointer capture for apps that implement them. A companion app cannot automatically force every third-party game to accept captured mouse motion or arbitrary touch injection. Compatibility must be tested per game and device; this project will not claim universal Fortnite or game compatibility.

## Planned structure

```text
USB-Bridge/
├── Windows/
│   ├── DesktopApp/
│   ├── InputEngine/
│   └── UsbTransport/
├── Android/
│   └── app/
├── Protocol/
└── docs/
```

## Target test setup

- Samsung Galaxy S25 Ultra
- Windows 10 laptop
- USB-A to USB-C data cable

## Development status

Project initialized. Architecture and compatibility research are in progress; no working input bridge has been implemented yet.

## Principles

- No root access.
- Clear, opt-in permissions and transparent explanations.
- Keep keyboard input as a first-class feature alongside mouse input.
- Prefer documented Android APIs and predictable behavior over fragile workarounds.
