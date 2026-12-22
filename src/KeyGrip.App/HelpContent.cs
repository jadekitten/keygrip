namespace KeyGrip.App;

internal enum HelpCalloutKind
{
    Tip,
    Note,
    Warning,
}

internal abstract record HelpBlock;

internal sealed record HelpParagraphBlock(string Text) : HelpBlock;

internal sealed record HelpHeadingBlock(string Text) : HelpBlock;

internal sealed record HelpStepsBlock(IReadOnlyList<string> Items) : HelpBlock;

internal sealed record HelpBulletsBlock(IReadOnlyList<string> Items) : HelpBlock;

internal sealed record HelpCalloutBlock(HelpCalloutKind Kind, string Title, string Text) : HelpBlock;

internal sealed record HelpTableBlock(IReadOnlyList<string> Headers, IReadOnlyList<string[]> Rows) : HelpBlock;

internal sealed record HelpTopic(
    string Id,
    string Group,
    string Eyebrow,
    string Title,
    string Summary,
    IReadOnlyList<HelpBlock> Blocks,
    IReadOnlyList<string> RelatedTopicIds,
    IReadOnlyList<string> Keywords);

/// <summary>
/// The complete offline Help Center. Inline formatting supports **bold** and `code`.
/// Keep every topic self-contained so Help stays useful without an internet connection.
/// </summary>
internal static class HelpContent
{
    public static IReadOnlyList<HelpTopic> Topics { get; } =
    [
        new HelpTopic(
            "overview",
            "Getting started",
            "Getting started",
            "Your keyboard is now a controller",
            "KeyGrip turns chosen keyboard keys into a virtual Xbox 360 controller while leaving every other key alone.",
            [
                P("Use KeyGrip for games that expect a controller but are comfortable with a keyboard. The virtual pad exposes the full Xbox 360 layout: A/B/X/Y, both bumpers and triggers, Back, Start, both stick clicks, a D-pad, two analog sticks, and both analog triggers. Every one of the 24 controls can be rebound."),
                H("How a key becomes controller input"),
                Steps(
                    "While paused, every key goes to the focused app. No virtual pad is connected.",
                    "Press your pause key — `F8` by default — or click **Start mapping**. KeyGrip connects a virtual Xbox 360 Controller for Windows.",
                    "Press a mapped key. KeyGrip swallows it and sends the matching button, trigger, or stick value to the virtual pad.",
                    "Press the pause key again to pause. Held inputs are cleared, the pad disconnects, and your keyboard is released."),
                Tip("Your pause key is yours to choose", "The pause key toggles start and pause from any app, even when KeyGrip is minimized. F8 is the default; choose a different key with Change beside PAUSE KEY in the sidebar. It is reserved and cannot be assigned to a controller control."),
                H("What saves automatically"),
                Bullets(
                    "Every profile and its 24 bindings are saved the moment you change them.",
                    "The selected profile, **Stick response**, and your **pause key** are saved too.",
                    "Mapping on/off is deliberately not saved. KeyGrip always launches paused so it never captures keys before you are ready."),
                Note("Opening Help releases input", "This Help window temporarily lets every key through and clears held controls so you can search and read. When you close it, mapping resumes automatically if it was live."),
                H("Where to go next"),
                P("New here? Follow **Quick start**. To change what a key does, read **Keyboard bindings**. To choose a different pause key or learn the safety details behind the virtual pad, open **Virtual pad & your pause key**."),
            ],
            ["quick-start", "bindings", "virtual-pad"],
            ["start", "overview", "what is keygrip", "input", "flow", "save", "help", "pause key", "hotkey", "customize"]),

        new HelpTopic(
            "quick-start",
            "Getting started",
            "Five minutes",
            "From launch to first move",
            "A short checklist for getting a controller-only game responding to your keyboard.",
            [
                H("First run"),
                Steps(
                    "**Install ViGEmBus once.** KeyGrip uses this official driver to create the virtual Xbox 360 pad. Download it from `github.com/ViGEm/ViGEmBus/releases`; the error banner can open that page for you.",
                    "**Launch KeyGrip.** The footer should say **ViGEmBus ready · pad idle**. Existing physical controllers can stay connected.",
                    "**Press your pause key (F8 by default) or click Start mapping.** The status pill changes to **Mapping live**, and the footer says **Virtual pad connected**.",
                    "**Click into your game** and open its controller settings. Choose the Xbox controller, then try `Space` (A), `W`/`A`/`S`/`D` (left stick), and `Enter` (Start).",
                    "**Press your pause key to stop.** Pause clears everything, removes the virtual pad, and restores normal typing."),
                Warn("Nothing moves?", "Check that the pill says Mapping live, that the game window has focus, and that the game accepts an Xbox 360 controller. If the game runs as administrator, run KeyGrip the same way. See **Troubleshooting** for more checks."),
                H("Default starter layout"),
                Table(
                    ["Control", "Key", "Control", "Key"],
                    ["A button", "`Space`", "B button", "`Z`"],
                    ["X button", "`E`", "Y button", "`R`"],
                    ["L bumper", "`Q`", "R bumper", "`T`"],
                    ["L trigger", "`1`", "R trigger", "`2`"],
                    ["Back", "`Tab`", "Start", "`Enter`"],
                    ["L stick click", "`C`", "R stick click", "`V`"],
                    ["D-pad up", "`↑`", "D-pad down", "`↓`"],
                    ["D-pad left", "`←`", "D-pad right", "`→`"],
                    ["L stick up", "`W`", "L stick down", "`S`"],
                    ["L stick left", "`A`", "L stick right", "`D`"],
                    ["R stick up", "`I`", "R stick down", "`K`"],
                    ["R stick left", "`J`", "R stick right", "`L`"]),
                Tip("Make it yours", "Every key in that table can change. Click a keycap under **Button bindings** to rebind a control, or use Change beside PAUSE KEY to choose a different global pause key."),
                H("A note on XInput slots"),
                P("XInput supports four controller slots. KeyGrip takes the next free one, so a physical controller at slot 0 stays untouched. If all four slots are reported as connected, disconnect an unused controller before starting mapping."),
            ],
            ["overview", "bindings", "driver", "troubleshooting"],
            ["quick start", "first game", "setup", "default", "defaults", "tutorial", "what to press"]),

        new HelpTopic(
            "bindings",
            "Using KeyGrip",
            "Using KeyGrip",
            "Keyboard bindings",
            "Every controller control has exactly one key. Rebinding takes two clicks and one keypress.",
            [
                H("Change a binding"),
                Steps(
                    "Pick the **Buttons**, **D-pad**, or **Sticks** tab. Tabs only change which controls are listed; all 24 controls stay active while mapping is live.",
                    "Click the keycap beside the control. Held input is cleared and a warm capture banner appears: `Press a key for …`.",
                    "Press the key you want. It is assigned immediately, the profile is saved, and mapping resumes automatically if it was live.",
                    "Press `Esc` or click **Cancel** to leave capture without changing anything."),
                H("Swapping instead of duplicating"),
                P("A profile never gives one physical key to two controls. If you choose a key that is already assigned, KeyGrip **swaps** the two bindings. For example: if A uses `Space` and B uses `Z`, choosing `Space` for B gives `Space` to B and `Z` to A. A toast tells you which controls swapped."),
                H("How KeyGrip identifies a key"),
                Bullets(
                    "A key is stored by **physical scan code** plus its extended-key flag, not by the letter it types. The same physical key keeps working if you switch between QWERTY and another layout.",
                    "The keycap name comes from your Windows keyboard layout at the moment you capture it.",
                    "A few keys that have no scan code fall back to their virtual-key code.",
                    "`Esc` cancels capture, so it cannot be assigned from the interface. The current pause key is also unavailable to controls while it holds that job."),
                Tip("Pause key versus controller keys", "A controller binding and the pause key cannot share a physical key. If you press the pause key while rebinding a control, KeyGrip refuses it and keeps capture open so you can try another key. To give F8 to a control, first choose a different pause key (for example Pause/Break or P). The old pause key then becomes available for bindings."),
                H("What each tab contains"),
                Bullets(
                    "**Buttons** — A/B/X/Y, left/right bumper, left/right trigger, Back, Start, and left/right stick clicks.",
                    "**D-pad** — up, down, left, and right.",
                    "**Sticks** — four directions for each analog stick."),
                Tip("Triggers and sticks behave differently", "Trigger keys send either 0 or 255. Stick directions feed an analog axis with smoothing, so a tap gives a partial deflection and a short hold reaches full tilt. Adjust that feel with **Stick response**."),
                H("While mapping is live"),
                P("A mapped key is swallowed and never reaches the focused game or app. Unmapped keys always pass straight through. Hold several mapped keys at once for diagonals or button combinations; pressing opposite directions on one stick cancels that axis. Press your pause key (F8 by default) whenever you need to type normally."),
                P("To provide the most accurate feedback, the keycap button changes to `Press…` during capture and its row is outlined in warm orange. The dotted indicator beside each row is a live state light, not a button."),
            ],
            ["profiles", "stick-response", "live-preview", "virtual-pad"],
            ["rebind", "remap", "key", "keycap", "swap", "capture", "scan code", "layout", "buttons", "dpad", "sticks", "pause key", "f8"]),

        new HelpTopic(
            "profiles",
            "Using KeyGrip",
            "Using KeyGrip",
            "Profiles & automatic saving",
            "Keep separate layouts for different games, and know exactly where they live.",
            [
                P("A profile is a named set of 24 bindings. The selected profile is filled lime in the **Profiles** card. Switching takes effect immediately without interrupting mapping; held controls are cleared first so nothing sticks."),
                H("Profile actions"),
                Table(
                    ["Button", "What it does"],
                    ["**+ New**", "Creates a profile from the current bindings and selects it. Names are Profile, Profile 2, and so on."],
                    ["**Duplicate**", "Makes an independent copy named Copy of <current name>. Editing one copy never edits the other."],
                    ["**Reset**", "After you confirm, restores all 24 bindings in the selected profile to KeyGrip's defaults. If that would reuse the current pause key, the pause key returns to F8."],
                    ["**Delete**", "After you confirm, removes the selected profile and selects a neighbor. The last remaining profile cannot be deleted."]),
                H("Where profiles are stored"),
                P("Profiles live in `%APPDATA%\\KeyGrip\\profiles.json`. Paste that path into File Explorer's address bar to open the folder. The file is readable JSON and is written atomically: KeyGrip writes `profiles.json.tmp`, then moves it over the original so a crash cannot leave half a file."),
                Bullets(
                    "Bindings, names, the selected profile, **Stick response**, and your **pause key** are written as soon as they change.",
                    "Up to **40 profiles** can be stored. The New and Duplicate buttons disable at the limit.",
                    "Mapping on/off is not stored. KeyGrip always starts paused.",
                    "Profiles are global to KeyGrip. It does not switch profiles automatically per game; choose the profile before you play."),
                Warn("If the file cannot be read", "KeyGrip never throws away a bad profile file. It copies it next to the original as `profiles.json.corrupt-YYYYMMDD-HHMMSS.json`, loads **Default**, and tells you where the backup is. A profile from a newer KeyGrip version is treated the same way. Close KeyGrip, restore the backup as `profiles.json`, then reopen it."),
                Tip("Keep a safe copy", "Before experimenting with a layout you like, use **Duplicate**. The copy is independent, so Reset or Delete on one profile never changes the other."),
            ],
            ["bindings", "stick-response", "troubleshooting"],
            ["profile", "save", "backup", "corrupt", "new", "duplicate", "reset", "delete", "json", "appdata"]),

        new HelpTopic(
            "stick-response",
            "Using KeyGrip",
            "Using KeyGrip",
            "Stick response & analog feel",
            "Why a tap walks, a hold runs, and diagonals keep the same top speed as straight directions.",
            [
                P("**Stick response** sets how long an analog stick takes to move from centre to full tilt — or back to centre — after its keyboard directions change. The range is `0–200 ms`, the default is `55 ms`, and the value shown beside the heading is the current setting."),
                H("Choosing a value"),
                Table(
                    ["Value", "Feel"],
                    ["`0 ms`", "Instant digital feel. Good for menus or retro games; movement starts and stops abruptly."],
                    ["`30–70 ms`", "Balanced range. The default 55 ms responds quickly while softening the start of each movement."],
                    ["`100–160 ms`", "Smoother camera and steering. Useful when a game feels twitchy."],
                    ["`170–200 ms`", "Slowest setting. Deliberate camera and steering movement; not ideal for fast action."]),
                H("How the stick math behaves in play"),
                Bullets(
                    "Holding one direction moves its axis at a constant rate over the selected time.",
                    "Holding two adjacent directions normalizes the vector. Up-right is about `(0.707, 0.707)`, so total tilt is the same as a cardinal direction, just aimed diagonally.",
                    "Holding opposite directions — for example `W` and `S` — cancels that axis and returns it toward centre.",
                    "Releasing direction keys ramps back to centre over the same response time. If you release a diagonal, the two axes move together and reach zero together.",
                    "Switching profiles, pausing, capturing a key, or opening Help clears held input immediately."),
                Note("This is not a deadzone", "KeyGrip's ramp smooths what it sends to the virtual pad. Games still apply their own stick deadzone, acceleration, and sensitivity settings. Try 0 ms, 55 ms, and 100 ms in your game before choosing."),
                Tip("Tune by game, not by profile", "Stick response is one global setting saved with your profiles file; it is not stored separately in each profile. Adjust it when the game changes."),
            ],
            ["bindings", "live-preview", "troubleshooting"],
            ["stick", "analog", "ramp", "response", "smooth", "deadzone", "diagonal", "movement", "camera"]),

        new HelpTopic(
            "live-preview",
            "Using KeyGrip",
            "Using KeyGrip",
            "Live preview",
            "The controller drawing mirrors what Windows receives from the virtual pad.",
            [
                P("**Live preview** is a visual echo of the exact controller frame KeyGrip is submitting to the virtual Xbox 360 controller. It does not read a physical controller and it is not interactive."),
                H("Reading the preview"),
                Bullets(
                    "**Dimmed, Preview · not live** — mapping is paused or key capture is waiting for a key. The virtual pad is neutral or disconnected.",
                    "**Fully lit, Input is live** — the virtual pad is connected and mapped keys are going to it.",
                    "A/B/X/Y light in their face colours. Bumpers and triggers glow warm orange when held.",
                    "D-pad directions light lime. Stick caps move in the direction of deflection, and the stick ring glows when its click is held.",
                    "Back and Start glow lime when pressed; the centre **K** mark is decorative and is not a button."),
                H("What the coloured dots mean"),
                P("Each binding row has a small state light. Grey means the control is idle. A coloured dot means it is active right now: green for A, red for B, blue for X, yellow for Y, orange for bumpers and triggers, and lime for other controls. The dot is a readout, not a toggle."),
                Tip("Preview pauses during capture", "While KeyGrip waits for a key, held inputs are cleared and the preview returns to neutral. The capture banner tells you which control is being assigned and how to cancel."),
            ],
            ["bindings", "stick-response", "virtual-pad"],
            ["preview", "controller", "visual", "preview", "dots", "glow", "live"]),

        new HelpTopic(
            "virtual-pad",
            "Using KeyGrip",
            "Using KeyGrip",
            "Virtual pad & your pause key",
            "What Windows and your game see, how to choose the pause key, and why mapped keys stop reaching other apps.",
            [
                P("KeyGrip creates a virtual **Xbox 360 Controller for Windows** through ViGEmBus. It reports through XInput like a physical wired Xbox 360 pad: four analog axes, two analog triggers, and the full set of buttons. KeyGrip takes one free XInput slot and leaves any physical controllers in their slots alone."),
                H("What the pause key does"),
                Bullets(
                    "From any app, your pause key toggles mapping — even when KeyGrip is minimized to the tray or another window has focus. **F8 is the default.**",
                    "Turning on connects the virtual pad. It starts neutral before mapped keys are accepted.",
                    "Turning off clears every held control, sends a neutral frame, and disconnects the virtual pad. All keys then pass through again.",
                    "The pause key is reserved: it cannot be assigned to a controller control. Its key-up event is swallowed too so it cannot trigger a menu in the focused app.",
                    "While capturing a key, all keys go to the capture prompt. `Esc` or Cancel leaves capture; capture never starts or stops mapping."),
                H("Choose your own pause key"),
                Steps(
                    "Click **Change** beside **PAUSE KEY** in the sidebar, or click the keycap itself. Held controls are released and the warm banner says `Press a new pause key`.",
                    "Press the key you want. It is saved immediately, and that key now starts and pauses mapping from any app. Pressing the current pause key just ends capture with the same key.",
                    "If the key is used by any controller binding in any profile, KeyGrip refuses it and keeps capture open so you can try another key. `Esc` or **Cancel** keeps the current pause key."),
                Tip("The old pause key becomes free", "The pause key is global across all profiles. Change it from F8 to `P`, for example, and F8 can then be assigned to a controller control. A new pause key must not be in use by any of your profiles; rebind that control first."),
                Note("Pick a deliberate key", "Letters and Space can be swallowed while mapping is live and are easy to hit by accident. Function keys or keys such as Pause/Break are usually safer choices. F8 is the default. `Esc` is reserved for cancel/close and cannot be chosen."),
                H("How key swallowing works"),
                P("KeyGrip installs a global low-level keyboard hook. While **Mapping live** is on, pressing a mapped key sends the controller input and suppresses that key for the rest of Windows. Unmapped keys always continue through. That is deliberate: a game key should not also type into something else. Press your pause key whenever you need normal typing."),
                H("Safety details"),
                Bullets(
                    "Releasing a mapped key releases its control. Closing KeyGrip, pausing, switching profiles, capturing a key, or opening Help clears held input first.",
                    "Only keys KeyGrip actually saw go down can become active; stray key-up events are ignored safely.",
                    "Windows' secure attention sequence (`Ctrl+Alt+Del`) always bypasses KeyGrip, as it does every keyboard hook.",
                    "Closing KeyGrip removes the virtual controller and uninstalls the hook. Minimizing keeps both active so your pause key continues to work."),
                Warn("Elevated games and protected games", "Windows UIPI stops a normal-integrity keyboard hook from receiving keys aimed at an administrator-level game. If a game runs elevated, run KeyGrip as administrator too. Some competitive games with anti-cheat block virtual controllers or remapping — check the game's rules and use KeyGrip only where it is allowed."),
            ],
            ["overview", "bindings", "driver", "troubleshooting", "window-tray"],
            ["virtual", "vigem", "xinput", "pause key", "hotkey", "change pause", "customize", "f8", "pause", "start", "safety", "admin", "administrator", "anticheat", "swallow", "hook"]),

        new HelpTopic(
            "window-tray",
            "Using KeyGrip",
            "Using KeyGrip",
            "Window, tray & shortcuts",
            "Keep KeyGrip out of the way while you play, and bring it back without guessing.",
            [
                H("Shortcuts"),
                Table(
                    ["Input", "Action"],
                    ["Pause key (default `F8`)", "Start or pause mapping from any app. Choose it with Change beside PAUSE KEY. It cannot be assigned to a controller control."],
                    ["`F1`", "Open Help when the KeyGrip window has focus and F1 is neither bound in the current profile nor chosen as the pause key. Help pauses captured input until you close it."],
                    ["`Esc`", "Cancel key capture, or clear then close Help. Esc cannot be assigned."],
                    ["`Ctrl+F`", "Jump to the Help search box while Help is open."],
                    ["`Enter`", "In Help search, open the first matching topic. In the main window, Enter is a controller key while mapping is live — pause first if you want it to press a button."]),
                H("Minimizing and the tray icon"),
                Bullets(
                    "The minimize button hides KeyGrip in the notification area. It keeps running, and your pause key still works.",
                    "Double-click the tray icon, or right-click it and choose **Open KeyGrip**, to restore the window.",
                    "The tray menu also has **Start mapping / Pause mapping** and **Exit KeyGrip**.",
                    "Closing the main window with **X** exits KeyGrip completely, removes the virtual pad, and releases the keyboard hook. Minimize instead if you want it to keep running."),
                H("What is remembered"),
                P("Bindings, the selected profile, **Stick response**, and your **pause key** save automatically. Window position, tray state, and whether mapping was live are not saved. KeyGrip starts paused each time."),
                Tip("Minimize before you play", "Minimizing frees the screen and keeps your pause key available. Hover the tray icon to see whether KeyGrip is paused, starting the controller, binding a key, or mapping live."),
            ],
            ["virtual-pad", "overview", "profiles"],
            ["tray", "minimize", "minimise", "close", "exit", "shortcut", "f1", "f8", "pause key", "hotkey", "ctrl+f", "window", "notification"]),

        new HelpTopic(
            "driver",
            "Fixes & reference",
            "Fixes & reference",
            "Setting up ViGEmBus",
            "KeyGrip needs one free, official driver to create a virtual Xbox controller.",
            [
                P("ViGEmBus is a kernel-mode bus driver that lets user-mode apps such as KeyGrip present virtual controllers. KeyGrip does not bundle or install the driver, and it never asks for administrator rights by itself."),
                H("Install or repair the driver"),
                Steps(
                    "Open the official releases page: `github.com/ViGEm/ViGEmBus/releases`.",
                    "Download the latest ViGEmBus installer from its assets, run it, and approve the Windows prompt. Restart Windows if the installer asks.",
                    "Return to KeyGrip. The sidebar footer should show **ViGEmBus ready**. If KeyGrip was already open, press your pause key or click **Start mapping** to retry.",
                    "If connecting still fails, open Services (`services.msc`), confirm **ViGEmBus** is running, then restart KeyGrip."),
                Warn("Use only the official source", "Download ViGEmBus only from the ViGEmBus project's GitHub releases. The error banner's **Open ViGEmBus releases** button takes you to that page. Third-party driver packs are not needed."),
                H("Reading the sidebar footer"),
                Table(
                    ["Footer text", "Meaning"],
                    ["**ViGEmBus ready · pad idle**", "The driver was found; mapping is off and no virtual pad is connected."],
                    ["**Virtual pad connected**", "The virtual Xbox 360 controller is attached and ready for input."],
                    ["**ViGEmBus not detected**", "KeyGrip did not find the installed driver; install it or check the service, then press your pause key once to retry."]),
                H("If you cannot install drivers"),
                P("KeyGrip is built around ViGEmBus, so there is no driver-free controller mode. You can still launch KeyGrip, edit bindings, and save profiles while the driver is missing."),
                Tip("After installation", "Once ViGEmBus is installed, launch mapping once. A successful connection refreshes the footer even if KeyGrip was already running during installation."),
            ],
            ["quick-start", "troubleshooting", "about"],
            ["driver", "vigembus", "install", "service", "missing", "error", "banner", "download", "setup"]),

        new HelpTopic(
            "troubleshooting",
            "Fixes & reference",
            "Fixes & reference",
            "Troubleshooting",
            "Fast checks for the problems people actually hit.",
            [
                H("The game does not respond"),
                Table(
                    ["Check", "What to do"],
                    ["**Status pill**", "It must say **Mapping live**. Press your pause key (F8 by default) or click **Start mapping**."],
                    ["**Focus**", "Click the game window after enabling KeyGrip. Some games read input only while active."],
                    ["**Game settings**", "Set the game to use an Xbox controller, not keyboard-only or a DirectInput-only device."],
                    ["**Elevation**", "If the game runs as administrator, run KeyGrip as administrator too."],
                    ["**Driver & slot**", "Confirm the footer says **Virtual pad connected**. Only four XInput slots exist; disconnect an unused controller if all four are full."],
                    ["**Anti-cheat**", "Some games block virtual pads or remapping. Check the game's rules; never try to bypass its protections."]),
                H("Keyboard or capture problems"),
                Bullets(
                    "**A key types instead of acting** — it may be unbound in this profile, or mapping is paused. Pause with your pause key to type; return to **Button bindings** to assign it.",
                    "**A mapped key seems ignored** — check that you are viewing the profile you think you are, and that the keycap names the key you pressed. Keys are matched by physical position, so another layout may print a different name.",
                    "**No key registers while capturing** — another keyboard-macro or anti-cheat tool may have a competing hook. Close it, try another key, or cancel with Esc.",
                    "**F1 does not open Help** — F1 may be bound to a control or chosen as the pause key and swallowed while mapping is live. Press your pause key or click the Help button."),
                H("Controller or profile problems"),
                Bullets(
                    "**Virtual controller unavailable** — install or reinstall ViGEmBus using the official link, make sure the ViGEmBus service is running, then press your pause key to retry.",
                    "**A new pause key was refused** — that key is already used by a controller binding in at least one profile. Rebind that control in every profile that uses it, or choose a different pause key. Esc or Cancel keeps the current pause key.",
                    "**Profiles could not be read** — KeyGrip shows the backup path. Close KeyGrip, restore the backup as `profiles.json`, and reopen. If it mentions a newer format, use the KeyGrip version that wrote it.",
                    "**Reset or Delete did nothing** — both ask for confirmation. Choosing No leaves the profile untouched. The last remaining profile cannot be deleted.",
                    "**The footer says ViGEmBus not detected after installing** — press your pause key once or restart KeyGrip so the sidebar status refreshes."),
                Note("About elevated games", "Windows blocks a normal keyboard hook from seeing keys aimed at an elevated game. Relaunching the game normally is safer than elevating KeyGrip. Only run KeyGrip as administrator with games you trust."),
                H("Still stuck?"),
                P("Use **Copy diagnostics** at the bottom of this Help window. It copies KeyGrip's version, driver and hook status, mapping state, profile count, and selected profile name to the clipboard — never your bindings or typed text. Include the game name and the steps that led to the problem when asking for help: email **support@able-ware.com**, or open an issue at `github.com/jadekitten/keygrip/issues`."),
            ],
            ["driver", "virtual-pad", "profiles", "about"],
            ["fix", "problem", "not working", "nothing", "stuck", "error", "help", "troubleshoot", "diagnostics", "admin", "support", "email", "contact"]),

        new HelpTopic(
            "about",
            "Fixes & reference",
            "Fixes & reference",
            "About KeyGrip",
            "Version, licensing, and the small print.",
            [
                P("**KeyGrip 1.2.2** is a native Windows desktop app that maps keyboard input to a virtual Xbox 360 controller. It is built with .NET 8 and WPF and talks to the ViGEmBus driver through Nefarius.ViGEm.Client."),
                H("License"),
                P("KeyGrip's own source code is free software under the **GNU General Public License, version 3 (GPL-3.0-only)**. You may use, study, share, and modify it under those terms; it comes with no warranty. The full license text is in the `LICENSE` file in the project and release zip."),
                H("Third-party components"),
                Bullets(
                    "**Nefarius.ViGEm.Client 1.21.256** — MIT license; includes the embedded native ViGEmClient library.",
                    "**.NET 8 runtime and Windows Desktop runtime** — MIT license; included in the self-contained portable build.",
                    "**ViGEmBus driver** — BSD 3-Clause license; required separately and not bundled or installed by KeyGrip."),
                P("Copyright and license texts for those components are collected in `THIRD-PARTY-NOTICES.md` in the release zip. KeyGrip is an independent project and is not affiliated with Microsoft or Nefarius Software Solutions."),
                H("Able-Ware"),
                P("KeyGrip is an **Able-Ware** product — a line of accessible software for Windows. Its sister app **TurboKey** adds autofire/turbo to any key, mouse button or controller button: `github.com/jadekitten/TurboKey`. Both are on the Able-Ware website: `able-ware.com`."),
                H("Project links"),
                Bullets(
                    "Questions and support: **support@able-ware.com**.",
                    "Source, issues, and new releases: `github.com/jadekitten/keygrip`.",
                    "ViGEmBus releases: `github.com/ViGEm/ViGEmBus/releases`.",
                    "The complete illustrated user guide is in `docs/HELP.md`; development and test details are in `docs/DEVELOPMENT.md`."),
                Tip("Diagnostics", "**Copy diagnostics** in this window's footer copies the app version, pause key, driver presence, hook status, mapping state, profile count, selected profile name, and settings file path to the clipboard. It never copies bindings, keys you pressed, or typed content."),
            ],
            ["overview", "driver", "troubleshooting"],
            ["about", "version", "license", "licence", "gpl", "copyright", "credits", "source", "github", "mit", "bsd", "able-ware", "turbokey", "website", "support", "email", "contact"]),
    ];

