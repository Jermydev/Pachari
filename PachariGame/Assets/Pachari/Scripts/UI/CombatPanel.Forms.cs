using Pachari.Game;
using UnityEngine;

namespace Pachari.UI
{
    /// <summary>A boss that changes at half of its health, on the combat screen (see FormChangeFx).</summary>
    public sealed partial class CombatPanel
    {
        private FormChangeFx formChange;

        // The fight waits for as long as the change is looked at. On another page nothing is shown, and nothing waits.
        private void OnFormChanged(SecondForm form)
        {
            if (!IsStageShown) return;
            formChange ??= new FormChangeFx(playerPortrait.parent, enemyPortrait, false, stageMessage);
            if (formChange.Play(form, QueueRefresh)) effectsCombat.StandStill(SecondForms.ShowSeconds);
        }

        private bool IsFirstFormShown => formChange?.IsBeforeSwap == true;
        private string EnemyShownName => IsFirstFormShown ? combat.CurrentEnemy.DisplayName : combat.EnemyName;
        private Texture2D EnemyShownPicture => IsFirstFormShown ? combat.CurrentEnemy.Icon : combat.EnemyPicture;
    }
}
