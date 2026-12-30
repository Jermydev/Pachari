using System;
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

        private (VisualElement, Action) LeftBehindHeader()
        {
            var row = Div("quest-left");
            var text = Words("", "quest-left__text");
            row.Add(text);
            row.Add(SmallButton(showLeftBehind ? "Hide" : "Show", () => { showLeftBehind = !showLeftBehind; RefreshQuestView(); }));
            return (row, () =>
            {
                var journal = currentSession.Quests;
                var left = journal.GetActiveOrAvailable().Where(journal.IsLeftBehind).ToList();
                int ready = left.Count(q => journal.HasGoodsFor(q) || journal.GetProgress(q.Id)?.progress >= q.Goal);
                text.text = (left.Count == 1 ? "1 optional quest from earlier. The story does not wait for it, and it still pays." : $"{left.Count} optional quests from earlier. The story does not wait for them, and they still pay.") +
                    (ready > 0 ? $" Something waits at {ready} of them." : "");
            });
        }

        // What the building asks for on the way to that level: each good with its picture.
        private VisualElement BuildingGoods(QuestPart part)
        {
            const string style = "quest-part__skill";
            var goods = Div("quest-part__goods");
            goods.Add(Words("Bring", style));
            var needs = TownNeeds.For(part.TargetId, part.Count);
            for (int i = 0; i < needs.Count; i++)
            {
                var item = needs[i].IsGold ? null : database.FindItem(needs[i].ItemId);
                string words = $"{needs[i].Count:N0} {(needs[i].IsGold ? "gold" : item?.DisplayName ?? needs[i].ItemId)}";
                if (i > 0 && i == needs.Count - 1) words = "and " + words; else if (i < needs.Count - 2) words += ",";
                goods.Add(ItemChip.Of(item, words, style));
            }
            return goods;
        }

        /// <summary>One line for a thing the quest asks for, and what writes the numbers of now into it.</summary>
        private (VisualElement, Action) QuestPartRow(QuestDefinition quest, QuestPart part, bool running)
        {
            var journal = currentSession.Quests;
            var row = Div("quest-part");
            var item = part.Kind == QuestPartKind.Bring ? database.FindItem(part.TargetId) : null;
            var maker = item != null ? QuestGoods.MakerOf(database, item.Id) : null;
            string skillId = part.Kind == QuestPartKind.Defeat ? part.Style : part.TargetId;
            var foe = part.Kind == QuestPartKind.Defeat ? NextSteps.EnemyOf(database, part.TargetId) : default;
            bool only = !phoneLayout && quest.Parts.Count == 1; // then the button of the quest leads there already
            var picture = item != null ? item.Icon : foe.enemy != null ? foe.enemy.Icon : part.Kind == QuestPartKind.TowerFloor ? database.Get("defence")?.Icon : part.Kind == QuestPartKind.Building ? townIcon : database.Get(skillId)?.Icon;
            var icon = new Image { image = picture, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            icon.AddToClassList("quest-part__icon");
            row.Add(icon);

            var words = Div("quest-part__words");
            var name = Words(NextSteps.PartName(database, part), "quest-part__name");
            words.Add(name);
            var skill = maker != null || foe.enemy != null ? Words(foe.enemy != null ? $"{foe.area.DisplayName}, level {foe.enemy.Level}" : "", "quest-part__skill") : null;
            if (skill != null) words.Add(skill);
            if (part.Kind == QuestPartKind.Building) words.Add(BuildingGoods(part));
            if (item != null)
            {
                GearLook.MarkName(name, item);
                ItemHover.MarkRow(row, () => item, icon, words);
                MakeItemLink(words, item);
                icon.RegisterCallback<ClickEvent>(e => { e.StopPropagation(); ShowItemInfo(item); });
            }
            row.Add(words);
            var count = Words("", "quest-part__count");
            row.Add(count);
            Action click = null;
            var go = SmallButton("", () => click?.Invoke());
            go.AddToClassList("quest-part__go");
            row.Add(go);

            void Fill()
            {
                int done = journal.DoneOf(quest, part), left = part.Count - done;
                row.EnableInClassList("quest-part--done", left == 0);
                if (maker is { } from)
                {
                    int level = currentSession.Skills.GetLevel(from.skill.Id);
                    bool missing = left > 0 && level < from.level && database.FindSourceAction(part.TargetId)?.IsAhead(currentSession.Skills) != false;
                    // Also what it is made from, and the rod for a fish: no level may turn up only at the workbench.
                    string also = left > 0 ? QuestBoardWords.Also(currentSession, database, part.TargetId, left - Math.Min(left, inventory.Count(part.TargetId))) : null;
                    skill.text = $"{from.skill.DisplayName} level {from.level}" + (missing ? $", you are {level}" : "") + (also != null ? $"  ·  {also}" : "");
                    skill.EnableInClassList("quest-part__skill--missing", missing || also != null);
                }
                count.text = QuestPartCount(quest, part, done, left, running);

                int inUse = journal.CanGiveInUse(quest, part);
                bool enough = left == 0 || journal.CanGive(quest, part) >= left;
                var way = running && !enough && inUse == 0 ? NextSteps.PartGoal(currentSession, database, part, quest) : null;
                if (only) SetDisplay(go, inUse > 0);
                go.style.visibility = inUse > 0 || way != null ? Visibility.Visible : Visibility.Hidden; // the columns stay in line
                go.text = inUse > 0 ? GiveInUse : "Go there";
                go.tooltip = inUse > 0 ? "You use these now, so Hand over leaves them. This asks you first." : way?.text ?? "";
                click = inUse > 0 ? () => AskToGiveInUse(part.TargetId, inUse, () => { if (journal.HandOverInUse(quest.Id, part.Key, inUse)) WantCue(Cue.Donate); })
                    : way != null ? () => OpenFound(way.Value.link) : null;
            }
            return (row, Fill);
        }

        private const string GiveInUse = "Give these too";

        /// <summary>The potions, arrows or bait in their slot: says what they are and what is left, and gives them only after a yes.</summary>
        private void AskToGiveInUse(string itemId, long count, Action give) =>
            AskFirst(currentSession.InUseQuestion(itemId, count), currentSession.InUseRest(itemId, count), "Keep them", $"Give {count:N0}", give);

        private string QuestPartCount(QuestDefinition quest, QuestPart part, int done, int left, bool running)
        {
            if (left == 0) return part.Kind == QuestPartKind.Bring ? $"{part.Count:N0} given" : "Done";
            if (part.Kind != QuestPartKind.Bring) return $"{done:N0} of {part.Count:N0}";
            long have = inventory.Count(part.TargetId), spare = currentSession.Quests.Spare(part.TargetId);
            string bank = currentSession.IsInUse(part.TargetId) ? $"{have:N0} in your slot" + (inventory.IsLocked(part.TargetId) ? ", locked" : "") : have > 0 && inventory.IsLocked(part.TargetId) ? $"{have:N0} in the bank, locked" : spare < have ? $"{have:N0} in the bank, {have - spare:N0} kept for a gear set" : $"{have:N0} in the bank";
            return (running ? $"{done:N0} of {part.Count:N0} given" : $"{part.Count:N0} needed") + $"\n{bank}";
        }

        private const string HandOverTip = "Gives everything the quest still needs, as far as your bank has it. What you wear or have locked stays with you, and so do the potions, arrows and bait in your slots.";

        /// <summary>The bank is no news to the quests: the numbers on the board and beside its name are written again when goods for one came or went.</summary>
        private void TickQuestGoods(float deltaSeconds)
        {
            questGoodsClock += deltaSeconds;
            if (questGoodsClock < 1f || currentSession == null) return;
            questGoodsClock = 0;
            var journal = currentSession.Quests;
            bool shown = boardTab == BoardTab.Story && questView?.style.display == DisplayStyle.Flex || town?.Visible == true && HasTownQuests;
            string now = string.Join(" ", journal.GetActiveOrAvailable().Where(q => q.Parts.Count > 0)
                .Select(q => shown ? string.Join(",", q.Parts.Select(p => (inventory.Count(p.TargetId), journal.CanGive(q, p), journal.CanGiveInUse(q, p)))) : journal.HasGoodsFor(q) ? "1" : "0"));
            if (now == questGoods) return;
            questGoods = now;
            questsDirty = true;
        }
    }
}
