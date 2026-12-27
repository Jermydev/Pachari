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
            session.Combat.DungeonCleared += OnDungeonCleared;
            session.Combat.MapFound += OnMapFound;
        }

        private void UnbindGolden()
        {
            if (currentSession == null) return;
            currentSession.Combat.GoldenCame -= OnGoldenCame;
            currentSession.Combat.GoldenBeaten -= OnGoldenBeaten;
            currentSession.Combat.DungeonCleared -= OnDungeonCleared;
            currentSession.Combat.MapFound -= OnMapFound;
        }

        private void OnGoldenCame(CombatEnemyDefinition enemy)
        {
            if (!RareMomentWords.IsLarge(!currentSession.Combat.HasBeatenGolden, IsFightPage || phoneLayout))
            {
                SoundEffects.PlayCue(Cue.Golden);
                ShowGoldNote(enemy.Icon, $"A golden {enemy.DisplayName}!", $"{GoldenEnemies.GoldTimes} times the gold", ShowFightingPage);
                return;
            }
            TellRareMoment(new RareMoment
            {
                Picture = enemy.Picture, Tint = CombatPanel.GoldenTint, Above = "A lucky meeting", Title = $"A golden {enemy.DisplayName}!",
                Text = $"It carries {GoldenEnemies.GoldTimes} times the gold and better finds.", Sound = Cue.Golden, Seconds = 3f,
            });
        }

        private void OnGoldenBeaten(CombatEnemyDefinition enemy, int gold)
        {
            SoundEffects.PlayCue(Cue.Coins);
            notifications.AddEvent($"Beat a golden {enemy.DisplayName}: +{gold:N0} gold", DateTime.Now);
            ShowGoldNote(enemy.Icon, $"Golden {enemy.DisplayName} beaten", $"+{gold:N0} gold", ShowFightingPage);
        }

        private static string GoldenText(long count) => $"★ {count:N0} golden";

        /// <summary>The line about golden ones on an enemy's page in the monster book.</summary>
        private void AddGoldenRow(ScrollView list, CombatEnemyDefinition enemy)
        {
            if (enemy.IsBoss) return;
            long count = currentSession.Combat.GoldenCount(enemy.Id);
            RecordRow(list, "Golden ones beaten", $"About 1 in {GoldenEnemies.OneIn}, at every place but never in a dungeon. {GoldenEnemies.GoldTimes} times the gold and better finds.", count > 0 ? $"★ {count:N0}" : "None yet", null, count == 0);
            list[list.childCount - 1].Q<Label>(className: "records-value")?.EnableInClassList("records-value--golden", count > 0);
        }
    }
}
