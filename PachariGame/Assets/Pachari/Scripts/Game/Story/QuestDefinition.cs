using System;
using System.Collections.Generic;

namespace Pachari.Game
{
    /// <summary>Parts: goods to hand over, and wins, levels or floors beside them (see <see cref="QuestPart"/>).</summary>
    public enum QuestObjectiveKind { SkillActions, EnemyDefeats, Parts }
    public enum QuestJournalView { Active, All, Completed }

    /// <summary>The mark at a building of the town (see QuestJournal.MarkAt).</summary>
    public enum QuestMark { None, Waiting, Ready }

    public sealed class QuestItemReward
    {
        public IReadOnlyList<string> ItemIds { get; }
        public long Quantity { get; }
        /// <summary>The items are one for each fighting style, in the order melee, ranged, magic: the player gets the one of theirs. Else they get the first that exists.</summary>
        public bool IsForTheStyle { get; private set; }

        public QuestItemReward(long quantity, params string[] itemIds)
        {
            ItemIds = itemIds ?? Array.Empty<string>();
            Quantity = Math.Max(1, quantity);
        }

        /// <summary>Material for the gear of the style the player fights with. The gear itself is never a reward of the story: it is crafted.</summary>
        public static QuestItemReward ForTheStyle(long quantity, string melee, string ranged, string magic) => new(quantity, melee, ranged, magic) { IsForTheStyle = true };

        /// <summary>The health potion whose ingredients are given; null for a reward that is given itself.</summary>
        public string Brews { get; private set; }

        /// <summary>What so many of a health potion are brewed from, by the recipe of the moment.</summary>
        public static QuestItemReward ToBrew(long potions, string potionId) => new(potions, potionId) { Brews = potionId };

        /// <summary>The ids that may be given to somebody with this style, the best first.</summary>
        public IReadOnlyList<string> IdsFor(string style) => IsForTheStyle ? new[] { ItemIds[style == "ranged" ? 1 : style == "magic" ? 2 : 0] } : ItemIds;
    }

    public sealed class QuestDefinition
    {
        /// <summary>The reward goes to the best fighting style of the player.</summary>
        public const string AnyStyle = "offence";

        public string Id { get; internal set; }
        public string Title { get; internal set; }
        /// <summary>What is told about it; empty while the story is switched off (StorySwitch), like the giver, the place and how its act begins and ends.</summary>
        public string Description { get => Told(ToldDescription); internal set => ToldDescription = value; }
        internal string ToldDescription { get; private set; }
        private static string Told(string text) => StorySwitch.IsOn ? text : "";
        /// <summary>The name of the person who asks for it; empty for nobody.</summary>
        public string Giver { get => Told(ToldGiver); internal set => ToldGiver = value; }
        internal string ToldGiver { get; private set; } = "";
        /// <summary>Where that is: the id of a building of the town, or StoryGivers.Fire for everybody who is met outside of it.</summary>
        public string Place { get => StorySwitch.IsOn ? toldPlace : StoryGivers.Fire; internal set => toldPlace = value; }
        private string toldPlace = StoryGivers.Fire;
        /// <summary>The building of the town where it is given, or null outside of it.</summary>
        public TownCatalog.Building Building => TownCatalog.Find(Place);
        /// <summary>"Marla Flint, Blacksmith" for the card, or only the name for somebody outside the town; empty without a giver.</summary>
        public string GivenBy => Giver.Length > 0 && Building is { } building ? $"{Giver}, {building.Name}" : Giver;
        public QuestObjectiveKind Objective => Parts.Count > 0 ? QuestObjectiveKind.Parts
            : string.IsNullOrEmpty(SkillId) ? QuestObjectiveKind.EnemyDefeats : QuestObjectiveKind.SkillActions;
        /// <summary>The skill whose jobs count, for a quest that counts jobs.</summary>
        public string SkillId { get; internal set; }
        public string TargetEnemyId { get; internal set; }
        public IReadOnlyList<QuestPart> Parts { get; internal set; } = Array.Empty<QuestPart>();
        private int goal = 1;
        /// <summary>The number that ends it: jobs, wins, the pieces of its only part, or how many parts it has.</summary>
        public int Goal { get => Parts.Count == 0 ? goal : Parts.Count == 1 ? Parts[0].Count : Parts.Count; internal set => goal = Math.Max(1, value); }
        /// <summary>What it asked for when it only counted jobs or what was made (0: it is new). What was done then counts as the same share now.</summary>
        public int OldGoal { get; internal set; }

