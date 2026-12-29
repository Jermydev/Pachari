using System;
using System.Collections.Generic;
using Pachari.Desk;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The screen's side of the Windows messages and the level on the taskbar: what is worth a message, and the switches in
    /// the settings, with the one that mutes the game behind other windows. DeskHost, WindowsDesk and TaskbarIcon do the rest.
    /// </summary>
    public partial class MainScreenController
    {
        private static readonly (DeskNews kind, string name, string label, string tooltip)[] DeskSwitches =
        {
            (DeskNews.WorkStopped, "settings-message-work", "My work stopped", "No materials, goal reached, bank full, potions gone, or you fell."),
            (DeskNews.CropsReady, "settings-message-crops", "Crops are ripe", "At most every half hour."),
            (DeskNews.BigFind, "settings-message-finds", "A legendary find or a new companion", "A legendary find never waits."),
            (DeskNews.FriendsFight, "settings-message-friends", "Friends start a raid or dungeon", "Friends in your camp are ready or fighting."),
        };

        private GameSession deskSession;
        private string deskPartyBoss;

        private static bool HasDesk => Application.platform is RuntimePlatform.WindowsPlayer or RuntimePlatform.WindowsEditor;

        private void SetupDesk()
        {
            soundPanel?.Q("settings-desk-messages")?.RemoveFromHierarchy();
            soundPanel?.Q("settings-mute-behind")?.RemoveFromHierarchy();
            if (!Application.isMobilePlatform && soundPanel?.Q("settings-hover-sounds") is { } sounds)
                sounds.parent.Insert(sounds.parent.IndexOf(sounds) + 1, Switch("settings-mute-behind", "Mute when the game isn't in front",
                    "Music and sounds go quiet while you use another window, and come back with the game.", GameSettings.MuteBehind, on => GameSettings.MuteBehind = on));
            if (!HasDesk || soundPanel?.Q("settings-language-heading") is not { } before) return;

            var messages = new VisualElement { name = "settings-desk-messages" };
            messages.Add(Heading("WINDOWS MESSAGES"));
            var single = new List<VisualElement>();
            var all = Switch("settings-windows-messages", "Show Windows messages", "A small message when another window is in front. One a minute at most.", DeskSettings.Messages, on =>
            {
                DeskSettings.Messages = on;
                foreach (var one in single) one.SetEnabled(on);
            });
            messages.Add(all);
            foreach (var (kind, name, label, tooltip) in DeskSwitches)
            {
                var one = Switch(name, label, tooltip, DeskSettings.Wants(kind), on => DeskSettings.SetWants(kind, on));
                one.AddToClassList("settings-desk__one");
                one.SetEnabled(DeskSettings.Messages);
                single.Add(one);
                messages.Add(one);
            }
            before.parent.Insert(before.parent.IndexOf(before), messages);

            soundPanel.Q("settings-taskbar-level")?.RemoveFromHierarchy();
            if (WindowsDesk.Available && soundPanel.Q("settings-item-notifications") is { } neighbour)
                neighbour.parent.Insert(neighbour.parent.IndexOf(neighbour) + 1, Switch("settings-taskbar-level", "Show my level on the taskbar icon",
                    "The level of the skill that runs, in a ring that fills up to the next level.", DeskSettings.LevelOnTaskbar, on => DeskSettings.LevelOnTaskbar = on));

            static Label Heading(string text)
            {
                var heading = new Label(text);
                heading.AddToClassList("settings-panel__section");
                return heading;
            }
            static Toggle Switch(string name, string label, string tooltip, bool on, Action<bool> changed)
            {
                var toggle = new Toggle(label) { name = name, tooltip = tooltip, value = on };
                toggle.AddToClassList("settings-panel__toggle");
                toggle.RegisterValueChangedCallback(e => changed(e.newValue));
                return toggle;
            }
        }

        private void BindDesk(GameSession session)
        {
            UnbindDesk();
            deskSession = session;
            session.Combat.Died += OnDeskDied;
            session.Farming.Ripened += OnDeskRipe;
            session.GearFound += OnDeskFind;
            session.Companions.Found += OnDeskCompanion;
            session.Inventory.Changed += OnDeskItem;
            session.Combat.ArrowsOut += OnDeskArrows;
        }

        private void UnbindDesk()
        {
            if (deskSession == null) return;
            deskSession.Combat.Died -= OnDeskDied;
            deskSession.Farming.Ripened -= OnDeskRipe;
            deskSession.GearFound -= OnDeskFind;
            deskSession.Companions.Found -= OnDeskCompanion;
            deskSession.Inventory.Changed -= OnDeskItem;
            deskSession.Combat.ArrowsOut -= OnDeskArrows;
            deskSession = null;
            deskPartyBoss = null;
        }

        private static void DeskSay(DeskNews kind, string text, bool legendary = false, string title = null)
        {
            if (GameSettings.Place != WindowPlace.Front) DeskHost.Instance?.Messages.Add(kind, text, Time.realtimeSinceStartupAsDouble, legendary, title);
        }

        private void OnDeskDied(long lost, string skill) => DeskSay(DeskNews.WorkStopped, $"You fell in the fight against {ItemCatalog.InText(deskSession.Combat.CurrentEnemy?.DisplayName) ?? "an enemy"}.");
        private void OnDeskRipe(IReadOnlyList<FarmingCropDefinition> crops) =>
            DeskSay(DeskNews.CropsReady, (crops.Count == 1 ? $"Your {crops[0].DisplayName} is ripe." : $"{crops.Count} plots are ripe.") + " Harvest and plant again.");
        private void OnDeskFind(ItemDefinition item) { if (item.GearRarity == GearRarity.Legendary) DeskSay(DeskNews.BigFind, $"Legendary: {item.DisplayName}.", legendary: true); }
        private static void OnDeskCompanion(Companion pet) => DeskSay(DeskNews.BigFind, $"{pet.Name} the {pet.Kind} joined you.", title: "A new companion");

        // Only while the player fights alone: with friends and in the tower they look at the fight.
        private void OnDeskArrows(ItemDefinition last)
        {
            if (deskSession.Combat.IsActive) DeskSay(DeskNews.WorkStopped, $"Your {(last.IsBoltAmmo ? "bolts" : "arrows")} ran out. The fight goes on, but you do half the damage.", title: last.IsBoltAmmo ? "No bolts left" : "No arrows left");
        }

        private void OnDeskItem(string itemId, long count)
        {
            if (count > 0 || !deskSession.Combat.IsActive || deskSession.Equipment.GetItemId("combat", EquipmentSlot.Potion) != itemId) return;
            string next = deskSession.Combat.NextPotion?.DisplayName, weak = deskSession.Combat.PotionTooWeak && !deskSession.Combat.CanBeCrushedHere ? ", but they are too weak there" : "";
            DeskSay(DeskNews.WorkStopped, $"Your {database.FindItem(itemId)?.DisplayName}s ran out. The fight goes on {(next != null ? $"with your {next}s{weak}" : "without them")}.", title: next != null ? "Other potions now" : "No potions left");
        }

        /// <summary>A call from the party, once for each boss as long as it goes on.</summary>
        private void DeskParty(PartyCall call)
        {
            string boss = call?.Boss.Id;
            if (boss == deskPartyBoss) return;
            deskPartyBoss = boss;
            if (call != null) DeskSay(DeskNews.FriendsFight, $"{PlainNames(call.Title)}.");
        }
    }
}
