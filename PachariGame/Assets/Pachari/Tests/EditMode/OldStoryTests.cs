using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Save;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>Saves from the older plans of the story, as they were really played: any amount given, bosses in the old order.</summary>
    public class OldStoryTests
    {
        private const string Hart = "quest.act3.antler_saint", Clock = "quest.act3.clock_king";
        private SkillDatabase database;
        private GameSession session;
        private QuestJournal Quests => session.Quests;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
            session = GameSession.CreateNew(0, "Old", DateTime.UtcNow, database);
            foreach (var skill in database.Skills) session.Skills.SetXp(skill.Id, XpTable.XpForLevel(95));
        }

        private QuestDefinition Quest(string id) => Quests.Definitions.Single(q => q.Id == id);
        private static QuestProgressEntry Claimed(QuestDefinition quest) => new() { id = quest.Id, accepted = true, claimed = true, progress = quest.Goal };

        private void Reload(Action<SaveData> change = null)
        {
            var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow)));
            change?.Invoke(data);
            session = GameSession.FromSave(0, data, database);
        }

        [Test]
        public void ABossLeftBehindEndsNoActAgain()
        {
            // In the four acts the boss of the wood came before the Clock King. Today he ends act 6 and the Clock King act 5.
            string[] done = Quests.Definitions.Where(q => q.IsActFinal && q.Stop < Quest(Clock).Stop).Select(q => q.Id).Append(Hart).ToArray();
            Reload(data =>
            {
                (data.version, data.storyFrom, data.storyPlan) = (16, 0, 0);
                data.quests = done.Select(id => Claimed(Quest(id))).Append(new QuestProgressEntry { id = Clock, accepted = true, progress = 10 }).ToList();
            });
            int act = Quests.CurrentActNumber;
            Assert.AreEqual(7, act);
            Assert.IsTrue(Quests.IsLeftBehind(Quest(Clock)));
            long gold = session.Gold;
            Assert.IsTrue(Quests.TryClaim(Clock), Quests.LastMessage);
            Assert.AreEqual((long)Quest(Clock).GoldReward + Quest(Clock).ActGoldReward, session.Gold - gold, "it still pays all");
            Assert.AreEqual((0, act), (Quests.ActNews, Quests.CurrentActNumber), "no window that act 6 begins now");
            StringAssert.StartsWith($"Rewards claimed for {Quest(Clock).Title}.", Quests.LastMessage);
        }

        [Test] public void WhatWasGivenIsNeverLost() => Cases.Run(this);
        private void WhatWasGivenIsNeverLost([Values(1, 2, 3, 4, 5)] int plan, [NUnit.Framework.Range(0, 9)] int seed)
        {
            var random = new System.Random(seed);
            int written = plan == 1 ? 0 : plan;
            var before = Quests.Definitions.Where(q => StoryBefore.Of(q.Id, written) != null).ToDictionary(q => q.Id, q => StoryBefore.Of(q.Id, written));
            Assert.GreaterOrEqual(before.Count, 3);
            var given = before.ToDictionary(b => b.Key, b => b.Value.Select(p => (p.key, p.count, given: seed == 0 ? p.count : random.Next(0, p.count + 1))).ToArray());
            Reload(data =>
            {
                (data.version, data.storyFrom, data.storyPlan) = (plan == 1 ? 16 : 17, 0, written);
                data.quests = given.Select(g => new QuestProgressEntry
                {
                    id = g.Key, accepted = true, progress = g.Value.Length == 1 ? g.Value[0].given : g.Value.Count(p => p.given == p.count),
                    parts = g.Value.Where(p => p.given > 0).Select(p => new QuestPartEntry { key = p.key, count = p.given }).ToList(),
                }).ToList();
            });
            var told = new Dictionary<string, int[]>();
            foreach (var (id, parts) in given)
            {
                var quest = Quest(id);
                bool all = parts.All(p => p.given == p.count);
                foreach (var part in quest.Parts)
                {
                    int now = Quests.DoneOf(quest, part);
                    var old = parts.FirstOrDefault(p => p.key == part.Key);
                    if (old.key != null) Assert.GreaterOrEqual(now, Math.Min(part.Count, old.given), $"{id} {part.Key}");
                    if (all) Assert.AreEqual(part.Count, now, $"{id} was done: {part.Key}");
                }
                told[id] = quest.Parts.Select(p => Quests.DoneOf(quest, p)).ToArray();
            }
            Reload();
            foreach (var (id, done) in told) CollectionAssert.AreEqual(done, Quest(id).Parts.Select(p => Quests.DoneOf(Quest(id), p)), id + " after the next start");
        }

        /// <summary>
        /// An older game leaves a save alone only when its version is higher than its own. So whoever changes what is saved, or the plan of
        /// the story, counts SaveData.CurrentVersion up and then writes the new numbers here.
        /// The four switches stand here for the same reason. The first three were published on, with save version 34 and online version 15; the enemies that dodge come with save version 36 and online version 19. Whoever turns one off or adds goods from now on raises both numbers in the same commit (SaveData.CurrentVersion, VersionSync.Current), because the published game does not know the new goods. The last 34 here stays (NewAnimals.FirstSaveVersion).
        /// </summary>
        [Test]
        public void ANewPlanOrANewFieldOrASwitchComesWithANewVersion() =>
            Assert.AreEqual((36, 11, 197, animals: true, mauls: true, workGear: true, dodge: true, 34), (SaveData.CurrentVersion, QuestJournal.StoryPlan, typeof(SaveData).GetFields().Count(f => !f.IsStatic),
                NewAnimals.InThisVersion, NewMauls.InThisVersion, NewWorkGear.InThisVersion, EnemiesDodge.InThisVersion, NewAnimals.FirstSaveVersion));

        /// <summary>Version 27 knew no skill that the player shows, and act 1 ended with Ghelbak.</summary>
        [Test]
        public void ASaveOfVersion27LosesNothing()
        {
            session.AddTestGold(4321);
            session.Inventory.AddSilently("pine_logs", 77);
            session.Skills.SetXp("mining", XpTable.XpForLevel(97));
            Quests.Restore(Quests.Definitions.Where(q => q.ActNumber == 1).Select(Claimed), 0);
            Quests.TakeNext();
            session.CardSkill = "cooking";
            string now = JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow));
            StringAssert.Contains($"\"version\":{SaveData.CurrentVersion},", now);
            var old = JsonUtility.FromJson<SaveData>(now);
            (old.version, old.storyPlan) = (27, 9);
            old.quests.RemoveAll(q => q.id == TownHallEndsActOne.QuestId);
            string text = JsonUtility.ToJson(old).Replace(",\"cardSkill\":\"cooking\"", "");
            StringAssert.DoesNotContain("cardSkill", text);

            var before = Quests.GetCompleted().Select(q => q.Id).ToList();
            var (gold, open) = (session.Gold, Quests.Current.Id);
            session = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(text), database);
            Assert.AreEqual((gold, 77L), (session.Gold, session.Inventory.Count("pine_logs")));
            foreach (var skill in database.Skills) Assert.AreEqual(XpTable.XpForLevel(skill.Id == "mining" ? 97 : 95), session.Skills.GetXp(skill.Id), skill.Id);
            CollectionAssert.AreEquivalent(before, Quests.GetCompleted().Select(q => q.Id), "with the Town Hall, which came later");
            Assert.AreEqual((true, 2, 0, open), (Quests.IsActFinished(1), Quests.CurrentActNumber, Quests.ActNews, Quests.Current.Id));
            Assert.AreEqual(("", "mining"), (session.CardSkill, FriendCard.Of(session, database).ShownSkill), "the highest skill");
            var saved = session.ToSaveData(DateTime.UtcNow);
            Assert.AreEqual((SaveData.CurrentVersion, 11), (saved.version, saved.storyPlan));
        }

        /// <summary>Version 28 had other costs in the town, and nobody gave anything to a friend's town.</summary>
        [Test]
        public void ASaveOfVersion28KeepsWhatWasGivenToTheTown()
        {
            session.Town.SetLevel("blacksmith", 2);
            session.Town.SetLevel(TownConditions.Hall, 3);
            session.AddTestGold(777);
            session.Inventory.AddSilently("steel_bar", 55);
            var old = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow)));
            old.version = 28;
            TownDonationEntry Gave(string building, int need, long amount, long of) => new() { building = building, need = need, amount = amount, of = of };
            // Half of the gold and of the 60 steel bars, all 120 silver bars; for the hall a quarter of the ironwood and 45 of 60 crests.
            old.townDonations = new List<TownDonationEntry>
            {
                Gave("blacksmith", 0, 15_000, 30_000), Gave("blacksmith", 1, 30, 60), Gave("blacksmith", 2, 120, 120),
                Gave(TownConditions.Hall, 1, 375, 1500), Gave(TownConditions.Hall, 2, 45, 60),
            };
            string text = JsonUtility.ToJson(old).Replace(",\"goods\":0,\"guests\":0", "").Replace(",\"townHeldGifts\":[]", "").Replace(",\"townTakenGifts\":[]", "");
            foreach (string later in new[] { "\"goods\"", "\"guests\"", "townHeldGifts", "townTakenGifts" }) StringAssert.DoesNotContain(later, text);

            var loaded = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(text), database);
            var town = loaded.Town;
            Assert.AreEqual((2, 3), (town.GetLevel("blacksmith"), town.GetLevel(TownConditions.Hall)));
            Assert.AreEqual((session.Gold, session.Inventory.Count("steel_bar")), (loaded.Gold, loaded.Inventory.Count("steel_bar")));
            var needs = town.NextNeeds("blacksmith");
            Assert.AreEqual((needs[0].Count / 2, needs[1].Count / 2, needs[2].Count), (town.Given("blacksmith", 0), town.Given("blacksmith", 1), town.Given("blacksmith", 2)));
            var hall = town.NextNeeds(TownConditions.Hall);
            Assert.AreEqual((hall[1].Count / 4, 45L), (town.Given(TownConditions.Hall, 1), town.Given(TownConditions.Hall, 2)));
            for (int i = 3; i < hall.Count; i++) Assert.AreEqual(hall[i].Count / 2, town.Given(TownConditions.Hall, i), $"{hall[i].ItemId} is new here: as far as the others were");
            for (int i = 0; i < needs.Count; i++) Assert.AreEqual(0, town.GivenByGuests("blacksmith", i));

            var saved = loaded.ToSaveData(DateTime.UtcNow);
            Assert.AreEqual(SaveData.CurrentVersion, saved.version);
            Assert.AreEqual((0, 0), (saved.townHeldGifts.Count, saved.townTakenGifts.Count));
            var again = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(saved)), database).Town;
            for (int i = 0; i < needs.Count; i++) Assert.AreEqual(town.Given("blacksmith", i), again.Given("blacksmith", i));
            for (int i = 0; i < hall.Count; i++) Assert.AreEqual(town.Given(TownConditions.Hall, i), again.Given(TownConditions.Hall, i));
        }

        /// <summary>In version 29 all companions sat around the fire. Now one sits beside the player, and nobody has chosen it yet.</summary>
        [Test]
        public void ASaveOfVersion29ShowsTheNewestCompanionAtTheCamp()
        {
            foreach (string skill in new[] { "mining", "farming" }) session.Companions.Add(CompanionCatalog.ForSkill(skill));
            var old = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow)));
            old.version = 29;
            string text = JsonUtility.ToJson(old).Replace(",\"companionAtCamp\":\"\"", "");
            StringAssert.DoesNotContain("companionAtCamp", text);
            var loaded = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(text), database);
            Assert.AreEqual(("pet.farming", 2), (loaded.Companions.AtCamp?.Id, loaded.Companions.FoundCount));
            Assert.AreEqual("", loaded.ToSaveData(DateTime.UtcNow).companionAtCamp, "still not chosen, so the next one found sits there");
        }
    }
}
