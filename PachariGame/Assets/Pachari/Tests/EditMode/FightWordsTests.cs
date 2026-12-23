using System;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Pachari.Game;
using Pachari.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>What is written in a fight can be read: on the warning bar of every kind of move, at the edge of the picture, and in large numbers.</summary>
    public class FightWordsTests : PageTests
    {
        [Test]
        public void TheWarningOfEveryMoveCanBeRead()
        {
            foreach (MoveLook look in Enum.GetValues(typeof(MoveLook)))
            {
                var (first, _) = BossMoveFx.ColoursOf(look);
                Assert.GreaterOrEqual(BossMoveFx.Contrast(new Color32(255, 250, 232, 255), BossMoveFx.UnderWords(first)), BossMoveFx.LeastContrast, look.ToString());
            }
            Assert.AreEqual(21f, BossMoveFx.Contrast(Color.white, Color.black), .01f);
        }

        [Test]
        public void ALongNameMovesInsideThePicture()
        {
            Assert.IsNull(FightEffects.LeftInside(300f, 100f, 500f));
            Assert.AreEqual(292f, FightEffects.LeftInside(400f, 200f, 500f));
            Assert.IsNull(FightEffects.LeftInside(292f, 200f, 500f), "it stays there");
            Assert.AreEqual(0f, FightEffects.LeftInside(100f, 600f, 500f));
            Assert.IsNull(FightEffects.LeftInside(100f, float.NaN, float.NaN), "nothing has a size yet");
        }

        [Test]
        public void LargeHealthHasItsCommaInEveryFight()
        {
            var session = Play(99, false);
            Call("Bind", session);
            var boss = database.Dungeons.SelectMany(d => d.Waves).Select(w => w.Enemy).OrderByDescending(e => e.MaximumHealth).First();
            Assert.Greater(boss.MaximumHealth, 1000);
            typeof(CombatManager).GetMethod("SpawnEnemy", Hidden).Invoke(session.Combat, new object[] { boss, false });
            var panel = Get("combatPanel");
            panel.GetType().GetMethod("RefreshState", Hidden).Invoke(panel, null);
            StringAssert.Contains($"{boss.MaximumHealth:N0} / {boss.MaximumHealth:N0} HP", root.Q<Label>("combat-stage-enemy-health").text);
            foreach (var label in root.Query<Label>().ToList().Where(l => l.text != null && l.text.Contains(" HP"))) StringAssert.DoesNotMatch(@"\d{4,} (?:HP|/)", label.text);
        }
    }
}
