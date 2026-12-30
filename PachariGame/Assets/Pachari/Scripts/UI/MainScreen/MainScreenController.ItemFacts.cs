using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEngine;

namespace Pachari.UI
{
    /// <summary>One line about an item: "Combat power  +12".</summary>
    internal struct ItemFact
    {
        public string Name, Value;
        /// <summary>For something that can come out of a chest: its picture.</summary>
        public Texture2D Icon;
        /// <summary>Has the whole width for itself.</summary>
        public bool Full;
        /// <summary>A sentence about what special gear does.</summary>
        public bool Perk;
        /// <summary>A bonus that is not reached yet.</summary>
        public bool Off;
        /// <summary>For a chest: one of the things in it, with its chance.</summary>
        public bool Inside;
        /// <summary>What wearing it would change: "+3", "same". Null where there is nothing to compare.</summary>
        public string Change;
        /// <summary>1 when that is better than what is worn, -1 when it is worse.</summary>
        public int Better;
    }

    /// <summary>
    /// Everything the game knows about an item, as lines of a name and a value. The hover card and the item window both take
    /// their lines from here, so they never say different things.
    /// </summary>
    public partial class MainScreenController
    {
        /// <summary>What the item does and asks for.</summary>
        /// <param name="against">What is worn in its place now, for the item window: every number says how it differs. Null compares with an empty slot.</param>
        private List<ItemFact> FactsOf(ItemDefinition item, bool compare = false, ItemDefinition against = null)
        {
            var facts = new List<ItemFact>();
            void Say(string name, string value) => facts.Add(new ItemFact { Name = name, Value = value });
            void SayFull(string name, string value) => facts.Add(new ItemFact { Name = name, Value = value, Full = true });
            // A number of gear. Compared, it also shows when only the worn piece has it: that is what would be lost.
            void Number(string name, Func<ItemDefinition, int> of, string unit = "", string sign = "+")
            {
                int now = of(item), before = compare && against != null ? of(against) : 0;
                if (now <= 0 && before <= 0) return;
                int more = now - before;
                facts.Add(new ItemFact
                {
                    Name = name, Value = $"{(now > 0 ? sign : "")}{now}{unit}", Better = compare ? Math.Sign(more) : 0,
                    Change = !compare ? null : more == 0 ? "same" : $"{(more > 0 ? "+" : "−")}{Math.Abs(more)}{unit}",
                });
            }

            bool asksLevel = item.IsEquipment && item.RequiredSkillLevel > (item.GearRarity != GearRarity.None ? 1 : 0);
            if ((item.ArmourStyle != null || item.IsShield) && !(asksLevel && item.WearStyle != null)) Say("Class", ItemDefinition.ClassName(item.ArmourStyle ?? "melee"));
            string wears = item.WearStyle != null ? item.WearStyleName : database?.Get(item.EquipmentSkillId)?.DisplayName;
            if (asksLevel && !phoneLayout) Say("Requires", wears != null ? $"{wears} level {item.RequiredSkillLevel}" : $"level {item.RequiredSkillLevel}");
            else if (asksLevel)
                Say(item.WearStyle != null ? $"Needs {item.WearStyleName} level" : database?.Get(item.EquipmentSkillId) is { } wearer ? $"Needs {wearer.DisplayName} level" : "Level", item.RequiredSkillLevel.ToString());
            Number(item.IsForAnySkill ? "XP at work" : "XP", i => i.SkillXpBonusPercent, "%");
            Number(item.EquipmentSkillId == "alchemy" ? "Own brewing faster by" : "Faster by", i => i.ActionSpeedBonusPercent, "%", "");
            Number("More items", GearPerks.YieldShown, "%");
            Number("Tool tier", i => i.ToolTier, sign: "");
            if (item.BiteSeconds > 0) Say("Bite every", $"{item.BiteSeconds:0.#}s");
            if (item.IsBait) Say("Bait", item.BaitEffectText);
            Number(item.IsRune ? AmmoWords.RuneDamage : "Ammo damage", i => i.IsAmmo ? i.AmmoDamagePercent : 0, "%");
            Number("Combat power", i => i.CombatPower);
            if (item.IsKnightsWeapon()) Say("Type of damage", DamageWords.Name(item.HitType()));
            else if (item.IsRune) Say("Type of damage", DamageWords.Name(item.RuneElement));
            else if (item.IsAmmo || item.EquipmentSkillId == "ranged" && item.EquipmentSlot == EquipmentSlot.Tool) Say("Type of damage", "The points you choose");
            else if (item.IsStaff() || item.IsWand()) Say("Type of damage", "The element you choose");
            // The same line for everything that decides the kind of a hit.
            if (EnemiesDodge.IsOn && facts.Count > 0 && facts[facts.Count - 1].Name == "Type of damage")
                SayFull($"Right type: {DamageTypes.HitPoints}% more hits, {DamageTypes.DamagePercent}% more damage. Wrong type: {DamageTypes.HitPoints}% fewer hits, {DamageTypes.DamagePercent}% less damage.", "");
            if (item.IsCrossbow)
            {
                Say("Damage per shot", $"+{(ItemDefinition.CrossbowDamageMultiplier - 1f) * 100f:0}%");
                Say("Time between shots", $"+{(ItemDefinition.CrossbowIntervalMultiplier - 1f) * 100f:0}%");
            }
            if (item.IsHeavy())
            {
                Say("Damage per blow", $"+{(ClassBalance.GreatswordDamage - 1f) * 100f:0}%");
                Say("Time between blows", $"+{(ClassBalance.GreatswordInterval - 1f) * 100f:0}%");
            }
            if (item.IsTwoHanded()) Say("Hands", "Both");
            if (item.IsWand())
            {
                Say("Damage per spell", $"−{(1f - MageWeapons.WandDamage) * 100f:0}%");
                Say("Time between spells", $"−{(1f - MageWeapons.WandInterval) * 100f:0}%");
            }
            if (item.IsStaff() || item.IsWand()) Say("Runes for each spell", MageWeapons.RunesFor(item).ToString());
            if (item.AutoPotionThresholdBonus > 0) Say("You drink sooner", $"at {item.AutoPotionThresholdBonus}% more health");
            Number("Defense", i => i.CombatGuard);
            Number("Chance to block a hit", ClassDefence.BlockOf, "%");
            Number("Chance to dodge a hit", ClassDefence.EvasionOf, "%");
            Number("Magic barrier", ClassDefence.BarrierOf, "% of health");
            if (item.IsEquipment && ItemDefinition.IsRingSlot(item.EquipmentSlot)) SayFull("You can wear this ring only once.", "");
            AddGearFacts(facts, item);
            var armourSet = SmithingArmourSet.ForPiece(item.Id);
            if (armourSet != null)
            {
                int worn = armourSet.CountWorn(equipment);
                Say($"{armourSet.Name} set", $"{worn}/4 equipped");
                Say(worn == 4 ? "Active bonus" : "Full set bonus", armourSet.Effect);
            }
            if (item.HealingAmount > 0) Say("Healing", $"{item.HealingAmount} HP");
            if (item.HasSkillBuff)
            {
                string parts = item.SkillBuffXpPercent > 0 ? $"+{item.SkillBuffXpPercent}% XP" : "";
                if (item.SkillBuffActionSpeedPercent > 0)
                    parts += (parts.Length > 0 ? " · " : "") + $"{item.SkillBuffActionSpeedPercent}% faster";
                Say($"{SkillNameOf(item.SkillBuffSkillId)} bonus", $"{parts} · {GameSession.MealMinutesText(item)}");
            }
            AddChestFacts(facts, item);
            return facts;

            void AddChestFacts(List<ItemFact> to, ItemDefinition chest)
            {
                void Drop(ItemDefinition what, int least, int most, string chance) => to.Add(new ItemFact
                    { Name = $"{what.DisplayName}  {(least == most ? $"×{least}" : $"×{least}–{most}")}", Value = chance, Icon = what.Icon, Inside = true });
                if (database?.DungeonForChest(chest.Id) is { } dungeon)
                {
                    Say("From", dungeon.DisplayName);
                    SayFull("Open in bank", "One reward");
                    foreach (var drop in dungeon.ChestDrops) Drop(drop.Item, drop.MinimumQuantity, drop.MaximumQuantity, $"{drop.ChancePercent}%");
                    AddGearChances(to, GearFinds.WithLater(GearFinds.ChestOf(dungeon, currentSession?.FightLevel ?? 1), GearFinds.AnyWork, database, fight: true), null);
                }
                else if (chest.IsChest)
                {
                    SayFull("Open in bank", chest.ChestRolls > 1 ? $"{chest.ChestRolls} finds, each rolled" : "One find");
                    foreach (var drop in chest.ChestLoot.Where(d => d.item != null).OrderByDescending(d => d.chancePercent))
                        Drop(drop.item, drop.minimum, drop.maximum, $"{drop.chancePercent:0.#}%");
                    if (GearFinds.WorkFindOf(chest.Id) is { } workFind) AddGearChances(to, GearFinds.OpeningNow(workFind.SkillId, database), workFind);
                }
            }
        }

