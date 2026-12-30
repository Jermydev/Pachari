using System;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>
    /// The health belongs to the player and not to the fight: whoever stops hurt and comes back is still hurt. While nobody fights it comes back evenly, from
    /// nothing to full in an hour, whatever else is done and also while the game is closed. It goes by the time that has passed, so nothing has to run for it.
    /// </summary>
    public sealed partial class CombatManager
    {
        /// <summary>From nothing to full health without a fight.</summary>
        public const double SecondsToRest = 3600;

        /// <summary>The time to go by, set by the session: a clock that was put back heals nobody.</summary>
        internal Func<DateTime> Clock = () => DateTime.UtcNow;

        // Outside of a fight only the share of the full health is known, and since when. So more health with a new level never heals.
        private bool isResting = true;
        private double restShare = 1;
        private long restFrom;
        // A fight ended after a win: the next one begins no sooner than the next enemy would have come.
        private float waitAfterWin;

        private bool isClimbing; // in the tower nobody rests

        private double SecondsRested => isResting && !isClimbing ? Math.Max(0, (Clock().Ticks - restFrom) / (double)TimeSpan.TicksPerSecond) : 0;
        private double ShareNow => !isResting ? playerHealth / (double)PlayerMaximumHealth : restShare >= 1 ? 1 : Math.Min(1, restShare + SecondsRested / SecondsToRest);

        public int PlayerHealth => IsDead ? 0 : isResting ? Math.Clamp((int)(ShareNow * PlayerMaximumHealth + 1e-6), 1, PlayerMaximumHealth) : playerHealth;

        /// <summary>The seconds until the health is full again without a fight; 0 when it is, or while a fight goes on.</summary>
        public double SecondsUntilWhole => IsActive || IsDead ? 0 : (1 - ShareNow) * SecondsToRest;

        /// <summary>For the Combat page: "Full again in 24 minutes." Empty when there is nothing to say.</summary>
        public string HealthLine => SecondsUntilWhole is var seconds && seconds <= 0 ? ""
            : (int)Math.Ceiling(seconds / 60) is var minutes && minutes <= 1 ? "Full again in a minute." : $"Full again in {minutes} minutes.";

        private void Rest(double secondsAgo = 0)
        {
            if (!isResting) restShare = Math.Clamp(playerHealth / (double)PlayerMaximumHealth, 0, 1);
            isResting = true;
            restFrom = Clock().Ticks - (long)(secondsAgo * TimeSpan.TicksPerSecond);
        }

        /// <summary>
        /// The fight is over for good, whoever ended it. What is left of the health stays with the player, and nobody waits for them to come back: the enemy is back at
        /// full health the next time, and a dungeon begins at its first wave.
        /// </summary>
        private void EndFight()
        {
            if (queuedRespawnEnemy != null) waitAfterWin = enemyRespawnRemaining;
            if (IsGolden) goldenNext = CurrentEnemy?.Id; // it stays a golden one
            IsActive = false;
            Rest();
            LeavePlace();
            if (!isPaying) TakeNextAfterFight();
        }

        private void LeavePlace()
        {
            CurrentEnemy = queuedRespawnEnemy = null;
            EndForm();
            IsGolden = false;
            activeDungeon = null;
            activeArea = null;
            enemyHealth = 0;
            playerAttackTimer = enemyAttackTimer = enemyRespawnRemaining = 0;
        }

        /// <summary>The part of the full health a player stands up with after a fall. From then on it comes back as ever.</summary>
        public const double ShareAfterFall = .25;
        public const string AfterFallText = "You stand up with a quarter of your health. It is full again in about 45 minutes.";

        // The health comes back from the moment of the fall on, however long the window about it stays open.
        private void LieDown()
        {
            IsActive = false;
            (restShare, isResting, playerHealth) = (ShareAfterFall, true, 0);
            restFrom = Clock().Ticks;
        }

        /// <summary>The fight was over so long before the end of the time away: the rest since then counts.</summary>
        private void RestedSince(double secondsAgo)
        {
            if (isResting) restFrom = Clock().Ticks - (long)(secondsAgo * TimeSpan.TicksPerSecond);
        }

        private void Heal() => (restShare, isResting, playerHealth) = (1, true, PlayerMaximumHealth);

        /// <summary>
        /// Into a fight with the health of now. Gives back the seconds until its enemy may come: to begin again is no way around the wait after a win, and none
        /// around the wait between two potions.
        /// </summary>
        private float TakeHealthAlong()
        {
            double rested = SecondsRested, wait = queuedRespawnEnemy != null ? enemyRespawnRemaining : waitAfterWin;
            if (IsDead) (IsDead, wait) = (false, 0);
            playerHealth = PlayerHealth;
            isResting = false;
            LastDeathXpLoss = 0; LastDeathSkillId = null;
            queuedRespawnEnemy = null; enemyRespawnRemaining = waitAfterWin = 0;
            potionCooldown = Math.Max(0, potionCooldown - rested);
            return (float)Math.Max(0, wait - rested);
        }

        // The first enemy of a fight: at once, or when the wait after the last win is over.
        private void Meet(CombatEnemyDefinition enemy, float wait, bool drinksFirst = true)
        {
            if (wait <= 0) SpawnEnemy(enemy);
            else
            {
                EndForm();
                (CurrentEnemy, queuedRespawnEnemy, enemyHealth, enemyRespawnRemaining) = (enemy, enemy, 0, wait);
                playerAttackTimer = enemyAttackTimer = 0;
            }
            if (drinksFirst) DrinkFirst(Math.Max(AutoPotionHealth, SafeFromOneBlow)); // the fight is not on yet, so DrinksBelow does not know the blow
        }

        /// <summary>Whoever is hurt drinks before the first blow, until no more potion would be drunk in the fight either.</summary>
        private void DrinkFirst(int atOrBelow)
        {
            while (playerHealth <= atOrBelow && DrinkOne()) { }
        }

        /// <summary>The health to go into the tower with, also out of an own fight, which waits meanwhile; whoever is hurt drinks first.</summary>
        internal int HealthToGoIn()
        {
            if (IsDead) Respawn();
            bool resting = !IsActive;
            if (resting) TakeHealthFromRest();
            DrinkFirst(AutoPotionHealth); // the enemy here is that of the own fight, or an old one
            if (resting) Rest();
            isClimbing = true;
            return PlayerHealth;
        }

        /// <summary>
        /// Back from the tower. A climb never costs health, whether the player left or fell and whether an own fight waits or not: it is as much as at the door,
        /// or what was left at the end when that is more.
        /// </summary>
        internal void ComeBackWith(int health)
        {
            int best = Math.Clamp(Math.Max(PlayerHealth, health), 1, PlayerMaximumHealth);
            isClimbing = false;
            if (IsDead) return;
            (playerHealth, isResting) = (best, false);
            if (!IsActive) Rest();
        }

        private void TakeHealthFromRest()
        {
            potionCooldown = Math.Max(0, potionCooldown - SecondsRested);
            playerHealth = PlayerHealth;
            isResting = false;
        }

        // How hurt the player is before a fight, in quarters: 4 is nearly whole. In a fight the next runs are the question, and they begin as the last one ends.
        private int QuartersBefore => IsActive ? 4 : (int)Math.Round(ShareNow * 4) is var quarters && ShareNow > .95 ? 4 : Math.Min(3, quarters);

        private void SaveHealth(SaveData data)
        {
            if (!isResting || ShareNow >= 1) return; // a fight that runs saves its own health
            data.healthLost = Math.Round(1 - restShare, 6);
            data.healthUtcTicks = isClimbing ? Clock().Ticks : restFrom;
        }

        /// <summary>Asked once a save has its levels, which decide how much full health is. An old save says nothing, and nothing lost is full.</summary>
        internal void RestoreHealth(SaveData data)
        {
            Heal();
            if (data == null) return;
            if (!string.IsNullOrEmpty(data.fightStyle) && data.fightHealth > 0)
            {
                // For a fight that can not go on (see RestoreFight): the player is as hurt as in it.
                restShare = Math.Clamp(data.fightHealth / (double)PlayerMaximumHealth, 0, 1);
                restFrom = Math.Clamp(data.lastSavedUtcTicks, 0, Clock().Ticks);
                return;
            }
            if (double.IsNaN(data.healthLost) || data.healthLost <= 0) return;
            restShare = Math.Clamp(1 - data.healthLost, 0, 1);
            restFrom = Math.Clamp(data.healthUtcTicks, 0, Clock().Ticks);
        }

        // ---- The question before a fight ----

        /// <summary>With less than one chance in thirty to fall before the health is back nobody is warned.</summary>
        private const double HurtRisk = .03;
        /// <summary>Nor with less than one in ten to fall within an hour. Who would fall there with full health as well is told that instead: rest is no help.</summary>
        private const double HurtHourRisk = .1, HurtHour = 3600;
        public const string HurtText = "You are hurt, and you have no potion ready: you could fall soon. Rest first.";

        /// <summary>Without a potion, with the health of now: falls against this enemy although a fresh player would hold out. Whoever has potions drinks first.</summary>
        public bool IsTooHurtFor(CombatEnemyDefinition enemy, string styleId)
        {
            if (enemy == null || NextPotion != null || PlayerHealth is var health && health >= PlayerMaximumHealth) return false;
            // In twentieths, so that not every blow asks anew.
            int about = Math.Max(1, health * 20 / PlayerMaximumHealth * PlayerMaximumHealth / 20);
            string style = ValidStyle(styleId);
            if (health < PlayerMaximumHealth * .5 && RiskFrom(about, enemy, style) >= HurtRisk) return true;
            double fresh = 1 - Math.Exp(-FallsPerHour(null, enemy, style));
            return fresh < .5 && RiskFrom(about, enemy, style, HurtHour) >= Math.Max(HurtHourRisk, 2 * fresh);
        }
    }
}
