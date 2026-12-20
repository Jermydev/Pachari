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
    /// It waits for the player to do what the tip says, never covers the thing it points at, and
    /// only its two buttons take clicks.
    /// </summary>
    public partial class MainScreenController
    {
        private const float GuideBoxWidth = 300f, GuideBoxHeight = 112f, GuideGap = 14f, GuideDelaySeconds = 1.2f;
        private VisualElement guideBox, guideArrow;
        private Label guideText, guideCount;
        private Button guideGotIt;
        private float guideNextCheck, guideShowAfter;
        private int guideShownStep = -1;
        private Button settingsGuideButton;

        private void SetupGuide(VisualElement root)
        {
            guideBox?.RemoveFromHierarchy();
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
            settingsGuideButton = new Button(() => { currentSession?.Guide.Start(); guideShownStep = -1; HelpSeen.Forget(); ShowNotice("Beginner tips and help are back."); })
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
            guideNextCheck = Time.unscaledTime + 0.2f;
            var guide = currentSession?.Guide;
            var tip = guide?.Current;
            // Quiet while a pop-up has the screen, on the phone layout, and before a profile is open.
            bool quiet = tip == null || phoneLayout || IsPageCovered()
                || (soundPanel != null && soundPanel.resolvedStyle.display != DisplayStyle.None && soundPanel.worldBound.width > 0);
            if (quiet) { HideGuide(); return; }
            if (GuideDone(tip.Id))
            {
                guide.Advance();
                guideShowAfter = Time.unscaledTime + GuideDelaySeconds;
                HideGuide();
                return;
            }
            if (Time.unscaledTime < guideShowAfter || !GuideReady(tip.Id)) { HideGuide(); return; }
            var target = tip.Target == GuideTarget.Nothing ? null : ResolveGuideTarget(tip.Target);
            if (tip.Target != GuideTarget.Nothing && (target == null || target.worldBound.width < 1f || float.IsNaN(target.worldBound.x))) { HideGuide(); return; }
            PlaceGuide(tip, guide.Step, target);
        }

        // A window lies over the page, so a tip about the page would only cover it.
        private bool IsPageCovered()
        {
            if (guideWindowsOf != uiRoot) { guideWindowsOf = uiRoot; guideWindows = uiRoot.Query(className: "modal").ToList(); }
            foreach (var window in guideWindows) if (window.panel != null && IsShown(window)) return true;
            foreach (var child in uiRoot.Children()) if (child.ClassListContains("records-shade")) return true;
            return false;
        }
        private VisualElement guideWindowsOf;
        private System.Collections.Generic.List<VisualElement> guideWindows;

        private void HideGuide()
        {
            if (guideBox != null && guideBox.style.display != DisplayStyle.None) guideBox.style.display = DisplayStyle.None;
            guideShownStep = -1;
        }

        // What the player has to do for a tip to count as done. Tips with no action wait for "Got it".
        private bool GuideDone(string id)
        {
            switch (id)
            {
                case "woodcutting": return (selected != null && selected.Id == "woodcutting") || runner?.Current != null || combat != null && combat.IsActive;
                case "tree": return runner?.Current != null || combat != null && combat.IsActive;
                case "bank": return bank != null && bank.Visible;
                case "sell": return currentSession != null && (currentSession.HasSold || inventory.Marks.AutoSellIds.Any());
                case "quest": return currentSession != null && currentSession.Quests.AllProgress.Any(entry => entry.accepted);
                case "tool": return equipment != null && equipment.All.Any(entry => entry.slot == EquipmentSlot.Tool && !string.IsNullOrEmpty(entry.itemId));
                case "fight": return combat != null && combat.IsActive;
                case "gear": return equipment != null && equipment.All.Any(entry => entry.slot == EquipmentSlot.Tool && RaidFighter.Styles.Contains(entry.skillId)) &&
                    equipment.All.Any(entry => ItemDefinition.IsBodyArmour(entry.slot) && RaidFighter.Styles.Contains(entry.skillId));
                default: return false;
            }
        }

        // When a tip makes sense to show: the thing it is about must be on screen.
        private bool GuideReady(string id)
        {
            switch (id)
            {
                case "tree": return selected != null && selected.Id == "woodcutting" && !IsCombatSkill(selected.Id);
                case "gear": case "potion": return selected != null && IsCombatSkill(selected.Id);
                // These hang under the top bar, right over your health in a fight: they wait until you look at another page.
                case "bank": case "sell": case "quest": return !(IsFightingNow && selected != null && IsCombatSkill(selected.Id));
                default: return true;
            }
        }

        private VisualElement ResolveGuideTarget(GuideTarget target)
        {
            switch (target)
            {
                case GuideTarget.WoodcuttingRow: return rows.TryGetValue("woodcutting", out var wood) ? wood.Root : null;
                case GuideTarget.MeleeRow: return rows.TryGetValue("melee", out var melee) ? melee.Root : null;
                case GuideTarget.FirstAction: return actionList != null && actionList.childCount > 0 ? actionList[0] : null;
                case GuideTarget.BankIcon: return bankRow;
                // The end of the sell buttons once an item is picked, the "Select an item" line before that, the Bank icon from anywhere else.
                case GuideTarget.SellButtons:
                    return bank == null || !bank.Visible ? bankRow : uiRoot.Q("bank-sell-panel").resolvedStyle.display == DisplayStyle.None ? uiRoot.Q("bank-item-name") : uiRoot.Q("bank-sell-typed");
                case GuideTarget.NextGear: return nextGearBox;
                case GuideTarget.QuestsIcon: return questRow;
                case GuideTarget.EquipmentButton: return equipmentToggle;
                case GuideTarget.PotionSlot: return uiRoot?.Q("combat-equipment-slots");
                default: return null;
            }
        }

        // The box goes to the right of what it points at (or left, or below, if there is no room) and an arrow shows which one.
        private void PlaceGuide(GuideTip tip, int step, VisualElement target)
        {
            var panel = uiRoot.worldBound;
            if (guideShownStep != step)
            {
                guideText.text = tip.Text;
                // A new profile opens on Woodcutting, so the first tip is done before it shows: the one after it counts as number 1.
                guideCount.text = $"Tip {Mathf.Max(1, step)} of {BeginnerGuide.Tips.Length - 1}";
                guideGotIt.text = "Got it";
                guideBox.style.display = DisplayStyle.Flex;
                guideBox.BringToFront();
                guideShownStep = step;
            }
            float width = GuideBoxWidth, height = Mathf.Max(GuideBoxHeight, guideBox.resolvedStyle.height > 1 ? guideBox.resolvedStyle.height : 0);
            float left, top;
            string side = "left"; // the side of the box that carries the arrow
            if (target == null)
            {
                left = (panel.width - width) * 0.5f;
                top = 96f;
                side = null;
            }
            else
            {
                var box = target.worldBound;
                float cx = box.center.x - panel.x, cy = box.center.y - panel.y;
                float right = box.xMax - panel.x + GuideGap, leftSide = box.x - panel.x - GuideGap - width;
                // A wide card is pointed at from underneath so the box never hides its neighbour.
                if (tip.Target == GuideTarget.FirstAction) { left = box.x - panel.x + 24f; top = box.yMax - panel.y + GuideGap; side = "top"; }
                // A button of the top bar is pointed at from below: beside it the box would cover the next buttons.
                else if (target == bankRow || target == questRow) { left = cx - width * 0.5f; top = box.yMax - panel.y + GuideGap; side = "top"; }
                else if (right + width <= panel.width - 8f) { left = right; top = cy - height * 0.5f; side = "left"; }
                else if (leftSide >= 8f) { left = leftSide; top = cy - height * 0.5f; side = "right"; }
                else { left = cx - width * 0.5f; top = box.yMax - panel.y + GuideGap; side = "top"; }
                if (top + height > panel.height - 8f && side != "top") top = panel.height - 8f - height;
                if (top < 8f) top = 8f;
                // The arrow keeps pointing at the middle of the target even when the box was nudged.
                float arrowAlong = side == "top" ? cx - Mathf.Clamp(left, 8f, panel.width - width - 8f) : cy - top;
                SetArrow(side, Mathf.Clamp(arrowAlong, 16f, (side == "top" ? width : height) - 16f));
            }
            if (target == null) SetArrow(null, 0);
            guideBox.style.left = Mathf.Clamp(left, 8f, Mathf.Max(8f, panel.width - width - 8f));
            guideBox.style.top = top;
        }

        private void SetArrow(string side, float along)
        {
            guideArrow.style.display = side == null ? DisplayStyle.None : DisplayStyle.Flex;
            if (side == null) return;
            guideArrow.EnableInClassList("guide-tip__arrow--left", side == "left");
            guideArrow.EnableInClassList("guide-tip__arrow--right", side == "right");
            guideArrow.EnableInClassList("guide-tip__arrow--top", side == "top");
            guideArrow.style.left = side == "left" ? -8f : side == "right" ? GuideBoxWidth - 8f : along - 8f;
            guideArrow.style.top = side == "top" ? -8f : along - 8f;
        }
    }
}