        private string SkillNameOf(string skillId) => database?.Get(skillId)?.DisplayName ?? skillId;

        /// <summary>Whom a piece of gear is for: "the Knight", "Mining".</summary>
        private string WearerOf(string skillId) => (CombatManager.IsStyle(skillId) ? "the " : "") + SkillNameOf(skillId);

        // What special gear does, and how far its set is.
        private void AddGearFacts(List<ItemFact> facts, ItemDefinition item)
        {
            foreach (var part in item.GearPerks)
                facts.Add(new ItemFact { Name = GearPerks.Sentence(part.perk, part.amount, item.EquipmentSkillId), Value = "", Full = true, Perk = true });
            if (SkillSets.Of(item) is not { } set) return;
            int worn = set.CountWorn(equipment, database);
            facts.Add(new ItemFact { Name = $"{set.Name} set", Value = set.Progress(worn), Full = true });
            foreach (var (pieces, bonus) in set.Steps)
                facts.Add(new ItemFact { Name = $"With {pieces} pieces: {SkillSet.BonusText(bonus, set.SkillId)}", Value = worn >= pieces ? "Active" : "", Full = true, Off = worn < pieces });
        }

        /// <summary>The chances of gear in a chest, geode or hollow log, under its other finds.</summary>
        private static void AddGearChances(List<ItemFact> facts, GearOdds odds, GearFinds.WorkFind find)
        {
            if (find != null) facts.Add(new ItemFact { Name = "Gold", Value = $"{find.LeastGold:N0}–{find.MostGold:N0}", Inside = true });
            foreach (var rarity in new[] { GearRarity.Uncommon, GearRarity.Rare, GearRarity.Legendary })
                if (odds.Of(rarity) > 0) facts.Add(new ItemFact { Name = $"{GearPerks.RarityName(rarity)} gear", Value = $"{odds.Of(rarity):0.##}%", Inside = true });
        }

