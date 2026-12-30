using Pachari.Game;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>Special attacks and boss moves on the combat screen (see SpecialBar and BossMoveFx).</summary>
    public sealed partial class CombatPanel
    {
        /// <summary>The player wants to choose special attacks.</summary>
        public event System.Action SpecialsWanted;
        /// <summary>The style whose page is open, or that is being fought with.</summary>
        public string ShownStyle => combat?.CurrentEnemy != null ? combat.ActiveSkillId : selectedCombatSkill;

        private void BindMoves(CombatManager manager)
        {
            var scene = playerPortrait.parent;
            effects.Moves ??= new BossMoveFx(scene, enemyPortrait, () => IsFirstFormShown ? default : combat?.Warning ?? default,
                () => combat != null && combat.StanceOf(combat.ActiveSkillId) == Stance.Attack) { Above = EnemyFacts ?? stagePace };
            if (effects.Specials == null)
            {
                effects.Specials = new SpecialBar(() => SpecialsWanted?.Invoke());
                scene.Add(effects.Specials.Root);
            }
            effects.Moves.Stop();
            formChange?.Stop();
            manager.Special.Used += OnSpecialShown;
            manager.Special.Wounded += OnWoundShown;
            manager.Moves.Landed += OnMoveShown;
            manager.HeavyBlowHit += OnHeavyBlowShown;
            manager.FormChanged += OnFormChanged;
            manager.CloudHurt += OnCloudShown;
            manager.Withstood += OnWithstoodShown;
        }

        private void UnbindMoves(CombatManager manager)
        {
            manager.Special.Used -= OnSpecialShown;
            manager.Special.Wounded -= OnWoundShown;
            manager.Moves.Landed -= OnMoveShown;
            manager.HeavyBlowHit -= OnHeavyBlowShown;
            manager.FormChanged -= OnFormChanged;
            formChange?.Stop(); // or it goes on to its end, with its sound, when the profile is closed
            manager.CloudHurt -= OnCloudShown;
            manager.Withstood -= OnWithstoodShown;
        }

        /// <summary>The fight went into or out of a dungeon: some have a picture of their own.</summary>
        public event System.Action DungeonSceneChanged;
        private string sceneDungeon = "";

        private bool IsStageShown => combatStage.style.display == DisplayStyle.Flex;

        private void OnSpecialShown(SpecialAttack attack, int damage, int healed)
        {
            if (!IsStageShown || !LivelyTouches.IsShown(combatStage)) return;
            effects.Specials.Flash(attack);
            effects.Special(attack, damage);
            if (healed > 0) effects.Say(FightNumber.Heal, healed);
        }

        private void OnWoundShown(SpecialAttack attack, int damage) => effects.Say(FightNumber.Special, damage);
        private void OnMoveShown(BossMove move) { if (IsStageShown) effects.Moves.Land(move); }
        private void OnHeavyBlowShown(BossMove move) { if (IsStageShown) effects.Moves.Alert(); }
        private void OnWithstoodShown(BossMove move, int struckBack)         {
            if (!IsStageShown) return;
            OnAttackBlocked(); // the same pose as for a blocked blow
            effects.Withstand(struckBack);
        }
        private void OnCloudShown(int hurt) => effects.Blow(hurt, effectsCombat.PlayerMaximumHealth, false);

        // Every frame while the stage is on screen.
        private void ShowMoves()
        {
            if (combat == null || effects?.Moves == null) return;
            if (sceneDungeon != combat.ActiveDungeonId)
            {
                sceneDungeon = combat.ActiveDungeonId;
                DungeonSceneChanged?.Invoke();
            }
            effects.Moves.Warn();
            string style = ShownStyle;
            effects.Specials.Show(combat.Special.Pair(style, combat.StyleLevel(style)), combat.SpecialCharge);
        }
    }
}
