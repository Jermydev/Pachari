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
                effectsCombat.Missed -= OnMissShown;
                effectsCombat.AttackBlocked -= OnBlockShown;
                effectsCombat.AttackDodged -= OnDodgeShown;
                effectsCombat.BarrierHit -= OnBarrierShown;
                effectsCombat.Healed -= OnHealShown;
                effectsCombat.EnemyHealed -= OnEnemyHealShown;
                UnbindMoves(effectsCombat);
            }
            effectsCombat = manager;
            if (manager == null) return;
            effects ??= new FightEffects(playerPortrait.parent, playerPortrait.parent) { OwnType = () => effectsCombat.DamageTypeOf(effectsCombat.ActiveSkillId) };
            manager.Hit += OnHitShown;
            manager.Missed += OnMissShown;
            manager.AttackBlocked += OnBlockShown;
            manager.AttackDodged += OnDodgeShown;
            manager.BarrierHit += OnBarrierShown;
            manager.Healed += OnHealShown;
            manager.EnemyHealed += OnEnemyHealShown;
            BindMoves(manager);
        }

        private void OnHitShown(bool byPlayer)
        {
            if (byPlayer) motion.Hit();
            var enemy = effectsCombat.CurrentEnemy;
            if (enemy == null) return;
            if (byPlayer) { int hit = effectsCombat.PlayerDamage(); effects.Say(FightNumber.Hit, hit, FightEffects.SizeOf(hit, enemy.MaximumHealth)); }
            else effects.Blow(effectsCombat.LastBlow, effectsCombat.PlayerMaximumHealth, enemy.IsBoss, effectsCombat.WasCrushed);
        }

        // The blow is swung to its end, but only a word comes of it.
        private void OnMissShown()
        {
            motion.Hit();
            effects.Say(FightNumber.Miss, 0);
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

        /// <summary>How far the archer is out of the way now, 0 to 1: a step back and to the side, and back again.</summary>
        private float DodgePart(float deltaTime)
        {
            if (dodgeRemaining <= 0) return 0;
            dodgeRemaining = Mathf.Max(0, dodgeRemaining - deltaTime);
            return Mathf.Sin(dodgeRemaining / DodgeDuration * Mathf.PI);
        }

        private void OnHealShown(int amount) => effects.Say(FightNumber.Heal, amount);
        private void OnEnemyHealShown(int amount) => effects.Say(FightNumber.FoeHeal, amount, FightEffects.SizeOf(amount, effectsCombat.EnemyMaximumHealth));
    }
}
