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
    /// <summary>Treasure maps: how often pieces come (open and away), the riddle, digging, what a chest is worth and that a save keeps it all.</summary>
    public class TreasureMapTests
    {
        private SkillDatabase database;
        [SetUp] public void SetUp() { database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset"); database.ClearIndex(); }

        private GameSession Worker(int level, int seed = 1)
        {
            var session = GameSession.CreateNew(0, "Digger", DateTime.UtcNow, database).WithoutPetLuck();
            foreach (var skill in database.Skills) session.Skills.SetXp(skill.Id, XpTable.XpForLevel(level));
            session.Maps.Dice = new System.Random(seed);
            session.GearDice = new System.Random(seed);
            return session;
        }

        private static GameSession Loaded(GameSession session, SkillDatabase database) =>
            GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow))), database).WithoutPetLuck();

        [Test]
        public void EveryPlaceExistsHasARiddleAndItsDrawing()
        {
            CollectionAssert.AllItemsAreUnique(TreasureMaps.Places.Select(p => p.Id));
            CollectionAssert.AllItemsAreUnique(TreasureMaps.Places.Select(p => p.NameIn(database)));
            foreach (var place in TreasureMaps.Places)
            {
                Assert.AreNotEqual(place.Target, place.NameIn(database), place.Id + " is a place of the game");
                Assert.That(place.Riddle.Length, Is.InRange(40, 120), place.Id);
                Assert.IsFalse(place.Riddle.IndexOfAny(new[] { '\u2013', '\u2014' }) >= 0, place.Id);
                foreach (string word in place.NameIn(database).Split(' ').Where(w => w.Length > 3))
                    StringAssert.DoesNotContain(word.ToLowerInvariant(), place.Riddle.ToLowerInvariant(), "the riddle must not say it");
                var drawing = Resources.Load<Texture2D>("Pachari/Maps/" + place.Id);
                Assert.IsNotNull(drawing, place.Id);
                Assert.AreEqual((768, 512), (drawing.width, drawing.height), place.Id);
            }
            foreach (string name in new[] { "journal", "map_piece", "story_page", "secret_recipe", "treasure" })
                Assert.IsNotNull(Resources.Load<Texture2D>("Pachari/Journal/" + name), name);
        }

        [Test]
        public void AnHourOfAnyGatheringOrFightingFindsTheSameHoweverQuickTheWork()
        {
            foreach (string skill in new[] { "woodcutting", "fishing", "hunting", "melee", "magic" })
                foreach (double step in new[] { 2.0, 9.8, 3600.0 })
                {
                    var session = Worker(40, 3);
                    for (double s = 0; s < 2000 * 3600.0; s += step) session.Maps.Work(skill, step);
                    Assert.AreEqual(2000 / TreasureMaps.HoursPerPiece, session.Maps.Pieces, 40, $"{skill}, {step} s at a time");
                }
            var crafter = Worker(40);
            foreach (string skill in new[] { "smithing", "cooking", "farming", "defence" }) crafter.Maps.Work(skill, 3600 * 1000);
            Assert.AreEqual(0, crafter.Maps.Pieces, "pieces lie outside, not in the workshop or the field");
            Assert.That(TreasureMaps.HoursPerPiece * TreasureMaps.PiecesPerMap, Is.InRange(6, 8));
        }

        [Test]
        public void TheGameOpenAndClosedFindTheSame()
        {
            var action = database.Get("woodcutting").Actions.First(a => a.RequiredLevel == 1);
            int live = 0, away = 0;
            var now = new DateTime(2030, 1, 7, 12, 0, 0, DateTimeKind.Utc);
            for (int seed = 0; seed < 12; seed++)
            {
                var a = Worker(1, seed);
                Assert.IsTrue(a.Runner.TryStart(action));
                for (double s = 0; s < 40 * 3600; s += 5) a.Runner.Tick(5);
                live += a.Maps.Pieces;
                var b = Worker(1, seed);
                Assert.IsTrue(b.Runner.TryStart(action));
                var notes = new AwayNotes(b);
                var report = b.ApplyOfflineProgress(now, now.AddHours(40));
                notes.Finish(report);
                Assert.AreEqual(b.Maps.Pieces, report.MapPieces);
                away += b.Maps.Pieces;
            }
            Assert.AreEqual(12 * 40 / TreasureMaps.HoursPerPiece, live, 15);
            Assert.AreEqual(live, away, 3);
        }

        [Test]
        public void AFightFindsPiecesByItsTimeOpenAndAway([Values(false, true)] bool away)
        {
            UnityEngine.Random.InitState(4);
            var session = RaidSimulation.Crafted(database, 60);
            session.Maps.Dice = new System.Random(2);
            foreach (var id in database.CombatAreas.SelectMany(a => a.Enemies).Select(e => e.Id).Concat(database.Dungeons.Select(d => d.Id))) session.Combat.Records[id] = 1000;
            var area = database.CombatAreas.First(a => a.Id == "spiritwood");
            Assert.IsTrue(session.Combat.StartAreaCombat(area, area.Enemies[0], "melee"), session.Combat.LastMessage);
            double told = 0;
            session.Worked += (skill, place, seconds) => { Assert.AreEqual(("melee", "spiritwood"), (skill, place)); told += seconds; };
            const double Hours = 30;
            if (away) session.Combat.SimulateAway(Hours * 3600);
            else for (double s = 0; s < Hours * 3600; s += .5) session.Combat.Tick(.5f);
            Assert.IsTrue(session.Combat.IsActive);
            Assert.AreEqual(Hours * 3600, told, 120);
            Assert.AreEqual(Hours / TreasureMaps.HoursPerPiece, session.Maps.Pieces, 5);
        }

        [Test]
        public void FourPiecesMakeAMapAndAWrongPlaceCostsNothing()
        {
            var session = Worker(99);
            var maps = session.Maps;
            session.Combat.Note("summit_map");
            for (int i = 0; i < 3; i++) maps.AddPiece();
            Assert.IsFalse(maps.HasMap);
            Assert.AreEqual(3, maps.PiecesShown);
            string place = maps.Place.Id;
            Assert.AreEqual(DigResult.NoMap, maps.Dig(place));
            maps.AddPiece();
            Assert.AreEqual(place, maps.Place.Id, "all four show the same place");
            var answers = maps.Answers();
            Assert.AreEqual(TreasureMaps.Choices, answers.Count);
            CollectionAssert.AllItemsAreUnique(answers);
            CollectionAssert.Contains(answers, maps.Place);
            CollectionAssert.AreEqual(answers, maps.Answers(), "the same when the window opens again");
            long gold = session.Gold;
            foreach (var wrong in answers.Where(a => a.Id != place))
            {
                Assert.AreEqual(DigResult.WrongPlace, maps.Dig(wrong.Id));
                Assert.IsTrue(maps.WasWrong(wrong.Id));
            }
            Assert.AreEqual((4, gold), (maps.Pieces, session.Gold));
            Assert.AreEqual(DigResult.Found, maps.Dig(place));
            Assert.AreEqual((0, 1), (maps.Pieces, maps.Dug));
            Assert.AreEqual(maps.LastFound.Gold, session.Gold - gold);
            Assert.AreEqual(0, maps.LastFound.FirstTryGold, "it was not the first try");
            Assert.IsNotNull(maps.LastFound.Item);
            Assert.AreEqual(1, session.Stats.Get(GameStats.Treasures));
        }

        [Test]
        public void TheRightPlaceOnTheFirstTryPaysAQuarterMore()
        {
            var session = Worker(60);
            var maps = session.Maps;
            for (int i = 0; i < 8; i++) maps.AddPiece();
            Assert.IsTrue(maps.IsFirstTry);
            long gold = session.Gold;
            maps.Dig(maps.Place.Id);
            var find = maps.LastFound;
            Assert.AreEqual(find.Gold / 4, find.FirstTryGold);
            Assert.AreEqual(find.Gold + find.FirstTryGold, session.Gold - gold);
            // A wrong place on the next map costs the extra gold of that map, and only that.
            maps.Dig(maps.Answers().First(a => a != maps.Place).Id);
            Assert.IsFalse(maps.IsFirstTry);
            maps.Dig(maps.Place.Id);
            Assert.AreEqual(0, maps.LastFound.FirstTryGold);
            for (int i = 0; i < 4; i++) maps.AddPiece();
            Assert.IsTrue(maps.IsFirstTry, "a new map, a new first try");
        }

        [Test]
        public void ClosingTheGameGivesNoSecondFirstTry()
        {
            var session = Worker(60);
            for (int i = 0; i < 4; i++) session.Maps.AddPiece();
            Assert.IsTrue(Loaded(session, database).Maps.IsFirstTry);
            string wrong = session.Maps.Answers().First(a => a != session.Maps.Place).Id;
            session.Maps.Dig(wrong);
            var back = Loaded(session, database);
            Assert.IsFalse(back.Maps.IsFirstTry);
            Assert.IsTrue(back.Maps.WasWrong(wrong));
            back.Maps.Dig(back.Maps.Place.Id);
            Assert.AreEqual(0, back.Maps.LastFound.FirstTryGold);
            var data = session.ToSaveData(DateTime.UtcNow);
            data.mapWrong = null; // from before this was kept
            Assert.IsTrue(GameSession.FromSave(0, data, database).Maps.IsFirstTry);
        }

        [Test]
        public void TheRightAnswerStandsAnywhereInTheList()
        {
            var session = Worker(99);
            var spots = new HashSet<int>();
            var places = new HashSet<string>();
            string last = "";
            for (int i = 0; i < 200; i++)
            {
                for (int n = 0; n < 4; n++) session.Maps.AddPiece();
                Assert.AreNotEqual(last, last = session.Maps.Place.Id, "never the same place twice in a row");
                places.Add(last);
                spots.Add(session.Maps.Answers().IndexOf(session.Maps.Place));
                session.Maps.Dig(last);
            }
            Assert.AreEqual(TreasureMaps.Choices, spots.Count);
            Assert.Greater(places.Count, 5);
        }

        [Test]
        public void ANewPlayerIsOnlySentWhereTheyCanGo()
        {
            var session = Worker(1);
            for (int i = 0; i < 60; i++)
            {
                for (int n = 0; n < 4; n++) session.Maps.AddPiece();
                var place = session.Maps.Place;
                Assert.IsTrue(place.Kind == TreasureKind.Skill || place.Id is "goblin_forest" or "willow_creek", place.Id);
                session.Maps.Dig(place.Id);
            }
        }

        [Test]
        public void SeveralMapsWaitInLineAndAFullBankLosesNothing()
        {
            var session = Worker(50);
            for (int i = 0; i < 11; i++) session.Maps.AddPiece();
            Assert.AreEqual(2, session.Maps.WholeMaps);
            session.Maps.Dig(session.Maps.Place.Id);
            Assert.AreEqual((7, 1), (session.Maps.Pieces, session.Maps.WholeMaps));
            while (!session.Inventory.IsFull) session.Inventory.Set("filler" + session.Inventory.UsedSlots, 1);
            session.Maps.Dig(session.Maps.Place.Id);
            var find = session.Maps.LastFound;
            Assert.AreEqual(0, session.Inventory.Count(find.Item.Id));
            string slot = session.Inventory.Slots.First(s => s != null && s.StartsWith("filler"));
            session.Inventory.Set(slot, 0);
            session.TickContent(.02f);
            Assert.AreEqual(find.Count, session.Inventory.Count(find.Item.Id), "it came when there was room");
        }

        [Test] public void AChestIsWorthAboutFivePercentOfTheHoursForItsMap() => Cases.Run(this);
        private void AChestIsWorthAboutFivePercentOfTheHoursForItsMap([Values(10, 30, 60, 90)] int level)
        {
            var session = Worker(level, 7);
            session.Inventory.AddSlots(1500);
            double worth = 0;
            const int Chests = 400;
            for (int i = 0; i < Chests; i++)
            {
                for (int n = 0; n < 4; n++) session.Maps.AddPiece();
                session.Maps.Dig(session.Maps.Place.Id);
                var find = session.Maps.LastFound;
                Assert.AreNotEqual(GearRarity.Legendary, find.Item.GearRarity, "never a legendary piece");
                Assert.IsFalse(RaidCatalog.RewardItems(database).Contains(find.Item));
                worth += find.Gold + find.FirstTryGold + find.Count * (double)find.Item.BaseValue;
            }
            worth /= Chests;
            // What a fighter of that level earns in the same time: gold, and the gear that turns up at work.
            double hours = TreasureMaps.HoursPerPiece * TreasureMaps.PiecesPerMap;
            double fighting = BountyCalendar.GoldFor(level, 30) * 10 * 2 * hours;
            double finds = hours * (.6 * 500 + .09 * 7500 + .012 * 100000);
            double share = worth / (fighting + finds) * 100;
            Debug.Log($"level {level}: a chest {worth:N0} gold, {share:0.0}% of {fighting + finds:N0}");
            Assert.That(share, Is.InRange(2, 8));
        }

        [Test]
        public void ASaveKeepsItAllAndAnOldOneStartsEmpty()
        {
            var session = Worker(40);
            session.Maps.Work("mining", 20 * 3600);
            session.Maps.Dig(session.Maps.Place.Id);
            string first = JsonUtility.ToJson(session.ToSaveData(new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc)));
            var back = Loaded(session, database);
            Assert.AreEqual((session.Maps.Pieces, session.Maps.Dug, session.Maps.Place.Id), (back.Maps.Pieces, back.Maps.Dug, back.Maps.Place.Id));
            var again = JsonUtility.FromJson<SaveData>(first);
            var twice = back.ToSaveData(new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc));
            Assert.AreEqual((again.mapPieces, again.mapPlace, again.mapNextPiece, again.mapsDug), (twice.mapPieces, twice.mapPlace, twice.mapNextPiece, twice.mapsDug));
            var old = GameSession.FromSave(0, new SaveData { profileName = "Old", version = 13 }, database);
            Assert.AreEqual((0, 0), (old.Maps.Pieces, old.Maps.Dug));
            Assert.IsNull(old.Maps.Place);
            Assert.IsEmpty(old.Maps.Answers());
            var broken = GameSession.FromSave(0, new SaveData { profileName = "Odd", mapPieces = 5, mapPlace = "nowhere" }, database);
            Assert.IsNotNull(broken.Maps.Place);
        }

        [Test]
        public void AWholeMapIsSomethingToDoNext()
        {
            var session = Worker(40);
            for (int n = 0; n < 4; n++) session.Maps.AddPiece();
            var step = NextSteps.For(session, database).FirstOrDefault(s => s.Id == "treasure");
            Assert.IsNotNull(step);
            Assert.AreEqual("journal.map", step.Link.Id);
        }
    }
}
