using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;
using static Pachari.UI.ElementDisplay;

namespace Pachari.UI
{
    /// <summary>
    /// Finding the way: "What next" under the skill list and in the goals window, every page and setting by name for the
    /// search, and the mark on a skill's Equipment button when something better lies in the bank.
    /// </summary>
    public partial class MainScreenController
    {
        private Button whatNextBox;
        private Label whatNextTitle;
        private VisualElement goalIdeas, betterGearBox, betterGearMark;
        private Label betterGearTitle;
        private Image betterGearPicture;
        private Button betterGearWear;
        private List<NextStep> whatNext = new();
        private string betterGearKey = "";
        private (GameSession session, string skill, int level, int gear, int bank) betterGearLook; // what the last look saw

        private void SetupPages(VisualElement root)
        {
            whatNextBox = new Button(() => FollowNextStep(whatNext.FirstOrDefault())) { name = "what-next" };
            whatNextBox.AddToClassList("what-next");
            whatNextBox.Add(Words("WHAT NEXT", "what-next__caption"));
            whatNextTitle = Words("", "what-next__title");
            whatNextBox.Add(whatNextTitle);

            if (goalPanel != null)
            {
                goalIdeas?.RemoveFromHierarchy();
                goalIdeas = Div("goal-ideas");
                goalPanel.Add(goalIdeas);
            }
            if (equipmentToggle != null)
            {
                betterGearMark?.RemoveFromHierarchy();
                betterGearMark = Div("better-mark");
                betterGearMark.pickingMode = PickingMode.Ignore;
                equipmentToggle.Add(betterGearMark);
                SetDisplay(betterGearMark, false);
            }
            if (equipmentBonuses?.parent is { } drawer)
            {
                betterGearBox?.RemoveFromHierarchy();
                betterGearBox = Div("next-gear");
                betterGearTitle = Words("", "next-gear__title");
                betterGearPicture = ItemChip.Picture(null);
                betterGearBox.Add(NextGearHead(betterGearPicture, betterGearTitle, () => betterGearPicture.userData as ItemDefinition));
                betterGearBox.Add(Words("It is in your bank.", "next-gear__text"));
                var buttons = Div("next-gear__buttons");
                betterGearWear = SmallButton("Put it on", WearBetterGear);
                buttons.Add(betterGearWear);
                buttons.Add(SmallButton("Put on all better gear", () => ShowBetterGear(selected)));
                betterGearBox.Add(buttons);
                drawer.Insert(drawer.IndexOf(equipmentBonuses), betterGearBox);
                SetDisplay(betterGearBox, false);
            }
            root.schedule.Execute(RefreshWhatNext).Every(4000);
            root.schedule.Execute(RefreshBetterGear).Every(700);
        }

        // ---- What next ----

        // Something it talks about just changed: the line follows at once, not a few seconds later.
        private bool whatNextQueued;
        private string whatNextBoard;   // quests taken, quests done and bounties done when last looked
        private void QueueWhatNext()
        {
            if (whatNextQueued || whatNextBox == null) return;
            whatNextQueued = true;
            whatNextBox.schedule.Execute(() => { whatNextQueued = false; RefreshWhatNext(); }).StartingIn(250);
        }

        private void RefreshWhatNext()
        {
            if (currentSession == null || whatNextBox == null) return;
            bool hasRoom = !phoneLayout && !skillList.ClassListContains("skill-list--collapsed"); // none beside the small pictures
            if (!hasRoom && !IsGoalsOpen) { SetDisplay(whatNextBox, false); return; } // nobody sees it: no search
            whatNext = NextSteps.For(currentSession, database);
            var first = whatNext.FirstOrDefault();
            SetDisplay(whatNextBox, first != null && hasRoom);
            if (first == null) return;
            whatNextTitle.text = first.Title;
            whatNextBox.tooltip = $"{first.Title}\n{first.Detail}\nClick to go there.";
            DrawGoalIdeas();
        }

        private void DrawGoalIdeas()
        {
            if (goalIdeas == null || !IsGoalsOpen) return;
            goalIdeas.Clear();
            goalIdeas.Add(Words("WHAT NEXT", "goal-panel__title"));
            foreach (var step in whatNext.Take(3))
            {
                var chosen = step;
                var row = new Button(() => FollowNextStep(chosen)) { tooltip = "Click to go there" };
                row.AddToClassList("goal-idea");
                row.Add(Words(step.Title, "goal-idea__title"));
                row.Add(Words(step.Detail, "goal-idea__text"));
                goalIdeas.Add(row);
            }
        }

        private void FollowNextStep(NextStep step)
        {
            if (step == null) return;
            SetGoalsOpen(false);
            OpenFound(step.Link);
            whatNextBox.schedule.Execute(RefreshWhatNext).StartingIn(1500);
        }

        // ---- Better skill gear ----

