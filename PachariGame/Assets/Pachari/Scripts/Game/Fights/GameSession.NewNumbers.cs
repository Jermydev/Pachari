using System.Linq;
using Pachari.Save;

namespace Pachari.Game
{
    /// <summary>What a save from before the new numbers of fighting is told, once.</summary>
    public partial class GameSession
    {
        /// <summary>The fight that loading this save stopped; null for all others.</summary>
        public StoppedFight StoppedFight { get; private set; }

        // Called last: how a fight goes depends on nearly everything else in the save.
        private void TellNewFightNumbers(SaveData data)
        {
            if (data.fightNumbersTold || !new[] { "melee", "ranged", "magic" }.Any(style => Skills.GetXp(style) > 0)) return;
            LoadNotes.Add("Fighting takes about as long as gathering now, and pays about as much. Armor counts more: a set for your own level helps most. Your levels, gold and gear are all still there.");
            // It was safe when the game was closed. Now it would end in a fall before it pays anything worth having.
            if (Combat.WhyFightIsLost is not { } why) return;
            StoppedFight = new StoppedFight { Style = Combat.ActiveSkillId, Name = Combat.LastFightName, Why = why };
            Combat.Stop();
        }
    }
}
