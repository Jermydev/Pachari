using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>What a fight came to for this player: shown on the page after it.</summary>
    public sealed class RaidResult
    {
        public RaidBoss Boss;
        public bool Won;
        /// <summary>The fight was cut off (the host left): nothing is won or lost.</summary>
        public bool CutShort;
        public string Reason = "";
        public long Gold;
        public List<(string skillId, long xp)> Xp = new();
        public List<(ItemDefinition item, int count)> Loot = new();
        public bool NewTrophy;
        /// <summary>In a dungeon: the map to Starfall Summit was there too.</summary>
        public bool FoundMap;
        public double Damage;
        public int PotionsUsed;
        /// <summary>The player did too little for the whole reward.</summary>
        public bool SmallPart;
        public List<RaidFighterLine> Group = new();
    }

    /// <summary>What raids pay. The gold and XP of a win are about twice what the same time in the best area gives at that level.</summary>
    public static class RaidRewards
    {
        /// <summary>The best area pays this much less for every level down, so a low player can't be carried to a high boss's XP.</summary>
        private const double LessPerLevel = .93;

        /// <summary>The share of the gold and XP this player gets, from what they did of an even part.</summary>
        public static double Share(bool won, double damage, double evenPart)
        {
            double part = evenPart > 0 ? Math.Max(0, damage / evenPart) : 0;
            return won ? Math.Min(1, part / RaidCatalog.FairPart) : RaidCatalog.LostShare * Math.Min(1, part);
        }

        public static void Roll(RaidResult result, double share, int level, Func<string, double> damageWith, SkillDatabase database, Random random)
        {
            var boss = result.Boss;
            result.Gold = (long)Math.Round(boss.Gold * share);
            double xp = boss.Xp * share * Math.Pow(LessPerLevel, Math.Max(0, boss.Level - level));
            double all = RaidFighter.Styles.Sum(damageWith);
            if (all > 0)
                foreach (string style in RaidFighter.Styles)
                    AddXp(result, style, xp * damageWith(style) / all);
            AddXp(result, "defence", xp / 2);
            result.SmallPart = result.Won && share < 1;
            if (!result.Won || share < 1) return;
            AddLoot(result, database.FindItem(boss.ShardId), random.Next(RaidCatalog.MinimumShards, RaidCatalog.MaximumShards + 1));
            if (random.Next(100) < RaidCatalog.GearDropPercent)
                AddLoot(result, database.FindItem(boss.GearIds[random.Next(boss.GearIds.Count)]), 1);
        }

        /// <summary>The giant pays gold by level and shards of bosses the player can use (at least the first one's).</summary>
        public static void RollGiant(RaidResult result, int level, SkillDatabase database, Random random)
        {
            result.Won = true;
            result.Gold = (long)RaidCatalog.Giant.Gold * level;
            var bosses = RaidCatalog.Bosses.Where(b => b.Level <= Math.Max(level, RaidCatalog.Bosses[0].Level)).ToList();
            for (int i = 0; i < RaidCatalog.GiantShards; i++)
                AddLoot(result, database.FindItem(bosses[random.Next(bosses.Count)].ShardId), 1);
        }

        private static void AddXp(RaidResult result, string skillId, double xp)
        {
            long whole = (long)Math.Round(xp);
            if (whole > 0) result.Xp.Add((skillId, whole));
        }

        internal static void AddLoot(RaidResult result, ItemDefinition item, int count)
        {
            if (item == null) return;
            int known = result.Loot.FindIndex(l => l.item == item);
            if (known < 0) result.Loot.Add((item, count));
            else result.Loot[known] = (item, result.Loot[known].count + count);
        }

        /// <summary>
        /// XP for each point of damage on the giant: a little under the best area at this level, where the player also
        /// waits for the next enemy. A weekend at the giant costs no training that way.
        /// </summary>
        public static double GiantXpPerDamage(SkillDatabase database, int level)
        {
            double best = 0;
            foreach (var area in database.CombatAreas)
                foreach (var enemy in area.Enemies)
                    if (enemy != null && enemy.Level <= level) best = Math.Max(best, enemy.ExperienceReward / (double)enemy.MaximumHealth);
            return best * .8;
        }
    }
}
