using System.Collections.Concurrent;
using System.Windows.Threading;
using KeyGrip.Core;

namespace KeyGrip.Tests;

internal static class CoreTests
{
    public static void Run(TestRunner tests)
    {
        RunDefaultsAndNames(tests);
        RunRebindTests(tests);
        RunEngineTests(tests);
        RunValidationTests(tests);
        RunNormalizerTests(tests);
        RunStoreTests(tests);
    }

    private static void RunDefaultsAndNames(TestRunner tests)
    {
        tests.Run("defaults cover all 24 controls with unique keys", () =>
        {
            TestRunner.Equal(24, PadControls.All.Count, "Control count");
            TestRunner.Equal(24, PadControls.All.Select(info => info.Control).Distinct().Count(), "Unique controls");
            var bindings = DefaultMappings.CreateBindings();
            TestRunner.Equal(24, bindings.Count, "Binding count");
            foreach (var info in PadControls.All)
            {
                TestRunner.True(bindings.ContainsKey(info.Control), $"Missing {info.Control}");
                TestRunner.True(!string.IsNullOrWhiteSpace(bindings[info.Control].Name), $"Blank name for {info.Control}");
            }

            TestRunner.Equal(24, bindings.Values.Select(binding => binding.Id).Distinct().Count(), "Unique keys");
            var defaultPauseKey = DefaultMappings.CreatePauseHotkey();
            TestRunner.Equal("F8", defaultPauseKey.Name, "Default pause key name");
            TestRunner.True(bindings.Values.All(binding => binding.Id != defaultPauseKey.Id), "The default pause key is not a default control binding");
            TestRunner.True(bindings.Values.All(binding => !KeyNames.IsEscape(binding)), "Esc is never a default control binding");
            TestRunner.Equal(24, DefaultMappings.CreateBindings().Count, "Stable defaults");
        });

        tests.Run("key names are readable and Space is normalized", () =>
        {
            TestRunner.Equal("Space", KeyNames.GetDisplayName(0x39, false, 0x20), "Space name");
            TestRunner.Equal("W", KeyNames.GetDisplayName(0x11, false, 0x57), "W name");
            TestRunner.Equal("F8", KeyNames.GetDisplayName(0x42, false, 0x77), "F8 name");
            foreach (var binding in DefaultMappings.CreateBindings().Values)
            {
                TestRunner.True(binding.Name.Length > 0 && !binding.Name.StartsWith("Key ", StringComparison.Ordinal),
                    $"Unexpected fallback name {binding.Name}");
            }
        });

        tests.Run("profile defaults are complete and selected", () =>
        {
            var data = MappingData.CreateDefault();
            TestRunner.Equal(1, data.Profiles.Count, "Default profile count");
            TestRunner.Equal(data.Profiles[0].Id, data.SelectedProfileId, "Default selection");
            TestRunner.Equal(55, data.StickResponseMs, "Default stick response");
            TestRunner.Equal(24, data.SelectedProfile.Bindings.Count, "Default profile bindings");
            TestRunner.Equal("F8", data.PauseHotkey.Name, "Default pause key");
            TestRunner.Equal(DefaultMappings.CreatePauseHotkey().Id, data.PauseHotkey.Id, "Default pause key identity");
            TestRunner.Equal(2, data.Version, "Current profile format version");
        });
    }

