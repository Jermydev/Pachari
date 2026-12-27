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

        /// <summary>What this class hits with now. Without arrows a bow pierces.</summary>
        public CombatDamageType DamageTypeOf(string style) => ValidStyle(style) switch
        {
            "magic" => Element,
            "ranged" => UsesPoints ? ArrowPoints : CombatDamageType.Piercing,
            _ => EquippedBlade.HitType(),
        };

        /// <summary>There is an arrow or a bolt for the weapon in hand. Without one the chosen points do nothing, and no sentence may praise them.</summary>
        public bool UsesPoints => AmmoFor("ranged") != null;

        private bool HoldsCrossbow => WornNow("ranged", EquipmentSlot.Tool)?.IsCrossbow == true;
        /// <summary>"arrows", or "bolts" with a crossbow in hand.</summary>
        public string AmmoWord => HoldsCrossbow ? "bolts" : "arrows";
        /// <summary>"Without arrows your bow pierces", for a sentence.</summary>
        public string BareBow => $"Without {AmmoWord} your {(HoldsCrossbow ? "crossbow" : "bow")} pierces";
        private bool IsBare(string style) => ValidStyle(style) == "ranged" && !UsesPoints;

        /// <summary>What the kinds of damage mean for this class: the right one, or that a better one is there and nothing is lost without it. Empty when there is nothing to say.</summary>
        public (string text, bool good) MatchupText(CombatEnemyDefinition enemy, string style)
        {
            var match = MatchOf(enemy, style);
            string mine = match == TypeMatch.Plain ? "" : IsBare(style) ? $"{BareBow}. {DamageWords.Matched("That is", match)}" : DamageWords.Matched(DamageWords.Mine(style, DamageTypeOf(style)), match);
            string better = BetterType(enemy, style) is { } type ? DamageWords.Better(style, type, enemy.Spot.MatchOf(type), IsBare(style) ? AmmoWord : "") : "";
            return ($"{mine} {better}".Trim(), match == TypeMatch.Right);
        }

        /// <summary>Whether what this class has in its hands is right or wrong for the enemy.</summary>
        public TypeMatch MatchOf(CombatEnemyDefinition enemy, string style) => enemy == null ? TypeMatch.Plain : enemy.Spot.MatchOf(DamageTypeOf(style));
        public bool IsRight(CombatEnemyDefinition enemy, string style) => MatchOf(enemy, style) == TypeMatch.Right;

        /// <summary>Of a hundred hits of this class on the enemy so many hit; the others miss. The one place where it is worked out.</summary>
        public int HitChance(CombatEnemyDefinition enemy, string style) => enemy == null ? 100 : enemy.Spot.HitChance(DamageTypeOf(style));

        // The hits of the fight that runs. The worst luck there is misses as soon as it can.
        private HitLuck hitLuck;
        private HitLuck HitLuckNow => hitLuck ??= new HitLuck(unlucky ? () => 0 : () => UnityEngine.Random.value);

        /// <summary>The player's hit went past the enemy.</summary>
        public event Action Missed;

        /// <summary>The best kind for this enemy that the class can have, when it is better than the one it has now. A knight only hears of weapons that are in the game.</summary>
        public CombatDamageType? BetterType(CombatEnemyDefinition enemy, string style)
        {
            var kinds = DamageTypes.Of(ValidStyle(style)).Where(t => ValidStyle(style) != "melee" || HasWeaponsOf(t)).OrderByDescending(enemy.Spot.MatchOf).ToList();
            return kinds.Count > 0 && enemy.Spot.MatchOf(kinds[0]) > MatchOf(enemy, style) ? kinds[0] : null;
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
                .OrderBy(t => foes.Sum(w => w.Count * w.Enemy.MaximumHealth / (double)w.Enemy.Spot.HitChance(t) / DamageTypes.DamageFactor(w.Enemy.Spot.MatchOf(t)))).First();
            int right = foes.Count(w => w.Enemy.Spot.MatchOf(best) == TypeMatch.Right);
            string many = $"Right for {right} of {foes.Count}.";
            return right == 0 ? "" : style != "ranged" ? $"Best here: {DamageWords.Of(best)}. {many}"
                : UsesPoints ? $"Best here: {DamageWords.Tips(best)}. {many}"
                : best == CombatDamageType.Piercing ? $"{BareBow}. That is best here. {many}" : $"Best here: {DamageWords.Tips(best)}, but you need {AmmoWord} for that. {many}";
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
            var right = Enumerable.Range(0, parts).Where(p => boss.SpotIn(p).MatchOf(mine) == TypeMatch.Right).Select(p => (p + 1).ToString()).ToList();
            string what = IsBare(style) ? $"{BareBow}. That is" : style == "ranged" ? $"Your {DamageWords.Tips(mine)} are" : style == "magic" ? $"Your {DamageWords.Of(mine)} is" : "Your weapon is";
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
            LastMessage = style == "magic" ? $"Your spells are {DamageWords.Of(type)} now." : $"Your arrows and bolts have {DamageWords.Tips(type)} now.";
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
            if (foe == null) return null;
            var match = MatchOf(foe, now);
            string best = null;
            double most = RaidHitOnAverage(foe, now) / RaidHitSeconds(now);
            foreach (string style in RaidFighter.Styles)
            {
                if (style == now || MatchOf(foe, style) <= match || !isUsable(style)) continue;
                double hits = RaidHitOnAverage(foe, style) / RaidHitSeconds(style);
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
