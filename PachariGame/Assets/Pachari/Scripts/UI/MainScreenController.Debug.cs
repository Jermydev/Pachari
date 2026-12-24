using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Audio;
using Pachari.Camp;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using Pachari.Town;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>The debug tools in the header (levels, items, town, merchant).</summary>
    public partial class MainScreenController
    {
        private void SetUpDebugTools(VisualElement root)
        {
            var tools = root.Q("debug-tools");
            var campFill = root.Q<Button>("camp-debug-fill");
            debugSkillsPanel = root.Q("debug-skills-panel");
            debugSkillsButton = root.Q<Button>("debug-skills-button");
            if (!Debug.isDebugBuild)
            {
                if (debugSkillsButton != null) debugSkillsButton.style.display = DisplayStyle.None;
                if (debugSkillsPanel != null) debugSkillsPanel.style.display = DisplayStyle.None;
                campFill.style.display = DisplayStyle.None;
                return;
            }
            // The drop-down sits over the screen, so it must draw above the body.
            debugSkillsPanel?.BringToFront();
            if (debugSkillsButton != null)
                debugSkillsButton.clicked += () =>
                {
                    SetDebugSkillsOpen(!IsDebugSkillsOpen);
                    if (IsDebugSkillsOpen) SetSoundPanelOpen(false);
                };

            root.Q<Button>("debug-add-small").clicked += () => AddToSelected(100);
            root.Q<Button>("debug-add-large").clicked += () => AddToSelected(10_000);
            root.Q<Button>("debug-max").clicked += () => AddToSelected(XpTable.MaxXp);
            root.Q<Button>("debug-reset").clicked += ResetSelected;
            debugSpawnMerchantButton = root.Q<Button>("debug-spawn-merchant");
            if (debugSpawnMerchantButton != null) debugSpawnMerchantButton.clicked += SummonMerchant;
            debugTownLevelUp = root.Q<Button>("debug-town-level-up");
            debugTownReset = root.Q<Button>("debug-town-reset");
            debugTownMax = root.Q<Button>("debug-town-max");
            if (debugTownMax != null) debugTownMax.clicked += MaxTown;
            debugTownResetAll = root.Q<Button>("debug-town-reset-all");
            if (debugTownLevelUp != null) debugTownLevelUp.clicked += LevelUpSelectedBuilding;
            if (debugTownReset != null) debugTownReset.clicked += ResetSelectedBuilding;
            if (debugTownResetAll != null) debugTownResetAll.clicked += () => currentSession?.Town.ResetAll();
            debugAddGoldButton = root.Q<Button>("debug-add-gold");
            if (debugAddGoldButton != null) debugAddGoldButton.clicked += () => currentSession?.AddTestGold(1_000_000);
            debugFishingRodsButton = root.Q<Button>("debug-fishing-rods");
            if (debugFishingRodsButton != null) debugFishingRodsButton.clicked += GiveAllFishingRods;
            debugTitle = root.Q<Label>("debug-title");
            debugRow = tools.Q(className: "debug__row");
            SetUpTestParty(campFill);
            SetUpStoryTools(tools);
            RefreshDebugTools();
        }

        private VisualElement debugSkillsPanel;
        private Button debugSkillsButton;
        private bool IsDebugSkillsOpen => debugSkillsPanel != null && debugSkillsPanel.ClassListContains("debug-skills-panel--open") && !IsFadingOut(debugSkillsPanel);

        private void SetDebugSkillsOpen(bool open)
        {
            if (open) PlaceUnder(debugSkillsPanel, debugSkillsButton);
            FadeMenu(debugSkillsPanel, open, on => debugSkillsPanel?.EnableInClassList("debug-skills-panel--open", on));
            debugSkillsButton?.EnableInClassList("header__debug--open", open);
            if (open) RefreshDebugTools();
        }

        // The Debug Skills tools work on the last skill picked, so they keep working while the
        // Bank, Camp, Quests or Shop is open. While the town is open it works on the selected
        // building instead.
        private SkillDefinition debugSkill;
        private Label debugTitle;
        private VisualElement debugRow;
        private Button debugTownLevelUp, debugTownReset, debugTownResetAll, debugTownMax, debugFishingRodsButton;

        private readonly List<Button> testPartyButtons = new();

        // Three made-up campmates, to try raids and dungeons together without friends: at the camp and in the debug menu.
        private void SetUpTestParty(Button atCamp)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            var inMenu = debugRow?.Q<Button>("debug-test-party");
            if (inMenu == null && debugRow != null)
            {
                inMenu = new Button { name = "debug-test-party" };
                inMenu.AddToClassList("button");
                inMenu.AddToClassList("debug__button");
                debugRow.Add(inMenu);
            }
            testPartyButtons.Clear();
            foreach (var button in new[] { atCamp, inMenu })
            {
                if (button == null) continue;
                button.clicked += () =>
                {
                    if (Pachari.Online.TestParty.IsOn) Pachari.Online.TestParty.Empty();
                    else Pachari.Online.TestParty.Fill(currentSession, database);
                };
                testPartyButtons.Add(button);
            }
            RefreshTestParty();
#else
            if (atCamp != null) atCamp.style.display = DisplayStyle.None;
#endif
        }

        private void RefreshTestParty()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            foreach (var button in testPartyButtons)
            {
                button.text = Pachari.Online.TestParty.IsOn ? "Remove test players" : "Add 3 test players";
                Allow(button, Pachari.Online.TestParty.WhyNot(currentSession) is { Length: > 0 } why ? why : null,
                    "Developer test: three made-up players join your camp, so you can try raids and dungeons. What you win is real.");
            }
