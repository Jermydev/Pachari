using System;
using UnityEngine;

namespace Pachari.Game
{
    /// <summary>A boss that changes at half of its health, in the normal fight (see SecondForms).</summary>
    public sealed partial class CombatManager
    {
        /// <summary>What the enemy has become, or null while it is as it came.</summary>
        public SecondForm Form { get; private set; }
        /// <summary>The boss changes now, with the game open. Whoever shows it says so with StandStill; away from the game nobody looks.</summary>
        public event Action<SecondForm> FormChanged;
        private float stillFor;

        /// <summary>The enemy's name and picture as it stands there now.</summary>
        public string EnemyName => Form?.Name ?? CurrentEnemy?.DisplayName;
        public Texture2D EnemyPicture => (Form != null ? Form.Picture : null) ?? CurrentEnemy?.Picture;

        /// <summary>Nobody hits and nobody is hit for this long: every clock of the fight waits, so afterwards it goes on exactly where it was.</summary>
        public void StandStill(float seconds) => stillFor = IsActive && away == null ? seconds : 0;

        // Takes the pause out of a step. True when nothing of the step is left.
        private bool IsStandingStill(ref float deltaSeconds)
        {
            if (stillFor <= 0) return false;
            float waited = Mathf.Min(stillFor, deltaSeconds);
            stillFor -= waited;
            deltaSeconds -= waited;
            return deltaSeconds <= 0;
        }

        // Before each blow of either side, so the first move after the half is already one of the new ones.
        private void LookForSecondForm()
        {
            if (Form != null || enemyHealth <= 0 || SecondForms.With(CurrentEnemy.Id, enemyHealth / (double)CurrentEnemy.MaximumHealth) is not { } form) return;
            Form = form;
            Moves.Become(form);
            LastMessage = form.Note;
            if (away == null) FormChanged?.Invoke(form);
        }

        // The same enemy once more, with all of its health: as it came, with its moves from the first one on.
        private void StartOver()
        {
            EndForm();
            Moves.Start(CurrentEnemy);
        }

        // Another enemy, or it is beaten: then she who came in the first place lies there, and nothing more is said.
        private void EndForm()
        {
            Form = null;
            stillFor = 0;
        }
    }
}
