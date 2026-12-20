<p>
  <a href="https://able-ware.com"><picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/brand/able-ware-logo-dark.svg">
    <img src="docs/brand/able-ware-logo.svg" alt="Able-Ware" height="56">
  </picture></a>
</p>

# KeyGrip

**Turn keyboard keys into an Xbox 360 controller.**

KeyGrip is a small Windows desktop app for playing controller-based games with a keyboard. Every control on a virtual Xbox 360 pad is bound to a key you choose. While mapping is live, mapped keys are sent to the virtual pad and swallowed so they do not type into your game; every other key passes straight through.

Source code and issues: [github.com/jadekitten/keygrip](https://github.com/jadekitten/keygrip) · Questions and help: [support@able-ware.com](mailto:support@able-ware.com)

![KeyGrip with live inputs on the controller preview](docs/screenshot.png)

## What it can do

- **24 rebindable controls** — A/B/X/Y, both bumpers and triggers, Back, Start, both stick clicks, the D-pad, and all eight stick directions.
- **User-definable pause key** — F8 is the default, but you can choose almost any other keyboard key beside **PAUSE KEY**. It starts and pauses mapping from anywhere; pausing clears the pad, disconnects it, and gives every key back to your keyboard.
- **Live preview** — See buttons, triggers, and stick deflection as the virtual pad receives them.
- **Analog feel** — Stick directions are normalized for diagonals and smoothly ramp to full tilt. The ramp is adjustable from instant (`0 ms`) to smooth (`200 ms`).
- **Saved profiles** — Up to 40 local profiles with independent bindings. New profiles start from the current bindings.
- **Automatic saving** — Every rebind and setting change is written immediately to `%APPDATA%\KeyGrip\profiles.json`.
- **Built-in Help Center** — Eleven searchable, offline help topics cover setup, every control, capture/swap behavior, profiles, analog math, troubleshooting, licensing, and diagnostics. Open it from **Help**, **F1**, or the contextual **?** beside each section.
- **Context-aware tooltips** — Keycaps describe the current binding and what the control does; status, pause-key, driver, profile and stick-response tooltips explain the action available in their current state.
- **Tray friendly** — Minimizing hides KeyGrip in the notification area so it can keep mapping while you play. Closing KeyGrip removes the virtual pad.
- **Local only** — No account, telemetry, ads, or network access.

## Requirements

- 64-bit Windows 10 or Windows 11.
- A free **XInput** controller slot. Existing physical controllers can stay connected; KeyGrip uses the next free slot.
- The **ViGEmBus** kernel driver, installed once. It lets KeyGrip create the virtual Xbox 360 controller.
  - Download the official installer from [ViGEmBus releases](https://github.com/ViGEm/ViGEmBus/releases).
  - Run the installer, restart Windows if it asks, then start KeyGrip.
  - If the driver is missing, KeyGrip shows a banner with a button that opens that same official page.

The portable build is self-contained: it does not require a separate .NET install.

> **Compatibility note:** KeyGrip presents a standard Xbox 360 controller (XInput), which is what most PC games expect. Games that only support DirectInput, or that require a specific listed controller, may not accept it. Some competitive online games restrict virtual controllers or input remapping — check the game's rules before using KeyGrip online.

## Quick start

1. Extract the release zip and run **KeyGrip.exe**. There is no installer for KeyGrip itself.
2. Click **Start mapping**, or press your pause key (**F8** by default) anywhere.
3. Wait for the status pill to say **Mapping live**. The virtual Xbox 360 pad is now connected.
4. Click into your game and play.
5. Press your pause key to pause at any time. Every key, including previously mapped keys, passes straight through again and the virtual pad is disconnected.

You can also start KeyGrip, leave it paused while you edit bindings, and only press your pause key when you are ready to play. To change it, click **Change** beside **PAUSE KEY** in the sidebar, press the new key, and it is saved immediately.

If a game runs as administrator, run KeyGrip as administrator as well. Windows prevents a normal-integrity keyboard hook from seeing input aimed at an elevated game.

## In-app Help Center

Click **Help** in the top bar, press **F1** while KeyGrip has focus (and F1 is neither bound in the current profile nor chosen as the pause key), or click any small **?** beside a section. The **?** buttons are contextual: Profiles, Stick response, Live preview and Button bindings each open their own topic. The pause-key card, the driver footer, and the error banner also open the relevant help.

![KeyGrip Help Center showing the Getting started overview](docs/help-screenshot.png)

The Help Center works offline. It includes:

- a searchable topic list (**Ctrl+F** focuses search, **Enter** opens the first match);
- eleven detailed topics from **Start here** through **Troubleshooting** and **About KeyGrip**, with related-topic links;
- step-by-step guides, shortcut and default-binding tables, and tips/warnings that explain edge cases;
- **Copy diagnostics** for a bug report (version, driver/hook status, mapping state and profile counts — never bindings or typed text);
- a link to the full illustrated [user guide](docs/HELP.md) on GitHub.

Opening Help clears held controls and temporarily lets every key through so the search box works. Closing Help with **Esc**, **F1**, or **Close help** resumes mapping automatically if it was live.

### Tooltips

Hover over any interactive element for a context-sensitive explanation:

| Where | What the tooltip explains |
|---|---|
| Keycap / binding row | What that controller control does, its current key, and how capture, cancel and swap behave. |
| Status pill and Start/Pause button | Why mapping is paused, starting, live or waiting for a key, and what the button or your pause key will do next. |
| Profiles and profile buttons | Whether the profile is active, what switching does, and what New, Duplicate, Reset and Delete change. |
| Stick response slider | The current millisecond value, the feel at that value, and how to choose another setting. |
| Tabs, preview, pause-key card, driver footer, Help/Troubleshoot/Close controls | The scope of the tab, how to read the preview, how the pause key works, driver status, and where the related Help goes. |

## Default bindings

| Controller control | Key | Controller control | Key |
|---|---|---|---|
| A button | `Space` | B button | `Z` |
| X button | `E` | Y button | `R` |
| Left bumper | `Q` | Right bumper | `T` |
| Left trigger | `1` | Right trigger | `2` |
| Back | `Tab` | Start | `Enter` |
| Left stick click | `C` | Right stick click | `V` |
| D-pad up | `↑` | D-pad down | `↓` |
| D-pad left | `←` | D-pad right | `→` |
| Left stick up | `W` | Left stick down | `S` |
| Left stick left | `A` | Left stick right | `D` |
| Right stick up | `I` | Right stick down | `K` |
| Right stick left | `J` | Right stick right | `L` |

### Changing a binding

1. Choose the **Buttons**, **D-pad**, or **Sticks** tab.
2. Click the keycap next to the control you want to change.
3. Press the new key.

- **Esc** or **Cancel** leaves capture without changing the binding.
- The current **pause key** cannot be assigned to a controller control. Change the pause key first if you want to use its key for a control.
- If the new key is already assigned to another control, the two controls **swap** keys. There are never duplicate bindings in a profile.
- Mapping pauses while KeyGrip is waiting for a key, and resumes automatically afterward.
- While mapping is live, a key press goes to its controller control instead of the app or game underneath. Pause with your pause key whenever you need to type normally.

Keys are matched by **physical keyboard position**, not by the character produced by the active layout. Your bindings therefore keep working if you switch between QWERTY and another layout. The key name shown is the one captured from your keyboard layout.

### Changing the pause key

The pause key is global across all profiles and is **F8** by default. It can be changed to almost any single keyboard key.

1. Click **Change** beside **PAUSE KEY** in the left rail, or click the current keycap itself.
2. Press the new pause key. It is assigned and saved immediately; mapping resumes if it was live.
3. If the key is already used by a controller binding in **any** profile, KeyGrip refuses it and keeps waiting so you can try another key. **Esc** or **Cancel** keeps the existing pause key.

The old pause key becomes free for controller bindings. For example, set the pause key to `P` and you can then bind `F8` to a controller button. **Esc** is reserved for cancel/close and cannot be chosen. Function keys, `Pause/Break`, or another rarely used key are safer choices than letters or `Space`.

## Profiles and stick feel

The left rail holds profiles and the stick ramp control.

| Action | What it does |
|---|---|
| **+ New** | Creates a profile from the current bindings and selects it. |
| **Duplicate** | Makes a separate, editable copy of the selected profile. |
| **Reset** | Restores the default bindings in the selected profile after confirmation. |
| **Delete** | Removes the selected profile after confirmation. The last profile cannot be deleted. |
| **Stick response** | Time for a stick to ramp from center to full tilt. `0 ms` is instant; `55 ms` is the default. |

Profiles are saved locally at `%APPDATA%\KeyGrip\profiles.json`. If that file cannot be read, KeyGrip backs it up next to the original as `profiles.json.corrupt-YYYYMMDD-HHMMSS.json`, loads safe defaults, and tells you where the backup is. A profile file made by a newer KeyGrip version is treated the same way and is not overwritten.

The **pause key** and **Stick response** are global settings (not stored per profile) and live in the same JSON file. Version 1.1.0 profile files are migrated automatically; new files use format version 2. If a modified file puts the pause key on a controller binding too, KeyGrip safely restores the default pause key, **F8**, and frees F8 in the bindings. If **Reset** would reintroduce a default key you chose as pause, the pause key returns to F8 so the reset profile stays valid.

## Using the tray

- Minimizing the window hides it from the taskbar. KeyGrip keeps running and your pause key still works.
- Double-click the KeyGrip icon in the notification area, or choose **Open KeyGrip**, to bring the window back.
- Right-click the icon for **Start mapping / Pause mapping** and **Exit KeyGrip**.
- Closing the main window exits KeyGrip, removes the virtual controller, and releases the keyboard hook.

## Keyboard shortcuts

| Input | Action |
|---|---|
| **Pause key** (default **F8**) | Global start/pause. Works from any app; choose it beside **PAUSE KEY** and it stays reserved from controller bindings. |
| **F1** | Open Help while KeyGrip has focus and F1 is not currently bound to a control or chosen as the pause key. |
| **Esc** | Cancel key capture, clear the Help search if it has text, or close Help. |
| **Ctrl+F** | Focus the Help search box (Help must be open). |
| **Enter** | In Help search, open the first matching topic. In the main window, Enter is the Start button only while mapping is live. |

## Troubleshooting

| Symptom | What to do |
|---|---|
| **“Virtual controller unavailable”** banner | Install the official ViGEmBus driver from the button in the banner (or the link above), then press your pause key or **Start mapping** again. |
| Keys still type into the game / nothing moves | Check that the status pill says **Mapping live**, not Paused. Click the game window after enabling. Confirm the game is set to use an Xbox controller. |
| Game runs as administrator and sees no input | Run KeyGrip as administrator too, because Windows blocks lower-integrity input hooks from seeing keystrokes aimed at elevated windows. |
| Virtual pad does not appear | All four XInput slots may be occupied. Disconnect an unused physical controller and try again. |
| A mapped key is typing instead of moving | Press your pause key to pause, edit the binding, then press it again to resume. Mapping only captures keys while live. |
| A new pause key was refused | That key is used by a controller binding in at least one profile. Rebind that control in every profile that uses it, or choose another pause key. |
| **“Keyboard capture unavailable”** banner | Another security product may be blocking global keyboard hooks. Close conflicting keyboard-macro or anti-cheat tools and restart KeyGrip. |
| Profiles could not be read | KeyGrip tells you where it saved the backup. Close KeyGrip, restore that backup over `profiles.json`, and reopen. |

**Still stuck?** Click **Copy diagnostics** in the Help window and email it to [support@able-ware.com](mailto:support@able-ware.com) with the game name and what happened, or [open an issue](https://github.com/jadekitten/keygrip/issues).

## Build from source

Requirements for building: Windows 10/11 x64 and the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

```powershell
dotnet build .\src\KeyGrip.App\KeyGrip.App.csproj -c Release
dotnet run --project .\src\KeyGrip.App\KeyGrip.App.csproj -c Release
```

To rebuild the self-contained release and run all tests:

```powershell
.\scripts\build.ps1
```

The app is WPF on .NET 8 with a small core library. See [docs/DEVELOPMENT.md](docs/DEVELOPMENT.md) for the architecture, test commands, and test-only switches.

More reading: [full illustrated user guide](docs/HELP.md) · [changelog](CHANGELOG.md) · [development notes](docs/DEVELOPMENT.md).

## Credits and license

KeyGrip's own source code is free software licensed under the [GNU General Public License, version 3](LICENSE) (GPL-3.0-only). You may redistribute it and/or modify it under those terms; there is no warranty. Its controller output uses [Nefarius.ViGEm.Client](https://github.com/ViGEm/ViGEm.NET) and requires the [ViGEmBus](https://github.com/ViGEm/ViGEmBus) driver; those third-party components remain under their own licenses, listed in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md). KeyGrip is an independent project and is not affiliated with Microsoft or Nefarius Software Solutions.

**An Able-Ware product.** KeyGrip is part of Able-Ware, a line of accessible software for Windows ([able-ware.com](https://able-ware.com)). Also from Able-Ware: [TurboKey](https://github.com/jadekitten/TurboKey), autofire/turbo for any key, mouse button or controller button. The Able-Ware logo and brand files are in [docs/brand](docs/brand); the wheelchair figure is the International Symbol of Access, redrawn for this logo.
