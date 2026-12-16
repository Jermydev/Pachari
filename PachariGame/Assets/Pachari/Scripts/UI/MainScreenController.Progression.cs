using System;
using Pachari.Localization;
using Pachari.Game;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    public partial class MainScreenController
    {
        private Button skillMasteryButton;
        private VisualElement skillMasteryModal, skillMasteryList, skillSurgePopup, skillEventProgressFill;
        private Image skillEventIcon;
        private Button skillMasteryClose, debugStartSkillEvent;
        private Label skillMasteryTitle, skillMasterySummary, skillMasteryStatus;
        private Label skillEventTitle, skillEventTimer, skillEventXp, skillEventSpeed, skillEventRoll;
        private float skillEventUiTimer;
        // The events button on the right shows while an event runs; the event card opens only
        // when the player clicks it, and closes on a second click.
        private Button eventButton;
        private Image eventButtonIcon;
        private Label eventButtonTime;
        private bool eventsOpen;

        private void SetupSkillExpansionUi(VisualElement root)
        {
            skillMasteryButton = root.Q<Button>("skill-mastery-button");
            skillMasteryModal = root.Q("skill-mastery-modal");
            skillMasteryList = root.Q("skill-mastery-list");
            skillMasteryTitle = root.Q<Label>("skill-mastery-title");
            skillMasterySummary = root.Q<Label>("skill-mastery-summary");
            skillMasteryStatus = root.Q<Label>("skill-mastery-status");
            skillMasteryClose = root.Q<Button>("skill-mastery-close");
            skillSurgePopup = root.Q("skill-surge-popup");
            skillEventTitle = root.Q<Label>("skill-event-title");
            skillEventTimer = root.Q<Label>("skill-event-timer");
            skillEventXp = root.Q<Label>("skill-event-xp");
            skillEventSpeed = root.Q<Label>("skill-event-speed");
            skillEventRoll = root.Q<Label>("skill-event-roll");
            skillEventIcon = root.Q<Image>("skill-event-icon");
            skillEventProgressFill = root.Q("skill-event-progress");
            debugStartSkillEvent = root.Q<Button>("debug-start-skill-event");
            eventButton = root.Q<Button>("event-button");
            eventButtonIcon = root.Q<Image>("event-button-icon");
            eventButtonTime = root.Q<Label>("event-button-time");
            SetDisplay(eventButton, false);
            SetupEventFx();
            SetDisplay(skillMasteryModal, false);
            SetDisplay(skillSurgePopup, false);
        }

        private void HookSkillExpansionUi()
        {
            if (skillMasteryButton != null) skillMasteryButton.clicked += ShowSkillMastery;
            if (skillMasteryClose != null) skillMasteryClose.clicked += CloseSkillMastery;
            if (eventButton != null) eventButton.clicked += () => { eventsOpen = !eventsOpen; RefreshSkillSurgePopup(); };
            if (debugStartSkillEvent != null)
            {
                SetDisplay(debugStartSkillEvent, Debug.isDebugBuild);
                debugStartSkillEvent.clicked += SummonSkillSurge;
            }
        }

        private void BindSkillExpansionSession(GameSession session)
        {
            if (session == null) return;
            session.SkillMasteryChanged += OnSkillMasteryChanged;
            session.SkillEvents.Changed += OnSkillEventsChanged;
            skillEventUiTimer = 0f;
            RefreshSkillSurgePopup();
        }

        private void UnbindSkillExpansionSession()
        {
            if (currentSession != null)
            {
                currentSession.SkillMasteryChanged -= OnSkillMasteryChanged;
                currentSession.SkillEvents.Changed -= OnSkillEventsChanged;
            }
            SetDisplay(skillMasteryModal, false);
            SetDisplay(skillSurgePopup, false);
            SetDisplay(eventButton, false);
            eventsOpen = false;
            skillDetailHost?.EnableInClassList("skill-detail-host--event-active", false);
            SetEventFx(false, null);
            SetSurgeRow(null);
            skillEventUiTimer = 0f;
        }

        private void TickSkillExpansionUi(float deltaSeconds)
        {
            if (currentSession?.SkillEvents == null) return;
            TickEventFx(deltaSeconds);
            UpdateSkillEventProgress();
            skillEventUiTimer -= deltaSeconds;
            if (skillEventUiTimer > 0f) return;
            skillEventUiTimer = 0.25f;
            RefreshSkillSurgePopup();
        }

        private void RefreshSkillSurgePopup()
        {
            var active = currentSession?.SkillEvents?.Current;
            bool running = active != null && active.RemainingSeconds > 0f;
            if (!running) eventsOpen = false;
            bool shown = running && eventsOpen;
            SetDisplay(eventButton, running);
            eventButton?.EnableInClassList("event-button--open", shown);
            SetDisplay(skillSurgePopup, shown);
            skillSurgePopup?.EnableInClassList("skill-surge-popup--active", shown);
            bool themeActive = running && selected != null && selected.Id == active.SkillId;
            skillDetailHost?.EnableInClassList("skill-detail-host--event-active", themeActive);
            SetEventFx(themeActive, active);
            SetSurgeRow(running ? active.SkillId : null);
            if (!running) return;

            string name = database?.Get(active.SkillId)?.DisplayName ?? active.SkillId;
            skillEventIcon.image = database?.Get(active.SkillId)?.Icon;
            skillEventTitle.text = $"{name} {PachariLocalization.Get("event.surge", "Skill Surge")}";
            skillEventXp.text = $"+{active.MinimumXpBonusPercent}–{active.MaximumXpBonusPercent}%";
            skillEventSpeed.text = $"−{active.SpeedBonusPercent}% interval";
            skillEventRoll.text = active.LastXpBonusPercent > 0
                ? $"LAST ACTION · +{active.LastXpBonusPercent}% XP"
                : $"EACH ACTION · ROLL +{active.MinimumXpBonusPercent}–{active.MaximumXpBonusPercent}% XP";
            int seconds = Mathf.CeilToInt(active.RemainingSeconds);
            skillEventTimer.text = $"{seconds / 60:00}:{seconds % 60:00}";
            if (eventButtonTime != null) eventButtonTime.text = skillEventTimer.text;
            if (eventButtonIcon != null) eventButtonIcon.image = skillEventIcon.image;
            if (eventButton != null) eventButton.tooltip = $"{name} {PachariLocalization.Get("event.surge", "Skill Surge")} · click to {(eventsOpen ? "hide" : "show")}";
            skillSurgePopup.tooltip = $"{name} surge · each completed action rolls +{active.MinimumXpBonusPercent}–{active.MaximumXpBonusPercent}% XP · action interval reduced by {active.SpeedBonusPercent}% · {seconds / 60}m {seconds % 60}s remaining";
            UpdateSkillEventProgress();
        }

        private void UpdateSkillEventProgress()
        {
            var active = currentSession?.SkillEvents?.Current;
            if (active == null || active.DurationSeconds <= 0f || skillEventProgressFill == null) return;
            float remaining = Mathf.Clamp01(active.RemainingSeconds / active.DurationSeconds);
            skillEventProgressFill.style.width = Length.Percent(remaining * 100f);
            skillEventProgressFill.EnableInClassList("skill-surge-popup__timer-fill--urgent", remaining <= 0.15f);
        }

        private void OnSkillEventsChanged()
        {
            var surge = currentSession?.SkillEvents.Current;
            if (surge != null) notifications.AddMessage($"{database?.Get(surge.SkillId)?.DisplayName ?? surge.SkillId} skill surge began", System.DateTime.Now);
            RefreshSkillSurgePopup();
        }

        private void SummonSkillSurge()
        {
            if (!Debug.isDebugBuild || currentSession?.SkillEvents == null) return;
            string skillId = runner?.Current?.Skill?.Id;
            if (string.IsNullOrEmpty(skillId) && combat?.IsActive == true) skillId = combat.ActiveSkillId;
            if (string.IsNullOrEmpty(skillId) && selected?.Id == "farming" && farming?.HasPlantedPlots == true) skillId = "farming";
            if (string.IsNullOrEmpty(skillId))
            {
                ShowNotice("Start a skill action before summoning a skill surge.");
                return;
            }
            currentSession.SkillEvents.Start(skillId);
            ShowNotice($"A skill surge has begun for {database?.Get(skillId)?.DisplayName ?? skillId}.", listed: false); // the surge lists itself
        }

        private void ShowSkillMastery()
        {
            if (selected == null || currentSession == null || selected.Group == SkillGroup.Combat) return;
            RefreshSkillMastery();
            SetDisplay(skillMasteryModal, true);
            skillMasteryModal?.BringToFront();
        }

        private void CloseSkillMastery() => SetDisplay(skillMasteryModal, false);

        private void RefreshSkillMasteryIfOpen()
        {
            if (skillMasteryModal?.style.display == DisplayStyle.Flex) RefreshSkillMastery();
        }

        private void RefreshSkillMastery()
        {
            if (skillMasteryList == null || currentSession == null || selected == null || database == null) return;
            skillMasteryList.Clear();
            var milestones = SkillMasteryCatalog.ForSkill(database, selected.Id);
            int earned = 0;
            foreach (var milestone in milestones)
                if (currentSession.HasSkillMastery(milestone.Id)) earned++;
            skillMasteryTitle.text = $"{selected.DisplayName} Mastery";
            skillMasterySummary.text = $"{earned} / {milestones.Count} milestones earned · bonuses unlock automatically.";

            if (milestones.Count == 0)
            {
                skillMasteryList.Add(new Label("This skill has no mastery milestones configured."));
                return;
            }

            int level = playerSkills.GetLevel(selected.Id);
            foreach (var milestone in milestones)
            {
                bool isEarned = currentSession.HasSkillMastery(milestone.Id);
                var row = new VisualElement();
                row.AddToClassList("skill-mastery-row");
                if (isEarned) row.AddToClassList("skill-mastery-row--earned");

                var tier = new Label(ToRoman(milestone.Tier)) { pickingMode = PickingMode.Ignore };
                tier.AddToClassList("skill-mastery-row__tier");
                var body = new VisualElement();
                body.AddToClassList("skill-mastery-row__body");
                var name = new Label(milestone.DisplayName);
                name.AddToClassList("skill-mastery-row__name");
                var details = new Label(isEarned
                    ? $"Earned automatically at level {milestone.RequiredLevel}."
                    : $"Reach level {milestone.RequiredLevel} to earn this automatically.");
                details.AddToClassList("skill-mastery-row__details");
                var effects = new Label(milestone.EffectSummary);
                effects.AddToClassList("skill-mastery-row__effects");
                body.Add(name);
                body.Add(details);
                body.Add(effects);

                string stateText = isEarned ? "MASTERED" : $"LEVEL {level} / {milestone.RequiredLevel}";
                var state = new Label(stateText);
                state.AddToClassList("skill-mastery-row__status");
                row.Add(tier);
                row.Add(body);
                row.Add(state);
                skillMasteryList.Add(row);
            }
        }

        private static string ToRoman(int value) => value switch
        {
            1 => "I", 2 => "II", 3 => "III", 4 => "IV", _ => "V"
        };

        private void OnSkillMasteryChanged()
        {
            RefreshSkillMasteryIfOpen();
            if (selected != null) QueueForecastRefresh();
        }
    }
}
