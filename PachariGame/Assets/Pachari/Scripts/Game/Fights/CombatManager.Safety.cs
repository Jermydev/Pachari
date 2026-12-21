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

        private readonly Dictionary<(CombatEnemyDefinition enemy, string style, FallRisk kit, int specials), double> risks = new();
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
                var kit = new FallRisk
                {
                    Health = PlayerMaximumHealth, DrinkAt = AutoPotionHealth, Heal = potion != null ? PotionHealing(potion) : 0,
                    Recovery = (int)EstimatedRecoveryPerFight, Blow = blow, BlowWhenLow = AtLowHealth(blow, style, 1), Barrier = MaximumBarrier,
                    Avoid = Math.Min(1, (BlockChancePercent + EvasionPercent) / 100.0),
                    Blows = Forecast.Blows, Interval = enemy.AttackInterval, Seconds = EstimatedFightSeconds, Rest = RespawnDelaySeconds,
                };
                var key = (enemy, style, kit, Specials.Version);
                if (risks.TryGetValue(key, out double risk)) return risk;
                if (risks.Count >= KeptRisks) risks.Clear();
                return risks[key] = kit.PerHour();
            });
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
            Specials.Version, IsGuarded(style), SteadySpeed(style), PotionHealing(potion), AutoPotionPercent);

        /// <summary>The potions that are drunk next are too weak for the fight that runs: the player can fall at any time.</summary>
        public bool PotionTooWeak => CurrentEnemy != null && NextPotion is { } potion && !IsStrongEnoughHere(potion);

        private bool IsStrongEnoughHere(ItemDefinition potion) =>
            activeDungeon != null ? IsStrongEnough(potion, activeDungeon, ActiveSkillId) : IsStrongEnough(potion, CurrentEnemy, ActiveSkillId);

        /// <summary>For the fight that runs. A better kind that lies in the bank is named.</summary>
        private string TooWeakNow()
        {
            var potion = NextPotion;
            var better = PotionKinds.FirstOrDefault(p => p != potion && inventory.Count(p.Id) > 0 && IsStrongEnoughHere(p));
            return better == null ? TooWeakText(potion)
                : $"{potion.DisplayName}s are too weak here: you can fall at any time. Put your {better.DisplayName}s in the potion slot.";
        }

        public static string TooWeakText(ItemDefinition potion, string where = "here") =>
            $"{potion.DisplayName}s are too weak {where}: you can fall at any time. Better armor or a stronger potion helps.";
    }
}
