using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Skills;
using Pachari.UI;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>
    /// The player asked for it: no page of a fight says how long they stand, or how many wins and how much XP there are until they fall. How long the potions and arrows last
    /// is the one time that is told.
    /// </summary>
    public class NoCountdownTests : PageTests
    {
        private static readonly string[] Classes = { "melee", "ranged", "magic" };
        private static readonly string[] Forbidden = { "before you fall", "until you fall", "until you die", "hold out", "won't last" };

        private CombatPanel Panel => (CombatPanel)Get("combatPanel");
        private void Pictures()
        {
            Panel.UpdateAnimation(0, .05f, false);
            Call("RefreshNowBar");
            for (int i = 0; i < 3; i++) Picture(50);
        }

        private static bool IsShown(VisualElement element)
        {
            for (; element != null; element = element.parent) if (element.style.display == DisplayStyle.None) return false;
            return true;
        }

        /// <summary>Everything that can be read there, with what comes up when one points at it.</summary>
        private static string Read(VisualElement page) => string.Join("\n", page.Query<VisualElement>().ToList().Where(IsShown).SelectMany(e => new[] { (e as TextElement)?.text, e.tooltip }).Where(t => !string.IsNullOrEmpty(t)));

        private static void AssertNoCountdown(string page, string where)
        {
            foreach (string words in Forbidden) StringAssert.DoesNotContain(words, page.ToLowerInvariant(), where);
        }

        private static void Open(GameSession session, SkillDatabase database)
        {
            foreach (string id in database.CombatAreas.Select(a => a.Id).Concat(database.CombatAreas.SelectMany(a => a.Enemies).Select(e => e.Id)).Concat(database.Dungeons.Select(d => d.Id))) session.Combat.Records[id] = 1000;
            foreach (var dungeon in database.Dungeons) DungeonSimulation.Open(session, dungeon.Id);
        }

        [Test] public void NoPageOfAFightCountsDownToAFall() => Cases.Run(this);
        private void NoPageOfAFightCountsDownToAFall([ValueSource(nameof(Classes))] string style, [Values(0, 3, 1_000_000)] int potions, [Values(0, 1_000_000)] int ammo)
        {
            if (style != "ranged" && ammo > 0) return;
            const int level = 60;
            var session = RaidSimulation.Crafted(database, level, potions);
            foreach (var item in database.AllItems.Where(i => i.IsAmmo && session.Inventory.Count(i.Id) > 0)) session.Inventory.Set(item.Id, ammo);
            Open(session, database);
            Call("Bind", session);
            Call("Select", database.Get(style));
            foreach (var area in database.CombatAreas.Where(a => a.RequiredLevel <= level))
                foreach (var enemy in new[] { area.Enemies[0], area.Enemies[^1] }.Where(e => e.Level <= level))
                {
                    string where = $"{style}, {potions} potions, {ammo} arrows, {enemy.Id}";
                    Panel.ShowArea(area.Id, enemy.Id);
                    Pictures();
                    AssertNoCountdown(Read(root), "before " + where);
                    Assert.IsTrue(session.Combat.StartAreaCombat(area, enemy, style), session.Combat.LastMessage);
                    Pictures();
                    AssertNoCountdown(Read(root), "in the fight " + where);
                    session.Combat.Stop();
                }
            foreach (var dungeon in database.Dungeons.Where(d => d.RecommendedLevel <= level))
            {
                string where = $"{style}, {potions} potions, {ammo} arrows, {dungeon.Id}";
                Panel.ShowDungeon(dungeon.Id);
                Pictures();
                AssertNoCountdown(Read(root), "before " + where);
                Assert.IsTrue(session.Combat.StartDungeon(dungeon, style), session.Combat.LastMessage);
                Pictures();
                AssertNoCountdown(Read(root), "in the run " + where);
                Call("ShowStopAfter", Call("RunningWork"));
                Picture(50);
                string window = Read(root.Q("stop-after-window"));
                StringAssert.Contains("Run again", window);
                AssertNoCountdown(window, "to run it again " + where);
                Call("CloseStopAfter");
                session.Combat.Stop();
            }
        }

        /// <summary>A fight that is lost in a moment still has its one short warning, before it and in it.</summary>
        [Test]
        public void AFightThatIsLostSoonSaysThatTheEnemyIsTooStrong()
        {
            foreach (int level in new[] { 20, 30, 40, 50, 60, 70, 80 })
            {
                var session = RaidSimulation.Crafted(database, level, 0);
                Open(session, database);
                foreach (var area in database.CombatAreas.Where(a => a.RequiredLevel <= level + 10))
                    foreach (var enemy in area.Enemies)
                    {
                        if (!session.Combat.StartAreaCombat(area, enemy, "melee")) continue;
                        bool isIt = session.Combat.SurvivalText.StartsWith(CombatManager.TooStrongText);
                        session.Combat.Stop();
                        if (!isIt) continue;
                        Call("Bind", session);
                        Call("Select", database.Get("melee"));
                        Panel.ShowArea(area.Id, enemy.Id);
                        Pictures();
                        StringAssert.Contains(CombatManager.TooStrongText, Read(root), "before " + enemy.Id);
                        Assert.IsTrue(session.Combat.StartAreaCombat(area, enemy, "melee"));
                        Pictures();
                        string page = Read(root);
                        StringAssert.Contains(CombatManager.TooStrongText, page, "in the fight with " + enemy.Id);
                        AssertNoCountdown(page, enemy.Id);
                        return;
                    }
            }
            Assert.Fail("nobody is too strong");
        }

        /// <summary>The third choice has one name everywhere: in the window, on the card after a run, in the bar and in the help.</summary>
        [Test]
        public void TheRunsWithoutANumberHaveOneName()
        {
            var session = RaidSimulation.Crafted(database, 99);
            Open(session, database);
            Call("Bind", session);
            Call("Select", database.Get("melee"));
            var dungeon = database.Dungeons.OrderBy(d => d.RecommendedLevel).First();
            Assert.IsTrue(session.Combat.StartDungeon(dungeon, "melee"), session.Combat.LastMessage);
            Pictures();
            Call("ShowStopAfter", Call("RunningWork"));
            var choice = root.Q("stop-after-window").Query<Button>().ToList().Single(b => b.text == WorkGoal.UntilFallName);
            Assert.AreEqual(WorkGoal.UntilFallHelp, choice.tooltip);
            Call("CloseStopAfter");
            string id = WorkGoals.DungeonId(dungeon.Id);
            Assert.IsTrue(session.WorkGoals.SetRunsUntilFall(id, "melee"));
            Call("RefreshStopAfter");
            Assert.AreEqual(WorkGoal.UntilFallName, root.Q("stop-after").Q<Label>(className: "stop-after__state").text);
            StringAssert.Contains(WorkGoal.UntilFallName, root.Q("stop-after").tooltip);
            session.WorkGoals.Clear(id);
            for (int i = 0; i < 4 * 7200 && session.Combat.IsActive; i++) session.Combat.Tick(.25f);
            Assert.IsFalse(session.Combat.IsActive || session.Combat.IsDead, "the run is won");
            Pictures();
            Call("TickDungeonDone");
            var card = root.Q("dungeon-done");
            Assert.AreEqual(WorkGoal.UntilFallHelp, card.Query<Button>().ToList().Single(b => b.text == WorkGoal.UntilFallName).tooltip);
            AssertNoCountdown(Read(card), "after a run");
            Assert.IsTrue(HelpBook.Pages.SelectMany(p => p.Cards).Any(c => c.Text.Contains($"10 times or {WorkGoal.UntilFallName}.")), "in the help");
        }

        private sealed class Clock : IRaidClock { public DateTime LocalNow => RaidSimulation.ComingSaturday; }

        [Test] public void NeitherDoRaidsDungeonsTogetherAndTheTower() => Cases.Run(this);
        private void NeitherDoRaidsDungeonsTogetherAndTheTower([ValueSource(nameof(Classes))] string style, [Values(0, 3, 1000)] int potions)
        {
            var session = RaidSimulation.Crafted(database, 60, potions);
            Open(session, database);
            session.Raids.Clock = new Clock();
            session.Raids.Mark = new ClockMark();
            session.Raids.SetCamp(true, 1, 1, new[] { (1UL, "Me"), (2UL, "Rowan") });
            session.Raids.Tick(1);
            var raid = new RaidView(database);
            raid.Bind(session);
            raid.Visible = true;
            session.Raids.UseStyle(style);
            foreach (var boss in RaidCatalog.Bosses.Append(RaidCatalog.Giant).Concat(session.Raids.Dungeons))
            {
                raid.ShowPage(boss.IsDungeon);
                if (boss.IsDungeon) session.Raids.ChooseDungeon(boss.Id); else raid.LookAt(boss.Id);
                raid.Refresh();
                AssertNoCountdown(Read(raid.Element), $"{style}, {potions} potions, {boss.Name}");
            }
            var climb = new TowerView(database, () => { });
            climb.Bind(session);
            climb.Visible = true;
            session.Tower.UseStyle(style);
            climb.Refresh();
            AssertNoCountdown(Read(climb.Element), "at the gate");
            Assert.IsTrue(session.Tower.Enter());
            for (int i = 0; i < 400 && session.Tower.IsRunning; i++)
            {
                session.Tower.Tick(.5f);
                if (i % 20 == 0) climb.Refresh();
                if (i % 20 == 0) AssertNoCountdown(Read(climb.Element), $"{style}, {potions} potions, floor {session.Tower.Floor?.Number}");
            }
        }
    }
}
