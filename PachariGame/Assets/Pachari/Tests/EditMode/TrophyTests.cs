using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Save;
using Pachari.Skills;
using Pachari.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>Trophies: where they come from, putting them up and taking them down, and that a save keeps the choice.</summary>
    public class TrophyTests
    {
        private SkillDatabase database;
        [SetUp] public void SetUp() { database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset"); database.ClearIndex(); }
        private GameSession New() => GameSession.CreateNew(0, "Trophies", DateTime.UtcNow, database);
        private GameSession Loaded(GameSession session) =>
            GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow))), database);

        [Test]
        public void EveryTrophyHasANameAWayToEarnItAndAPicture()
        {
            var all = TrophyCatalog.For(database).All;
            CollectionAssert.AllItemsAreUnique(all.Select(t => t.Id));
            CollectionAssert.AllItemsAreUnique(all.Select(t => t.Name).Where(n => n != StoryNames.Unknown));
            foreach (var trophy in all)
            {
                Assert.IsNotEmpty(trophy.Name, trophy.Id);
                Assert.IsNotEmpty(trophy.How, trophy.Id);
                Assert.IsFalse(trophy.Id.Contains('|'), trophy.Id);
                Assert.IsFalse((trophy.Name + trophy.How).IndexOfAny(new[] { '\u2013', '\u2014' }) >= 0, trophy.Id);
                Assert.IsNotNull(MainScreenController.PictureOf(trophy.Picture, database), $"{trophy.Id} needs a picture: {trophy.Picture}");
            }
            foreach (string kind in new[] { "dungeon.", "raid.", "skill.", "set.", "feat.", "tower.", "book." }) Assert.IsTrue(all.Any(t => t.Id.StartsWith(kind)), kind);
            Assert.AreEqual(database.Dungeons.Count, all.Count(t => t.Id.StartsWith("dungeon.")), "one for each dungeon");
            Assert.AreEqual(database.Skills.Count, all.Count(t => t.Id.StartsWith("skill.")), "one for each skill");
            Assert.AreEqual(12 + Stories.All.Count, all.Count(t => t.Id.StartsWith("set.")), "the big sets and the stories");
            var longest = all.OrderByDescending(t => t.Id.Length).Take(Trophies.Places.Count).ToList();
            Assert.LessOrEqual(TrophyCatalog.Write(longest).Length, TrophyCatalog.LongestText);
        }

        [Test]
        public void EachKindIsEarnedByItsDeed()
        {
            var session = New();
            var trophies = session.Trophies;
            Assert.AreEqual(0, trophies.EarnedCount);
            Trophy Of(string id) => trophies.Catalog.Find(id);
            void Earns(string id, Action deed)
            {
                Assert.IsFalse(trophies.IsEarned(Of(id)), id);
                deed();
                session.Titles.Check();
                Assert.IsTrue(trophies.IsEarned(Of(id)), id);
            }
            string dungeon = database.Dungeons[0].Id;
            Earns("dungeon." + dungeon, () => session.Combat.Records[dungeon] = 1);
            Earns("skill.mining", () => session.Skills.SetXp("mining", XpTable.XpForLevel(99)));
            session.Skills.SetXp("mining", XpTable.XpForLevel(98)); // a fall in a fight takes no trophy away
            Assert.IsTrue(trophies.IsEarned(Of("skill.mining")));
            Earns("set.companions", () =>
            {
                foreach (var pet in CompanionCatalog.All) session.Companions.Add(pet);
                session.ItemSets.Check();
                Assert.IsFalse(trophies.IsEarned(Of("set.companions")), "it comes with the reward");
                session.ItemSets.Claim("companions");
            });
            Assert.AreEqual(3, trophies.EarnedCount);
        }

        [Test]
        public void NothingStandsAtTheCampUntilThePlayerPutsItThere()
        {
            var session = New();
            var trophies = session.Trophies;
            foreach (var dungeon in database.Dungeons) session.Combat.Records[dungeon.Id] = 1;
            Assert.AreEqual("", trophies.Shown);
            Trophy first = trophies.Catalog.Find("dungeon." + database.Dungeons[0].Id), second = trophies.Catalog.Find("dungeon." + database.Dungeons[1].Id);
            Assert.IsFalse(trophies.Put(0, trophies.Catalog.Find("skill.mining")), "not earned");
            Assert.IsFalse(trophies.Put(0, null));
            Assert.IsFalse(trophies.Put(3, first), "no such place");
            int changes = 0;
            trophies.Changed += () => changes++;
            Assert.IsTrue(trophies.Put(0, first));
            Assert.IsTrue(trophies.Put(2, second));
            Assert.AreEqual($"{first.Id}||{second.Id}", trophies.Shown);
            Assert.IsTrue(trophies.Put(1, first), "it moves");
            Assert.AreEqual(((Trophy)null, first, second), (trophies.At(0), trophies.At(1), trophies.At(2)));

            var back = Loaded(session);
            Assert.AreEqual(trophies.Shown, back.Trophies.Shown);
            Assert.AreSame(first, back.Trophies.At(1));
            back.Trophies.TakeDown(1);
            back.Trophies.TakeDown(1);
            back.Trophies.TakeDown(2);
            Assert.AreEqual("", back.Trophies.Shown);
            Assert.AreEqual("", Loaded(back).Trophies.Shown);
            Assert.AreEqual(3, changes);
        }

        [Test]
        public void AnOldSaveHasEmptyPlacesAndAnOddOneIsRead()
        {
            var old = GameSession.FromSave(0, new SaveData { profileName = "Old", version = 14, campTrophies = null }, database);
            Assert.AreEqual("", old.Trophies.Shown);
            var odd = GameSession.FromSave(0, new SaveData { profileName = "Odd", campTrophies = "skill.mining|made up|skill.mining|raid.mirejaw" }, database);
            Assert.AreEqual("skill.mining||", odd.Trophies.Shown, "known ones only, each once, no fourth place");
            foreach (string text in new[] { null, "", "|||||||", "<b>rude</b>" })
                Assert.IsTrue(TrophyCatalog.For(database).Read(text).All(t => t == null));
        }

        [Test]
        public void ANewTrophyIsToldOnceAndWhatAProfileHadIsNot()
        {
            var session = New();
            session.Combat.Records[database.Dungeons[0].Id] = 1;
            var told = new List<string>();
            session.Trophies.Earned += list => told.AddRange(list.Select(t => t.Id));
            session.Trophies.Check();
            Assert.IsEmpty(told);
            session.Combat.Records[database.Dungeons[1].Id] = 1;
            session.Trophies.Check();
            session.Trophies.Check();
            CollectionAssert.AreEqual(new[] { "dungeon." + database.Dungeons[1].Id }, told);
        }

        [Test]
        public void TheCampDrawsWhatIsPutUpAndNothingElse()
        {
            var props = new CampProps();
            int Drawn() => props.Behind.childCount + props.Front.childCount;
            props.SetTrophies("", database);
            Assert.AreEqual(0, Drawn());
            props.SetTrophies("skill.mining||raid.mirejaw", database);
            Assert.AreEqual((1, 1), (props.Behind.childCount, props.Front.childCount));
            foreach (var picture in props.Behind.Query<Image>().ToList().Concat(props.Front.Query<Image>().ToList())) Assert.IsNotNull(picture.image);
            props.SetTrophies("|skill.mining|", database);
            Assert.AreEqual(1, Drawn());
            props.SetTrophies(null, database);
            Assert.AreEqual(0, Drawn());
        }

        [Test]
        public void CompanionsSitAtTheFireAsLongAsThereIsRoom()
        {
            var session = New();
            var props = new CampProps();
            List<string> Seen() => props.Front.Children().Select(e => e.name).ToList();
            props.SetPets(session.Companions, _ => false);
            Assert.IsEmpty(Seen(), "none found yet");
            Assert.GreaterOrEqual(CampProps.MostPets, CompanionCatalog.All.Count, "alone there is room for all of them");
            foreach (var pet in CompanionCatalog.All) session.Companions.Add(pet);
            props.SetPets(session.Companions, _ => false);
            CollectionAssert.AreEquivalent(CompanionCatalog.All.Select(p => "camp-" + p.Id), Seen());
            foreach (var element in props.Front.Children())
            {
                Assert.IsNotNull(element.Query<Image>().ToList().Last().image, element.name);
                Assert.IsNotEmpty(element.tooltip);
            }
            // With friends in front there are fewer places: the newest ones stay.
            props.SetPets(session.Companions, _ => true);
            var left = Seen();
            Assert.That(left.Count, Is.InRange(8, CompanionCatalog.All.Count - 1));
            CollectionAssert.AreEquivalent(CompanionCatalog.All.Skip(CompanionCatalog.All.Count - left.Count).Select(p => "camp-" + p.Id), left);
            props.SetPets(null, _ => false);
            Assert.IsEmpty(Seen());
        }

        [Test]
        public void ACompanionAtTheFireIsAsBigAsItHasGrown()
        {
            var session = New();
            var pet = CompanionCatalog.ForSkill("hunting");
            session.Companions.Add(pet);
            var props = new CampProps();
            Texture Shown() => props.Front.Q("camp-" + pet.Id).Query<Image>().ToList().Last().image;
            props.SetPets(session.Companions, _ => false);
            Assert.AreSame(CompanionArt.Icon(pet), Shown());
            var data = session.ToSaveData(DateTime.UtcNow);
            data.companionGrowth.Add(new ItemCountEntry { id = pet.Id, count = CompanionGrowth.GrownHours * 3600 });
            props.SetPets(GameSession.FromSave(0, data, database).Companions, _ => false);
            Assert.AreSame(CompanionArt.Icon(pet, CompanionGrowth.Grown), Shown());
        }
    }
}
