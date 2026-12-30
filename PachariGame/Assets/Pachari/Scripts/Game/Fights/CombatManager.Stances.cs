using System;
using System.Collections.Generic;
using Pachari.Save;
using Pachari.Skills;
using Random = UnityEngine.Random;

namespace Pachari.Game
{
    /// <summary>The three ways to stand (GuardRules), kept for each fighting style, and heavy blows withstood in the normal fight.</summary>
    public sealed partial class CombatManager
    {
        // Attack is not kept: it is the way of everybody who never pressed the button.
        private readonly Dictionary<string, Stance> stances = new();

        /// <summary>A heavy blow was withstood: the move, and the damage of the hit back, 0 without one.</summary>
        public event Action<BossMove, int> Withstood;
        /// <summary>Every heavy blow this player withstands, in any fight (also in a raid, the tower and away), and whether it was answered. For the counters.</summary>
        internal event Action<bool> HeavyBlowWithstood;
        internal void NoteWithstood(bool struckBack) => HeavyBlowWithstood?.Invoke(struckBack);

        /// <summary>How the player stands in this style. The guard for heavy blows only waits for its Defence level.</summary>
        public Stance StanceOf(string style) =>
            !stances.TryGetValue(ValidStyle(style), out var stance) ? Stance.Attack
            : stance == Stance.HeavyBlows && !CanGuardHeavyBlows ? Stance.Attack : stance;

        /// <summary>Always behind the guard.</summary>
        public bool IsGuarded(string style) => StanceOf(style) == Stance.Guard;
        private bool Guarding => IsGuarded(ActiveSkillId);
        public bool CanGuardHeavyBlows => DefenceLevel >= GuardRules.HeavyBlowsFrom;
        public int DefenceLevel => skills.GetLevel("defence");

        public void SetStance(string style, Stance stance)
        {
            if (stance == Stance.Attack) stances.Remove(ValidStyle(style)); else stances[ValidStyle(style)] = stance;
            Changed?.Invoke();
        }

        /// <summary>The button: attack, guard, and from its Defence level on guard heavy blows only.</summary>
        public void ToggleStance(string style) => SetStance(style, StanceOf(style) switch
        {
            Stance.Attack => Stance.Guard,
            Stance.Guard when CanGuardHeavyBlows => Stance.HeavyBlows,
            _ => Stance.Attack
        });

        /// <summary>The part of a heavy blow that gets through, from 0 to 1. All of it in the attack stance.</summary>
        internal double HeavyThrough(string style) => StanceOf(style) == Stance.Attack ? 1 : 1 - GuardRules.WithstoodPercent(skills.GetLevel("defence")) / 100.0;

        /// <summary>Of a hundred heavy blows withstood in this style, so many are answered with a hit.</summary>
        internal int StruckBackPercent(string style) => StanceOf(style) == Stance.Attack ? 0 : GuardRules.StruckBackPercent(skills.GetLevel("defence"));

        private int XpOfABlow(CombatEnemyDefinition enemy, string style) =>
            Math.Max(1, UnityEngine.Mathf.RoundToInt(enemy.AttackDamage / 3 * (float)(FightPay.XpShare(enemy.Level) * XpLeft(enemy, style))));

        /// <summary>The Defence XP for one heavy blow withstood, without bonuses.</summary>
        private int XpForWithstanding(CombatEnemyDefinition enemy, string style) => StanceOf(style) == Stance.Attack ? 0 : XpOfABlow(enemy, style) * GuardRules.WithstoodBlows;

        internal void TrainWithstood(CombatEnemyDefinition enemy, string style)
        {
            if (XpForWithstanding(enemy, style) is > 0 and var xp) skills.AddXp("defence", BoostXp(xp, As(enemy, style, () => CombatXpBonusFor("defence", true))));
        }

        private void WithstandBlow(BossMove move)
        {
            TrainWithstood(CurrentEnemy, ActiveSkillId);
            int back = 0;
            if (!unlucky && Random.Range(0, 100) < StruckBackPercent(ActiveSkillId) &&
                HitChance(CurrentEnemy, ActiveSkillId) is var chance && (chance >= 100 || Random.Range(0, 100) < chance)) // the hit back can miss too
            {
                back = Math.Max(1, PlayerDamage());
                enemyHealth -= back;
                GrowHeads();
            }
            LastMessage = GuardRules.Withstood(ActiveSkillId, move.Name, back > 0);
            Withstood?.Invoke(move, back);
            NoteWithstood(back > 0);
        }

        private void SaveStances(SaveData data)
        {
            foreach (var (style, stance) in stances) (stance == Stance.Guard ? data.guardedStyles : data.heavyGuardStyles).Add(style);
        }

        private void RestoreStances(SaveData data)
        {
            foreach (string style in data.guardedStyles) stances[ValidStyle(style)] = Stance.Guard;
            foreach (string style in data.heavyGuardStyles) stances[ValidStyle(style)] = Stance.HeavyBlows;
        }

        /// <summary>For somebody who takes heavy blows whole in this fight; empty for everybody else.</summary>
        private string GuardAdvice(string style, params CombatEnemyDefinition[] foes) =>
            StanceOf(style) == Stance.Attack && Array.Exists(foes, foe => BossMoves.HeavyOf(foe).Count > 0) ? GuardRules.WouldHelp : "";
    }
}
