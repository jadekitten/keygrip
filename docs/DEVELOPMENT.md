# KeyGrip development notes

KeyGrip's source is licensed under **GPL-3.0-only** — see [../LICENSE](../LICENSE). Third-party components remain under their own licenses; see [../THIRD-PARTY-NOTICES.md](../THIRD-PARTY-NOTICES.md).

## Layout

| Path | Purpose |
|---|---|
| `src/KeyGrip.Core` | Platform-neutral input model: keys, controller metadata, mapping engine, profile storage, the global keyboard hook, and the ViGEm output worker. |
| `src/KeyGrip.App` | WPF desktop app: window, theme, binding editor, live controller drawing, profiles, tray icon, and `AppController` (the glue between hook, engine, store, and pad). |
| `tests/KeyGrip.Tests` | Dependency-free test executable: unit tests, real ViGEm/XInput integration, app-level E2E, focused live input test, and screenshot capture. |
| `scripts/make_icon.py` | Draws the app icon from scratch with Pillow. |
| `scripts/build.ps1` | Build, test, publish a self-contained single-file exe, verify it, and create the release zip. |
| `artifacts/` | Ignored output: test reports, screenshots, publish staging. |
| `dist/` | Final portable deliverables. |

## Input path

```text
physical keyboard
  → WH_KEYBOARD_LL hook (KeyboardHook, UI thread)
  → AppController.HandleHookKey  (capture? F8? mapped?)
  → MappingEngine                (pure digital + analog state)
  → PadFrame                     (immutable 7-field snapshot)
  → VirtualPadOutput worker      (coalesces newest frame, maps to ViGEm)
  → ViGEmBus → virtual Xbox 360 Controller → XInput game
```

Important details:

- `HandleHookKey` returns `true` only when a key is swallowed. Unmapped keys return `false`, so the hook passes them to `CallNextHookEx`.
- F8 is reserved and is handled even while mapping is paused. During key capture, every non-modifier key is swallowed and F8/Esc cancel capture.
- The hook callback never connects or disconnects the pad. It only updates the engine and enqueues a frame. `VirtualPadOutput` owns device I/O on a dedicated worker thread so a slow driver call cannot stall the keyboard hook.
- Frames are coalesced: the newest frame wins. On connect, the worker sends a one-unit axis nudge followed by neutral; this flushes ViGEmBus's random first hot-plug report before the pad is marked ready.
- A key's identity is `(scan code, extended flag)` when a scan code exists, otherwise its virtual key. Changing keyboard layout does not break bindings. `VirtualKey` is kept for the display name and as a fallback.
- `MappingEngine` takes a monotonic millisecond clock on every call. That makes stick ramps, diagonals, direction reversal, and cancellation deterministic in tests without sleeping.
- Bindings are unique per profile. `MappingEditor.Rebind` swaps keys when the requested key already belongs to another control.

## Data

`%APPDATA%\KeyGrip\profiles.json` is versioned JSON (format version 1):

```json
{
  "Version": 1,
  "SelectedProfileId": "default",
  "StickResponseMs": 55,
  "Profiles": [
    {
      "Id": "default",
      "Name": "Default",
      "Bindings": {
        "A": { "ScanCode": 57, "Extended": false, "VirtualKey": 32, "Name": "Space" }
      }
    }
  ]
}
```

`ProfileStore` writes to `profiles.json.tmp` and atomically moves it over the target. `ProfileNormalizer` fills missing controls, removes duplicate/reserved keys, clamps values, deduplicates names and IDs, and restores safe fallbacks. Unreadable or newer-format files are backed up beside the original before defaults are returned.

## Running tests

Build the test harness:

```powershell
dotnet build .\tests\KeyGrip.Tests\KeyGrip.Tests.csproj -c Release
```

The test executable is `tests\KeyGrip.Tests\bin\Release\net8.0-windows\KeyGrip.Tests.dll`.

| Command | Coverage |
|---|---|
| `dotnet <tests.dll> unit` | Pure core: defaults, key names, rebinding/swaps, F8 rejection, every digital mask, triggers, repeats, analog ramp/normalization, validation, normalizer, atomic profile save/load, corrupt and future-format backups. |
| `dotnet <tests.dll> selftest` | The unit suite plus live ViGEm virtual pad ↔ XInput round trip and (when the environment permits synthetic input) a real `WH_KEYBOARD_LL` callback test. |
| `dotnet <tests.dll> e2e <KeyGrip.exe> <artifacts-dir>` | Launches the real exe, drives the app-level key handler through a loopback test socket, verifies actual XInput output for buttons/triggers/sticks, live rebind + persistence, F8 pause/resume and pass-through while paused, and clean shutdown. |
| `dotnet <tests.dll> live <KeyGrip.exe> <artifacts-dir>` | Launches the real exe with mapping on and waits for the user to bring its window to the foreground. Then uses real `SendInput` for Space, W+D, and F8. It refuses to send keys until KeyGrip is confirmed foreground. |
| `dotnet <tests.dll> screenshot <KeyGrip.exe> <artifacts-dir> <out.png>` | Runs the real app in a held-input showcase state and lets its snapshot switch render the WPF visual tree to PNG. |
| `dotnet <tests.dll> xinput` | Prints the four XInput slots; handy when diagnosing an occupied slot. |

