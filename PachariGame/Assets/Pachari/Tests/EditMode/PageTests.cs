using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Skills;
using Pachari.UI;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>For tests on the real screen: it is opened without a running game, and pages open by the methods their buttons call.</summary>
    public abstract class PageTests
    {
        protected const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic;
        private Scene scene;
        protected MainScreenController screen;
        protected VisualElement root;
        protected SkillDatabase database;
        private int textPercent;

        [SetUp]
        public void SetUp()
        {
            textPercent = GameSettings.TextPercent;
            GameSettings.TextPercent = 100; // whatever this editor was left at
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
            GameSettings.TextPercent = textPercent;
        }

        /// <summary>The setting "Larger text", as one picks it.</summary>
        protected void TextAt(int percent)
        {
            GameSettings.TextPercent = percent;
            Call("ApplyLargerText");
        }

        protected object Call(string name, params object[] with)
        {
            var method = typeof(MainScreenController).GetMethods(Hidden).Single(m => m.Name == name && m.GetParameters().Length == with.Length
                && m.GetParameters().Zip(with, (p, value) => value == null || p.ParameterType.IsInstanceOfType(value)).All(fits => fits));
            try { return method.Invoke(screen, with); }
            catch (TargetInvocationException e) { throw new InvalidOperationException($"{name} {string.Join(", ", with)}: {e.InnerException}"); }
        }

        protected object Get(string name) => typeof(MainScreenController).GetField(name, Hidden).GetValue(screen);
        protected void Set(string name, object value) => typeof(MainScreenController).GetField(name, Hidden).SetValue(screen, value);

        protected GameSession Play(int level, bool withGoods)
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
    }
}
