using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>One of the two bonuses of a mastery choice.</summary>
    public sealed class MasteryOption
    {
        public string Name { get; }
        public GearPerk Perk { get; }
        public int Amount { get; }
        internal MasteryOption(string name, GearPerk perk, int amount) { Name = name; Perk = perk; Amount = amount; }
        public string Text(string skillId) => Perk == GearPerk.Gold ? $"Also pays gold: {Amount}% of what your items are worth" : GearPerks.Sentence(Perk, Amount, skillId);
    }

    /// <summary>The choice that comes with one step of a skill's Mastery.</summary>
    public sealed class MasteryChoice
    {
        public string SkillId { get; }
        /// <summary>The step of Mastery it belongs to, from 1 (see SkillMasteryCatalog).</summary>
        public int Tier { get; }
        public MasteryOption First { get; }
        public MasteryOption Second { get; }
        /// <summary>The first pick is free; taking the other one later costs this much gold.</summary>
        public int ChangeCost { get; }
        public string Id => SkillId + "." + Tier;
        public string MilestoneId => $"upgrade.{SkillId}.{Tier}";
        public MasteryOption Option(int pick) => pick == 1 ? First : pick == 2 ? Second : null;

        internal MasteryChoice(string skillId, int tier, MasteryOption first, MasteryOption second, int changeCost)
        { SkillId = skillId; Tier = tier; First = first; Second = second; ChangeCost = changeCost; }
    }

    /// <summary>
    /// The second, fourth and last step of Mastery let the player choose one of two bonuses. Both are worth the same: the
    /// percent of XP and the percent of things per hour they add come to the same sum (MasteryChoiceTests measures it).
    /// </summary>
    public static class MasteryChoiceCatalog
    {
        private static readonly int[] Tiers = { 2, 4, 5 };
        private static readonly int[] ChangeCosts = { 10_000, 100_000, 500_000 };

        private static readonly string[] Gathering = { "woodcutting", "mining", "fishing", "herbalism", "hunting" };
        private static readonly string[] Crafting = { "smithing", "woodworking", "cooking", "alchemy", "leatherworking", "weaving", "runecarving" };

        public static readonly IReadOnlyList<MasteryChoice> All = Build();

        private static List<MasteryChoice> Build()
        {
            var all = new List<MasteryChoice>();
            void Add(string skillId, MasteryOption first, MasteryOption second)
            {
                all.Add(new MasteryChoice(skillId, Tiers[0], first, second, ChangeCosts[0]));
                all.Add(new MasteryChoice(skillId, Tiers[1], new MasteryOption("Good Student", GearPerk.Xp, 4), new MasteryOption("Good Trader", GearPerk.Gold, 3), ChangeCosts[1]));
                all.Add(new MasteryChoice(skillId, Tiers[2], new MasteryOption("Second Wind", GearPerk.Again, 2), new MasteryOption("Deep Focus", GearPerk.Insight, 4), ChangeCosts[2]));
            }
            foreach (string id in Gathering) Add(id, new MasteryOption("Quick Hands", GearPerk.Speed, 2), new MasteryOption("Full Baskets", GearPerk.Yield, 5));
            // Most of a crafter's time goes into the materials, so saving those is what being fast is to a gatherer.
            foreach (string id in Crafting) Add(id, new MasteryOption("Nothing Wasted", GearPerk.Save, 2), new MasteryOption("Full Shelves", GearPerk.Yield, 4));
            // What grows already keeps its speed, and a harvest takes hours, so there is no choice for faster crops: it would show late.
            Add("farming", new MasteryOption("Watchful Eye", GearPerk.Insight, 2), new MasteryOption("Rich Soil", GearPerk.Double, 2));
            return all;
        }

        public static IEnumerable<MasteryChoice> ForSkill(string skillId) => All.Where(c => c.SkillId == skillId);
        public static MasteryChoice Find(string skillId, int tier) => All.FirstOrDefault(c => c.SkillId == skillId && c.Tier == tier);
    }

    /// <summary>What a profile chose. A choice opens with its step of Mastery and waits for as long as the player likes.</summary>
    public sealed class MasteryChoices
    {
        private readonly GameSession session;
        private readonly Dictionary<string, int> picks = new(StringComparer.Ordinal);
        private readonly Dictionary<(string skillId, GearPerk perk), int> sums = new();

        public event Action Changed;

        public MasteryChoices(GameSession session) { this.session = session; }

        /// <summary>1 or 2, or 0 when nothing is chosen yet.</summary>
        public int PickOf(MasteryChoice choice) => choice != null && picks.TryGetValue(choice.Id, out int pick) ? pick : 0;
        public bool IsEarned(MasteryChoice choice) => choice != null && session.HasSkillMastery(choice.MilestoneId);
        /// <summary>Earned, and the player has not chosen yet.</summary>
        public bool IsOpen(MasteryChoice choice) => IsEarned(choice) && PickOf(choice) == 0;
        public int OpenCount => MasteryChoiceCatalog.All.Count(IsOpen);
        public bool HasOpen(string skillId)
        {
            foreach (var choice in MasteryChoiceCatalog.All) if (choice.SkillId == skillId && IsOpen(choice)) return true;
            return false;
        }
        /// <summary>How many choices of this skill wait.</summary>
        public int OpenCountOf(string skillId)
        {
            int count = 0;
            foreach (var choice in MasteryChoiceCatalog.All) if (choice.SkillId == skillId && IsOpen(choice)) count++;
            return count;
        }
        /// <summary>The skill to choose for first: the one being trained, or any other with an open choice. Null when nothing waits.</summary>
        public string NextOpenSkill(string training) =>
            HasOpen(training) ? training : MasteryChoiceCatalog.All.FirstOrDefault(IsOpen)?.SkillId;
        public int Sum(string skillId, GearPerk perk) => sums.TryGetValue((skillId ?? "", perk), out int sum) ? sum : 0;

        public int CostOf(MasteryChoice choice, int pick) => PickOf(choice) == 0 || PickOf(choice) == pick ? 0 : choice.ChangeCost;

        /// <summary>Takes the first or second bonus. Free the first time, then for gold. False (nothing changes) when it is not earned, taken already or the gold is missing.</summary>
        public bool Choose(MasteryChoice choice, int pick)
        {
            if (!IsEarned(choice) || choice.Option(pick) == null || PickOf(choice) == pick || !session.TakeGold(CostOf(choice, pick))) return false;
            Put(choice, pick);
            Changed?.Invoke();
            return true;
        }

        /// <summary>The picks of a skill that was reset are gone: earning a step again opens its choice anew.</summary>
        internal void Forget(string skillId)
        {
            foreach (var choice in MasteryChoiceCatalog.ForSkill(skillId)) picks.Remove(choice.Id);
            foreach (var key in sums.Keys.Where(k => k.skillId == skillId).ToList()) sums.Remove(key);
            Changed?.Invoke();
        }

        private void Put(MasteryChoice choice, int pick)
        {
            if (choice.Option(PickOf(choice)) is { } old) sums[(choice.SkillId, old.Perk)] -= old.Amount;
            picks[choice.Id] = pick;
            var now = choice.Option(pick);
            sums[(choice.SkillId, now.Perk)] = Sum(choice.SkillId, now.Perk) + now.Amount;
        }

        internal void Save(SaveData data)
        {
            foreach (var pair in picks) data.masteryChoices.Add(new ItemCountEntry { id = pair.Key, count = pair.Value });
        }

        internal void Restore(SaveData data)
        {
            picks.Clear();
            sums.Clear();
            if (data?.masteryChoices == null) return;
            foreach (var entry in data.masteryChoices)
                if (MasteryChoiceCatalog.All.FirstOrDefault(c => c.Id == entry.id) is { } choice && IsEarned(choice) && entry.count is 1 or 2)
                    Put(choice, (int)entry.count);
        }
    }
}
