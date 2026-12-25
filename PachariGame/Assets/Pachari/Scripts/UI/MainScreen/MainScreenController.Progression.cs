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
            SetupMasteryRoad(root);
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
                SetDisplay(debugStartSkillEvent, TestTools.On);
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
            bool themeActive = running && selected != null && (selected.Id == active.SkillId || active.SkillId == "defence" && IsCombatSkill(selected.Id));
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
            if (!TestTools.On || currentSession?.SkillEvents == null || debugSkill == null) return;
            currentSession.SkillEvents.Start(debugSkill.Id);
            ShowNotice($"A skill surge has begun for {debugSkill.DisplayName}.", listed: false); // the surge lists itself
        }

        private void OnSkillMasteryChanged()
        {
            TellAboutOpenChoices();
            RefreshSkillMasteryIfOpen();
            if (selected != null) QueueForecastRefresh();
        }
    }
}
