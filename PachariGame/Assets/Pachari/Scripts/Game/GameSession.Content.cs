using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>
    /// The solo content that sits beside the core session: running totals, daily bounties, companions and
    /// achievements. They are kept here so GameSession itself only gets a few hook lines.
    /// </summary>
    public partial class GameSession
    {
        /// <summary>Running totals by name. Raids, trading and the town add to their own counters here.</summary>
        public GameStats Stats { get; } = new();

        private HashSet<string> bossIds;

        private void WireContent(SkillDatabase database)
        {
            Runner.Completed += (action, completions) =>
            {
                Stats.Add(GameStats.Actions, completions);
                Stats.Add(GameStats.ActionsIn(action?.Skill?.Id), completions);
            };
            Farming.Harvested += (_, quantity) => Stats.Add(GameStats.Harvests, quantity);
            Combat.EnemyDefeated += enemyId =>
            {
                Stats.Add(GameStats.Kills, 1);
                if (IsBoss(database, enemyId)) Stats.Add(GameStats.BossKills, 1);
            };
            Combat.Died += (_, _) => Stats.Add(GameStats.Deaths, 1);
            Goals.Rewarded += _ => Stats.Add(GameStats.CampGoalsDone, 1);
        }

        private bool IsBoss(SkillDatabase database, string enemyId)
        {
            if (string.IsNullOrEmpty(enemyId) || database == null) return false;
            bossIds ??= new HashSet<string>(database.CombatAreas.SelectMany(a => a.Enemies)
                .Concat(database.Dungeons.SelectMany(d => d.Waves.Select(w => w.Enemy)))
                .Where(e => e != null && e.IsBoss).Select(e => e.Id));
            return bossIds.Contains(enemyId);
        }

        private void RestoreContent(SaveData data) => Stats.Restore(data);

        private void SaveContent(SaveData data) => Stats.Save(data);
    }
}
