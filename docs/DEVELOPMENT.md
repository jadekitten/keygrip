# KeyGrip development notes

KeyGrip's source is licensed under **GPL-3.0-only** — see [../LICENSE](../LICENSE). Third-party components remain under their own licenses; see [../THIRD-PARTY-NOTICES.md](../THIRD-PARTY-NOTICES.md).

## Layout

| Path | Purpose |
|---|---|
| `src/KeyGrip.Core` | Platform-neutral input model: keys, controller metadata, mapping engine, profile storage, the global keyboard hook, and the ViGEm output worker. |
| `src/KeyGrip.App` | WPF desktop app: window, theme, binding editor, live controller drawing, profiles, tray icon, and `AppController` (the glue between hook, engine, store, and pad). |
| `src/KeyGrip.App/HelpContent.cs` | Offline Help Center model: 11 topics built from structured paragraph, step, bullet, callout and table blocks, plus keyword/body search. Inline **bold** and `` `code` `` markup is supported. |
| `src/KeyGrip.App/HelpWindow.xaml(.cs)` | Searchable Help Center window: topic navigation, rich-text renderer, related-topic links, Ctrl+F/Enter/Esc handling, diagnostics copy, online guide links. |
| `tests/KeyGrip.Tests` | Dependency-free test executable: unit tests, real ViGEm/XInput integration, app-level E2E, focused live input test, and screenshot capture. |
| `scripts/make_icon.py` | Draws the app icon from scratch with Pillow. |
| `scripts/build.ps1` | Build, test, publish a self-contained single-file exe, verify it, and create the release zip. |
| `artifacts/` | Ignored output: test reports, screenshots, publish staging. |
| `dist/` | Final portable deliverables. |
| `docs/HELP.md` | Standalone illustrated user guide. |
| `CHANGELOG.md` | Release history and notes source. |

## Input path

```text
physical keyboard
  → WH_KEYBOARD_LL hook (KeyboardHook, UI thread)
  → AppController.HandleHookKey  (capture? pause key? mapped?)
  → MappingEngine                (pure digital + analog state)
  → PadFrame                     (immutable 7-field snapshot)
  → VirtualPadOutput worker      (coalesces newest frame, maps to ViGEm)
  → ViGEmBus → virtual Xbox 360 Controller → XInput game
```

Important details:

- `HandleHookKey` returns `true` only when a key is swallowed. Unmapped keys return `false`, so the hook passes them to `CallNextHookEx`.
- The pause key is `MappingData.PauseHotkey`, defaulting to F8. Its key identity (`PauseHotkey.Id`) is matched before mapped controls, even while mapping is paused; its key-up is swallowed too. Esc always cancels capture and is never assignable.
- During key capture, every key-down/up is swallowed. `CompleteCapture` refuses the current pause key and leaves capture active; `CompletePauseKeyCapture` refuses any key used by a controller binding in any profile and leaves pause capture active. Choosing the current pause key ends capture unchanged. Esc or Cancel calls `EndCapture`.
- The hook callback never connects or disconnects the pad. It only updates the engine and enqueues a frame. `VirtualPadOutput` owns device I/O on a dedicated worker thread so a slow driver call cannot stall the keyboard hook.
- Frames are coalesced: the newest frame wins. On connect, the worker sends a one-unit axis nudge followed by neutral; this flushes ViGEmBus's random first hot-plug report before the pad is marked ready.
- A key's identity is `(scan code, extended flag)` when a scan code exists, otherwise its virtual key. Changing keyboard layout does not break bindings. `VirtualKey` is kept for the display name and as a fallback.
- `MappingEngine` takes a monotonic millisecond clock on every call. That makes stick ramps, diagonals, direction reversal, and cancellation deterministic in tests without sleeping.
- Bindings are unique per profile. `MappingEditor.Rebind(..., forbiddenKey: Data.PauseHotkey.Id)` swaps keys when the requested key already belongs to another control and returns `Reserved` when the key is the active pause key or Esc. `MappingEngine.SetBindings` has no hard-coded F8 rule; it only validates completeness and uniqueness.
- `AppController.SuspendKeyboard()` increments a suspension count, cancels capture, resets the engine, and lets every key pass through. The confirmation dialogs, the Help Center, and Help's search box rely on it. On release, `ResetEngineForResume` reloads the active bindings and neutralizes the pad; mapping resumes if it was on.

