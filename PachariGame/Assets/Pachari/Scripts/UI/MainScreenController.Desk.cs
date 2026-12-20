using System;
using System.Collections.Generic;
using Pachari.Desk;
using Pachari.Game;
using Pachari.Items;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The screen's side of the Windows messages and the icon by the clock: what is worth a message, the switches in the
    /// settings, and the window that explains the icon the first time. DeskHost and ClockIcon do the rest.
    /// </summary>
    public partial class MainScreenController
    {
        private static readonly (DeskNews kind, string name, string label, string tooltip)[] DeskSwitches =
        {
            (DeskNews.WorkStopped, "settings-message-work", "My work stopped", "No materials, goal reached, bank full, potions gone, or you fell."),
            (DeskNews.CropsReady, "settings-message-crops", "Crops are in", "At most every half hour."),
            (DeskNews.BigFind, "settings-message-finds", "A legendary find or a new companion", "A legendary find never waits."),
            (DeskNews.FriendsFight, "settings-message-friends", "Friends start a raid or dungeon", "Friends in your camp are ready or fighting."),
        };

        private GameSession deskSession;
        private VisualElement clockIconWindow;
        private string deskPartyBoss, deskTip;
        private float deskNextTip;
        private bool IsClockIconOpen => clockIconWindow != null;

        private static bool HasDesk => Application.platform is RuntimePlatform.WindowsPlayer or RuntimePlatform.WindowsEditor;

        private void SetupDesk()
        {
            CloseClockIcon();
            foreach (string old in new[] { "settings-desk-messages", "settings-desk-icon" }) soundPanel?.Q(old)?.RemoveFromHierarchy();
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

            var icon = new VisualElement { name = "settings-desk-icon" };
            icon.Add(Heading("ICON BY THE CLOCK"));
            var quit = new Button(() => DeskHost.Instance?.QuitReally()) { text = "Quit the game now", name = "settings-quit" };
            icon.Add(Switch("settings-clock-icon", "Closing the window hides the game", "The game goes on as a small icon next to the Windows clock. Click the icon to come back.", DeskSettings.ClockIcon, on =>
            {
                DeskSettings.ClockIcon = on;
                DeskHost.RefreshIcon();
                SetDisplay(quit, on);
            }));
            quit.AddToClassList("button");
            quit.AddToClassList("settings-desk__quit");
            SetDisplay(quit, DeskSettings.ClockIcon);
            icon.Add(quit);
            before.parent.Insert(before.parent.IndexOf(before), icon);

            if (DeskHost.Instance == null) return;
            DeskHost.Instance.Explain = ShowClockIcon;
            if (ClockIcon.Available) ClockIcon.SetPicture(PictureForWindows(campIcon));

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
            session.Farming.Harvested += OnDeskHarvest;
            session.GearFound += OnDeskFind;
            session.Companions.Found += OnDeskCompanion;
            session.Inventory.Changed += OnDeskItem;
        }

        private void UnbindDesk()
        {
            if (deskSession == null) return;
            deskSession.Combat.Died -= OnDeskDied;
            deskSession.Farming.Harvested -= OnDeskHarvest;
            deskSession.GearFound -= OnDeskFind;
            deskSession.Companions.Found -= OnDeskCompanion;
            deskSession.Inventory.Changed -= OnDeskItem;
            deskSession = null;
            deskPartyBoss = null;
        }

        private static void DeskSay(DeskNews kind, string text, bool legendary = false, string title = null)
        {
            if (GameSettings.Place != WindowPlace.Front) DeskHost.Instance?.Messages.Add(kind, text, Time.realtimeSinceStartupAsDouble, legendary, title);
        }

        private void OnDeskDied(long lost, string skill) => DeskSay(DeskNews.WorkStopped, $"You fell in the fight against {deskSession.Combat.CurrentEnemy?.DisplayName ?? "an enemy"}.");
        private void OnDeskHarvest(string itemId, long amount) => DeskSay(DeskNews.CropsReady, $"{amount:N0} × {database.FindItem(itemId)?.DisplayName} harvested.");
        private void OnDeskFind(ItemDefinition item) { if (item.GearRarity == GearRarity.Legendary) DeskSay(DeskNews.BigFind, $"Legendary: {item.DisplayName}.", legendary: true); }
        private static void OnDeskCompanion(Companion pet) => DeskSay(DeskNews.BigFind, $"{pet.Name} the {pet.Kind} joined you.", title: "A new companion");

        private void OnDeskItem(string itemId, long count)
        {
            if (count > 0 || !deskSession.Combat.IsActive || deskSession.Equipment.GetItemId("combat", EquipmentSlot.Potion) != itemId) return;
            DeskSay(DeskNews.WorkStopped, $"Your {database.FindItem(itemId)?.DisplayName} ran out. The fight goes on without them.", title: "No potions left");
        }

        /// <summary>A call from the party, once for each boss as long as it goes on.</summary>
        private void DeskParty(PartyCall call)
        {
            string boss = call?.Boss.Id;
            if (boss == deskPartyBoss) return;
            deskPartyBoss = boss;
            if (call != null) DeskSay(DeskNews.FriendsFight, $"{PlainNames(call.Title)}.");
        }

        /// <summary>What the icon says when the mouse is on it.</summary>
        private void TickDesk()
        {
            if (!ClockIcon.IsShown || Time.unscaledTime < deskNextTip) return;
            deskNextTip = Time.unscaledTime + 5f;
            var work = currentSession != null ? RunningWork() : null;
            var goal = work != null ? currentSession.WorkGoals.For(work.Id) : null;
            string tip = "Pachari: " + (work == null ? "nothing is running" : goal == null ? work.Name : $"{work.Name}, {GoalText(goal)}");
            if (tip == deskTip) return;
            deskTip = tip;
            ClockIcon.SetTip(tip);
        }

        // ---- The first time the window closes ----

        private void CloseClockIcon()
        {
            clockIconWindow?.RemoveFromHierarchy();
            clockIconWindow = null;
        }

        private void ShowClockIcon()
        {
            CloseClockIcon();
            HideEquipmentTooltip();
            var shade = clockIconWindow = RecordElement(uiRoot, new VisualElement { name = "clock-icon-window" }, "shade");
            var panel = RecordElement(shade, new VisualElement(), "panel");
            panel.AddToClassList("clock-icon-panel");
            var header = RecordElement(panel, new VisualElement(), "header");
            RecordLabel(header, "The game goes on", "title");
            RecordButton(header, "Close", CloseClockIcon).name = "clock-icon-close";
            var row = Div("clock-icon-panel__row");
            var picture = new Image { image = campIcon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            picture.AddToClassList("clock-icon-panel__picture");
            row.Add(picture);
            row.Add(Words("Closing the window hides the game as this small icon next to the Windows clock. Your work goes on. Click the icon to come back.\n\nYou do not see it? Click the small arrow next to the clock.", "clock-icon-panel__text"));
            panel.Add(row);
            var buttons = Div("clock-icon-panel__buttons");
            var hide = PanelButton("Hide the game", () => { CloseClockIcon(); DeskHost.Instance?.Hide(); }, "clock-icon-hide");
            hide.AddToClassList("button--primary");
            buttons.Add(hide);
            buttons.Add(PanelButton("Quit really", () => DeskHost.Instance?.QuitReally(), "clock-icon-quit"));
            panel.Add(buttons);
            hide.schedule.Execute(() => hide.Focus()).StartingIn(50);
        }

        /// <summary>A picture of the game as Windows wants it: a small PNG. The textures themselves can't be read.</summary>
        private static byte[] PictureForWindows(Texture2D source)
        {
            if (source == null) return null;
            const int size = 32;
            var target = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var before = RenderTexture.active;
            Graphics.Blit(source, target);
            RenderTexture.active = target;
            var copy = new Texture2D(size, size, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(target);
            byte[] png = copy.EncodeToPNG();
            Destroy(copy);
            return png;
        }
    }
}
