using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;
using Random = UnityEngine.Random;

namespace Pachari.Game
{
    /// <summary>
    /// The one judgement whether a health potion is strong enough for a fight. The fight page, the shop, the dungeon cards and
    /// the window after a time away all ask here, so they never promise a night that ends after five minutes.
    /// </summary>
    public sealed partial class CombatManager
    {
        /// <summary>More falls than this in an hour are too many: about one night of ten hours in a hundred.</summary>
        public const double RiskAnHour = .001;
        /// <summary>A dungeon is tried so often with the luck of a real run: one fall and the potion is too weak there.</summary>
        private const int TriedRuns = 100;
        private const int KeptRisks = 400;

        private readonly Dictionary<FallRisk, double> risks = new();
        private readonly Dictionary<(DungeonDefinition dungeon, string style, string potion), (int kit, bool holds)> triedRuns = new();

        /// <summary>
        /// The falls to expect in an hour against this enemy when only this potion is drunk, and there are always more of them.
        /// Without a potion: as long as none is drunk.
        /// </summary>
        public double FallsPerHour(ItemDefinition potion, CombatEnemyDefinition enemy, string styleId)
        {
            if (enemy == null) return 0;
            string style = ValidStyle(styleId);
            if (potion != null && HoldsOut(potion, enemy, style)) return 0;
            return As(enemy, style, () =>
            {
                int blow = IncomingDamage();
                blow += blow / 30; // a little to spare: where a blow and a potion are worth the same, the smallest bad luck decides
                var kit = new FallRisk
                {
                    Health = PlayerMaximumHealth, DrinkAt = AutoPotionHealth, Heal = potion != null ? PotionHealing(potion) : 0,
                    Recovery = (int)EstimatedRecoveryPerFight, Blow = blow, BlowWhenLow = AtLowHealth(blow, style, 1), Barrier = MaximumBarrier,
                    Avoid = Math.Min(1, (BlockChancePercent + EvasionPercent) / 100.0),
                    Blows = Forecast.Blows, Interval = enemy.AttackInterval, Seconds = EstimatedFightSeconds, Rest = RespawnDelaySeconds,
                };
                return RiskOf(kit);
            });
        }

        // Asked for with every redraw, so what was worked out is kept.
        private double RiskOf(FallRisk kit)
        {
            if (risks.TryGetValue(kit, out double risk)) return risk;
            if (risks.Count >= KeptRisks) risks.Clear();
            return risks[kit] = kit.PerHour();
        }

        /// <summary>This potion carries the player through a whole night against this enemy, also with the bad luck of a night.</summary>
        public bool IsStrongEnough(ItemDefinition potion, CombatEnemyDefinition enemy, string style) =>
            potion != null && enemy != null && (HoldsOut(potion, enemy, style) || !enemy.IsBoss && FallsPerHour(potion, enemy, style) <= RiskAnHour);

        /// <summary>The same for a whole dungeon with its boss: safe with the worst luck there is, or no fall in many tried runs.</summary>
        public bool IsStrongEnough(ItemDefinition potion, DungeonDefinition dungeon, string styleId)
        {
            if (potion == null || dungeon == null) return false;
            string style = ValidStyle(styleId);
            int kit = KitOf(style, potion);
            if (triedRuns.TryGetValue((dungeon, style, potion.Id), out var tried) && tried.kit == kit) return tried.holds;
            bool holds = !PlayOut(dungeon, style, potion, true, out _).CanFall;
            var luck = Random.state;
            try
            {
                Random.InitState(TriedRuns); // the same question gets the same answer
                for (int i = 0; i < TriedRuns && !holds; i++)
                {
                    if (PlayOut(dungeon, style, potion, false, out _).CanFall) break;
                    holds = i == TriedRuns - 1;
                }
            }
            finally { Random.state = luck; }
            triedRuns[(dungeon, style, potion.Id)] = (kit, holds);
            return holds;
        }

        // What changes how a dungeon goes.
        private int KitOf(string style, ItemDefinition potion) => HashCode.Combine(equipment?.Version ?? 0, skills.GetLevel(style), skills.GetLevel("defence"),
            Specials.Version, IsGuarded(style), SteadySpeed(style), potion != null ? PotionHealing(potion) : 0, AutoPotionPercent);

        /// <summary>The potions that are drunk next are too weak for the fight that runs: the player can fall at any time.</summary>
        public bool PotionTooWeak => CurrentEnemy != null && NextPotion is { } potion && !IsStrongEnoughHere(potion);

        private bool IsStrongEnoughHere(ItemDefinition potion) =>
            activeDungeon != null ? IsStrongEnough(potion, activeDungeon, ActiveSkillId) : IsStrongEnough(potion, CurrentEnemy, ActiveSkillId);