## Data

`%APPDATA%\KeyGrip\profiles.json` is versioned JSON (format version 2):

```json
{
  "Version": 2,
  "SelectedProfileId": "default",
  "StickResponseMs": 55,
  "PauseHotkey": { "ScanCode": 66, "Extended": false, "VirtualKey": 119, "Name": "F8" },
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

`ProfileStore` writes to `profiles.json.tmp` and atomically moves it over the target. `ProfileNormalizer` fills missing controls, removes duplicate keys, replaces Esc, repairs collisions with the pause key, clamps values, deduplicates names and IDs, and restores safe fallbacks. Version 1 files (no `PauseHotkey`) load and upgrade in memory; format version 2 persists the field. If a hand-edited v2 file uses the pause key on a controller binding, the pause key falls back to F8 and F8 is freed in all bindings. Unreadable or newer-format files are backed up beside the original before defaults are returned.

## Running tests

Build the test harness:

```powershell
dotnet build .\tests\KeyGrip.Tests\KeyGrip.Tests.csproj -c Release
```

The test executable is `tests\KeyGrip.Tests\bin\Release\net8.0-windows\KeyGrip.Tests.dll`.

| Command | Coverage |
|---|---|
| `dotnet <tests.dll> unit` | Pure core: defaults, key names, rebinding/swaps, pause-key reservation, F8 assignability after moving pause, every digital mask, triggers, repeats, analog ramp/normalization, validation, normalizer collision repair, custom pause persistence, version 1→2 migration, atomic profile save/load, corrupt and future-format backups. Also runs `HelpContentTests` (shared HelpContent source): all 11 topics present, unique, detailed, related IDs valid, title/keyword/body/multi-term search including configurable pause-key help. |
| `dotnet <tests.dll> selftest` | The unit suite plus live ViGEm virtual pad ↔ XInput round trip and (when the environment permits synthetic input) a real `WH_KEYBOARD_LL` callback test. |
| `dotnet <tests.dll> e2e <KeyGrip.exe> <artifacts-dir>` | Launches the real exe, drives the app-level key handler through a loopback test socket, verifies actual XInput output for buttons/triggers/sticks, live rebind + persistence, Help open/close, changing the pause key to P (including refusing a bound key), freeing F8 and binding it to A, pausing/resuming with P, restore defaults, F8 pass-through while paused, and clean shutdown. |
| `dotnet <tests.dll> live <KeyGrip.exe> <artifacts-dir>` | Launches the real exe with mapping on and waits for the user to bring its window to the foreground. Then uses real `SendInput` for Space, W+D, and F8. It refuses to send keys until KeyGrip is confirmed foreground. |
| `dotnet <tests.dll> screenshot <KeyGrip.exe> <artifacts-dir> <out.png>` | Runs the real app in a held-input showcase state and lets its snapshot switch render the WPF visual tree to PNG. |
| `dotnet <tests.dll> helpshot <KeyGrip.exe> <artifacts-dir> <out.png> [topic-id]` | Runs the real app with `--screenshot-help`, renders the requested Help Center topic (default `overview`), and saves the PNG used in the README/user guide. |
| `dotnet <tests.dll> xinput` | Prints the four XInput slots; handy when diagnosing an occupied slot. |

`scripts\build.ps1` runs the build, `selftest`, `e2e` for the normal build, publishes the single-file exe, then repeats `e2e`, `screenshot`, and `helpshot` against the published exe. It copies README, LICENSE, third-party notices, changelog, user/development guides, and both screenshots into `dist` and the versioned zip, and writes `dist\SHA256SUMS.txt` for the exe and zip. The live focus test is run separately because it needs a person to focus the foreground window.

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
| `--screenshot-help <path>` | Open a non-modal HelpWindow, render its content to PNG, then exit. Implies screenshot mode. |
| `--help-topic <id>` | Topic shown when `--screenshot-help` is used (default `overview`). |
| `--screenshot-delay <ms>` | Delay before the snapshot; default `500`. |
| `--test-port <port> --test-token <token>` | Open a loopback-only line protocol. Disabled unless both are present. |

Test socket protocol (one UTF-8 line in, one line out):

```text
HELLO <token>                         → READY hook=ok driver=ok
KEY <down|up> <vk> <scan> <0|1>      → OK handled=<0|1> on=<0|1> connected=<0|1> buttons=0xXXXX
CAPTURE <PadControl enum name>       → OK capturing=<name>
CAPTUREPAUSE                         → OK capturing=pause-key
STATUS                               → STATUS on=… connected=… capturing=… controller=… pause=… help=… error=…
BYE                                  → BYE, then closes
```

Pushes from the app's test transport are only invoked by the socket reader; the socket is not opened at all without `--test-port` and `--test-token`.

## UI notes

- WPF, .NET 8 (`net8.0-windows`), no third-party UI libraries.
- `Theme.xaml` contains the palette and control templates (buttons, keycap buttons, slider, slim scrollbars).
- Tooltips use a wrapping `ContentTemplate` with `MaxWidth=340`; interactive styles set `ToolTipService.InitialShowDelay=280` and `ShowDuration=30000`. Binding-row labels set the same attached properties in code. Tooltip text is contextual and plain (not Markdown-parsed).
- `HelpWindow` is opened as a modal owned window by `MainWindow.OpenHelp(topicId)` inside `using (_controller.SuspendKeyboard())`. That is what lets users type in Help search without trigger keys or pause-key leaks. While the dialog is open, main-window controls are disabled; closing resumes mapping automatically. `HelpContent` stores topics in display order; renderer supports inline `**bold**` and `` `code` `` plus related-topic buttons.
- Contextual entry points: header `HelpButton` (`overview`), `ProfilesHelpButton` (`profiles`), `StickHelpButton` (`stick-response`), `PreviewHelpButton` (`live-preview`), `BindingsHelpButton` (`bindings`), `ErrorHelpButton` (`troubleshooting`), the pause-key card (`virtual-pad`), and the driver footer (`driver`). Each uses `Tag` on buttons or a dedicated click handler on the Border/Grid.
- The sidebar safety card is now `PauseCard`: it shows `PauseKeyButton` (current key; click to capture), `PauseKeyChangeButton` (Change/Cancel), and `PauseKeyHint`. `UpdatePauseKeyUi()` refreshes them from `Data.PauseHotkey` and `IsCapturingPauseKey`, including whether mapping is on. Clicking the card outside the buttons still opens the virtual-pad help topic. The Help Center footer badge, tray menu labels, status/toggle tooltips, and binding conflict tooltips all read the current pause key name.
- `F1` opens Help through `MainWindow_PreviewKeyDown`. If capture is active, the hook swallows F1 before WPF sees it; if F1 is mapped while mapping is live, the hook swallows it as controller input. `HelpWindow` handles F1/Esc/Ctrl+F/Enter locally.
- `Controls/ControllerView.xaml(.cs)` draws the controller silhouette and updates fills, glows, stick transforms from a `PadFrame`. It is a preview, not an interactive control.
- `MainWindow.xaml.cs` uses plain code-behind for the binding rows and profile list; there is no MVVM framework or generated binding layer.
- Both the main window and Help use standard window chrome with the Windows dark-title-bar DWM attribute via `WindowHelpers.TryEnableDarkTitleBar`; `--screenshot` and `--screenshot-help` render client content only.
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

Release version values live in `src/KeyGrip.App/KeyGrip.App.csproj` (`Version`, `FileVersion`, `InformationalVersion`), `src/KeyGrip.App/app.manifest`, `src/KeyGrip.Core/KeyGrip.Core.csproj`, `tests/KeyGrip.Tests/KeyGrip.Tests.csproj`, `scripts/build.ps1` (`$version`), the HelpContent About topic, and the sidebar footer. `HelpWindow.AppVersion` reads the assembly version at runtime. Keep them in sync and update `CHANGELOG.md` before tagging a release.

## Scope notes

KeyGrip deliberately maps one key per control (no chords, macros, turbo, or combos). It outputs an Xbox 360 controller only. Additional output types would require another ViGEm target (for example DualShock 4) and a matching virtual-preview UI. Rumble is not forwarded back to the keyboard.
