using System;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>What the roles of the group (GroupRoles) do in this player's own fight. Without a role every line here changes nothing.</summary>
    public sealed partial class RaidFighter
    {
        private double sinceShield = GroupRoles.ShieldSeconds;

        /// <summary>The Warder's shield: what it still holds, and what it held when it came.</summary>
        public int Shield { get; private set; }
        public int MaximumShield { get; private set; }

        /// <summary>A normal blow of the enemy on this player now, before the moves.</summary>
        private double BlowOf(RaidMoment now) => combat.IncomingDamageFrom(now.Foe, Style) * now.BlowStrength * (1 - Group.Guard);

        /// <summary>The Hunter's part of a hit: only for the right kind of damage.</summary>
        private double WeakSpot(RaidMoment now) =>
            Group.WeakSpot > 0 && combat.IsRight(now.Foe, Style) ? 1 + Group.WeakSpot : 1;

        // The shield is worth its share of the blows until the next one, without those that miss or are blocked. It does not pile up.
        private void RaiseShield(float seconds, RaidMoment now)
        {
            if (Group.Shield <= 0 || (sinceShield += seconds) < GroupRoles.ShieldSeconds) return;
            sinceShield = 0;
            double landing = Math.Max(0, 1 - (combat.BlockChanceFor(Style) + combat.EvasionFor(Style)) / 100.0);
            Shield = MaximumShield = Math.Max(1, (int)Math.Round(Group.Shield * BlowOf(now) * landing * GroupRoles.ShieldSeconds / now.Foe.AttackInterval));
        }

        /// <summary>A heavy blow was withstood, as in any fight alone: Defence learns from it, and sometimes the player strikes back.</summary>
        private void WithstandBlow(RaidMoment now)
        {
            combat.TrainWithstood(now.Foe, Style);
            bool back = SwitchSecondsLeft <= 0 && combat.CanFightWith(Style) && random.Next(100) < combat.StruckBackPercent(Style) &&
                combat.HitChance(now.Foe, Style) is var chance && (chance >= 100 || random.Next(100) < chance); // the hit back can miss too
            if (back)
            {
                LastHit = Math.Max(1, (int)Math.Round(combat.RaidHit(now.Foe, Style) * now.DamageTaken * RuleShare * WeakSpot(now)));
                Count(LastHit);
            }
            Struck?.Invoke(back ? RaidStrike.StruckBack : RaidStrike.Withstood, back ? LastHit : 0);
            combat.NoteWithstood(back);
        }

        private int TakeShield(int blow)
        {
            int taken = Math.Min(blow, Shield);
            Shield -= taken;
            return taken;
        }
    }
}
