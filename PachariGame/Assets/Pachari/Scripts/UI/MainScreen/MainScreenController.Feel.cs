using System;
using System.Linq;
using Pachari.Audio;
using Pachari.Game;
using Pachari.Items;
using Pachari.Online;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>How the screens respond to the player: help texts on hover, movement and small sounds, for every screen at once.</summary>
    public partial class MainScreenController
    {
        /// <summary>Greys a button out with the reason in its hover box; null means it can be pressed (then the box says what it does, if given).</summary>
        internal static void Allow(Button button, string whyNot, string whatItDoes = null)
        {
            button.SetEnabled(whyNot == null);
            button.tooltip = whyNot ?? whatItDoes ?? "";
        }

        /// <summary>"You need 1,200 more gold.", or null when there is enough.</summary>
        private string GoldShort(long price) => currentSession.Gold >= price ? null : $"You need {price - currentSession.Gold:N0} more gold.";

        private HoverBox hoverBox;
        private UiFeel feel;
        private VisualElement feelRoot;

        private void SetupFeel(VisualElement root)
        {
            if (feelRoot != root)
            {
                feelRoot = root;
                hoverBox = new HoverBox(root, IsItemOrSkillBoxOpen);
                feel = new UiFeel(root);
                // Windows sit at the top, menus on the main screen, and the screens themselves in its body.
                feel.Watch(root, true);
                feel.Watch(root.Q("root"), true);
                feel.Watch(mainScreen, true);
                feel.Watch(mainScreen?.Q(className: "body"), false);
                feel.Clicked += OnAnythingClicked;
                feel.Settled += OnClickSettled;
                feel.Refused += _ => SoundEffects.PlayCue(Cue.Error);
                feel.Hovered += OnAnythingHovered;
                root.RegisterCallback<ChangeEvent<bool>>(e => { if (e.target is Toggle) WantCue(e.newValue ? Cue.SwitchOn : Cue.SwitchOff); });
            }
            GameSettings.ScreenEffectsChanged -= ApplyScreenEffects;
            GameSettings.ScreenEffectsChanged += ApplyScreenEffects;
            GameSettings.ShowEverythingChanged -= OnShowEverythingChanged;
            GameSettings.ShowEverythingChanged += OnShowEverythingChanged;
            ApplyScreenEffects();
        }

        private void ApplyScreenEffects()
        {
            if (feel != null) feel.Moving = GameSettings.ScreenEffects;
        }

        // "Show everything" was switched: what stands on the screen changes at once. A page that is opened later asks for itself.
        private void OnShowEverythingChanged()
        {
            FrameHeader();
            RedrawCards();
            ForgetShopVisit();
            RefreshOpenShop();
        }

        private void RedrawCards()
        {
            if (currentSession == null || selected == null || !IsShown(skillDetailHost)) return;
            BuildActionCards();
            PlaceBestXp();
            PlaceContentToasts(); // with large cards there is no card at the right to stand beside
        }

        /// <summary>Opens or closes a drop-down menu; a closing one fades out first. "set" does the real work.</summary>
        private void FadeMenu(VisualElement menu, bool open, Action<bool> set)
        {
            if (feel == null || menu == null) { set(open); return; }
            if (open) { feel.Stay(menu); set(true); }
            else if (IsShown(menu)) feel.Leave(menu, () => set(false));
            else set(false);
        }

        private bool IsFadingOut(VisualElement menu) => feel != null && feel.IsLeaving(menu);

        private void ClearFeelHooks()
        {
            GameSettings.ScreenEffectsChanged -= ApplyScreenEffects;
            GameSettings.ShowEverythingChanged -= OnShowEverythingChanged;
        }

        private void OnAnythingClicked(ClickKind kind, VisualElement target)
        {
            // Going from one skill to another keeps the same screen open, so its contents fade in instead.
            if (kind == ClickKind.Card && target.ClassListContains("skill-row") && !target.ClassListContains("nav-tile")) feel.Soften(skillDetail);
        }

        private bool IsItemOrSkillBoxOpen() =>
            equipmentTooltip?.style.display == DisplayStyle.Flex || skillHoverTooltip?.style.display == DisplayStyle.Flex;

        // ---- one sound for each click --------------------------------------------------------------

        // What the click turned out to do, told by the game's own events. Beats the plain click.
        private Cue? wantedCue;
        private GameSession feelSession;
        private long feelGold;
        private int feelWorn, feelPlanted, feelReady;

        /// <summary>The sound the click of this moment should make. The last one asked for wins, and only one is heard.</summary>
        private void WantCue(Cue cue)
        {
            if (feel == null) return;
            wantedCue = cue;
            feel.Settle();
        }

        // Things that also happen by themselves (a plot that plants itself again) only sound when the player did them.
        private bool PlayerJustActed => feel != null && Time.unscaledTime - feel.LastInput < 0.4f;

        private void OnClickSettled(ClickKind kind, VisualElement target, int windows)
        {
            var wanted = wantedCue;
            wantedCue = null;
            if (wanted == null && target != null && target.ClassListContains("sound-panel__toggle"))
                wanted = target.ClassListContains("sound-panel__toggle--off") ? Cue.SwitchOff : Cue.SwitchOn;
            if (wanted == null && (windows < 0 || kind == ClickKind.Close)) wanted = Cue.Close;
            if (wanted == null && windows > 0 && (kind != ClickKind.None || PlayerJustActed)) wanted = Cue.Open;
            if (wanted == null && kind == ClickKind.Tab) wanted = Cue.Tab;
            if (wanted != null && SoundEffects.PlayCue(wanted.Value)) return;
            if (kind != ClickKind.None) SoundEffects.PlayUi();
        }

        private static void OnAnythingHovered(VisualElement target)
        {
            // Lists of items would rattle: only buttons and the top bar tick.
            if (target is Button || target.ClassListContains("nav-tile")) SoundEffects.PlayHover();
        }

        private void BindFeelSounds(GameSession session)
        {
            UnbindFeelSounds();
            feelSession = session;
            feelGold = session.Gold;
            feelWorn = session.Equipment.All.Count();
            feelPlanted = PlantedPlots(session);
            feelReady = ReadyQuests(session);
            session.GoldChanged += OnFeelGold;
            session.Equipment.Changed += OnFeelEquipment;
            session.FoodBuffChanged += OnFeelMeal;
            session.Farming.Changed += OnFeelFarm;
            session.Town.ProgressChanged += OnFeelTown;
            session.Quests.Changed += OnFeelQuests;
            session.Bounties.Claimed += OnFeelBounty;
            session.Inventory.Marks.Changed += OnFeelMark;
        }

        private void UnbindFeelSounds()
        {
            var session = feelSession;
            if (session == null) return;
            feelSession = null;
            session.GoldChanged -= OnFeelGold;
            session.Equipment.Changed -= OnFeelEquipment;
            session.FoodBuffChanged -= OnFeelMeal;
            session.Farming.Changed -= OnFeelFarm;
            session.Town.ProgressChanged -= OnFeelTown;
            session.Quests.Changed -= OnFeelQuests;
            session.Bounties.Claimed -= OnFeelBounty;
            session.Inventory.Marks.Changed -= OnFeelMark;
        }

        private static int PlantedPlots(GameSession session)
        {
            int planted = 0;
            foreach (var plot in session.Farming.AllPlots) if (!string.IsNullOrEmpty(plot.cropId)) planted++;
            return planted;
        }

        private static int ReadyQuests(GameSession session) => session.Quests.GetReadyToClaim().Count();

        private void OnFeelGold(long gold)
        {
            // Selling has had its sound since before (OnCueTrade), so this is only for gold going out.
            if (gold < feelGold && PlayerJustActed) WantCue(Cue.Buy);
            feelGold = gold;
        }

        private void OnFeelEquipment(string skillId)
        {
            int worn = feelSession.Equipment.All.Count();
            if (PlayerJustActed) WantCue(worn < feelWorn ? Cue.Unequip : Cue.Equip);
            feelWorn = worn;
        }

        private void OnFeelMeal() { if (PlayerJustActed && feelSession.FoodBuffRemainingSeconds > 0) WantCue(Cue.Eat); }

        private void OnFeelFarm()
        {
            int planted = PlantedPlots(feelSession);
            if (planted > feelPlanted && PlayerJustActed) WantCue(Cue.Plant);
            feelPlanted = planted;
        }

        private void OnFeelTown(string building) { if (PlayerJustActed) WantCue(Cue.Donate); }

        private void OnFeelQuests()
        {
            int ready = ReadyQuests(feelSession);
            if (ready < feelReady && PlayerJustActed) WantCue(Cue.Claim);
            feelReady = ready;
        }

        private static void OnFeelChat(ChatSync.Line line) => SoundEffects.PlayCue(Cue.Chat);

        private static void OnFeelTradeDone() => SoundEffects.PlayCue(Cue.TradeDone);

        private void OnFeelBounty(Bounty bounty) { if (PlayerJustActed) WantCue(Cue.Claim); }
        private void OnFeelMark() { if (PlayerJustActed) WantCue(Cue.Pin); }
    }
}
