using System;
using Pachari.Items;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>
    /// What the raids ask of the fighting rules: the same hits, blocks and potions as in any fight, for a boss
    /// and a style that are not the ones the normal fight is on (that fight is paused, not changed).
    /// </summary>
    public sealed partial class CombatManager
    {
        /// <summary>The same with the misses counted, for comparing.</summary>
        internal double RaidHitOnAverage(CombatEnemyDefinition boss, string style) => RaidHit(boss, style) * (HitChance(boss, style) / 100.0);

        /// <summary>One hit on this boss with that style's gear. A skill surge is one player's luck, so it doesn't count in a raid.</summary>
        internal double RaidHit(CombatEnemyDefinition boss, string style) =>
            As(boss, style, () => PlayerDamage() / (1.0 + (extraDamageBonus?.Invoke(ActiveSkillId) ?? 0) / 100.0));

        /// <summary>What adds to the XP of this style or of Defense in a raid, at the giant and in the tower, in percent: everything that does in the lands, only no surge.</summary>
        /// <param name="style">The style the player fights with there.</param>
        internal int XpBonusElsewhere(string skillId, string style, bool withMeal = true) =>
            As(CurrentEnemy, style, () => CombatXpBonusFor(skillId, true, withMeal) - (SurgeXpBonus?.Invoke(skillId) ?? 0));

        /// <summary>Seconds between the player's hits with that style, also without a surge.</summary>
        /// <param name="withMeal">As the player hits now. What looks ahead or compares leaves the meal out: it can be over before the fight is.</param>
        internal float RaidHitSeconds(string style, bool withMeal = false) => As(CurrentEnemy, style, () =>
        {
            int gear = Math.Clamp(GearSpeed(ActiveSkillId), 0, 80);
            int all = Math.Clamp(gear + (extraActionSpeedBonus?.Invoke(ActiveSkillId) ?? 0), 0, 80);
            int kept = withMeal ? Math.Min(80, gear + MealSpeed(ActiveSkillId)) : gear;
            return PlayerAttackInterval * (100f - kept) / (100f - all);
        });

        /// <summary>The seconds this player needs for an own share of the boss with this style, when it is Hardened all the time: longer than that no luck makes it.</summary>
        internal double SecondsForShare(RaidBoss boss, string style)
        {
            double seconds = 0;
            for (int phase = 0; phase < boss.Phases; phase++)
            {
                var foe = boss.Foe(phase, StyleLevel(style));
                seconds += SpecialForecast.PerEnemy(Specials, true, style, StyleLevel(style), RaidHit(foe, style) * LuckyHitsOnAverage(style) * RaidCatalog.DamageTaken(RaidTemper.Hardened), HitChance(foe, style),
                    RaidHitSeconds(style), EvasionFor(style) / 100.0, new CombatEnemyFacts(boss.HealthPerPlayer / boss.Phases, foe.AttackInterval, true), PlayerMaximumHealth).Seconds;
            }
            return seconds;
        }

        /// <summary>This player's hits are strong enough for the boss's time. When everyone can say that of themselves, no raid is lost by the clock.</summary>
        public bool CanDoAShare(RaidBoss boss, string styleId)
        {
            if (boss.IsDungeon || boss.IsGiant) return true;
            string style = ValidStyle(styleId);
            double time = boss.Minutes * 60 * ShareInTime;
            if (style != "ranged") return SecondsForShare(boss, style) <= time;
            // With the weakest kind of arrows that is shot until the own share is done, and with makeshift ones when they are gone before.
            ItemDefinition weakest = null;
            long held = 0;
            foreach (var (kind, count) in ArrowsInOrder())
            {
                if (weakest == null || kind.AmmoDamagePercent < weakest.AmmoDamagePercent) weakest = kind;
                double seconds = WithArrows(weakest, () => SecondsForShare(boss, style));
                if ((held += count) >= seconds / RaidHitSeconds(style) * SpareArrowsShare + SpareArrows) return seconds <= time;
            }
            return WithArrows(null, () => SecondsForShare(boss, style)) <= time;
        }
        private const double ShareInTime = .97; // the moves of a boss cost a few hits more

        /// <summary>Whether the player has a weapon for this style (melee also works bare-handed).</summary>
        internal bool CanFightWith(string style) => HasRequiredWeapon(ValidStyle(style));

        /// <summary>Uses one arrow or bolt, if the loaded ammo suits the bow.</summary>
        internal void UseRaidAmmo(string style)
        {
            if (style == "ranged") As(CurrentEnemy, style, () => { ConsumeAmmo(); return 0; });
        }

        // The formulas read the fight's enemy and style, so they are swapped in for one question and put back.
        private T As<T>(CombatEnemyDefinition enemy, string style, Func<T> read)
        {
            var before = (CurrentEnemy, ActiveSkillId, elsewhere);
            (CurrentEnemy, ActiveSkillId, elsewhere) = (enemy, ValidStyle(style), true);
            try { return read(); }
            finally { (CurrentEnemy, ActiveSkillId, elsewhere) = before; }
        }
    }
}
