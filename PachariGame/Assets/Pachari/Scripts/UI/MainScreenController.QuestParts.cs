using System.Collections.Generic;
using System.Linq;
using Pachari.Audio;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// Quests that ask for several things: a line for each, with its picture, how much is given and how much lies in the bank, the
    /// skill that makes it and the way there. And the quests from before the place where the player is, folded away under the others.
    /// </summary>
    public partial class MainScreenController
    {
        private bool showLeftBehind;
        private string questGoods = "";
        private float questGoodsClock;

        /// <summary>What the Active tab shows: the quests of now, the next one to come, then those left behind.</summary>
        private static List<QuestDefinition> ActiveQuests(QuestJournal journal)
        {
            var quests = journal.GetActiveOrAvailable().ToList();
            if (journal.GetNextLocked() is { } next) quests.Insert(quests.Count(q => !journal.IsLeftBehind(q)), next);
            return quests;
        }

        private VisualElement LeftBehindHeader(QuestJournal journal, List<QuestDefinition> left)
        {
            int ready = left.Count(q => journal.HasGoodsFor(q) || journal.GetProgress(q.Id)?.progress >= q.Goal);
            var row = Div("quest-left");
            row.Add(Words((left.Count == 1 ? "1 quest from earlier. It holds nothing up and still pays." : $"{left.Count} quests from earlier. They hold nothing up and still pay.") +
                (ready > 0 ? $" Something waits at {ready} of them." : ""), "quest-left__text"));
            row.Add(SmallButton(showLeftBehind ? "Hide" : "Show", () => { showLeftBehind = !showLeftBehind; RefreshQuestView(); }));
            return row;
        }

        /// <summary>One line for each thing the quest asks for.</summary>
        private VisualElement QuestPartRows(QuestDefinition quest, bool running)
        {
            var rows = Div("quest-parts");
            foreach (var part in quest.Parts) rows.Add(QuestPartRow(quest, part, running));
            return rows;
        }

        private VisualElement QuestPartRow(QuestDefinition quest, QuestPart part, bool running)
        {
            var journal = currentSession.Quests;
            int done = journal.DoneOf(quest, part), left = part.Count - done;
            var row = Div("quest-part");
            if (left == 0) row.AddToClassList("quest-part--done");
            var item = part.Kind == QuestPartKind.Bring ? database.FindItem(part.TargetId) : null;
            var maker = item != null ? QuestGoods.MakerOf(database, item.Id) : null;
            string skillId = part.Kind == QuestPartKind.Defeat ? part.Style : part.TargetId;
            var picture = item != null ? item.Icon : part.Kind == QuestPartKind.TowerFloor ? database.Get("defence")?.Icon : database.Get(skillId)?.Icon;
            var icon = new Image { image = picture, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            icon.AddToClassList("quest-part__icon");
            row.Add(icon);

            var words = Div("quest-part__words");
            var name = Words(NextSteps.PartName(database, part), "quest-part__name");
            words.Add(name);
            if (maker is { } from)
            {
                int level = currentSession.Skills.GetLevel(from.skill.Id);
                bool missing = left > 0 && level < from.level;
                var skill = Words($"{from.skill.DisplayName} level {from.level}" + (missing ? $", you are {level}" : ""), "quest-part__skill");
                if (missing) skill.AddToClassList("quest-part__skill--missing");
                words.Add(skill);
            }
            if (item != null)
            {
                GearLook.MarkName(name, item);
                RegisterItemTooltip(words, item);
                MakeItemLink(words, item);
            }
            row.Add(words);
            row.Add(Words(QuestPartCount(quest, part, done, left, running), "quest-part__count"));

            bool enough = left == 0 || journal.CanGive(quest, part) >= left;
            var way = running && !enough ? NextSteps.PartGoal(currentSession, database, part) : null;
            var go = SmallButton("Go there", () => { if (way != null) OpenFound(way.Value.link); });
            go.tooltip = way?.text ?? "";
            go.style.visibility = way != null ? Visibility.Visible : Visibility.Hidden; // the columns stay in line
            row.Add(go);
            return row;
        }

        private string QuestPartCount(QuestDefinition quest, QuestPart part, int done, int left, bool running)
        {
            if (left == 0) return part.Kind == QuestPartKind.Bring ? $"{part.Count:N0} given" : "Done";
            if (part.Kind != QuestPartKind.Bring) return $"{done:N0} of {part.Count:N0}";
            long have = inventory.Count(part.TargetId), spare = currentSession.Quests.Spare(part.TargetId);
            string bank = have > 0 && inventory.IsLocked(part.TargetId) ? $"{have:N0} in the bank, locked" : spare < have ? $"{have:N0} in the bank, {have - spare:N0} kept for a gear set" : $"{have:N0} in the bank";
            return (running ? $"{done:N0} of {part.Count:N0} given" : $"{part.Count:N0} needed") + $"\n{bank}";
        }

        /// <summary>"Hand over", when the bank has something the quest still needs; null when not.</summary>
        private Button HandOverButton(QuestDefinition quest)
        {
            var journal = currentSession.Quests;
            if (!quest.Parts.Any(p => journal.CanGive(quest, p) > 0)) return null;
            var button = new Button(() => { if (journal.HandOver(quest.Id)) WantCue(Cue.Donate); }) { text = "Hand over" };
            button.tooltip = "Gives everything the quest still needs, as far as your bank has it. What you wear or locked stays with you.";
            button.AddToClassList("button");
            button.AddToClassList("button--primary");
            button.AddToClassList("quest-card__action");
            return button;
        }

        /// <summary>The bank is no news to the quests: the board and its number are drawn again when goods for one came or went.</summary>
        private void TickQuestGoods(float deltaSeconds)
        {
            questGoodsClock += deltaSeconds;
            if (questGoodsClock < 1f || currentSession == null) return;
            questGoodsClock = 0;
            var journal = currentSession.Quests;
            bool shown = boardTab == BoardTab.Story && questView?.style.display == DisplayStyle.Flex;
            string now = string.Join(" ", journal.GetActiveOrAvailable().Where(q => q.Parts.Count > 0)
                .Select(q => shown ? string.Join(",", q.Parts.Select(p => journal.CanGive(q, p))) : journal.HasGoodsFor(q) ? "1" : "0"));
            if (now == questGoods) return;
            questGoods = now;
            questsDirty = true;
        }
    }
}