    public static HelpTopic? Find(string? id) =>
        id is null ? null : Topics.FirstOrDefault(topic => topic.Id.Equals(id, StringComparison.OrdinalIgnoreCase));

    public static IReadOnlyList<HelpTopic> Search(string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return Topics;
        }

        string[] terms = query.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return Topics
            .Where(topic => terms.All(term =>
                topic.Title.Contains(term, StringComparison.OrdinalIgnoreCase)
                || topic.Summary.Contains(term, StringComparison.OrdinalIgnoreCase)
                || topic.Keywords.Any(keyword => keyword.Contains(term, StringComparison.OrdinalIgnoreCase))
                || SearchableText(topic).Contains(term, StringComparison.OrdinalIgnoreCase)))
            .ToArray();
    }

    private static string SearchableText(HelpTopic topic)
    {
        var builder = new System.Text.StringBuilder();
        foreach (var block in topic.Blocks)
        {
            switch (block)
            {
                case HelpParagraphBlock paragraph:
                    builder.Append(' ').Append(paragraph.Text);
                    break;
                case HelpHeadingBlock heading:
                    builder.Append(' ').Append(heading.Text);
                    break;
                case HelpStepsBlock steps:
                    builder.Append(' ').AppendJoin(' ', steps.Items);
                    break;
                case HelpBulletsBlock bullets:
                    builder.Append(' ').AppendJoin(' ', bullets.Items);
                    break;
                case HelpCalloutBlock callout:
                    builder.Append(' ').Append(callout.Title).Append(' ').Append(callout.Text);
                    break;
                case HelpTableBlock table:
                    builder.Append(' ').AppendJoin(' ', table.Headers);
                    foreach (string[] row in table.Rows)
                    {
                        builder.Append(' ').AppendJoin(' ', row);
                    }

                    break;
            }
        }

        return builder.ToString();
    }

    private static HelpParagraphBlock P(string text) => new(text);

    private static HelpHeadingBlock H(string text) => new(text);

    private static HelpStepsBlock Steps(params string[] items) => new(items);

    private static HelpBulletsBlock Bullets(params string[] items) => new(items);

    private static HelpCalloutBlock Tip(string title, string text) => new(HelpCalloutKind.Tip, title, text);

    private static HelpCalloutBlock Note(string title, string text) => new(HelpCalloutKind.Note, title, text);

    private static HelpCalloutBlock Warn(string title, string text) => new(HelpCalloutKind.Warning, title, text);

    private static HelpTableBlock Table(string[] headers, params string[][] rows) => new(headers, rows);
}