        private void RefreshBetterGear()
        {
            if (currentSession == null || equipmentToggle == null || selected == null || !IsShown(skillDetailHost)) return;
            // Nothing the answer depends on has changed since the last look: a long search less, more than once a second.
            var look = (currentSession, selected.Id, playerSkills.GetLevel(selected.Id), equipment.Version, inventory.Version);
            if (betterGearKey.Length > 0 && look == betterGearLook) return;
            betterGearLook = look;
            var better = SkillGear.Better(currentSession, database, selected);
            string key = selected.Id + string.Join(",", better.Select(b => b.item.Id));
            if (key == betterGearKey) return;
            betterGearKey = key;
            SetDisplay(betterGearMark, better.Count > 0);
            equipmentToggle.tooltip = better.Count == 0 ? $"Tool and clothes for {selected.DisplayName}"
                : $"Better in your bank:\n{string.Join("\n", better.Select(b => b.item.DisplayName))}";
            equipmentToggle.EnableInClassList("equipment-toggle--better", better.Count > 0);
            SetDisplay(betterGearBox, better.Count > 0);
            betterGearPicture.userData = better.Count > 0 ? better[0].item : null;
            betterGearPicture.image = better.Count > 0 ? ItemImage(better[0].item) : null;
            if (better.Count > 0) betterGearTitle.text = $"Better: {better[0].item.DisplayName}";
            GearLook.MarkName(betterGearTitle, better.Count > 0 ? better[0].item : null);
        }

        private void WearBetterGear()
        {
            if (currentSession == null || selected == null || SkillGear.Better(currentSession, database, selected).FirstOrDefault() is not { item: { } item } best) return;
            equipment.TryEquip(selected.Id, best.slot, item, inventory, playerSkills.GetLevel(selected.Id));
            betterGearKey = "";
            RefreshBetterGear();
        }

        // ---- Every page by its name (GamePages) ----

        private void OpenPage(SearchEntry entry)
        {
            string id = entry.Id;
            if (id.StartsWith("equipment.", StringComparison.Ordinal))
            {
                Select(database.Get(id["equipment.".Length..]) ?? selected);
                if (!IsShown(equipmentDrawer)) ToggleEquipmentDrawer();
                return;
            }
            if (id.StartsWith(GamePages.Setting, StringComparison.Ordinal)) { ShowSetting(id[GamePages.Setting.Length..]); return; }
            if (id == "you" || id.StartsWith("you.", StringComparison.Ordinal)) { ShowRecords(id == "you" ? "you" : id[4..]); return; }
            switch (id)
            {
                case "bank": ShowBank(); break;
                case "camp": ShowCamp(); break;
                case "town": ShowTown(); break;
                case "quests": ShowQuests(); break;
                case "shop": ShowShop(); break;
                case "party": OpenParty(); break;
                case "requests": ShowRequests(); break;
                case "trophies": ShowTrophies(); break;
                case "friends": ShowFriends(); break;
                case "fight": ShowFightingPage(); break;
                case "specials": ShowSpecials(); break;
                case "contracts": ShowContracts(); break;
                case "journal": case "journal.map": ShowJournal(JournalTab.Map); break;
                case "journal.recipes": ShowJournal(JournalTab.Recipes); break;
                case "journal.stories": ShowJournal(JournalTab.Stories); break;
                case "journal.people": ShowJournal(JournalTab.People); break;
                case "journal.sets": ShowJournal(JournalTab.Sets); break;
                case "library": RunShortcut(Shortcuts.Library); break;
                case "looks": OpenShopAt(new SearchEntry { Extra = "outfit", Id = Wardrobe.Items[0].Id }); break;
                case "bankspace": OpenShopAt(new SearchEntry { Extra = "bankspace" }); break;
                case "bounties": OpenBoardTab(BoardTab.Bounties); break;
                case "goals": SetGoalsOpen(true); RefreshWhatNext(); break;
                case "soldlately": ShowSoldLately(); break;
                case "banktabs": ShowBank(); ShowNotice("Press New tab, or right click an item, to make a tab of your own.", listed: false); break;
                case "stopafter": if (RunningWork() is { } work) ShowStopAfter(work); else ShowNotice("Start some work first. Then press Stop after in the bar at the bottom.", listed: false); break;
                case "news": SetNotificationsOpen(true); break;
                case "music": ShowMusic(); break;
                case "mastery":
                    if ((database.Get(entry.Extra) ?? selected ?? database.Get("woodcutting")) is { } ofSkill) OpenMasteryOf(ofSkill);
                    break;
                case "bettergear": ShowBetterGear(); break;
                case "bonuses": if (selected == null) Select(database.Get("woodcutting")); ShowBonuses(); break;
                case "help": ShowHelpTopics(); break;
                case "settings": ShowSetting(null); break;
                case "keys": ShowShortcuts(); break;
            }
        }

