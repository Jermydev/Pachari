namespace Pachari.UI
{
    public sealed partial class CombatPanel
    {
        private bool watchesHealth;

        /// <summary>How long until the health is whole again. It comes back by the clock, so the line is written anew every few seconds.</summary>
        partial void AddHealthNote(ref string note)
        {
            if (!watchesHealth)
            {
                watchesHealth = true;
                HealthLine.schedule.Execute(ShowRestedHealth).Every(3000);
            }
            note = combat.HealthLine.TrimEnd('.');
        }

        /// <summary>The health that came back while nobody fought: the line, the number and the bar, and what the lists say about somebody who is hurt.</summary>
        private void ShowRestedHealth()
        {
            if (combat == null || !IsStageShown && !IsWindowOpen) return;
            RefreshHealthLine();
            if (combat.PlayerHealth == shownHealth || healthBar == null) return; // nothing new, and a fight shows its blows itself
            ShowPlayerHealth(combat.CurrentEnemy != null ? combat.ActiveSkillId : selectedCombatSkill);
            // The words come with the next picture, which has time to work them out.
            if (shownList == FightList.Enemies) areCardsTryingOut = true;
            else if (shownList == FightList.Dungeons && selectedDungeon < dungeonStartButtons.Count && dungeonStartButtons[selectedDungeon].enabledSelf) isTryingOut = true;
        }
    }
}
