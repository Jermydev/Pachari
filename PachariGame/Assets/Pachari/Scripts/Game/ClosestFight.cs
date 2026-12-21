using System;
using Pachari.Save;

namespace Pachari.Game
{
    /// <summary>Remembers the closest moment of a fight that goes on while the player is away, for the welcome back story.</summary>
    public partial class GameSession
    {
        /// <summary>Starts watching. What comes back is called with the report when the time away has been played out.</summary>
        private Action<OfflineReport> WatchClosestFight()
        {
            int closest = int.MaxValue;
            void Look(string _) => closest = Math.Min(closest, Combat.PlayerHealth);
            Combat.EnemyDefeated += Look;
            return report =>
            {
                Combat.EnemyDefeated -= Look;
                if (report.Fight == null || closest == int.MaxValue) return;
                report.Fight.ClosestHealth = closest;
                report.Fight.MaximumHealth = Combat.PlayerMaximumHealth;
            };
        }
    }
}