    private static void RunRebindTests(TestRunner tests)
    {
        tests.Run("rebind newly assigns an unused key", () =>
        {
            var bindings = new Dictionary<PadControl, KeyBinding>(DefaultMappings.CreateBindings());
            var h = new KeyBinding { VirtualKey = 0x48, ScanCode = 0x23, Name = "H" };
            var result = MappingEditor.Rebind(bindings, PadControl.A, h);
            TestRunner.Equal(RebindOutcome.Bound, result.Outcome, "Outcome");
            TestRunner.Equal(h.Id, bindings[PadControl.A].Id, "A uses H");
            TestRunner.Equal(24, bindings.Values.Select(binding => binding.Id).Distinct().Count(), "Keys remain unique");
        });

        tests.Run("rebind swaps keys when the key is already in use", () =>
        {
            var bindings = new Dictionary<PadControl, KeyBinding>(DefaultMappings.CreateBindings());
            var oldA = bindings[PadControl.A];
            var oldB = bindings[PadControl.B];
            var result = MappingEditor.Rebind(bindings, PadControl.A, oldB);
            TestRunner.Equal(RebindOutcome.Swapped, result.Outcome, "Outcome");
            TestRunner.Equal(PadControl.B, result.SwappedWith, "Swapped with B");
            TestRunner.Equal(oldB.Id, bindings[PadControl.A].Id, "A gets B's key");
            TestRunner.Equal(oldA.Id, bindings[PadControl.B].Id, "B gets A's old key");
            TestRunner.Equal(24, bindings.Values.Select(binding => binding.Id).Distinct().Count(), "Keys remain unique");
        });

        tests.Run("rebind to the same key is a no-op", () =>
        {
            var bindings = new Dictionary<PadControl, KeyBinding>(DefaultMappings.CreateBindings());
            var result = MappingEditor.Rebind(bindings, PadControl.A, bindings[PadControl.A] with { });
            TestRunner.Equal(RebindOutcome.Unchanged, result.Outcome, "Outcome");
            TestRunner.Equal(DefaultMappings.CreateBindings()[PadControl.A].Id, bindings[PadControl.A].Id, "A unchanged");
        });

        tests.Run("the current pause key is rejected as a control binding", () =>
        {
            var bindings = new Dictionary<PadControl, KeyBinding>(DefaultMappings.CreateBindings());
            var before = bindings[PadControl.A];
            var pauseKey = DefaultMappings.CreatePauseHotkey();
            var result = MappingEditor.Rebind(bindings, PadControl.A, pauseKey, pauseKey.Id);
            TestRunner.Equal(RebindOutcome.Reserved, result.Outcome, "Outcome");
            TestRunner.Equal(before.Id, bindings[PadControl.A].Id, "Binding untouched");

            var escape = new KeyBinding { VirtualKey = 0x1B, ScanCode = 0x01, Name = "Esc" };
            var escapeResult = MappingEditor.Rebind(bindings, PadControl.A, escape, pauseKey.Id);
            TestRunner.Equal(RebindOutcome.Reserved, escapeResult.Outcome, "Escape remains reserved for cancel");
        });

        tests.Run("F8 becomes assignable when the pause key is something else", () =>
        {
            var bindings = new Dictionary<PadControl, KeyBinding>(DefaultMappings.CreateBindings());
            var pauseKey = new KeyBinding { VirtualKey = 0x50, ScanCode = 0x19, Name = "P" };
            var f8 = DefaultMappings.CreatePauseHotkey();
            var result = MappingEditor.Rebind(bindings, PadControl.A, f8, pauseKey.Id);
            TestRunner.Equal(RebindOutcome.Bound, result.Outcome, "Outcome");
            TestRunner.Equal(f8.Id, bindings[PadControl.A].Id, "A now uses F8");
            TestRunner.True(bindings.Values.All(binding => binding.Id != pauseKey.Id), "The active pause key stays free");
        });
    }

