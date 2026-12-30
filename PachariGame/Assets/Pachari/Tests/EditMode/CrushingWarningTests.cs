using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using Pachari.UI;
using UnityEditor;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>
    /// No crushing blow without a warning before: in raids, at the giant, in dungeons done together and in the tower, for the style of
    /// now and for every style the player could change to. And a style that can be crushed is never the advice.
    /// </summary>
    public class CrushingWarningTests
    {
        private static readonly string[] Styles = RaidFighter.Styles;
        private static readonly EquipmentSlot[] Armour = { EquipmentSlot.Helmet, EquipmentSlot.Chest, EquipmentSlot.Legs, EquipmentSlot.Boots };
        private SkillDatabase database;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
        }

        private sealed class Clock : IRaidClock { public DateTime LocalNow => RaidSimulation.ComingSaturday; }

        private static void Strip(GameSession session, string style)
        {
            foreach (var slot in Armour) session.Equipment.Unequip(style, slot, session.Inventory);
        }

        // A fighter in good armour, but with none for some of the styles.
        private GameSession Fighter(int level, params string[] bare)
        {
            var session = FightClimb.Fighter(database, level, level);
            foreach (string style in bare) Strip(session, style);
            session.Raids.Clock = new Clock();
            session.Raids.Mark = new ClockMark();
            session.Raids.SetCamp(true, 1, 1, new[] { (1UL, "Me"), (2UL, "Rowan") });
            session.Raids.Tick(1);
            return session;
        }

        // Every way to have armour for some of the styles only.
        private static IEnumerable<string[]> SomeBare() => Enumerable.Range(0, 8).Select(mask => Styles.Where((_, i) => (mask & 1 << i) != 0).ToArray());

        private static bool IsShown(VisualElement element)
        {
            for (; element != null; element = element.parent) if (element.style.display == DisplayStyle.None) return false;
            return true;
        }
        private static string Texts(VisualElement view) => string.Join("\n", view.Query<Label>().ToList().Where(IsShown).Select(l => l.text));
        private static Button StyleButton(VisualElement view, string name) => view.Query<Button>(name).ToList().Single(IsShown);

        // What the page must say: the style of now is crushed, or another one would be.
        private static void AssertSaid(string page, string now, Func<string, bool> isCrushed, string where)
        {
            Assert.AreEqual(isCrushed(now), page.Contains(CombatManager.CrushingText), where);
            foreach (string other in Styles.Where(s => s != now && isCrushed(s)))
                Assert.IsTrue(page.Split('\n').Any(l => l.Contains(CombatManager.StyleName(other)) && (l.Contains("Do not change to") || l.Contains("The same as"))), $"{where}: {other}\n{page}");
        }

        [Test]
        public void EveryRaidTheGiantAndEveryGroupDungeonSayItForEveryStyle([Values(60, 99)] int level)
        {
            foreach (var bare in SomeBare())
            {
                var session = Fighter(level, bare);
                var raids = session.Raids;
                var view = new RaidView(database);
                view.Bind(session);
                view.Visible = true;
                foreach (var boss in RaidCatalog.Bosses.Append(RaidCatalog.Giant).Concat(raids.Dungeons))
                {
                    view.ShowPage(boss.IsDungeon);
                    if (boss.IsDungeon) raids.ChooseDungeon(boss.Id); else view.LookAt(boss.Id);
                    foreach (string now in Styles)
                    {
                        raids.UseStyle(now);
                        view.Refresh();
                        // The same foes as in the fight itself (Raids.Tick).
                        bool IsCrushed(string style) => Enumerable.Range(0, boss.Phases).Any(p => session.Combat.CrushingChance(boss.Foe(p, raids.BestLevel), style, boss.Dungeon) > 0);
                        string where = $"level {level}, no armour for {string.Join(", ", bare)}, {boss.Name}, {now}";
                        AssertSaid(Texts(view.Element), now, IsCrushed, where);
                        foreach (string style in Styles)
                        {
                            var button = StyleButton(view.Element, "raid-style-" + style);
                            Assert.AreEqual(IsCrushed(style), button.ClassListContains("raid-styles__button--risky"), where);
                            Assert.IsFalse(IsCrushed(style) && button.ClassListContains("raid-styles__button--weak"), where + ": advised");
                        }
                    }
                }
            }
        }

        [Test]
        public void TheGiantIsAsStrongAsTheBestStyleAlsoForAWeakerOne()
        {
            var session = Fighter(30);
            session.Skills.SetXp("melee", XpTable.XpForLevel(90));
            var combat = session.Combat;
            Assert.AreEqual(90, combat.BestStyleLevel);
            Assert.Greater(combat.CrushingChance(RaidCatalog.Giant.Foe(1, session.Raids.BestLevel), "ranged"), 0);
            Assert.IsTrue(combat.CanBeCrushed(RaidCatalog.Giant, "ranged"));
            Assert.IsFalse(combat.IsStrongEnoughInGroup(database.FindItem("divine_health_potion"), RaidCatalog.Giant, "ranged", 2));
        }

        [Test] public void TheTowerSaysItAtTheGateOnTheFloorAndForTheFloorAbove() => Cases.Run(this);
        private void TheTowerSaysItAtTheGateOnTheFloorAndForTheFloorAbove([ValueSource(nameof(Styles))] string now)
        {
            foreach (var bare in SomeBare())
            {
                var session = Fighter(99, bare);
                var tower = session.Tower;
                var view = new TowerView(database, () => { });
                view.Bind(session);
                view.Visible = true;
                tower.UseStyle(now);
                view.Refresh();
                string where = $"no armour for {string.Join(", ", bare)}, {now}";
                bool isBare = bare.Contains(now);
                StringAssert.Contains("one blow can take all your health", isBare ? Texts(view.Element).ToLowerInvariant() : "one blow can take all your health", where);
                Assert.AreEqual(isBare, session.Combat.TowerWarning(now).Length > 0, where);
                foreach (string style in Styles) Assert.AreEqual(bare.Contains(style), StyleButton(view.Element, "tower-style-" + style).ClassListContains("raid-styles__button--risky"), where);

                Assert.IsTrue(tower.Enter());
                view.Refresh();
                bool IsCrushed(string style) => session.Combat.CrushingChance(tower.Floor.Foe, style) > 0;
                AssertSaid(Texts(view.Element), now, IsCrushed, where);
                Assert.AreEqual(session.Combat.CrushingChance(tower.Next.Foe, now) > 0, tower.NextAdvice.StartsWith("One blow can take all your health there"), where);
                foreach (string style in bare)
                {
                    Assert.AreNotEqual(style, tower.AdvisedStyle(tower.Floor), where);
                    StringAssert.DoesNotContain($"Change to {CombatManager.StyleName(style)}", tower.NextAdvice, where);
                }
            }
        }

        [Test]
        public void TheGateNamesTheFirstFloorThatIsTooHard()
        {
            var pool = TowerCatalog.Pool(database);
            for (int older = 0; older <= 6; older++)
            {
                var combat = FightClimb.Fighter(database, 90, 90, older).Combat;
                int first = Enumerable.Range(1, 80).FirstOrDefault(n => combat.CrushingChance(TowerCatalog.Floor(pool, 739000, n).Foe, "melee") > 0);
                Assert.AreEqual(first, combat.FirstCrushingFloor("melee"), $"{older} sets older");
                if (first > 1) StringAssert.StartsWith($"From floor {first} on one blow", combat.TowerWarning("melee"));
            }
        }

        private static string[] WordsOf(string texts) =>
            System.Text.RegularExpressions.Regex.Matches(texts.ToLowerInvariant(), @"[\w'%]+").Cast<System.Text.RegularExpressions.Match>().Select(m => m.Value).OrderBy(x => x, StringComparer.Ordinal).ToArray();

        [Test]
        public void OnAPhoneTheTowerKeepsEveryWordAndTheWayOut()
        {
            var view = new TowerView(database, () => { });
            view.Bind(Fighter(99));
            view.Visible = true;
            string before = Texts(view.Element);
            var leave = view.Element.Q<Button>("tower-leave");
            var column = leave.parent;
            for (int i = 0; i < 2; i++) view.ArrangeForPhone(true);
            // The computer writes some of it in two lines, and the phone has headings in capitals: the words are the same.
            CollectionAssert.AreEqual(WordsOf(before), WordsOf(Texts(view.Element)));
            Assert.AreEqual(1, view.Element.Query<ScrollView>().ToList().Count);
            Assert.IsTrue(leave.parent.ClassListContains("raid-fight__scene"));
            for (int i = 0; i < 2; i++) view.ArrangeForPhone(false);
            Assert.AreEqual(before, Texts(view.Element), "on a computer it is as it was");
            Assert.AreSame(column, leave.parent);
            Assert.IsEmpty(view.Element.Query<ScrollView>().ToList());
        }

        [Test]
        public void OnAFloorARiskyStyleTakesASecondClick()
        {
            var session = Fighter(99, "ranged");
            var view = new TowerView(database, () => { });
            view.Bind(session);
            view.Visible = true;
            session.Tower.UseStyle("melee");
            session.Tower.Enter();
            view.ChooseStyle("ranged");
            Assert.AreEqual("melee", session.Tower.Style);
            StringAssert.Contains("Click Ranger again to change anyway.", Texts(view.Element));
            view.ChooseStyle("magic");
            Assert.AreEqual("magic", session.Tower.Style, "a safe one changes at once");
            view.ChooseStyle("ranged");
            Assert.AreEqual("magic", session.Tower.Style, "the question was about another moment");
            view.ChooseStyle("ranged");
            Assert.AreEqual("ranged", session.Tower.Style);
            StringAssert.Contains(CombatManager.CrushingText, Texts(view.Element));
        }

        [Test]
        public void AGearSetIsPutOnButAsksBeforeItsRiskyStyleIsFoughtIn()
        {
            var session = Fighter(99, "ranged");
            var set = session.GearSets.SaveNew("ranged");
            session.Tower.UseStyle("melee");
            session.Tower.Enter();
            session.GearSets.Wear(set, fightWithIt: true);
            Assert.AreEqual("melee", session.Tower.Style);
            Assert.IsTrue(session.Tower.IsRiskyChange("ranged"));
        }

        [Test]
        public void TheGiantsCardNamesTheGoldItPays()
        {
            var session = Fighter(80);
            var view = new RaidView(database);
            view.Bind(session);
            view.Visible = true;
            view.LookAt(RaidCatalog.Giant.Id);
            // The amount stands on the shelf, the word below it.
            StringAssert.IsMatch($@"{RaidCatalog.GiantGold(80):N0}\s+Gold", Texts(view.Element));
        }
    }
}
