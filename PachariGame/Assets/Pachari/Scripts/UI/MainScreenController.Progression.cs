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
        private VisualElement skillMasteryModal, skillMasteryList;
        private Button skillMasteryClose, debugStartSkillEvent;
        private Label skillMasteryTitle, skillMasterySummary, skillMasteryStatus;
        private float skillEventUiTimer;

        private void SetupSkillExpansionUi(VisualElement root)
        {
            skillMasteryButton = root.Q<Button>("skill-mastery-button");
            skillMasteryModal = root.Q("skill-mastery-modal");
            skillMasteryList = root.Q("skill-mastery-list");
            skillMasteryTitle = root.Q<Label>("skill-mastery-title");
            skillMasterySummary = root.Q<Label>("skill-mastery-summary");
            skillMasteryStatus = root.Q<Label>("skill-mastery-status");
            skillMasteryClose = root.Q<Button>("skill-mastery-close");
            debugStartSkillEvent = root.Q<Button>("debug-start-skill-event");
            SetupEventFx();
            SetDisplay(skillMasteryModal, false);
        }

        private void HookSkillExpansionUi()
        {
            if (skillMasteryButton != null) skillMasteryButton.clicked += ShowSkillMastery;
            if (skillMasteryClose != null) skillMasteryClose.clicked += CloseSkillMastery;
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
            BindCampGoals(session);
            BindCampScores(session);
            BindContent(session);
            BindCampTrade();
            BindRaids(session);
            BindTower(session);
            BindGearSets(session);
            BindCampChat();
            skillEventUiTimer = 0f;
            RefreshSkillSurge();
        }

        private void UnbindSkillExpansionSession()
        {
            if (currentSession != null)
            {
                currentSession.SkillMasteryChanged -= OnSkillMasteryChanged;
                currentSession.SkillEvents.Changed -= OnSkillEventsChanged;
                UnbindContent();
                UnbindCampGoals();
                UnbindCampScores();
                UnbindCampTrade();
                UnbindRaids();
                UnbindTower();
                UnbindGearSets();
                UnbindCampChat();
            }
            SetDisplay(skillMasteryModal, false);
            skillDetailHost?.EnableInClassList("skill-detail-host--event-active", false);
            SetEventFx(false, null);
            SetSurgeRow(null);
            skillEventUiTimer = 0f;
        }

        private void TickSkillExpansionUi(float deltaSeconds)
        {
            if (currentSession?.SkillEvents == null) return;
            TickEventFx(deltaSeconds);
            TickCampGoals(deltaSeconds);
            TickCampScores(deltaSeconds);
            TickRandomEvents();
            TickContentUi(deltaSeconds);
            TickRaids(deltaSeconds);
            TickTower(deltaSeconds);
            skillEventUiTimer -= deltaSeconds;
            if (skillEventUiTimer > 0f) return;
            skillEventUiTimer = 0.25f;
            RefreshSkillSurge();
        }

        private void RefreshSkillSurge()
        {
            var active = currentSession?.SkillEvents?.Current;
            bool running = active != null && active.RemainingSeconds > 0f;
            bool themeActive = running && selected != null && selected.Id == active.SkillId;
            skillDetailHost?.EnableInClassList("skill-detail-host--event-active", themeActive);
            SetEventFx(themeActive, active);
            SetSurgeRow(running ? active.SkillId : null);
        }

        private void OnSkillEventsChanged()
        {
            var surge = currentSession?.SkillEvents.Current;
            if (surge != null) notifications.AddEvent($"{database?.Get(surge.SkillId)?.DisplayName ?? surge.SkillId} skill surge began", System.DateTime.Now);
            speedBonusesDirty = true; // the action times on the cards change with the surge
            RefreshSkillSurge();
        }

        /// <summary>Debug: starts a surge for the skill the debug panel names, the last one opened, busy or not.</summary>
        private void SummonSkillSurge()
        {
            if (!Debug.isDebugBuild || currentSession?.SkillEvents == null || debugSkill == null) return;
            currentSession.SkillEvents.Start(debugSkill.Id);
            ShowNotice($"A skill surge has begun for {debugSkill.DisplayName}.", listed: false); // the surge lists itself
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