    private static void RunEngineTests(TestRunner tests)
    {
        tests.Run("all digital controls map to the right XInput masks", () =>
        {
            long now = 1000;
            var engine = new MappingEngine(now);
            var bindings = DefaultMappings.CreateBindings();
            engine.SetBindings(bindings, now);
            foreach (var info in PadControls.All.Where(info => info.ButtonMask != 0))
            {
                engine.Reset(now);
                var key = Event(bindings[info.Control], down: true);
                TestRunner.True(engine.HandleKey(key, now), $"{info.Control} should change the frame");
                TestRunner.Equal(info.ButtonMask, engine.Frame.Buttons, $"{info.Control} mask");
                var up = Event(bindings[info.Control], down: false);
                engine.HandleKey(up, now);
                TestRunner.Equal((ushort)0, engine.Frame.Buttons, $"{info.Control} release");
            }
        });

        tests.Run("triggers report 0 or 255", () =>
        {
            long now = 2000;
            var engine = new MappingEngine(now);
            var bindings = DefaultMappings.CreateBindings();
            engine.SetBindings(bindings, now);

            engine.HandleKey(Event(bindings[PadControl.LeftTrigger], true), now);
            TestRunner.Equal((byte)255, engine.Frame.LeftTrigger, "LT pressed");
            TestRunner.Equal((byte)0, engine.Frame.RightTrigger, "RT untouched");
            engine.HandleKey(Event(bindings[PadControl.RightTrigger], true), now);
            TestRunner.Equal((byte)255, engine.Frame.RightTrigger, "RT pressed");
            engine.HandleKey(Event(bindings[PadControl.LeftTrigger], false), now);
            TestRunner.Equal((byte)0, engine.Frame.LeftTrigger, "LT released");
            TestRunner.Equal((byte)255, engine.Frame.RightTrigger, "RT still held");
            engine.HandleKey(Event(bindings[PadControl.RightTrigger], false), now);
            TestRunner.Equal((byte)0, engine.Frame.RightTrigger, "RT released");
        });

        tests.Run("repeats, unmapped keys and stray releases are ignored", () =>
        {
            long now = 3000;
            var engine = new MappingEngine(now);
            var bindings = DefaultMappings.CreateBindings();
            engine.SetBindings(bindings, now);

            var space = bindings[PadControl.A];
            var unmapped = new KeyBinding { VirtualKey = 0x48, ScanCode = 0x23, Name = "H" };
            TestRunner.True(!engine.HandleKey(Event(unmapped, true), now), "Unmapped key");
            TestRunner.True(!engine.HandleKey(Event(space, false), now), "Stray key up");
            TestRunner.True(engine.HandleKey(Event(space, true), now), "Initial key down");
            var repeat = Event(space, true) with { IsRepeat = true };
            TestRunner.True(!engine.HandleKey(repeat, now), "Repeat ignored");
            TestRunner.Equal(PadControls.AMask, engine.Frame.Buttons, "A still pressed once");
            TestRunner.True(engine.HandleKey(Event(space, false), now), "Key up");
            TestRunner.Equal((ushort)0, engine.Frame.Buttons, "Released");
        });

        tests.Run("stick ramps linearly to full deflection", () =>
        {
            long now = 4000;
            var engine = new MappingEngine(now);
            var bindings = DefaultMappings.CreateBindings();
            engine.SetBindings(bindings, now);
            engine.SetStickResponse(100);

            engine.HandleKey(Event(bindings[PadControl.LeftStickUp], true), now);
            TestRunner.Equal((short)0, engine.Frame.LeftY, "No movement at zero elapsed time");
            var halfway = engine.Advance(now + 50);
            TestRunner.True(Math.Abs(halfway.LeftY - 16384) <= 1, $"Halfway Y was {halfway.LeftY}");
            TestRunner.Equal((short)0, halfway.LeftX, "No sideways movement");
            var full = engine.Advance(now + 100);
            TestRunner.Equal(short.MaxValue, full.LeftY, "Full Y");
            TestRunner.Equal((short)0, engine.Frame.LeftX, "X stays zero");

            engine.HandleKey(Event(bindings[PadControl.LeftStickUp], false), now + 100);
            TestRunner.True(engine.Advance(now + 150).LeftY is > 16380 and < 16390, "Release starts ramping down");
            TestRunner.Equal((short)0, engine.Advance(now + 200).LeftY, "Release reaches zero");
        });

        tests.Run("diagonals are normalized and opposite keys cancel", () =>
        {
            long now = 5000;
            var engine = new MappingEngine(now);
            var bindings = DefaultMappings.CreateBindings();
            engine.SetBindings(bindings, now);
            engine.SetStickResponse(100);

            engine.HandleKey(Event(bindings[PadControl.LeftStickUp], true), now);
            engine.HandleKey(Event(bindings[PadControl.LeftStickRight], true), now);
            var diagonal = engine.Advance(now + 100);
            TestRunner.True(Math.Abs(diagonal.LeftX - 23170) <= 2, $"Diagonal X was {diagonal.LeftX}");
            TestRunner.True(Math.Abs(diagonal.LeftY - 23170) <= 2, $"Diagonal Y was {diagonal.LeftY}");
            TestRunner.True(diagonal.LeftX < 32767 && diagonal.LeftY < 32767, "Diagonal is not squared");

            engine.HandleKey(Event(bindings[PadControl.LeftStickRight], false), now + 100);
            engine.HandleKey(Event(bindings[PadControl.LeftStickLeft], true), now + 100);
            engine.HandleKey(Event(bindings[PadControl.LeftStickUp], false), now + 100);
            engine.HandleKey(Event(bindings[PadControl.LeftStickDown], true), now + 100);
            TestRunner.Equal(PadFrame.Neutral, engine.Advance(now + 200), "Opposite directions cancel");
        });

        tests.Run("right stick and zero-ramp instant response work", () =>
        {
            long now = 6000;
            var engine = new MappingEngine(now);
            var bindings = DefaultMappings.CreateBindings();
            engine.SetBindings(bindings, now);
            engine.SetStickResponse(0);

            engine.HandleKey(Event(bindings[PadControl.RightStickLeft], true), now);
            engine.HandleKey(Event(bindings[PadControl.RightStickDown], true), now);
            var instant = engine.Frame;
            TestRunner.True(instant.RightX is < -23000 and >= -23200, $"Right X was {instant.RightX}");
            TestRunner.True(instant.RightY is < -23000 and >= -23200, $"Right Y was {instant.RightY}");
            TestRunner.Equal((short)0, instant.LeftX, "Left stick stays neutral");

            engine.HandleKey(Event(bindings[PadControl.RightStickLeft], false), now + 1);
            engine.HandleKey(Event(bindings[PadControl.RightStickDown], false), now + 1);
            TestRunner.Equal(PadFrame.Neutral, engine.Frame, "Instant release");
        });

        tests.Run("changing bindings or resetting clears held input", () =>
        {
            long now = 7000;
            var engine = new MappingEngine(now);
            var bindings = DefaultMappings.CreateBindings();
            engine.SetBindings(bindings, now);
            var space = Event(bindings[PadControl.A], true);
            engine.HandleKey(space, now);
            TestRunner.Equal(PadControls.AMask, engine.Frame.Buttons, "A held");
            engine.SetBindings(bindings, now + 10);
            TestRunner.Equal(PadFrame.Neutral, engine.Frame, "Bindings change releases everything");
            TestRunner.True(!engine.HandleKey(Event(bindings[PadControl.A], false), now + 20), "Old key up is stray");
            TestRunner.True(engine.IsMapped(new KeyId(0x39, false, 0)), "Scan-code identity is layout independent");
        });
    }

