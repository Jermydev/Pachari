using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>For a fight that got too hard while the game was closed: why, and which one to take instead.</summary>
    public sealed partial class CombatManager
    {
        /// <summary>Why the running fight would end in a fall ("your armor is too old for it now"); null when it can be held or none runs.</summary>
        public string WhyFightIsLost
        {
            get
            {
                if (!IsActive || CurrentEnemy == null) return null;
                if (CanBeCrushedHere) return "your armor is far too weak for it now";
                bool none = NextPotion == null;
                if (none ? !FightOutlook.IsLosing(this, database) : !PotionTooWeak) return null;
                bool old = activeDungeon != null ? IsArmourTooOld(activeDungeon, ActiveSkillId) : IsArmourTooOld(CurrentEnemy, ActiveSkillId);
                return old ? "your armor is too old for it now" : none ? "you have no health potion ready and would fall there" : $"{NextPotion.DisplayName}s are too weak for it now";
            }
        }

        /// <summary>The enemy in the open areas that gives the most XP an hour among those the player can hold for a night with the potion that is next. Nothing when there is none.</summary>
        public (CombatAreaDefinition area, CombatEnemyDefinition enemy) BestHeldFight(string styleId)
        {
            string style = ValidStyle(styleId);
            (CombatAreaDefinition, CombatEnemyDefinition) best = default;
            double most = 0;
            foreach (var area in database.CombatAreas)
            {
                if (area == null || !CanEnter(area.RequiredLevel, style) || Gate(area.Id).Length > 0) continue;
                foreach (var enemy in area.Enemies)
                {
                    if (enemy == null || !CanEnter(enemy.Level, style)) continue;
                    double xp = As(enemy, style, () => StyleXpPerWin / (EstimatedFightSeconds + RespawnDelaySeconds));
                    if (xp > most && CanHold(enemy, style)) (best, most) = ((area, enemy), xp);
                }
            }
            return best;
        }

        // The potion that is next is strong enough, and there are enough of them.
        private bool CanHold(CombatEnemyDefinition enemy, string style) =>
            As(enemy, style, () => NextPotion) is { } potion
                ? IsStrongEnough(potion, enemy, style) && inventory.Count(potion.Id) >= PotionsForTime(potion, NightSeconds, (style, enemy, null))
                : FallsPerHour(null, enemy, style) <= RiskAnHour;
        private const double NightSeconds = 10 * 3600;
    }
}
