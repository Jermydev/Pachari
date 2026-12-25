using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Skills;
using Pachari.UI;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>For tests on the real screen: it is opened without a running game, and pages open by the methods their buttons call.</summary>
    public abstract class PageTests
    {
        protected const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic;
        private Scene scene;
        // What a player keeps on this computer about the look of the pages. A test begins as on a new computer and puts it all back.
        private const string UiScaleKey = "pachari.settings.ui-scale";
        private static readonly string[] FoldKeys = { "Pachari.Folded.camp-goals", "Pachari.Folded.camp-talk", "Pachari.Folded.camp-host" };
        private int?[] foldsBefore;
        private float? uiScaleBefore;
        protected MainScreenController screen;
        protected VisualElement root;
        protected SkillDatabase database;
        private int textPercent;

        [SetUp]
        public void SetUp()
        {
            uiScaleBefore = PlayerPrefs.HasKey(UiScaleKey) ? PlayerPrefs.GetFloat(UiScaleKey) : null;
            foldsBefore = FoldKeys.Select(k => PlayerPrefs.HasKey(k) ? PlayerPrefs.GetInt(k) : (int?)null).ToArray();
            PlayerPrefs.DeleteKey(UiScaleKey);
            foreach (string key in FoldKeys) PlayerPrefs.DeleteKey(key);
            textPercent = GameSettings.TextPercent;
            GameSettings.TextPercent = 100; // whatever this editor was left at
            scene = EditorSceneManager.OpenScene("Assets/Scenes/MainScreen.unity", OpenSceneMode.Additive);
            screen = scene.GetRootGameObjects().Select(o => o.GetComponentInChildren<MainScreenController>(true)).First(s => s != null);
            root = screen.GetComponent<UIDocument>().rootVisualElement;
            database = screen.GetComponent<GameManager>().Database;
            database.ClearIndex();
            densityBefore = Density.GetValue(root.panel);
            PixelsPerPoint(1f);
            RunAllThatIsDue(true);
            clockBefore = Clock.GetValue(root.panel);
            Call("OnEnable"); // the game manager stays asleep: nothing is loaded or saved
        }

        [TearDown]
        public void TearDown()
        {
            Density.SetValue(root.panel, densityBefore);
            RunAllThatIsDue(false);
            Clock.SetValue(root.panel, clockBefore);
            Call("ApplyUiScale", 1f);
            Call("OnDisable");
            Call("OnDestroy");
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true; // pictures drawn at run time are thrown away as in the open game, which the editor does not like
            EditorSceneManager.CloseScene(scene, true);
            if (uiScaleBefore is { } scale) PlayerPrefs.SetFloat(UiScaleKey, scale); else PlayerPrefs.DeleteKey(UiScaleKey);
            for (int i = 0; i < FoldKeys.Length; i++)
                if (foldsBefore[i] is { } folded) PlayerPrefs.SetInt(FoldKeys[i], folded); else PlayerPrefs.DeleteKey(FoldKeys[i]);
            GameSettings.TextPercent = textPercent;
        }

        // How many pixels of the screen one of the page has. Heights and line breaks hang on it, and an editor keeps what its last game window had: 1.17 after
        // a fresh start, 1 after Play Mode at 1920x1080.
        private PropertyInfo Density => root.panel.GetType().GetProperties(Hidden | BindingFlags.Public).First(p => p.Name == "scale" && p.CanWrite);
        private object densityBefore;

        protected void PixelsPerPoint(float pixels) => Density.SetValue(root.panel, pixels);

        // In the game Unity stops after 20 ms and leaves the rest of what is due for the next picture. On a busy PC a test then looked too early.
        private void RunAllThatIsDue(bool all)
        {
            const BindingFlags any = Hidden | BindingFlags.Public;
            var scheduler = root.panel.GetType().GetProperties(any).First(p => p.Name == "scheduler").GetValue(root.panel);
            scheduler.GetType().GetField("disableThrottling", any).SetValue(scheduler, all);
        }

        private PropertyInfo Clock => root.panel.GetType().GetProperties(Hidden | BindingFlags.Public).First(p => p.Name == "TimeSinceStartupFunc");
        private object clockBefore;
        private double now;
        private double Now() => now;

        /// <summary>Some time goes by on the page. From the first call on only this moves its clock, so what is due does not hang on how busy the PC is.</summary>
        protected void Later(int milliseconds)
        {
            if (Clock.GetValue(root.panel) is not Delegate { Target: PageTests })
            {
                now = Time.realtimeSinceStartupAsDouble;
                Clock.SetValue(root.panel, Delegate.CreateDelegate(Clock.PropertyType, this, typeof(PageTests).GetMethod(nameof(Now), Hidden)));
            }
            now += milliseconds / 1000d;
        }

        /// <summary>The time of the page in seconds, for parts of it that have a clock of their own.</summary>
        protected double PageTime { get { Later(0); return now; } }

        /// <summary>Some time goes by, and what is due then is done. A test that opens hundreds of pages in a row keeps all of them in memory without it, more than 1 GB.</summary>
        protected void Due(int milliseconds)
        {
            Later(milliseconds);
            root.panel.GetType().GetMethod("TickSchedulingUpdaters", Hidden | BindingFlags.Public).Invoke(root.panel, null);
        }

        /// <summary>One picture of the game: what is due, then the layout.</summary>
        protected void Picture(int milliseconds)
        {
            Due(milliseconds);
            root.panel.GetType().GetMethod("ValidateLayout").Invoke(root.panel, null);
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