    private static void RunValidationTests(TestRunner tests)
    {
        tests.Run("engine rejects incomplete and duplicate bindings while treating F8 as ordinary data", () =>
        {
            var complete = DefaultMappings.CreateBindings();
            var missing = complete.ToDictionary(pair => pair.Key, pair => pair.Value);
            missing.Remove(PadControl.A);
            var missingEngine = new MappingEngine(0);
            Throws<ArgumentException>(() => missingEngine.SetBindings(missing, 0));

            var duplicate = complete.ToDictionary(pair => pair.Key, pair => pair.Value);
            duplicate[PadControl.B] = duplicate[PadControl.A];
            var duplicateEngine = new MappingEngine(0);
            Throws<ArgumentException>(() => duplicateEngine.SetBindings(duplicate, 0));

            var withF8 = complete.ToDictionary(pair => pair.Key, pair => pair.Value);
            withF8[PadControl.A] = new KeyBinding { VirtualKey = 0x77, ScanCode = 0x42, Name = "F8" };
            var f8Engine = new MappingEngine(0);
            f8Engine.SetBindings(withF8, 0);
            TestRunner.True(f8Engine.IsMapped(new KeyId(0x42, false, 0)), "F8 press can be mapped when the pause key is different");
        });

        tests.Run("stick response is clamped to 0..200", () =>
        {
            var engine = new MappingEngine(0);
            engine.SetStickResponse(-50);
            TestRunner.Equal(0, engine.StickResponseMs, "Negative clamps to zero");
            engine.SetStickResponse(9999);
            TestRunner.Equal(DefaultMappings.MaxStickResponseMs, engine.StickResponseMs, "Large clamps to max");
        });
    }

