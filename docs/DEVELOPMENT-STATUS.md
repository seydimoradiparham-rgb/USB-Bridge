# Development status

Last updated: 2026-12-18

## Implemented in repository

- Android Compose diagnostic screen with dark gaming visual design.
- Android key down/up event log while the app is focused.
- Android pointer-capture toggle and relative mouse diagnostic handling.
- Escape releases pointer capture.
- Bounded in-memory event history and clear action.
- WPF desktop UI prototype.
- Typed C# input event and game profile models.
- Version 1 JSON Schema for input event messages.
- USB transport investigation notes and per-game compatibility test plan.
- GitHub Actions workflow intended to build Android and Windows projects.

## Not implemented yet

- Windows global/raw input capture.
- Windows-to-Android USB transport.
- AOA handshake and accessory-mode data exchange.
- Streaming/replay of keyboard and mouse events.
- Android input translation for other applications.
- Game-specific compatibility.
- Signed installers or release APK/EXE.

## Validation status

The repository changes have been committed, but a successful CI build has not yet been observed. Treat the current Android and Windows projects as development prototypes, not production-ready applications.
