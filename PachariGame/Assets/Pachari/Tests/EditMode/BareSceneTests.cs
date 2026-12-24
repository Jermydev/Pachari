using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.UI;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>The eye beside the question mark: it takes a skill's page away and brings it back, and nothing else stops.</summary>
    public class BareSceneTests : PageTests
    {
        private VisualElement Host => root.Q("skill-detail-host");
        private bool IsBare => Host.ClassListContains("skill-detail-host--bare");
        private bool HasEye => root.Q("eye-mark").style.display != DisplayStyle.None;

        private void Open(string skill) { Call("Select", database.Get(skill)); Call("MoveHelpAlong", 0f); }

        [Test]
        public void EverySkillPageHasTheEyeAndNoOtherPage()
        {
            Play(1, false);
            foreach (var skill in database.Skills) { Open(skill.Id); Assert.IsTrue(HasEye, skill.Id); }
            foreach (string page in new[] { "ShowBank", "ShowCamp", "ShowTown", "ShowShop", "ShowQuests" }) { Call(page); Call("MoveHelpAlong", 0f); Assert.IsFalse(HasEye, page); }
        }

        [Test]
        public void EscapeBringsThePageBack()
        {
            Play(1, false);
            Open("smithing");
            Call("SetSceneBare", true);
            Assert.IsTrue(IsBare);
            Assert.IsTrue(HasEye, "it stays, or nobody would find the way back");
            Assert.AreEqual(true, Call("CloseTopWindow"));
            Assert.IsFalse(IsBare);
        }

        [Test]
        public void AWindowOverItClosesFirst()
        {
            Play(1, false);
            Open("fishing");
            Call("SetSceneBare", true);
            Call("ShowHelp", "gathering", false);
            Call("CloseTopWindow");
            Assert.IsTrue(IsBare, "Escape closed the window and nothing else");
            Call("CloseTopWindow");
            Assert.IsFalse(IsBare);
        }

        [Test]
        public void AnotherPageBringsThePanelsBack()
        {
            Play(1, false);
            Open("fishing");
            Call("SetSceneBare", true);
            Open("smithing");
            Assert.IsFalse(IsBare);
            Call("SetSceneBare", true);
            Call("ShowBank");
            Assert.IsFalse(IsBare);
        }

        [Test]
        public void TheWorkGoesOn()
        {
            var session = Play(1, false);
            Open("woodcutting");
            var action = database.Get("woodcutting").Actions.First(a => a != null && a.RequiredLevel <= 1);
            Assert.IsTrue(session.Runner.TryStart(action));
            Call("SetSceneBare", true);
            Assert.AreSame(action, session.Runner.Current);
            session.Runner.Tick(action.Duration + 1f);
            Assert.AreSame(action, session.Runner.Current);
        }
    }
}