#endif
        }

        private void MaxTown()
        {
            var town = currentSession?.Town;
            if (town == null) return;
            foreach (var building in TownCatalog.Buildings)
                town.SetLevel(building.Id, TownCatalog.MaxLevel);
            RefreshDebugTools();
        }

        private bool IsTownDebugButton(Button button) =>
            button == debugTownLevelUp || button == debugTownReset || button == debugTownResetAll || button == debugTownMax;

        private void RefreshDebugTools()
        {
            if (debugTitle == null) return;
            bool atTown = town != null && town.Visible;
            if (debugRow != null)
                foreach (var button in debugRow.Children().OfType<Button>())
                    if (button != debugSpawnMerchantButton)
                        SetDisplay(button, IsTownDebugButton(button) == atTown);
            // Only shown while Fishing is the debug skill.
            if (debugFishingRodsButton != null) SetDisplay(debugFishingRodsButton, !atTown && debugSkill?.Id == "fishing");

            if (atTown)
            {
                var building = TownCatalog.Find(town.SelectedId);
                var state = currentSession?.Town;
                debugTitle.text = building != null ? $"DEBUG · {building.Name.ToUpperInvariant()}" : "DEBUG · PICK A BUILDING";
                int level = building != null && state != null ? state.GetLevel(building.Id) : 0;
                debugTownLevelUp?.SetEnabled(building != null && state != null && level < TownCatalog.MaxLevel);
                debugTownReset?.SetEnabled(building != null && state != null && level != building.StartLevel);
                debugTownResetAll?.SetEnabled(state != null);
                debugTownMax?.SetEnabled(state != null);
                return;
            }

            debugTitle.text = debugSkill != null ? $"DEBUG · {debugSkill.DisplayName.ToUpperInvariant()}" : "DEBUG · PICK A SKILL";
            bool hasSkill = debugSkill != null;
            if (debugRow != null)
                foreach (var button in debugRow.Children().OfType<Button>())
                    if (button != debugSpawnMerchantButton && button != debugAddGoldButton && !IsTownDebugButton(button)) button.SetEnabled(hasSkill);
        }

        /// <summary>Debug: raises the selected building one level (the town redraws it).</summary>
        private void LevelUpSelectedBuilding()
        {
            var state = currentSession?.Town;
            string id = town?.SelectedId;
            if (state == null || id == null) return;
            state.SetLevel(id, state.GetLevel(id) + 1);
        }

        /// <summary>Debug: puts the selected building back to the level a new profile starts with.</summary>
        private void ResetSelectedBuilding()
        {
            string id = town?.SelectedId;
            if (id != null) currentSession?.Town.ResetLevel(id);
        }

        /// <summary>Debug: puts one of every fishing rod you don't have yet in the bank, so every spot can be tried.</summary>
        private void GiveAllFishingRods()
        {
            if (inventory == null) return;
            int added = 0, noRoom = 0;
            var equipped = EquippedFishingRod();
            foreach (var rod in FishingRods())
            {
                if (rod == equipped || inventory.Count(rod.Id) > 0) continue;
                if (inventory.CanAdd(rod.Id) && inventory.AddSilently(rod.Id, 1)) added++;
                else noRoom++;
            }
            ShowNotice(noRoom > 0 ? $"Added {added} fishing rods; {noRoom} didn't fit, the bank is full"
                : added > 0 ? $"Added {added} fishing rods to the bank" : "You already have every fishing rod");
            if (selected != null && selected.Id == "fishing") BuildActionCards();
        }

        private void AddToSelected(long amount)
        {
            if (debugSkill != null && playerSkills != null) playerSkills.AddXp(debugSkill.Id, amount);
        }

        /// <summary>Debug: puts the skill back to level 1 with all its level gave, stopping an action it can no longer do.</summary>
        private void ResetSelected()
        {
            if (debugSkill == null || currentSession == null) return;
            currentSession.ResetSkill(debugSkill.Id);
            knownOpenChoices.RemoveWhere(id => id.StartsWith(debugSkill.Id + ".", StringComparison.Ordinal)); // earned again, they are told again
            if (runner?.Current != null && !runner.Current.IsUnlocked(playerSkills)) runner.Stop();
            if (selected != null) Select(database.Get(selected.Id) ?? selected); // the bonuses and recipes on the page are gone too
        }
    }
}
