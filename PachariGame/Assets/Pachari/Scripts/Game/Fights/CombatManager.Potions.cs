using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>
    /// Which health potion is drunk next. First the kind in the slot. When it runs out the fight goes on with the other kinds in
    /// the bank: weaker ones first, then stronger ones. A kind too weak for the enemy comes last, so nobody falls to it while a
    /// better one is left. Fights with friends and the tower only use the kind in the slot (RaidFighter).
    /// </summary>
    public sealed partial class CombatManager
    {
        /// <summary>A boss has moves that hit harder than its blows, so a potion has to make up for more there.</summary>
        private const int BossBlowTimes = 2;

        /// <summary>The player lets the fight go on with their other health potions.</summary>
        public bool OtherPotions { get; private set; } = true;

        public void UseOtherPotions(bool on)
        {
            if (OtherPotions == on) return;
            OtherPotions = on;
            Changed?.Invoke();
        }

        // Every health potion of the game, the weakest first. Healing food is left alone: it is for cooking.
        private ItemDefinition[] potionKinds;
        private ItemDefinition[] PotionKinds => potionKinds ??= database == null ? Array.Empty<ItemDefinition>()
            : database.HealingItems.Where(i => i.Id.EndsWith("_health_potion", StringComparison.Ordinal)).OrderBy(i => i.HealingAmount).ToArray();

        /// <summary>The potion of the next drink, or null when there is none to drink.</summary>
        public ItemDefinition NextPotion
        {
            get
            {
                var worn = RunPotion;
                if (worn == null || inventory == null) return null;
                return inventory.Count(worn.Id) > 0 ? worn : NextOther(worn, null);
            }
        }

        /// <summary>The kinds that are drunk one after the other from now on, with how many there are.</summary>
        public List<(ItemDefinition potion, long count)> PotionsInOrder()
        {
            var order = new List<(ItemDefinition, long)>();
            var worn = RunPotion;
            if (worn == null || inventory == null) return order;
            if (inventory.Count(worn.Id) is > 0 and var held) order.Add((worn, held));
            var seen = new HashSet<string>();
            while (NextOther(worn, seen) is { } next)
            {
                order.Add((next, inventory.Count(next.Id)));
                seen.Add(next.Id);
            }
            return order;
        }

        /// <summary>How many of the other kinds may be drunk.</summary>
        public long OtherPotionsHeld
        {
            get
            {
                long held = 0;
                if (RunPotion is { } worn) foreach (var potion in PotionKinds) if (IsSpare(potion, worn)) held += inventory.Count(potion.Id);
                return held;
            }
        }

        /// <summary>Health potions lie in the bank, but none would be drunk: the others are kept out of fights or locked, or the slot is empty.</summary>
        public bool KeepsOtherPotions => NextPotion == null && inventory != null && PotionKinds.Any(p => inventory.Count(p.Id) > 0);

        /// <summary>What helps then, and buying more does not.</summary>
        public const string NoPotionReadyText = "You have no potion ready. Put one in the potion slot on the Combat page.";

        // Locked ones are being kept for something.
        private bool IsSpare(ItemDefinition potion, ItemDefinition worn) =>
            OtherPotions && potion != worn && inventory != null && inventory.Count(potion.Id) > 0 && !inventory.IsLocked(potion.Id);

        private ItemDefinition NextOther(ItemDefinition worn, HashSet<string> without)
        {
            ItemDefinition weaker = null, stronger = null, strongest = null;
            foreach (var potion in PotionKinds) // from weak to strong
            {
                if (!IsSpare(potion, worn) || without?.Contains(potion.Id) == true) continue;
                strongest = potion;
                if (CurrentEnemy != null && !SuitsTheFight(potion)) continue;
                if (potion.HealingAmount <= worn.HealingAmount) weaker = potion;
                else stronger ??= potion;
            }
            return weaker ?? stronger ?? strongest;
        }

        // In a dungeon runs start by themselves only when the worst luck can not end them, so the strict rule counts there.
        // Against crushing blows no kind helps: they must not make the player drink the dearest one first.
        private bool SuitsTheFight(ItemDefinition potion) =>
            HoldsOut(potion, CurrentEnemy, ActiveSkillId) || activeDungeon == null && MakesUpForBlows(potion, CurrentEnemy, ActiveSkillId);

        /// <summary>One of these makes up for every blow until the next one can be drunk, even when none is blocked or dodged. No potion helps against
        /// a blow that takes the whole health at once.</summary>
        private bool HoldsOut(ItemDefinition potion, CombatEnemyDefinition enemy, string style)
        {
            if (IncomingDamageFrom(enemy, style) * BossMoves.HardestBlow(enemy, HeavyThrough(style)) >= PlayerMaximumHealth) return false;
            int blows = Math.Max(1, (int)Math.Ceiling(PotionCooldownSeconds / Math.Max(.1f, enemy.AttackInterval)));
            return PotionHealing(potion) >= IncomingDamageFrom(enemy, style) * blows * (enemy.IsBoss ? BossBlowTimes : BossMoves.IsStrong(enemy) ? Math.Max(1, BossMoves.StrongBlow * HeavyThrough(style)) : 1);
        }

        /// <summary>
        /// How many potions the player has for runs of this dungeon, counted in the kind of the slot. Of the others only those count
        /// that are strong enough for every enemy there; a weaker one counts for the part it heals.
        /// </summary>
        public long PotionsFor(DungeonDefinition dungeon)
        {
            long held = PotionsHeld;
            if (dungeon == null || RunPotion is not { } worn) return held;
            var rule = BossRules.Of(dungeon);
            double others = 0;
            foreach (var potion in PotionKinds)
            {
                if (!IsSpare(potion, worn) || dungeon.Waves.Any(w => !HoldsOut(potion, w.Enemy, ActiveSkillId))) continue;
                if (rule?.Answer == RuleAnswer.Potion && worn.HealingAmount >= rule.Needs && potion.HealingAmount < rule.Needs) continue; // it would boil away
                others += inventory.Count(potion.Id) * Math.Min(1.0, PotionHealing(potion) / (double)PotionHealing(worn));
            }
            return held + (long)others;
        }

        // ---- How many to buy ----

        /// <summary>The fight that runs, or the last one that was begun: an enemy of an area or a dungeon. Nothing before the first.</summary>
        public (string style, CombatEnemyDefinition enemy, DungeonDefinition dungeon) LastFight { get; private set; }

        private void RestoreLastFight(Save.SaveData data)
        {
            if (database == null || string.IsNullOrEmpty(data.lastFightStyle)) return;
            var dungeon = database.Dungeons.FirstOrDefault(d => d != null && d.Id == data.lastFightDungeonId);
            var enemy = dungeon != null ? null : database.CombatAreas.Where(a => a != null).SelectMany(a => a.Enemies).FirstOrDefault(e => e != null && e.Id == data.lastFightEnemyId);
            if (dungeon != null || enemy != null) LastFight = (ValidStyle(data.lastFightStyle), enemy, dungeon);
        }

        /// <summary>The name of that fight; null before the first.</summary>
        public string LastFightName => LastFight.dungeon?.DisplayName ?? LastFight.enemy?.DisplayName;

        /// <summary>For a fight that needs none on average, but where a row of blows that get through can be the end.</summary>
        private const int ForBadLuck = 20;
        /// <summary>Luck is not even: a part more than the average is worth having.</summary>
        private const double SpareForLuck = 1.15;

        /// <summary>How many of this potion the last fight takes in this time, by the estimates of the fight and with some to spare. 0 when none are needed.</summary>
        public long PotionsForTime(ItemDefinition potion, double seconds) => PotionsForTime(potion, seconds, LastFight);

        private long PotionsForTime(ItemDefinition potion, double seconds, (string style, CombatEnemyDefinition enemy, DungeonDefinition dungeon) fight)
        {
            var (style, enemy, dungeon) = fight;
            if (potion == null || potion.HealingAmount <= 0 || (enemy == null && dungeon == null)) return 0;
            if (style != "ranged") return PotionsNeeded(LossOf(potion, fight), seconds);
            // One kind of arrows after the other, then makeshift ones: with those a fight takes longer and costs more.
            long potions = 0;
            foreach (var (kind, count) in ArrowsInOrder())
            {
                var rate = WithArrows(kind, () => LossOf(potion, fight));
                if (rate.shots <= 0) return 0;
                double lasts = Math.Min(seconds, count / (double)ArrowsPerShot / rate.shots * rate.time);
                potions += WithArrows(kind, () => PotionsNeeded(rate, lasts));
                if ((seconds -= lasts) <= 0) return potions;
            }
            return potions + WithArrows(null, () => PotionsNeeded(LossOf(potion, fight), seconds));

            long PotionsNeeded((double time, double lost, double shots) of, double within)
            {
                if (of.time <= 0) return 0;
                if (of.lost <= 0) return enemy != null && FallsPerHour(null, enemy, style) > RiskAnHour ? ForBadLuck : 0;
                double drinks = of.lost / of.time * within / PotionHealing(potion) * (100 - PotionSavePercent(style)) / 100.0;
                return (long)Math.Ceiling(drinks * SpareForLuck);
            }
        }

        // One win here or one whole run: how long it takes, the health it costs and the shots.
        private (double time, double lost, double shots) LossOf(ItemDefinition potion, (string style, CombatEnemyDefinition enemy, DungeonDefinition dungeon) fight)
        {
            var (style, enemy, dungeon) = fight;
            double time = 0, lost = 0, shots = 0;
            void Count(CombatEnemyDefinition foe, int times, int potionsADrink) => As(foe, style, () =>
            {
                time += times * (EstimatedFightSeconds + RespawnDelaySeconds);
                shots += times * EstimatedFightSeconds / LastingAttackInterval;
                lost += times * Math.Max(0, EstimatedDamagePerFight - EstimatedRecoveryPerFight) * potionsADrink;
                return 0;
            });
            if (dungeon == null) Count(enemy, 1, 1);
            else
            {
                var rule = BossRules.Of(dungeon);
                bool boils = rule?.Cost == RuleCost.PotionsBoil && potion?.HealingAmount < rule.Needs;
                foreach (var wave in dungeon.Waves) Count(wave.Enemy, wave.Count, boils && wave.Enemy == BossOf(dungeon) ? BossRules.BoiledPotions : 1);
            }
            return (time, lost, shots);
        }

        /// <summary>Whether this kind is strong enough for the last fight; true before the first.</summary>
        public bool SuitsLastFight(ItemDefinition potion)
        {
            var (style, enemy, dungeon) = LastFight;
            return enemy != null ? IsStrongEnough(potion, enemy, style) : dungeon == null || IsStrongEnough(potion, dungeon, style);
        }

        /// <summary>
        /// A kind that is strong enough goes into the slot when there is none, or one that is too weak for the last fight: the kind
        /// in the slot is always drunk first. Returns what is in the slot now, or null when nothing had to change.
        /// </summary>
        /// <param name="wanted">The kind to take; the weakest of the bank that is strong enough when left out.</param>
        public ItemDefinition PutStrongPotionIn(ItemDefinition wanted = null)
        {
            if (LastFight.enemy == null && LastFight.dungeon == null) return null;
            var worn = RunPotion;
            if (worn != null && SuitsLastFight(worn)) return null;
            if (wanted == null && worn != null) wanted = PotionKinds.FirstOrDefault(p => IsSpare(p, worn) && SuitsLastFight(p));
            return wanted != null && wanted != worn && SuitsLastFight(wanted) && TryEquipItem("combat", EquipmentSlot.Potion, wanted) ? wanted : null;
        }

        /// <summary>
        /// How long the potions carry a player who loses this much health a second. One potion per drink, then a wait: a small
        /// one can't keep up with a hard hitter.
        /// </summary>
        private double SecondsWithPotions(double health, double lossPerSecond)
        {
            double seconds = 0;
            foreach (var (potion, count) in PotionsInOrder())
            {
                double falls = activeDungeon != null ? 0 : FallsPerHour(potion, CurrentEnemy, ActiveSkillId);
                double drinks = count / (double)PotionsADrink, heals = PotionHealing(potion), net = lossPerSecond - heals / PotionCooldownSeconds;
                if (net <= 0)
                {
                    double lasts = drinks * heals / lossPerSecond / SpareForLuck; // as many as a night is said to need
                    // Too weak for bad luck: the fall comes long before the last one is drunk.
                    if (falls > RiskAnHour && falls * lasts > 3600) return seconds + 3600 / falls;
                    seconds += lasts;
                    continue;
                }
                double drinking = drinks * PotionCooldownSeconds;
                if (health <= net * drinking) return seconds + health / net;
                health -= net * drinking;
                seconds += drinking;
            }
            return seconds + health / lossPerSecond;
        }
    }
}