    private static void RunNormalizerTests(TestRunner tests)
    {
        tests.Run("normalizer repairs missing, duplicate and pause-key-colliding bindings", () =>
        {
            var data = new MappingData
            {
                SelectedProfileId = "does-not-exist",
                StickResponseMs = 9999,
                Profiles =
                [
                    new MappingProfile
                    {
                        Id = "",
                        Name = "   ",
                        Bindings = new Dictionary<PadControl, KeyBinding>
                        {
                            [PadControl.A] = new() { VirtualKey = 0x77, ScanCode = 0x42, Name = "F8" },
                            [PadControl.B] = new() { VirtualKey = 0x48, ScanCode = 0x23, Name = "H" },
                            [PadControl.X] = new() { VirtualKey = 0x48, ScanCode = 0x23, Name = "H again" },
                            [PadControl.Y] = new() { VirtualKey = 0x52, ScanCode = 0x13, Name = "R" },
                        },
                    },
                    new MappingProfile { Id = "same", Name = "Same" },
                    new MappingProfile { Id = "same", Name = "Same" },
                ],
            };

            ProfileNormalizer.Normalize(data);
            TestRunner.Equal(DefaultMappings.MaxStickResponseMs, data.StickResponseMs, "Stick clamp");
            TestRunner.Equal(3, data.Profiles.Count, "No profile was dropped");
            TestRunner.Equal(3, data.Profiles.Select(profile => profile.Id).Distinct().Count(), "Unique IDs");
            TestRunner.Equal(3, data.Profiles.Select(profile => profile.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count(), "Unique names");
            TestRunner.True(data.Profiles.Any(profile => profile.Id == data.SelectedProfileId), "Selected profile exists");
            foreach (var profile in data.Profiles)
            {
                TestRunner.Equal(24, profile.Bindings.Count, $"Bindings for {profile.Name}");
                TestRunner.Equal(24, profile.Bindings.Values.Select(binding => binding.Id).Distinct().Count(),
                    $"Unique keys for {profile.Name}");
                TestRunner.True(profile.Bindings.Values.All(binding =>
                        !KeyNames.IsEscape(binding) && binding.Id != data.PauseHotkey.Id),
                    $"No cancel or pause key in {profile.Name}");
                TestRunner.True(profile.Name.Length > 0, "Non-empty name");
            }

            var repaired = data.Profiles[0];
            TestRunner.Equal(0x23, repaired.Bindings[PadControl.B].ScanCode, "Valid B kept");
            TestRunner.Equal("H", repaired.Bindings[PadControl.B].Name, "Valid B name kept");
            TestRunner.Equal(0x13, repaired.Bindings[PadControl.Y].ScanCode, "Valid Y kept");
        });

        tests.Run("custom pause key is preserved when no profile uses it", () =>
        {
            var data = MappingData.CreateDefault();
            var pause = new KeyBinding { VirtualKey = 0x50, ScanCode = 0x19, Name = "P" };
            data.PauseHotkey = pause;
            ProfileNormalizer.Normalize(data);
            TestRunner.Equal(pause.Id, data.PauseHotkey.Id, "Custom pause key kept");
            TestRunner.Equal("P", data.PauseHotkey.Name, "Custom pause key name kept");
            TestRunner.True(data.Profiles.All(profile => profile.Bindings.Values.All(binding => binding.Id != pause.Id)),
                "No profile binds the pause key");
        });

        tests.Run("pause key collisions fall back to F8 and free F8 in bindings", () =>
        {
            var data = MappingData.CreateDefault();
            var pause = new KeyBinding { VirtualKey = 0x50, ScanCode = 0x19, Name = "P" };
            data.PauseHotkey = pause;
            data.Profiles[0].Bindings[PadControl.A] = pause;
            ProfileNormalizer.Normalize(data);
            TestRunner.Equal("F8", data.PauseHotkey.Name, "Conflicting pause key restored to F8");
            TestRunner.Equal(pause.Id, data.Profiles[0].Bindings[PadControl.A].Id, "Control keeps its valid non-pause key");
            TestRunner.True(data.Profiles[0].Bindings[PadControl.A].Id != data.PauseHotkey.Id, "No collision remains");
            TestRunner.Equal(24, data.Profiles[0].Bindings.Count, "Profile stays complete");
        });

        tests.Run("Escape, null or malformed pause keys restore to F8", () =>
        {
            var data = MappingData.CreateDefault();
            data.PauseHotkey = new KeyBinding { VirtualKey = 0x1B, ScanCode = 0x01, Name = "Esc" };
            ProfileNormalizer.Normalize(data);
            TestRunner.Equal("F8", data.PauseHotkey.Name, "Escape cannot be a pause key");

            data.PauseHotkey = null!;
            ProfileNormalizer.Normalize(data);
            TestRunner.Equal("F8", data.PauseHotkey.Name, "Null pause key falls back to F8");

            data.PauseHotkey = new KeyBinding { VirtualKey = 0, ScanCode = 0, Name = "" };
            ProfileNormalizer.Normalize(data);
            TestRunner.Equal("F8", data.PauseHotkey.Name, "Malformed pause key falls back to F8");
        });

        tests.Run("normalizer creates a default when no profiles exist", () =>
        {
            var data = new MappingData { Profiles = [], SelectedProfileId = "nope" };
            ProfileNormalizer.Normalize(data);
            TestRunner.Equal(1, data.Profiles.Count, "Default profile added");
            TestRunner.Equal("default", data.SelectedProfileId, "Default selection");
            TestRunner.Equal("Default", data.SelectedProfile.Name, "Default name");
        });
    }

    private static void RunStoreTests(TestRunner tests)
    {
        tests.Run("profiles save and load atomically with selected state and bindings", () =>
        {
            string directory = Path.Combine(Path.GetTempPath(), "KeyGripTests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                string path = Path.Combine(directory, "profiles.json");
                var store = new ProfileStore(path);
                var data = MappingData.CreateDefault();
                data.StickResponseMs = 120;
                var second = DefaultMappings.CreateProfile("second", "Combat");
                second.Bindings[PadControl.A] = new KeyBinding { VirtualKey = 0x48, ScanCode = 0x23, Name = "H" };
                var pause = new KeyBinding { VirtualKey = 0x50, ScanCode = 0x19, Name = "P" };
                data.PauseHotkey = pause;
                data.Profiles.Add(second);
                data.SelectedProfileId = second.Id;
                store.Save(data);

                TestRunner.True(File.Exists(path), "Profile file exists");
                TestRunner.True(!File.Exists(path + ".tmp"), "Temporary file was moved away");
                var loaded = store.Load();
                TestRunner.Equal(2, loaded.Profiles.Count, "Profile count round trip");
                TestRunner.Equal("second", loaded.SelectedProfileId, "Selection round trip");
                TestRunner.Equal(120, loaded.StickResponseMs, "Stick setting round trip");
                TestRunner.Equal("Combat", loaded.SelectedProfile.Name, "Profile name round trip");
                TestRunner.Equal("H", loaded.SelectedProfile.Bindings[PadControl.A].Name, "Binding round trip");
                TestRunner.Equal((KeyId)new(0x23, false, 0), loaded.SelectedProfile.Bindings[PadControl.A].Id, "Binding ID round trip");
                TestRunner.Equal(pause.Id, loaded.PauseHotkey.Id, "Pause hotkey ID round trip");
                TestRunner.Equal("P", loaded.PauseHotkey.Name, "Pause hotkey name round trip");
                TestRunner.Equal(2, loaded.Version, "Current format version round trip");
                TestRunner.True(store.Warning is null, "No warning for valid data");
            }
            finally
            {
                Directory.Delete(directory, recursive: true);
            }
        });

        tests.Run("version 1 profiles migrate to format 2 and gain the default pause key", () =>
        {
            string directory = Path.Combine(Path.GetTempPath(), "KeyGripTests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                string path = Path.Combine(directory, "profiles.json");
                var options = new System.Text.Json.JsonSerializerOptions
                {
                    WriteIndented = true,
                    Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() },
                };
                var legacy = System.Text.Json.JsonSerializer.SerializeToNode(MappingData.CreateDefault(), options)!.AsObject();
                legacy["Version"] = 1;
                legacy.Remove("PauseHotkey");
                File.WriteAllText(path, legacy.ToJsonString());

                var store = new ProfileStore(path);
                var loaded = store.Load();
                TestRunner.True(store.Warning is null, "Valid legacy file loads without a warning");
                TestRunner.Equal(2, loaded.Version, "Legacy format upgraded in memory");
                TestRunner.Equal("F8", loaded.PauseHotkey.Name, "Legacy profiles get F8 as the default pause key");
                TestRunner.Equal("Space", loaded.SelectedProfile.Bindings[PadControl.A].Name, "Legacy bindings survive migration");
                TestRunner.Equal(24, loaded.SelectedProfile.Bindings.Count, "Legacy profile remains complete");

                store.Save(loaded);
                string saved = File.ReadAllText(path);
                TestRunner.True(saved.Contains("\"PauseHotkey\"", StringComparison.Ordinal), "Upgraded file persists PauseHotkey");
                TestRunner.True(saved.Contains("\"Version\": 2", StringComparison.Ordinal), "Upgraded file persists format version 2");
            }
            finally
            {
                Directory.Delete(directory, recursive: true);
            }
        });

        tests.Run("corrupt profile files are backed up and defaults are loaded", () =>
        {
            string directory = Path.Combine(Path.GetTempPath(), "KeyGripTests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                string path = Path.Combine(directory, "profiles.json");
                File.WriteAllText(path, "{ definitely not json");
                var store = new ProfileStore(path);
                var loaded = store.Load();
                TestRunner.Equal(1, loaded.Profiles.Count, "Default loaded");
                TestRunner.True(loaded.Profiles[0].Name == "Default", "Default name");
                TestRunner.True(!string.IsNullOrWhiteSpace(store.Warning), "Warning surfaced");
                TestRunner.True(Directory.GetFiles(directory, "profiles.json.corrupt-*.json").Length == 1, "Corrupt file backed up");
                TestRunner.True(File.Exists(path), "Original corrupt file still available");
            }
            finally
            {
                Directory.Delete(directory, recursive: true);
            }
        });

        tests.Run("future profile format versions are not silently rewritten", () =>
        {
            string directory = Path.Combine(Path.GetTempPath(), "KeyGripTests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                string path = Path.Combine(directory, "profiles.json");
                File.WriteAllText(path, "{\"Version\":99,\"Profiles\":[]}");
                var store = new ProfileStore(path);
                var loaded = store.Load();
                TestRunner.Equal(1, loaded.Profiles.Count, "Fallback default");
                TestRunner.True(!string.IsNullOrWhiteSpace(store.Warning), "Warning surfaced");
                TestRunner.True(Directory.GetFiles(directory, "profiles.json.corrupt-*.json").Length == 1, "Future file backed up");
            }
            finally
            {
                Directory.Delete(directory, recursive: true);
            }
        });
    }

    private static KeyEvent Event(KeyBinding binding, bool down) =>
        new(binding.VirtualKey, binding.ScanCode, binding.Extended, down, false);

    private static void Throws<TException>(Action action) where TException : Exception
    {
        try
        {
            action();
        }
        catch (TException)
        {
            return;
        }

        throw new InvalidOperationException($"Expected {typeof(TException).Name}");
    }
}
