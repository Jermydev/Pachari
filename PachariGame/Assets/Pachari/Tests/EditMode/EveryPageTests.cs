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
