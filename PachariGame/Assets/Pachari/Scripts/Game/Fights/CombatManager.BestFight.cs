using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>For a fight that got too hard while the game was closed: why, and which one to take instead.</summary>
    public sealed partial class CombatManager
    {
        /// <summary>
        /// Why the running fight would soon end in a fall ("your armor is too old for it now"); null when none runs, or when it goes on for
        /// about an hour or more: a fall away from the game costs nothing, so everything won until then is a gain.
        /// </summary>
        public string WhyFightIsLost => WithNext(() => WhyLost);
        private string WhyLost
        {
            get
            {
                if (!IsActive || CurrentEnemy == null) return null;
                if (CanBeCrushedHere) return "your armor is far too weak for it now";
                bool none = NextPotion == null;
                // Strong potions that run out pay until then.
                if (activeDungeon != null ? !FallsMostRuns() : EstimatedSecondsToFall >= SoonSeconds || !none && !PotionTooWeak) return null;
                bool old = activeDungeon != null ? IsArmourTooOld(activeDungeon, ActiveSkillId) : IsArmourTooOld(CurrentEnemy, ActiveSkillId);
                return IsMakeshift(ActiveSkillId) ? $"you have no {AmmoWord(ActiveSkillId)} left and would fall there" : old ? "your armor is too old for it now" : none ? "you have no health potion ready and would fall there" : $"{NextPotion.DisplayName}s are too weak for it now";
            }
        }

        private const double SoonSeconds = 3600;
        private const int RunsToJudge = 20;

        // For a dungeon the question is whether a run is lost more often than not.
        private bool FallsMostRuns()
        {
            var potion = NextPotion;
            if (PlayOut(activeDungeon, ActiveSkillId, potion, null, out _).IsHarmless) return false;
            int falls = 0;
            var carried = StartOf(ActiveSkillId, 0);
            carried.Health = PlayerHealth;
            for (int run = 0; run < RunsToJudge; run++) if (PlayOut(activeDungeon, ActiveSkillId, potion, run, out _, carried).CanFall) falls++;
            return falls * 2 > RunsToJudge;
        }

        /// <summary>The enemy in the open areas that gives the most XP an hour among those the player can hold for a night with the potion that is next. Nothing when there is none.</summary>
        public (CombatAreaDefinition area, CombatEnemyDefinition enemy) BestHeldFight(string styleId) => WithNext(() => BestHeld(styleId));
        private (CombatAreaDefinition area, CombatEnemyDefinition enemy) BestHeld(string styleId)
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

        // The kinds that would be drunk one after the other are strong enough until the night is over.
        private bool CanHold(CombatEnemyDefinition enemy, string style) => InArea(enemy, style, () => WithAmmo(AmmoForTime(NightSeconds), () => HoldsNow(enemy, style)));

        private bool HoldsNow(CombatEnemyDefinition enemy, string style)
        {
            if (NextPotion == null) return FallsPerHour(null, enemy, style) <= RiskAnHour;
            double night = 0; // the part of it that has its potions
            foreach (var (potion, count) in PotionsInOrder())
            {
                if (!IsStrongEnough(potion, enemy, style)) return false;
                long need = PotionsForTime(potion, NightSeconds, (style, enemy, null));
                if (need <= 0 || (night += count / (double)need) >= 1) return true;
            }
            return false;
        }
        private const double NightSeconds = 10 * 3600;
    }
}
