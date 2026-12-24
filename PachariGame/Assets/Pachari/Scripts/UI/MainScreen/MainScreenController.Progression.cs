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
        private Label skillMasteryTitle, skillMasterySummary;
        private float skillEventUiTimer;

        private void SetupSkillExpansionUi(VisualElement root)
        {
            skillMasteryButton = root.Q<Button>("skill-mastery-button");
            skillMasteryModal = root.Q("skill-mastery-modal");
            skillMasteryList = root.Q("skill-mastery-list");
            skillMasteryTitle = root.Q<Label>("skill-mastery-title");
            skillMasterySummary = root.Q<Label>("skill-mastery-summary");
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
            BindLevelGoals(session);
            session.SkillEvents.Changed += OnSkillEventsChanged;
            BindCampGoals(session);
            BindContent(session);
            BindCampTrade();
            BindRaids(session);
            BindTower(session);
            BindGearSets(session);
            BindFights(session);
            ResetGear();
            BindSkillParty(session);
            RemovePetGift();
            RemoveActEnding();
            BindCampChat();
            skillEventUiTimer = 0f;
            RefreshSkillSurge();
        }

        private void UnbindSkillExpansionSession()
        {
            if (currentSession != null)
            {
                currentSession.SkillMasteryChanged -= OnSkillMasteryChanged;
                UnbindLevelGoals();
                currentSession.SkillEvents.Changed -= OnSkillEventsChanged;
                UnbindContent();
                UnbindCampGoals();
                UnbindCampTrade();
                UnbindRaids();
                UnbindTower();
                UnbindGearSets();
                UnbindFights();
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
            TickRandomEvents();
            TickContentUi(deltaSeconds);
            TickRaids(deltaSeconds);
            TickTower(deltaSeconds);
            TickPayableBuildings(deltaSeconds);
            skillEventUiTimer -= deltaSeconds;
            if (skillEventUiTimer > 0f) return;
            skillEventUiTimer = 0.25f;
            RefreshSkillSurge();
            TellNewPlots();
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
            if (selected == null || currentSession == null) return;
            askedChange = null;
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
            skillMasteryTitle.text = milestones.Count == 0 ? $"{selected.DisplayName} goals" : $"{selected.DisplayName} goals and Mastery";
            skillMasterySummary.text = "Rewards for reaching a level. They come by themselves, and you keep them.";
            AddLevelGoals(skillMasteryList);
            if (milestones.Count == 0) return; // fighting has goals, but no Mastery
            skillMasteryList.Add(Words($"MASTERY, {earned} OF {milestones.Count} EARNED", "mastery-heading"));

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
                var effects = new Label(milestone.EffectSummary);
                effects.AddToClassList("skill-mastery-row__effects");
                body.Add(name);
                body.Add(effects);
                if (ChoiceOf(milestone) is { } choice) body.Add(choice);

                string stateText = isEarned ? "EARNED" : $"At level {milestone.RequiredLevel}";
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
            TellAboutOpenChoices();
            RefreshSkillMasteryIfOpen();
            if (selected != null) QueueForecastRefresh();
        }
    }
}
