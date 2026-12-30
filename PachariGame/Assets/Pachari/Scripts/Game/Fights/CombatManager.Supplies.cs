using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>
    /// How long the things last that a fight uses up: the health potions, an archer's arrows and a mage's runes. The list of enemies, the dungeon cards, the tower, the raid page and the
    /// fight itself all ask here. Another supply is one more line in <see cref="SuppliesIn"/> and in <see cref="SuppliesInGroup"/>.
    /// </summary>
    public sealed partial class CombatManager
    {
        /// <summary>What the fight against this enemy, or run after run of this dungeon, uses up of what is there now. The player goes in with this health; full when left out.</summary>
        public List<Supply> SuppliesFor(CombatEnemyDefinition enemy, DungeonDefinition dungeon, string styleId, int? health = null) => WithNext(() => SuppliesOf(enemy, dungeon, ValidStyle(styleId), health));
        private List<Supply> SuppliesOf(CombatEnemyDefinition enemy, DungeonDefinition dungeon, string style, int? health)
        {
            if (enemy == null && dungeon == null) return new List<Supply>();
            List<Supply> Now((string, CombatEnemyDefinition, DungeonDefinition) fight) => SuppliesIn(fight, health ?? PlayerMaximumHealth);
            return dungeon == null ? InArea(enemy, style, () => Now((style, enemy, null))) : As(BossOf(dungeon), style, () => Now((style, null, dungeon)));
        }

        private readonly SupplyClock supplyClock = new();
        private double supplySeconds;
        private (int bank, int gear) suppliesOf;

        /// <summary>The same for the fight that runs: the times run down calmly, and do not jump with every blow.</summary>
        public IReadOnlyList<Supply> SuppliesNow => WithNext(() => SuppliesHere);
        private IReadOnlyList<Supply> SuppliesHere
        {
            get
            {
                if (!IsActive || CurrentEnemy == null) return Array.Empty<Supply>();
                var fight = (activeDungeon == null ? CurrentEnemy : null, activeDungeon, ActiveSkillId);
                // Asked for with every picture: between two looks nothing is counted again while bank and gear are the same.
                var goods = (inventory?.Version ?? 0, equipment?.Version ?? 0);
                if (goods == suppliesOf && supplyClock.IsFresh(supplySeconds, fight)) return supplyClock.Shown;
                suppliesOf = goods;
                return ReadSupplies(fight);
            }
        }

        // After new gear or a new level every kind of potion is worked out again, and that takes a moment. So in the middle of a fight it is spread over a few pictures, like in the
        // list of enemies, and the times of before stay until then.
        private IReadOnlyList<Supply> ReadSupplies((CombatEnemyDefinition enemy, DungeonDefinition dungeon, string style) fight)
        {
            bool canWait = hurry == null && supplyClock.CanWait(supplySeconds, fight);
            if (canWait) Hurry(PatienceInTheFight);
            try
            {
                return supplyClock.Read(supplySeconds, fight, StockOf(fight.style), () =>
                {
                    var supplies = SuppliesFor(fight.enemy, fight.dungeon, fight.style, Math.Max(1, PlayerHealth));
                    if (hurry == null || !isMissing) return supplies; // also when the line that asks for them is in a hurry (ReadSoon)
                    suppliesOf = (-1, -1); // asks again with the next picture
                    return null;
                });
            }
            finally { if (canWait) hurry = null; }
        }

        /// <summary>
        /// What stands as a picture beside the time of a supply: the potion that is drunk next, or the arrow or bolt that is shot next, as in the slots. Null when there is none.
        /// </summary>
        /// <param name="inGroup">In a raid, a dungeon done together and the tower only the potions in the slot are drunk.</param>
        public ItemDefinition ItemOf(Supply supply, string styleId, bool inGroup = false) =>
            supply.Name == Supply.Potions ? inGroup ? SlotPotion : NextPotion : inGroup ? AmmoFor(ValidStyle(styleId)) : WithNext(() => AmmoFor(ValidStyle(styleId)));

        // The potion in the slot, when there is one left.
        private ItemDefinition SlotPotion => RunPotion is { } slot && inventory.Count(slot.Id) > 0 ? slot : null;

        /// <summary>All potions and arrows or runes together: when more of them are gone than a fight can take, some were sold or put away.</summary>
        internal long StockOf(string style) => PotionsInOrder().Sum(p => p.count) + AmmoHeld(style);
        private string AmmoSupply(string style) => style == "magic" ? "Runes" : HoldsCrossbow ? "Bolts" : "Arrows";

        private List<Supply> SuppliesIn((string style, CombatEnemyDefinition enemy, DungeonDefinition dungeon) fight, int health)
        {
            var supplies = new List<Supply> { new(Supply.Potions, SecondsOfPotions(fight, health)) };
            if (UsesAmmo(fight.style) && !IsOldRule(fight.style)) supplies.Add(new Supply(AmmoSupply(fight.style), SecondsOfAmmo(fight)));
            return supplies;
        }

        private double SecondsOfAmmo((string style, CombatEnemyDefinition enemy, DungeonDefinition dungeon) fight)
        {
            double seconds = 0;
            foreach (var (kind, count) in AmmoInOrder(fight.style))
            {
                var of = WithAmmo(kind, () => LossOf(null, fight));
                if (of.shots > 0) seconds += count / (double)AmmoPerHit(fight.style) / of.shots * of.time;
            }
            return seconds * SupplyClock.AmmoShare;
        }

        private double SecondsOfPotions((string style, CombatEnemyDefinition enemy, DungeonDefinition dungeon) fight, int health)
        {
            // One kind of arrows or runes after the other, because a stronger one makes the fight shorter, and makeshift ones at the end.
            var phases = new List<(ItemDefinition ammo, double count)>();
            phases.AddRange(AmmoInOrder(fight.style).Select(a => (a.ammo, (double)a.count)));
            phases.Add((null, double.PositiveInfinity));
            (double loss, double lasts) In((ItemDefinition ammo, double count) phase, ItemDefinition potion) => WithAmmo(phase.ammo, () =>
            {
                var of = LossOf(potion, fight);
                return (LossPerSecond(phase.ammo, potion, fight), double.IsInfinity(phase.count) || of.shots <= 0 ? double.PositiveInfinity : phase.count / AmmoPerHit(fight.style) / of.shots * of.time);
            });
            var potions = PotionsInOrder();
            if (potions.Count == 0) return phases.All(p => In(p, null).loss <= 0) ? double.PositiveInfinity : 0;
            return SupplyClock.SecondsOf(potions.Select(p => (p.potion, (double)p.count, HealsOnAverage(p.potion, fight.style, DrinksAbout))).ToList(), Math.Max(0, health - DrinksAbout), phases.Count,
                (phase, potion) => In(phases[phase], potion));
        }

        private readonly Dictionary<(object fight, string style, string potion, string arrows), (int kit, double loss)> losses = new();

        // The health that potions have to give back in a second. Without a potion: whether one would be needed at all.
        private double LossPerSecond(ItemDefinition arrows, ItemDefinition potion, (string style, CombatEnemyDefinition enemy, DungeonDefinition dungeon) fight)
        {
            var (style, enemy, dungeon) = fight;
            var key = ((object)dungeon ?? enemy, style, potion?.Id ?? "", arrows?.Id ?? "");
            int kit = HashCode.Combine(KitOf(style, potion), PlayerMaximumHealth, RecoveryAfterWin, PlayerDamage(), IncomingDamage());
            if (losses.TryGetValue(key, out var kept) && kept.kit == kit) return kept.loss;
            if (MustWait()) return 0; // nobody reads this answer, see OutlookSoon
            var parts = new List<WalkPart>();
            void Meet(CombatEnemyDefinition foe, int times, int potionsADrink) => InThere(dungeon, foe, style, () =>
            {
                parts.Add(new WalkPart(foe, FallsLike(potion, foe, style), times, potionsADrink, HeavyThrough(style), Math.Min(BossMoves.MostWarned, AvoidChance(style, BossMoves.HeavyOf(foe).FirstOrDefault())) / 100.0));
                return 0;
            });
            if (dungeon == null) Meet(enemy, 1, 1);
            else
            {
                bool boils = BossRules.Of(dungeon) is { Cost: RuleCost.PotionsBoil } rule && potion != null && potion.HealingAmount < rule.Needs;
                foreach (var wave in dungeon.Waves) Meet(wave.Enemy, wave.Count, boils && wave.Enemy == BossOf(dungeon) ? BossRules.BoiledPotions : 1);
            }
            double heals = potion == null ? PlayerMaximumHealth : HealsOnAverage(potion, style, DrinksAbout) * (1 - PotionSavePercent(style) / 100.0);
            double loss = HealthWalk.PotionsPerSecond(parts) * heals;
            if (losses.Count > 300) losses.Clear();
            losses[key] = (kit, loss);
            return loss;
        }

        // Reads a number of a fight in this dungeon, or in an area without one. In its own dungeon a boss has its rule.
        private T InThere<T>(DungeonDefinition dungeon, CombatEnemyDefinition foe, string style, Func<T> read)
        {
            var before = activeDungeon;
            activeDungeon = dungeon;
            try { return As(foe, style, () => { elsewhere = dungeon == null || foe != BossOf(dungeon); return read(); }); }
            finally { activeDungeon = before; }
        }

        private double HealsOnAverage(ItemDefinition potion, string style, int drinkAt) =>
            Math.Min(PotionHealing(potion, style), Math.Max(1, PlayerMaximumHealth - drinkAt)) / Math.Max(.01, 1 - PotionSavePercent(style) / 100.0);

        // The health at which the next potion is drunk.
        private int DrinksAbout => Math.Max(AutoPotionHealth, SafeFromOneBlow);

        /// <summary>Before a raid or a dungeon together: against the part of it that costs the most, in the middle of its time.</summary>
        public List<Supply> SuppliesFor(RaidBoss boss, string style, int players)
        {
            double strength = RaidCatalog.BlowStrength(boss, RaidTemper.Steady, boss.IsDungeon ? 0 : boss.Minutes * 30, players);
            bool Boils(CombatEnemyDefinition foe) => boss.IsDungeon && RuleBiting(boss.Dungeon, foe, style) is { Cost: RuleCost.PotionsBoil };
            return Enumerable.Range(0, Math.Max(1, boss.Phases)).Select(phase => boss.Foe(phase, BestStyleLevel)).Select(foe => SuppliesInGroup(foe, style, strength, null, Boils(foe)))
                .OrderBy(s => s[0].Seconds).First();
        }

        /// <summary>
        /// The same against one enemy of a raid, a dungeon done together or the tower. There only the kind in the slot is drunk, and the enemy does not fall in a moment:
        /// so it is the health that its blows take in a second.
        /// </summary>
        /// <param name="strength">How hard it hits, as a multiple of its normal blow.</param>
        public List<Supply> SuppliesInGroup(CombatEnemyDefinition foe, string styleId, double strength, int? health = null, bool boils = false)
        {
            string style = ValidStyle(styleId);
            // Twenty minutes of it again and again, with its moves and the special attacks that heal or hold a blow off.
            float every = RaidHitSeconds(style, true);
            int hit = Math.Max(1, (int)Math.Round(RaidHit(foe, style))), chance = HitChance(foe, style);
            int blow = Math.Max(1, (int)Math.Round(IncomingDamageFrom(foe, style) * strength));
            var worn = SlotPotion;
            var key = ((object)foe, style, worn?.Id ?? "", "in a group");
            int kit = HashCode.Combine(KitOf(style, worn), PlayerMaximumHealth, hit, blow, every, chance);
            if (!losses.TryGetValue(key, out var kept) || kept.kit != kit)
            {
                var fights = SpecialForecast.OneByOne(Specials, true, style, StyleLevel(style), hit, chance, hit * LuckyHitsOnAverage(style) / every * (chance / 100.0), every,
                    new CombatEnemyFacts((int)Math.Min(int.MaxValue / 2, hit * GroupSeconds / every * (chance / 100.0)), foe.AttackInterval, true), PlayerMaximumHealth);
                var risk = new FallRisk
                {
                    Health = PlayerMaximumHealth, DrinkAt = AutoPotionHealth, Heal = worn != null ? PotionHealing(worn, style) : 0, Blow = blow, BlowWhenLow = AtLowHealth(blow, style, 1),
                    Barrier = MaximumBarrierFor(style), Avoid = Math.Min(1, (BlockChanceFor(style) + EvasionFor(style)) / 100.0), Interval = foe.AttackInterval, HitSeconds = every, Fights = fights,
                };
                double potionsPerSecond = HealthWalk.PotionsPerSecond(new[] { new WalkPart(foe, risk, 1, 1, HeavyThrough(style), Math.Min(BossMoves.MostWarned, AvoidChance(style, BossMoves.HeavyOf(foe).FirstOrDefault())) / 100.0) });
                losses[key] = kept = (kit, potionsPerSecond * (worn == null ? PlayerMaximumHealth : Math.Min(PotionHealing(worn, style), Math.Max(1, PlayerMaximumHealth - AutoPotionHealth))));
            }
            double loss = kept.loss;
            double seconds;
            if (worn != null)
                seconds = SupplyClock.SecondsOf(new[] { (worn, inventory.Count(worn.Id) / (double)(boils ? BossRules.BoiledPotions : 1), HealsOnAverage(worn, style, AutoPotionHealth)) },
                    Math.Max(0, (health ?? PlayerMaximumHealth) - AutoPotionHealth), 1, (_, _) => (loss, double.PositiveInfinity));
            else seconds = loss <= 0 ? double.PositiveInfinity : 0;
            var supplies = new List<Supply> { new(Supply.Potions, seconds) };
            if (UsesAmmo(style)) supplies.Add(new Supply(AmmoSupply(style), AmmoHeld(style) / (double)AmmoPerHit(style) * every * SupplyClock.AmmoShare));
            return supplies;
        }

        private const double GroupSeconds = 1200;
    }
}
