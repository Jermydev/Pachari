using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// How uncommon, rare and legendary gear looks everywhere: green, blue and gold names and frames (USS classes gear--uncommon,
    /// gear--rare, gear--legendary on the slot, card or window), and what a piece does in short words.
    /// </summary>
    public static class GearLook
    {
        /// <summary>In a window to choose a ring: the same one is on the other finger.</summary>
        public const string SameRingText = "You already wear this ring.";

        private static readonly string[] Classes = { null, "gear--uncommon", "gear--rare", "gear--legendary" };

        /// <summary>A name of three lines makes the picture of its slot a little smaller.</summary>
        public static void FitName(VisualElement slot, Label name) =>
            name.RegisterCallback<GeometryChangedEvent>(e => slot.EnableInClassList("bank-slot--long", e.newRect.height > 42));

        /// <summary>Gives an element the colour of this item, or takes it off again for plain items and empty slots.</summary>
        public static void Mark(VisualElement element, ItemDefinition item)
        {
            if (element == null) return;
            var rarity = item != null ? item.GearRarity : GearRarity.None;
            for (int i = 1; i < Classes.Length; i++) element.EnableInClassList(Classes[i], i == (int)rarity);
        }

        public static string ClassOf(GearRarity rarity) => Classes[(int)rarity];

        /// <summary>Gives the name of an item its colour, wherever it stands.</summary>
        public static void MarkName(VisualElement name, ItemDefinition item)
        {
            if (name == null) return;
            name.AddToClassList("gear-name");
            Mark(name, item);
        }

        /// <summary>"+3% XP · 6% chance to get two" for one piece.</summary>
        public static string Effects(ItemDefinition item) =>
            string.Join(" · ", GearPerks.Of(item).Select(p => GearPerks.Describe(p.perk, p.amount, item.EquipmentSkillId)));

        /// <summary>The special effects won and lost by putting on the candidate. Empty when neither piece has any.</summary>
        /// <param name="withLost">Off where what is lost has a line of its own.</param>
        public static string EffectChange(ItemDefinition worn, ItemDefinition candidate, bool withLost = true)
        {
            string List(ItemDefinition of, ItemDefinition against) => of == null ? "" : string.Join(", ", of.GearPerks
                .Where(p => against == null || !against.GearPerks.Any(o => o.perk == p.perk && o.amount == p.amount))
                .Select(p => GearPerks.Describe(p.perk, p.amount, of.EquipmentSkillId)));
            string won = List(candidate, worn), lost = List(worn, candidate);
            var parts = new List<string>();
            if (won.Length > 0) parts.Add($"You gain: {won}.");
            if (lost.Length > 0 && withLost) parts.Add($"You lose: {lost}.");
            return string.Join(" ", parts);
        }

        /// <summary>What changes when the candidate replaces the worn piece: the plain numbers and the special effects.</summary>
        public static string Difference(ItemDefinition worn, ItemDefinition candidate, bool withLost = true)
        {
            if (candidate is { IsAmmo: true }) // its damage is no stat of the outfit
                return (candidate.AmmoDamagePercent - (worn?.AmmoDamagePercent ?? 0)) is var more && more == 0 ? "No change" : $"{more:+0;-0}% damage";
            string numbers = EquipmentCompare.Difference(GearStats.Of(worn), GearStats.Of(candidate)), effects = EffectChange(worn, candidate, withLost);
            if (HandsChange(worn, candidate) is { Length: > 0 } hands) numbers = numbers == "No change" ? hands : $"{numbers}, {hands}";
            if (effects.Length == 0) return numbers;
            return numbers == "No change" ? effects : $"{numbers}. {effects}";
        }

        /// <summary>What putting on a piece of armor does to the bonus of the set: it stays with a newer piece, goes with an older one, or a new one begins. Empty without any.</summary>
        public static string SetChange(SmithingArmourSet before, SmithingArmourSet after) =>
            before == after ? before == null ? "" : $"Your {before.Name} set bonus stays."
            : after != null && (before == null || after.Place > before.Place) ? $"You get the {after.Name} set bonus: {after.Effect}"
            : $"You lose your {before.Name} set: {before.Effect}";

        /// <summary>A weapon for one hand and a heavy one have the same power in one metal: what they do with it is said in words.</summary>
        public static string HandsChange(ItemDefinition worn, ItemDefinition candidate)
        {
            if (worn.IsSpear() || candidate.IsSpear())
                return candidate.IsSpear() == worn.IsSpear() ? "" : worn.IsHeavy() ? "quick blows, not slow hard ones" : candidate.IsHeavy() ? "slow hard blows, not quick ones"
                    : candidate.IsSpear() ? "no shield" : "room for a shield";
            float more = ClassBalance.GreatswordDamage / ClassBalance.GreatswordInterval;
            return candidate.IsHeavy() == worn.IsHeavy() || worn == null && !candidate.IsHeavy() ? ""
                : candidate.IsHeavy() ? $"{(more - 1) * 100:0}% more damage overall, no shield" : $"{(1 - 1 / more) * 100:0}% less damage overall, room for a shield";
        }

        /// <summary>Better in something and worse in nothing. A weapon for both hands is another way to fight, so it is never called better than one for one hand.
        /// A piece whose special effect would be lost is never called better.</summary>
        public static bool IsUpgrade(ItemDefinition worn, ItemDefinition candidate)
        {
            if (worn != null && (candidate.IsHeavy() != worn.IsHeavy() || candidate.IsSpear() != worn.IsSpear())) return false;
            GearStats before = GearStats.Of(worn), after = GearStats.Of(candidate);
            if (worn != null && worn.GearPerks.Any(p => !candidate.GearPerks.Any(o => o.perk == p.perk && o.amount >= p.amount))) return false;
            return EquipmentCompare.IsUpgrade(before, after) ||
                (candidate.GearPerks.Count > 0 && EquipmentCompare.Difference(before, after) == "No change" && EffectChange(worn, candidate).Length > 0);
        }
    }
}
