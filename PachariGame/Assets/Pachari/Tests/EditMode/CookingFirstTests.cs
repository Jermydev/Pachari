using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Skills;

namespace Pachari.Tests
{
    /// <summary>Cooking is the first page of all, and there is no fish in the bank: a recipe that takes any fish still says what it needs.</summary>
    public class CookingFirstTests : PageTests
    {
        // As right after the start of the game, when nothing has asked where goods come from.
        private static void AsAfterAStart()
        {
            foreach (string list in new[] { "works", "known" }) typeof(QuestGoods).GetField(list, BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, null);
        }

        [Test]
        public void ThePageOpens([Values(1, 45, 99)] int level)
        {
            var session = Play(level, false);
            Assert.IsFalse(session.Inventory.All.Any(p => p.Value > 0 && database.FindItem(p.Key)?.FilletTier > 0), "no fish");
            AsAfterAStart();
            Call("Select", database.Get("cooking"));
        }

        [Test]
        public void EveryRecipeForAnyFishSaysWhatIsMissing()
        {
            var session = Play(1, false);
            var needs = database.Get("cooking").Actions.Where(a => a != null).SelectMany(a => a.Ingredients).Where(i => i.IsAnyFish).ToList();
            Assert.IsNotEmpty(needs);
            foreach (var need in needs)
            {
                AsAfterAStart();
                var missing = QuestGoods.MissingFor(session, database, need);
                if (need.fishTier > 1) Assert.IsTrue(missing.Any(m => m.skill.Id == "fishing"), $"fish of kind {need.fishTier}");
            }
        }
    }
}
