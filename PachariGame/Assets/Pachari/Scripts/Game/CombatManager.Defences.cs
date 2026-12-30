using System;
using Pachari.Items;
using Pachari.Skills;
using UnityEngine;

namespace Pachari.Game
{
    /// <summary>Block for knights, evasion for archers and the magic barrier for mages, in a fight and in its estimates.</summary>
    public sealed partial class CombatManager
    {
        private readonly MagicBarrier barrier = new();

        /// <summary>The archer stepped aside: nothing was lost and the next shot comes sooner.</summary>
        public event Action AttackDodged;
        /// <summary>The mage's barrier took this much of a hit.</summary>
        public event Action<int> BarrierHit;

        private ItemDefinition EquippedShield => WornNow("defence", EquipmentSlot.Tool);
        /// <summary>Only a knight has a hand free for the shield, and not with a greatsword. It stays worn for melee while another style is used.</summary>
        private bool UsesShield(string style) => ValidStyle(style) == "melee" && EquippedShield?.IsShield == true && !BothHandsTaken("melee");

        /// <summary>Chance to block a whole hit, in percent. Only melee blocks.</summary>
        public int BlockChanceFor(string style)
        {
            if (ValidStyle(style) != "melee") return 0;
            int chance = ClassDefence.BaseBlock + Worn("melee", WornSum.Block, ClassDefence.BlockOf)
                + (UsesShield(style) ? ClassDefence.BlockOf(EquippedShield) : 0) + (IsGuarded("melee") ? ClassDefence.StanceBlock : 0);
            return Mathf.Clamp(chance, ClassDefence.BaseBlock, ClassDefence.MostBlock);
        }

        /// <summary>Chance to dodge a whole hit, in percent. Only ranged dodges.</summary>
        public int EvasionFor(string style) => ValidStyle(style) != "ranged" ? 0
            : Mathf.Min(ClassDefence.MostEvasion, Worn("ranged", WornSum.Evasion, ClassDefence.EvasionOf) + (IsGuarded("ranged") ? ClassDefence.StanceEvasion : 0));

        /// <summary>Of a hundred blows so many reach the player: the others are blocked or dodged. A mage's barrier takes damage, but it lets no blow miss.</summary>
        public int ChanceToHitYou(string style) => Mathf.Clamp(100 - BlockChanceFor(style) - EvasionFor(style), 0, 100);

        /// <summary>The full magic barrier in health points. Only magic has one.</summary>
        public int MaximumBarrierFor(string style)
        {
            if (ValidStyle(style) != "magic") return 0;
            int percent = Worn("magic", WornSum.Barrier, ClassDefence.BarrierOf) + (IsGuarded("magic") ? ClassDefence.StanceBarrier : 0);
            return Mathf.RoundToInt(PlayerMaximumHealth * percent / 100f);
        }

        public int BlockChancePercent => BlockChanceFor(ActiveSkillId);
        public int EvasionPercent => EvasionFor(ActiveSkillId);
        public int MaximumBarrier => MaximumBarrierFor(ActiveSkillId);
        /// <summary>What is left of the barrier now; full in a style that is not being fought with.</summary>
        public int BarrierNow(string style) => ValidStyle(style) == ActiveSkillId ? barrier.Left(MaximumBarrier) : MaximumBarrierFor(style);
        public int Barrier => BarrierNow(ActiveSkillId);

        private enum WornSum { Block, Evasion, Barrier, Guard, Power, Level, Pieces }
        // Asked for with every blow, so kept until the gear changes.
        private readonly System.Collections.Generic.Dictionary<(string, WornSum), int> wornSums = new();
        private int wornSumsVersion = -1;

