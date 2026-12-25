using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>The two bars over a fight, as large as they are really drawn: the numbers in them are never cut off when the page is low.</summary>
    public class FightBarsTests : PageTests
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        /// <param name="width">The size of the page: the window divided by the scale of the interface.</param>
        [Test] public void TheNumbersOfBothFightersFitIntoTheirBars() => Cases.Run(this);
        [Case(1920, 1080)]
        [Case(1600, 900)] // 1920 x 1080 and 1366 x 768 with 120 %
        [Case(1516, 947)] // 1280 x 800 with the larger text of a Deck
        private void TheNumbersOfBothFightersFitIntoTheirBars(int width, int height)
        {
            var session = RaidSimulation.Crafted(database, 95, 5000);
            Call("Bind", session);
            session.Fire.SawPrologue();
            typeof(VisualElement).GetMethod("SetSize", Any).Invoke(root.panel.visualTree, new object[] { new Vector2(width, height) });
            root.Q("profile-screen").style.display = DisplayStyle.None;
            // A boss, because its long sheet is what takes the room. She stands alone in her house here.
            var throne = database.Dungeons.Single(d => d.Id == "hollow_throne");
            DungeonSimulation.Open(session, throne.Id);
            var alone = new DungeonDefinition(throne.Id, throne.DisplayName, 95, "", new[] { throne.Waves[^1] }, throne.ChestDrops, throne.Chest);
            Assert.IsTrue(session.Combat.StartDungeon(alone, "melee"), session.Combat.LastMessage);
            Call("Select", database.Get("melee"));
            var panel = (Pachari.UI.CombatPanel)Get("combatPanel");
            panel.Refresh();
            panel.UpdateAnimation(0, .1f);
            root.panel.GetType().GetMethod("ValidateLayout").Invoke(root.panel, null);

            Assert.IsNotEmpty(root.Q<Label>("combat-potion-caption").text, "the line under the player's bar is there");
            foreach (string name in new[] { "combat-stage-player-health", "combat-stage-enemy-health" })
            {
                var number = root.Q<Label>(name);
                Assert.Greater(number.layout.width, 100, name + " is on the page");
                Assert.GreaterOrEqual(number.parent.contentRect.height, number.resolvedStyle.fontSize * 1.2f, name + " is higher than its letters");
            }
            var bars = root.Query(className: "combat-health-card__bar").ToList();
            Assert.AreEqual(2, bars.Count);
            Assert.AreEqual(bars[1].layout.height, bars[0].layout.height, .5f, "both are equally high");
            Assert.LessOrEqual(root.Q("combat-potion-caption").worldBound.yMax, bars[0].parent.worldBound.yMax, "the line stays inside its card");
        }
    }
}
