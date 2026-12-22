using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Skills;
using Pachari.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>
    /// Opens every page of the real screen as a click does. Once every skill but Alchemy failed to open as long as nobody had looked
    /// at the page of Alchemy, and it was found by chance. An exception or an error in the console fails these tests by itself.
    /// </summary>
    public class EveryPageTests
    {
        private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic;
        private Scene scene;
        private MainScreenController screen;
        private VisualElement root;
        private SkillDatabase database;

        [SetUp]
        public void SetUp()
        {
            scene = EditorSceneManager.OpenScene("Assets/Scenes/MainScreen.unity", OpenSceneMode.Additive);
            screen = scene.GetRootGameObjects().Select(o => o.GetComponentInChildren<MainScreenController>(true)).First(s => s != null);
            root = screen.GetComponent<UIDocument>().rootVisualElement;
            database = screen.GetComponent<GameManager>().Database;
            database.ClearIndex();
            Call("OnEnable"); // the game manager stays asleep: nothing is loaded or saved
        }

        [TearDown]
        public void TearDown()
        {
            Call("OnDisable");
            Call("OnDestroy");
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true; // pictures drawn at run time are thrown away as in the open game, which the editor does not like
            EditorSceneManager.CloseScene(scene, true);
        }

        private object Call(string name, params object[] with)
        {
            var method = typeof(MainScreenController).GetMethods(Hidden).Single(m => m.Name == name && m.GetParameters().Length == with.Length
                && m.GetParameters().Zip(with, (p, value) => value == null || p.ParameterType.IsInstanceOfType(value)).All(fits => fits));
            try { return method.Invoke(screen, with); }
            catch (TargetInvocationException e) { throw new InvalidOperationException($"{name} {string.Join(", ", with)}: {e.InnerException}"); }
        }

        private void Set(string name, object value) => typeof(MainScreenController).GetField(name, Hidden).SetValue(screen, value);

        private GameSession Play(int level, bool withGoods)
        {
            var session = GameSession.CreateNew(0, "Tour", DateTime.UtcNow, database).WithoutPetLuck();
            foreach (var skill in database.Skills) session.Skills.SetXp(skill.Id, XpTable.XpForLevel(level));
            if (withGoods)
            {
                session.GiveGold(1_000_000_000);
                foreach (var item in database.AllItems) session.Inventory.Set(item.Id, 500);
            }
            Call("Bind", session);
            return session;
        }

        private void Open(SkillDefinition skill)
        {
            Call("Select", skill);
            Assert.AreEqual(skill.DisplayName, root.Q<Label>("detail-name").text);
            var cauldrons = root.Q("cauldron-panel");
            Assert.AreEqual(skill.Id == Cauldrons.SkillId, cauldrons != null && cauldrons.style.display != DisplayStyle.None, $"{skill.Id}: the cauldrons stand on the page of Alchemy only");
        }

        [Test]
        public void EverySkillOpensAfterEveryOther([Values(1, 45, 99)] int level)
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
            void Read(string what)
            {
                var texts = root.Q("act-ending-texts");
                Assert.IsNotNull(texts, $"{what} did not open");
                Assert.Greater(texts.Query<Label>().ToList().Sum(l => l.text.Length), 100, what);
                Call("CloseActEnding");
                Assert.IsNull(root.Q("act-ending"), what);
            }
            Set("bankRow", null); // nothing is laid out here, so no button can be reached, and that would count as an open window
            for (int act = 1; act <= session.Quests.Definitions.Max(q => q.ActNumber); act++)
            {
                session.Quests.RestoreActNews(act);
                Call("ShowActEnding");
                Read($"the end of act {act}");
            }
            foreach (var night in session.Fire.All) { Call("ReadFire", night); Read(night.Title); }
            var tab = typeof(MainScreenController).GetNestedType("JournalTab", Hidden);
            foreach (var each in Enum.GetValues(tab)) Call("ShowJournal", each);
            Call("ShowJournal", Enum.Parse(tab, "People"));
            Assert.Greater(session.People.Met.Count(), 5);
            foreach (var person in session.People.Met) { Set("personShown", person.Id); Call("DrawJournal"); }
            Call("ShowQuests");
            foreach (QuestJournalView view in Enum.GetValues(typeof(QuestJournalView))) Call("SetQuestView", view);
        }

        [Test]
        public void EveryQuestOfTheStoryHasItsCardAndEveryGoThereLeadsSomewhere()
        {
            var story = StoryQuests.Build();
            foreach (var stop in story.GroupBy(q => q.Stop).OrderBy(g => g.Key))
            {
                var data = GameSession.CreateNew(0, "Tour", DateTime.UtcNow, database).ToSaveData(DateTime.UtcNow);
                data.quests = story.Where(q => q.Stop < stop.Key).Select(q => new Pachari.Save.QuestProgressEntry { id = q.Id, accepted = true, claimed = true, progress = q.Goal }).ToList();
                var session = GameSession.FromSave(0, data, database);
                foreach (var skill in database.Skills) session.Skills.SetXp(skill.Id, XpTable.XpForLevel(99));
                Call("Bind", session);
                session.Quests.TakeNext(); // as with the first picture of the open game
                foreach (var quest in stop)
                {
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
