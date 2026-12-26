using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>The pointers to the next thing worth doing: gear, the level a quest waits for, and uses for gold.</summary>
    public class NextStepsTests
    {
        private SkillDatabase database;
        private GameSession session;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
            session = GameSession.CreateNew(0, "Next", DateTime.UtcNow, database);
        }

        private void Level(string skill, int level) => session.Skills.SetXp(skill, XpTable.XpForLevel(level));
        private GearPiece Next(string style = "melee") => GearPath.Next(GearPath.For(session, database, style));

        private void Wear(string id, EquipmentSlot slot, string style = "melee")
        {
            session.Inventory.Add(id, 1);
            Assert.IsTrue(session.Combat.TryEquipItem(style, slot, database.FindItem(id)), id);
        }

        // ---- Gear ----

        [Test]
        public void TheWeaponComesFirstThenTheFourPiecesOfArmourAndThenTheNextLevel()
        {
            Level("melee", 14); Level("defence", 14); Level("smithing", 11);
            session.Inventory.Add("copper_bar", 100);
            var order = new List<string>();
            while (Next() is { Step: GearStep.Make } piece && order.Count < 20)
            {
                order.Add(piece.Next.Id);
                Wear(piece.Next.Id, piece.Slot);
            }
            CollectionAssert.AreEqual(new[] { "copper_sword", "copper_helmet", "copper_chestplate", "copper_leggings", "copper_boots" }, order);
            Assert.IsNull(Next(), "nothing better can be worn at level 14");

            Level("defence", 20); Level("melee", 20);
            Assert.AreEqual(("iron_boots", GearStep.Level), (Next().Next.Id, Next().Step), "the first iron piece a smith learns");
            Assert.AreEqual("Needs Smithing level 18. You are level 11.", Next().Text);
        }

        [Test]
        public void GearLostInAFallIsPutBackOnFromTheBankFirst()
        {
            Level("melee", 27); Level("defence", 24); Level("smithing", 8);
            session.Inventory.Add("copper_helmet", 3);
            session.Inventory.Add("copper_bar", 2);
            Assert.AreEqual(("copper_helmet", GearStep.Wear), (Next().Next.Id, Next().Step));
            Wear("copper_helmet", EquipmentSlot.Helmet);
            Assert.AreEqual(("copper_sword", GearStep.Materials), (Next().Next.Id, Next().Step));
            Assert.AreEqual("Made in Smithing from 5 Copper Bar (you have 2).", Next().Text);
            Assert.AreEqual("copper_bar", Next().Missing.Id);
            Assert.AreEqual("smithing", ItemPlaces.Find(session, database, "copper_bar").Link.Extra);
        }

        [Test] public void EveryStyleHasAPathFromLevelOneToTheLastPieces() => Cases.Run(this);
        private void EveryStyleHasAPathFromLevelOneToTheLastPieces([Values("melee", "ranged", "magic")] string style)
        {
            int crafts = 0;
            foreach (int level in new[] { 1, 10, 20, 30, 40, 50, 60, 70, 80, 90, 99 })
            {
                foreach (string skill in new[] { style, "defence", "smithing", "woodworking", "leatherworking", "weaving" }) Level(skill, level);
                for (int guard = 0; Next(style) is { } piece && piece.Step != GearStep.Level; guard++)
                {
                    Assert.Less(guard, 16, $"{style} {level}: always getting better, never round and round");
                    Assert.IsFalse(piece.Next.Id.StartsWith("elite_"), piece.Next.Id);
                    // A new piece is made and lies in the bank. It goes on when the game says so: not while it only breaks a set.
                    if (piece.Step == GearStep.Wear) { Assert.Greater(BetterGear.Wear(session, BetterGear.For(session, database, database.Get(style))), 0); continue; }
                    Assert.AreEqual(SkillGroup.Crafting, piece.Recipe.Skill.Group);
                    session.Inventory.Add(piece.Next.Id, 1);
                    crafts++;
                }
            }
            Assert.That(crafts, Is.InRange(35, 60), "about five pieces in each of the eleven tiers");
            Assert.IsNull(Next(style), "at 99 everything is on");
        }

        [Test]
        public void AdviceComesWithTheSecondFallAndNamesGearPotionsAndAnEnemyThatIsTooStrong()
        {
            Level("melee", 22); Level("defence", 10); Level("smithing", 9);
            var troll = database.CombatAreas.SelectMany(a => a.Enemies).First(e => e.Id == "cave_troll");
            session.Stats.Add(GameStats.Deaths, 1);
            Assert.IsEmpty(FallAdvice.For(session, database, "melee", troll), "one fall is bad luck");
            session.Stats.Add(GameStats.Deaths, 1);
            session.Inventory.TryRemove(GameSession.StarterPotionId, session.Inventory.Count(GameSession.StarterPotionId));
            var lines = FallAdvice.For(session, database, "melee", troll);
            Assert.AreEqual(3, lines.Count, string.Join("\n", lines));
            StringAssert.StartsWith("Better gear helps most. Next: Copper Sword.", lines[0]);
            Assert.AreEqual("You have no health potions left. The Shop sells them.", lines[1]);
            StringAssert.Contains("is level 22 and your Defense is 10", lines[2]);
        }

        // ---- The next quest ----

        [Test]
        public void TheStorySaysWhichLevelItWaitsFor()
        {
            var quests = session.Quests;
            Assert.IsNull(quests.WaitingForLevel, "the first quest is open");
            quests.Restore(quests.Definitions.Where(q => q.ActNumber == 1 && q.Step <= 5).Select(q => new Pachari.Save.QuestProgressEntry { id = q.Id, accepted = true, claimed = true, progress = q.Goal }));
            Assert.AreEqual("quest.farming.first-harvest", quests.Current.Id, "the field comes before the supper");
            Assert.IsNull(quests.WaitingForLevel, "and it needs no level");
            quests.Restore(quests.Definitions.Where(q => q.ActNumber == 1 && q.Step <= 6).Select(q => new Pachari.Save.QuestProgressEntry { id = q.Id, accepted = true, claimed = true, progress = q.Goal }));
            Assert.AreEqual("quest.cooking.first-supper", quests.WaitingForLevel?.Id);
            Assert.AreEqual(("cooking", 5), quests.WaitingFor(quests.WaitingForLevel));
            Assert.IsNull(quests.WaitingFor(quests.Definitions.Single(q => q.Id == "quest.smithing.first-shift")), "that one waits for a quest first");
            Level("cooking", 5);
            Assert.IsNull(quests.WaitingForLevel);
        }

        [Test]
        public void AnyFightingStylePointsAtTheOneThePlayerUses()
        {
            var quests = session.Quests;
            Level("magic", 4);
            quests.Restore(quests.Definitions.Where(q => q.ActNumber == 1 && q.Step <= 11).Select(q => new Pachari.Save.QuestProgressEntry { id = q.Id, accepted = true, claimed = true, progress = q.Goal }));
            Assert.AreEqual(("magic", 5), quests.WaitingFor(quests.WaitingForLevel));
        }

        // ---- Gold ----

        [Test]
        public void EverythingAnUpgradeOrTheTownAsksForCanBeFoundInTheGame()
        {
            foreach (string skill in database.Skills.Select(s => s.Id)) Level(skill, 99);
            var asked = ToolUpgrades.All(database).SelectMany(u => u.Materials).Select(c => c.ItemId)
                .Concat(TownCatalog.Buildings.SelectMany(b => Enumerable.Range(1, TownCatalog.MaxLevel).SelectMany(l => TownNeeds.For(b.Id, l))).Where(n => !n.IsGold).Select(n => n.ItemId)).Distinct();
            var crops = database.Skills.SelectMany(s => s.Crops).Select(c => c.ProduceItem.Id).ToList();
            var fish = database.Get("fishing").Actions.SelectMany(a => a.RodTables).SelectMany(t => t.catches).Select(c => c.item.Id).ToList();
            foreach (string id in asked)
                if (!crops.Contains(id) && !fish.Contains(id)) Assert.IsNotNull(ItemPlaces.Find(session, database, id), $"nothing in the game gives {id}");
        }

        [Test]
        public void AMaterialPointsAtAPlaceThatIsOpenBeforeOneThatIsNot()
        {
            Assert.AreEqual((false, "Mining, level 27"), (ItemPlaces.Find(session, database, "quartz").Open, ItemPlaces.Find(session, database, "quartz").Text));
            Level("mining", 30);
            Assert.AreEqual((true, SearchGroup.Recipes), (ItemPlaces.Find(session, database, "quartz").Open, ItemPlaces.Find(session, database, "quartz").Link.Group));
            Level("melee", 20);
            Assert.IsFalse(ItemPlaces.Find(session, database, "marsh_wolf_pelt").Open, "Bandit Trail is still shut");
            session.Combat.Records["goblin_scout"] = 5;
            Assert.AreEqual("Ironjaw Hound in Bandit Trail", ItemPlaces.Find(session, database, "marsh_wolf_pelt").Text);
        }

        [Test]
        public void GoldIsPointedAtAnUpgradeToBuyOneThatWaitsForLootAndATownBuilding()
        {
            Assert.IsEmpty(GoldUses.For(session, database), "no gold, no advice");
            session.Town.SetLevel("town_hall", 1);
            Level("woodcutting", 32); Level("melee", 20);
            session.Combat.Records["goblin_scout"] = 5;
            session.AddTestGold(100_000);
            session.Inventory.Add("goblin_token", 40);
            session.Inventory.Add("pine_logs", 100);
            var uses = GoldUses.For(session, database);
            Assert.AreEqual(GoldUses.Most, uses.Count);
            Assert.IsTrue(GoldUses.CanBuy(session, uses[0].Buy));
            Assert.AreEqual("Woodcutting Tools I", uses[1].Title);
            StringAssert.Contains("10 more Marsh Wolf Pelt (Ironjaw Hound in Bandit Trail)", uses[1].Detail);
            Assert.AreEqual(SearchGroup.Town, uses[2].Link.Group);
            Assert.IsTrue(session.BuyToolUpgrade(uses[0].Buy.Id));
            Assert.AreEqual(ToolUpgrades.All(database).Count(u => session.MissingFor(u).Count == 0), GoldUses.Ready(session, database).Count());
        }
    }
}