        /// <summary>The gold the bank pays for this many now, with the Market: every price the player reads is the one they get.</summary>
        private long SellsFor(ItemDefinition item, long count = 1) => currentSession != null ? currentSession.SellPrice(count, item) : item.ValueOf(count);

        /// <summary>How many there are, what they are worth and how one is made: the second part of the item window. Nothing that is unknown or empty.</summary>
        private List<ItemFact> MoreFactsOf(ItemDefinition item)
        {
            var facts = new List<ItemFact>();
            void Say(string name, string value) { if (!string.IsNullOrWhiteSpace(value)) facts.Add(new ItemFact { Name = name, Value = value }); }
            long have = currentSession.Inventory.Count(item.Id);
            Say("In your bank", $"{have:N0}{(equipment != null && item.IsEquipment && !item.IsAmmo && !item.IsBait && equipment.Wears(item.Id) ? ", and you wear one" : "")}");
            if (item.BaseValue > 0) Say("Worth", $"{SellsFor(item, item.PricedBy):N0} gold{(item.PricedBy > 1 || have > 1 ? $" {item.PricedWords}" : "")}");
            if (item.BaseValue > 0 && have > 1) Say($"All {have:N0} sell for", $"{SellsFor(item, have):N0} gold");
            if (database.FindSourceAction(item.Id) is { } work && work.Item == item && work.Skill != null && !work.CatchesFromTool && (!work.IsSecret || currentSession.Secrets.Knows(work.Id)))
            {
                Say(work.Skill.Group == SkillGroup.Crafting ? "Made with" : "Gathered with", $"{work.Skill.DisplayName} level {work.RequiredLevel}");
                Say(work.Quantity > 1 ? $"Making {work.Quantity} takes" : "One takes", ActionTime(runner.DurationFor(work)));
                Say("Gives", $"{runner.ExperienceFor(work):N0} {work.Skill.DisplayName} XP");
            }
            foreach (var skill in database.Skills)
                if (skill?.Crops.FirstOrDefault(c => c != null && (c.SeedItem == item || c.ProduceItem == item)) is { } crop)
                {
                    Say(crop.SeedItem == item ? "Plant it with" : "Grown with", $"{skill.DisplayName} level {crop.RequiredLevel}");
                    Say("Grows in", GrowthText(crop));
                    Say("A harvest gives", crop.SeedItem == item && crop.ProduceItem != null ? $"{crop.HarvestQuantity} {crop.ProduceItem.DisplayName}, {crop.Xp:N0} XP" : $"{crop.Xp:N0} {skill.DisplayName} XP");
                    break;
                }
            return facts;
        }

