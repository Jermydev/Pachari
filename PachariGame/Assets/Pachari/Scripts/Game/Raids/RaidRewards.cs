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
        /// <summary>The player gave up while still standing.</summary>
        public bool Left;
        public long Gold;
        public List<(string skillId, long xp)> Xp = new();
        public List<(ItemDefinition item, int count)> Loot = new();
        public bool NewTrophy;
        /// <summary>In a dungeon: the map to Starfall Summit was there too.</summary>
        public bool FoundMap;
        public double Damage;
        /// <summary>The player did too little for the whole reward.</summary>
        public bool SmallPart;
        public List<RaidFighterLine> Group = new();
    }

    /// <summary>What raids pay. The gold and XP of a win are about twice what the same time in the best area gives at that level.</summary>
    public static class RaidRewards
    {
        /// <summary>The best area pays this much less for every level down, so a low player can't be carried to a high boss's XP.</summary>
        private const double LessPerLevel = .93;

        /// <summary>A player this many levels above the boss still gets all the gold and XP.</summary>
        public const int FreeLevelsAbove = 10;
        /// <summary>Further levels above that, until the gold and XP are down to <see cref="LowestLevelShare"/>.</summary>
        public const int FallingLevels = 30;
        public const double LowestLevelShare = .25;

        /// <summary>
        /// Gold and XP for a player far above the boss: all of it up to 10 levels above, falling smoothly to a quarter at
        /// 40 above. Shards and gear are not touched, so strong friends can still help and collect.
        /// </summary>
        public static double LevelShare(int playerLevel, int bossLevel)
        {
            double t = Math.Clamp((playerLevel - bossLevel - FreeLevelsAbove) / (double)FallingLevels, 0, 1);
            double eased = t * t * (3 - 2 * t);
            return 1 - (1 - LowestLevelShare) * eased;
        }

        /// <summary>
        /// How much the XP of a boss grows with a player above its level: 1 up to that level, so nobody gets more by going too early. From 70 on the areas pay
        /// far more from level to level, and the XP that Cinderhorn pays at 70 was worth less than the same time in an area from 74 on. Gold, shards and gear do not grow.
        /// </summary>
        /// <param name="classLevel">The level of the class that gets the XP, not the best one: a strong Knight does not raise their low Mage with it.</param>
        public static double XpGrowth(RaidBoss boss, int classLevel)
        {
            var (perLevel, until) = boss.Id switch { "cinderhorn" => (1.13, 90), "nightmaw" => (1.04, XpTable.MaxLevel), _ => (1, boss.Level) };
            return Math.Pow(perLevel, Math.Max(0, Math.Min(classLevel, until) - boss.Level));
        }

        /// <summary>
        /// The gold and the XP of a win for a player of this level who did a fair part: the lobby promises this and
        /// <see cref="Roll"/> pays it. The XP goes to the styles used and to Defence, as the player stood (GuardRules).
        /// </summary>
        /// <param name="level">The best level of the player.</param>
        /// <param name="classLevel">The level of the class they fight as; the same when left out.</param>
        public static (double gold, double xp) WinPay(RaidBoss boss, int level, int? classLevel = null)
        {
            double share = LevelShare(level, boss.Level);
            return (boss.Gold * share, boss.Xp * share * XpGrowth(boss, classLevel ?? level) * Math.Pow(LessPerLevel, Math.Max(0, boss.Level - level)));
        }

        /// <summary>The share of the gold and XP this player gets, from what they did of an even part.</summary>
        public static double Share(bool won, double damage, double evenPart)
        {
            double part = evenPart > 0 ? Math.Max(0, damage / evenPart) : 0;
            return won ? Math.Min(1, part / RaidCatalog.FairPart) : RaidCatalog.LostShare * Math.Min(1, part);
        }

        /// <summary>What the supplies one player brings to this boss are worth, at their shop value.</summary>
        public static long SuppliesCost(RaidBoss boss, SkillDatabase database) =>
            boss.Supplies.Sum(s => database?.FindItem(s.ItemId)?.ValueOf(s.PerPlayer) ?? 0);

        /// <param name="partStanding">The part of the damage with a style that the player did standing in a way, from 0 to 1: that decides how the XP is shared between the weapon and Defence. All of it in Attack without it.</param>
        /// <param name="xpBonus">What adds to the XP of a style or of Defense, in percent.</param>
        /// <param name="classLevel">The level of a style; the best one for all of them without it.</param>
        public static void Roll(RaidResult result, double share, int level, Func<string, double> damageWith, SkillDatabase database, Random random, Func<string, Stance, double> partStanding = null, Func<string, double> xpBonus = null, Func<string, int> classLevel = null)
        {
            var boss = result.Boss;
            var win = WinPay(boss, level, boss.Level); // how it grows hangs on the class, so that comes below
            result.Gold = (long)Math.Round(win.gold * share);
            // A lost raid never pays more than the supplies one player brought cost.
            if (!result.Won) result.Gold = Math.Min(result.Gold, SuppliesCost(boss, database));
            double xp = win.xp * share;
            double all = RaidFighter.Styles.Sum(damageWith);
            double defence = all > 0 ? 0 : xp * GuardRules.DefenceXpPercent(Stance.Attack) / 100;
            if (all > 0)
                foreach (string style in RaidFighter.Styles)
                {
                    var (weapon, guard) = GuardRules.Shared(stance => partStanding?.Invoke(style, stance) ?? (stance == Stance.Attack ? 1 : 0), xp * XpGrowth(boss, classLevel?.Invoke(style) ?? level) * damageWith(style) / all);
                    AddXp(result, style, weapon * (1 + (xpBonus?.Invoke(style) ?? 0) / 100));
                    defence += guard;
                }
            AddXp(result, "defence", defence * (1 + (xpBonus?.Invoke("defence") ?? 0) / 100));
            result.SmallPart = result.Won && share < 1;
            if (!result.Won || share < 1) return;
            AddLoot(result, database.FindItem(boss.ShardId), random.Next(RaidCatalog.MinimumShards, RaidCatalog.MaximumShards + 1));
            if (random.NextDouble() * 100 < boss.GearDropPercent)
                AddLoot(result, database.FindItem(boss.GearIds[random.Next(boss.GearIds.Count)]), 1);
        }

        /// <summary>The giant pays gold by level and shards of bosses the player can use (at least the first one's).</summary>
        public static void RollGiant(RaidResult result, int level, SkillDatabase database, Random random)
        {
            result.Won = true;
            result.Gold = RaidCatalog.GiantGold(level);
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
