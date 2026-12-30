using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The Quest Board on a computer: the four parts of the board as words in one line, what is shown on one wooden board, and the smaller choices on the beam below.
    /// The phone keeps its own cards (QuestBoardExtras, Companions and Achievements draw them).
    /// </summary>
    public partial class MainScreenController
    {
        private VisualElement questHead, achievementChoice;
        private string petShown;

        private Image bountySign; // stands before the line about the bounties, which is their heading on a computer

        /// <summary>On a computer the act and the count stand at the right of the head, on the phone in the line above the cards.</summary>
        private void PlaceQuestHead()
        {
            var (head, line) = (questView?.Q(className: "quest-header"), questView?.Q(className: "quest-board-line"));
            if (head == null || line == null) return;
            if (questHead?.parent != null && questHead.parent != head) questHead = null; // the screen was set up again
            bool there = questHead?.parent != null;
            if (there != phoneLayout) return;
            if (phoneLayout)
            {
                questHead.RemoveFromHierarchy();
                achievementChoice.RemoveFromHierarchy();
                bountySign.RemoveFromHierarchy();
                line.Insert(1, questActBanner);
                line.Add(questCountLabel);
                return;
            }
            head.Add(questHead = Div("quest-head"));
            SoftShade.Behind(head);
            questHead.Add(questActBanner);
            questHead.Add(questCountLabel);
            line.Insert(0, achievementChoice = Div("quest-views", "quest-views--achievements"));
            line.Insert(0, bountySign = Signs.Picture(Signs.DailyBounty, "quest-board-line__sign"));
            SoftShade.Behind(line);
        }

        // The act and how far it is, on the first of the four parts. The others have their own count.
        private void ShowActInHead()
        {
            if (phoneLayout) return;
            var journal = currentSession.Quests;
            int act = journal.CurrentActNumber;
            var (done, all) = QuestBoardWords.ActCount(journal, act);
            questActBanner.text = QuestBoardWords.ActName(journal, act);
            if (questViewMode != QuestJournalView.Active) questBoardStatus.text += $" {questCountLabel.text}.";
            questCountLabel.text = $"{done} of {all}";
        }

        // ---- the bounties: three beside each other ----

        private (VisualElement, Action) BountyPlace(int index)
        {
            var bounties = currentSession.Bounties;
            var bounty = bounties.Today[index];
            var place = Div("bounty");
            place.EnableInClassList("bounty--claimed", bounty.Claimed);
            place.Add(ContractImage(database?.Get(bounty.Kind == BountyKind.Fight ? "melee" : bounty.SkillId)?.Icon, "bounty__picture"));
            place.Add(Words(BountyCalendar.Describe(bounty), "bounty__title"));
            place.Add(Words(BountyCalendar.Rule(bounty, database), "bounty__rule"));
            var bar = Div("bounty__bar");
            var fill = Div("bounty__fill");
            bar.Add(fill);
            place.Add(bar);
            var status = Words("", "bounty__count");
            place.Add(status);
            var pay = Div("bounty__pay");
            pay.Add(Words($"{bounty.Gold:N0} gold", "bounty__gold"));
            if (!string.IsNullOrEmpty(bounty.RewardItemId) && database?.FindItem(bounty.RewardItemId) is { } item)
            {
                var goods = Div("bounty__goods");
                goods.Add(ContractImage(item.Icon, "bounty__item"));
                goods.Add(Words($"{bounty.RewardItemCount:N0}", "bounty__gold"));
                RegisterItemTooltip(goods, item);
                MakeItemLink(goods, item);
                pay.Add(goods);
            }
            place.Add(pay);
            if (!bounty.Claimed)
            {
                var button = new Button { text = bounty.Done ? "Claim reward" : "Go there" };
                button.AddToClassList("button");
                button.AddToClassList("button--primary");
                button.AddToClassList("bounty__do");
                button.clicked += () => DoBounty(index);
                place.Add(button);
                if (!bounty.Done) place.Add(GoalPinButton(GoalKind.Bounty, index.ToString(), index));
            }

            void Fill()
            {
                var now = bounties.Today[index];
                status.text = now.Claimed ? "Reward claimed" : now.Done ? "Done! Your reward is ready" : $"{now.Progress:N0} of {now.Goal:N0}";
                fill.style.width = Length.Percent(100f * Mathf.Clamp01(now.Progress / (float)now.Goal));
            }
            return (place, Fill);
        }

        // ---- the companions on their shelves, and the chosen one large ----

        private void DrawCompanionShelves()
        {
            var pets = currentSession.Companions;
            questBoardStatus.text = $"They join you while you train their skill, at the latest after {Companions.SureHours} hours. Each helps in it by itself, and grows until it helps twice as much.";
            var all = CompanionCatalog.All;
            var shown = all.FirstOrDefault(p => p.Id == petShown) ?? pets.AtCamp ?? all.FirstOrDefault(p => pets.Has(p.Id)) ?? all.OrderByDescending(p => pets.HoursToward(p.SkillId)).First();
            petShown = shown.Id;
            var place = Div("pets");
            var shelves = Div("pets__shelves");
            int beside = GameSettings.TextPercent > 100 ? 5 : 6; // three shelves hold all of them without scrolling; large names need more room
            for (int from = 0; from < all.Count; from += beside)
            {
                var shelf = Div("pets__shelf");
                for (int i = from; i < from + beside; i++) shelf.Add(i < all.Count ? CompanionOnShelf(all[i], all[i] == shown) : Div("pets__one"));
                shelves.Add(shelf);
            }
            place.Add(shelves);
            place.Add(CompanionShown(shown));
            questList.Add(place);
        }

        private Button CompanionOnShelf(Companion pet, bool shown)
        {
            bool known = currentSession.Companions.Has(pet.Id);
            var one = new Button { name = "pet-" + pet.SkillId };
            one.clicked += () => { petShown = pet.Id; petPicked = one.name; RefreshQuestView(); };
            one.AddToClassList("pets__one");
            one.EnableInClassList("pets__one--missing", !known);
            one.EnableInClassList("pets__one--shown", shown);
            one.Add(ContractImage(CompanionArt.Icon(pet, currentSession.Companions.StageOf(pet.Id)), "pets__picture"));
            one.Add(Words(known ? pet.Name : SkillName(pet.SkillId), "pets__name"));
            return one;
        }

        private VisualElement CompanionShown(Companion pet)
        {
            var pets = currentSession.Companions;
            bool known = pets.Has(pet.Id);
            var side = Div("pets__shown");
            side.EnableInClassList("pets__one--missing", !known);
            side.Add(ContractImage(CompanionArt.Icon(pet, pets.StageOf(pet.Id)), "pets__large"));
            side.Add(Words(known ? $"{pet.Name} the {pets.KindOf(pet)}" : "Not found yet", "pets__title"));
            side.Add(Words(known ? pet.Blurb : $"May join you while you train {SkillName(pet.SkillId)}, for sure after {Companions.SureHours} hours ({pets.HoursToward(pet.SkillId)} done).", "pets__text"));
            side.Add(Words(HelpOf(pet), "pets__help"));
            if (known) side.Add(GrowthBar(pets, pet));
            if (known) side.Add(CampButton(pet));
            if (pet.Id == pets.FreeId) side.Add(Words("Joined you for finishing Act 1. It is the only one that is ever given for free.", "pets__text"));
            return side;
        }

        // ---- the achievements: a line for each ----

        private VisualElement AchievementRow(Achievement achievement)
        {
            var board = currentSession.Achievements;
            bool earned = board.IsEarned(achievement.Id);
            var row = Div("achievement");
            row.EnableInClassList("achievement--earned", earned);
            var words = Div("achievement__words");
            words.Add(Words(achievement.NameFor(currentSession), "achievement__name"));
            words.Add(Words(achievement.Text, "achievement__text"));
            row.Add(words);
            var way = Div("achievement__way");
            long goal = achievement.GoalFor(currentSession), progress = Achievements.ProgressOf(achievement, currentSession);
            if (!earned && goal > 1)
            {
                way.Add(Words($"{progress:N0} of {goal:N0}", "achievement__count"));
                var bar = Div("bounty__bar");
                var fill = Div("bounty__fill");
                fill.style.width = Length.Percent(100f * Mathf.Clamp01(progress / (float)goal));
                bar.Add(fill);
                way.Add(bar);
            }
            row.Add(way);
            row.Add(Words(earned ? "Earned" : $"{achievement.GoldReward:N0} gold", "achievement__pay"));
            return row;
        }
    }
}
