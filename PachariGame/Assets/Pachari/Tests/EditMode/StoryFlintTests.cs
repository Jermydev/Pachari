using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.UI;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>The pages that stop at the flint, and go on when the third spark has caught.</summary>
    public class StoryFlintTests : PageTests
    {
        private GameSession session;
        private FlintStone Flint => (FlintStone)Get("flint");
        private Button Close => root.Q<Button>("act-ending-close");
        private string Shown => string.Join("\n\n", root.Q("act-ending-texts").Query<Label>(className: "act-ending__text").ToList().Select(l => l.text));

        private void Start()
        {
            session = GameSession.CreateNew(0, "Spark", DateTime.UtcNow, database);
            Call("Bind", session);
            Set("bankRow", null); // nothing is laid out, see EveryPageTests
            session.Fire.SawPrologue();
            session.Quests.TakeNext();
        }

        private static string Text(string page) => page == StoryFlints.FirstFire ? StoryTexts.Acts[1].opening : StoryPlaces.Pages().Single(p => p.Title == page).Text;

        [Test]
        public void EveryPlaceStandsOnceInItsPageAndSomethingFollows()
        {
            foreach (var (page, until) in StoryFlints.Places)
            {
                string text = Text(page), before = StoryFlints.Before(page, text);
                Assert.IsNotNull(before, page);
                StringAssert.EndsWith(until, before);
                Assert.AreEqual(text.IndexOf(until), text.LastIndexOf(until), page);
                Assert.Greater(text.Length - before.Length, 100, page + ": what follows");
            }
            Assert.IsNull(StoryFlints.Before("Lucky Twice", Text("Lucky Twice")));
        }

        [Test]
        public void TwoSparksGoOutAndTheThirdBringsTheRest()
        {
            Start();
            Call("ShowQuests");
            Call("ShowBeginning");
            string whole = StoryTexts.Acts[1].opening;
            StringAssert.EndsWith("strike the flint.", Shown);
            StringAssert.DoesNotContain("third spark", root.Q("act-ending").Query<Label>().ToList().Aggregate("", (all, l) => all + l.text));
            int sparks = 0, burning = 0;
            Flint.Sparked += () => sparks++;
            Flint.Burning += () => burning++;
            var stone = Flint;
            stone.Strike();
            stone.Strike();
            Assert.AreEqual((2, false), (sparks, stone.Burns));
            StringAssert.EndsWith("strike the flint.", Shown);
            stone.Strike();
            stone.Strike();
            Assert.AreEqual((2, true, 3), (sparks, stone.Burns, stone.Struck), "a fourth time does nothing");
            typeof(FlintStone).GetField("Burning", Hidden).GetValue(stone).GetType().GetMethod("Invoke").Invoke(typeof(FlintStone).GetField("Burning", Hidden).GetValue(stone), null); // the flame has grown
            Assert.AreEqual(1, burning);
            Assert.IsNull(Flint);
            Assert.AreEqual(string.Join("\n\n", BookText.Paragraphs(whole).Select(p => p.StartsWith("### ") ? p.Substring(4) : BookText.Marked(p))), Shown, "word for word, and nothing twice");
            Assert.AreEqual("Close", Close.text);
            Assert.IsTrue(session.Fire.BeginningWaits, "it is read when the window is closed");
            Call("CloseActEnding");
            Assert.IsNull(root.Q("act-ending"));
            Assert.IsFalse(session.Fire.BeginningWaits);
        }

        [Test]
        public void WhoeverDoesNotStrikeReadsOn()
        {
            Start();
            Call("ShowQuests");
            Call("ShowBeginning");
            Assert.AreEqual("Read on", Close.text);
            Call("CloseActEnding"); // the button after a while, or Escape
            Assert.IsNotNull(root.Q("act-ending"), "the rest of the page, not the end of it");
            StringAssert.Contains("The third spark catches.", Shown);
            Assert.AreEqual("Close", Close.text);
            Call("CloseActEnding");
            Assert.IsNull(root.Q("act-ending"));
        }

        [Test]
        public void TheOtherPagesStopThereToo()
        {
            Start();
            foreach (string page in StoryFlints.Places.Skip(1).Select(p => p.page))
            {
                Call("ReadFire", session.Fire.All.Single(p => p.Title == page));
                Assert.IsNotNull(Flint, page);
                Assert.IsNull(Flint.Q(className: "flint__words"), "without explanation");
                int turns = 0;
                while (root.Q("act-ending") != null) { Assert.Less(turns++, 6); Call("CloseActEnding"); }
            }
            Call("ReadFire", session.Fire.All.First(p => p.Title == "Lucky Twice"));
            Assert.IsNull(Flint);
            Call("RemoveActEnding");
        }
    }
}
