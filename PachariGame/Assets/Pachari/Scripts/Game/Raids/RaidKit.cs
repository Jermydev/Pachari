using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>
    /// The levels and gear a player goes into a raid with. Guests send it to the host, who works out from it the most
    /// damage that player can do, by the same rules as everyone else's.
    /// </summary>
    [Serializable]
    public sealed class RaidKit
    {
        /// <summary>Above the calculated best, for a message that bundles a little more time than the host saw pass.</summary>
        public const double Margin = 1.1;

        public int melee = 1, ranged = 1, magic = 1, defence = 1;
        /// <summary>What is worn, as "skill/slot number/item id".</summary>
        public List<string> worn = new();

        /// <summary>The player's best fighting style decides which raids they can join.</summary>
        public int BestLevel => Math.Max(Level(melee), Math.Max(Level(ranged), Level(magic)));

        private static int Level(int level) => Math.Clamp(level, XpTable.MinLevel, XpTable.MaxLevel);

        /// <summary>
        /// For the others in a raid: with the best arrows and the best runes of the element this player really has, or with none, and then they do half the damage. The kind in the
        /// slot is not enough to know, for it can be used up and another one goes on.
        /// </summary>
        public static RaidKit Of(GameSession session)
        {
            var kit = Of(session.Skills, session.Equipment);
            foreach (string style in new[] { "ranged", "magic" })
            {
                string slot = AmmoLine(style, "");
                kit.worn.RemoveAll(w => w.StartsWith(slot, StringComparison.Ordinal));
                if (session.Combat.BestAmmo(style) is { } best) kit.worn.Add(slot + best.Id);
            }
            kit.worn.Sort(StringComparer.Ordinal);
            return kit;
        }

        internal static string AmmoLine(string style, string id) => $"{style}/{(int)EquipmentSlot.Ammo}/{id}";

        /// <summary>The same with the arrows in the slot, as if there were enough of them.</summary>
        public static RaidKit Of(PlayerSkills skills, EquipmentLoadout equipment)
        {
            var kit = new RaidKit
            {
                melee = skills.GetLevel("melee"), ranged = skills.GetLevel("ranged"),
                magic = skills.GetLevel("magic"), defence = skills.GetLevel("defence")
            };
            foreach (var entry in equipment.All)
                if (entry.skillId == "combat" || CombatSkills.Contains(entry.skillId))
                    kit.worn.Add($"{entry.skillId}/{(int)entry.slot}/{entry.itemId}");
            kit.worn.Sort(StringComparer.Ordinal);
            return kit;
        }

        /// <summary>The fighting rules for someone with these levels and this gear. Gear above their level is left out.</summary>
        public CombatManager Build(SkillDatabase database)
        {
            var skills = new PlayerSkills();
            skills.SetXp("melee", XpTable.XpForLevel(Level(melee)));
            skills.SetXp("ranged", XpTable.XpForLevel(Level(ranged)));
            skills.SetXp("magic", XpTable.XpForLevel(Level(magic)));
            skills.SetXp("defence", XpTable.XpForLevel(Level(defence)));
            var bank = new Inventory();
            var gear = new EquipmentLoadout();
            var combat = new CombatManager(skills, bank, gear, database);
            foreach (string line in worn ?? new List<string>())
            {
                var parts = line?.Split('/');
                if (parts == null || parts.Length != 3 || !int.TryParse(parts[1], out int slot) || !Enum.IsDefined(typeof(EquipmentSlot), slot)) continue;
                var item = database.FindItem(parts[2]);
                if (item is { IsRune: true }) { bank.Set(item.Id, 1); continue; } // runes are not worn, and there can be some of several elements
                if (item == null || !gear.Restore(parts[0], (EquipmentSlot)slot, item.Id, database, combat.WornLevel(parts[0], item))) continue;
                if (item.IsAmmo) bank.Set(item.Id, 1); // loaded, as far as the calculation goes
            }
            return combat;
        }

        /// <summary>The most damage a second this player can do to the boss, whatever its weakness and temper.</summary>
        public double MostDamagePerSecond(SkillDatabase database, RaidBoss boss)
        {
            var combat = Build(database);
            var meals = RaidFighter.Styles.ToDictionary(style => style, style => CombatManager.MostMealSpeed(database, style));
            combat.Meal = style => (0, meals.GetValueOrDefault(style)); // the kit does not say what the player ate
            double most = 0;
            for (int phase = 0; phase < boss.Phases; phase++)
                foreach (string style in RaidFighter.Styles)
                    if (combat.CanFightWith(style))
                    {
                        var foe = boss.Foe(phase, BestLevel);
                        double every = combat.RaidHitSeconds(style, true);
                        // An archer who dodges everything: each dodge brings the next shot closer.
                        double quick = combat.EvasionFor(style) > 0 ? ClassDefence.QuickShot * every / foe.AttackInterval : 0;
                        // Rings that sometimes hit harder: half as lucky again as they are on average.
                        double lucky = 1 + (combat.LuckyHitsOnAverage(style) - 1) * 1.5;
                        // Heavy blows withstood are answered with a hit now and then. A move of a boss comes every third blow at most.
                        double back = every / (BossMoves.RhythmOf(foe.AttackInterval).every * foe.AttackInterval) * GuardRules.StruckBackPercent(Level(defence)) / 100;
                        // The kit does not say which points and element the player took, so the best of them count. The weapon of a knight is in the kit.
                        double hit = 0;
                        foreach (var type in DamageTypes.Of(style))
                        {
                            if (style != "melee") combat.TakeType(type);
                            hit = Math.Max(hit, combat.RaidHit(foe, style));
                        }
                        most = Math.Max(most, hit / every * (1 + quick + back) * lucky);
                    }
            return most * (1 + RaidCatalog.TemperStrength) * Margin * CombatManager.MostWithSpecials;
        }
    }
}
