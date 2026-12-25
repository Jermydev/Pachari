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
    /// <summary>The whole story through the real window, with a player who reads some pages, leaves others and closes the game in the middle of a leaf.</summary>
    public class StoryWindowTests : PageTests
    {
        private GameSession session;
        private System.Random dice;
        private readonly List<string> turned = new(), log = new();
        private readonly HashSet<string> cut = new();

        private void Take(GameSession s)
        {
            session = s;
            s.Quests.TowerFloor = () => 99;
            s.Quests.FullCauldrons = () => 1;
            Call("Bind", s);
            Set("bankRow", null); // nothing is laid out, see EveryPageTests
            s.Quests.TakeNext();
        }

        private void Reopen() => Take(GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow))), database));

        private string Above => root.Q("act-ending").Q<Label>(className: "pet-gift__eyebrow").text + "|" + root.Q("act-ending").Q<Label>(className: "pet-gift__title").text;

        // Turns the leaves of the window that is open; sometimes the game is closed before one is turned.
        private void ReadAll()
        {
            for (int i = 0; root.Q("act-ending") != null; i++)
            {
                Assert.Less(i, 40);
                if (Get("flint") != null) Call("CloseActEnding"); // the rest of the page
                string leaf = Above;
                CheckNotTooEarly(leaf);
                if (dice.Next(8) == 0) { cut.Add(leaf); log.Add("CLOSED at " + leaf); Reopen(); Assert.IsNull(root.Q("act-ending"), "the window of the profile before"); return; }
                Call("CloseActEnding");
                turned.Add(leaf);
                log.Add(leaf);
            }
        }

        private void CheckNotTooEarly(string leaf)
        {
            string title = leaf.Split('|')[1];
            if (session.Fire.All.FirstOrDefault(p => p.Title == title && leaf.StartsWith(p.Kind.ToUpperInvariant())) is { } page) Assert.IsTrue(session.Fire.HasCome(page), leaf);
        }

        private void Work(QuestDefinition quest)
        {
            var q = session.Quests;
            void Win(string enemy, string style, int times) { for (int i = 0; i < times; i++) q.RecordEnemyDefeat(enemy, style); }
            if (quest.Objective == QuestObjectiveKind.SkillActions) q.RecordAction(database.Get(quest.SkillId).Actions[0], quest.Goal);
            else if (quest.Objective == QuestObjectiveKind.EnemyDefeats) Win(string.IsNullOrEmpty(quest.TargetEnemyId) ? "goblin_scout" : quest.TargetEnemyId, "melee", quest.Goal);
            foreach (var part in quest.Parts)
            {
                int left = q.LeftOf(quest, part);
                if (left <= 0) continue;
                if (part.Kind == QuestPartKind.Defeat) Win(part.TargetId.Length > 0 ? part.TargetId : "stellar_colossus", part.Style.Length > 0 ? part.Style : "magic", left);
                if (part.Kind == QuestPartKind.Building) session.Town.SetLevel(part.TargetId, part.Count);
                if (part.Kind != QuestPartKind.Bring) continue;
                session.Inventory.Add(part.TargetId, left);
                q.HandOver(quest.Id);
            }
        }

        [Test] public void EveryPageIsToldOnceInItsOrderWhateverThePlayerDoes() => Cases.Run(this);
        private void EveryPageIsToldOnceInItsOrderWhateverThePlayerDoes([NUnit.Framework.Range(1, 4)] int seed)
        {
            dice = new System.Random(seed);
            turned.Clear(); log.Clear(); cut.Clear();
            int readers = seed % 4; // 0 reads nothing by himself, 3 reads everything at once
            var first = GameSession.CreateNew(0, "Walker", DateTime.UtcNow, database).WithoutPetLuck();
            foreach (var skill in database.Skills) first.Skills.SetXp(skill.Id, XpTable.XpForLevel(99));
            Take(first);
            Call("ShowActEnding"); Call("ShowBeginning");
            Assert.IsNull(root.Q("act-ending"), "nothing opens away from the board");
            Call("ShowQuests");
            Call("ShowActEnding"); Call("ShowBeginning");
            Assert.IsNotNull(root.Q("act-ending"), "the beginning of the story");
            ReadAll();
            for (int step = 0; !session.Quests.IsAllDone; step++)
            {
                Assert.Less(step, 400);
                Call("ShowQuests");
                Call("ShowBeginning");
                ReadAll();
                for (int tries = 0; session.Quests.LastActWaits; tries++)
                {
                    Assert.Less(tries, 60, string.Join("\n", log));
                    Call("ShowQuests"); Call("ShowActEnding"); Call("ShowBeginning");
                    Assert.IsNull(root.Q("act-ending"), "the last act does not open by itself");
                    Call("OpenFireSign");
                    ReadAll();
                }
                var open = session.Quests.GetActiveOrAvailable().ToList();
                var quest = open[dice.Next(open.Count)];
                Work(quest);
                Call("ShowQuests");
                Assert.IsTrue(session.Quests.TryClaim(quest.Id), $"{quest.Id}: {session.Quests.LastMessage}");
                log.Add("claimed " + quest.Id);
                if (quest.IsActFinal && quest.ActNumber == 1)
                {
                    session.Companions.GiveFree();
                    Call("ShowPetGift");
                    Assert.IsNull(root.Q("pet-gift"), "the story comes before the companion");
                    var data = session.ToSaveData(DateTime.UtcNow);
                    data.companionFree = "nobody";
                    Take(GameSession.FromSave(0, data, database));
                    Call("ShowQuests");
                }
                for (int tries = 0; session.Quests.ActNews > 0; tries++)
                {
                    Assert.Less(tries, 60, string.Join("\n", log));
                    Assert.IsNull(session.Fire.Waiting, "the window of the act brings the pages");
                    Call("ShowActEnding");
                    Assert.IsNotNull(root.Q("act-ending"));
                    ReadAll();
                }
                while (session.Fire.Waiting is { } page && dice.Next(4) < readers) { Call("ReadFire", page); ReadAll(); }
                foreach (string item in session.Inventory.Slots.ToList()) if (!session.Equipment.All.Any(e => e.itemId == item)) session.Inventory.Set(item, 0);
            }
            while (session.Fire.Waiting is { } rest) { Call("ReadFire", rest); ReadAll(); }
            string all = string.Join("\n", log);
            var pages = session.Fire.All.Select(p => $"{p.Kind.ToUpperInvariant()}|{p.Title}").ToList();
            var told = turned.Where(pages.Contains).ToList();
            CollectionAssert.AreEquivalent(pages, told, "each page once\n" + all);
            CollectionAssert.AreEqual(pages, told, "in the order of the story\n" + all);
            string Title(int act) => session.Quests.Definitions.First(q => q.ActNumber == act).ActTitle;
            for (int act = 1; act <= 12; act++)
            {
                string end = $"ACT {act} FINISHED|{Title(act)}", begin = $"ACT {act}|{Title(act)}";
                int ended = turned.IndexOf(end);
                Assert.GreaterOrEqual(ended, 0, end);
                Assert.GreaterOrEqual(turned.IndexOf(begin), 0, begin);
                foreach (var page in session.Fire.All.Where(p => p.Act == act))
                {
                    int at = turned.IndexOf($"{page.Kind.ToUpperInvariant()}|{page.Title}");
                    if (page.IsAtEnd) Assert.Greater(at, ended, page.Title + "\n" + all); else Assert.Less(at, ended, page.Title + "\n" + all);
                }
            }
            Assert.AreEqual(0, session.Quests.ActNews);
            Reopen();
            Assert.IsNull(session.Fire.Waiting);
            Call("ShowQuests"); Call("ShowActEnding"); Call("ShowBeginning");
            Assert.IsNull(root.Q("act-ending"), "nothing comes twice");
        }

        /// <summary>Every text that stands on a page of the story, looked at as the player sees it.</summary>
        [Test]
        public void NoLabelOfTheStoryShowsAStarOfTheWriter()
        {
            var data = GameSession.CreateNew(0, "Reader", DateTime.UtcNow, database).ToSaveData(DateTime.UtcNow);
            var story = StoryQuests.Build();
            var bad = new HashSet<string>();
            void Look(string where) { foreach (var label in root.Query<Label>().ToList()) if (label.text != null && label.text.Contains('*')) bad.Add($"{where}: {label.text.Substring(0, Math.Min(120, label.text.Length))}"); }
            foreach (var quest in story)
            {
                data.quests = story.TakeWhile(q => q.Id != quest.Id).Select(q => new QuestProgressEntry { id = q.Id, accepted = true, claimed = true, progress = q.Goal }).ToList();
                data.companionFree = "nobody";
                Take(GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data)), database));
                Call("ShowQuests");
                foreach (QuestJournalView view in Enum.GetValues(typeof(QuestJournalView))) { Call("SetQuestView", view); Look($"{quest.Id} {view}"); }
            }
            Assert.IsEmpty(bad, string.Join("\n", bad));
        }

        [Test]
        public void AnotherProfileClosesTheWindowAndNothingOfItCountsAsRead()
        {
            dice = new System.Random(1);
            var data = GameSession.CreateNew(0, "First", DateTime.UtcNow, database).ToSaveData(DateTime.UtcNow);
            data.quests = StoryQuests.Build().Where(q => q.ActNumber <= 6).Select(q => new QuestProgressEntry { id = q.Id, accepted = true, claimed = true, progress = q.Goal }).ToList();
            data.companionFree = "nobody";
            Take(GameSession.FromSave(0, data, database));
            var one = session;
            one.Quests.RestoreActNews(6);
            Call("ShowQuests");
            Call("ShowActEnding");
            Assert.IsNotNull(root.Q("act-ending"));
            var second = GameSession.CreateNew(1, "Second", DateTime.UtcNow, database);
            Take(second);
            Assert.IsNull(root.Q("act-ending"));
            Assert.AreEqual(6, one.Quests.ActNews);
            Assert.IsNotEmpty(one.Fire.UnreadBeforeEndOf(6));
            Assert.IsEmpty(second.Fire.All.Where(second.Fire.WasSeen));
            Call("ShowQuests");
            Call("ShowBeginning");
            Assert.IsNotNull(root.Q("act-ending"), "the second profile begins its own story");
        }

        [Test]
        public void NoStarOfTheWriterIsLeftInAText()
        {
            var bad = new List<string>();
            void Look(string where, string text)
            {
                foreach (string paragraph in BookText.Paragraphs(text ?? ""))
                {
                    if (paragraph.Contains('*') && paragraph.Contains(StoryName.Token)) bad.Add($"{where}: beside a name: {paragraph}");
                    if (paragraph.Contains('*') && BookText.Marked(paragraph).Contains('*')) bad.Add($"{where}: {paragraph}");
                }
            }
            var story = StoryQuests.Build();
            foreach (var q in story) { Look(q.Id, q.Description); Look(q.Id + " opening", q.ActOpening); Look(q.Id + " end", q.ActEnding); foreach (string t in new[] { q.Title, q.ActTitle }) if (t.Contains('*')) bad.Add(t); }
            foreach (var p in FireScenes.All) { Look(p.title, p.text); if (p.title.Contains('*')) bad.Add(p.title); }
            foreach (var p in PeoplePages.All) Look(p.id + p.afterAct, p.text);
            foreach (var p in Stories.All.SelectMany(x => x.Pages)) if (p.Text.Contains('*')) Look(p.Id, p.Text);
            foreach (string id in MonsterTexts.Ids) if (MonsterTexts.Of(id).Contains('*')) bad.Add(id);
            foreach (var t in LaterTexts.All) if (t.text.Contains('*')) bad.Add(t.id);
            Assert.IsEmpty(bad, string.Join("\n", bad));
        }
    }
}
