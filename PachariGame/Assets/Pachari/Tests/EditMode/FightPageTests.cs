using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using Pachari.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>The fight page: choosing a fight is the page itself while none goes on, and the player's figure wears what the player wears.</summary>
    public class FightPageTests
    {
        private static readonly string[] Styles = { "melee", "ranged", "magic" };
        private SkillDatabase database;
        private GameSession session;
        private VisualElement root;
        private CombatPanel panel;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            session = GameSession.CreateNew(0, "Fighter", System.DateTime.UtcNow, database);
            root = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/Pachari/UI/MainScreen.uxml").CloneTree();
            panel = new CombatPanel(root);
            panel.Bind(session.Combat, database);
        }

        [TearDown]
        public void TearDown() => panel.Unbind();

        private VisualElement Choice => root.Q("combat-choice");
        private VisualElement Window => root.Q("encounter-modal");
        private bool Choosing => root.Q("combat-stage").ClassListContains("combat-stage--choosing");
        private static bool IsOpen(VisualElement e) => e.style.display == DisplayStyle.Flex;
        private void Redraw() { panel.Refresh(); panel.UpdateAnimation(0, .1f); }

        private void Wear(string style, EquipmentSlot slot)
        {
            var item = database.AllItems.First(i => i.EquipmentSkillId == style && i.Fits(style, slot));
            session.Equipment.Restore(style, slot, item.Id, database, 99);
            Assert.AreEqual(item.Id, session.Equipment.GetItemId(style, slot));
        }

        private bool Fight(string style)
        {
            Wear(style, EquipmentSlot.Tool);
            var area = database.CombatAreas[0];
            return session.Combat.StartAreaCombat(area, area.Enemies[0], style);
        }

        [Test] public void WithoutAFightTheListsAreThePageAndDuringOneTheyAreInTheWindow() => Cases.Run(this);
        private void WithoutAFightTheListsAreThePageAndDuringOneTheyAreInTheWindow([ValueSource(nameof(Styles))] string style)
        {
            panel.ShowForSkill(style);
            Assert.IsTrue(Choosing);
            foreach (var name in new[] { "combat-view", "dungeon-view" }) Assert.IsNotNull(Choice.Q(name), name);
            Assert.IsNotNull(root.Q(className: "combat-loadout-panel").Q("special-bar"), "the special attacks stand under the gear");
            Assert.IsFalse(IsOpen(Window), "nothing lies over the page");
            Assert.IsTrue(IsOpen(root.Q("combat-view")));
            Assert.AreEqual(database.CombatAreas.Count + 3, root.Q("combat-view").Query<Button>(className: "combat-area-choice").ToList().Count, "every place, the dungeons, the tower and the raids");

            Assert.IsTrue(Fight(style), session.Combat.LastMessage);
            Redraw();
            Assert.IsFalse(Choosing);
            foreach (var name in new[] { "combat-view", "dungeon-view" }) Assert.IsNotNull(Window.Q(name), name);
            Assert.IsNotNull(root.Q(className: "combat-scene").Q("special-bar"), "the special attacks are back beside the fight");
            Assert.IsFalse(IsOpen(Window));
            panel.ShowDungeons();
            Assert.IsTrue(IsOpen(Window), "during a fight the window opens");
            Assert.IsTrue(panel.IsChoosingDungeon);
        }

        /// <summary>One long line runs under the special attacks at the left, as in the last fight of a mage whose potions run low.</summary>
        [Test]
        public void ALongForecastStandsInTwoLines()
        {
            const string low = "You have no arrows, so you do half the damage. This enemy is too strong for you right now.", wins = "About 22 wins and 19,950,241 Mage XP an hour.";
            Assert.AreEqual($"{wins}\n{low}", CombatPanel.OneOrTwoLines(wins, low));
            Assert.AreEqual("About 25 wins and 22,439,845 Knight XP an hour. Its heavy blows hurt.", CombatPanel.OneOrTwoLines("About 25 wins and 22,439,845 Knight XP an hour.", "Its heavy blows hurt."));
        }

        [Test]
        public void TheDungeonListOpensOnThePageToo()
        {
            panel.ShowForSkill("melee");
            panel.ShowDungeons();
            Assert.IsFalse(IsOpen(Window));
            Assert.IsTrue(panel.IsChoosingDungeon);
            Assert.IsFalse(panel.CloseTopWindow(), "there is no window to close");
            panel.ShowArea(database.CombatAreas[1].Id);
            Assert.IsFalse(panel.IsChoosingDungeon);
            Assert.AreEqual(database.CombatAreas[1].DisplayName, Choice.Q<Label>(className: "combat-region__title").text);
        }

        [Test]
        public void WithoutAFightTheLastOpenPlaceHasTheGoldFrame()
        {
            string Framed() => Choice.Q("combat-view").Query<Button>(className: "combat-area-choice--selected").ToList().Single().name;
            panel.ShowForSkill("melee");
            Assert.AreEqual("place-" + database.CombatAreas[0].Id, Framed());
            foreach (var style in Styles.Append("defence")) session.Skills.SetXp(style, XpTable.XpForLevel(99));
            panel.ShowForSkill("melee");
            var open = database.CombatAreas.Last(a => session.Combat.CanEnter(a.RequiredLevel, "melee") && session.Combat.Gate(a.Id).Length == 0);
            Assert.AreEqual("place-" + open.Id, Framed());
        }

        [Test]
        public void WhyAFightDoesNotStartIsSaidOnThePage()
        {
            panel.ShowForSkill("melee");
            foreach (var skill in Styles) session.Equipment.Unequip(skill, EquipmentSlot.Tool, session.Inventory);
            Assert.IsFalse(IsOpen(Choice.Q("combat-choice-note")), "there is nothing to say yet");
            var locked = database.CombatAreas.Last();
            Assert.IsFalse(session.Combat.StartAreaCombat(locked, locked.Enemies[0], "melee"));
            Redraw();
            Assert.AreEqual(session.Combat.LastMessage, Choice.Q<Label>("combat-choice-note").text);
        }

        [Test] public void TheFigureWearsOnlyWhatThePlayerWears() => Cases.Run(this);
        private void TheFigureWearsOnlyWhatThePlayerWears([ValueSource(nameof(Styles))] string style)
        {
            session.Equipment.Unequip(style, EquipmentSlot.Tool, session.Inventory);
            session.Equipment.Unequip(style, EquipmentSlot.Chest, session.Inventory);
            Assert.AreEqual(CombatPanel.PlainFigure, CombatPanel.FigureFor(session.Combat, style), "nothing is worn");
            Wear(style, EquipmentSlot.Tool);
            Assert.AreEqual(CombatPanel.PlainFigure, CombatPanel.FigureFor(session.Combat, style), "a weapon but no armour");
            Wear(style, EquipmentSlot.Chest);
            Assert.AreEqual(style, CombatPanel.FigureFor(session.Combat, style), "armour and a weapon");
        }

        [Test] public void EveryFigureHasItsFourPictures() => Cases.Run(this);
        private void EveryFigureHasItsFourPictures([Values("plain", "melee", "ranged", "magic", "defence")] string figure)
        {
            for (int i = 0; i < 4; i++) Assert.IsNotNull(Resources.Load<Texture2D>($"Pachari/Frontier/{figure}_{i}"), figure + "_" + i);
        }

        [Test]
        public void APlainFigureShowsJustTheWornPieces()
        {
            Assert.IsTrue(Fight("melee"), session.Combat.LastMessage);
            session.Equipment.Unequip("melee", EquipmentSlot.Chest, session.Inventory);
            panel.ShowForSkill("melee");
            var portrait = root.Q<Image>("combat-stage-player-portrait");
            var shown = portrait.Query<Image>().ToList().Where(i => i != portrait && i.image != null && i.style.display != DisplayStyle.None && !i.image.name.StartsWith(CombatPanel.PlainFigure)).Select(i => i.image).ToList();
            var worn = new[] { EquipmentSlot.Helmet, EquipmentSlot.Legs, EquipmentSlot.Boots, EquipmentSlot.Tool }
                .Select(slot => database.FindItem(session.Equipment.GetItemId("melee", slot))).Append(database.FindItem(session.Equipment.GetItemId("defence", EquipmentSlot.Tool)))
                .Where(i => i != null).Select(i => (Texture)i.Icon).ToList();
            CollectionAssert.IsNotEmpty(worn);
            CollectionAssert.AreEquivalent(worn, shown);
        }

        // The arm is drawn once more over the handle, so the weapon lies in the fist and not on top of it.
        [Test] public void TheArmLiesOverTheWeapon() => Cases.Run(this);
        private void TheArmLiesOverTheWeapon([ValueSource(nameof(Styles))] string style)
        {
            Assert.IsTrue(Fight(style), session.Combat.LastMessage);
            session.Equipment.Unequip(style, EquipmentSlot.Chest, session.Inventory);
            panel.ShowForSkill(style);
            Redraw();
            Image weapon = root.Q<Image>("weapon"), arm = root.Q<Image>("arm");
            Assert.AreEqual(database.FindItem(session.Equipment.GetItemId(style, EquipmentSlot.Tool)).Icon, weapon.image);
            Assert.AreEqual(DisplayStyle.Flex, arm.style.display.value);
            Assert.Greater(arm.parent.IndexOf(arm), weapon.parent.IndexOf(weapon));
            Assert.AreEqual(root.Q<Image>("combat-stage-player-portrait").image, arm.image);
        }

        [Test]
        public void TheSettingsKeepTheFigureStill([Values(true, false)] bool effectsOff)
        {
            bool before = GameSettings.FightEffects;
            try
            {
                GameSettings.FightEffects = !effectsOff;
                Assert.IsTrue(Fight("melee"), session.Combat.LastMessage);
                panel.ShowForSkill("melee");
                var portrait = root.Q<Image>("combat-stage-player-portrait");
                panel.UpdateAnimation(0, .02f, effectsOff);
                var (picture, at, turned) = (portrait.image, portrait.style.translate, portrait.style.rotate);
                for (int i = 1; i < 200; i++)
                {
                    session.Combat.Tick(.05f);
                    panel.UpdateAnimation(i * .05f, .05f, effectsOff);
                    Assert.AreEqual((picture, at, turned), (portrait.image, portrait.style.translate, portrait.style.rotate));
                }
            }
            finally { GameSettings.FightEffects = before; }
        }

        [Test]
        public void NothingMovesWhileThePageIsClosed()
        {
            Assert.IsTrue(Fight("melee"), session.Combat.LastMessage);
            panel.ShowForSkill("melee");
            Redraw();
            var portrait = root.Q<Image>("combat-stage-player-portrait");
            root.Q("combat-stage").style.display = DisplayStyle.None;
            var (at, turned) = (portrait.style.translate, portrait.style.rotate);
            for (int i = 1; i < 100; i++) { session.Combat.Tick(.05f); panel.UpdateAnimation(i * .05f, .05f); }
            Assert.AreEqual((at, turned), (portrait.style.translate, portrait.style.rotate));
        }
    }
}
