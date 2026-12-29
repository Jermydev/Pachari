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
    /// <summary>The small message at a level says what is new (<see cref="NewThings"/>): every kind of thing, only what is really open, and never a long list.</summary>
    public class NewThingsTests
    {
        private SkillDatabase database;

        [SetUp] public void SetUp() { database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset"); database.ClearIndex(); }

        private GameSession Player(bool everyPlaceOpen = true)
        {
            var session = GameSession.CreateNew(0, "Reader", DateTime.UtcNow, database).WithoutPetLuck();
            if (!everyPlaceOpen) return session;
            foreach (var enemy in database.CombatAreas.SelectMany(a => a.Enemies)) session.Combat.Records[enemy.Id] = 1000;
            foreach (var dungeon in database.Dungeons) session.Combat.Records[dungeon.Id] = 1000;
            session.Combat.Note("summit_map");
            session.Combat.Note(LastAct.DungeonOpenRecord);
            return session;
        }

        private NewThings At(GameSession session, string skill, int from, int to)
        {
            session.Skills.SetXp(skill, XpTable.XpForLevel(to));
            return NewThings.At(session, database, database.Get(skill), from, to);
        }

        [Test] public void AFightingLevelNamesAttacksPlacesEnemiesAndRaids() => Cases.Run(this);
        private void AFightingLevelNamesAttacksPlacesEnemiesAndRaids([Values("melee", "ranged", "magic")] string style)
        {
            var session = Player();
            void Tells(int level, string name) => CollectionAssert.Contains(At(session, style, level - 1, level).Names, name, $"{style} {level}");
            foreach (var attack in SpecialAttacks.Of(style))
            {
                Tells(attack.Level, NewThings.AttackWords(attack.Name));
                Assert.AreEqual(NewThings.AttackWords(attack.Name), At(session, style, attack.Level - 1, attack.Level).Names[0], "an attack comes first");
            }
            foreach (var area in database.CombatAreas.Where(a => a.RequiredLevel > 1))
            {
                Tells(area.RequiredLevel, area.DisplayName);
                foreach (var enemy in area.Enemies.Where(e => e.Level > area.RequiredLevel)) Tells(enemy.Level, ItemCatalog.InText(enemy.DisplayName));
                foreach (var enemy in area.Enemies.Where(e => e.Level <= area.RequiredLevel))
                    CollectionAssert.DoesNotContain(At(session, style, area.RequiredLevel - 1, area.RequiredLevel).Names, ItemCatalog.InText(enemy.DisplayName), "the place says it all");
            }
            foreach (var dungeon in database.Dungeons.Where(d => d.RecommendedLevel > 1)) Tells(dungeon.RecommendedLevel, ItemCatalog.DungeonInText(dungeon.DisplayName));
            foreach (var boss in RaidCatalog.Bosses.Where(b => b.MinimumLevel > 1)) Tells(boss.MinimumLevel, NewThings.RaidWords(boss.Name));
            Tells(TowerCatalog.MinimumLevel, NewThings.TowerWords);
            Tells(Contracts.MinimumLevel, NewThings.ContractWords);
        }

        [Test]
        public void ASecondClassDoesNotOpenRaidsAgain()
        {
            var session = Player();
            session.Skills.SetXp("melee", XpTable.XpForLevel(99));
            var all = Enumerable.Range(2, 98).SelectMany(level => At(session, "ranged", level - 1, level).Names).ToList();
            foreach (string open in RaidCatalog.Bosses.Select(b => NewThings.RaidWords(b.Name)).Append(NewThings.TowerWords).Append(NewThings.ContractWords)) CollectionAssert.DoesNotContain(all, open);
            CollectionAssert.Contains(all, NewThings.AttackWords("Arrow Rain"), "its own attacks are new");
        }

        [Test]
        public void APlaceBehindAClosedGateIsNotTold()
        {
            var session = Player(everyPlaceOpen: false);
            var all = Enumerable.Range(2, 98).SelectMany(level => At(session, "melee", level - 1, level).Names).ToHashSet();
            int closed = 0;
            foreach (var (id, name) in database.CombatAreas.Select(a => (a.Id, a.DisplayName)).Concat(database.Dungeons.Select(d => (d.Id, ItemCatalog.DungeonInText(d.DisplayName)))))
            {
                if (session.Combat.Gate(id).Length == 0) continue;
                closed++;
                CollectionAssert.DoesNotContain(all, name);
            }
            Assert.Greater(closed, 5);
            foreach (var area in database.CombatAreas.Where(a => session.Combat.Gate(a.Id).Length > 0))
                foreach (var enemy in area.Enemies) CollectionAssert.DoesNotContain(all, ItemCatalog.InText(enemy.DisplayName));
        }

        [Test]
        public void RecipesAndCropsAreToldAsBefore()
        {
            var session = Player();
            foreach (var skill in database.Skills.Where(s => !CombatSkills.Contains(s.Id)))
            {
                foreach (var action in skill.Actions.Where(a => a != null && a.RequiredLevel > 1))
                {
                    string name = action.CatchesFromTool ? action.WaterName : action.Item != null && skill.Id != "hunting" ? action.Item.DisplayName : action.DisplayName;
                    CollectionAssert.Contains(At(session, skill.Id, action.RequiredLevel - 1, action.RequiredLevel).Names, name, action.Id);
                }
                foreach (var crop in skill.Crops.Where(c => c != null && c.RequiredLevel > 1))
                    CollectionAssert.Contains(At(session, skill.Id, crop.RequiredLevel - 1, crop.RequiredLevel).Names, crop.DisplayName);
            }
        }

        [Test]
        public void GearCountsForWhoeverCanWearIt()
        {
            var session = Player();
            var helmet = database.FindItem("silver_helmet");
            bool Gear(NewThings found) => found.Names.Any(n => n == NewThings.GearWords || n.EndsWith(" to wear") || n.EndsWith(" to use"));
            Assert.IsTrue(Gear(At(session, "melee", helmet.RequiredSkillLevel - 1, helmet.RequiredSkillLevel)));
            Assert.IsFalse(Gear(At(session, "defence", helmet.RequiredSkillLevel - 1, helmet.RequiredSkillLevel)), "armor asks for the class and not for Defense");
            // A find nobody can craft is only named to somebody who has it.
            var raid = RaidCatalog.Bosses.SelectMany(b => b.GearIds).Select(database.FindItem).First(i => i.EquipmentSkillId == "melee" && i.RequiredSkillLevel > 1);
            var before = At(session, "melee", raid.RequiredSkillLevel - 1, raid.RequiredSkillLevel).Names.ToList();
            session.Inventory.Set(raid.Id, 1);
            var after = At(session, "melee", raid.RequiredSkillLevel - 1, raid.RequiredSkillLevel).Names.ToList();
            Assert.IsTrue(after.Contains(NewThings.PieceWords(raid)) || after.Contains(NewThings.GearWords), string.Join(", ", after));
            CollectionAssert.DoesNotContain(before, NewThings.PieceWords(raid));
        }

        /// <summary>From the set of 50 on a whole set is worth more than the first pieces of the next one. The message does not send anybody to break it.</summary>
        [Test]
        public void APieceThatWouldBreakAWholeSetIsForTheNextOne()
        {
            var session = Player();
            var boots = database.FindItem("wyvern_leather_boots");
            int level = boots.RequiredSkillLevel;
            CollectionAssert.Contains(At(session, "ranged", level - 1, level).Names, NewThings.PieceWords(boots), "without a set it helps at once");
            foreach (string id in SmithingArmourSet.ForPiece("moose_leather_boots").Pieces)
                Assert.IsTrue(session.Equipment.Restore("ranged", database.FindItem(id).EquipmentSlot, id, database, level), id);
            CollectionAssert.Contains(At(session, "ranged", level - 1, level).Names, "Wyvern Leather Boots for your next set");
        }

        [Test]
        public void AnUpgradeIsToldWhenItCanBeBought()
        {
            foreach (var skill in database.Skills)
            {
                var session = Player();
                foreach (var upgrade in ToolUpgrades.ForSkill(database, skill.Id).OrderBy(u => u.RequiredLevel).ThenBy(u => u.Rank))
                {
                    if (upgrade.RequiredLevel < 2) { session.Tools.Grant(upgrade, database); continue; }
                    bool Told() => At(session, skill.Id, upgrade.RequiredLevel - 1, upgrade.RequiredLevel).Names.Any(n => n == NewThings.UpgradeWords(upgrade.DisplayName) || n.EndsWith(" upgrades in the Shop"));
                    Assert.IsTrue(Told(), upgrade.Id);
                    session.Tools.Grant(upgrade, database);
                    if (ToolUpgrades.ForSkill(database, skill.Id).Count(u => u.RequiredLevel == upgrade.RequiredLevel) == 1) Assert.IsFalse(Told(), $"{upgrade.Id} is bought");
                }
                var poor = Player(); // nothing bought: only the first of each line
                foreach (var upgrade in ToolUpgrades.ForSkill(database, skill.Id).Where(u => u.PreviousId != null && u.RequiredLevel > 1))
                    CollectionAssert.DoesNotContain(At(poor, skill.Id, upgrade.RequiredLevel - 1, upgrade.RequiredLevel).Names, NewThings.UpgradeWords(upgrade.DisplayName));
            }
        }

        [Test]
        public void DefenseTellsItsStepsAndNotEveryLevel()
        {
            var session = Player();
            var told = Enumerable.Range(2, 98).Where(level => At(session, "defence", level - 1, level).Sentence.Length > 0).ToList();
            CollectionAssert.AreEqual(new[] { 5, 13, 22, 30, 39, 40, 47, 56, 65, 73, 82, 90, 99 }, told);
            StringAssert.Contains("health now. Guarding stops 85% of a heavy blow.", At(session, "defence", 98, 99).Text);
            CollectionAssert.Contains(At(session, "defence", GuardRules.HeavyBlowsFrom - 1, GuardRules.HeavyBlowsFrom).Names, NewThings.StanceWords(GuardRules.Name(session.CampStyle, Stance.HeavyBlows)));
            Assert.AreEqual(NewThings.StrikeBackWords, At(session, "defence", 39, 40).Sentence);
        }

        [Test]
        public void ItIsShortLinesAtEveryLevelOfEverySkill()
        {
            int empty = 0, longest = 0;
            foreach (var skill in database.Skills)
            {
                var session = Player();
                for (int level = 2; level <= 99; level++)
                {
                    var found = At(session, skill.Id, level - 1, level);
                    TestContext.WriteLine($"{skill.DisplayName} level {level}. {found.Text}");
                    if (!found.Any) { empty++; Assert.IsEmpty(found.Text); continue; }
                    longest = Math.Max(longest, found.Lines.Max(line => line.Length));
                    Assert.LessOrEqual(found.Lines.Max(line => line.Length), NewThings.MostLetters, $"{skill.Id} {level}: {found.Text}");
                    Assert.LessOrEqual(found.Lines.Count(), 2, "what guarding is worth, and what is new");
                    StringAssert.DoesNotContain("\n", found.Text);
                    Assert.AreEqual(found.Names.Count, found.Names.Distinct().Count());
                    int named = found.Names.Count > 1 && found.Text.Contains(" " + found.Names[1]) ? 2 : 1; // the second is only counted when the line would be too long
                    if (found.Names.Count > 0) StringAssert.Contains("New: " + found.Names[0], found.Text);
                    if (found.Names.Count > named) StringAssert.EndsWith($" and {found.Names.Count - named} more", found.Text);
                    foreach (string name in found.Names.Skip(NewThings.MostNamed)) StringAssert.DoesNotContain($" {name} ", found.Text.Replace(',', ' ') + " ");
                    foreach (var upgrade in ToolUpgrades.ForSkill(database, skill.Id).Where(u => u.RequiredLevel <= level)) session.Tools.Grant(upgrade, database);
                }
                Assert.IsFalse(NewThings.At(session, database, skill, 99, 99).Any, "the same level again");
            }
            TestContext.WriteLine($"{empty} levels say nothing, the longest message has {longest} letters");
        }

        [Test]
        public void SeveralLevelsAtOnceAreOneMessage()
        {
            var session = Player();
            var far = At(session, "melee", 1, 60);
            Assert.Greater(far.Names.Count, 20);
            Assert.LessOrEqual(far.Text.Length, NewThings.MostLetters);
            StringAssert.EndsWith(" more", far.Text);
        }
    }
}
