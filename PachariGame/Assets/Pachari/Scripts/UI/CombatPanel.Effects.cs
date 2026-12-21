using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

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
                effectsCombat.AttackDodged -= OnDodgeShown;
                effectsCombat.BarrierHit -= OnBarrierShown;
                effectsCombat.Healed -= OnHealShown;
                effectsCombat.EnemyHealed -= OnEnemyHealShown;
                UnbindMoves(effectsCombat);
            }
            effectsCombat = manager;
            if (manager == null) return;
            effects ??= new FightEffects(playerPortrait.parent, playerPortrait.parent);
            manager.Hit += OnHitShown;
            manager.AttackBlocked += OnBlockShown;
            manager.AttackDodged += OnDodgeShown;
            manager.BarrierHit += OnBarrierShown;
            manager.Healed += OnHealShown;
            manager.EnemyHealed += OnEnemyHealShown;
            BindMoves(manager);
        }

        private void OnHitShown(bool byPlayer)
        {
            var enemy = effectsCombat.CurrentEnemy;
            if (enemy == null) return;
            if (byPlayer) { int hit = effectsCombat.PlayerDamage(); effects.Say(FightNumber.Hit, hit, FightEffects.SizeOf(hit, enemy.MaximumHealth)); }
            else effects.Blow(effectsCombat.LastBlow, effectsCombat.PlayerMaximumHealth, enemy.IsBoss, effectsCombat.WasCrushed);
        }

        private void OnBlockShown() => effects.Say(FightNumber.Blocked, 0);
        private void OnBarrierShown(int held) => effects.Say(FightNumber.Barrier, held);

        private const float DodgeDuration = .42f;
        private float dodgeRemaining;

        private void OnDodgeShown()
        {
            effects.Say(FightNumber.Dodged, 0);
            if (GameSettings.ScreenEffects && combatStage.style.display == DisplayStyle.Flex) dodgeRemaining = DodgeDuration;
        }

        /// <summary>The archer steps back and to the side, and returns. Nothing is touched while nobody dodges.</summary>
        private void MoveDodge(float deltaTime)
        {
            if (dodgeRemaining <= 0) return;
            dodgeRemaining = Mathf.Max(0, dodgeRemaining - deltaTime);
            float step = Mathf.Sin(dodgeRemaining / DodgeDuration * Mathf.PI);
            if (dodgeRemaining <= 0) playerPortrait.style.translate = StyleKeyword.Null;
            else playerPortrait.style.translate = new Translate(Length.Percent(-9f * step), Length.Percent(2f * step));
        }
        private void OnHealShown(int amount) => effects.Say(FightNumber.Heal, amount);
        private void OnEnemyHealShown(int amount) => effects.Say(FightNumber.FoeHeal, amount, FightEffects.SizeOf(amount, effectsCombat.EnemyMaximumHealth));
    }
}
