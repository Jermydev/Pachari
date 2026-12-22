using NUnit.Framework;
using Pachari.UI;

namespace Pachari.Tests
{
    /// <summary>What a new player sees in the first minutes, on the real screen: one thing at a time, and what "Go there" leads to stands out.</summary>
    public class FirstMinutesTests : PageTests
    {
        private TownView Town => (TownView)Get("town");

        [Test]
        public void NoTipCoversSomebodyInTheTownWhoTalks()
        {
            var session = Play(1, false);
            session.Fire.SawPrologue();
            session.Quests.TakeNext();
            Call("ShowTown");
            Assert.IsFalse((bool)Call("get_IsGuideQuiet"));
            Town.Select("blacksmith");
            Call("RefreshTownRebuild");
            Assert.IsTrue((bool)Call("get_IsGuideQuiet"));
            Call("ShowQuests");
            Assert.IsFalse((bool)Call("get_IsGuideQuiet"), "the window of the town is left behind");
        }
    }
}