        public int ActNumber { get; internal set; } = 1;
        public string ActTitle { get; internal set; }
        /// <summary>Its number in the act, from 1.</summary>
        public int Step { get; internal set; }
        /// <summary>Quests of one stop are open side by side; the next stop opens when all of them are done. Counted through the whole story.</summary>
        public int Stop { get; private set; }
        /// <summary>The stop at which it begins: its own, or an earlier one for something that takes its time beside other work.</summary>
        public int Opens { get; private set; }
        /// <summary>So many stops the story goes on before it waits for this quest.</summary>
        public int MayTake { get; internal set; }
        internal void PlaceAt(int stop) => (Opens, Stop) = (stop, stop + MayTake);
        public string RequiredSkillId { get; internal set; }
        public int RequiredSkillLevel { get; internal set; } = 1;
        public bool IsActFinal { get; internal set; }

        public int GoldReward { get; internal set; }
        public string XpSkillId { get; internal set; }
        public int XpReward { get; internal set; }
        public IReadOnlyList<QuestItemReward> ItemRewards { get; internal set; } = Array.Empty<QuestItemReward>();
        public int ActGoldReward { get; internal set; }
        public string ActXpSkillId { get; internal set; }
        public int ActXpReward { get; internal set; }
        public IReadOnlyList<QuestItemReward> ActItemRewards { get; internal set; } = Array.Empty<QuestItemReward>();
        /// <summary>What the board says when this act's finale is filed; empty uses the standard line.</summary>
        public string ActEnding { get => Told(toldEnding); internal set => toldEnding = value; }
        private string toldEnding;
        /// <summary>How the act begins, for the board and the window that ends the act before.</summary>
        public string ActOpening { get => Told(ToldOpening); internal set => ToldOpening = value; }
        internal string ToldOpening { get; private set; }
    }

    /// <summary>Puts the quests of the story in order (acts, stops and steps) and gives them their words from StoryTexts.</summary>
    internal sealed class StoryBook
    {
        public readonly List<QuestDefinition> Quests = new();
        private int act, stop, step;
        private string title, opening, ending;

        public void Act(int number) { act = number; (title, opening, ending) = StoryTexts.Acts[number]; step = 0; }

        /// <summary>Quests that are open side by side. The next stop waits for all of them.</summary>
        public void Stop(params QuestDefinition[] quests)
        {
            stop++;
            foreach (var quest in quests)
            {
                (quest.Title, quest.Description) = StoryTexts.Quests[quest.Id];
                (quest.Giver, quest.Place) = StoryGivers.Of(quest.Id);
                quest.ActNumber = act;
                quest.ActTitle = title;
                quest.ActOpening = opening;
                if (quest.IsActFinal) quest.ActEnding = $"{title} complete! {ending}";
                quest.PlaceAt(stop);
                quest.Step = ++step;
                Quests.Add(quest);
            }
        }

        public static QuestItemReward R(long count, params string[] ids) => new(count, ids);
        /// <summary>Material for a knight, an archer or a mage, whichever the player is.</summary>
        public static QuestItemReward ForStyle(long count, string melee, string ranged, string magic) => QuestItemReward.ForTheStyle(count, melee, ranged, magic);
        /// <summary>Everything it takes to brew so many of a health potion.</summary>
        public static QuestItemReward Brew(long potions, string potionId) => QuestItemReward.ToBrew(potions, potionId);

        /// <summary>
        /// A quest that is paid by the hours its goods take (without bonuses, the materials too): gold for all of them, and XP for half
        /// of them. The other half was earned with the work.
        /// </summary>
        public static QuestDefinition Goods(string id, int level, double hours, string xpSkill, QuestItemReward[] rewards, params QuestPart[] parts) =>
            new() { Id = id, Parts = parts, ItemRewards = rewards,
                GoldReward = QuestPay.Gold(level, hours), XpSkillId = xpSkill, XpReward = QuestPay.Xp(level, hours / 2) };

        /// <summary>A quest that once only counted what was made, up to this number.</summary>
        public static QuestDefinition WasSmaller(int oldGoal, QuestDefinition quest) { quest.OldGoal = oldGoal; return quest; }
    }
}