        /// <summary>A sum over the four pieces of armour worn for a style.</summary>
        private int Worn(string style, WornSum what, Func<ItemDefinition, int> percentOf)
        {
            if (equipment == null) return 0;
            if (wornSumsVersion != equipment.Version) { wornSums.Clear(); wornSumsVersion = equipment.Version; }
            if (wornSums.TryGetValue((style, what), out int sum)) return sum;
            foreach (var slot in ArmourSlots)
            {
                var armour = WornNow(style, slot);
                if (armour != null && armour.Fits(style, slot)) sum += percentOf(armour);
            }
            return wornSums[(style, what)] = sum;
        }

        /// <summary>One blow of the current enemy. Returns true when it was blocked or dodged and nothing got through.</summary>
        private bool TakeBlow(double strength, BossMove move)
        {
            string name = EnemyName;
            WasCrushed = false;
            if (Special.Guard())
            {
                LastMessage = $"{name} could not get through.";
                if (ActiveSkillId == "melee") AttackBlocked?.Invoke(); else if (ActiveSkillId == "ranged") AttackDodged?.Invoke(); else BarrierHit?.Invoke(IncomingDamage());
                return true;
            }
            double avoids = AvoidChance(ActiveSkillId, move);
            bool avoided = !unlucky && UnityEngine.Random.Range(0, 100) < avoids * luckShare;
            if (luckShare < 1) WeighLuck(avoids, avoided);
            if (avoided)
            {
                if (ActiveSkillId == "melee")
                {
                    LastMessage = move == null ? $"Blocked {name}'s attack." : $"Blocked {move.Name}!";
                    AttackBlocked?.Invoke();
                    return true;
                }
                playerAttackTimer += PlayerAttackInterval * ClassDefence.QuickShot;
                LastMessage = $"Dodged {(move == null ? name + "'s attack" : move.Name)}. Your next shot comes sooner.";
                AttackDodged?.Invoke();
                return true;
            }
            int raw = strength == 1 ? IncomingDamage() : Mathf.Max(1, Mathf.RoundToInt((float)(IncomingDamage() * strength)));
            if (Brews is { SkinPercent: > 0 and var softer }) raw = Mathf.Max(1, Mathf.RoundToInt(raw * (1 - softer / 100f)));
            WasCrushed = RollsCrushing();
            int blow = AtLowHealth(raw, ActiveSkillId, playerHealth), held = 0;
            if (WasCrushed) blow = PlayerMaximumHealth; // all of it, and no barrier holds it
            else held = barrier.Take(blow, MaximumBarrier);
            LastBlow = blow - held;
            if (LastBlow >= playerHealth && LastStand()) LastBlow = playerHealth - 1;
            if (trial) NoteReserve(LastBlow);
            playerHealth -= LastBlow;
            DamageTaken += LastBlow;
            if (held > 0) BarrierHit?.Invoke(held);
            if (LastBlow > 0) Hit?.Invoke(false);
            return false;
        }

        /// <summary>What the last blow took off the player's health, after the barrier.</summary>
        public int LastBlow { get; private set; }

        // Estimates ---------------------------------------------------------------------------------

        /// <summary>Seconds one enemy takes, the quicker shots after a dodge included.</summary>
        private float EstimatedFightSeconds => (float)Forecast.Seconds;

        /// <summary>What one fight with the current enemy costs in health on average: the blows that land, less the barrier.</summary>
        public double EstimatedDamagePerFight
        {
            get
            {
                if (CurrentEnemy == null) return 0;
                var fight = Forecast;
                double blows = fight.Blows;
                if (EvasionPercent > 0) blows = Math.Max(blows, fight.Seconds / CurrentEnemy.AttackInterval - .5); // the luck of the dodges shifts the last shot about
                double landed = BossMoves.DamageOf(CurrentEnemy, blows, HeavyThrough(ActiveSkillId)) * (1 - (BlockChancePercent + EvasionPercent) / 100.0) * IncomingDamage();
                return Math.Max(0, landed - MaximumBarrier * MagicBarrier.TimesIn(fight.Seconds));
            }
        }
    }
}
