using Pachari.Game;

namespace Pachari.UI
{
    /// <summary>The numbers, flash and shake of a fight on the combat screen (see FightEffects).</summary>
    public sealed partial class CombatPanel
    {
        private FightEffects effects;
        private CombatManager effectsCombat;

        private void BindEffects(CombatManager manager)
        {
            if (effectsCombat != null)
            {
                effectsCombat.Hit -= OnHitShown;
                effectsCombat.AttackBlocked -= OnBlockShown;
                effectsCombat.Healed -= OnHealShown;
            }
            effectsCombat = manager;
            if (manager == null) return;
            effects ??= new FightEffects(playerPortrait.parent, playerPortrait.parent);
            manager.Hit += OnHitShown;
            manager.AttackBlocked += OnBlockShown;
            manager.Healed += OnHealShown;
        }

        private void OnHitShown(bool byPlayer)
        {
            var enemy = effectsCombat.CurrentEnemy;
            if (enemy == null) return;
            if (byPlayer) { int hit = effectsCombat.PlayerDamage(); effects.Say(FightNumber.Hit, hit, FightEffects.SizeOf(hit, enemy.MaximumHealth)); }
            else effects.Blow(effectsCombat.IncomingDamage(), effectsCombat.PlayerMaximumHealth, enemy.IsBoss);
        }

        private void OnBlockShown() => effects.Say(FightNumber.Blocked, 0);
        private void OnHealShown(int amount) => effects.Say(FightNumber.Heal, amount);
    }
}
