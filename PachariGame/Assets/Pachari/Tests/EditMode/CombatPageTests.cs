using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using Pachari.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>The one page for fights: the Combat button, the three classes on top, and every way that led to one of the four old pages.</summary>
    public class CombatPageTests : PageTests
    {
        private static readonly string[] Classes = { "melee", "ranged", "magic" };

        [TearDown] public void AComputerAgain() { Set("phoneLayout", false); root.RemoveFromClassList("phone"); }

        private string PageClass => root.Q("skill-detail-host").style.display.value == DisplayStyle.Flex ? ((Skills.SkillDefinition)Get("selected"))?.Id : null;
        private VisualElement CombatButton => root.Q("nav-combat");
        private static bool IsOn(VisualElement button) => button.ClassListContains("skill-row--selected");

        private static void Click(VisualElement button)
        {
            using var press = NavigationSubmitEvent.GetPooled();
            press.target = button;
            button.SendEvent(press);
        }

        [Test]
        public void CombatStandsLeftOfTheCampAndTheListHasNoFightingSkills()
        {
            Play(5, false);
            Assert.AreEqual(0, CombatButton.parent.IndexOf(CombatButton));
            var list = root.Q("skill-list");
            Assert.AreEqual(12, list.Query(className: "skill-row").ToList().Count(r => !r.ClassListContains("nav-tile")));
            foreach (string id in Classes.Append("defence")) Assert.IsFalse(list.Contains(root.Q("class-" + id)), id);
        }

        [Test]
        public void EveryLinkToAFightingSkillOpensItsClass()
        {
            Play(5, false);
            foreach (string id in Classes)
            {
                var ways = new Dictionary<string, Action>
                {
                    ["its own way"] = () => Call("Select", database.Get(id)),
                    ["its button"] = () => { Call("ShowCombatPage"); Click(root.Q("class-" + id)); },
                    ["its key"] = () => Call("RunShortcut", Shortcuts.SkillPrefix + id),
                    ["the search"] = () => Call("OpenFound", new SearchEntry { Group = SearchGroup.Skills, Id = id }),
                    ["a page for fights"] = () => Call("ShowFightingPage", id),
                    ["the Mastery of it"] = () => { Call("OpenMasteryOf", database.Get(id)); Call("CloseSkillMastery"); },
                };
                foreach (var (name, open) in ways)
                {
                    Call("ShowBank");
                    Assert.IsFalse(IsOn(CombatButton));
                    open();
                    Assert.AreEqual(id, PageClass, name);
                    Assert.IsTrue(IsOn(CombatButton), name);
                    foreach (string other in Classes) Assert.AreEqual(other == id, IsOn(root.Q("class-" + other)), $"{name}: {other}");
                }
            }
        }

        /// <summary>The Shop is no help while potions lie in the bank and only none is ready. It is when the last one is gone.</summary>
        [Test]
        public void TheShopIsOfferedOnlyWhenNoPotionIsLeft()
        {
            var session = Play(99, true);
            for (int i = 0; i < 60 && GearPath.Next(GearPath.For(session, database, "melee")) is { Step: GearStep.Wear } piece; i++) session.Combat.TryEquipItem("melee", piece.Slot, piece.Next);
            session.Equipment.Unequip("combat", EquipmentSlot.Potion, session.Inventory);
            Call("Select", database.Get("melee"));
            Call("RefreshNextGear");
            Assert.IsNull(Get("nextGear"), "nothing better is left, so the box speaks of the potions");
            var box = root.Q(className: "next-gear");
            var buy = box.Query<Button>().ToList().Single(b => b.text == "Buy potions");
            Assert.AreEqual(("No health potion ready", DisplayStyle.None), (box.Q<Label>(className: "next-gear__title").text, buy.style.display.value));
            foreach (var potion in database.HealingItems.Where(i => i.Id.EndsWith("_health_potion"))) session.Inventory.Set(potion.Id, 0);
            Call("RefreshNextGear");
            Assert.AreEqual(("No health potions left", DisplayStyle.Flex), (box.Q<Label>(className: "next-gear__title").text, buy.style.display.value));
        }

        /// <summary>The buttons under the gear come from several places, and some of them are made before the panel is.</summary>
        [Test]
        public void EveryButtonUnderTheGearIsThereAfterTheFirstStart()
        {
            Play(50, true);
            Call("Select", database.Get("melee"));
            string Words(string box) => string.Join(", ", root.Q(box).Query<Button>().ToList().Select(b => b.text));
            StringAssert.Contains("Mastery", Words("combat-gear-pair"));
            foreach (string button in new[] { "All bonuses", "Better gear for every skill" }) StringAssert.Contains(button, Words("combat-gear-more"));
            Assert.IsNotNull(root.Q("combat-gear-more").Q("gear-sets-edit"));
            Assert.AreEqual(1, root.Query("combat-gear-more-button").ToList().Count);
            Call("OnEnable"); // the same again when the screen is set up a second time
            Assert.AreEqual(1, root.Q("combat-gear-more").Query<Button>().Where(b => b.text == "All bonuses").ToList().Count);
            Assert.AreEqual(1, root.Query("combat-goals-button").ToList().Count);
            Assert.AreEqual(1, root.Q("combat-gear-more").Query("gear-sets-edit").ToList().Count);
        }

        [Test]
        public void TheClassesStandInARowAndGiveWayToTheLargeOnes()
        {
            Play(5, true);
            root.Q("profile-screen").style.display = DisplayStyle.None;
            typeof(VisualElement).GetMethod("SetSize", Hidden).Invoke(root.panel.visualTree, new object[] { new Vector2(1920f, 1080f) });
            Call("Select", database.Get("melee"));
            for (int i = 0; i < 5; i++) Picture(50);
            var strip = Panel.ClassStrip;
            var row = strip.Children().Select(b => b.worldBound).ToList();
            Assert.AreEqual(3, row.Count);
            for (int i = 1; i < 3; i++)
            {
                Assert.AreEqual(row[0].y, row[i].y, .5f);
                Assert.GreaterOrEqual(row[i].x, row[i - 1].xMax);
            }
            Assert.LessOrEqual(row[2].yMax, root.Q(className: "gear-cell--helmet").worldBound.yMin + 1f, "they stand on top of the gear");
            Assert.GreaterOrEqual(root.Q("class-defence").worldBound.yMin, root.Q(className: "gear-cell--ring1").worldBound.yMax - 1f, "Defense stands under it");
            Call("ShowClassPage", true);
            for (int i = 0; i < 3; i++) Picture(50);
            Assert.IsFalse(LivelyTouches.IsShown(strip));
        }

        [Test]
        public void TheItemCardSaysWhichClassAPieceIsFor()
        {
            Play(99, true);
            foreach (var (item, words) in new[] { ("copper_sword", "for the Knight"), ("oak_staff", "for the Mage"), ("iron_pickaxe", "for Mining") })
                StringAssert.EndsWith(words, (string)Call("KindLine", database.FindItem(item)));
        }

        [Test]
        public void TheSecondClickOnAPlaceDoesNotStartAFight()
        {
            var session = Strong();
            Call("Select", database.Get("melee"));
            var tile = root.Q("place-" + database.CombatAreas[0].Id);
            using (var up = PointerUpEvent.GetPooled()) { up.target = tile; tile.SendEvent(up); }
            Click(tile);
            Click(root.Q("enemy-fight"));
            Assert.IsNull(session.Combat.CurrentEnemy, "that click was meant for the place");
            typeof(CombatPanel).GetField("secondClickUntil", Hidden | System.Reflection.BindingFlags.Instance).SetValue(Panel, 0f);
            Click(root.Q("enemy-fight"));
            Assert.IsNotNull(session.Combat.CurrentEnemy, session.Combat.LastMessage);
        }

        [Test]
        public void ALinkToAPlaceChoosesNoClassForANewPlayer()
        {
            var session = GameSession.CreateNew(0, "New", DateTime.UtcNow, database);
            Call("Bind", session);
            var links = new Dictionary<string, Action> { ["fights"] = () => Call("ShowFightingPage", ""), ["an enemy"] = () => Call("GoToMonster", database.CombatAreas[0].Enemies[0].Id) };
            foreach (var (name, follow) in links)
            {
                follow();
                Assert.IsNotNull(PageClass, name);
                Call("ShowBank");
                Call("ShowCombatPage");
                Assert.IsTrue(root.Q("combat-stage").ClassListContains("combat-stage--class"), name);
                Assert.IsNull(root.Q(className: "class-card--mine"), name + ": nothing is chosen for the player");
            }
            Call("ShowFightingPage", "ranged");
            Call("ShowCombatPage");
            Assert.AreEqual("class-card-ranged", root.Q(className: "class-card--mine").name, "a link with a class is one");
        }

        [Test]
        public void TheClassesAreLargeUntilTheFirstFight()
        {
            var session = GameSession.CreateNew(0, "New", DateTime.UtcNow, database);
            Call("Bind", session);
            bool Large() => root.Q("combat-stage").ClassListContains("combat-stage--class");
            Call("ShowCombatPage");
            Assert.IsTrue(Large());
            Assert.IsNull(root.Q(className: "class-card--mine"), "nothing is chosen for the player");
            Click(root.Q("class-card-magic"));
            Assert.IsFalse(Large());
            Assert.AreEqual("magic", PageClass);
            Call("ShowCombatPage");
            Assert.IsTrue(Large(), "no fight yet, so one can still look at all three");
            Assert.AreEqual("class-card-magic", root.Q(className: "class-card--mine").name);
            Call("Select", database.Get("ranged"));
            Assert.IsFalse(Large(), "a link goes straight to its class");

            session.Equipment.Restore("ranged", EquipmentSlot.Tool, database.AllItems.First(i => i.EquipmentSkillId == "ranged" && i.Fits("ranged", EquipmentSlot.Tool)).Id, database, 99);
            var area = database.CombatAreas[0];
            Assert.IsTrue(session.Combat.StartAreaCombat(area, area.Enemies[0], "ranged"), session.Combat.LastMessage);
            session.Combat.Stop();
            Call("ShowBank");
            Call("ShowCombatPage");
            Assert.IsFalse(Large());
        }

        [Test]
        public void CombatOpensTheClassThatWasLookedAtLast()
        {
            Play(5, false);
            Call("Select", database.Get("magic"));
            Call("Select", database.Get("mining"));
            Assert.IsFalse(IsOn(CombatButton));
            Assert.IsTrue((bool)Call("RunShortcut", Shortcuts.Combat));
            Assert.AreEqual("magic", PageClass);
        }

        [Test]
        public void DefenseIsALevelOnThePageAndOpensItsRewards()
        {
            Play(5, false);
            Call("Select", database.Get("ranged"));
            Call("ShowBank");
            Call("Select", database.Get("defence"));
            Assert.AreEqual("ranged", PageClass, "no page of its own");
            Click(root.Q("class-defence"));
            Assert.AreEqual("Defense Mastery", root.Q<Label>("skill-mastery-title").text);
            Assert.AreEqual("ranged", PageClass);
            Click(root.Q("skill-mastery-modal").Q("class-tab-magic"));
            Assert.AreEqual("Mage Mastery", root.Q<Label>("skill-mastery-title").text);
            Call("CloseSkillMastery");
            Call("ShowBonuses");
            Click(root.Q("bonus-modal").Q("class-tab-defence"));
            Assert.AreEqual("Defense bonuses", root.Q("bonus-modal").Q<Label>(className: "modal__title").text);
        }

        private CombatPanel Panel => (CombatPanel)Get("combatPanel");
        private static bool Shows(VisualElement element)
        {
            for (; element != null; element = element.parent) if (element.style.display == DisplayStyle.None) return false;
            return true;
        }
        private List<Button> Rows => root.Query<Button>(className: "enemy-row").ToList();
        private List<string> FightButtons => root.Q("combat-choice").Query<Button>().ToList().Where(b => b.text == "Fight" && Shows(b)).Select(b => b.name).ToList();

        private GameSession Strong(int level = 99)
        {
            var session = Play(level, true);
            foreach (var dungeon in database.Dungeons) DungeonSimulation.Open(session, dungeon.Id);
            foreach (string style in Classes) session.Equipment.Restore(style, EquipmentSlot.Tool, database.AllItems.First(i => i.EquipmentSkillId == style && i.Fits(style, EquipmentSlot.Tool)).Id, database, 99);
            return session;
        }

        [Test]
        public void EveryPlaceAndEveryEnemyIsReachedWithOneFightButton()
        {
            Play(99, false);
            Call("Select", database.Get("melee"));
            foreach (var area in database.CombatAreas)
            {
                Panel.ShowCombat();
                Assert.IsTrue(Shows(root.Q("place-" + area.Id)), area.Id);
                Panel.ShowArea(area.Id);
                CollectionAssert.AreEqual(area.Enemies.Select(e => "enemy-row-" + e.Id), Rows.Select(r => r.name));
                foreach (var enemy in area.Enemies)
                {
                    Click(root.Q("enemy-row-" + enemy.Id));
                    Assert.AreEqual(enemy.DisplayName, root.Q<Label>(className: "enemy-card__title").text);
                    Assert.LessOrEqual(FightButtons.Count, 1);
                }
            }
            Panel.ShowDungeons();
            Assert.AreEqual(database.Dungeons.Count, root.Query<Button>(className: "dungeon-tab").ToList().Count);
            Click(root.Q("dungeons-back"));
            foreach (string bigger in new[] { "bigger-dungeons", "bigger-tower", "bigger-raids" }) Assert.IsTrue(Shows(root.Q(bigger)), bigger);
            Click(root.Q("bigger-dungeons"));
            Assert.IsTrue(Panel.IsChoosingDungeon);
        }

        [Test]
        public void TheChosenEnemyIsTheOneThatIsFought()
        {
            var session = Strong();
            Call("Select", database.Get("ranged"));
            var area = database.CombatAreas[0];
            Click(root.Q("place-" + area.Id));
            Click(root.Q("enemy-row-" + area.Enemies[2].Id));
            CollectionAssert.AreEqual(new[] { "enemy-fight" }, FightButtons);
            Click(root.Q("enemy-fight"));
            Assert.AreEqual((area.Enemies[2], "ranged"), (session.Combat.CurrentEnemy, session.Combat.ActiveSkillId), session.Combat.LastMessage);
        }

        [Test]
        public void AClosedPlaceSaysHowItOpensAndStaysClosed()
        {
            Play(1, false);
            Call("Select", database.Get("melee"));
            var closed = database.CombatAreas[^1];
            Click(root.Q("place-" + closed.Id));
            StringAssert.StartsWith(closed.DisplayName + ": ", root.Q<Label>(className: "places__hint").text);
            Assert.IsTrue(Shows(root.Q("place-" + closed.Id)));
        }

        [Test]
        public void AnOldSaveOpensAtTheEnemyThatWasFoughtLast()
        {
            var session = Strong();
            var area = database.CombatAreas[0];
            Assert.IsTrue(session.Combat.StartAreaCombat(area, area.Enemies[1], "magic"), session.Combat.LastMessage);
            session.Combat.Stop();
            var again = GameSession.FromSave(0, JsonUtility.FromJson<Save.SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow))), database);
            Call("Bind", again);
            Call("ShowCombatPage");
            Assert.AreEqual("magic", PageClass);
            Assert.AreEqual(area.Enemies[1], again.Combat.LastFight.enemy);
            Assert.IsNull(again.Combat.CurrentEnemy);
            Assert.AreEqual("enemy-row-" + area.Enemies[1].Id, Rows.Single(r => r.ClassListContains("enemy-row--selected")).name);
            Assert.IsTrue(Shows(Rows[0]));
        }

        [Test]
        public void TheWordOnTheRowAgreesWithTheFight()
        {
            // The line of the fight itself, so the list promises neither more nor less.
            foreach (int level in new[] { 5, 20, 45, 80 })
            {
                var session = Strong(level);
                foreach (string style in Classes)
                    foreach (var area in database.CombatAreas.Where(a => session.Combat.CanEnter(a.RequiredLevel, style) && session.Combat.Gate(a.Id).Length == 0))
                        foreach (var enemy in area.Enemies.Where(e => session.Combat.CanEnter(e.Level, style)))
                        {
                            var outlook = session.Combat.OutlookSoon(enemy, style, double.PositiveInfinity);
                            Assert.IsNotNull(outlook);
                            var (word, text) = outlook.Value;
                            string where = $"level {level}, {style}, {enemy.Id}: {word}, {text}";
                            if (session.Combat.CanBeCrushed(enemy, style)) Assert.AreEqual(FightSafety.Dangerous, word, where);
                            StringAssert.DoesNotContain("%", text, "no chances in numbers");
                            Assert.IsTrue(session.Combat.StartAreaCombat(area, enemy, style), session.Combat.LastMessage);
                            string fight = session.Combat.SurvivalText;
                            // With potions there are no words for a night any more, but the time they last.
                            bool holds = fight.Contains("You can hold out here.") || fight.EndsWith("for a night.") || (fight.Length == 0 || fight == session.Combat.MakeshiftText) && session.Combat.EstimatedSecondsToFall >= 9 * 3600;
                            session.Combat.Stop();
                            Assert.AreEqual(holds, word == FightSafety.Calm, $"{where}\nin the fight: {fight}");
                        }
            }
        }

        [Test]
        public void TheListKnowsThatThePlayerIsHurt()
        {
            var session = RaidSimulation.Crafted(database, 40, 0);
            foreach (var enemy in database.CombatAreas.SelectMany(a => a.Enemies)) session.Combat.Records[enemy.Id] = 1000;
            foreach (var dungeon in database.Dungeons) session.Combat.Records[dungeon.Id] = 1000;
            Assert.AreEqual(0, HurtEnemies(session), "healthy");
            var save = session.ToSaveData(DateTime.UtcNow);
            save.healthLost = .97;
            save.healthUtcTicks = DateTime.UtcNow.Ticks;
            session = GameSession.FromSave(0, save, database);
            Assert.Less(session.Combat.PlayerHealth, session.Combat.PlayerMaximumHealth * .1);
            Assert.Greater(HurtEnemies(session), 0, "hurt");
        }

        [Test]
        public void ARingSaysInAWholeSentenceThatItIsWornOnce()
        {
            Play(50, true);
            foreach (var ring in database.AllItems.Where(i => i != null && i.IsEquipment && ItemDefinition.IsRingSlot(i.EquipmentSlot)))
            {
                var facts = ((System.Collections.IEnumerable)Call("FactsOf", ring, false, null)).Cast<object>().Select(f => (string)f.GetType().GetField("Name").GetValue(f)).ToList();
                CollectionAssert.Contains(facts, "You can wear this ring only once.", ring.Id);
            }
        }

        [Test]
        public void WhatComesBackWhileOneRestsShowsEverywhereOnThePage()
        {
            var session = RaidSimulation.Crafted(database, 40, 0);
            foreach (var enemy in database.CombatAreas.SelectMany(a => a.Enemies)) session.Combat.Records[enemy.Id] = 1000;
            foreach (var dungeon in database.Dungeons) session.Combat.Records[dungeon.Id] = 1000;
            var save = session.ToSaveData(DateTime.UtcNow);
            (save.healthLost, save.healthUtcTicks) = (.97, DateTime.UtcNow.Ticks);
            session = GameSession.FromSave(0, save, database);
            var now = DateTime.UtcNow;
            session.Combat.Clock = () => now;
            Call("Bind", session);
            Call("ShowCombatPage");
            var (area, hurt) = database.CombatAreas.Where(a => session.Combat.CanEnter(a.RequiredLevel, "melee")).SelectMany(a => a.Enemies.Where(e => session.Combat.CanEnter(e.Level, "melee")).Select(e => (a, e)))
                .First(x => session.Combat.OutlookSoon(x.e, "melee", double.PositiveInfinity)?.text.StartsWith(CombatManager.HurtText) == true);
            Panel.ShowCombat();
            Panel.ShowArea(area.Id);
            Click(root.Q("enemy-row-" + hurt.Id));
            void Pictures() { for (int i = 0; i < 4; i++) { Picture(1000); Panel.UpdateAnimation(0f, 0f, false); } }
            Pictures();
            string Number() => root.Q<Label>("combat-stage-player-health").text;
            float Bar() => root.Q("combat-stage-player-fill").style.width.value.value;
            string Said() => string.Join("\n", root.Q("skill-detail-host").Query<Label>().ToList().Select(l => l.text));
            StringAssert.StartsWith($"{session.Combat.PlayerHealth:N0} / ", Number());
            StringAssert.Contains(CombatManager.HurtText, Said());
            float bar = Bar();
            now = now.AddMinutes(50);
            Pictures();
            StringAssert.StartsWith($"{session.Combat.PlayerHealth:N0} / ", Number());
            Assert.Greater(Bar(), bar + 30f);
            StringAssert.DoesNotContain(CombatManager.HurtText, Said());
        }

        [Test]
        public void TheButtonRunsAwayAndTheListOpensAtTheSameEnemy()
        {
            var session = Play(40, true);
            Call("ShowCombatPage");
            var (area, enemy) = database.CombatAreas.Where(a => session.Combat.CanEnter(a.RequiredLevel, "melee") && session.Combat.Gate(a.Id).Length == 0)
                .SelectMany(a => a.Enemies.Where(e => session.Combat.CanEnter(e.Level, "melee")).Select(e => (a, e))).Last();
            Assert.IsTrue(session.Combat.StartAreaCombat(area, enemy, "melee"), session.Combat.LastMessage);
            void Pictures() { for (int i = 0; i < 4; i++) { Picture(1000); Panel.UpdateAnimation(0f, 0f, false); } }
            Pictures();
            var run = root.Q<Button>("combat-stage-run");
            Assert.AreEqual(("Run Away", true, DisplayStyle.Flex), (run.text, run.enabledSelf, run.resolvedStyle.display));
            StringAssert.Contains("back at full health", run.tooltip);
            Click(run);
            Pictures();
            Assert.AreEqual((false, true), (session.Combat.IsActive, session.Combat.CurrentEnemy == null));
            Assert.AreEqual(0f, run.worldBound.width, "nothing to run from");
            Assert.AreEqual($"You ran away from {enemy.DisplayName}.", root.Q<Label>("combat-choice-note").text);
            Assert.AreEqual("Fight", root.Q<Button>("enemy-fight").text);
            Click(root.Q("enemy-fight"));
            Assert.AreEqual((true, enemy), (session.Combat.IsActive, session.Combat.CurrentEnemy), "one click, and it begins again");
        }

        // The enemies whose card says that the player is hurt. The line of the fight itself has to agree.
        private int HurtEnemies(GameSession session)
        {
            int hurt = 0;
            var combat = session.Combat;
            var clock = combat.Clock();
            combat.Clock = () => clock; // nobody rests while the test looks around
            foreach (string style in Classes)
                foreach (var area in database.CombatAreas.Where(a => combat.CanEnter(a.RequiredLevel, style) && combat.Gate(a.Id).Length == 0))
                    foreach (var enemy in area.Enemies.Where(e => combat.CanEnter(e.Level, style)))
                    {
                        var (word, text) = combat.OutlookSoon(enemy, style, double.PositiveInfinity).Value;
                        Assert.IsTrue(combat.StartAreaCombat(area, enemy, style), combat.LastMessage);
                        string fight = combat.SurvivalText;
                        combat.Stop();
                        string where = $"{style}, {enemy.Id}: the list says {word}, {text}, the fight {fight}";
                        if (fight == CombatManager.HurtText) Assert.AreEqual(FightSafety.Dangerous, word, where);
                        if (!text.StartsWith(CombatManager.HurtText)) continue;
                        Assert.IsTrue(fight == CombatManager.HurtText || fight.StartsWith("You won't last long here."), where);
                        hurt++;
                    }
            return hurt;
        }

        [Test]
        public void EveryPlaceHasItsOwnPictureWithoutTheRedCross()
        {
            foreach (var area in database.CombatAreas)
            {
                Assert.IsTrue(PlacePictures.Cuts.TryGetValue(area.Id, out var cut), area.Id);
                Assert.IsTrue(cut.x >= 0 && cut.y >= 0 && cut.x + cut.size <= PlacePictures.MapWidth && cut.y + cut.size <= PlacePictures.MapHeight, area.Id);
                var image = new Image();
                PlacePictures.Show(image, area.Id);
                Assert.IsNotNull(image.image, area.Id);
            }
        }

        [Test]
        public void ASurgeShowsOnTheClassAndOnTheCombatButton()
        {
            var session = Play(5, false);
            var dot = CombatButton.Q<Label>(className: "nav-tile__count");
            Assert.IsFalse(dot.ClassListContains("nav-tile__count--dot"));
            session.SkillEvents.Start("ranged");
            Call("RefreshSkillSurge");
            Assert.IsTrue(root.Q("class-ranged").ClassListContains("skill-row--surge"));
            Assert.IsTrue(dot.ClassListContains("nav-tile__count--dot"));
        }

        [Test]
        public void APhoneKeepsTheFourInItsMenu()
        {
            Set("phoneLayout", true);
            root.AddToClassList("phone");
            Play(5, false);
            Assert.IsNull(CombatButton);
            Assert.AreEqual(16, root.Q("skill-list").Query(className: "skill-row").ToList().Count(r => !r.ClassListContains("nav-tile")));
            Call("Select", database.Get("defence"));
            Assert.AreEqual("defence", PageClass);
        }

        [Test]
        public void TheKeyOfCombatTakesNobodysOwnKey()
        {
            var table = new Shortcuts(database);
            var key = table.KeyOf(Shortcuts.Combat);
            table.Set(Shortcuts.Party, key);
            Assert.AreEqual(Shortcuts.Party, table.ActionFor(key).Id);
        }
    }
}
