using System;
using System.Collections.Generic;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>The late game of a profile: treasure maps, growing companions, story pages, level goals, secret recipes and mastery choices.</summary>
    public partial class GameSession
    {
        public TreasureMaps Maps { get; private set; }

        /// <summary>
        /// Real time worked, whatever the work: the skill, the place (an area, a dungeon or an action) and the seconds. It is
        /// told with every finished action and every defeat, so it is the same with the game open and closed.
        /// </summary>
        public event Action<string, string, double> Worked;

        private void WireLate(SkillDatabase database)
        {
            Runner.Completed += (action, _) =>
            {
                if (action?.Skill != null) Worked?.Invoke(action.Skill.Id, action.Id, Runner.FinishedSeconds);
            };
            Combat.EnemyDefeated += _ =>
            {
                double seconds = Combat.TakeFoughtSeconds();
                if (seconds > 0) Worked?.Invoke(Combat.ActiveSkillId, Combat.PlaceId, seconds);
            };

            Maps = new TreasureMaps(this, database, AddGold);
            Worked += (skillId, _, seconds) => Maps.Work(skillId, seconds);
            Worked += (_, _, seconds) => Companions.Grow(seconds);
        }

        /// <summary>What else lies in a treasure chest, in words, or empty.</summary>
        internal string TreasureExtra() => "";

        private void RestoreLate(SaveData data)
        {
            Maps.Restore(data);
        }

        private void SaveLate(SaveData data)
        {
            Maps.Save(data);
        }
    }
}
