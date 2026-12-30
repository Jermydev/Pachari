using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Skills;
using Pachari.UI;
using UnityEditor;

namespace Pachari.Tests
{
    public class TitleTests
    {
        private SkillDatabase database;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
        }

        private GameSession New() => GameSession.CreateNew(0, "Titles", DateTime.UtcNow, database);

        [Test]
        public void TheListHasEverySetTitleAndAboutThirtyOthersEachWithAPicture()
        {
            var all = TitleCatalog.For(database).All;
            var sets = ItemSetCatalog.Build(database).Where(s => s.Title != null).ToList();
            CollectionAssert.AreEquivalent(sets.Select(s => s.Title), all.Where(t => t.IsFromSet).Select(t => t.Name));
            Assert.That(all.Count(t => !t.IsFromSet && !t.IsFromGoal), Is.InRange(30, 50));
            Assert.AreEqual(database.Skills.Count, all.Count(t => t.IsFromGoal), "one for level 50 in each skill");
            Assert.AreEqual(all.Count, all.Select(t => t.Id).Distinct().Count(), "ids");
            Assert.AreEqual(all.Count, all.Select(t => t.Name).Distinct().Count(), "names");
            foreach (var title in all)
            {
                Assert.IsNotEmpty(title.How, title.Id);
                Assert.IsFalse(title.Id.Contains('|'), title.Id);
                Assert.IsNotNull(MainScreenController.TitlePicture(title, database), $"{title.Id} needs a picture: {title.Picture}");
            }
            var longest = all.OrderByDescending(t => t.Id.Length).Take(4).Select(t => t.Id).ToList();
            Assert.LessOrEqual(TitleCatalog.Write(longest[0], longest.Skip(1)).Length, TitleCatalog.LongestText);
        }

        [Test]
        public void ALevelOf99GivesItsTitleForGoodAndTheFirstCheckIsQuiet()
        {
            var session = New();
            var news = new List<string>();
            session.Titles.Unlocked += list => news.AddRange(list.Select(t => t.Name));
            session.Skills.SetXp("mining", XpTable.XpForLevel(99));
            session.Titles.Check();
            Assert.IsTrue(session.Titles.IsEarned("skill.mining"));
            Assert.IsEmpty(news, "what a profile had already is not announced");
            session.Skills.SetXp("fishing", XpTable.XpForLevel(99));
            session.Titles.Check();
            CollectionAssert.AreEqual(new[] { "Master Angler" }, news);
            session.Skills.SetXp("fishing", XpTable.XpForLevel(98));
            session.Titles.Check();
            Assert.IsTrue(session.Titles.IsEarned("skill.fishing"), "earned is earned");
            Assert.AreEqual(1, news.Count);
        }

        [Test]
        public void OnlyEarnedTitlesCanBeShownAndThreeBadgesAtMost()
        {
            var titles = New().Titles;
            Assert.IsFalse(titles.Choose("skill.mining"));
            Assert.AreEqual("", titles.Shown);
            var session = New();
            foreach (string id in new[] { "mining", "fishing", "cooking", "magic" }) session.Skills.SetXp(id, XpTable.XpForLevel(99));
            session.Titles.Check();
            Assert.IsTrue(session.Titles.Choose("skill.mining"));
            Assert.IsTrue(session.Titles.ToggleBadge("skill.fishing"));
            Assert.IsTrue(session.Titles.ToggleBadge("skill.cooking"));
            Assert.IsTrue(session.Titles.ToggleBadge("skill.magic"));
            Assert.IsFalse(session.Titles.ToggleBadge("skill.mining"), "three at most");
            Assert.IsFalse(session.Titles.ToggleBadge("skill.defence"), "not earned");
            Assert.AreEqual("skill.mining|skill.fishing|skill.cooking|skill.magic", session.Titles.Shown);

            var loaded = GameSession.FromSave(0, session.ToSaveData(DateTime.UtcNow), database);
            Assert.AreEqual(session.Titles.Shown, loaded.Titles.Shown);
            Assert.IsTrue(loaded.Titles.ToggleBadge("skill.fishing"));
            Assert.IsTrue(loaded.Titles.Choose(null));
            Assert.AreEqual("|skill.cooking|skill.magic", loaded.Titles.Shown);

            var data = session.ToSaveData(DateTime.UtcNow);
            data.titlesEarned = null; data.badgesShown = null; data.titleShown = null;
            var old = GameSession.FromSave(0, data, database);
            Assert.AreEqual("", old.Titles.Shown);
            old.Titles.Check();
            Assert.IsTrue(old.Titles.IsEarned("skill.mining"), "worked out again for an older save");
            data.titleShown = "skill.defence";
            data.badgesShown = new List<string> { "made.up", "skill.defence" };
            Assert.AreEqual("", GameSession.FromSave(0, data, database).Titles.Shown);
        }

        /// <summary>Two achievements for companions are gone. Who has them loads without them and keeps the gold, and their titles go on by themselves.</summary>
        [Test]
        public void TheTitlesOfCompanionsOutliveTheirAchievements()
        {
            foreach (string id in new[] { "pet_5", "pet_all" }) Assert.IsNull(AchievementCatalog.Find(id), id);
            GameSession With(int companions, Action<Pachari.Save.SaveData> change = null)
            {
                var data = New().ToSaveData(DateTime.UtcNow);
                data.companionsFound = CompanionCatalog.All.Take(companions).Select(c => c.Id).ToList();
                change?.Invoke(data);
                var loaded = GameSession.FromSave(0, data, database);
                loaded.Titles.Check();
                return loaded;
            }
            foreach (var (companions, friend, leader) in new[] { (4, false, false), (5, true, false), (CompanionCatalog.All.Count - 1, true, false), (CompanionCatalog.All.Count, true, true) })
            {
                var titles = With(companions).Titles;
                Assert.AreEqual((friend, leader), (titles.IsEarned("feat.pet_5"), titles.IsEarned("feat.pet_all")), $"{companions} companions");
            }
            var before = With(CompanionCatalog.All.Count, data =>
            {
                data.gold = 123456;
                data.achievementsEarned = new List<string> { "pet_1", "pet_5", "pet_all" };
                data.titlesEarned = new List<string> { "feat.pet_5", "feat.pet_all" };
                data.titleShown = "feat.pet_all";
                data.badgesShown = new List<string> { "feat.pet_5" };
            });
            Assert.AreEqual(123456, before.Gold);
            Assert.AreEqual("Pack Leader", before.Titles.Chosen.Name);
            Assert.AreEqual("feat.pet_all|feat.pet_5", before.Titles.Shown);
            CollectionAssert.AreEqual(new[] { "pet_1" }, before.Achievements.Earned);
        }

        [Test]
        public void OnlyNamesFromTheListAreEverRead()
        {
            var catalog = TitleCatalog.For(database);
            var (title, badges) = catalog.Read("<b>Rude words</b>|skill.mining|skill.mining|nonsense|skill.fishing|skill.cooking|skill.magic");
            Assert.IsNull(title);
            CollectionAssert.AreEqual(new[] { "skill.mining", "skill.fishing", "skill.cooking" }, badges.Select(b => b.Id));
            Assert.AreEqual("Master Miner", catalog.Read("skill.mining").title.Name);
            foreach (string odd in new[] { null, "", "|||||", "skill.mining:" }) Assert.DoesNotThrow(() => catalog.Read(odd));
        }
    }
}
