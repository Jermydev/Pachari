using System;
using Pachari.Game;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// Small window mode on a computer: a thin strip that shows the running skill with its bar, level progress,
    /// the last items gained, gold, and the fight when one is running. The rest of the game is hidden while it
    /// shows, and one button brings the full window back.
    /// </summary>
    public partial class MainScreenController
    {
        private VisualElement stripBar, stripFightBars, stripChips, stripActionTrack, stripActionFill, stripLevelFill;
        private VisualElement stripEnemyFill, stripPlayerFill;
        private Label stripTitle, stripLevel, stripGold, stripEnemyText, stripPlayerText;
        private Button stripEnterButton, stripPositionButton;
        private readonly RecentGains recentGains = new();
        private bool stripOn;
        private float stripNextRefresh, stripPlaceAt;

        private void SetupSmallWindow(VisualElement root)
        {
            stripBar?.RemoveFromHierarchy();
            stripBar = new VisualElement { name = "small-window-strip" };
            stripBar.AddToClassList("strip");
            stripBar.style.display = DisplayStyle.None;

            // Left: what is running, its bar, and the level bar under it.
            var left = new VisualElement();
            left.AddToClassList("strip__left");
            stripTitle = StripLabel("strip__title");
            stripActionTrack = StripBarElement("strip__track", out stripActionFill);
            stripFightBars = new VisualElement();
            stripFightBars.AddToClassList("strip__fight");
            stripFightBars.Add(StripFightRow("You", out stripPlayerFill, out stripPlayerText, "strip__fill--player"));
            stripFightBars.Add(StripFightRow("Enemy", out stripEnemyFill, out stripEnemyText, "strip__fill--enemy"));
            var levelRow = new VisualElement();
            levelRow.AddToClassList("strip__level-row");
            stripLevel = StripLabel("strip__level");
            var levelTrack = StripBarElement("strip__track strip__track--thin", out stripLevelFill);
            levelRow.Add(stripLevel);
            levelRow.Add(levelTrack);
            left.Add(stripTitle);
            left.Add(stripActionTrack);
            left.Add(stripFightBars);
            left.Add(levelRow);

            // Middle: the last items gained.
            var middle = new VisualElement();
            middle.AddToClassList("strip__middle");
            middle.Add(StripLabel("strip__caption", "LAST GAINED"));
            stripChips = new VisualElement();
            stripChips.AddToClassList("strip__chips");
            middle.Add(stripChips);

            // Right: gold and the buttons.
            var right = new VisualElement();
            right.AddToClassList("strip__right");
            var goldBox = new VisualElement();
            goldBox.AddToClassList("strip__gold");
            goldBox.Add(StripLabel("strip__caption", "GOLD"));
            stripGold = StripLabel("strip__gold-amount");
            goldBox.Add(stripGold);
            var buttons = new VisualElement();
            buttons.AddToClassList("strip__buttons");
            var back = new Button(() => SetSmallWindow(false)) { text = "Full window" };
            back.AddToClassList("button");
            back.AddToClassList("strip__button");
            stripPositionButton = new Button(() =>
            {
                GameSettings.SmallWindowAtTop = !GameSettings.SmallWindowAtTop;
                RefreshStripPositionButton();
                SmallWindowPlatform.Place(GameSettings.SmallWindowAtTop);
            });
            stripPositionButton.AddToClassList("button");
            stripPositionButton.AddToClassList("strip__button");
            buttons.Add(back);
            buttons.Add(stripPositionButton);
            right.Add(goldBox);
            right.Add(buttons);

            stripBar.Add(left);
            stripBar.Add(middle);
            stripBar.Add(right);
            root.Add(stripBar);
            RefreshStripPositionButton();

            // The button in the header that turns the strip on (computer only).
            stripEnterButton?.RemoveFromHierarchy();
            stripEnterButton = new Button(() => SetSmallWindow(true)) { text = "Small window", tooltip = "Shrink the game to a thin strip at the edge of the screen" };
            stripEnterButton.AddToClassList("button");
            // It lives in Settings: the header has no room left for another button.
            stripEnterButton.AddToClassList("settings-panel__guide-button");
            var anchor = root.Q<Toggle>("settings-item-notifications");
            if (anchor?.parent != null) anchor.parent.Insert(anchor.parent.IndexOf(anchor) + 1, stripEnterButton);

#if !UNITY_EDITOR
            // A strip chosen last time comes back by itself (after the window has had a moment to settle).
            if (GameSettings.SmallWindow && SmallWindow.Available(false))
                root.schedule.Execute(() => { if (!stripOn) SetSmallWindow(true); }).StartingIn(600);
#endif
        }

        private static Label StripLabel(string classes, string text = "")
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            foreach (var name in classes.Split(' ')) label.AddToClassList(name);
            return label;
        }

        private static VisualElement StripBarElement(string classes, out VisualElement fill)
        {
            var track = new VisualElement { pickingMode = PickingMode.Ignore };
            foreach (var name in classes.Split(' ')) track.AddToClassList(name);
            fill = new VisualElement { pickingMode = PickingMode.Ignore };
            fill.AddToClassList("strip__fill");
            track.Add(fill);
            return track;
        }

        private static VisualElement StripFightRow(string caption, out VisualElement fill, out Label text, string fillClass)
        {
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.AddToClassList("strip__fight-row");
            row.Add(StripLabel("strip__fight-name", caption));
            row.Add(StripBarElement("strip__track strip__track--fight", out fill));
            fill.AddToClassList(fillClass);
            text = StripLabel("strip__fight-text");
            row.Add(text);
            return row;
        }

        private void RefreshStripPositionButton() =>
            stripPositionButton.text = GameSettings.SmallWindowAtTop ? "Move to bottom" : "Move to top";

        // Called when an item reaches the bank: the strip lists the last few.
        private void RecordStripItem(string itemId, long amount)
        {
            var item = database?.FindItem(itemId);
            if (item != null) recentGains.Add(item.DisplayName, amount);
        }

        private void SetSmallWindow(bool on)
        {
            if (on && !SmallWindow.Available(phoneLayout)) return;
            if (on == stripOn) return;
            stripOn = on;
            GameSettings.SmallWindow = on;
            uiRoot.Q("root").style.display = on ? DisplayStyle.None : DisplayStyle.Flex;
            stripBar.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (on)
            {
                guideBox?.BringToFront();
                SmallWindowPlatform.Enter(GameSettings.SmallWindowAtTop);
                stripPlaceAt = Time.unscaledTime + 0.4f; // the window needs a moment to take its new size
                stripNextRefresh = 0;
            }
            else
            {
                stripPlaceAt = 0;
                SmallWindowPlatform.Leave();
            }
            stripEnterButton.style.display = on ? DisplayStyle.None : DisplayStyle.Flex;
            ShowPadHints();
        }

        private void TickSmallWindow()
        {
            // The header button is for computers only.
            if (stripEnterButton != null && !stripOn)
                stripEnterButton.style.display = SmallWindow.Available(phoneLayout) ? DisplayStyle.Flex : DisplayStyle.None;
            if (!stripOn) return;
            if (phoneLayout) { SetSmallWindow(false); return; }
            if (stripPlaceAt > 0 && Time.unscaledTime >= stripPlaceAt)
            {
                stripPlaceAt = 0;
                SmallWindowPlatform.Place(GameSettings.SmallWindowAtTop);
            }
            if (Time.unscaledTime < stripNextRefresh) return;
            stripNextRefresh = Time.unscaledTime + 0.1f;
            RefreshStrip();
        }

        private void RefreshStrip()
        {
            var session = currentSession;
            if (session == null) { stripTitle.text = "No profile open"; return; }
            stripGold.text = goldBalance != null ? goldBalance.text : session.Gold.ToString("N0");

            bool fighting = combat != null && combat.IsActive && !combat.IsDead && !session.Raids.IsFighting && !session.Tower.IsRunning;
            stripFightBars.style.display = fighting ? DisplayStyle.Flex : DisplayStyle.None;
            stripActionTrack.style.display = fighting ? DisplayStyle.None : DisplayStyle.Flex;
            string skillId;
            // The same order as in the bar at the bottom (RefreshNowBar): the own work waits while one of the first two goes on.
            if (session.Raids.IsFighting || session.Tower.IsRunning)
            {
                skillId = null;
                stripTitle.text = session.Raids.IsFighting ? "Fighting with your party" : "Climbing the Endless Tower";
                SetStripFill(stripActionFill, 0);
            }
            else if (combat != null && combat.IsDead)
            {
                skillId = combat.ActiveSkillId;
                stripTitle.text = "You fell";
                SetStripFill(stripActionFill, 0);
            }
            else if (fighting)
            {
                skillId = combat.ActiveSkillId;
                string place = string.IsNullOrEmpty(combat.ActiveLocationName) ? "" : " in " + combat.ActiveLocationName;
                stripTitle.text = $"Fighting {ItemCatalog.InText(combat.EnemyName)}{place}";
                SetStripFill(stripPlayerFill, combat.PlayerMaximumHealth > 0 ? (float)combat.PlayerHealth / combat.PlayerMaximumHealth : 0);
                stripPlayerText.text = $"{combat.PlayerHealth:N0} / {combat.PlayerMaximumHealth:N0}";
                SetStripFill(stripEnemyFill, combat.EnemyMaximumHealth > 0 ? (float)combat.EnemyHealth / combat.EnemyMaximumHealth : 0);
                stripEnemyText.text = combat.IsEnemyRespawning ? "next one coming" : $"{Mathf.Max(0, combat.EnemyHealth):N0} / {combat.EnemyMaximumHealth:N0}";
            }
            else if (runner?.Current != null)
            {
                skillId = runner.Current.Skill != null ? runner.Current.Skill.Id : null;
                stripTitle.text = $"{runner.Current.Skill?.DisplayName}: {runner.Current.DisplayName}" + (GoalText(session.WorkGoals.For(runner.Current.Id)) is { } goal ? $"  ·  {goal}" : "");
                SetStripFill(stripActionFill, runner.Progress);
            }
            else
            {
                skillId = null;
                stripTitle.text = "Nothing is running";
                SetStripFill(stripActionFill, 0);
            }

            if (skillId != null)
            {
                long xp = playerSkills.GetXp(skillId);
                int level = XpTable.LevelForXp(xp);
                bool maxed = level >= XpTable.MaxLevel;
                float progress = maxed ? 1f : XpTable.ProgressInLevel(xp);
                stripLevel.text = maxed ? $"Level {level} (top)" : $"Level {level}: {Mathf.FloorToInt(progress * 100)}% to {level + 1}";
                SetStripFill(stripLevelFill, progress);
            }
            else
            {
                stripLevel.text = "";
                SetStripFill(stripLevelFill, 0);
            }

            // The chips are only rebuilt when the list changed.
            string chipKey = string.Join("|", recentGains.Entries);
            if ((string)stripChips.userData != chipKey)
            {
                stripChips.userData = chipKey;
                stripChips.Clear();
                foreach (var entry in recentGains.Entries)
                {
                    var chip = new Label(RecentGains.Text(entry)) { pickingMode = PickingMode.Ignore };
                    chip.AddToClassList("strip__chip");
                    stripChips.Add(chip);
                }
                if (recentGains.Entries.Count == 0) stripChips.Add(StripLabel("strip__empty", "Nothing yet"));
            }
        }

        private static void SetStripFill(VisualElement fill, float amount) =>
            fill.style.width = Length.Percent(Mathf.Clamp01(amount) * 100f);
    }
}
