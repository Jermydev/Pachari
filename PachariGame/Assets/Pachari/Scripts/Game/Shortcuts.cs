using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Skills;
using UnityEngine;

namespace Pachari.Game
{
    /// <summary>A key, maybe with Shift or Ctrl. The default value is "no key".</summary>
    public readonly struct KeyChord : IEquatable<KeyChord>
    {
        public readonly KeyCode Key;
        public readonly bool Shift, Ctrl;
        public KeyChord(KeyCode key, bool shift = false, bool ctrl = false) { Key = key; Shift = shift && key != KeyCode.None; Ctrl = ctrl && key != KeyCode.None; }

        public bool IsNone => Key == KeyCode.None;
        public bool Equals(KeyChord other) => Key == other.Key && Shift == other.Shift && Ctrl == other.Ctrl;
        public override bool Equals(object other) => other is KeyChord chord && Equals(chord);
        public override int GetHashCode() => ((int)Key << 2) | (Shift ? 1 : 0) | (Ctrl ? 2 : 0);

        /// <summary>For the player: "Shift + 3", or "" for no key.</summary>
        public string Text => IsNone ? "" : (Ctrl ? "Ctrl + " : "") + (Shift ? "Shift + " : "") + KeyName(Key);

        private static string KeyName(KeyCode key)
        {
            if (key >= KeyCode.Alpha0 && key <= KeyCode.Alpha9) return ((int)key - (int)KeyCode.Alpha0).ToString();
            if (key >= KeyCode.Keypad0 && key <= KeyCode.Keypad9) return "Num " + ((int)key - (int)KeyCode.Keypad0);
            return key.ToString();
        }

        internal string Save() => IsNone ? "" : (Ctrl ? "Ctrl+" : "") + (Shift ? "Shift+" : "") + Key;

        internal static KeyChord Load(string text)
        {
            var parts = (text ?? "").Split('+');
            return Enum.TryParse(parts[^1], out KeyCode key) && Enum.IsDefined(typeof(KeyCode), key) && Shortcuts.CanUse(key)
                ? new KeyChord(key, parts.Contains("Shift"), parts.Contains("Ctrl")) : default;
        }
    }

    /// <summary>Something a key (or a controller button) can do. MainScreenController.RunShortcut does it.</summary>
    public sealed class ShortcutAction
    {
        public string Id { get; internal set; }
        public string Name { get; internal set; }
        public KeyChord Standard { get; internal set; }
        /// <summary>The skill it opens, or null.</summary>
        public string SkillId { get; internal set; }
    }

    /// <summary>
    /// The one list of everything that has a shortcut, and the key for each. The player's own keys are kept as text
    /// (only the changed ones), so new actions in a later version come with their standard key.
    /// </summary>
    public sealed class Shortcuts
    {
        public const string Search = "search", Combat = "combat", Bank = "bank", Shop = "shop", Quests = "quests", Camp = "camp", Town = "town", Party = "party",
            Records = "records", Library = "library", Settings = "settings", Potion = "potion", Help = "help", Music = "music", Close = "close";
        public const string SkillPrefix = "skill.";

        private readonly List<ShortcutAction> actions = new();
        private readonly Dictionary<string, KeyChord> changed = new();

        public IReadOnlyList<ShortcutAction> Actions => actions;

        public Shortcuts(SkillDatabase database, string saved = "")
        {
            void Add(string id, string name, KeyCode key) => actions.Add(new ShortcutAction { Id = id, Name = name, Standard = new KeyChord(key) });
            Add(Search, "Search in the journal", KeyCode.F);
            Add(Combat, "Combat", KeyCode.X); // C is the camp; X as in crossed swords
            Add(Camp, "Camp", KeyCode.C);
            Add(Town, "Town", KeyCode.T);
            Add(Bank, "Bank", KeyCode.B);
            Add(Quests, "Quests", KeyCode.Q);
            Add(Shop, "Shop", KeyCode.S);
            Add(Party, "Party", KeyCode.G); // P is the potion; G as in group
            Add(Library, "Item library", KeyCode.L);
            Add(Records, "Records", KeyCode.R);
            Add(Settings, "Settings", KeyCode.O);
            Add(Potion, "Drink a potion", KeyCode.P);
            Add(Help, "Help for this page", KeyCode.H);
            Add(Music, "Music", KeyCode.M);

            // 1 to 9 and 0, then the same keys with Shift, in the order of the skill list.
            int number = 0;
            var skills = database == null ? Enumerable.Empty<SkillDefinition>() : database.Skills.Where(s => s != null).OrderBy(s => s.Group);
            foreach (var skill in skills)
            {
                var key = number < 20 ? new KeyChord(number % 10 == 9 ? KeyCode.Alpha0 : KeyCode.Alpha1 + number % 10, shift: number >= 10) : default;
                actions.Add(new ShortcutAction { Id = SkillPrefix + skill.Id, Name = skill.DisplayName, Standard = key, SkillId = skill.Id });
                number++;
            }

            foreach (string part in (saved ?? "").Split(';'))
            {
                int at = part.IndexOf('=');
                if (at > 0 && Find(part.Substring(0, at)) is { } action) Put(action, KeyChord.Load(part.Substring(at + 1)));
            }
        }

        public ShortcutAction Find(string id) => actions.FirstOrDefault(a => a.Id == id);
        public KeyChord KeyOf(string id) => changed.TryGetValue(id, out var own) ? own : Find(id)?.Standard ?? default;

        /// <summary>Keys that already do something in every window (Escape, Enter, Tab, Space, arrows), and Shift and the like on their own.</summary>
        public static bool CanUse(KeyCode key) => key switch
        {
            KeyCode.None or KeyCode.Escape or KeyCode.Return or KeyCode.KeypadEnter or KeyCode.Tab or KeyCode.Space => false,
            KeyCode.UpArrow or KeyCode.DownArrow or KeyCode.LeftArrow or KeyCode.RightArrow => false,
            KeyCode.Backspace or KeyCode.Delete or KeyCode.Print or KeyCode.SysReq => false,
            >= KeyCode.Numlock and <= KeyCode.Menu => false,   // locks, Shift, Ctrl, Alt, the Windows key
            >= KeyCode.Mouse0 => false,                        // mouse and controller buttons
            _ => true,
        };

        /// <summary>Gives an action another key, or none. The same key may be on two actions: <see cref="Doubles"/> tells.</summary>
        public bool Set(string id, KeyChord key)
        {
            if (Find(id) is not { } action || (!key.IsNone && !CanUse(key.Key))) return false;
            Put(action, key);
            return true;
        }

        private void Put(ShortcutAction action, KeyChord key) { if (key.Equals(action.Standard)) changed.Remove(action.Id); else changed[action.Id] = key; }

        public void Reset() => changed.Clear();

        /// <summary>The action for a key press, or null. With a key on two actions the upper one in the list wins. Only Combat, which came later,
        /// stands back with its standard key, so it takes nobody's own key away.</summary>
        public ShortcutAction ActionFor(KeyChord key) => key.IsNone ? null
            : actions.Where(a => KeyOf(a.Id).Equals(key)).OrderBy(a => a.Id == Combat && !changed.ContainsKey(Combat)).FirstOrDefault();

        /// <summary>The other actions that have the same key.</summary>
        public List<ShortcutAction> Doubles(string id)
        {
            var key = KeyOf(id);
            return key.IsNone ? new List<ShortcutAction>() : actions.Where(a => a.Id != id && KeyOf(a.Id).Equals(key)).ToList();
        }

        public string Save() => string.Join(";", changed.Select(c => $"{c.Key}={c.Value.Save()}"));
    }
}
