using System;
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
    /// <summary>A save from before the new numbers of fighting: it is told once, and a fight that got too hard does not go on.</summary>
    public class StoppedFightTests
    {
        private static readonly string[] Styles = { "melee", "ranged", "magic" };
        private const string Potion = "large_health_potion";
        private SkillDatabase database;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
        }

        private GameSession Fighting(string style, int olderArmour, long potions = 5000)
        {
            var session = FightClimb.Fighter(database, 75, 75, olderArmour);
            if (potions > 0)
            {
                session.Inventory.Set(Potion, potions);
                session.Equipment.TryEquip("combat", EquipmentSlot.Potion, database.FindItem(Potion), session.Inventory);
            }
            Assert.IsTrue(Start(session, style, "rift_eye"), session.Combat.LastMessage);
            return session;
        }

        private bool Start(GameSession session, string style, string foe)
        {
            var area = database.CombatAreas.First(a => a.Enemies.Any(e => e.Id == foe));
            return session.Combat.StartAreaCombat(area, area.Enemies.First(e => e.Id == foe), style);
        }

        private GameSession Load(GameSession session, bool old, double hoursAgo = 9)
        {
            var data = session.ToSaveData(DateTime.UtcNow);
            if (old) data.fightNumbersTold = false;
            data.lastSavedUtcTicks = data.clockMarkUtcTicks = DateTime.UtcNow.AddHours(-hoursAgo).Ticks;
            return GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data)), database);
        }

        private static OfflineReport NineHours(GameSession session) => session.ApplyOfflineProgress(DateTime.UtcNow.AddHours(-9), DateTime.UtcNow);
        private static bool IsTold(GameSession session) => session.LoadNotes.Any(n => n.StartsWith("Fighting takes about as long as gathering now"));

        [Test] public void AFightInArmourThatIsTooOldIsStoppedBeforeTheTimeAwayIsPaid() => Cases.Run(this);
        private void AFightInArmourThatIsTooOldIsStoppedBeforeTheTimeAwayIsPaid([ValueSource(nameof(Styles))] string style)
        {
            var before = Fighting(style, 5);
            long xp = before.Skills.GetXp(style), gold = before.Gold;
            var loaded = Load(before, old: true);
            Assert.IsTrue(IsTold(loaded));
            Assert.IsFalse(loaded.Combat.IsActive);
            var report = NineHours(loaded);
            Assert.IsNull(report.Fight);
            Assert.AreEqual((xp, gold, 5000L), (loaded.Skills.GetXp(style), loaded.Gold, loaded.Inventory.Count(Potion)));
            Assert.AreEqual(before.Equipment.All.Count(), loaded.Equipment.All.Count());
            Assert.AreEqual((style, "your armor is far too weak for it now"), (report.StoppedFight.Style, report.StoppedFight.Why));

            var story = WelcomeStory.For(report, WelcomeSummary.For(report, loaded.Skills, database.FindItem), new WelcomeStory.Facts());
            Assert.AreEqual("Rift Watcher is too hard for you now", story.Headline);
            CollectionAssert.AreEqual(new[] { "You were away for 9 hours. Your fight was stopped, because your armor is far too weak for it now.",
                "You lost nothing there, but you earned nothing either." }, story.Sentences);
        }

        [Test] public void TheFightInsteadCanBeHeldAllNight() => Cases.Run(this);
        private void TheFightInsteadCanBeHeldAllNight([ValueSource(nameof(Styles))] string style)
        {
            var loaded = Load(Fighting(style, 5), old: true);
            NineHours(loaded);
            var (area, enemy) = loaded.Combat.BestHeldFight(style);
            Assert.IsNotNull(enemy);
            Assert.IsTrue(loaded.Combat.StartAreaCombat(area, enemy, style), loaded.Combat.LastMessage);
            Assert.IsNull(loaded.Combat.WhyFightIsLost);
            Assert.AreEqual(CombatAwayStop.StillFighting, NineHours(loaded).Fight.Stop, enemy.Id);
            Assert.Less(enemy.Level, 75);
        }

        [Test] public void AFightThatCanBeHeldGoesOnAndTheNoteComesOnce() => Cases.Run(this);
        private void AFightThatCanBeHeldGoesOnAndTheNoteComesOnce([ValueSource(nameof(Styles))] string style)
        {
            var loaded = Load(Fighting(style, 0), old: true);
            Assert.IsTrue(IsTold(loaded));
            var report = NineHours(loaded);
            Assert.IsNull(report.StoppedFight);
            Assert.Greater(report.Fight.Kills, 0);
            Assert.IsFalse(IsTold(Load(loaded, old: false)), "told once");
        }

        /// <summary>A fall away from the game costs nothing, so a fight that only now and then ends in one goes on.</summary>
        [Test] public void AFightThatLastsAnHourOrMoreIsNotStopped() => Cases.Run(this);
        private void AFightThatLastsAnHourOrMoreIsNotStopped([ValueSource(nameof(Styles))] string style)
        {
            int risky = 0;
            foreach (int older in new[] { 0, 1, 2 })
                foreach (string potion in new[] { "tiny_health_potion", "small_health_potion", "medium_health_potion", Potion })
                {
                    var before = Fighting(style, older, 0);
                    before.Inventory.Set(potion, 20000);
                    before.Equipment.TryEquip("combat", EquipmentSlot.Potion, database.FindItem(potion), before.Inventory);
                    bool weak = before.Combat.PotionTooWeak, soon = before.Combat.EstimatedSecondsToFall < 3600;
                    if (weak && !soon) risky++;
                    string where = $"{style}, {older} sets older, {potion}, falls after {before.Combat.EstimatedSecondsToFall:0} s";
                    long xp = before.Skills.GetXp(style);
                    var loaded = Load(before, old: true);
                    var report = NineHours(loaded);
                    Assert.AreEqual(weak && soon, report.StoppedFight != null, where);
                    if (report.StoppedFight == null) Assert.Greater(loaded.Skills.GetXp(style), xp, where);
                }
            if (style == "melee") Assert.Greater(risky, 0, "the test met a fight with a small risk");
        }

        [Test]
        public void WithoutAPotionASureFallIsStoppedToo()
        {
            var report = NineHours(Load(Fighting("melee", 1, potions: 0), old: true));
            Assert.AreEqual("you have no health potion ready and would fall there", report.StoppedFight.Why);
        }

        [Test]
        public void ADungeonThatGotTooHardIsStopped()
        {
            var session = Fighting("melee", 5);
            session.Combat.Stop();
            var dungeon = database.Dungeons.First(d => d.Id == "void_citadel");
            Assert.IsTrue(session.Combat.StartDungeon(dungeon, "melee"), session.Combat.LastMessage);
            var report = NineHours(Load(session, old: true));
            Assert.AreEqual((dungeon.DisplayName, "your armor is far too weak for it now"), (report.StoppedFight.Name, report.StoppedFight.Why));
            Assert.IsNull(report.Fight);
        }

        /// <summary>How a dungeon goes takes a while to try out. Loading waits for it, so a run that is lost is never paid by accident.</summary>
        [Test]
        public void ADungeonIsStoppedWhenMostRunsAreLostAndOnlyThen()
        {
            int stopped = 0, going = 0;
            foreach (string style in new[] { "melee", "magic" })
            foreach (var dungeon in database.Dungeons.Where(d => d.RecommendedLevel is >= 40 and <= 75))
                foreach (var (older, potion) in new[] { (3, "tiny_health_potion"), (3, "medium_health_potion"), (2, "tiny_health_potion"), (2, null), (1, Potion) })
                {
                    var session = Fighting(style, older, 0);
                    session.Combat.Stop();
                    if (potion != null) session.Inventory.Set(potion, 5000);
                    if (potion != null) session.Equipment.TryEquip("combat", EquipmentSlot.Potion, database.FindItem(potion), session.Inventory);
                    session.Combat.Note(LastAct.DungeonOpenRecord);
                    Assert.IsTrue(session.Combat.StartDungeon(dungeon, style), session.Combat.LastMessage);
                    if (session.Combat.CanBeCrushedHere) continue;
                    int falls = Enumerable.Range(100, 200).Count(luck => session.Combat.PlayOut(dungeon, style, potion == null ? null : database.FindItem(potion), luck, out _).CanFall);
                    if (falls is > 40 and < 160) continue; // could go either way
                    bool isStopped = Load(session, old: true).StoppedFight != null;
                    Assert.AreEqual(falls >= 160, isStopped, $"{style} in {dungeon.Id} with {potion}: {falls} of 200 runs lost in armour {older} sets older");
                    if (isStopped) stopped++; else going++;
                }
            Assert.Greater(stopped, 0);
            Assert.Greater(going, 0);
        }

        [Test]
        public void LaterTheGameStopsNoFightByItself()
        {
            var loaded = Load(Fighting("melee", 5), old: false);
            Assert.IsTrue(loaded.Combat.IsActive, "the player chose it, and the fight page warns");
            Assert.IsNull(NineHours(loaded).StoppedFight);
        }

        [Test]
        public void NewCharactersAndThoseWhoNeverFoughtHearNothing()
        {
            var fresh = GameSession.CreateNew(0, "New", DateTime.UtcNow, database);
            Assert.IsFalse(IsTold(Load(fresh, old: true)), "never fought");
            fresh.Skills.SetXp("melee", 500);
            Assert.IsFalse(IsTold(Load(fresh, old: false)), "made after the change");
            Assert.IsTrue(IsTold(Load(fresh, old: true)));
        }
    }
}
