using System;
using UnityEngine;

namespace Pachari.Game
{
    /// <summary>The moves of a boss in the normal fight (see BossMoves), and how the player's class answers them.</summary>
    public sealed partial class CombatManager
    {
        /// <summary>The boss's moves in this fight.</summary>
        public BossMoveClock Moves { get; } = new();
        /// <summary>Health lost to a cloud. For showing it.</summary>
        public event Action<int> CloudHurt;
        /// <summary>A heavy blow got through to the player: not one that was blocked or dodged. Once for each move, also when it hits several times.</summary>
        public event Action<BossMove> HeavyBlowHit;

        /// <summary>The move that is on its way and the seconds left, or null when none is near.</summary>
        public (BossMove move, double seconds) Warning
        {
            get
            {
                if (!IsActive || CurrentEnemy == null || IsEnemyDefeated) return (null, 0);
                var (move, seconds, _) = Moves.Warning(enemyAttackTimer);
                return (move, seconds);
            }
        }

        /// <summary>
        /// Below this a potion is drunk now: the usual limit, or enough to stand the move that is coming. One blow of a strong enemy can take more than
        /// the usual limit, so it is at least enough for the next one: with good potions in the bag nobody waits for the blow that ends it.
        /// </summary>
        private int DrinkAt => Math.Max(PotionLimit(AutoPotionHealth, Moves.Warning(enemyAttackTimer, HeavyThrough(ActiveSkillId)), IncomingDamage), SafeFromOneBlow);
        /// <summary>At or below this health a potion is drunk by itself now, without a move of a boss that is on its way. For showing it.</summary>
        public int DrinksBelow => IsActive ? Math.Max(AutoPotionHealth, SafeFromOneBlow) : AutoPotionHealth;
        /// <summary>With this much health one normal blow of this enemy leaves the player standing.</summary>
        private int SafeFromOneBlow => CurrentEnemy == null ? 0 : Math.Min(PlayerMaximumHealth - 1, IncomingDamage() + 1);

        internal static int PotionLimit(int usual, (BossMove move, double seconds, double worst) warning, Func<int> blow) =>
            warning.move == null ? usual : Math.Max(usual, (int)Math.Ceiling(blow() * warning.worst) + 1);

        /// <summary>The boss's turn: a normal blow or a move. Returns true when nothing got through.</summary>
        private bool TakeTurn(double sinceBlow)
        {
            double through = HeavyThrough(ActiveSkillId);
            var blow = Moves.Next(sinceBlow, through);
            if (blow.Move != null)
            {
                if (!blow.Move.IsOfStrong) barrier.GetBack(BossMoves.WarnedBarrier);
                if (blow.Move.Kind == MoveKind.Daze) playerAttackTimer -= PlayerAttackInterval * BossMoves.DazeWait * through;
            }
            bool avoided = true;
            for (int i = 0; i < blow.Hits && playerHealth > 0; i++) avoided &= TakeBlow(blow.Strength, blow.Move);
            if (blow.Move != null && !avoided && away == null) HeavyBlowHit?.Invoke(blow.Move);
            if (blow.Move != null && through < 1 && playerHealth > 0 && !WasCrushed) WithstandBlow(blow.Move);
            return avoided;
        }

        /// <summary>The chance in percent that a blow is blocked or dodged; more against a move the player saw coming (null for a normal blow), but never sure.
        /// Alone, in a raid and when a fight is tried out before.</summary>
        internal int AvoidChance(string style, BossMove move)
        {
            int usual = BlockChanceFor(style) + EvasionFor(style), warned = WarnedFor(style, move); // a class has one of the two
            return warned > 0 ? Math.Min(usual + warned, BossMoves.MostWarned) : usual;
        }

        /// <summary>How much more likely the class defence is against a move the player saw coming.</summary>
        private static int WarnedFor(string style, BossMove move) =>
            move == null || move.IsOfStrong ? 0 : style == "melee" ? BossMoves.WarnedBlock : style == "ranged" ? BossMoves.WarnedEvasion : 0;

        private void SufferCloud()
        {
            int hurt = AtLowHealth(Mathf.Max(1, Mathf.RoundToInt(IncomingDamage() * (float)Moves.Cloud())), ActiveSkillId, playerHealth), held = barrier.Take(hurt, MaximumBarrier);
            hurt -= held;
            if (hurt >= playerHealth && LastStand()) hurt = playerHealth - 1;
            if (trial) NoteReserve(hurt);
            playerHealth -= hurt;
            DamageTaken += hurt;
            if (held > 0) BarrierHit?.Invoke(held);
            if (hurt > 0) CloudHurt?.Invoke(hurt);
        }
    }
}
