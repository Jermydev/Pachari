using System;
using Pachari.Items;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>The rule of a dungeon boss in the normal fight, and whether the player is ready for it (see BossRules).</summary>
    public sealed partial class CombatManager
    {
        private double regrowTimer;
        private int healedByRule, headsGrown;
        /// <summary>Set while a question about another fight is answered (see As): the rule of this one is not part of it.</summary>
        private bool elsewhere;

        /// <summary>The boss healed this much by its rule. For showing it.</summary>
        public event Action<int> EnemyHealed;

        private static CombatEnemyDefinition BossOf(DungeonDefinition dungeon) =>
            dungeon == null || dungeon.Waves.Count == 0 ? null : dungeon.Waves[dungeon.Waves.Count - 1]?.Enemy;

        /// <summary>The rule of the boss being fought in its own dungeon, ready or not; null without one.</summary>
        public BossRule RuleHere =>
            activeDungeon != null && CurrentEnemy != null && CurrentEnemy == BossOf(activeDungeon) ? BossRules.Of(CurrentEnemy.Id) : null;

        /// <summary>The rule of the boss at the end of this dungeon, from the first wave on; null outside of one.</summary>
        public BossRule DungeonRule => BossRules.Of(activeDungeon);

        /// <summary>The rule of the boss being fought, but only while it costs the player something.</summary>
        public BossRule BitingRule => elsewhere ? null : Biting(RuleHere, ActiveSkillId);
        private BossRule Biting(BossRule rule, string style) => rule == null || IsReadyFor(rule, style) ? null : rule;

        /// <summary>For a dungeon done together: the rule of its boss while it costs this player something, else null.</summary>
        internal BossRule RuleBiting(DungeonDefinition dungeon, CombatEnemyDefinition foe, string style) =>
            foe != null && foe == BossOf(dungeon) ? Biting(BossRules.Of(foe.Id), style) : null;

        /// <summary>A draught the player drank takes this rule away.</summary>
        public bool AnsweredByBrew(BossRule rule) => rule != null && Brews?.Answers(rule.BossId) == true;

        /// <summary>True when the player has what makes this rule harmless, fighting in that style.</summary>
        public bool IsReadyFor(BossRule rule, string styleId)
        {
            if (AnsweredByBrew(rule)) return true;
            string style = ValidStyle(styleId);
            switch (rule.Answer)
            {
                case RuleAnswer.Helmet: return WornPiece(style, EquipmentSlot.Helmet) != null;
                case RuleAnswer.Stance: return StanceOf(style) != Stance.Attack;
                case RuleAnswer.Potion: return ((NextPotion ?? RunPotion)?.HealingAmount ?? 0) >= rule.Needs;
                case RuleAnswer.LongWeapon: return IsLongWeapon(WornPiece(style, EquipmentSlot.Tool), style);
                case RuleAnswer.Armour:
                    int warm = 0;
                    foreach (var slot in ArmourSlots)
                        if ((WornPiece(style, slot)?.RequiredSkillLevel ?? 0) >= rule.Needs) warm++;
                    return warm >= BossRules.WarmPieces;
                case RuleAnswer.Charm: return WornPiece("combat", EquipmentSlot.Charm) != null;
                default:
                    var (first, second) = Specials.For(style, true);
                    return first?.Kind == rule.Kind || second?.Kind == rule.Kind;
            }
        }

        private ItemDefinition WornPiece(string owner, EquipmentSlot slot)
        {
            var piece = database?.FindItem(equipment?.GetItemId(owner, slot));
            return piece != null && piece.Fits(owner, slot) ? piece : null;
        }

        /// <summary>The long weapon of each class: a knight's spear (a trident and a very long fork count), an archer's crossbow and a mage's staff.</summary>
        public static bool IsLongWeapon(ItemDefinition weapon, string style) =>
            weapon != null && (style == "ranged" ? weapon.IsCrossbow : style == "magic" ? weapon.IsStaff()
                : weapon.Id.EndsWith("_spear", StringComparison.Ordinal) || weapon.Id.EndsWith("_lance", StringComparison.Ordinal)
                || weapon.Id.EndsWith("_trident", StringComparison.Ordinal) || weapon.Id.EndsWith("_fork", StringComparison.Ordinal));

        private void StartRule() { regrowTimer = 0; healedByRule = headsGrown = 0; }

        private void HealEnemy(int amount)
        {
            int healed = Math.Min(amount, CurrentEnemy.MaximumHealth - enemyHealth);
            if (healed <= 0) return;
            enemyHealth += healed;
            healedByRule += healed;
            EnemyHealed?.Invoke(healed);
        }

        /// <summary>Kester: a little health back every second, until it has healed all a rule may.</summary>
        private void Regrow(double seconds)
        {
            if (enemyHealth <= 0 || BitingRule?.Cost != RuleCost.Regrows) return;
            int full = CurrentEnemy.MaximumHealth, most = (int)(full * BossRules.HealedShare);
            for (regrowTimer += seconds; regrowTimer >= 1; regrowTimer -= 1)
                HealEnemy(Math.Min(most - healedByRule, Math.Max(1, (int)Math.Round(full * BossRules.RegrowsASecond))));
        }

        /// <summary>The Astral Hydra: each time its health falls past another quarter, a head grows back and heals it.</summary>
        private void GrowHeads()
        {
            if (enemyHealth <= 0 || headsGrown >= BossRules.Heads || BitingRule?.Cost != RuleCost.HeadsGrowBack) return;
            int full = CurrentEnemy.MaximumHealth;
            while (headsGrown < BossRules.Heads && enemyHealth <= full * (BossRules.Heads - headsGrown) / (BossRules.Heads + 1.0))
            {
                headsGrown++;
                HealEnemy((int)(full * BossRules.HealedShare / BossRules.Heads));
            }
        }

        /// <summary>The health a fight with the current enemy has to get through: its own, and what it heals by its rule. For the estimates.</summary>
        private int HealthToBeat(double damageASecond)
        {
            int full = CurrentEnemy.MaximumHealth;
            double most = full * BossRules.HealedShare, aSecond = full * BossRules.RegrowsASecond;
            return BitingRule?.Cost switch
            {
                RuleCost.HeadsGrowBack => full + (int)most,
                RuleCost.Regrows => full + (int)(damageASecond > aSecond ? Math.Min(most, aSecond * full / (damageASecond - aSecond)) : most),
                _ => full
            };
        }

        /// <summary>How many potions one drink costs in this fight.</summary>
        private int PotionsADrink => BitingRule?.Cost == RuleCost.PotionsBoil ? BossRules.BoiledPotions : 1;

        /// <summary>What to change after a fight that a rule made longer, or an empty string.</summary>
        public string RuleAdvice => BitingRule is { } rule ? $"{rule.Name} made it harder. {rule.HelpLine(ActiveSkillId)}" : "";
    }
}
