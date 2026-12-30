using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>
    /// "Take my best" on the enemy page: the weapon from the bank or the hands, with the points or the element, that does the most damage to these enemies. Only an element the player has runes for.
    /// The player asks for it; nothing here happens by itself. Armour, arrows and everything else stay as they are.
    /// </summary>
    public sealed class BestWeapon
    {
        /// <summary>Less than this is no reason to change: 1 is the damage of now.</summary>
        private const double Worth = 1.005;

        public ItemDefinition Weapon { get; private set; }
        /// <summary>The points or the element; for a knight the kind of the weapon.</summary>
        public CombatDamageType Type { get; private set; }
        public bool NewWeapon { get; private set; }
        public bool NewType { get; private set; }
        public bool IsWorn => !NewWeapon && !NewType;
        private bool usesChoice;

        /// <summary>The best against one enemy.</summary>
        public static BestWeapon For(GameSession session, SkillDatabase database, string style, CombatEnemyDefinition enemy) =>
            For(session, database, style, new[] { (enemy, 1) }, null);

        /// <summary>The best for a whole run: the one that is through soonest.</summary>
        public static BestWeapon For(GameSession session, SkillDatabase database, string style, DungeonDefinition dungeon) =>
            For(session, database, style, dungeon.Waves.Where(w => w?.Enemy != null).Select(w => (w.Enemy, w.Count)).ToArray(), dungeon);

        private static BestWeapon For(GameSession session, SkillDatabase database, string style, (CombatEnemyDefinition foe, int count)[] foes, DungeonDefinition dungeon)
        {
            var combat = session.Combat;
            var kit = RaidKit.Of(session.Skills, session.Equipment);
            string hand = $"{style}/{(int)EquipmentSlot.Tool}/";
            string ammo = RaidKit.AmmoLine("ranged", "");
            kit.worn.RemoveAll(w => w.StartsWith(hand, StringComparison.Ordinal) || w.StartsWith(ammo, StringComparison.Ordinal));
            // In a fight the question is about the next enemy, so what waits for it counts as worn.
            var worn = database.FindItem(combat.ItemIdAhead(style, EquipmentSlot.Tool));
            var held = database.FindItem(session.Equipment.GetItemId(style, EquipmentSlot.Tool));
            var types = style == "melee" ? null : DamageTypes.Of(style);
            var mine = combat.ChosenAhead(style);
            // The best runes of every element, so that each is judged by what it really does. Without any the element makes no difference.
            var runes = style != "magic" ? new List<ItemDefinition>() : types.Select(combat.BestRune).Where(r => r != null).ToList();
            kit.worn.AddRange(runes.Select(r => RaidKit.AmmoLine("magic", r.Id)));

            BestWeapon best = null;
            double soonest = double.MaxValue;
            // What is in the hands comes first, with the kind of now: something else has to be better.
            foreach (var weapon in database.GearFor(style, EquipmentSlot.Tool).Where(i => i != worn && i.CombatPower > 0 && (i == held || session.Inventory.Count(i.Id) > 0)
                         && combat.EquipLevel(style, i) >= i.RequiredSkillLevel).Prepend(worn))
            {
                if (weapon == null && style != "melee") continue;
                int others = kit.worn.Count;
                if (weapon != null) kit.worn.Add(hand + weapon.Id);
                if (style == "ranged" && combat.ArrowsFor(weapon) is { } arrows) kit.worn.Add(ammo + arrows.Id); // a crossbow without bolts is no better than it is
                var trial = kit.Build(database);
                kit.worn.RemoveRange(others, kit.worn.Count - others);
                foreach (var type in types == null ? new[] { weapon.HitType() } : types.OrderByDescending(t => t == mine).ToArray())
                {
                    trial.TakeType(type);
                    if (trial.DamageTypeOf(style) != type && (style != "magic" || runes.Count > 0)) continue; // no arrows: points do nothing
                    double seconds = foes.Sum(f => f.count * Seconds(trial, style, f.foe, dungeon));
                    if (best != null && seconds * Worth >= soonest) continue;
                    soonest = seconds;
                    best = new BestWeapon { Weapon = weapon, Type = type, NewWeapon = weapon != worn, NewType = types != null && type != mine && trial.UsesChoice(style), usesChoice = trial.UsesChoice(style) };
                }
            }
            return best;
        }

        private static double Seconds(CombatManager trial, string style, CombatEnemyDefinition foe, DungeonDefinition dungeon)
        {
            double hit = trial.RaidHitOnAverage(foe, style) * trial.LuckyHitsOnAverage(style), every = trial.RaidHitSeconds(style);
            var rule = dungeon == null ? null : trial.RuleBiting(dungeon, foe, style);
            if (rule?.Cost == RuleCost.WeakHits) hit *= BossRules.HitShare;
            if (rule?.Cost == RuleCost.SlowHits) every *= BossRules.SlowTimes;
            return foe.MaximumHealth / Math.Max(1, hit) * every;
        }

        /// <summary>Takes it. Returns what to say, also when it could not be taken.</summary>
        public string Take(GameSession session, string style)
        {
            var combat = session.Combat;
            if (IsWorn) return AlreadyText;
            var shield = style == "melee" ? combat.ItemIdAhead("defence", EquipmentSlot.Tool) : null;
            bool waits = combat.IsInTheFight(style, EquipmentSlot.Tool);
            if (NewWeapon && !combat.TryEquipItem(style, EquipmentSlot.Tool, Weapon)) return combat.LastMessage;
            if (NewType) combat.ChooseType(Type);
            string what = style == "melee" ? $"your {Weapon.DisplayName}" : style == "magic"
                ? NewWeapon ? $"your {Weapon.DisplayName} with {DamageWords.Of(Type)}" : DamageWords.Of(Type)
                : !NewWeapon ? DamageWords.Tips(Type) : usesChoice ? $"your {Weapon.DisplayName} with {DamageWords.Tips(Type)}" : $"your {Weapon.DisplayName}";
            bool noShield = !string.IsNullOrEmpty(shield) && string.IsNullOrEmpty(combat.ItemIdAhead("defence", EquipmentSlot.Tool));
            string most = $"{(NewWeapon || style != "ranged" ? "It does" : "They do")} the most damage here.";
            if (waits) return $"You take {what} {combat.WhenText}. {most}{(noShield ? " It needs both hands, so your shield goes to the bank." : "")}";
            return $"You take {what}. {most}{(noShield ? " It needs both hands, so your shield is in your bank." : "")}";
        }

        public const string AlreadyText = "You already have your best in your hands.";
    }
}
