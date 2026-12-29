using System;
using System.Collections.Generic;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>One kind of enemy in a <see cref="HealthWalk"/>: how it is fought, how many come one after the other, and how many potions a drink takes there.</summary>
    internal readonly struct WalkPart
    {
        public readonly CombatEnemyDefinition Foe;
        public readonly FallRisk Kit;
        public readonly int Times, PotionsADrink;
        /// <summary>The part of a heavy blow that gets through the guard, and the chance to avoid the move of a boss, from 0 to 1.</summary>
        public readonly double Through, AvoidsMove;
        public WalkPart(CombatEnemyDefinition foe, FallRisk kit, int times, int potionsADrink, double through, double avoidsMove)
        {
            Foe = foe; Kit = kit; Times = times; PotionsADrink = potionsADrink; Through = through; AvoidsMove = avoidsMove;
        }
    }

    /// <summary>
    /// How many potions a fight takes on average, played blow by blow in numbers with luck that is always the same. An average of the blows would say too few where a win gives
    /// back nearly as much as the enemy takes: health above the full one is lost, and a row of blows that get through is not. <see cref="FallRisk"/> knows how likely a fall
    /// is, this one what it costs not to fall.
    /// </summary>
    internal static class HealthWalk
    {
        private const int Fights = 4000;
        private const double Longest = 40 * 3600;
        private const int WarmUp = 200;
        private const double WarmUpSeconds = 2 * 3600;

        /// <summary>Potions in a second, fight after fight through all the parts and from the beginning again. 0 when none was drunk in all that time.</summary>
        public static double PotionsPerSecond(IReadOnlyList<WalkPart> parts)
        {
            var luck = new Random(7);
            var shield = new MagicBarrier();
            var moves = new BossMoveClock();
            double time = 0, ready = 0, potions = 0, drinks = 0, drunk = 0, luckier = 0;
            var first = parts[0].Kit;
            int health = Math.Min(first.Health, first.DrinkAt + Healing(first)), begins = health, fights = 0;
            void Round()
            {
                foreach (var part in parts)
                    for (int i = 0; i < part.Times; i++, fights++) Fight(part, part.Kit.Fights[fights % part.Kit.Fights.Count]);
            }
            // The first ones are not counted: the health has to find its place.
            while (fights < WarmUp && time < WarmUpSeconds) Round();
            (time, ready, potions, drinks, drunk, luckier, begins) = (0, ready - time, 0, 0, 0, 0, health);
            for (fights = 0; fights < Fights && time < Longest;) Round();
            if (drinks <= 0 || time <= 0) return 0;
            // The luck of the blows is taken out again, as far as it was more or less than on average. So even a close fight needs no years to be told right.
            double given = drunk + begins - health, share = Math.Clamp((given + luckier) / Math.Max(1, given), .3, 3);
            return potions * share / time;

            static int Healing(in FallRisk kit) => kit.Heal > 0 ? kit.Heal : kit.Health;

            void Drink(in WalkPart part, double now, int below)
            {
                ref readonly var kit = ref part.Kit;
                if (health > below || health >= kit.Health || now < ready) return;
                int heal = Math.Min(Healing(kit), kit.Health - health);
                health += heal;
                Count(part, 1, heal);
                ready = now + CombatManager.PotionCooldownSeconds;
            }

            void Count(in WalkPart part, double some, double heal) { drinks += some; potions += some * part.PotionsADrink; drunk += heal; }

            // Returns true when it was avoided.
            bool Suffer(in WalkPart part, double strength, double avoid)
            {
                ref readonly var kit = ref part.Kit;
                int hurt = Math.Max(1, (int)Math.Round((health < kit.Health * CombatManager.LowHealth ? kit.BlowWhenLow : kit.Blow) * strength));
                bool avoided = avoid > 0 && luck.NextDouble() < avoid;
                if (avoided) { luckier += hurt * (1 - avoid); return true; }
                if (kit.Barrier > 0) hurt -= shield.Take(hurt, kit.Barrier);
                luckier -= hurt * avoid;
                health -= hurt;
                if (health > 0) return false;
                // Who falls here had no potion at the right moment. In the count it is what would have filled the health again.
                Count(part, (kit.Health - health) / (double)Healing(kit), kit.Health - health);
                health = kit.Health;
                return false;
            }

            void Fight(in WalkPart part, FightShape shape)
            {
                ref readonly var kit = ref part.Kit;
                shield.Fill();
                moves.Start(part.Foe);
                double end = shape.Seconds;
                int healed = 0;
                for (int blow = 1; blow * kit.Interval <= end; blow++)
                {
                    double lands = blow * kit.Interval;
                    for (; healed < shape.Heals.Length && shape.Heals[healed].at <= lands; healed++) health = Math.Min(kit.Health, health + shape.Heals[healed].health);
                    shield.Recover((float)kit.Interval);
                    var warned = moves.Warning(kit.Interval, part.Through);
                    if (warned.move != null) Drink(part, time + lands - .1, (int)Math.Ceiling(kit.Blow * warned.worst) + 1); // seen coming
                    var turn = moves.Next(0, part.Through);
                    bool isMove = turn.Move != null;
                    if (isMove && !turn.Move.IsOfStrong) shield.GetBack(BossMoves.WarnedBarrier);
                    if (isMove && kit.StrikesBack > 0 && luck.NextDouble() < kit.StrikesBack) end -= kit.HitSeconds;
                    bool guarded = blow <= shape.Guarded.Length && shape.Guarded[blow - 1];
                    for (int hit = guarded ? 1 : 0; hit < turn.Hits; hit++) // a special attack holds one of them off
                        if (Suffer(part, turn.Strength, isMove && !turn.Move.IsOfStrong ? part.AvoidsMove : kit.Avoid) && kit.DodgesHasten) end -= ClassDefence.QuickShot * kit.HitSeconds;
                    Drink(part, time + lands, kit.DrinkAt);
                    while (moves.InCloud && lands < end)
                    {
                        Suffer(part, moves.Cloud(), 0);
                        Drink(part, time + lands, kit.DrinkAt);
                    }
                }
                health = Math.Min(kit.Health, health + kit.Recovery);
                Drink(part, time + end, kit.DrinkAt);
                time += Math.Max(.1, end) + kit.Rest;
            }
        }
    }
}