        /// <summary>For the fight that runs. A better kind that lies in the bank is named.</summary>
        private string TooWeakNow() => TooWeakWith(NextPotion, IsStrongEnoughHere, activeDungeon != null ? IsArmourTooOld(activeDungeon, ActiveSkillId) : IsArmourTooOld(CurrentEnemy, ActiveSkillId));

        private string TooWeakWith(ItemDefinition potion, Func<ItemDefinition, bool> isStrong, bool oldArmour)
        {
            var better = PotionKinds.FirstOrDefault(p => p != potion && inventory.Count(p.Id) > 0 && isStrong(p));
            return better == null ? oldArmour ? $"{potion.DisplayName}s are too weak here: you can fall at any time. Your armor is too old for this fight. A set for your own level helps most." : TooWeakText(potion)
                : $"{potion.DisplayName}s are too weak here: you can fall at any time. Put your {better.DisplayName}s in the potion slot.";
        }

        private bool IsArmourTooOld(CombatEnemyDefinition enemy, string style) => OldArmourOf(enemy, style) > 1;
        private bool IsArmourTooOld(DungeonDefinition dungeon, string style) => dungeon.Waves.Any(w => IsArmourTooOld(w.Enemy, style));

        /// <summary>
        /// The kind that would be drunk next in the last fight, when it is too weak there and the bank has none that is strong
        /// enough. Going back into that fight would end in a sure fall. Null when all is well, or when there is no potion at all.
        /// </summary>
        public ItemDefinition OnlyWeakPotion =>
            NextPotion is { } next && !SuitsLastFight(next) && !PotionsInOrder().Any(p => SuitsLastFight(p.potion)) ? next : null;

        /// <summary>What a dungeon's card says before the player goes in alone: how many potions of the kind in the slot, and whether they can fall.</summary>
        public (string text, bool isReady) WhatToBring(DungeonDefinition dungeon, string styleId)
        {
            if (dungeon == null) return ("", true);
            string style = ValidStyle(styleId);
            var need = NeedOf(dungeon, style);
            if (!need.CanFinish) return ("Your hits are too weak to win here. Get a better weapon first.", false);
            if (!need.CanFall && need.Potions == 0) return ("Safe: you need no potions here.", true);
            if (RunPotion is not { } potion) return ("Your potion slot is empty, and without potions you can fall here.", false);
            if (need.CanFall && !IsStrongEnough(potion, dungeon, style)) return (TooWeakWith(potion, p => IsStrongEnough(p, dungeon, style), IsArmourTooOld(dungeon, style)), false);
            bool enough = PotionsFor(dungeon) >= need.Potions;
            string bring = $"Bring {need.Potions:N0} × {potion.DisplayName}. You have {PotionsHeld:N0}";
            return (need.CanFall ? $"{bring}. With very bad luck you can still fall." : enough ? $"{bring}: you are safe." : $"{bring}: with too few you can fall.", enough);
        }

        /// <summary>The kind in the slot is too weak for this dungeon: no other run starts by itself then.</summary>
        private bool IsTooWeakFor(DungeonDefinition dungeon, RunNeed need) =>
            need.CanFinish && need.CanFall && RunPotion is { } potion && !IsStrongEnough(potion, dungeon, ActiveSkillId);

        /// <summary>How long a raid takes, and the chance to fall in it at which a potion is called too weak for its boss.</summary>
        private const double RaidSeconds = 600, RaidRisk = .25;

        /// <summary>The same question for the normal blows of a raid boss, or of the enemies of a dungeon done together, as hard as they are at the end of the fight.</summary>
        public bool IsStrongEnoughInGroup(ItemDefinition potion, RaidBoss boss, string styleId, int players)
        {
            if (potion == null || boss == null) return false;
            string style = ValidStyle(styleId);
            double strength = RaidCatalog.BlowStrength(boss, RaidTemper.Steady, RaidSeconds, players);
            for (int phase = 0; phase < boss.Phases; phase++)
            {
                var foe = boss.Foe(phase, StyleLevel(style));
                int blow = Math.Max(1, (int)Math.Round(IncomingDamageFrom(foe, style) * strength));
                var fight = new FallRisk
                {
                    Health = PlayerMaximumHealth, DrinkAt = AutoPotionHealth, Heal = PotionHealing(potion), Blow = blow, BlowWhenLow = AtLowHealth(blow, style, 1),
                    Barrier = MaximumBarrierFor(style), Avoid = Math.Min(1, (BlockChanceFor(style) + EvasionFor(style)) / 100.0),
                    Blows = RaidSeconds / foe.AttackInterval, Interval = foe.AttackInterval, Seconds = RaidSeconds,
                };
                if (RiskOf(fight) * RaidSeconds / 3600 > RaidRisk) return false;
            }
            return true;
        }

        public static string TooWeakText(ItemDefinition potion, string where = "here") =>
            $"{potion.DisplayName}s are too weak {where}: you can fall at any time. Better armor or a stronger potion helps.";
    }
}
