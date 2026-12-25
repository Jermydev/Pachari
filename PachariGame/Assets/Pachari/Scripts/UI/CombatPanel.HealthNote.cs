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
                HealthLine.schedule.Execute(() => { if (combat != null && IsStageShown) RefreshHealthLine(); }).Every(3000);
            }
            note = combat.HealthLine.TrimEnd('.');
        }
    }
}
