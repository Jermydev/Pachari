using System;
using System.Linq;
using Pachari.Game;
using Pachari.Items;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The beginner tips: a small box beside the thing a tip is about, with "Got it" and "Skip tips".
    /// It waits for the player to do what the tip says, never covers the thing it points at or a page title (see
    /// GuidePlacement), and only its two buttons take clicks.
    /// </summary>
    public partial class MainScreenController
    {
        private const float GuideBoxWidth = 300f, GuideBoxHeight = 126f, GuideDelaySeconds = 1.2f;
        private const float GuideBarWidth = 420f, GuideBarLeast = 240f, GuideBarGap = 8f, GuideFrameRoom = 4f, GuideBlinkSeconds = .8f, GuideLookSeconds = 1f;
        private VisualElement guideBox, guideArrow, guideFrame;
        private Label guideText, guideCount;
        private Button guideGotIt;
        private float guideNextCheck, guideShowAfter;
        private int guideShownStep = -1;
        private float guideRealHeight; // as it was last drawn: a hidden box has none
        private Button settingsGuideButton;

        private void SetupGuide(VisualElement root)
        {
            guideBox?.RemoveFromHierarchy();
            guideFrame?.RemoveFromHierarchy();
            guideFrame = new VisualElement { name = "guide-frame", pickingMode = PickingMode.Ignore };
            guideFrame.AddToClassList("guide-frame");
            guideFrame.style.display = DisplayStyle.None;
            root.Add(guideFrame);
            guideBox = new VisualElement { name = "guide-tip", pickingMode = PickingMode.Ignore };
            guideBox.AddToClassList("guide-tip");
            guideText = new Label { pickingMode = PickingMode.Ignore };
            guideText.AddToClassList("guide-tip__text");
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.AddToClassList("guide-tip__row");
            guideCount = new Label { pickingMode = PickingMode.Ignore };
            guideCount.AddToClassList("guide-tip__count");
            guideGotIt = new Button(() => currentSession?.Guide.Advance()) { text = "Got it" };
            guideGotIt.AddToClassList("button");
            guideGotIt.AddToClassList("guide-tip__button");
            var skip = new Button(() => currentSession?.Guide.Skip()) { text = "Skip tips" };
            skip.AddToClassList("button");
            skip.AddToClassList("guide-tip__button");
            row.Add(guideCount);
            row.Add(guideGotIt);
            row.Add(skip);
            guideArrow = new VisualElement { pickingMode = PickingMode.Ignore };
            guideArrow.AddToClassList("guide-tip__arrow");
            guideBox.Add(guideArrow);
            guideBox.Add(guideText);
            guideBox.Add(row);
            guideBox.style.display = DisplayStyle.None;
            root.Add(guideBox);

            // Settings: tips can be started again.
            settingsGuideButton?.RemoveFromHierarchy(); // the screen can be set up again on the same root
            settingsGuideButton = new Button(() => { GameSettings.Tutorials = true; settingsHelpToggle?.SetValueWithoutNotify(true); currentSession?.Guide.Start(); guideShownStep = -1; HelpSeen.Forget(); ShowNotice("Beginner tips and help are back."); })
                { text = "Show beginner tips again" };
            settingsGuideButton.AddToClassList("button");
            settingsGuideButton.AddToClassList("settings-panel__guide-button");
            var anchor = itemNotificationsToggle ?? root.Q<Toggle>("settings-item-notifications");
            if (anchor?.parent != null) anchor.parent.Insert(anchor.parent.IndexOf(anchor) + 1, settingsGuideButton);
        }

        // Called from Update; the checks run about five times a second.
        private void TickGuide()
        {
            if (guideBox == null || Time.unscaledTime < guideNextCheck) return;
            if (selected != null && RaidFighter.Styles.Contains(selected.Id)) guideFightPage = selected.Id;
            guideNextCheck = Time.unscaledTime + 0.2f;
            var guide = currentSession?.Guide;
            var tip = guide?.Current;
            if (tip?.Id == "help" && IsHelpOpen) { guide.Advance(); return; } // its window lies over the page, so it is asked first
            if (tip == null) { HideGuide(); return; }
            // With tutorials off nothing shows, but what the player does still counts, so only what is left comes back.
            if (!GameSettings.Tutorials) { HideGuide(); if (GuideDone(tip.Id)) guide.Advance(); return; }
            if (IsGuideQuiet) { HideGuide(); return; }
            if (GuideDone(tip.Id))
            {
                guide.Advance();
                guideShowAfter = Time.unscaledTime + GuideDelaySeconds;
                HideGuide();
                return;
            }
            if (Time.unscaledTime < guideShowAfter || !GuideReady(tip.Id)) { HideGuide(); return; }
            var target = tip.Target == GuideTarget.Nothing ? null : ResolveGuideTarget(tip.Target);
            if (tip.Target != GuideTarget.Nothing && (target == null || !LivelyTouches.IsShown(target) || target.worldBound.width < 1f || float.IsNaN(target.worldBound.x))) { HideGuide(); return; }
            PlaceGuide(tip, guide.Step, target);
            PlaceNotice(); // a line may stand where the tip came
        }

        // While a pop-up has the screen, on the phone layout, before the story has begun, and beside somebody in the town who talks.
        private bool IsGuideQuiet => phoneLayout || currentSession.Fire.PrologueWaits || IsPageCovered() || town?.Visible == true && IsVisiting
            || soundPanel != null && soundPanel.resolvedStyle.display != DisplayStyle.None && soundPanel.worldBound.width > 0;

        // A window lies over the page, so a tip about the page would only cover it.
        private bool IsPageCovered()
        {
            if (guideWindowsOf != uiRoot) { guideWindowsOf = uiRoot; guideWindows = uiRoot.Query(className: "modal").ToList(); }
            foreach (var window in guideWindows) if (window.panel != null && IsShown(window)) return true;
            if (tradeWindow?.panel != null && IsShown(tradeWindow)) return true; // the camp trade covers the page too, and is no "modal"
            // These come and go, so the list above does not know them: the pet, the end of an act, the pages of the records.
            foreach (var child in uiRoot.Children()) if (child.ClassListContains("records-shade") || child != guideBox && child.ClassListContains("modal") && IsShown(child)) return true;
            return false;
        }
        private VisualElement guideWindowsOf;
        private System.Collections.Generic.List<VisualElement> guideWindows;

        private void HideGuide()
        {
            if (guideBox != null && guideBox.style.display != DisplayStyle.None) guideBox.style.display = DisplayStyle.None;
            if (guideFrame != null) guideFrame.style.display = DisplayStyle.None;
            guideShownStep = -1;
        }

        // What the player has to do for a tip to count as done. Tips with no action wait for "Got it".
        private bool GuideDone(string id)
        {
            switch (id)
            {
                case "tree": return runner?.Current != null || combat != null && combat.IsActive;
                case "bank": return bank != null && bank.Visible;
                case "sell": return currentSession != null && (currentSession.HasSold || inventory.Marks.AutoSellIds.Any());
                case "quest": return IsShown(questView);
                case "weapon": return ArmedStyle != null;
                case "fight": return combat != null && combat.IsActive;
                case "gear": return equipment != null && equipment.All.Any(entry => ItemDefinition.IsBodyArmour(entry.slot) && RaidFighter.Styles.Contains(entry.skillId));
                default: return false;
            }
        }

        /// <summary>The fighting style the player has a weapon for, the one on the screen first; null with bare hands.</summary>
        private string ArmedStyle => RaidFighter.Styles.OrderBy(style => selected != null && selected.Id == style ? 0 : 1)
            .FirstOrDefault(style => !string.IsNullOrEmpty(equipment?.GetItemId(style, EquipmentSlot.Tool)));

        /// <summary>The fighting page to go back to for a weapon: the one a weapon in the bank is for, else the one looked at last.</summary>
        private string StyleToArm => WeaponWaitsFor ?? guideFightPage;
        private string WeaponWaitsFor => RaidFighter.Styles.FirstOrDefault(style => inventory.Slots.Any(id =>
            database.FindItem(id) is { CombatPower: > 0 } item && item.EquipmentSkillId == style && item.Fits(style, EquipmentSlot.Tool)));
        private string guideFightPage = "melee";

        private string GuideWords(GuideTip tip) =>
            tip.Id == "weapon" && WeaponWaitsFor is { } style && database.Get(style) is { } skill ? BeginnerGuide.WeaponWaits(skill.DisplayName) : tip.Text;

        // When a tip makes sense to show: the thing it is about must be on screen.
        private bool GuideReady(string id)
        {
            switch (id)
            {
                case "gear": case "potion": return selected != null && IsCombatSkill(selected.Id);
                case "weapon": return selected == null || !IsCraftingSkill(selected) || WeaponWaitsFor != null; // at the bench the player is doing it
                // These are about the bank and the quests, not about the fight you are watching: they wait until you look at another page.
                case "bank": case "sell": case "quest": return !(IsFightingNow && selected != null && IsCombatSkill(selected.Id));
                default: return true;
            }
        }

        private VisualElement ResolveGuideTarget(GuideTarget target)
        {
            switch (target)
            {
                case GuideTarget.FirstTree: return IsTreeShown ? actionList[0] : RowOf("woodcutting");
                case GuideTarget.BankIcon: return bankRow;
                // The first sell button once an item is picked, the first item before that and when a quest asks for the one picked, the Bank icon from anywhere else.
                case GuideTarget.SellButtons:
                    return bank == null || !bank.Visible ? bankRow : uiRoot.Q("bank-sell-panel").resolvedStyle.display != DisplayStyle.None && !currentSession.Quests.Wants(bank.PickedId) ? uiRoot.Q("bank-sell-choices").Q<Button>()
                        : SlotToSell() ?? uiRoot.Q("bank-item-name");
                case GuideTarget.QuestsIcon: return questRow;
                case GuideTarget.NextGear: return IsFightPage && !IsClassPageShown ? nextGearBox : RowOf(StyleToArm);
                // First to the page of the weapon, there to the button. With bare hands the box that helps to a weapon.
                case GuideTarget.FirstFight: return ArmedStyle is not { } style ? ResolveGuideTarget(GuideTarget.NextGear)
                    : IsFightPage && !IsClassPageShown && selected.Id == style ? combatPanel?.WayTo(BeginnerGuide.FirstAreaId, BeginnerGuide.FirstEnemyId) ?? uiRoot?.Q("combat-stage-open-encounters") : RowOf(style);
                case GuideTarget.HelpButton: return helpMarks.Select(m => m.button).FirstOrDefault(LivelyTouches.IsShown);
                case GuideTarget.PotionSlot: return uiRoot?.Q("combat-equipment-slots");
                default: return null;
            }
        }

        private VisualElement SlotToSell()
        {
            var gathered = BeginnerGuide.FirstToSell(currentSession, database);
            for (var part = gathered == null ? null : bank.IconOf(gathered.Id); part != null; part = part.parent) if (part.ClassListContains("bank-slot")) return part;
            return null;
        }

        private VisualElement RowOf(string skillId) => IsCombatSkill(skillId) ? PlaceOfClass(skillId) : rows.TryGetValue(skillId, out var row) ? row.Root : null;
        private bool IsTreeShown => selected?.Id == "woodcutting" && actionList != null && actionList.childCount > 0 && LivelyTouches.IsShown(actionList[0]);
        private bool IsFightPage => selected != null && IsCombatSkill(selected.Id) && LivelyTouches.IsShown(uiRoot?.Q("combat-stage"));

        private static readonly GuideSide[] BesideIt = { GuideSide.Right, GuideSide.Left, GuideSide.Below }, UnderIt = { GuideSide.Below, GuideSide.Right, GuideSide.Left },
            OverIt = { GuideSide.Above, GuideSide.Right }, RightOfIt = { GuideSide.Right };

        // Puts the box beside what it is about, with a frame round that thing and an arrow where there is room for one.
        private void PlaceGuide(GuideTip tip, int step, VisualElement target)
        {
            var panel = uiRoot.worldBound;
            string words = GuideWords(tip);
            if (guideText.text != words) guideText.text = words;
            if (guideShownStep != step)
            {
                guideCount.text = currentSession.Guide.CountText;
                guideBox.style.display = DisplayStyle.Flex;
                guideFrame.BringToFront();
                guideBox.BringToFront();
                guideShownStep = step;
            }
            // In the bar the box is lower, so its height there says nothing about the room it needs beside a thing.
            bool wasInBar = guideBox.ClassListContains("guide-tip--bar");
            if (guideBox.resolvedStyle.height > 1) guideRealHeight = guideBox.resolvedStyle.height;
            float real = guideRealHeight > 1 ? guideRealHeight : GuideBoxHeight, height = wasInBar ? GuideBoxHeight : Mathf.Max(GuideBoxHeight, real);
            SetDisplay(guideFrame, target != null);
            // The free part of the top bar is the one place where the box hides nothing. It goes there for the bar's own buttons, for a
            // tip about nothing on the screen, in the bank, and whenever there is no free place beside the thing.
            var free = FreePartOfTopBar();
            bool barHasRoom = free != null && free.Value.width >= GuideBarLeast + GuideBarGap * 2;
            bool inBar = barHasRoom && (target == null || target == bankRow || target == questRow || target == combatRow || tip.Target == GuideTarget.SellButtons
                || GuidePlacement.FreeBeside(OnPanel(target), new Vector2(GuideBoxWidth, height), panel.size, SidesFor(tip, target), KeepClearOf(target)) == null);
            guideBox.EnableInClassList("guide-tip--bar", inBar);
            if (inBar)
            {
                float width = Mathf.Min(GuideBarWidth, free.Value.width - GuideBarGap * 2);
                PutGuide(new Rect(free.Value.x + GuideBarGap, Mathf.Max(4f, free.Value.center.y - real / 2), width, real));
                SetArrow(null, 0, real);
                if (target != null) FrameGuideTarget(OnPanel(FramedPart(tip, target)));
                return;
            }
            if (target == null)
            {
                PutGuide(new Rect((panel.width - GuideBoxWidth) * 0.5f, 96f, GuideBoxWidth, height));
                SetArrow(null, 0, height);
                return;
            }
            var thing = OnPanel(target);
            FrameGuideTarget(OnPanel(FramedPart(tip, target)));
            var size = new Vector2(GuideBoxWidth, height);
            var place = GuidePlacement.PlaceFree(thing, size, panel.size, SidesFor(tip, target), KeepClearOf(target));
            // The first tip points at the skill list from every page. Where it would lie on that page, it waits for its own.
            if (place == null && tip.Target == GuideTarget.FirstTree && !IsTreeShown) { HideGuide(); guideShowAfter = Time.unscaledTime + GuideDelaySeconds; return; }
            var spot = place ?? GuidePlacement.Place(thing, size, panel.size, SidesFor(tip, target), KeepClearOf(target));
            PutGuide(spot.Box);
            SetArrow(spot.Arrow == null ? null : spot.Side, spot.Arrow ?? 0, height);
        }

        // The box stands beside all the slots, the frame goes round the one it is about.
        private static VisualElement FramedPart(GuideTip tip, VisualElement target) =>
            tip.Target == GuideTarget.PotionSlot && target.Q(className: "combat-equipment-slot--potion") is { } slot ? slot : target;

        private GuideSide[] SidesFor(GuideTip tip, VisualElement target) =>
            target == bankRow || target == questRow || target == combatRow || target.ClassListContains("class-button") || tip.Target == GuideTarget.FirstTree && IsTreeShown || tip.Target == GuideTarget.HelpButton ? UnderIt
                : target.name is "combat-stage-open-encounters" or "enemy-fight" ? OverIt : target.ClassListContains("place-tile") || target.ClassListContains("back-to-places") ? UnderIt : target == nextGearBox || tip.Target == GuideTarget.PotionSlot ? RightOfIt : BesideIt;

        private void FrameGuideTarget(Rect thing)
        {
            guideFrame.style.left = thing.x - GuideFrameRoom;
            guideFrame.style.top = thing.y - GuideFrameRoom;
            guideFrame.style.width = thing.width + GuideFrameRoom * 2;
            guideFrame.style.height = thing.height + GuideFrameRoom * 2;
            guideFrame.EnableInClassList("guide-frame--bright", !GameSettings.ScreenEffects || Mathf.FloorToInt(Time.unscaledTime / GuideBlinkSeconds) % 2 == 0);
        }

        private void PutGuide(Rect box)
        {
            guideBox.style.left = box.x;
            guideBox.style.top = box.y;
            guideBox.style.width = box.width;
        }

        private Rect OnPanel(VisualElement element)
        {
            var box = element.worldBound;
            box.position -= uiRoot.worldBound.position;
            return box;
        }

        // Between the last button on the left of the top bar and the first one on the right.
        private Rect? FreePartOfTopBar()
        {
            var left = uiRoot.Q("header-nav")?.Children().Where(LivelyTouches.IsShown).ToList();
            var right = uiRoot.Q(className: "header__right")?.Children().Where(e => LivelyTouches.IsShown(e) && e.worldBound.width > 1f).ToList();
            if (left == null || right == null || left.Count == 0 || right.Count == 0 || uiRoot.Q("header") is not { } header) return null;
            var bar = OnPanel(header);
            return Rect.MinMaxRect(left.Max(e => OnPanel(e).xMax), bar.y, right.Min(e => OnPanel(e).x), bar.yMax);
        }

        // What a tip never lies on: the skills, the title and the line under it, the buttons of the page and of the top bar, the two
        // fighters, your health in a fight and what it says, the rod and the bait. Of a list it is the first choice.
        private static readonly System.Collections.Generic.HashSet<string> GuideClearNames = new() { "skill-list", "detail-description", "camp-note", "town-note", "equipment-toggle", "skill-mastery-button", "skill-bonus-button",
            "bank-slots", "bank-value", "bank-more", "bank-tabs", "bank-search", "bank-sort", "shop-line", "shop-categories", "special-bar", "combat-stage-open-encounters", "combat-stage-pause", "enemy-fight" };
        private static readonly System.Collections.Generic.HashSet<string> GuideClearClasses = new() { "detail__name", "side-view__intro", "help-mark", "combat-health-card", "combat-scene__pace",
            "nav-tile", "skill-row", "class-button", "enemy-row", "combat-scene__fighter", "combat-scene__enemy", "shop-tabgroup", "shop-card", "upgrade-row", "quest-card", "quest-tab", "fishing__gear" };
        private static readonly System.Collections.Generic.HashSet<string> GuideClearFirst = new() { "bounty-card", "achievement-card", "action-card",
            "combat-area-choice", "enemy-card", "fishing-area", "farm-plot" };
        private readonly System.Collections.Generic.List<Rect> guideClear = new();
        private readonly System.Collections.Generic.List<VisualElement> guideClearOf = new();
        private readonly System.Collections.Generic.HashSet<string> guideClearHas = new();
        private int guideClearStep = -1;
        private float guideClearUntil;

        private System.Collections.Generic.List<Rect> KeepClearOf(VisualElement target)
        {
            if (Time.unscaledTime >= guideClearUntil || guideClearStep != guideShownStep || guideClearOf.Any(e => e.panel == null))
            {
                guideClearStep = guideShownStep;
                guideClearUntil = Time.unscaledTime + GuideLookSeconds; // another page may be open by then
                guideClearOf.Clear();
                guideClearHas.Clear();
                CollectClear(uiRoot);
                if (uiRoot.Q(className: "header__right") is { } right) guideClearOf.AddRange(right.Children());
            }
            guideClear.Clear();
            foreach (var element in guideClearOf)
                if (element != target && !element.Contains(target) && element.worldBound.width > 1f && LivelyTouches.IsShown(element)) guideClear.Add(OnPanel(element));
            return guideClear;
        }

        private void CollectClear(VisualElement parent)
        {
            foreach (var element in parent.Children())
            {
                if (element.resolvedStyle.display == DisplayStyle.None || element == guideBox || element == guideFrame) continue;
                if (GuideClearNames.Contains(element.name)) guideClearOf.Add(element);
                foreach (string type in element.GetClasses())
                    if (GuideClearClasses.Contains(type) || GuideClearFirst.Contains(type) && guideClearHas.Add(type)) { guideClearOf.Add(element); break; }
                CollectClear(element);
            }
        }

        private void SetArrow(GuideSide? side, float along, float height)
        {
            SetDisplay(guideArrow, side != null);
            if (side == null) return;
            // The arrow sits on the edge of the box that faces the thing.
            guideArrow.EnableInClassList("guide-tip__arrow--left", side == GuideSide.Right);
            guideArrow.EnableInClassList("guide-tip__arrow--right", side == GuideSide.Left);
            guideArrow.EnableInClassList("guide-tip__arrow--top", side == GuideSide.Below);
            guideArrow.EnableInClassList("guide-tip__arrow--bottom", side == GuideSide.Above);
            guideArrow.style.left = side == GuideSide.Right ? -8f : side == GuideSide.Left ? GuideBoxWidth - 8f : along - 8f;
            guideArrow.style.top = side == GuideSide.Below ? -8f : side == GuideSide.Above ? height - 10f : along - 8f;
        }
    }
}