`scripts\build.ps1` runs the build, `selftest`, `e2e` for the normal build, publishes the single-file exe, then repeats `e2e` and `screenshot` against the published exe. The live focus test is run separately because it needs a person to focus the foreground window.

In an offline environment, point the build at a folder of locally available `.nupkg` files with `.\scripts\build.ps1 -PackageSource <folder>`. The folder must contain the pinned .NET 8.0.19 runtime packs (`Microsoft.NETCore.App.Runtime.win-x64`, `Microsoft.WindowsDesktop.App.Runtime.win-x64`, `Microsoft.AspNetCore.App.Runtime.win-x64`, `Microsoft.NETCore.App.Host.win-x64`) and `Nefarius.ViGEm.Client` 1.21.256; extracted packages are cached under `artifacts\nuget-cache`.

### Sandbox / UIPI limitation

The automation shell used while creating KeyGrip runs at Windows **Low** integrity. Windows User Interface Privilege Isolation (UIPI) silently discards `SendInput` aimed at a higher-integrity foreground window unless the target window is also Low integrity and foreground. As a result:

- The standalone hook test in `selftest` detects this (via `GetAsyncKeyState`) and reports **SKIP** instead of a false failure.
- The `e2e` suite uses the opt-in loopback test transport. The transport calls `AppController.ProcessSimulatedKey`, which is the exact same handler the hook calls. This is not a mock of the mapping engine or virtual pad: every frame still goes through ViGEm to XInput.
- The `live` suite uses real `SendInput` with a human focus handoff and verifies true hook delivery. Its report lives in `artifacts/live/live/live-report.md`.

When UIPI is not blocking them (normal user session), `selftest`'s hook test runs automatically and the `live` suite is redundant.

## App-only switches

These switches exist for automation, screenshots, and testing. They are harmless but not needed in normal use.

| Switch | Effect |
|---|---|
| `--profile <path>` | Use a specific profile JSON file instead of `%APPDATA%\KeyGrip\profiles.json`. |
| `--start` | Start mapping immediately after the window loads. |
| `--screenshot <path>` | Render the window content to PNG via `RenderTargetBitmap`, then exit. |
| `--screenshot-delay <ms>` | Delay before the snapshot; default `500`. |
| `--test-port <port> --test-token <token>` | Open a loopback-only line protocol. Disabled unless both are present. |

Test socket protocol (one UTF-8 line in, one line out):

```text
HELLO <token>                         → READY hook=ok driver=ok
KEY <down|up> <vk> <scan> <0|1>      → OK handled=<0|1> on=<0|1> connected=<0|1> buttons=0xXXXX
CAPTURE <PadControl enum name>       → OK capturing=<name>
STATUS                               → STATUS on=… connected=… capturing=… controller=… error=…
BYE                                  → BYE, then closes
```

Pushes from the app's test transport are only invoked by the socket reader; the socket is not opened at all without `--test-port` and `--test-token`.

## UI notes

- WPF, .NET 8 (`net8.0-windows`), no third-party UI libraries.
- `Theme.xaml` contains the palette and control templates (buttons, keycap buttons, slider, slim scrollbars).
- `Controls/ControllerView.xaml(.cs)` draws the controller silhouette and updates fills, glows, stick transforms from a `PadFrame`. It is a preview, not an interactive control.
- `MainWindow.xaml.cs` uses plain code-behind for the binding rows and profile list; there is no MVVM framework or generated binding layer.
- The main window uses standard window chrome with the Windows dark-title-bar DWM attribute; `--screenshot` renders the client content only.
- Tray support uses `System.Windows.Forms.NotifyIcon` through explicit aliases so WPF type names stay unambiguous.
- Minimize hides to the tray. Closing exits; `AppController.Dispose` neutralizes and disconnects the pad, stops timers, saves pending settings, and removes the hook.

## Publishing

The release build is:

```powershell
dotnet publish .\src\KeyGrip.App\KeyGrip.App.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true -p:DebugType=None -p:DebugSymbols=false `
  -p:NuGetAudit=false -o .\artifacts\publish\win-x64
```

The ViGEm.NET package bundles its native `ViGEmClient.dll` as an embedded resource, so the published output is one `KeyGrip.exe`. The exe icon comes from `AppIcon.ico`; regenerate icons with `python scripts/make_icon.py`.

## Scope notes

KeyGrip deliberately maps one key per control (no chords, macros, turbo, or combos). It outputs an Xbox 360 controller only. Additional output types would require another ViGEm target (for example DualShock 4) and a matching virtual-preview UI. Rumble is not forwarded back to the keyboard.
