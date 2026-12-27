using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>One bonus of a skill: what it does in all, and every part of it with the place it comes from.</summary>
    public sealed class BonusLine
    {
        /// <summary>Which effect of gear it is. Null for the luck with companions: only the shop gives that, no gear does.</summary>
        public GearPerk? Kind;
        public int Total;
        public string Text = "";
        /// <summary>Set when the parts add up to more than counts, such as a chance above its limit.</summary>
        public string Note = "";
        public readonly List<(string source, int amount)> Parts = new();
    }

    /// <summary>Everything that helps a player in one skill now, added up. The bonus window shows it.</summary>
    public static class BonusOverview
    {
        private static readonly (GearPerk perk, UpgradeKind kind)[] Upgrades =
        {
            (GearPerk.Double, UpgradeKind.Double), (GearPerk.Save, UpgradeKind.Save), (GearPerk.LuckyFinds, UpgradeKind.RareFinds),
            (GearPerk.Gems, UpgradeKind.Gems), (GearPerk.Spare, UpgradeKind.Spare),
        };
        // What a mastery choice can give besides XP, speed and more items, which are in the lists of those.
        private static readonly GearPerk[] Chosen = { GearPerk.Save, GearPerk.Gold, GearPerk.Again, GearPerk.Insight, GearPerk.Double };
        private static readonly HashSet<GearPerk> Limited = new()
        {
            GearPerk.Double, GearPerk.Save, GearPerk.Spare, GearPerk.RareTwice, GearPerk.BaitSave, GearPerk.Better, GearPerk.Again, GearPerk.Insight,
        };

        public static List<BonusLine> For(GameSession session, SkillDatabase database, string skillId)
        {
            var lines = new List<BonusLine>();
            if (session == null || database?.Get(skillId) == null) return lines;
            bool fight = CombatSkills.Contains(skillId), style = RaidFighter.Styles.Contains(skillId);
            void Add(GearPerk kind, string source, int amount)
            {
                if (amount <= 0) return;
                var line = lines.Find(l => l.Kind == kind);
                if (line == null) lines.Add(line = new BonusLine { Kind = kind });
                line.Parts.Add((source, amount));
            }

            // Worn gear, piece by piece, then its sets.
            void Worn(string owner)
            {
                foreach (var slot in EquipmentLoadout.AllSlots)
                {
                    if (slot is EquipmentSlot.Potion or EquipmentSlot.Bait or EquipmentSlot.Ammo) continue;
                    var item = database.FindItem(session.Equipment.GetItemId(owner, slot));
                    if (item == null || !item.Fits(owner, slot)) continue;
                    foreach (var part in GearPerks.Of(item))
                        if (!fight || part.perk != GearPerk.Yield) Add(part.perk, item.DisplayName, part.amount);
                }
            }
            Worn(skillId);
            if (style) Worn(GearFinds.Fighters);
            foreach (var set in SkillSets.All.Where(s => s.SkillId == skillId))
            {
                int worn = set.CountWorn(session.Equipment, database);
                foreach (var (pieces, bonus) in set.Steps)
                    if (worn >= pieces)
                        foreach (var part in bonus) Add(part.perk, $"{set.Name} set, {pieces} pieces", part.amount);
            }
            if (style && session.Combat.SetFor(skillId) is { } armour)
            {
                Add(GearPerk.Xp, $"{armour.Name} set", armour.XpPercent);
                Add(GearPerk.Speed, $"{armour.Name} set", armour.SpeedPercent);
                Add(GearPerk.Damage, $"{armour.Name} set", armour.DamagePercent);
            }

            // Everything else that is not worn.
            foreach (var (source, percent) in session.XpBonusSources(skillId))
                if (source != "Gear") Add(GearPerk.Xp, source, percent);
            foreach (var (source, percent) in session.SpeedBonusParts(skillId)) Add(GearPerk.Speed, source, percent);
            if (!fight)
                foreach (var (source, percent) in session.YieldBonusParts(skillId)) Add(GearPerk.Yield, source, percent);
            foreach (var (perk, kind) in Upgrades) Add(perk, "Tool upgrades", session.Tools.Sum(skillId, kind));
            foreach (var perk in Chosen) Add(perk, "Mastery", session.MasteryPercent(skillId, perk));
            Add(GearPerk.Meals, "Shop upgrades", session.Tools.SharedSum(UpgradeKind.MealLength));
            Add(GearPerk.Meals, "Town", TownBonuses.MealLengthPercent(session.Town));
            if (skillId != "cooking") Add(GearPerk.Meals, "Cooking gear", session.Equipment.Perk("cooking", GearPerk.Meals, database));
            if (style)
            {
                Add(GearPerk.EnemyGold, "Upgrades", session.Tools.EnemyGoldFor(skillId));
                Add(GearPerk.EnemyGold, "Mastery", session.MasteryPercent(skillId, GearPerk.EnemyGold));
                Add(GearPerk.EnemyGold, "Mastery of Defense", session.MasteryPercent("defence", GearPerk.EnemyGold));
                Add(GearPerk.PotionHeal, "Town", TownBonuses.HealPercent(session.Town));
                Add(GearPerk.PotionSave, "Upgrades", session.Tools.Sum("defence", UpgradeKind.PotionSave));
            }

            foreach (var line in lines)
            {
                int sum = line.Parts.Sum(p => p.amount);
                var kind = line.Kind.Value;
                int most = Limited.Contains(kind) ? GearPerks.MostChance : kind == GearPerk.Speed ? 80 : int.MaxValue;
                line.Total = System.Math.Min(sum, most);
                if (sum > most) line.Note = $"{most}% is the most that counts.";
                line.Text = GearPerks.Sentence(kind, line.Total, skillId);
            }
            var all = lines.OrderBy(l => l.Kind).ToList();

            // The Friendly Whistle: who paid for it sees what it does, in every skill with a companion.
            int whistle = CompanionCatalog.ForSkill(skillId) != null ? session.Tools.SharedSum(UpgradeKind.PetLuck) : 0;
            if (whistle > 0)
            {
                var line = new BonusLine { Total = whistle, Text = $"Companions turn up {whistle}% more often" };
                line.Parts.Add(("Shop upgrades", whistle));
                all.Add(line);
            }
            return all;
        }

        /// <summary>How far each set of this skill is, only those with a piece on: name, "2 of 3 worn" and what it gives.</summary>
        public static List<(SkillSet set, int worn)> Sets(GameSession session, SkillDatabase database, string skillId) =>
            SkillSets.All.Where(s => s.SkillId == skillId).Select(s => (s, s.CountWorn(session.Equipment, database))).Where(s => s.Item2 > 0).ToList();
    }
}
