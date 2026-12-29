using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>
    /// The kind of damage the player does: the weapon of a knight, the points on the arrows, the element of a mage. Every fight, estimate and page asks here.
    /// It is chosen before a fight and stays through it, like the weapon (<see cref="IsInTheFight"/>).
    /// </summary>
    public sealed partial class CombatManager
    {
        public const CombatDamageType FirstPoints = CombatDamageType.Piercing, FirstElement = CombatDamageType.Fire;

        /// <summary>The points on every arrow and bolt.</summary>
        public CombatDamageType ArrowPoints { get; private set; } = FirstPoints;
        /// <summary>The element of all spells, whatever staff, wand or book is worn.</summary>
        public CombatDamageType Element { get; private set; } = FirstElement;

        /// <summary>What this class hits with now. Without arrows a bow pierces, and without runes a spell has no element.</summary>
        public CombatDamageType DamageTypeOf(string style) => ValidStyle(style) switch
        {
            "magic" => UsesChoice("magic") ? Element : CombatDamageType.Neutral,
            "ranged" => UsesChoice("ranged") ? ArrowPoints : CombatDamageType.Piercing,
            _ => EquippedBlade.HitType(),
        };

        /// <summary>There is an arrow or a bolt for the weapon in hand, or a rune of the element. Without one the choice does nothing, and no sentence may praise it.</summary>
        public bool UsesChoice(string style) => AmmoFor(style) != null || style == "magic" && OldRuneRule;

        private bool HoldsCrossbow => WornNow("ranged", EquipmentSlot.Tool)?.IsCrossbow == true;
        /// <summary>"arrows", "bolts" with a crossbow in hand, or "fire runes" for a mage.</summary>
        public string AmmoWord(string style) => style == "magic" ? AmmoWords.Runes(Element) : HoldsCrossbow ? "bolts" : "arrows";
        /// <summary>"Without arrows your bow pierces" or "Without fire runes your spells have no element", for a sentence.</summary>
        public string BareText(string style) => $"Without {AmmoWord(style)} your {(style == "magic" ? "spells have no element" : HoldsCrossbow ? "crossbow pierces" : "bow pierces")}";
        /// <summary>This class would use arrows or runes and has none.</summary>
        public bool IsBare(string style) => UsesAmmo(ValidStyle(style)) && !UsesChoice(ValidStyle(style));

        /// <summary>What this class hits with, on the page of a fight: "Fire", "Needle points", "Piercing, without arrows" or "No element, without fire runes".</summary>
        public string HitText(string style)
        {
            var type = DamageTypeOf(style);
            if (IsBare(style)) return $"{(type == CombatDamageType.Neutral ? "No element" : DamageWords.Name(type))}, without {AmmoWord(style)}";
            return ValidStyle(style) == "ranged" ? DamageWords.Upper(DamageWords.Tips(type)) : DamageWords.Name(type);
        }

        /// <summary>What this class has to get first for this kind: "arrows", or the runes of that element. Empty when it is there.</summary>
        public string NeededFor(string style, CombatDamageType type) => style == "magic" ? OldRuneRule || RunesHeld(type) > 0 ? "" : AmmoWords.Runes(type) : IsBare(style) ? AmmoWord(style) : "";

        /// <summary>What the kinds of damage mean for this class: the right one, or that a better one is there and nothing is lost without it. Empty when there is nothing to say.</summary>
        public (string text, bool good) MatchupText(CombatEnemyDefinition enemy, string style)
        {
            int more = WeakBonus(enemy, style);
            if (more > 0) return (IsBare(style) ? $"{BareText(style)}. That is right for it: {more}% more damage." : DamageWords.Right(style, DamageTypeOf(style), enemy.WeakTo), true);
            return BetterType(enemy, style) is { } better ? (DamageWords.Better(style, better, NeededFor(ValidStyle(style), better.Type)), false) : ("", false);
        }

        /// <summary>How much more this class does to the enemy with what it has in its hands, in percent; 0 for the wrong kind.</summary>
        public int WeakBonus(CombatEnemyDefinition enemy, string style) => enemy == null ? 0 : DamageTypes.Bonus(enemy.WeakTo, DamageTypeOf(style));

        /// <summary>The best kind for this enemy that the class can have, when it is better than the one it has now. A knight only hears of weapons that are in the game.</summary>
        public DamageWeakness? BetterType(CombatEnemyDefinition enemy, string style)
        {
            var kinds = DamageTypes.Of(ValidStyle(style));
            var best = enemy.WeakTo.Where(w => kinds.Contains(w.Type) && (ValidStyle(style) != "melee" || HasWeaponsOf(w.Type))).OrderByDescending(w => w.Percent).FirstOrDefault();
            return best.Percent > WeakBonus(enemy, style) ? best : null;
        }

        /// <summary>There are weapons of this kind for a knight.</summary>
        public bool HasWeaponsOf(CombatDamageType type) =>
            (weaponKinds ??= new HashSet<CombatDamageType>(database?.GearFor("melee", EquipmentSlot.Tool).Select(i => i.HitType()) ?? Enumerable.Empty<CombatDamageType>())).Contains(type);
        private HashSet<CombatDamageType> weaponKinds;

        /// <summary>"Best here: fire. Right for 3 of 5." for all enemies of a dungeon, whatever the player wears now. Empty when no kind is right for any of them.</summary>
        public string BestTypeText(DungeonDefinition dungeon, string styleId)
        {
            string style = ValidStyle(styleId);
            var foes = dungeon.Waves.Where(w => w?.Enemy != null).ToList();
            var best = DamageTypes.Of(style).Where(t => style != "melee" || HasWeaponsOf(t))
                .OrderBy(t => foes.Sum(w => w.Count * w.Enemy.MaximumHealth / (1 + DamageTypes.Bonus(w.Enemy.WeakTo, t) / 100.0))).First();
            int right = foes.Count(w => DamageTypes.Bonus(w.Enemy.WeakTo, best) > 0);
            string many = $"Right for {right} of {foes.Count}.";
            if (right == 0) return "";
            if (style == "ranged" && IsBare(style) && best == CombatDamageType.Piercing) return $"{BareText(style)}. That is best here. {many}";
            string needed = NeededFor(style, best);
            return $"Best here: {(style == "ranged" ? DamageWords.Tips(best) : DamageWords.Of(best))}{(needed.Length > 0 ? $", but you need {needed} for that" : "")}. {many}";
        }

        /// <summary>
        /// Before a raid, where nothing can be changed any more later: "Your fire is right in part 1 of 3." Each class and each kind is right equally often, so
        /// there is no best one, but a group does well with different ones.
        /// </summary>
        public string RightPartsText(RaidBoss boss, string styleId)
        {
            string style = ValidStyle(styleId);
            int parts = boss.IsGiant ? RaidCatalog.GiantParts.Length : boss.Phases;
            var mine = DamageTypeOf(style);
            var right = Enumerable.Range(0, parts).Where(p => DamageTypes.Bonus(boss.WeakIn(p), mine) > 0).Select(p => (p + 1).ToString()).ToList();
            string what = IsBare(style) ? $"{BareText(style)}. That is" : style == "ranged" ? $"Your {DamageWords.Tips(mine)} are" : style == "magic" ? $"Your {DamageWords.Of(mine)} is" : "Your weapon is";
            return right.Count == 0 ? $"{what} right in no part of this fight."
                : right.Count == parts ? $"{what} right in every part." : $"{what} right in {(right.Count == 1 ? "part" : "parts")} {DamageWords.List(right)} of {parts}.";
        }

        // ---- Choosing ----

        /// <summary>The class a kind is chosen for: points for a ranger, an element for a mage.</summary>
        private static string StyleOfChoice(CombatDamageType type) => DamageTypes.IsElement(type) ? "magic" : "ranged";
        private CombatDamageType Chosen(string style) => style == "magic" ? Element : ArrowPoints;

        /// <summary>Points and element stay through a fight, as the weapon does.</summary>
        public bool IsTypeFixed(string style) => style is "ranged" or "magic" && IsInTheFight(style, EquipmentSlot.Tool);

        /// <summary>Why they can't be changed now.</summary>
        public string TypeStaysText(string style)
        {
            string what = style == "magic" ? "element" : "arrow points";
            return FightsElsewhere?.Invoke() == true ? $"You can change your {what} after this fight." : $"Run away first to change your {what}.";
        }

        /// <summary>Other points or another element, for nothing. False in a fight; the message says why.</summary>
        public bool ChooseType(CombatDamageType type)
        {
            if (!DamageTypes.IsHit(type) && !DamageTypes.IsElement(type)) return false;
            string style = StyleOfChoice(type);
            if (Chosen(style) == type) return true;
            if (IsTypeFixed(style)) { LastMessage = TypeStaysText(style); Changed?.Invoke(); return false; }
            TakeType(type);
            LastMessage = style == "magic" ? $"Your spells are {DamageWords.Of(type)} now.{(NeededFor(style, type).Length > 0 ? " " + AmmoWords.NoRunes(type) : "")}" : $"Your arrows and bolts have {DamageWords.Tips(type)} now.";
            Changed?.Invoke();
            return true;
        }

        /// <summary>The same without asking: for loading, and for trying out what a kit could do.</summary>
        internal void TakeType(CombatDamageType type)
        {
            if (DamageTypes.IsElement(type)) Element = type; else if (DamageTypes.IsHit(type)) ArrowPoints = type;
        }

        // ---- Another class ----

        /// <summary>
        /// Another class that hits this enemy harder than the one fighting now, because what it brings is right for it; null when there is none or the
        /// class of now is right already. Only what each class wears counts: weapon, points and element stay as they are.
        /// </summary>
        internal string BetterStyle(CombatEnemyDefinition foe, string now, Func<string, bool> isUsable)
        {
            if (foe == null || WeakBonus(foe, now) > 0) return null;
            string best = null;
            double most = RaidHit(foe, now) / RaidHitSeconds(now);
            foreach (string style in RaidFighter.Styles)
            {
                if (style == now || WeakBonus(foe, style) == 0 || !isUsable(style)) continue;
                double hits = RaidHit(foe, style) / RaidHitSeconds(style);
                if (hits > most) (best, most) = (style, hits);
            }
            return best;
        }

        // ---- Saving: by name, and older saves have none ----

        /// <summary>Told once to everybody who has fought before the update.</summary>
        public const string TypesNote = "New: enemies are weak to kinds of damage now, not to classes. What you use still works. If you like, look at an enemy and take the right type.";

        private void SaveTypes(SaveData data) => (data.arrowPoints, data.element) = (ArrowPoints.ToString(), Element.ToString());
        private void RestoreTypes(SaveData data) => (ArrowPoints, Element) = (SavedType(data.arrowPoints, "ranged"), SavedType(data.element, "magic"));

        /// <summary>A kind from a save for this class. What is missing or unknown is Needle or fire.</summary>
        internal static CombatDamageType SavedType(string saved, string style) =>
            Enum.TryParse(saved, out CombatDamageType type) && DamageTypes.Of(style).Contains(type) ? type : style == "magic" ? FirstElement : FirstPoints;
    }
}
