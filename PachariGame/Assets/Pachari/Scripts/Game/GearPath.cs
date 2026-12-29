using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>What to do for a better piece, from quickest to slowest. Done means there is nothing better to make yet.</summary>
    public enum GearStep { Done, Wear, Make, Materials, Level }

    /// <summary>One of the five pieces that decide a fight, and how to get a better one.</summary>
    public sealed class GearPiece
    {
        public EquipmentSlot Slot { get; internal set; }
        public string Name { get; internal set; }
        public ItemDefinition Worn { get; internal set; }
        /// <summary>The better piece to get next, or null.</summary>
        public ItemDefinition Next { get; internal set; }
        public SkillAction Recipe { get; internal set; }
        public GearStep Step { get; internal set; }
        /// <summary>The first material there is not enough of, when <see cref="Step"/> is Materials.</summary>
        public ItemDefinition Missing { get; internal set; }
        /// <summary>One plain line: what is needed for <see cref="Next"/>.</summary>
        public string Text { get; internal set; } = "";
    }

    /// <summary>
    /// The path to better fighting gear: the weapon first, then the helmet, chest, legs and boots. It only names gear the
    /// player can already wear and a recipe makes, and never skips a step that can be done now for one that asks for training.
    /// </summary>
    public static class GearPath
    {
        private static readonly (EquipmentSlot slot, string name)[] Slots =
        {
            (EquipmentSlot.Tool, "Weapon"), (EquipmentSlot.Helmet, "Helmet"), (EquipmentSlot.Chest, "Chest"),
            (EquipmentSlot.Legs, "Legs"), (EquipmentSlot.Boots, "Boots"),
        };

        public static List<GearPiece> For(GameSession session, SkillDatabase database, string style)
        {
            if (session == null || database == null) return new List<GearPiece>();
            var outfit = BestOutfit(session, database, style);
            return Slots.Concat(HasFreeHand(session, database, style) ? BookSlot : Array.Empty<(EquipmentSlot slot, string name)>())
                .Select(s => Piece(session, database, style, s.slot, s.name, outfit)).ToList();
        }

        private static readonly EquipmentSlot[] ArmourSlots = { EquipmentSlot.Helmet, EquipmentSlot.Chest, EquipmentSlot.Legs, EquipmentSlot.Boots };

        private static ItemDefinition[] WornArmour(GameSession session, SkillDatabase database, string style) =>
            ArmourSlots.Select(s => database.FindItem(session.Equipment.GetItemId(style, s))).ToArray();

        /// <summary>
        /// The four pieces of armour to wear from what is worn and what lies in the bank. They are judged together, because a set
        /// gives its bonus only when all four are on: the best piece for every place, every whole set there is, or no change at all.
        /// </summary>
        private static ItemDefinition[] BestOutfit(GameSession session, SkillDatabase database, string style)
        {
            var worn = WornArmour(session, database, style);
            bool CanWear(ItemDefinition item) => session.Combat.EquipLevel(style, item) >= item.RequiredSkillLevel;
            var owned = ArmourSlots.Select((slot, i) => database.GearFor(style, slot).Where(item => item != worn[i]
                && session.Inventory.Count(item.Id) > 0 && CanWear(item)).ToList()).ToArray();
            if (owned.All(o => o.Count == 0)) return worn;

            var choices = new List<ItemDefinition[]> { owned.Select((o, i) => o.Append(worn[i]).OrderByDescending(Worth).First()).ToArray() };
            foreach (var set in owned[0].Append(worn[0]).Select(h => SmithingArmourSet.ForPiece(h?.Id)).Where(s => s != null))
            {
                var pieces = set.Pieces.Select(database.FindItem).ToArray();
                if (pieces.Select((p, i) => p != null && (p == worn[i] || owned[i].Contains(p))).All(there => there)) choices.Add(pieces);
            }
            var best = worn;
            double most = session.Combat.OutfitWorth(style, worn);
            foreach (var outfit in choices.Where(c => !c.SequenceEqual(worn)))
                if (session.Combat.OutfitWorth(style, outfit) is var worth && worth > most) (best, most) = (outfit, worth);
            return best;
        }

        /// <summary>
        /// For made-up players, who put on the best piece for each place: when the boots of the next set break the one they wear, the whole old set goes back on
        /// while it is worth more, as the advice on the page says.
        /// </summary>
        internal static void KeepWholeSet(GameSession session, SkillDatabase database, string style, IEnumerable<ItemDefinition> made)
        {
            var worn = WornArmour(session, database, style);
            if (worn.Any(p => p == null) || worn.Select(p => p.GearLevel).Distinct().Count() == 1) return;
            int older = worn.Min(p => p.GearLevel);
            var pieces = made.Where(i => i.ArmourStyle == style && i.GearLevel == older).ToList();
            var whole = Array.ConvertAll(ArmourSlots, slot => pieces.Find(i => i.EquipmentSlot == slot));
            if (whole.Any(p => SmithingArmourSet.ForPiece(p?.Id) == null) || session.Combat.OutfitWorth(style, whole) <= session.Combat.OutfitWorth(style, worn)) return;
            for (int i = 0; i < ArmourSlots.Length; i++)
            {
                if (whole[i] == worn[i]) continue;
                session.Equipment.Unequip(style, ArmourSlots[i], session.Inventory);
                session.Inventory.Set(worn[i].Id, 0);
                session.Equipment.Restore(style, ArmourSlots[i], whole[i].Id, database, XpTable.MaxLevel);
            }
        }

        /// <summary>This piece alone, put on now, makes the fighter better: a new helmet can cost more than it gives when it breaks a set.</summary>
        internal static bool Helps(GameSession session, SkillDatabase database, string style, ItemDefinition item) =>
            Worth(item) > Worth(database.FindItem(session.Equipment.GetItemId(style, item.EquipmentSlot))) && session.Combat.BetterSetThan(style, item) == null;

        /// <summary>For a piece of armour that is better than the one worn, but not than the whole set that is worn: it waits for the others. Else null.</summary>
        internal static SmithingArmourSet WaitsBehind(GameSession session, SkillDatabase database, string style, ItemDefinition item) =>
            session.Combat.BetterSetThan(style, item) is { } set && Worth(item) > Worth(database.FindItem(session.Equipment.GetItemId(style, item.EquipmentSlot)))
                && !BestOutfit(session, database, style).Contains(item) ? set : null;

        // A mage with a wand has a hand free for a spell book.
        private static readonly (EquipmentSlot slot, string name)[] BookSlot = { (EquipmentSlot.Book, "Spell book") };
        private static bool HasFreeHand(GameSession session, SkillDatabase database, string style) =>
            style == "magic" && database.FindItem(session.Equipment.GetItemId("magic", EquipmentSlot.Tool)).IsWand();

        /// <summary>The one piece to get next, or null when all five are as good as they can be for now.</summary>
        public static GearPiece Next(IReadOnlyList<GearPiece> pieces)
        {
            // Gear in the bank costs one click. Then what can be made, the weapon before the armour and empty slots before worn ones.
            var now = pieces.Where(p => p.Step is GearStep.Wear or GearStep.Make or GearStep.Materials)
                .OrderBy(p => p.Step == GearStep.Wear ? 0 : 1).ThenBy(p => p.Slot == EquipmentSlot.Tool ? 0 : 1).ThenBy(p => p.Worn == null ? 0 : 1).FirstOrDefault();
            return now ?? pieces.Where(p => p.Step == GearStep.Level).OrderBy(p => p.Recipe.RequiredLevel).FirstOrDefault();
        }

        /// <summary>
        /// The same for somebody whose armour is what fails: only armour. The empty places come first, and among those the piece that is
        /// quickest to get.
        /// </summary>
        public static GearPiece NextArmour(IReadOnlyList<GearPiece> pieces)
        {
            var armour = pieces.Where(p => ItemDefinition.IsBodyArmour(p.Slot)).ToList();
            return armour.FirstOrDefault(p => p.Step == GearStep.Wear) ?? EmptyPlaces(armour).FirstOrDefault()
                ?? Quickest(armour.Where(p => p.Step is GearStep.Make or GearStep.Materials)).FirstOrDefault() ?? Next(armour);
        }

        /// <summary>The places without any armour for which the player can get a piece now, the quickest first.</summary>
        public static List<GearPiece> EmptyPlaces(IEnumerable<GearPiece> pieces) =>
            Quickest(pieces.Where(p => ItemDefinition.IsBodyArmour(p.Slot) && p.Worn == null && p.Step is GearStep.Wear or GearStep.Make or GearStep.Materials)).ToList();

        private static IEnumerable<GearPiece> Quickest(IEnumerable<GearPiece> pieces) =>
            pieces.OrderBy(p => p.Step).ThenBy(p => p.Recipe?.Ingredients.Sum(i => i.quantity) ?? 0);

        private static GearPiece Piece(GameSession session, SkillDatabase database, string style, EquipmentSlot slot, string name, ItemDefinition[] outfit)
        {
            int place = Array.IndexOf(ArmourSlots, slot);
            var piece = new GearPiece { Slot = slot, Name = name, Worn = database.FindItem(session.Equipment.GetItemId(style, slot)) };
            double worn = Worth(piece.Worn);
            var better = database.GearFor(style, slot).Where(i => Worth(i) > worn &&
                (slot != EquipmentSlot.Tool || SuitsTheHands(session, style, piece.Worn, i)) &&
                session.Combat.EquipLevel(style, i) >= i.RequiredSkillLevel).ToList();

            // Sword and mace of a metal are as strong as each other: who fights with a mace is told of the next mace. So with greatsword and maul.
            bool SameKind(ItemDefinition i) => piece.Worn != null && i.IsMace() == piece.Worn.IsMace() && i.IsMaul() == piece.Worn.IsMaul();
            var owned = better.Where(i => session.Inventory.Count(i.Id) > 0).OrderByDescending(Worth).ThenByDescending(SameKind).FirstOrDefault();
            var wear = place < 0 ? owned : outfit[place] != piece.Worn ? outfit[place] : null;
            if (wear != null)
            {
                (piece.Next, piece.Step, piece.Text) = (wear, GearStep.Wear, "It is in your bank. Put it on.");
                return piece;
            }
            // Better on its own, but the set that is worn is worth more: it waits in the bank until the others are there.
            if (owned != null) better.RemoveAll(i => Worth(i) <= Worth(owned));
            int Level(SkillAction recipe) => session.Skills.GetLevel(recipe.Skill.Id);
            // Relics take a hundred copies of a rare drop: those are for collectors, not the next step.
            var recipes = better.Select(i => (item: i, recipe: database.FindSourceAction(i.Id)))
                .Where(r => r.recipe?.Skill != null && r.recipe.Skill.Group == SkillGroup.Crafting && r.recipe.Category != "Relics").ToList();
            var made = recipes.Where(r => r.recipe.IsUnlocked(session.Skills)).OrderByDescending(r => Worth(r.item)).ThenByDescending(r => SameKind(r.item)).FirstOrDefault();
            if (made.item != null)
            {
                (piece.Next, piece.Recipe) = (made.item, made.recipe);
                var lacking = made.recipe.Ingredients.Where(i => i.item != null && session.Inventory.Count(i.item.Id) < i.quantity).ToList();
                piece.Missing = lacking.FirstOrDefault().item;
                var missing = lacking.Select(i => $"{i.quantity:N0} {i.item.DisplayName} (you have {session.Inventory.Count(i.item.Id):N0})").ToList();
                piece.Step = missing.Count == 0 ? GearStep.Make : GearStep.Materials;
                piece.Text = missing.Count == 0 ? $"You can make it now in {made.recipe.Skill.DisplayName}."
                    : $"Made in {made.recipe.Skill.DisplayName} from {string.Join(" and ", missing)}.";
                if (session.Combat.BetterSetThan(style, made.item) is { } set) piece.Text += $" Keep your {set.Name} set on until you have more pieces.";
                return piece;
            }
            // The skill that is nearest to its recipe: a smith is not sent to the carpenter's bench for a spear.
            var trained = recipes.OrderBy(r => r.recipe.RequiredLevel - Level(r.recipe)).ThenByDescending(r => Worth(r.item)).FirstOrDefault();
            if (trained.item == null) return piece;
            (piece.Next, piece.Recipe, piece.Step) = (trained.item, trained.recipe, GearStep.Level);
            piece.Text = $"Needs {trained.recipe.Skill.DisplayName} level {trained.recipe.RequiredLevel}. You are level {Level(trained.recipe)}.";
            return piece;
        }

        // The advice stays with the way a fighter has chosen: staff or wand, sword and shield, greatsword (or maul) or spear. It never names a shield for somebody whose hands are full.
        private static bool SuitsTheHands(GameSession session, string style, ItemDefinition worn, ItemDefinition item) => style switch
        {
            "magic" => item.EquipmentSkillId == "magic" && (worn == null || item.IsWand() == worn.IsWand()),
            "melee" => item.IsHeavy() == worn.IsHeavy() && item.IsSpear() == worn.IsSpear(),
            "defence" => !item.IsShield || !session.Combat.BothHandsTaken("melee"),
            _ => true,
        };

        /// <summary>Damage over time for a weapon (a crossbow or a greatsword is slower and hits harder, a wand is quicker), guard and spell power for armour.</summary>
        internal static double Worth(ItemDefinition item)
        {
            if (item == null) return 0;
            if (item.IsShield) return Shields.WorthOf(item);
            double power = item.CombatPower;
            if (item.IsCrossbow) power *= ItemDefinition.CrossbowDamageMultiplier / ItemDefinition.CrossbowIntervalMultiplier;
            else if (item.IsWand()) power *= MageWeapons.WandDamage / MageWeapons.WandInterval;
            else if (item.IsHeavy()) power *= ClassBalance.GreatswordDamage / ClassBalance.GreatswordInterval;
            return power + item.CombatGuard + (item.IsSpellBook() ? ClassDefence.BarrierOf(item) : 0);
        }
    }

    /// <summary>What a player who keeps falling can do about it, in plain lines.</summary>
    public static class FallAdvice
    {
        /// <summary>One fall is bad luck. From the second on, or when a piece of gear was lost, the advice is shown. The armour is named at once when it was the reason.</summary>
        public const int FromFall = 2;

        /// <param name="isJudged">False while it is not known yet how the potions do in a dungeon: the lines come without that then.</param>
        public static List<string> For(GameSession session, SkillDatabase database, string style, CombatEnemyDefinition enemy, bool isJudged = true)
        {
            var lines = new List<string>();
            // Whoever can be crushed there wears worse armour than somebody whose set is only too old, also when it was a normal blow this time.
            bool crushed = IsArmourFarTooWeak(session), old = IsArmourTooOld(session, isJudged);
            if (session == null || (!crushed && !old && session.Stats.Get(GameStats.Deaths) < FromFall && session.Combat.LastDeathItemId == null)) return lines;
            var path = GearPath.For(session, database, style);
            string first = crushed || old ? ArmourLine(path, old) : "Better gear helps most.";
            if (Gear(path, session, isJudged) is { } piece) lines.Add($"{first} Next: {piece.Next.DisplayName}. {piece.Text}");
            else if (old) lines.Add(first);
            if (crushed) lines.Add("Potions do not help against crushing blows. Better armor does.");
            else if (NoPotions(session)) lines.Add(session.Combat.KeepsOtherPotions ? CombatManager.NoPotionReadyText : "You have no health potions left. The Shop sells them.");
            else if (isJudged && session.Combat.OnlyWeakPotion is { } weak) lines.Add($"Your {weak.DisplayName}s are too weak for that fight.");
            int defence = session.Skills.GetLevel("defence");
            if (enemy != null && enemy.Level > defence) lines.Add($"{enemy.DisplayName} is level {enemy.Level} and your Defense is {defence}. An easier enemy is safer for now.");
            return lines;
        }


        /// <summary>The piece the advice names and its button leads to: armour when that was the reason for the fall, else what helps most.</summary>
        public static GearPiece Gear(IReadOnlyList<GearPiece> path, GameSession session, bool isJudged = true) =>
            IsArmourFarTooWeak(session) || IsArmourTooOld(session, isJudged) ? GearPath.NextArmour(path) ?? GearPath.Next(path) : GearPath.Next(path);

        private static bool IsArmourFarTooWeak(GameSession session) => session != null && (session.Combat.WasCrushed || session.Combat.CanBeCrushedInLastFight);

        private static bool IsArmourTooOld(GameSession session, bool isJudged) => isJudged && session?.Combat.IsLastFightLostByOldArmour == true;

        private static string ArmourLine(IReadOnlyList<GearPiece> path, bool old)
        {
            var empty = GearPath.EmptyPlaces(path);
            string reason = old ? CombatManager.OldArmourText + " " : "";
            if (empty.Count == 0) return reason + (old ? CombatManager.NewSetText : "Better armor helps most.");
            bool only = path.Count(p => ItemDefinition.IsBodyArmour(p.Slot) && p.Worn == null) == 1;
            return $"{reason}Fill your empty armor {(only ? "place" : "places")}: {string.Join(", ", empty.Select(p => p.Name.ToLowerInvariant()))}.";
        }

        /// <summary>There is nothing to drink in a fight: the kind in the slot is used up, and no other may be drunk or is left.</summary>
        public static bool NoPotions(GameSession session) => session != null && session.Combat.NextPotion == null;

        /// <summary>None left, or only a kind that is too weak for the last fight: going back into it would be a sure fall.</summary>
        public static bool NeedsPotions(GameSession session, bool isJudged = true) =>
            session?.Combat.CanBeCrushedInLastFight != true && (NoPotions(session) || isJudged && session?.Combat.OnlyWeakPotion != null);
    }
}