        /// <summary>Opens the settings, scrolls to one of them and lights it up.</summary>
        private void ShowSetting(string name)
        {
            SetSoundPanelOpen(true);
            if (soundPanel == null) return;
            if (headerMoreButton != null) PlaceUnder(soundPanel, headerMoreButton); // its own button is inside the closed menu
            if (name == null) return;
            OnceLaidOut(soundPanel, () =>
            {
                var control = soundPanel.Q(name);
                if (control == null) return;
                var row = control.parent.ClassListContains("sound-panel__row") ? control.parent : control;
                row.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(row);
                LightUp(row);
            }, 80);
        }

        // ---- You ----

        /// <summary>The first page of your own window: who you are, and a card for every list behind it.</summary>
        private void DrawYouPage(ScrollView list, Label heading, Label count, VisualElement bar)
        {
            var session = currentSession;
            var skills = database.Skills.Where(s => s != null).ToList();
            heading.text = session.ProfileName + (session.Titles.Chosen is { } title ? $", {title.Name}" : "");
            count.text = $"Total level {playerSkills.TotalLevel(skills):N0}   ·   played {RecordTime(session.Statistics.PlaytimeSeconds)}";
            bar.style.display = DisplayStyle.None;
            var grid = Div("you-grid");
            list.Add(grid);
            void Card(string page, string name, string value, double share, Texture2D picture)
            {
                var card = new Button(() => ShowRecords(page)) { name = "you-" + page };
                card.AddToClassList("records-row");
                card.AddToClassList("you-card");
                var image = new Image { image = picture, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                image.AddToClassList("you-card__picture");
                card.Add(image);
                var body = Div("you-card__body");
                body.Add(Words(name, "you-card__name"));
                body.Add(Words(value, "you-card__value"));
                if (share >= 0)
                {
                    var track = Div("you-card__bar");
                    var fill = Div("you-card__fill");
                    fill.style.width = Length.Percent(100f * Mathf.Clamp01((float)share));
                    track.Add(fill);
                    body.Add(track);
                }
                card.Add(body);
                grid.Add(card);
            }
            void Of(string page, string name, int have, int all, string what, Texture2D picture) =>
                Card(page, name, $"{have:N0} of {all:N0} {what}", all > 0 ? have / (double)all : 0, picture);

            var enemies = RecordEnemies().ToList();
            Of("skills", "Skill levels", playerSkills.TotalLevel(skills), skills.Count * XpTable.MaxLevel, "levels", database.Get("mining")?.Icon);
            Of("achievements", "Achievements", session.Achievements.EarnedCount, AchievementCatalog.ShownTo(session.Achievements).Count, "earned", questIcon);
            Of("titles", "Titles", session.Titles.EarnedCount, session.Titles.All.Count, "earned", database.FindItem("starwood_staff")?.Icon);
            Of("items", "Items found", database.AllItems.Count(i => i != null && session.ItemSets.HasItem(i.Id)), database.AllItems.Count(i => i != null), "found", bankIcon);
            Of("monsters", "Monster book", enemies.Count(e => session.Statistics.MonstersFought.TryGetValue(e.Id, out long n) && n > 0), enemies.Count, "fought", enemies.FirstOrDefault()?.Icon);
            Of("quests", "Quests", session.Quests.GetCompleted().Count(), session.Quests.Definitions.Count, "done", questIcon);
            Of("pets", "Companions", session.Companions.FoundCount, CompanionCatalog.All.Count, "found", database.Get("hunting")?.Icon);
            Card("progress", "Progress", session.Progress.BestDay is { } best ? $"Best day: {ProgressLog.DateOf(best.day).ToString("MMM d", System.Globalization.CultureInfo.InvariantCulture)}, {best.TotalXp:N0} XP" : "Your days as bars", -1, database.Get("farming")?.Icon);
            Card("stats", "Statistics", $"{skills.Sum(s => session.Statistics.ForSkill(s.Id).ActionsCompleted):N0} actions, {skills.Sum(s => playerSkills.GetXp(s.Id)):N0} XP", -1, shopIcon);
        }

        private void DrawAchievementRecords(ScrollView list, VisualElement controls, Action<string, int, int> progress)
        {
            var board = currentSession.Achievements;
            progress("Achievements earned", board.EarnedCount, AchievementCatalog.ShownTo(board).Count);
            RecordBrowser(controls, list, AchievementCatalog.ShownTo(board).OrderBy(a => board.IsEarned(a.Id) ? 1 : 0).ToList(), a => a.NameFor(currentSession), a => board.IsEarned(a.Id), "Earned", a =>
            {
                bool earned = board.IsEarned(a.Id);
                RecordRow(list, a.NameFor(currentSession), $"{a.Text}   /   {a.GoldReward:N0} gold",
                    earned ? "Earned" : $"{Achievements.ProgressOf(a, currentSession):N0} / {a.GoalFor(currentSession):N0}", null, !earned);
            });
        }
    }
}
