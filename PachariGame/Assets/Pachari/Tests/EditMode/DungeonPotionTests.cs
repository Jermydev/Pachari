using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>The kind that the button of a dungeon's card puts into the slot: the one the card names, and nothing while there is none.</summary>
    public class DungeonPotionTests
    {
        private static readonly string[] Styles = RaidFighter.Styles;
        private const string Weakest = "tiny_health_potion";
        private SkillDatabase database;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
        }

        internal static List<ItemDefinition> Kinds(SkillDatabase database) => database.HealingItems.Where(i => i.Id.EndsWith("_health_potion")).OrderBy(i => i.HealingAmount).ToList();

        /// <summary>A fighter at the level of the dungeon, in the set before, with this kind in the slot, or none, and only the kinds named in the bank.</summary>
        internal static GameSession Fighter(SkillDatabase database, DungeonDefinition dungeon, string worn, params (string id, long count)[] potions)
        {
            var session = FightClimb.Fighter(database, dungeon.RecommendedLevel, dungeon.RecommendedLevel, 1);
            session.Equipment.Unequip("combat", EquipmentSlot.Potion, session.Inventory);
            foreach (var kind in Kinds(database)) session.Inventory.Set(kind.Id, 0);
            if (worn != null)
            {
                session.Inventory.Set(worn, 1);
                Assert.IsTrue(session.Equipment.TryEquip("combat", EquipmentSlot.Potion, database.FindItem(worn), session.Inventory));
                session.Inventory.Set(worn, 0);
            }
            foreach (var (id, count) in potions) session.Inventory.Set(id, count);
            session.Combat.FillHealth();
            return session;
        }

        /// <summary>Dungeons where this class needs more than the weakest kind, with the weakest that is enough: some low, some high.</summary>
        internal static List<(DungeonDefinition dungeon, ItemDefinition enough)> Hard(SkillDatabase database, string style, int most)
        {
            var found = new List<(DungeonDefinition, ItemDefinition)>();
            foreach (var dungeon in database.Dungeons.OrderBy(d => d.RecommendedLevel).Where((_, i) => i % 3 == 1))
            {
                if (found.Count == most) break;
                var combat = Fighter(database, dungeon, Weakest, (Weakest, 5000)).Combat;
                if (!combat.LacksPotions(dungeon, style) || combat.WhatToBring(dungeon, style).isReady) continue;
                var enough = Kinds(database).FirstOrDefault(p => combat.IsStrongEnough(p, dungeon, style));
                if (enough != null && enough.Id != Weakest) found.Add((dungeon, enough));
            }
            return found;
        }

        // As the page asks: a little with every picture.
        private static ItemDefinition Asked(GameSession session, DungeonDefinition dungeon, string style)
        {
            for (int pictures = 0; pictures < 5000; pictures++)
                if (session.Combat.PotionToPutIn(dungeon, style, out bool known) is var potion && known) return potion;
                else Assert.IsNull(potion, "nothing is offered before it is known");
            Assert.Fail("it is never known");
            return null;
        }

        private static string InSlot(GameSession session) => session.Equipment.GetItemId("combat", EquipmentSlot.Potion);

        [Test] public void TheKindThatTheCardNamesGoesInAndThenThePlayerIsPrepared() => Cases.Run(this);
        private void TheKindThatTheCardNamesGoesInAndThenThePlayerIsPrepared([ValueSource(nameof(Styles))] string style)
        {
            var hard = Hard(database, style, 4);
            Assert.GreaterOrEqual(hard.Count, 3, "too few dungeons to say anything");
            foreach (var (dungeon, enough) in hard)
            {
                string where = $"{dungeon.Id}, {style}";
                var held = Kinds(database).Select(p => (p.Id, 5000L)).ToArray(); // every kind: the weakest that is enough is taken, not the dearest
                var session = Fighter(database, dungeon, Weakest, held);
                var potion = Asked(session, dungeon, style);
                Assert.AreEqual(enough.Id, potion?.Id, where);
                StringAssert.Contains($"Put your {enough.DisplayName}s in the potion slot.", session.Combat.WhatToBring(dungeon, style).text, where);

                Assert.IsTrue(session.Combat.TryEquipItem("combat", EquipmentSlot.Potion, potion), session.Combat.LastMessage);
                Assert.AreEqual(enough.Id, InSlot(session));
                foreach (var kind in Kinds(database)) Assert.AreEqual(5000, session.Inventory.Count(kind.Id), $"{where}: none of the {kind.Id} is lost");
                Assert.IsNull(Asked(session, dungeon, style), where);
                Assert.IsTrue(session.Combat.WhatToBring(dungeon, style).isReady, $"{where}: {session.Combat.WhatToBring(dungeon, style).text}");
            }
        }

        [Test] public void WithoutAKindThatIsEnoughNothingIsOffered() => Cases.Run(this);
        private void WithoutAKindThatIsEnoughNothingIsOffered([ValueSource(nameof(Styles))] string style)
        {
            foreach (var (dungeon, enough) in Hard(database, style, 2))
            {
                var weaker = Kinds(database).Where(p => p.HealingAmount < enough.HealingAmount).Select(p => (p.Id, 5000L)).ToArray();
                foreach (string worn in new[] { Weakest, null })
                {
                    var session = Fighter(database, dungeon, worn, weaker);
                    Assert.IsNull(Asked(session, dungeon, style), $"{dungeon.Id}, {style}, {worn ?? "nothing"} in the slot");
                    Assert.AreEqual(worn, InSlot(session), "looking changes nothing");
                    Assert.IsTrue(session.Combat.LacksPotions(dungeon, style), "so the card leads to the shop");
                }
            }
        }

        [Test]
        public void AnEmptySlotIsFilledToo()
        {
            var (dungeon, enough) = Hard(database, "melee", 1).Single();
            var session = Fighter(database, dungeon, null, (Weakest, 5000), (enough.Id, 5000));
            StringAssert.Contains("your potion slot is empty", session.Combat.WhatToBring(dungeon, "melee").text);
            Assert.AreEqual(enough.Id, Asked(session, dungeon, "melee")?.Id);
        }

        [Test]
        public void WhatIsLockedIsOnlyOfferedWhenNothingElseIsEnough()
        {
            var (dungeon, enough) = Hard(database, "melee", 1).Single();
            var stronger = Kinds(database).First(p => p.HealingAmount > enough.HealingAmount);
            var session = Fighter(database, dungeon, Weakest, (Weakest, 5000), (enough.Id, 5000), (stronger.Id, 5000));
            session.Inventory.Marks.SetLocked(enough.Id, true);
            Assert.AreEqual(stronger.Id, Asked(session, dungeon, "melee")?.Id);
            StringAssert.Contains($"Put your {stronger.DisplayName}s in", session.Combat.WhatToBring(dungeon, "melee").text, "the card names the same");
            session.Inventory.Set(stronger.Id, 0);
            Assert.AreEqual(enough.Id, Asked(session, dungeon, "melee")?.Id);
            StringAssert.Contains($"Put your {enough.DisplayName}s in", session.Combat.WhatToBring(dungeon, "melee").text);
        }

        [Test]
        public void ASlotThatIsFineStaysAsItIs()
        {
            var (dungeon, enough) = Hard(database, "melee", 1).Single();
            var stronger = Kinds(database).First(p => p.HealingAmount > enough.HealingAmount);
            Assert.IsNull(Asked(Fighter(database, dungeon, enough.Id, (enough.Id, 5000), (stronger.Id, 5000)), dungeon, "melee"));
            Assert.IsNull(Asked(Fighter(database, dungeon, enough.Id, (enough.Id, 1), (stronger.Id, 5000)), dungeon, "melee"), "too few of a kind that is enough: more of them, not others");
            Assert.IsNull(Fighter(database, dungeon, Weakest).Combat.PotionToPutIn(null, "melee", out bool known));
            Assert.IsTrue(known);
        }

        /// <summary>In armour that is too old a far stronger potion would do too. But for whoever can neither brew nor buy that one yet, a new set is the shorter way: with it the potion in the slot is enough.</summary>
        [Test] public void WhoseArmourIsTooOldIsSentToANewSetAndNotToAPotionOutOfReach() => Cases.Run(this);
        private void WhoseArmourIsTooOldIsSentToANewSetAndNotToAPotionOutOfReach([ValueSource(nameof(Styles))] string style)
        {
            const string small = "small_health_potion", large = "large_health_potion";
            var dungeon = database.Dungeons.Single(d => d.Id == "ashen_sanctum");
            GameSession Player(int alchemy, int olderArmour, int crafts = 24)
            {
                var session = FightClimb.Fighter(database, dungeon.RecommendedLevel, 24, olderArmour);
                foreach (string craft in new[] { "smithing", "leatherworking", "weaving" }) session.Skills.SetXp(craft, XpTable.XpForLevel(crafts));
                foreach (string id in session.Inventory.Slots.Where(id => database.FindItem(id) is { } item && ItemDefinition.IsBodyArmour(item.EquipmentSlot)).ToList()) session.Inventory.Set(id, 0); // the newer set does not lie in the bank
                session.Equipment.Unequip("combat", EquipmentSlot.Potion, session.Inventory);
                foreach (var kind in Kinds(database)) session.Inventory.Set(kind.Id, 0);
                session.Inventory.Set(small, 5000);
                Assert.IsTrue(session.Equipment.TryEquip("combat", EquipmentSlot.Potion, database.FindItem(small), session.Inventory));
                session.Skills.SetXp("alchemy", XpTable.XpForLevel(alchemy));
                session.Combat.FillHealth();
                return session;
            }
            string Card(GameSession session) => session.Combat.WhatToBring(dungeon, style).text;

            int brews = PotionPlaces.BrewLevel(database, database.FindItem(large));
            string text = Card(Player(brews - 1, 2));
            StringAssert.Contains($"{CombatManager.OldArmourText} {CombatManager.NewSetText}", text);
            StringAssert.DoesNotContain("strong enough", text);
            StringAssert.Contains("Large Health Potions are strong enough", Card(Player(brews, 2)), "they can brew them");
            StringAssert.Contains("Large Health Potions are strong enough", Card(Player(brews - 1, 2, 1)), "they can make no better armour");
            Assert.IsTrue(Player(brews - 1, 0).Combat.WhatToBring(dungeon, style).isReady, "the way that the card names is one");
        }

        /// <summary>A game saved before there was the button: it works there as in a new one, and the next save keeps what was put in.</summary>
        [Test]
        public void AnOldSaveOffersTheSameAndKeepsIt()
        {
            var (dungeon, enough) = Hard(database, "melee", 1).Single();
            var before = Fighter(database, dungeon, Weakest, (Weakest, 4000), (enough.Id, 3000));
            GameSession Load(SaveData data) => GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data)), database).WithoutPetLuck();

            var old = before.ToSaveData(DateTime.UtcNow);
            old.version = 34;
            var session = Load(old);
            Assert.AreEqual(Weakest, InSlot(session));
            var potion = Asked(session, dungeon, "melee");
            Assert.AreEqual(enough.Id, potion?.Id);
            Assert.IsTrue(session.Combat.TryEquipItem("combat", EquipmentSlot.Potion, potion), session.Combat.LastMessage);

            var again = Load(session.ToSaveData(DateTime.UtcNow));
            Assert.AreEqual(enough.Id, InSlot(again));
            Assert.AreEqual((4000L, 3000L), (again.Inventory.Count(Weakest), again.Inventory.Count(enough.Id)));
            foreach (var worn in session.Equipment.All) Assert.AreEqual(worn.itemId, again.Equipment.GetItemId(worn.skillId, worn.slot), $"{worn.skillId} {worn.slot}");
            Assert.IsNull(Asked(again, dungeon, "melee"));
        }
    }
}
