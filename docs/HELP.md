# KeyGrip user guide

**KeyGrip turns keyboard keys into a virtual Xbox 360 controller for Windows.** This guide covers installation, every feature, the built-in Help Center, safety behavior, and troubleshooting. The same material is available offline inside the app.

![KeyGrip main window with live input](screenshot.png)

## Contents

1. [What KeyGrip does](#1-what-keygrip-does)
2. [Requirements and installation](#2-requirements-and-installation)
3. [Quick start](#3-quick-start)
4. [The window at a glance](#4-the-window-at-a-glance)
5. [Starting, pausing, and choosing the pause key](#5-starting-pausing-and-choosing-the-pause-key)
6. [Keyboard bindings](#6-keyboard-bindings)
7. [Profiles and automatic saving](#7-profiles-and-automatic-saving)
8. [Stick response and analog feel](#8-stick-response-and-analog-feel)
9. [Live preview](#9-live-preview)
10. [In-app Help Center and tooltips](#10-in-app-help-center-and-tooltips)
11. [The virtual pad, XInput, and safety](#11-the-virtual-pad-xinput-and-safety)
12. [Window, tray, and shortcuts](#12-window-tray-and-shortcuts)
13. [Setting up ViGEmBus](#13-setting-up-vigembus)
14. [Troubleshooting](#14-troubleshooting)
15. [Privacy and local data](#15-privacy-and-local-data)
16. [Compatibility notes](#16-compatibility-notes)
17. [Build from source and tests](#17-build-from-source-and-tests)
18. [License and credits](#18-license-and-credits)

## 1. What KeyGrip does

KeyGrip lets you play games that expect a controller using a keyboard. It creates a virtual **Xbox 360 Controller for Windows** through the ViGEmBus driver and sends it standard XInput reports. You decide which keyboard key drives each control.

The virtual pad has the full Xbox 360 control set:

- A, B, X, and Y face buttons
- left and right bumpers and triggers
- Back and Start
- left and right stick clicks
- D-pad up, down, left, and right
- left stick up, down, left, and right
- right stick up, down, left, and right

All **24 controls** can be rebound. Each control has exactly one key in a profile, and every profile keeps its own set of 24 bindings.

### What happens when you press a mapped key

```text
keyboard key
  → KeyGrip decides whether the key is mapped
  → mapped: swallow the key and update the virtual controller
  → unmapped: pass it through untouched
  → virtual Xbox 360 pad → XInput → game or app
```

While mapping is **live**, a mapped key never reaches the focused game or app as text. Every unmapped key always passes through. While mapping is **paused**, every key passes through and the virtual pad is disconnected.

## 2. Requirements and installation

### Requirements

- 64-bit Windows 10 or Windows 11.
- A free XInput slot. XInput has four slots; KeyGrip takes the next free one and leaves existing physical controllers alone.
- The official **ViGEmBus** driver, installed once.
- A keyboard.

The portable release is self-contained: it includes the .NET 8 runtime and does not need a separate .NET install.

### Install ViGEmBus once

1. Open the official releases page: [github.com/ViGEm/ViGEmBus/releases](https://github.com/ViGEm/ViGEmBus/releases).
2. Download the latest ViGEmBus installer from the release assets and run it.
3. Approve the Windows prompt and restart Windows if the installer asks.
4. Start KeyGrip. The footer should say **ViGEmBus ready · pad idle**.

If the driver is missing, KeyGrip shows a **Virtual controller unavailable** banner with an **Open ViGEmBus releases** button. You can still edit and save bindings without the driver.

### Run KeyGrip

Extract the release zip and run `KeyGrip.exe`. There is no installer for KeyGrip itself. The project is a portable app; see [section 15](#15-privacy-and-local-data) for the only file it writes.

## 3. Quick start

1. Install ViGEmBus as described above.
2. Launch KeyGrip. It starts **Paused** so it does not capture keys before you are ready.
3. Press your **pause key** (**F8** by default) or click **Start mapping**. Wait for the status pill to say **Mapping live** and the footer to say **Virtual pad connected**.
4. Click into your game. In the game's controller settings, choose the Xbox controller. Try these defaults:
   - `Space` → A
   - `W`, `A`, `S`, `D` → left stick
   - `Enter` → Start
5. Press your pause key whenever you want to stop. Held controls are cleared, the virtual pad disconnects, and every key passes through again.

If nothing moves, check that the pill says **Mapping live**, the game window has focus, and the game accepts an Xbox 360 controller. If the game runs as administrator, run KeyGrip as administrator too. More checks are in [Troubleshooting](#14-troubleshooting).

The in-app Help Center starts with the same checklist under **From launch to first move**.

## 4. The window at a glance

KeyGrip has one main window with four areas:

| Area | What it contains |
|---|---|
| **Top bar** | KeyGrip branding, status pill (**Paused**, **Starting controller…**, **Mapping live**, **Binding a key**), **Help**, and **Start/Pause mapping**. |
| **Left rail** | **Profiles** (list plus New, Duplicate, Reset, Delete), **Stick response** slider, the **PAUSE KEY** card (current key plus **Change**), and the driver status footer. |
| **Centre** | **Live preview** of the virtual controller and a caption explaining the current input state. The small **?** opens the Live preview help topic. |
| **Right panel** | **Button bindings** with Buttons / D-pad / Sticks tabs, capture banner, binding rows, and a reminder about key swapping. |

Small circular **?** buttons open the relevant Help Center topic. Clicking the pause-key card opens **Virtual pad & your pause key**; clicking the driver footer opens **Setting up ViGEmBus**. Hovering any keycap, row, button, tab, slider, status pill, or card shows a context-sensitive tooltip.

## 5. Starting, pausing, and choosing the pause key

Your **pause key** is the global start/pause key. It is handled globally, so it works from any app even when KeyGrip is minimized to the tray. **F8 is the default**, and you can change it at any time.

### Turning mapping on

Press your pause key or click **Start mapping**. KeyGrip:

1. claims the next free XInput slot;
2. connects a virtual Xbox 360 Controller for Windows;
3. sends a neutral frame and waits for the driver to finish hot-plug initialization;
4. starts swallowing mapped keys and sending their controls to the pad.

The pill moves through **Starting controller…** and then **Mapping live**.

### Turning mapping off

Press your pause key or click **Pause mapping**. KeyGrip:

1. releases every held controller control;
2. sends a neutral frame;
3. disconnects the virtual pad;
4. lets every key, including mapped keys, pass straight through.

The pause key's key-up event is swallowed too, so releasing it cannot activate a menu in the app underneath. While a key is being captured, all keys go to the capture prompt: capture never starts or stops mapping, and **Esc** or **Cancel** leaves it without changing anything.

### Choosing a different pause key

The pause key is global across all profiles. One key cannot be both the pause key and a controller binding.

1. In the left rail, click **Change** beside **PAUSE KEY** or click the current keycap itself. Held controls are released and the warm capture banner says **Press a new pause key**.
2. Press the key you want. It is assigned and saved immediately, and it now starts and pauses mapping from any app.
3. If that key is used by a controller binding in **any** profile, KeyGrip refuses it and keeps waiting so you can try another key. Rebind the conflicting control first if you want it for pause.
4. Press **Esc** or **Cancel** to keep the current pause key. Pressing the current pause key again also ends capture with the same key.

The **old pause key becomes free for controller bindings**. For example, set the pause key to `P`, and `F8` can then be assigned to a controller button. **Esc** is reserved for cancel/close and cannot be chosen. Function keys, `Pause/Break`, or another rarely used key are safer than letters or `Space`, which are easy to hit while mapping is live.

### Status pill meanings

| Status | Meaning |
|---|---|
| **Paused** | No virtual pad; every key passes through. |
| **Starting controller…** | Mapping is on, the pad is connecting. |
| **Mapping live** | The virtual pad is connected and mapped keys are captured. |
| **Binding a key** / **Choosing pause key** | Key capture is waiting for a key; held input is cleared and mapping is paused temporarily. |

## 6. Keyboard bindings

### Default layout

| Controller control | Default key | Controller control | Default key |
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

### The three tabs

- **Buttons** — A/B/X/Y, left and right bumper, left and right trigger, Back, Start, left stick click, right stick click.
- **D-pad** — up, down, left, right.
- **Sticks** — four directions for each analog stick.

Tabs only filter which controls are listed. All 24 bindings are active whenever mapping is live, no matter which tab is open.

### Rebind a control

1. Open the tab containing the control.
2. Click its keycap. KeyGrip clears held inputs and shows the warm capture banner `Press a key for …`.
3. Press the new key. It is assigned immediately, the profile is saved, and mapping resumes if it was live.
4. To leave without changing anything, press **Esc**, click **Cancel** on the banner, or click the same keycap again.

Each row has a small **state light**. It is grey when the control is idle and turns the control's colour while held. The keycap is the button; the state light is only a readout.

### Swapping keys

Keys are unique within a profile. If you choose a key already assigned to another control, KeyGrip **swaps** the two bindings and confirms the swap in a toast.

Example: A uses `Space` and B uses `Z`. If you rebind B and press `Space`, B now uses `Space` and A takes `Z`. Nothing is left unbound and no duplicate exists.

### How keys are identified

- Bindings use the **physical scan code** plus the extended-key flag, not the character the current layout produces. The same physical key therefore keeps working across QWERTY, AZERTY, and other layouts.
- The keycap name is the name Windows gave that key when you captured it.
- A few keys without a scan code fall back to a virtual-key code.
- **Esc** cancels capture and cannot be assigned from the interface. The current **pause key** is also rejected for controller controls; choose another pause key first if you want to bind it to a control.
- If you press the current pause key while rebinding a control, KeyGrip rejects it and keeps capture open. To give `F8` to a control, first change the pause key to something else (see [section 5](#5-starting-pausing-and-choosing-the-pause-key)).

### Controls in detail

| Control | Behavior from a keyboard key |
|---|---|
| A/B/X/Y, bumpers, Back, Start, stick clicks | Digital: held while the key is down; released when the key is released. |
| Left/right trigger | Digital 0 or 255. The virtual pad still exposes analog trigger bytes, so games see full press or no press. |
| D-pad directions | Digital direction; held while the key is down. Opposite directions can be held at once (the pad reports both bits). |
| Left/right stick directions | Feeds a smoothed analog axis. Holding one direction ramps toward ±1. Adjacent directions produce a normalized diagonal. Opposite directions cancel that axis. |

While mapping is live, several mapped keys can be held at once. For example, hold `W` and `D` for up-right, or hold `Space` and `E` for A+X.

## 7. Profiles and automatic saving

A profile is a named set of 24 bindings. One profile is selected at a time and highlighted in lime. Switching profiles takes effect immediately; held controls are cleared so nothing sticks.

| Action | Result |
|---|---|
| **+ New** | Creates a new profile from the currently selected profile's bindings and selects it. Automatic names: Profile, Profile 2, and so on. |
| **Duplicate** | Makes an independent copy named `Copy of <current name>`. Editing the copy never edits the original. |
| **Reset** | After confirmation, replaces the selected profile's 24 bindings with KeyGrip's defaults. If that would reuse the current pause key, the pause key returns to F8. |
| **Delete** | After confirmation, removes the selected profile and selects a neighbor. The last profile cannot be deleted. |

### Where and when data is saved

Everything is stored locally in:

```text
%APPDATA%\KeyGrip\profiles.json
```

Paste that path into File Explorer's address bar to open the folder. The format is readable JSON (format version 2). KeyGrip writes `profiles.json.tmp` and atomically moves it into place, preventing a crash from leaving half-written data. Profile files from KeyGrip 1.1.0 and earlier (format version 1) are migrated automatically.

Saved immediately on change:

- profile names and bindings;
- the selected profile;
- the **Stick response** setting;
- the global **pause key**.

Deliberately **not** saved:

- whether mapping was live (KeyGrip always launches paused);
- window visibility or tray state.

Profiles are global to KeyGrip; there is no automatic per-game switching. Select the profile before you play. Up to **40 profiles** can be stored.

The pause key and Stick response are global settings rather than per-profile values. They are stored in the same JSON file. If a hand-edited file gives the pause key to a controller binding, KeyGrip safely restores the default pause key, **F8**, and frees F8 in the bindings. If **Reset** would reintroduce a default key that you had chosen as the pause key, the pause key returns to F8 so the reset profile stays valid.

### Corrupt or incompatible files

If the profile file cannot be read, KeyGrip copies it next to the original as `profiles.json.corrupt-YYYYMMDD-HHMMSS.json`, loads a clean **Default**, and shows where the backup went. A file written by a newer KeyGrip format is handled the same way and is never overwritten. To recover, close KeyGrip, copy the backup over `profiles.json`, and reopen it.

## 8. Stick response and analog feel

**Stick response** sets how long an analog stick takes to travel from centre to full tilt, or back, after a direction key changes. It ranges from **0 to 200 ms** and defaults to **55 ms**. The slider's value is shown beside the heading and in its tooltip.

| Value | Feel |
|---|---|
| `0 ms` | Instant. Movement starts and stops immediately; good for menus or retro games. |
| `30–70 ms` | Balanced. The default 55 ms responds quickly and softens the start of movement. |
| `100–160 ms` | Smoother camera and steering; helpful when a game feels twitchy. |
| `170–200 ms` | Slowest, most deliberate movement. Usually too slow for fast action. |

How the output behaves:

- One direction moves its axis at a constant rate over the selected time.
- Two adjacent directions are normalized: up-right is approximately `(0.707, 0.707)`, the same total tilt as straight up or straight right.
- Opposite directions cancel that axis and it returns to centre.
- Releasing a key ramps back to centre over the same response time.
- Pausing, opening Help, capturing a key, or switching profiles clears held input immediately.

The setting is global and saved in the profiles file; it is not per-profile. It is **output smoothing, not a controller deadzone**. Games still apply their own stick deadzone, response curve, and sensitivity.

## 9. Live preview

The controller drawing is a live echo of the frames KeyGrip sends to the virtual pad. It does not read a physical controller and is not interactive.

| Preview | Meaning |
|---|---|
| Dimmed, **Preview · not live** | Mapping is paused or capture is waiting for a key. |
| **Starting controller…** | The pad is connecting. |
| Fully lit, **Input is live** | The pad is connected and mapped keys are being sent. |

What lights up:

- A, B, X, and Y glow in their face colours (green, red, blue, yellow).
- Bumpers and triggers glow warm orange while held.
- D-pad directions turn lime.
- Stick caps move in the direction of deflection; a stick-click ring glows lime.
- Back and Start glow lime. The centre **K** mark is decorative and is not a controller button.

The coloured dots in binding rows are readouts too: grey is idle, and a colour means that control is currently active.

## 10. In-app Help Center and tooltips

KeyGrip includes a complete offline Help Center.

![KeyGrip Help Center overview](help-screenshot.png)

### Opening Help

- Click **Help** in the top bar.
- Press **F1** while the main KeyGrip window has focus, F1 is not currently assigned in the active profile, and F1 is not chosen as the pause key. (If F1 is mapped or is the pause key, it is handled first; press your pause key or click Help.)
- Click a contextual **?** beside **Profiles**, **Stick response**, **Live preview**, or **Button bindings**.
- Click the **pause-key card**, the **driver footer**, or the **?** in the error banner.

Opening Help clears held controls and temporarily lets every key through so the search box works. Closing Help with **Esc**, **F1**, or **Close help** resumes mapping automatically if it was live. Help itself explains its eleven topics, and each topic ends with related-topic buttons.

### Searching Help

The left side of the Help window has a search box. Search covers topic titles, summaries, keywords, and the full text of every topic. Multiple words must all match.

| Key | Action in Help |
|---|---|
| **Ctrl+F** | Focus and select the search text. |
| **Type** | Filter topics and jump to the first match. |
| **Enter** (in search) | Open the first matching topic. |
| **Esc** | Clear a non-empty search first; otherwise close Help. |
| **F1** | Close Help. |

### Copy diagnostics

The Help window footer has **Copy diagnostics**. It copies a short status summary to the clipboard:

- KeyGrip version and license;
- whether the ViGEmBus driver was detected;
- whether the virtual pad is connected;
- whether mapping is on;
- your current pause key;
- keyboard hook status;
- profile count and selected profile name;
- Stick response value and settings file path.

It never copies bindings, pressed keys, or typed text. Paste it into a bug report after describing the game and steps that caused the problem.

### Context-sensitive tooltips

Tooltips change with the element and its current state. Hover over:

- **a keycap** — see the control's role, its current key, and how capture/cancel/swap work;
- **a binding row label** — see what the control does, including trigger range and stick ramp behavior;
- **the status pill or Start/Pause button** — see the meaning of the current state and what your pause key will do next;
- **a profile name or profile button** — see what switching, New, Duplicate, Reset, or Delete will change;
- **the Stick response slider** — see the exact milliseconds, the feel at that value, and the rationale for other values;
- **tabs, the controller preview, the pause-key card, the driver footer, the info card, or Help buttons** — see scope, safety, driver status, and where a contextual Help click leads.

Tooltips stay open long enough to read. They are plain explanations only; nothing important is available *only* as a tooltip, since every topic is also in Help.

## 11. The virtual pad, XInput, and safety

KeyGrip creates a virtual **Xbox 360 Controller for Windows**. It reports four analog axes, two trigger bytes, and the standard button bitmask through XInput. It uses one free XInput slot; existing physical controllers stay where they are.

### How key swallowing works

KeyGrip installs a global low-level keyboard hook. When **Mapping live** is on:

- pressing a mapped key updates the virtual controller and suppresses that key from the rest of Windows;
- releasing that key releases its control;
- pressing an unmapped key passes it through untouched;
- your **pause key** is handled by KeyGrip and never reaches the focused app.

This is why you should pause with your pause key before typing elsewhere. Unmapped keys are always safe to use.

### Safety properties

- Only keys KeyGrip saw go down can become active; stray or duplicate key-up events are ignored.
- Pausing, closing KeyGrip, switching profiles, starting key capture, and opening Help all clear held input.
- Closing the main window removes the virtual controller and unhooks the keyboard; minimizing leaves both active.
- Windows' secure attention sequence (`Ctrl+Alt+Del`) bypasses KeyGrip, as it does every keyboard hook.
- KeyGrip does not persist the "mapping live" state across launches.

### Elevated games and anti-cheat

Windows UIPI prevents a normal-integrity keyboard hook from receiving input aimed at an administrator-level window. If a game runs as administrator, run KeyGrip as administrator too. Relaunching the game without elevation is safer when possible.

Some competitive games restrict virtual controllers, remapping, or macros. Check the game's rules and use KeyGrip only where it is allowed. KeyGrip is not designed to bypass anti-cheat or protected-game restrictions.

## 12. Window, tray, and shortcuts

### Shortcuts

| Input | Action |
|---|---|
| Pause key (default `F8`) | Start or pause mapping from any app. Choose it beside **PAUSE KEY**. It cannot be used as a controller binding. |
| `F1` | Open Help when the main window has focus and F1 is neither mapped while live nor chosen as the pause key. |
| `Esc` | Cancel key capture; clear Help search if non-empty; otherwise close Help. Not assignable. |
| `Ctrl+F` | Focus the Help search box. |
| `Enter` | In Help search, open the first match. In the main window, Enter is the Start button while mapping is live. |

### Minimizing and the tray icon

- Minimizing hides KeyGrip in the notification area. It keeps running, and your pause key keeps working.
- Double-click the tray icon, or right-click it and choose **Open KeyGrip**, to restore the window.
- The tray menu also has **Start mapping / Pause mapping** and **Exit KeyGrip**.
- Closing the main window with **X** exits completely, removes the virtual pad, and releases the keyboard hook.

The tray tooltip mirrors the state: Paused, Starting controller, Mapping live, Binding a key, or Choosing pause key.

## 13. Setting up ViGEmBus

ViGEmBus is the kernel-mode bus driver that lets KeyGrip create a virtual controller. KeyGrip does not bundle or install it and does not request administrator rights by itself.

1. Go to [github.com/ViGEm/ViGEmBus/releases](https://github.com/ViGEm/ViGEmBus/releases).
2. Download the latest installer from the release assets, run it, and approve the Windows prompt.
3. Restart Windows if the installer asks.
4. Start KeyGrip or press your pause key if it was already running. The footer should say **ViGEmBus ready · pad idle**.
5. If connection still fails, open `services.msc`, confirm the **ViGEmBus** service is running, and restart KeyGrip.

Use only the official ViGEmBus releases page. The error banner's **Open ViGEmBus releases** button opens it in your default browser.

### Footer meanings

| Footer text | Meaning |
|---|---|
| **ViGEmBus ready · pad idle** | Driver found; mapping is off. |
| **Virtual pad connected** | The virtual Xbox 360 controller is attached. |
| **ViGEmBus not detected** | The driver file was not found; install it or check the service, then press your pause key once to retry. |

## 14. Troubleshooting

### The game does not respond

| Check | What to do |
|---|---|
| Status pill | It must say **Mapping live**. Press your pause key (F8 by default) or click **Start mapping**. |
| Focus | Click the game window after enabling. Some games read input only while active. |
| Game settings | Select the Xbox controller, not keyboard-only or a DirectInput-only device. |
| Elevation | If the game runs as administrator, run KeyGrip as administrator too. |
| Driver and slot | Confirm the footer says **Virtual pad connected**. Only four XInput slots exist; disconnect an unused controller if all four are full. |
| Anti-cheat | Some games block virtual pads or remapping. Check the game's rules; never try to bypass its protections. |

### Keyboard or capture problems

- **A key types instead of acting** — it may be unassigned in this profile, or mapping is paused. Press your pause key to pause, inspect or change the keycap, then resume.
- **A mapped key seems ignored** — confirm which profile is selected and that the keycap names the physical key you pressed. Keys are matched by scan code, so a different keyboard layout may show a different printed name.
- **No key registers while capturing** — another keyboard-macro or anti-cheat tool may be competing for hooks. Close it, try another key, or cancel with Esc.
- **F1 does not open Help** — F1 may be bound to a control or chosen as the pause key and swallowed while mapping is live. Press your pause key or click the Help button.

### Controller or profile problems

- **Virtual controller unavailable** — install or repair ViGEmBus from the official link, confirm the ViGEmBus service is running, then press your pause key to retry.
- **ViGEmBus not detected after installing** — press your pause key once or restart KeyGrip to refresh the sidebar status.
- **A new pause key was refused** — the key is used by a controller binding in at least one profile. Rebind that control in every profile that uses it, or pick a different pause key. Esc or Cancel keeps the current pause key.
- **Profiles could not be read** — use the backup path shown in the message. Close KeyGrip, copy the backup to `profiles.json`, and reopen. If the message mentions a newer format, use the KeyGrip version that created it.
- **Reset or Delete did nothing** — both ask for confirmation. Choosing No leaves the profile untouched. The last profile cannot be deleted.
- **A mapped key types in another app** — mapping is live for all apps, not just the game. Press your pause key to pause.

### Still stuck?

Open Help, go to **Troubleshooting**, and click **Copy diagnostics** in the footer. Include the game name, what you expected, and the steps that led to the problem. The diagnostic text omits bindings and typed text. Send it to [support@able-ware.com](mailto:support@able-ware.com), or open an issue at [github.com/jadekitten/keygrip/issues](https://github.com/jadekitten/keygrip/issues).

## 15. Privacy and local data

KeyGrip is local-only:

- no account, cloud sync, telemetry, ads, or background network calls;
- profile data lives only in `%APPDATA%\KeyGrip\profiles.json` (plus backups next to it if a read fails);
- the keyboard hook sees key transitions only to decide whether a key is mapped; KeyGrip does not write a key log, save pressed keys, or send them anywhere;
- **Copy diagnostics** copies only the version/status summary listed in [section 10](#10-in-app-help-center-and-tooltips), including the current pause key name; it does not copy bindings or typed content;
- the **Full guide on GitHub** and **Open ViGEmBus releases** buttons open your default browser only when you click them.

The app's test-only socket and screenshot switches are opt-in command-line features for the development harness; see [DEVELOPMENT.md](DEVELOPMENT.md).

## 16. Compatibility notes

- KeyGrip presents a standard Xbox 360 controller over XInput. Games that accept an Xbox 360 controller generally recognize it.
- Games supporting only DirectInput, or requiring a specific allow-listed device, may not accept a virtual Xbox 360 pad.
- A free XInput slot is required; existing physical controllers are not moved or driven by KeyGrip.
- Rumble from the game is not forwarded back to the keyboard.
- Stick response is global and digital buttons have no macro, turbo, chord, or toggle behavior. Each control has one key.
- Virtual controllers or remapping may be restricted in some competitive games. Check the rules.

## 17. Build from source and tests

Building requires Windows 10/11 x64 and the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

```powershell
dotnet build .\src\KeyGrip.App\KeyGrip.App.csproj -c Release
dotnet run --project .\src\KeyGrip.App\KeyGrip.App.csproj -c Release
```

Rebuild the self-contained release, run tests, regenerate screenshots, and create the zip:

```powershell
.\scripts\build.ps1
```

The app is WPF on .NET 8 with a small platform core library. Architecture, test commands, offline-package notes, and the test-only switches are documented in [DEVELOPMENT.md](DEVELOPMENT.md).

## 18. License and credits

KeyGrip's own source code is free software under the **GNU General Public License, version 3 (GPL-3.0-only)**. See [../LICENSE](../LICENSE) for the full text; there is no warranty.

Third-party components retain their own licenses:

- **Nefarius.ViGEm.Client 1.21.256** — MIT, includes the embedded native ViGEmClient library.
- **.NET 8 runtime and Windows Desktop runtime** — MIT, included in the self-contained portable build.
- **ViGEmBus driver** — BSD 3-Clause, required separately and not bundled or installed by KeyGrip.

Full copyright and license texts are in [../THIRD-PARTY-NOTICES.md](../THIRD-PARTY-NOTICES.md). KeyGrip is an independent project and is not affiliated with Microsoft or Nefarius Software Solutions.

KeyGrip is an **Able-Ware** product, a line of accessible software for Windows ([able-ware.com](https://able-ware.com); support: [support@able-ware.com](mailto:support@able-ware.com)). Its sister app [TurboKey](https://github.com/jadekitten/TurboKey) adds autofire/turbo to any key, mouse button or controller button.
