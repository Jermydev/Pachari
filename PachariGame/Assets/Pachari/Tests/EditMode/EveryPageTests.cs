using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Skills;
using Pachari.UI;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>
    /// Opens every page of the real screen as a click does. Once every skill but Alchemy failed to open as long as nobody had looked
    /// at the page of Alchemy, and it was found by chance. An exception or an error in the console fails these tests by itself.
    /// </summary>
    public class EveryPageTests : PageTests
    {
        private void Open(SkillDefinition skill)
        {
            Call("Select", skill);
            Due(16);
            if (skill.Id != "defence") Assert.AreEqual(skill.DisplayName, root.Q<Label>("detail-name").text); // Defense stands on the page of the class
            var cauldrons = root.Q("cauldron-panel");
            Assert.AreEqual(skill.Id == Cauldrons.SkillId, cauldrons != null && cauldrons.style.display != DisplayStyle.None, $"{skill.Id}: the cauldrons stand on the page of Alchemy only");
        }

        [Test] public void EverySkillOpensAfterEveryOther() => Cases.Run(this);
        private void EverySkillOpensAfterEveryOther([Values(1, 45, 99)] int level)
        {
            Play(level, level > 1);
            var skills = database.Skills.Where(s => s != null).ToList();
            foreach (var first in skills)
                foreach (var then in skills)
                {
                    Open(first);
                    Open(then);
                }
        }

        [Test]
        public void EveryRecipeAndEveryTabOfACraftOpens([Values(1, 99)] int level)
        {
            Play(level, level > 1);
            foreach (var skill in database.Skills.Where(s => s.Group == SkillGroup.Crafting))
            {
                Open(skill);
                foreach (var recipe in skill.Actions.Where(a => a != null))
                {
                    Call("SelectCraftingRecipe", recipe);
                    Call("BuildActionCards");
                    Due(16);
                }
            }
        }

        [Test]
        public void TheCauldronsShowEveryState()
        {
            var session = Play(99, true);
            foreach (string step in new[] { "up.alchemy.cauldron.1", "up.alchemy.cauldron.2" }) session.Tools.Grant(ToolUpgrades.Find(database, step), database);
            Open(database.Get(Cauldrons.SkillId));
            var recipe = database.FindAction("alchemy.batch_large_health_potion");
            Call("SelectCraftingRecipe", recipe);
            Assert.AreEqual(CauldronAnswer.Done, session.Cauldrons.Fill(0, recipe, 10));
            session.Cauldrons.Tick(1e6, false); // ready, with its message
            Assert.AreEqual(CauldronAnswer.Done, session.Cauldrons.Fill(1, recipe, 100));
            Call("RefreshCauldrons");
            var texts = root.Q("cauldron-panel").Query<Button>().ToList().Select(b => b.text).ToList();
            foreach (string text in new[] { "Collect", "Again", "Take out", "In the shop" }) CollectionAssert.Contains(texts, text);
            Assert.IsTrue(texts.Any(t => t.StartsWith("Fill with")), string.Join(", ", texts));
            Open(database.Get("mining"));
            Assert.AreEqual(CauldronAnswer.Done, session.Cauldrons.Collect(0), "from another page as well");
            session.Cauldrons.Tick(1e6, false);
            Open(database.Get(Cauldrons.SkillId));
        }

        [Test]
        public void TheWholeStoryOpensInItsWindowsAndInTheJournal()
        {
            var data = GameSession.CreateNew(0, "Reader <b>", DateTime.UtcNow, database).ToSaveData(DateTime.UtcNow);
            data.quests = StoryQuests.Build().Select(q => new Pachari.Save.QuestProgressEntry { id = q.Id, accepted = true, claimed = true, progress = q.Goal }).ToList();
            data.companionFree = "nobody"; // the choice of the first companion comes before the end of act 1
            var session = GameSession.FromSave(0, data, database);
            Call("Bind", session);
            // Turns every leaf of the window and says what stood above each.
            List<string> Read(string what)
            {
                var read = new List<string>();
                for (var texts = root.Q("act-ending-texts"); texts != null; texts = root.Q("act-ending-texts"))
                {
                    Assert.AreEqual(1, root.Query("act-ending").ToList().Count, what);
                    Assert.Greater(texts.Query<Label>().ToList().Sum(l => l.text.Length), 60, what);
                    if (Get("flint") != null) Call("CloseActEnding"); // the rest of the page
                    read.Add(root.Q("act-ending").Q<Label>(className: "pet-gift__title").text);
                    bool more = root.Q<Button>("act-ending-close").text == "Read on";
                    Call("CloseActEnding");
                    Assert.AreEqual(more, root.Q("act-ending") != null, $"{what}: only the last leaf closes the window");
                }
                Assert.IsNotEmpty(read, $"{what} did not open");
                return read;
            }
            string Title(int act) => session.Quests.Definitions.First(q => q.ActNumber == act).ActTitle;
            Set("bankRow", null); // nothing is laid out here, so no button can be reached, and that would count as an open window
            var fire = session.Fire;
            int last = session.Quests.Definitions.Max(q => q.ActNumber);
            for (int act = 1; act <= last; act++)
            {
                session.Quests.RestoreActNews(act);
                Call("ShowActEnding");
                // Nothing was read yet: the pages of the act, its end, what belongs to that, and the next beginning with its pages.
                var order = fire.All.Where(p => p.Act == act && !p.IsAtEnd && !p.IsAtBeginning).Select(p => p.Title).Append(Title(act)).Concat(fire.AtEndOf(act).Select(p => p.Title));
                order = act == last ? order.Append("The End of the Story") : order.Append(Title(act + 1)).Concat(fire.AtBeginningOf(act + 1).Select(p => p.Title));
                CollectionAssert.AreEqual(order, Read($"the end of act {act}"));
                Assert.AreEqual(0, session.Quests.ActNews);
            }
            Assert.IsNull(fire.Waiting, "all of them were read on the way");
            foreach (var page in fire.All) { Call("ReadFire", page); CollectionAssert.AreEqual(new[] { page.Title }, Read(page.Title)); }
            var tab = typeof(MainScreenController).GetNestedType("JournalTab", Hidden);
            foreach (var each in Enum.GetValues(tab)) Call("ShowJournal", each);
            for (int act = 1; act <= last; act++)
            {
                Call("ShowJournal", Enum.Parse(tab, "Stories"));
                Set("storyShown", "main-story");
                Set("storyAct", act);
                Call("DrawJournal");
                Assert.IsNotNull(root.Q("act-" + act), $"act {act} in the journal");
                CollectionAssert.AreEqual(fire.All.Where(p => p.Act == act).Select(p => p.Id), root.Query(className: "fire-page").ToList().Select(p => p.name), "each page stands in its place, to read again");
            }
            Call("ShowJournal", Enum.Parse(tab, "People"));
            Assert.Greater(session.People.Met.Count(), 5);
            foreach (var person in session.People.Met) { Set("personShown", person.Id); Call("DrawJournal"); }
            Call("ShowQuests");
            foreach (QuestJournalView view in Enum.GetValues(typeof(QuestJournalView))) Call("SetQuestView", view);
        }

        [Test]
        public void ThePrologueIsReadLeafByLeafOrSkippedAndStandsInTheJournal([Values(false, true)] bool skip)
        {
            var session = GameSession.CreateNew(0, "New", DateTime.UtcNow, database);
            Call("Bind", session);
            Set("bankRow", null);
            Call("ShowPrologue");
            foreach (var (title, text) in StoryTexts.Prologue)
            {
                Assert.AreEqual(title, root.Q("act-ending").Q<Label>(className: "pet-gift__title").text);
                Assert.IsTrue(root.Q("act-ending-texts").Query<Label>().ToList().Any(l => text.Contains(l.text)), title);
                bool last = title == StoryTexts.Prologue[^1].title;
                Assert.AreEqual(!last, root.Q<Button>("prologue-skip") != null);
                if (skip) { Call("SkipPrologue"); break; }
                Assert.AreEqual(last ? "Begin" : "Read on", root.Q<Button>("act-ending-close").text);
                Assert.AreEqual(last, root.Q("act-ending").Q(className: "prologue__end") != null);
                Call("CloseActEnding");
            }
            Assert.IsNull(root.Q("act-ending"));
            Call("ShowPrologue");
            Assert.IsNull(root.Q("act-ending"), "once");
            Assert.IsTrue(session.Fire.BeginningWaits);
            Call("ShowJournal", Enum.Parse(typeof(MainScreenController).GetNestedType("JournalTab", Hidden), "Stories"));
            Set("storyShown", "main-story");
            Call("DrawJournal");
            Assert.AreEqual(1, root.Query("prologue").ToList().Count, "on top of act 1");
        }

        [Test]
        public void EveryQuestOfTheStoryHasItsCardAndEveryGoThereLeadsSomewhere()
        {
            var story = StoryQuests.Build();
            foreach (var quest in story)
            {
                var data = GameSession.CreateNew(0, "Tour", DateTime.UtcNow, database).ToSaveData(DateTime.UtcNow);
                data.quests = story.TakeWhile(q => q != quest).Select(q => new Pachari.Save.QuestProgressEntry { id = q.Id, accepted = true, claimed = true, progress = q.Goal }).ToList();
                var session = GameSession.FromSave(0, data, database);
                foreach (var skill in database.Skills) session.Skills.SetXp(skill.Id, XpTable.XpForLevel(99));
                Call("Bind", session);
                session.Quests.TakeNext(); // as with the first picture of the open game
                Assert.IsTrue(session.Quests.GetProgress(quest.Id) != null, $"{quest.Id} has begun");
                Call("ShowQuests");
                StringAssert.Contains(quest.Title, string.Join("\n", root.Q("quest-list").Query<Label>().ToList().Select(l => l.text)), quest.Id);
                foreach (var part in quest.Parts.Where(p => session.Quests.LeftOf(quest, p) > 0))
                {
                    Assert.IsNotEmpty(NextSteps.PartName(database, part), quest.Id);
                    if (NextSteps.PartGoal(session, database, part) is { link: { } link }) Call("OpenFound", link);
                }
            }
        }

        [Test]
        public void TheWelcomeWindowTellsOfCauldronsThatAreReady()
        {
            var session = Play(99, true);
            var recipe = database.FindAction("alchemy.minor_health_potion");
            session.Cauldrons.Fill(0, recipe, 10);
            Call("ShowWelcome", session, session.ApplyOfflineProgress(DateTime.UtcNow.AddHours(-3), DateTime.UtcNow));
            CollectionAssert.Contains(root.Q("welcome-modal").Query<Label>().ToList().Select(l => l.text), "YOUR CAULDRONS ARE READY");
        }

        /// <summary>What a Good Trader earned has its line also when all that was made is sold at once, and what the crops taught has one too.</summary>
        [Test]
        public void TheWelcomeWindowNamesTheGoldOfWorkAndWhatTheCropsTaught()
        {
            var now = DateTime.UtcNow;
            var session = Play(90, false);
            Assert.IsTrue(session.Choices.Choose(MasteryChoiceCatalog.ForSkill("mining").First(c => c.Second.Perk == Items.GearPerk.Gold), 2));
            var ore = database.Get("mining").Actions.Where(a => a.RequiredLevel <= 40).OrderBy(a => a.RequiredLevel).Last();
            foreach (var item in session.Runner.OutputsOf(ore).Concat(session.Runner.ExtrasOf(ore))) session.Inventory.Marks.SetAutoSell(item.Id, true);
            Assert.IsTrue(session.Runner.TryStart(ore));
            var crop = session.Farming.Crops.OrderBy(c => c.RequiredLevel).First();
            session.Inventory.Set(crop.SeedItem.Id, 500);
            Assert.IsTrue(session.Farming.TryPlant(0, crop.Id, now.AddHours(-20)));
            session.Farming.OldRule = true; // the first time away after the update pays the harvests of then
            var report = session.ApplyOfflineProgress(now.AddHours(-20), now);
            Assert.IsEmpty(report.Produced, "all of it was sold at once");
            Assert.Greater(report.WorkGold, 0);
            Assert.Greater(report.FarmingXpGained, 0);
            Call("ShowWelcome", session, report);
            var said = root.Q("welcome-modal").Query<Label>().ToList().Select(l => l.text).ToList();
            CollectionAssert.Contains(said, $"+{report.WorkGold:N0} gold");
            CollectionAssert.Contains(said, $"+{report.FarmingXpGained:N0} Farming XP");
        }

        [Test]
        public void EveryOtherPageAndEveryTabOfTheShopOpens([Values(1, 99)] int level)
        {
            Play(level, level > 1);
            foreach (string page in new[] { "ShowCamp", "ShowTown", "ShowBank", "ShowCatalog", "ShowQuests", "ShowShop", "ShowTower", "ShowMerchant" })
            {
                Call(page);
                Open(database.Get(Cauldrons.SkillId));
            }
            Call("ShowShop");
            foreach (var tab in ShopTabs.All(database))
            {
                Set("shopSelectedCategory", tab.Key);
                Call("RefreshShopView");
                Assert.Greater(root.Q("shop-list").childCount, 0, tab.Key);
            }
        }
    }
}