        // "Helmet for fights", "Food", "Seed". Empty for what has no name of its own kind.
        private string KindOf(ItemDefinition item)
        {
            if (item.IsBait) return "Bait";
            if (item.IsAmmo) return item.IsRune ? "Runes for spells" : item.IsBoltAmmo ? "Bolts for crossbows" : "Arrows for bows";
            if (item.IsFishingRod) return "Fishing rod";
            if (item.IsShield) return "Shield";
            if (item.IsForAnySkill) return $"{WornAs(item)} for any skill";
            if (item.IsEquipment) return $"{WornAs(item)} for {((item.WearStyle ?? item.EquipmentSkillId) is var owner && owner is "combat" or "defence" ? "fights" : WearerOf(owner))}";
            if (item.IsChest || database.DungeonForChest(item.Id) != null) return "Can be opened";
            if (BrewCatalog.Of(item.Id) != null) return "Drink";
            if (item.HealingAmount > 0) return item.Id.Contains("potion") ? "Potion" : "Food";
            if (item.HasSkillBuff) return "Food";
            if (database.Skills.Any(s => s != null && s.Crops.Any(c => c?.SeedItem == item))) return "Seed";
            return database.Skills.Any(s => s != null && s.Actions.Any(a => a != null && a.Ingredients.Any(i => i.Accepts(item)))) ? "Material" : "";
        }

        /// <summary>What the player wears where this item would go. "known" is false when there is no one place to compare with.</summary>
        private ItemDefinition WornInsteadOf(ItemDefinition item, out bool known)
        {
            known = false;
            if (equipment == null || !item.IsEquipment || item.EquipmentSlot == EquipmentSlot.Potion || item.IsBait || item.IsRune) return null; // runes stay in the bank
            string page = selected?.Id;
            string owner = item.IsForAnySkill ? page != null && !IsCombatSkill(page) ? page : null
                : item.IsFighterGear ? page is "melee" or "ranged" or "magic" ? page : currentSession.CampStyle
                : item.ArmourStyle ?? item.EquipmentSkillId;
            if (owner == null) return null; // a ring for any skill, and no skill is open
            known = true;
            var there = database.FindItem(equipment.GetItemId(owner, item.EquipmentSlot));
            if (!ItemDefinition.IsRingSlot(item.EquipmentSlot)) return there;
            // Two rings are worn: this one if it is among them, else the one that would make way, which is an empty place or the lesser ring.
            ItemDefinition one = database.FindItem(equipment.GetItemId(owner, EquipmentSlot.Ring1)), two = database.FindItem(equipment.GetItemId(owner, EquipmentSlot.Ring2));
            return one == item || two == item ? item : one == null || two == null ? null : SkillGear.Worth(one) <= SkillGear.Worth(two) ? one : two;
        }
    }
}
