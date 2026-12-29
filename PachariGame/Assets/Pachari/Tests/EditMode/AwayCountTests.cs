using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Save;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>
    /// A long time away is counted a piece in every frame behind a loading picture. It has to come out as in one go, and as long as it is not
    /// over nothing may be written down.
    /// </summary>
    public class AwayCountTests
    {
        private const BindingFlags Inside = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        private static readonly DateTime Left = new(2026, 12, 22, 21, 30, 0, DateTimeKind.Utc);
        private string folder;

        [SetUp]
        public void MakeFolder() => folder = Path.Combine(Path.GetTempPath(), "pachari-count-" + Guid.NewGuid().ToString("N"));

        [TearDown]
        public void RemoveFolder() { if (Directory.Exists(folder)) Directory.Delete(folder, true); }

        private static SkillDatabase Database() => AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");

        // A profile in a fight that lasts, as it was saved when the player left.
        private static SaveData Fighting(SkillDatabase db, string style, bool dungeon = false)
        {
            var session = RaidSimulation.Crafted(db, 99);
            foreach (var id in db.CombatAreas.Select(a => a.Id).Concat(db.CombatAreas.SelectMany(a => a.Enemies).Select(e => e.Id)).Concat(db.Dungeons.Select(d => d.Id)))
                session.Combat.Records[id] = 1000;
            session.Combat.Note("summit_map");
            if (dungeon)
            {
                var place = db.Dungeons.First(d => session.Combat.StartDungeon(d, style));
                session.WorkGoals.SetRunsAgain(WorkGoals.DungeonId(place.Id), style, 5000);
            }
            else
            {
                var (area, enemy) = db.CombatAreas.SelectMany(a => a.Enemies.Select(e => (a, e))).OrderBy(x => x.e.Level).First();
                Assert.IsTrue(session.Combat.StartAreaCombat(area, enemy, style), session.Combat.LastMessage);
            }
            var data = session.ToSaveData(Left);
            data.lastSavedUtcTicks = data.clockMarkUtcTicks = Left.Ticks;
            return JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data));
        }

        private static string Told(GameSession session, OfflineReport report)
        {
            var fight = report.Fight;
            return $"{report.TimeAway}, {report.TimeApplied}, {fight.Kills} kills, {fight.Runs} runs, {fight.Gold} gold, {fight.StyleXp} and {fight.DefenceXp} XP, {fight.Stop} after {fight.SecondsFought} s, " +
                   $"closest {fight.ClosestHealth}, arrows {string.Join(", ", fight.AmmoUsed.Select(a => $"{a.quantity} {a.item.Id}"))}, potions {string.Join(", ", fight.PotionsUsed.Select(p => $"{p.quantity} {p.item.Id}"))}, " +
                   $"loot {string.Join(", ", fight.Loot.Select(l => $"{l.quantity} {l.item.Id}"))}, health {session.Combat.PlayerHealth}";
        }

        private static GameSession Loaded(SkillDatabase db, SaveData data) =>
            GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data)), db).WithoutPetLuck();

        /// <summary>Counts in pieces of this many steps. The clock goes on by this much between two pieces, and other things roll the dice.</summary>
        private static (string told, DateTime end, int pieces) InPieces(SkillDatabase db, SaveData data, double hours, int steps, double frame)
        {
            var now = Left.AddHours(hours);
            var session = Loaded(db, data);
            UnityEngine.Random.InitState(5);
            var count = session.BeginAway(Left, now);
            int pieces = 1;
            for (float part = 0; ; pieces++)
            {
                int asked = 0;
                if (count.Count(now, () => asked++ >= steps)) break;
                Assert.GreaterOrEqual(count.Part, part, "the bar only goes forward");
                part = count.Part;
                UnityEngine.Random.Range(0, 100);
                now = now.AddSeconds(frame);
            }
            return (Told(session, count.Report) + $", dice {UnityEngine.Random.Range(0, 1000000)}", now, pieces);
        }

        private static string InOneGo(SkillDatabase db, SaveData data, DateTime end)
        {
            var session = Loaded(db, data);
            UnityEngine.Random.InitState(5);
            return Told(session, session.ApplyOfflineProgress(Left, end)) + $", dice {UnityEngine.Random.Range(0, 1000000)}";
        }

        [Test] public void PiecesOfAnySizeComeOutAsInOneGo() => Cases.Run(this);
        private void PiecesOfAnySizeComeOutAsInOneGo([Values("melee", "ranged", "magic")] string style, [Values] bool dungeon, [Values(1 / 6.0, 8, 47)] double hours)
        {
            var db = Database();
            var data = Fighting(db, style, dungeon);
            string whole = InOneGo(db, data, Left.AddHours(hours));
            foreach (int steps in new[] { 13, 500, 20000 })
                Assert.AreEqual(whole, InPieces(db, data, hours, steps, 0).told, $"{steps} steps in a piece");
        }

        [Test]
        public void SingleStepsToo()
        {
            var db = Database();
            var data = Fighting(db, "ranged");
            var (told, _, pieces) = InPieces(db, data, 1, 1, 0);
            Assert.Greater(pieces, 1700);
            Assert.AreEqual(InOneGo(db, data, Left.AddHours(1)), told);
        }

        /// <summary>What goes by while it counts is neither lost nor paid twice: it is as if the profile had been opened when the count ended.</summary>
        [Test] public void TheTimeOfTheCountIsCountedOnce() => Cases.Run(this);
        private void TheTimeOfTheCountIsCountedOnce([Values(.016, .7, 3.3)] double frame)
        {
            var db = Database();
            var data = Fighting(db, "melee");
            var (told, end, pieces) = InPieces(db, data, 8, 400, frame);
            Assert.Greater(pieces, 20);
            // Afterwards the merchant's wait goes on, and that rolls the dice.
            string WithoutDice(string text) => text.Substring(0, text.LastIndexOf(", dice", StringComparison.Ordinal));
            Assert.AreEqual(WithoutDice(InOneGo(db, data, end)), WithoutDice(told));
        }

        /// <summary>The limit is for the time before the start. The time after it is always paid.</summary>
        [Test]
        public void AfterMoreThanTheLimitTheTimeOfTheCountComesOnTop()
        {
            var db = Database();
            var session = Loaded(db, Fighting(db, "melee"));
            var now = Left.AddHours(100);
            var count = session.BeginAway(Left, now);
            int asked = 0;
            Assert.IsFalse(count.Count(now, () => asked++ >= 1000));
            Assert.IsTrue(count.Count(now.AddSeconds(5), null));
            Assert.IsTrue(count.Report.WasCapped);
            Assert.AreEqual(48 * 3600 + 5, count.Report.Fight.SecondsFought, .001);
        }

        // Reading a profile looks at the real clock, too, and time never goes back: so here the player left just now, and comes back in the future.
        private static readonly DateTime JustNow = DateTime.UtcNow.AddMinutes(10);

        private static SaveData LeftJustNow(SkillDatabase db)
        {
            var data = Fighting(db, "melee");
            data.lastSavedUtcTicks = data.clockMarkUtcTicks = JustNow.Ticks;
            return data;
        }

        private SaveSystem Saved(SaveData data)
        {
            var saves = new SaveSystem(folder);
            saves.Save(0, data);
            return saves;
        }

        private Dictionary<string, string> Files() =>
            Directory.GetFiles(folder, "*", SearchOption.AllDirectories).ToDictionary(f => f, f => File.ReadAllText(f));

        /// <summary>The game is closed or killed in the middle: the old save is untouched, and the next start counts all of it again, once.</summary>
        [Test] public void KilledInTheMiddleTheNextStartCountsAllOfItOnce() => Cases.Run(this);
        private void KilledInTheMiddleTheNextStartCountsAllOfItOnce([Values(1, 5, 60)] int pieces)
        {
            var db = Database();
            Saved(LeftJustNow(db));
            var before = Files();
            var now = JustNow.AddHours(20);

            var saves = new SaveSystem(folder);
            var killed = new ProfileOpening(0, saves.Load(0), db, now, () => saves.Load(0));
            for (int i = 0; i < pieces; i++)
            {
                int asked = 0;
                Assert.IsFalse(killed.Count(now, () => asked++ >= 300));
                Assert.IsNull(killed.Session, "nobody can get hold of it, so nobody can save it");
            }
            CollectionAssert.AreEquivalent(before, Files());

            // The next start, an hour later.
            now = now.AddHours(1);
            saves = new SaveSystem(folder);
            var opened = new ProfileOpening(0, saves.Load(0), db, now, () => saves.Load(0));
            Assert.IsTrue(opened.Count(now, null));
            Assert.AreEqual(21 * 3600, opened.Report.Fight.SecondsFought, .001);
            Assert.AreEqual(opened.Report.Fight.Kills + 1000, opened.Session.Combat.DefeatedCount(opened.Session.Combat.CurrentEnemy.Id), "all of it, and only once");

            // It is saved now, so a start right after it has nothing more to pay.
            saves.Save(0, opened.Session.SaveDataAsOf(now.Ticks));
            var again = new ProfileOpening(0, new SaveSystem(folder).Load(0), db, now, null);
            Assert.IsTrue(again.Count(now, null));
            Assert.AreEqual(TimeSpan.Zero, again.Report.TimeApplied);
            Assert.AreEqual(opened.Session.Gold, again.Session.Gold);
        }

        /// <summary>The app goes to the background in the middle, and comes back after hours: time away like any other, from the old save, with the same limit.</summary>
        [Test]
        public void AfterALongPauseInTheMiddleItStartsOver([Values(3, 70)] int hours)
        {
            var db = Database();
            var saves = Saved(LeftJustNow(db));
            var now = JustNow.AddHours(10);
            int read = 0;
            var opening = new ProfileOpening(0, saves.Load(0), db, now, () => { read++; return saves.Load(0); });
            int asked = 0;
            Assert.IsFalse(opening.Count(now, () => asked++ >= 5000));
            Assert.Greater(opening.Part, .1f);
            now = now.AddHours(hours);
            asked = 0;
            Assert.IsFalse(opening.Count(now, () => asked++ >= 100));
            Assert.Less(opening.Part, .1f, "from the beginning");
            Assert.IsTrue(opening.Count(now.AddSeconds(1), null));
            Assert.AreEqual(1, read);
            double paid = Math.Min(48, 10 + hours) * 3600 + 1;
            Assert.AreEqual(paid, opening.Report.Fight.SecondsFought, .001);
            Assert.AreEqual(opening.Report.Fight.Kills + 1000, opening.Session.Combat.DefeatedCount(opening.Session.Combat.CurrentEnemy.Id));
        }

        /// <summary>The whole way through the game's own code: no profile is open while it counts, so nothing can save, and then it is there once.</summary>
        [Test]
        public void WhileItCountsNoProfileIsOpenAndNothingIsSaved()
        {
            var db = Database();
            var data = Fighting(db, "melee");
            data.lastSavedUtcTicks = data.clockMarkUtcTicks = DateTime.UtcNow.AddHours(-48).Ticks;
            var saves = Saved(data);
            var before = Files();
            var holder = new GameObject("count") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                var game = holder.AddComponent<GameManager>();
                typeof(GameManager).GetProperty("Saves").SetValue(game, saves);
                typeof(GameManager).GetField("database", Inside).SetValue(game, db);
                void Call(string method, params object[] with) => typeof(GameManager).GetMethod(method, Inside).Invoke(game, with);
                int began = 0, started = 0, ended = 0;
                OfflineReport report = null;
                game.CountingStarted += () => began++;
                game.SessionStarted += (_, told) => { started++; report = told; };
                game.SessionEnded += () => ended++;

                Assert.IsTrue(game.Play(0));
                Assert.AreEqual((1, 0), (began, started), "48 hours take longer than what is done at once");
                int frames = 0;
                for (; game.IsCounting && frames < 5000; frames++)
                {
                    Assert.IsNull(game.Current);
                    Assert.IsFalse(game.TrySave());
                    Assert.IsFalse(game.Play(0), "Play pressed again");
                    game.CreateProfile(0, "Another");
                    game.DeleteProfile(0);
                    Call("OnApplicationPause", true);
                    Call("OnApplicationQuit");
                    if (frames % 20 == 0) CollectionAssert.AreEquivalent(before, Files());
                    Call("Update");
                }
                Assert.Greater(frames, 3);
                Assert.AreEqual((1, 1, 0), (began, started, ended));
                Assert.AreEqual(48, report.Fight.SecondsFought / 3600, .1);
                Assert.IsNotNull(game.Current);
                Assert.Less((DateTime.UtcNow - saves.Load(0).LastSavedUtc).TotalMinutes, 1, "and now it is saved");

                // Nothing is left to pay, so the next time it opens at once.
                game.ExitToProfiles();
                Assert.IsTrue(game.Play(0));
                Assert.IsFalse(game.IsCounting);
                Assert.AreEqual((1, 2), (began, started));
                Assert.Less(report.TimeApplied.TotalMinutes, 1);

                // The computer sleeps for two days with the game open: first it is saved as it was, then nothing until all of it is counted.
                long asleep = DateTime.UtcNow.AddHours(-48).Ticks;
                typeof(GameManager).GetField("lastFrameTicks", Inside).SetValue(game, asleep);
                Call("PlayTimeAsleep");
                Assert.IsTrue(game.IsCounting);
                Assert.IsNull(game.Current);
                before = Files();
                Assert.AreEqual(asleep, new SaveSystem(folder).Load(0).lastSavedUtcTicks, "closed now, the next start counts from there");
                for (int i = 0; i < 5; i++) Call("Update");
                Call("OnApplicationQuit");
                CollectionAssert.AreEquivalent(before, Files());
                for (frames = 0; game.IsCounting && frames < 5000; frames++) Call("Update");
                Assert.AreEqual((2, 3, 1), (began, started, ended), "only leaving the profile ended it");
                Assert.AreEqual(48, report.Fight.SecondsFought / 3600, .1);
                Assert.IsNotNull(game.Current);
            }
            finally
            {
                typeof(GameManager).GetProperty("Current").SetValue(holder.GetComponent<GameManager>(), null);
                UnityEngine.Object.DestroyImmediate(holder);
            }
        }
    }
}
