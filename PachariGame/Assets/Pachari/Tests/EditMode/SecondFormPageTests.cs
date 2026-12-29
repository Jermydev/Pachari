using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.UI;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>The boss that changes, on the real fight page: until the new picture stands there, no word of the page tells of it.</summary>
    public class SecondFormPageTests : PageTests
    {
        private CombatManager combat;

        private string Shown(string name) => root.Q<Label>(name).text;
        private string Moves => string.Join(", ", root.Q("combat-stage-enemy-stats").Query<Label>().ToList().Select(l => l.text));

        private void Redraw()
        {
            var panel = (CombatPanel)Get("combatPanel");
            panel.Refresh();
            panel.UpdateAnimation(0, .1f);
            Call("RefreshNowBar");
        }

        // On the page of the fight, a moment before she changes.
        private void MeetHer()
        {
            var session = RaidSimulation.Crafted(database, 95, 5000);
            combat = session.Combat;
            Call("Bind", session);
            Call("Select", database.Get("melee"));
            DungeonSimulation.Open(session, "hollow_throne");
            Assert.IsTrue(combat.StartDungeon(database.Dungeons.Single(d => d.Id == "hollow_throne"), "melee"), combat.LastMessage);
        }

        private void Until(System.Func<bool> isSo)
        {
            for (int i = 0; i < 100000 && !isSo() && combat.IsActive; i++) combat.Tick(.1f);
            Assert.IsTrue(isSo(), combat.LastMessage);
        }

        [Test]
        public void NothingTellsOfTheMonsterBeforeItStandsThere()
        {
            MeetHer();
            var form = SecondForms.Of("hollow_sovereign");
            Until(() => combat.Form != null);
            Redraw();
            string queen = combat.CurrentEnemy.DisplayName;
            Assert.AreNotEqual(queen, form.Name);
            StringAssert.StartsWith(queen + ", level ", Shown("combat-stage-enemy-name"));
            StringAssert.StartsWith($"Fighting {ItemCatalog.InText(queen)} in ", ((Label)Get("nowText")).text);
            foreach (var move in BossMoves.Of("hollow_sovereign")) StringAssert.Contains(move.Name, Moves);
            foreach (var move in form.Moves) StringAssert.DoesNotContain(move.Name, Moves);
            Assert.AreEqual(combat.CurrentEnemy.Picture, root.Q<Image>("combat-stage-enemy-portrait").image);

            root.Q("form-change").style.display = DisplayStyle.None; // its clock stands still in a test
            var panel = (CombatPanel)Get("combatPanel");
            ((FormChangeFx)typeof(CombatPanel).GetField("formChange", Hidden).GetValue(panel)).Stop();
            Redraw();
            StringAssert.StartsWith(form.Name + ", level ", Shown("combat-stage-enemy-name"));
            StringAssert.StartsWith($"Fighting {ItemCatalog.InText(form.Name)} in ", ((Label)Get("nowText")).text);
            foreach (var move in form.Moves) StringAssert.Contains(move.Name, Moves);
            Assert.AreEqual(form.Picture, root.Q<Image>("combat-stage-enemy-portrait").image);
        }

        [Test]
        public void AnotherProfileEndsTheChangeInTheMiddle()
        {
            MeetHer();
            Until(() => combat.Form != null);
            var change = (FormChangeFx)typeof(CombatPanel).GetField("formChange", Hidden).GetValue(Get("combatPanel"));
            Assert.IsTrue(change.IsPlaying);
            ((CombatPanel)Get("combatPanel")).Unbind();
            Assert.IsFalse(change.IsPlaying, "or the profile page hears the end of it");
        }
    }
}
