using System;
using Pachari.Audio;
using Pachari.Game;
using Pachari.Save;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// Profile select: one card per save slot. A filled slot can be played or deleted;
    /// an empty slot takes a name and creates a new profile.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public partial class ProfileScreenController : MonoBehaviour
    {
        [SerializeField] private GameManager game;

        private VisualElement profileScreen;
        private VisualElement slotList;
        private TitleScreenFx fx;
        private Button musicButton;

        private void OnEnable()
        {
            if (game == null) game = GetComponent<GameManager>();
            var root = GetComponent<UIDocument>().rootVisualElement;
            profileScreen = root.Q("profile-screen");
            slotList = root.Q("slot-list");
            fx ??= new TitleScreenFx(profileScreen);
            musicButton = root.Q<Button>("title-music");
            // Hidden in the layout so it doesn't show over the title art outside Play Mode; the game shows it here.
            if (musicButton != null) { musicButton.style.display = DisplayStyle.Flex; musicButton.clicked += ToggleMusic; }
            MusicPlayer.MutedChanged += OnMusicSettingChanged;
            GameSettings.MasterMutedChanged += RefreshMusicButton;
            RefreshMusicButton();

            game.SessionStarted += OnSessionStarted;
            game.SessionEnded += ShowScreen;
            game.CountingStarted += ShowCounting;
        }

        private void Start()
        {
            if (game.Current == null) ShowScreen();
            else profileScreen.style.display = DisplayStyle.None;
        }

        private void OnDisable()
        {
            if (musicButton != null) musicButton.clicked -= ToggleMusic;
            MusicPlayer.MutedChanged -= OnMusicSettingChanged;
            GameSettings.MasterMutedChanged -= RefreshMusicButton;
            if (game == null) return;
            game.SessionStarted -= OnSessionStarted;
            game.SessionEnded -= ShowScreen;
            game.CountingStarted -= ShowCounting;
        }

        /// <summary>
        /// The title screen's music switch: the same setting as Settings > Music. Turning it on
        /// also lifts a master mute or a zero volume, so it is heard straight away.
        /// </summary>
        private void ToggleMusic()
        {
            if (MusicAudible()) MusicPlayer.Muted = true;
            else
            {
                MusicPlayer.Muted = false;
                GameSettings.MasterMuted = false;
                if (MusicPlayer.Volume <= 0f) MusicPlayer.Volume = MusicPlayer.DefaultVolume;
                if (GameSettings.MasterVolume <= 0f) GameSettings.MasterVolume = 1f;
            }
            RefreshMusicButton();
        }

        private static bool MusicAudible() => !MusicPlayer.Muted && !GameSettings.MasterMuted
            && MusicPlayer.Volume > 0f && GameSettings.MasterVolume > 0f;

        private void OnMusicSettingChanged(bool _) => RefreshMusicButton();

        private void RefreshMusicButton()
        {
            if (musicButton == null) return;
            bool on = MusicAudible();
            musicButton.text = on ? "♪ MUSIC ON" : "♪ MUSIC OFF";
            musicButton.EnableInClassList("title-music--off", !on);
        }

        private void OnDestroy()
        {
            fx?.Dispose();
            fx = null;
        }

        private void OnSessionStarted(GameSession session, OfflineReport report)
        {
            HideCounting();
            profileScreen.style.display = DisplayStyle.None;
            fx?.Hide();
            Pachari.Audio.MusicPlayer.AtTitle = false;
        }

        private void ShowScreen()
        {
            HideCounting();
            Refresh();
            profileScreen.style.display = DisplayStyle.Flex;
            Pachari.Audio.MusicPlayer.AtTitle = true;   // the title theme plays here
            RefreshMusicButton();
            fx?.SetExtraLines(MomentLines());
            fx?.Show();
            // The cards rise in one after another.
            int i = 0;
            foreach (var card in slotList.Children())
            {
                card.AddToClassList("slot--enter");
                var c = card;
                card.schedule.Execute(() => c.RemoveFromClassList("slot--enter")).ExecuteLater(350 + i++ * 110);
            }
        }

        private void Refresh()
        {
            slotList.Clear();
            latest = null;
            latestPlay = null;
            if (OldHome.Problem != null) { ShowOldSavesWait(); return; }
            names.Clear();
            newNames.Clear();
            for (int slot = 0; slot < SaveSystem.SlotCount; slot++)
                slotList.Add(CreateSlotCard(slot));
            latestPlay?.AddToClassList(PadNavigator.StartClass);
            // Every empty slot suggests a name, and no two the same.
            foreach (var field in newNames)
            {
                field.value = HeroNames.Pick(nameRoll, names);
                names.Add(field.value);
            }
        }

        private readonly System.Collections.Generic.List<string> names = new();
        private readonly System.Collections.Generic.List<TextField> newNames = new();

        private readonly int nameRoll = new System.Random().Next(HeroNames.All.Length);

        // The profile played last, for the greeting.
        private SaveData latest;
        private Button latestPlay; // where the controller begins

        /// <summary>Splash lines for right now: a welcome for the last profile played, the hour.</summary>
        private System.Collections.Generic.List<string> MomentLines()
        {
            var lines = new System.Collections.Generic.List<string>();
            if (latest != null && IsPlainName(latest.profileName))
                lines.Add($"WELCOME BACK, {latest.profileName.Trim().ToUpperInvariant()}!");
            int hour = DateTime.Now.Hour;
            if (hour >= 0 && hour < 5) lines.Add("BURNING THE MIDNIGHT OIL?");
            else if (hour < 9) lines.Add("EARLY BIRD GETS THE ORE");
            return lines;
        }

        private static bool IsPlainName(string name)
        {
            if (string.IsNullOrWhiteSpace(name) || name.Length > 16) return false;
            foreach (char c in name)
                if (!(c is >= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= '0' and <= '9' or ' ')) return false;
            return true;
        }

        private VisualElement CreateSlotCard(int slot)
        {
            var card = new VisualElement();
            card.AddToClassList("slot");

            var top = new VisualElement();
            var label = new Label($"SAVE {slot + 1}");
            label.AddToClassList("slot__label");
            top.Add(label);
            card.Add(top);

            var buttons = new VisualElement();
            buttons.AddToClassList("slot__buttons");

            var (needsNewerGame, clash, data) = game.Saves.Look(slot);
            bool isLatest = data != null && (latest == null || data.LastSavedUtc > latest.LastSavedUtc);
            if (isLatest) latest = data;
            if (needsNewerGame)
            {
                AddText(top, "Newer save", "slot__empty");
                AddText(top, "This save was made by a newer version of Pachari. Update the game to open it.", "slot__note");
                card.Add(buttons);
                return card;
            }
            if (clash != null)
            {
                FillClashCard(slot, clash, top, buttons);
                card.Add(buttons);
                return card;
            }
            if (data != null)
            {
                AddText(top, data.profileName, "slot__name");
                names.Add(data.profileName);
                int level = TotalLevel(data, out string strongest);
                AddText(top, $"Total level {level:N0}   ·   {data.gold:N0} gold", "slot__stats");
                if (strongest != null) AddText(top, strongest, "slot__line");
                AddText(top, $"Last played {data.LastSavedUtc.ToLocalTime().ToString("MMM d, h:mm tt", System.Globalization.CultureInfo.InvariantCulture)}", "slot__line");
                AddText(top, CurrentActivity(data), "slot__line");

                var play = new Button(() => game.Play(slot)) { text = "Play" };
                play.AddToClassList("button");
                play.AddToClassList("button--primary");
                if (isLatest) latestPlay = play;
                buttons.Add(play);
                buttons.Add(CreateDeleteButton(slot));
            }
            else if (game.Saves.HasSave(slot))
            {
                AddText(top, "Unreadable save", "slot__empty");
                AddText(top, "This save file is damaged and can't be loaded.", "slot__line");
                buttons.Add(CreateDeleteButton(slot));
            }
            else
            {
                AddText(top, "Empty slot", "slot__empty");
                AddText(top, "What is your name?", "slot__line");
                // A name is there already, so nobody has to think of one. Clicking the box picks all of it.
                var nameField = new TextField { maxLength = 20 };
                newNames.Add(nameField);
                nameField.textEdition.placeholder = "Your name";
                nameField.AddToClassList("slot__field");
                top.Add(nameField);

                var create = new Button(() => game.CreateProfile(slot, string.IsNullOrWhiteSpace(nameField.value) ? HeroNames.Pick(nameRoll, names) : nameField.value)) { text = "Start a new game" };
                create.AddToClassList("button");
                create.AddToClassList("button--primary");
                buttons.Add(create);
            }

            card.Add(buttons);
            return card;
        }

        /// <summary>Delete needs two clicks: the first arms it for 3 seconds.</summary>
        private Button CreateDeleteButton(int slot)
        {
            var delete = new Button { text = "Delete" };
            delete.AddToClassList("button");
            delete.AddToClassList("slot__delete");
            bool armed = false;
            delete.clicked += () =>
            {
                if (!armed)
                {
                    armed = true;
                    delete.text = "Confirm delete";
                    delete.AddToClassList("button--danger");
                    delete.schedule.Execute(() =>
                    {
                        armed = false;
                        delete.text = "Delete";
                        delete.RemoveFromClassList("button--danger");
                    }).ExecuteLater(3000);
                    return;
                }
                game.DeleteProfile(slot);
                Refresh();
            };
            return delete;
        }

        private string CurrentActivity(SaveData data)
        {
            var action = game.Database != null ? game.Database.FindAction(data.currentActionId) : null;
            return action == null ? "Nothing running" : $"{action.Skill.DisplayName}: {action.DisplayName}";
        }

        private int TotalLevel(SaveData data, out string strongest)
        {
            strongest = null;
            long bestXp = 0;
            if (game.Database == null) return 0;
            int total = 0;
            foreach (var skill in game.Database.Skills)
            {
                if (skill == null) continue;
                long xp = 0;
                if (data.skills != null) foreach (var entry in data.skills)
                    if (entry.id == skill.Id) { xp = entry.xp; break; }
                int level = XpTable.LevelForXp(xp);
                total += level;
                if (xp > bestXp)
                {
                    bestXp = xp;
                    strongest = $"Top skill   {skill.DisplayName} · Lv {level}";
                }
            }
            return total;
        }

        private static void AddText(VisualElement parent, string text, string className)
        {
            var label = new Label(text) { enableRichText = false }; // it can be a name the player typed
            label.AddToClassList(className);
            parent.Add(label);
        }
    }
}
