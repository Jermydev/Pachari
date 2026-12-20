using System;

namespace Pachari.Game
{
    /// <summary>A breather between two enemies: in the Endless Tower and between the waves of a dungeon.</summary>
    public sealed partial class RaidFighter
    {
        /// <summary>Time without a fight: a change of weapons and the wait for the next potion go on, and both sides start anew.</summary>
        public void Rest(float seconds)
        {
            SwitchSecondsLeft = Math.Max(0, SwitchSecondsLeft - seconds);
            potionWait = Math.Max(0, potionWait - seconds);
            hitTimer = blowTimer = 0;
            barrier.Fill();
            special.NewEnemy();
        }

        /// <summary>Gives back this share of full health to a player who still stands.</summary>
        public void Heal(double share)
        {
            if (!IsDown) Health = Math.Min(MaximumHealth, Health + Math.Max(1, (int)Math.Round(MaximumHealth * share)));
        }
    }
}
