# Changelog

All notable changes to KeyGrip are recorded here. Releases use [semantic versioning](https://semver.org/).

## [1.1.0] — 2026-12-20

### Added

- **In-app Help Center** — an offline, searchable window with eleven illustrated topics: overview, quick start, keyboard bindings, profiles and saving, stick response, live preview, the virtual pad and F8 safety key, window/tray shortcuts, ViGEmBus setup, troubleshooting, and about/licensing.
- Contextual **?** buttons beside Profiles, Stick response, Live preview, and Button bindings, plus clickable F8 safety and driver cards and a help button in the error banner.
- **Help** button in the top bar and an **F1** shortcut when the KeyGrip window has focus and F1 is not bound while mapping is live.
- Help search (**Ctrl+F**, **Enter** to open the first result, **Esc** clears then closes), related-topic links, and a **Copy diagnostics** button that never copies bindings or typed text.
- **Copy diagnostics** includes version, driver/hook/mapping status, profile count and name, stick setting, and settings file path.
- Context-sensitive tooltips throughout the main window:
  - keycaps show the control, its current key, and capture/swap behavior;
  - row labels explain what each control sends (digital, trigger 0/255, D-pad, or smoothed analog stick);
  - the status pill and Start/Pause button explain the current state and the next F8 action;
  - profile controls, stick slider, tabs, preview, F8 card, driver footer, error banner, and info card explain their behavior;
  - tooltips wrap, stay open for reading, and show more quickly.
- New **user guide** (`docs/HELP.md`) with quick start, complete controls reference, profiles, analog behavior, shortcuts, driver setup, troubleshooting, privacy, compatibility, and license details.
- New **Help Center screenshot** in the README and user guide.
- Help Center content tests (topic completeness, related links, title/keyword/body search).
- Help screenshot test mode (`helpshot`) for reproducing the documentation image from the published exe.
- Updated build pipeline to regenerate the Help screenshot and include `README.md`, `LICENSE`, `THIRD-PARTY-NOTICES.md`, `CHANGELOG.md`, `docs/HELP.md`, `docs/DEVELOPMENT.md`, and both screenshots in the release zip.

### Changed

- Version bumped to **1.1.0** in the executable metadata and sidebar footer.
- Opening Help clears held controls and suspends keyboard-hook handling so the search box works; closing Help resumes mapping automatically if it was live.
- Sidebar footer version is **v1.1**.
- README reorganized around the Help Center, shortcuts, and full user guide.

## 1.0.0 — 2026-12-20

### Added

- Initial public release under **GPL-3.0-only**.
- Native WPF desktop app on .NET 8 for Windows 10/11 x64.
- Virtual Xbox 360 controller through the ViGEmBus driver: 24 rebindable controls (face buttons, bumpers, triggers, Back, Start, stick clicks, D-pad, and all stick directions).
- Global **F8** start/pause with neutral-input cleanup, pad disconnect, and full keyboard pass-through when paused.
- Key capture with automatic swapping, physical scan-code identity, F8 reservation, Esc cancel, and atomic profile saving.
- Up to 40 local profiles with **+ New**, **Duplicate**, **Reset**, and **Delete**.
- Stick response ramp from 0–200 ms with normalized diagonals, opposite-direction cancellation, and instant-response mode.
- Live controller preview with button/trigger lighting, stick deflection, and per-row state lights.
- Notification-area tray icon with Open, Start/Pause, and Exit actions.
- Inline error banner for missing ViGEmBus or unavailable keyboard capture, with official driver link.
- Handler-level test input socket, real ViGEm/XInput integration tests, app E2E, real focused-input live test, and screenshot automation.
- Portable self-contained single-file Windows x64 build and release zip.

[1.1.0]: https://github.com/jadekitten/keygrip/releases/tag/v1.1.0
