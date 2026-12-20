using System;
using Pachari.Audio;
using Pachari.Game;
using Pachari.Skills;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>Tells the player about golden enemies: a message and a sound when one comes and when it is beaten, and their count in the monster book.</summary>
    public partial class MainScreenController
    {
        private void BindGolden(GameSession session)
        {
            session.Combat.GoldenCame += OnGoldenCame;
            session.Combat.GoldenBeaten += OnGoldenBeaten;
        }

        private void UnbindGolden()
        {
            if (currentSession == null) return;
            currentSession.Combat.GoldenCame -= OnGoldenCame;
            currentSession.Combat.GoldenBeaten -= OnGoldenBeaten;
        }

        private void OnGoldenCame(CombatEnemyDefinition enemy)
        {
            SoundEffects.PlayCue(Cue.Golden);
            ShowNotice($"A golden enemy! This {enemy.DisplayName} carries {GoldenEnemies.GoldTimes} times the gold", listed: false);
        }

        private void OnGoldenBeaten(CombatEnemyDefinition enemy, int gold) => ShowNotice($"You beat a golden {enemy.DisplayName}: +{gold:N0} gold");

        private static string GoldenText(long count) => $"★ {count:N0} golden";

        /// <summary>The line about golden ones on an enemy's page in the monster book.</summary>
        private void AddGoldenRow(ScrollView list, CombatEnemyDefinition enemy)
        {
            if (enemy.IsBoss) return;
            long count = currentSession.Combat.GoldenCount(enemy.Id);
            RecordRow(list, "Golden ones beaten", $"About 1 in {GoldenEnemies.OneIn} in the combat areas. {GoldenEnemies.GoldTimes} times the gold and better finds.", count > 0 ? $"★ {count:N0}" : "None yet", null, count == 0);
            list[list.childCount - 1].Q<Label>(className: "records-value")?.EnableInClassList("records-value--golden", count > 0);
        }
    }
}
