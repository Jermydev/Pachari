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
    /// Another one that is chosen in a fight waits for the next enemy, like the weapon (<see cref="NextType"/>).
    /// </summary>
    public sealed partial class CombatManager
    {
        public const CombatDamageType FirstPoints = CombatDamageType.Piercing, FirstElement = CombatDamageType.Fire;

        /// <summary>The points on every arrow and bolt.</summary>
        public CombatDamageType ArrowPoints { get; private set; } = FirstPoints;
        /// <summary>The element of all spells, whatever staff or wand is worn.</summary>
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
        public string NeededFor(string style, CombatDamageType type) => style == "magic" ? OldRuneRule || RunesHeld(type) > 0 ? "" : IsOpen(type) ? AmmoWords.Runes(type) : $"Mage level {OpensAt(type)} and {AmmoWords.Runes(type)}" : IsBare(style) ? AmmoWord(style) : "";

        /// <summary>How often this class hits the enemy. What it is weak to and what it resists stands beside it as a fact, so nobody is told that their choice is wrong. While
        /// nothing misses: what the kinds of damage mean. Empty when there is nothing to say.</summary>
        public (string text, bool good) MatchupText(CombatEnemyDefinition enemy, string style)
        {
            var match = MatchOf(enemy, style);
            var type = DamageTypeOf(style);
            if (!enemy.Spot.CanBeMissed)
            {
                string better = BetterType(enemy, style) is { } best ? DamageWords.Better(style, best, enemy.Spot, NeededFor(ValidStyle(style), best)) : "";
                return match != TypeMatch.Right ? (better, false) : (IsBare(style) ? $"{BareText(style)}. That is right for it: {enemy.Spot.Bonus(type)}% more damage." : DamageWords.Right(style, type, enemy.Spot), true);
            }
            return ($"{(IsBare(style) ? BareText(style) + ". " : "")}Your hit chance is {HitChance(enemy, style)}%.", match == TypeMatch.Right);
        }

        /// <summary>Whether what this class has in its hands is right or wrong for the enemy.</summary>
        public TypeMatch MatchOf(CombatEnemyDefinition enemy, string style) => enemy == null ? TypeMatch.Plain : enemy.Spot.MatchOf(DamageTypeOf(style));
        public bool IsRight(CombatEnemyDefinition enemy, string style) => MatchOf(enemy, style) == TypeMatch.Right;

        /// <summary>How much more this class does to the enemy with what it has in its hands, in percent; less than 0 for the wrong kind.</summary>
        public int WeakBonus(CombatEnemyDefinition enemy, string style) => enemy == null ? 0 : enemy.Spot.Bonus(DamageTypeOf(style));

        /// <summary>Of a hundred hits of this class on the enemy so many hit; the others miss. The one place where it is worked out.</summary>
        public int HitChance(CombatEnemyDefinition enemy, string style) => enemy == null ? 100 : enemy.Spot.HitChance(DamageTypeOf(style));

        // The hits of the fight that runs, and of all after it.
        private HitLuck hitLuck;
        private HitLuck HitLuckNow => hitLuck ??= new HitLuck(() => UnityEngine.Random.value);

        /// <summary>The player's hit went past the enemy.</summary>
        public event Action Missed;

        /// <summary>A kind that is better for this enemy than the one the class has now: a right one, and of those one that the player has runes for. A knight only hears of
        /// weapons that are in the game.</summary>
        public CombatDamageType? BetterType(CombatEnemyDefinition enemy, string style)
        {
            var spot = enemy.Spot;
            var kinds = DamageTypes.Of(ValidStyle(style)).Where(t => ValidStyle(style) != "melee" || HasWeaponsOf(t)).ToList();
            int now = WeakBonus(enemy, style);
            return spot.Right.Where(kinds.Contains).Concat(kinds).Where(t => spot.Bonus(t) > now).OrderByDescending(t => spot.MatchOf(t) == TypeMatch.Right)
                .ThenBy(t => NeededFor(ValidStyle(style), t).Length > 0).ThenByDescending(spot.Bonus).Select(t => (CombatDamageType?)t).FirstOrDefault();
        }

        /// <summary>There are weapons of this kind for a knight.</summary>
        public bool HasWeaponsOf(CombatDamageType type) =>
            (weaponKinds ??= new HashSet<CombatDamageType>(database?.GearFor("melee", EquipmentSlot.Tool).Select(i => i.HitType()) ?? Enumerable.Empty<CombatDamageType>())).Contains(type);
        private HashSet<CombatDamageType> weaponKinds;

        /// <summary>"Best here: fire. 3 of 5 are weak to it, 1 resists it." for all enemies of a dungeon, whatever the player wears now. Empty when no kind is right for any of them.</summary>
        public string BestTypeText(DungeonDefinition dungeon, string styleId)
        {
            string style = ValidStyle(styleId);
            var foes = dungeon.Waves.Where(w => w?.Enemy != null).ToList();
            var best = DamageTypes.Of(style).Where(t => style != "melee" || HasWeaponsOf(t)).OrderBy(t => HitsToClear(dungeon, t)).ThenBy(t => NeededFor(style, t).Length > 0).First();
            int right = foes.Count(w => w.Enemy.Spot.MatchOf(best) == TypeMatch.Right);
            int wrong = foes.Count(w => w.Enemy.Spot.MatchOf(best) == TypeMatch.Wrong);
            string many = $"{right} of {foes.Count} {(right == 1 ? "is" : "are")} weak to it{(wrong > 0 ? $", {wrong} {(wrong == 1 ? "resists" : "resist")} it" : "")}.";
            if (right == 0) return "";
            if (style == "ranged" && IsBare(style) && best == CombatDamageType.Piercing) return $"{BareText(style)}. That is best here. {many}";
            string needed = NeededFor(style, best);
            return $"Best here: {(style == "ranged" ? DamageWords.Tips(best) : DamageWords.Of(best))}{(needed.Length > 0 ? $", but you need {needed} for that" : "")}. {many}";
        }

        // How long everybody in there lasts against this kind.
        internal static double HitsToClear(DungeonDefinition dungeon, CombatDamageType type) => dungeon.Waves.Where(w => w?.Enemy != null)
            .Sum(w => w.Count * w.Enemy.MaximumHealth / (1 + w.Enemy.Spot.Bonus(type) / 100.0) / (w.Enemy.Spot.HitChance(type) / 100.0));

        /// <summary>For a mage who is not ready for this dungeon and has chosen a worse element than could be cast: which one to bring, beside the potion. Empty when it is the best one.</summary>
        private string ElementAdvice(DungeonDefinition dungeon, string style)
        {
            if (style != "magic" || !EnemiesDodge.IsOn) return "";
            var best = DamageTypes.Elements.Where(IsOpen).OrderBy(t => HitsToClear(dungeon, t)).ThenBy(t => NeededFor(style, t).Length > 0).First();
            if (HitsToClear(dungeon, best) >= HitsToClear(dungeon, Element) * .95) return "";
            return NeededFor(style, best).Length > 0 ? $" Bring {AmmoWords.Runes(best)} too: {DamageWords.Of(best)} is best in there." : $" Choose {DamageWords.Of(best)} first: it is best in there.";
        }

        /// <summary>
        /// Before a raid, where nothing can be changed any more later, about what this class hits with: "Weak to fire in part 1 of 3. Resists it in part 3." Each class and each kind
        /// has it equally often, so there is no best one, but a group does well with different ones.
        /// </summary>
        public string RightPartsText(RaidBoss boss, string styleId) => WithNext(() => RightParts(boss, styleId));
        private string RightParts(RaidBoss boss, string styleId)
        {
            string style = ValidStyle(styleId);
            if (style == "magic" && IsBare(style)) return $"{BareText(style)}.";
            int parts = boss.IsGiant ? RaidCatalog.GiantParts : boss.Phases;
            var mine = DamageTypeOf(style);
            string In(TypeMatch match, bool isLast)
            {
                var which = Enumerable.Range(0, parts).Where(p => boss.SpotIn(p).MatchOf(mine) == match).Select(p => (p + 1).ToString()).ToList();
                return which.Count == 0 ? "" : which.Count == parts ? "in every part" : $"in {(which.Count == 1 ? "part" : "parts")} {DamageWords.List(which)}{(isLast ? "" : $" of {parts}")}";
            }
            string weak = In(TypeMatch.Right, false), resists = In(TypeMatch.Wrong, weak.Length > 0), kind = DamageWords.Of(mine);
            return (IsBare(style) ? $"{BareText(style)}. " : "") + (weak.Length + resists.Length == 0 ? $"No part is weak to {kind}, and none resists it."
                : $"{(weak.Length > 0 ? $"Weak to {kind} {weak}." : "")} {(resists.Length > 0 ? $"Resists {(weak.Length > 0 ? "it" : kind)} {resists}." : "")}".Trim());
        }

        // ---- Choosing ----

        /// <summary>The class a kind is chosen for: points for a ranger, an element for a mage.</summary>
        private static string StyleOfChoice(CombatDamageType type) => DamageTypes.IsElement(type) ? "magic" : "ranged";
        private CombatDamageType Chosen(string style) => style == "magic" ? Element : ArrowPoints;

        /// <summary>The Mage level from which there are runes of this element: one opens after the other.</summary>
        public int OpensAt(CombatDamageType element) => RunesOf(element).LastOrDefault()?.RequiredSkillLevel ?? 1;
        /// <summary>The mage can cast this element. Arrow points are open to everybody.</summary>
        public bool IsOpen(CombatDamageType type) => !DamageTypes.IsElement(type) || skills.GetLevel("magic") >= OpensAt(type);

        /// <summary>For who chose an element before they opened one after the other: fire, until the level is there.</summary>
        internal void LeaveClosedElement() { if (!IsOpen(Element)) Element = FirstElement; }

        /// <summary>Points and element stay until the enemy is beaten, as the weapon does: another one that is chosen now waits.</summary>
        public bool IsTypeFixed(string style) => style is "ranged" or "magic" && IsInTheFight(style, EquipmentSlot.Tool);

        /// <summary>When another one that is chosen now counts.</summary>
        public string TypeStaysText(string style) => $"Your {(style == "magic" ? "element changes" : "arrow points change")} {ChangesWhen}.";

        /// <summary>Other points or another element, for nothing. In a fight they wait for the next enemy, and choosing the present ones takes that back. False only for an element that is not open yet.</summary>
        public bool ChooseType(CombatDamageType type)
        {
            if (!DamageTypes.IsHit(type) && !DamageTypes.IsElement(type)) return false;
            string style = StyleOfChoice(type);
            if (Chosen(style) == type && NextType(style) == null) return true;
            if (!IsOpen(type)) { LastMessage = AmmoWords.OpensAt(type, OpensAt(type)); Changed?.Invoke(); return false; }
            if (IsTypeFixed(style)) WaitWith(style, type);
            else
            {
                TakeType(type);
                LastMessage = TypeText(style, type);
            }
            Changed?.Invoke();
            return true;
        }

        private string TypeText(string style, CombatDamageType type) => style == "magic" ? $"Your spells are {DamageWords.Of(type)} now.{(NeededFor(style, type).Length > 0 ? " " + AmmoWords.NoRunes(type) : "")}" : $"Your arrows and bolts have {DamageWords.Tips(type)} now.";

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

        /// <summary>Told once to everybody who has fought before enemies began to dodge (<see cref="EnemiesDodge"/>).</summary>
        public const string DodgeNote = "New: every enemy has an element now, and it can dodge. What it is weak to hits more often and harder, what it resists less often and softer. Look at an enemy to see both.";

        /// <summary>Told once to everybody who has fought before the update.</summary>
        public const string TypesNote = "New: enemies are weak to kinds of damage now, not to classes. What you use still works. If you like, look at an enemy and take the right type.";

        private void SaveTypes(SaveData data) => (data.arrowPoints, data.element) = (ArrowPoints.ToString(), Element.ToString());
        private void RestoreTypes(SaveData data)
        {
            (ArrowPoints, Element) = (SavedType(data.arrowPoints, "ranged"), SavedType(data.element, "magic"));
            if (!OldRuneRule) LeaveClosedElement(); // the time away from before the runes still has its element (GameSession.Away)
        }

        /// <summary>A kind from a save for this class. What is missing or unknown is Needle or fire.</summary>
        internal static CombatDamageType SavedType(string saved, string style) =>
            Enum.TryParse(saved, out CombatDamageType type) && DamageTypes.Of(style).Contains(type) ? type : style == "magic" ? FirstElement : FirstPoints;
    }
}
