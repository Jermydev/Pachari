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
    /// <summary>Galeshriek and Duskwyrm: they fit between the older bosses, everything that lists raid gear knows them, and good gear of their level wins.</summary>
    public class RaidNewBossTests
    {
        private static SkillDatabase Database() => AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
        private static readonly string[] New = { "galeshriek", "duskwyrm" };

        [Test]
        public void EveryBossIsMoreWorkAndPaysMoreThanTheOneBefore()
        {
            for (int i = 1; i < RaidCatalog.Bosses.Count; i++)
            {
                RaidBoss before = RaidCatalog.Bosses[i - 1], boss = RaidCatalog.Bosses[i];
                Assert.Greater(boss.HealthPerPlayer, before.HealthPerPlayer, boss.Name);
                Assert.Greater(boss.Foe(0, 1).AttackDamage, before.Foe(0, 1).AttackDamage, boss.Name);
                Assert.Greater(boss.Gold, before.Gold, boss.Name);
                Assert.Greater(boss.Xp, before.Xp, boss.Name);
                Assert.Greater(Database().FindItem(boss.ShardId).BaseValue, Database().FindItem(before.ShardId).BaseValue, boss.Name);
            }
        }

        [Test]
        public void TheirGearLiesBetweenTheGearOfTheirNeighbours()
        {
            var db = Database();
            foreach (string skill in RaidFighter.Styles.Append("defence"))
            {
                var pieces = RaidCatalog.Bosses.Select(b => b.GearIds.Select(db.FindItem).Where(i => i.EquipmentSkillId == skill).ToList()).Where(p => p.Count > 0).ToList();
                if (skill == "defence") Assert.GreaterOrEqual(pieces.Count, 4);
                else Assert.AreEqual(6, pieces.Count, skill);
                // Some bosses have two of a style: the best of each boss, and the bosses' greatswords, crossbows and wands among themselves.
                GoesUp(pieces.Select(p => p.OrderByDescending(OverTime).First()), OverTime);
                foreach (var kind in new Func<ItemDefinition, bool>[] { i => i.IsGreatsword(), i => i.IsCrossbow, i => i.IsWand(), i => !i.IsGreatsword() && !i.IsCrossbow && !i.IsWand() })
                    GoesUp(pieces.SelectMany(p => p).Where(kind));
            }
        }

        private static int Strength(ItemDefinition item) => item.CombatPower + item.CombatGuard;
        // A greatsword does more with the same power than a spear or a sword.
        private static double OverTime(ItemDefinition item) => Strength(item) * (item.IsGreatsword() ? ClassBalance.GreatswordDamage / ClassBalance.GreatswordInterval : 1.0);
        private static void GoesUp(IEnumerable<ItemDefinition> items, Func<ItemDefinition, double> worth = null)
        {
            var pieces = items.ToList();
            worth ??= item => Strength(item);
            for (int i = 1; i < pieces.Count; i++) Assert.Greater(worth(pieces[i]), worth(pieces[i - 1]), pieces[i].Id);
        }

        [Test]
        public void EachHasThreeMovesOfItsOwnAndAPicture([ValueSource(nameof(New))] string id)
        {
            var moves = BossMoves.Of(id);
            Assert.AreEqual(3, moves.Count);
            Assert.AreEqual(3, moves.Select(m => m.Kind).Distinct().Count());
            var others = BossMoves.Bosses.Where(b => b != id).SelectMany(BossMoves.Of).Select(m => m.Name).ToList();
            foreach (var move in moves) CollectionAssert.DoesNotContain(others, move.Name);
            Assert.IsNotNull(Pachari.UI.RaidView.PictureOf(RaidCatalog.Find(id)));
            Assert.IsNotNull(Pachari.UI.RaidView.TrophyPicture(id));
        }

        [Test]
        public void EveryListOfRaidThingsKnowsThem([ValueSource(nameof(New))] string id)
        {
            var db = Database();
            var boss = RaidCatalog.Find(id);
            var session = GameSession.CreateNew(0, "Lists", DateTime.UtcNow, db);
            Assert.IsTrue(ItemSetCatalog.Build(db).Any(s => s.Id == "raid." + id && s.Pieces.Count == boss.GearIds.Count + 1), "the set in the journal");
            Assert.IsNotNull(TitleCatalog.For(db).Find("raid." + id), "the title");
            Assert.IsNotNull(TrophyCatalog.For(db).Find("raid." + id), "the trophy in the camp");
            Assert.IsTrue(new EverythingSearch(session, db).All.Any(e => e.Id == id), "the search");
            foreach (string item in boss.GearIds.Append(boss.ShardId))
                Assert.IsNotEmpty(ItemRoutes.Sources(session, db, db.FindItem(item)), item + ": where it comes from");
            foreach (var supply in boss.Supplies)
                Assert.IsTrue(ItemRoutes.Uses(session, db, db.FindItem(supply.ItemId)).Any(r => r.Text.Contains(boss.Name) || r.Note.Contains(boss.Name)), supply.ItemId + ": what it is for");
        }

        [Test] public void GoodLevelNinetyFiveGearBeatsTheDragonWithEnoughPotions() => Cases.Run(this);
        private void GoodLevelNinetyFiveGearBeatsTheDragonWithEnoughPotions([Values(2, 3, 4)] int players)
        {
            var outcome = RaidSimulation.Run(Database(), RaidCatalog.Find("duskwyrm"), players, 95, 60);
            Assert.AreEqual(60, outcome.Wins, $"{outcome.Minutes:0.0} min");
            Assert.That(outcome.PotionsEach, Is.InRange(18, RaidCatalog.PotionsHigh));
        }

        [Test]
        public void TheLobbySaysWhenTheWeaknessChanges()
        {
            StringAssert.Contains("two thirds", Pachari.UI.RaidView.WhenItChanges(RaidCatalog.Find("galeshriek").Phases));
            StringAssert.Contains("at half", Pachari.UI.RaidView.WhenItChanges(RaidCatalog.Find("duskwyrm").Phases));
        }

        [Test]
        public void ABossFromANewerGameDoesNoHarm()
        {
            var db = Database();
            var data = GameSession.CreateNew(0, "Older", DateTime.UtcNow, db).ToSaveData(DateTime.UtcNow);
            data.raidBoss = "moonkraken";
            data.raidTrophies.Add("moonkraken");
            data.raidTrophies.Add("duskwyrm");
            var session = GameSession.FromSave(0, data, db);
            Assert.AreEqual(RaidCatalog.Bosses[0], session.Raids.Chosen);
            Assert.AreEqual(1, session.Raids.TrophyCount);
        }

        [Test, Explicit("Prints the measured fights of both bosses, class by class; takes a minute.")]
        public void PrintTheFights()
        {
            var db = Database();
            foreach (string id in New)
                foreach (string style in RaidFighter.Styles.Prepend(null))
                    foreach (int players in new[] { 2, 3, 4 })
                    {
                        var boss = RaidCatalog.Find(id);
                        var o = RaidSimulation.Run(db, boss, players, Math.Min(95, boss.Level), 100, only: style);
                        TestContext.WriteLine($"{id} | {style ?? "right style"} | {players} | {o.WinPercent:0}% | {o.Minutes:0.0} | {o.PotionsEach:0}");
                    }
        }
    }
}
