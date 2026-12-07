using System;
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
    public class ProfileScreenController : MonoBehaviour
    {
        [SerializeField] private GameManager game;

        private VisualElement profileScreen;
        private VisualElement slotList;

        private void OnEnable()
        {
            if (game == null) game = GetComponent<GameManager>();
            var root = GetComponent<UIDocument>().rootVisualElement;
            profileScreen = root.Q("profile-screen");
            slotList = root.Q("slot-list");

            game.SessionStarted += OnSessionStarted;
            game.SessionEnded += ShowScreen;
        }

        private void Start()
        {
            if (game.Current == null) ShowScreen();
            else profileScreen.style.display = DisplayStyle.None;
        }

        private void OnDisable()
        {
            if (game == null) return;
            game.SessionStarted -= OnSessionStarted;
            game.SessionEnded -= ShowScreen;
        }

        private void OnSessionStarted(GameSession session, OfflineReport report)
        {
            profileScreen.style.display = DisplayStyle.None;
        }

        private void ShowScreen()
        {
            Refresh();
            profileScreen.style.display = DisplayStyle.Flex;
        }

        private void Refresh()
        {
            slotList.Clear();
            for (int slot = 0; slot < SaveSystem.SlotCount; slot++)
                slotList.Add(CreateSlotCard(slot));
        }

        private VisualElement CreateSlotCard(int slot)
        {
            var card = new VisualElement();
            card.AddToClassList("slot");

            var top = new VisualElement();
            var label = new Label($"SLOT {slot + 1}");
            label.AddToClassList("slot__label");
            top.Add(label);
            card.Add(top);

            var buttons = new VisualElement();
            buttons.AddToClassList("slot__buttons");

            var data = game.Saves.Load(slot);
            if (data != null)
            {
                AddText(top, data.profileName, "slot__name");
                AddText(top, $"Total level {TotalLevel(data)}", "slot__line");
                AddText(top, $"Last played {data.LastSavedUtc.ToLocalTime():d MMM yyyy, HH:mm}", "slot__line");
                AddText(top, CurrentActivity(data), "slot__line");

                var play = new Button(() => game.Play(slot)) { text = "Play" };
                play.AddToClassList("button");
                play.AddToClassList("button--primary");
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
                var nameField = new TextField { maxLength = 20 };
                nameField.textEdition.placeholder = "Profile name";
                nameField.AddToClassList("slot__field");
                top.Add(nameField);

                var create = new Button(() => game.CreateProfile(slot, nameField.value)) { text = "New profile" };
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
            return action == null ? "Idle" : $"{action.Skill.DisplayName}: {action.DisplayName}";
        }

        private int TotalLevel(SaveData data)
        {
            if (game.Database == null) return 0;
            int total = 0;
            foreach (var skill in game.Database.Skills)
            {
                if (skill == null) continue;
                long xp = 0;
                foreach (var entry in data.skills)
                    if (entry.id == skill.Id) { xp = entry.xp; break; }
                total += XpTable.LevelForXp(xp);
            }
            return total;
        }

        private static void AddText(VisualElement parent, string text, string className)
        {
            var label = new Label(text);
            label.AddToClassList(className);
            parent.Add(label);
        }
    }
}
