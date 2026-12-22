using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.UI;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>The long texts of the story stand on the page like in a book: paragraphs apart, a conversation close together, and the board tells one sentence.</summary>
    public class BookTextTests
    {
        private const string Told = "The road goes up through the pines, and nobody speaks until the fire of the camp is small behind them.",
            Said = "\u201CIs it far?\u201D asks Wren.", Answer = "Bramble shrugs. \u201CTo the soup or to the king?\u201D";

        [Test]
        public void AnEmptyLinePartsTheParagraphs()
        {
            CollectionAssert.AreEqual(new[] { Told, Said, Answer }, BookText.Paragraphs($"{Told}\n\n{Said}\r\n\r\n\n{Answer}\n"));
            CollectionAssert.AreEqual(new[] { Told }, BookText.Paragraphs(Told));
            CollectionAssert.IsEmpty(BookText.Paragraphs(null));
        }

        [Test]
        public void EachParagraphHasItsLabelAndAConversationStandsTogether()
        {
            var page = BookText.Page(string.Join("\n\n", Told, Said, Answer, Told, Said), "stories__text");
            var labels = page.Children().Cast<Label>().ToList();
            CollectionAssert.AreEqual(new[] { Told, Said, Answer, Told, Said }, labels.Select(l => l.text));
            CollectionAssert.AreEqual(new[] { true, false, false, false, false }, labels.Select(l => l.ClassListContains("book__paragraph--first")));
            CollectionAssert.AreEqual(new[] { false, false, true, false, false }, labels.Select(l => l.ClassListContains("book__paragraph--talk")));
            Assert.IsTrue(labels.All(l => l.ClassListContains("stories__text")));
        }

        [Test]
        public void ALongParagraphIsToldAlsoWhenSomebodySpeaksInIt()
        {
            Assert.IsTrue(BookText.IsSpoken(Said));
            Assert.IsTrue(BookText.IsSpoken(Answer));
            Assert.IsTrue(BookText.IsSpoken("\"" + Told + Told + "\""), "it begins with what is said");
            Assert.IsFalse(BookText.IsSpoken(Told));
            Assert.IsFalse(BookText.IsSpoken($"{Told} {Told} {Answer}"));
        }

        [Test]
        public void TheMarksOfTheWriterAreShownAndNothingElseIsATag()
        {
            var label = BookText.Page("**Bramble** ships <b>his</b> oars. *Once more,* he said.", "stories__text", "Ace").Q<Label>();
            Assert.IsTrue(label.enableRichText);
            Assert.AreEqual("<b>Bramble</b> ships <noparse><</noparse>b>his<noparse><</noparse>/b> oars. <i>Once more,</i> he said.", label.text);
            Assert.IsFalse(BookText.Page("*{name}*", "stories__text", "<b>").Q<Label>().enableRichText, "never beside a name");
            Assert.AreEqual("Bramble waits.", BookText.FirstSentence("**Bramble** waits. *Tick.*"));
        }

        [Test]
        public void ASmallHeadingStandsAlone()
        {
            var page = BookText.Page("It rains.\n\n### Whoever is still out there\n\nA man comes.", "stories__text");
            CollectionAssert.AreEqual(new[] { "It rains.", "Whoever is still out there", "A man comes." }, page.Query<Label>().ToList().Select(l => l.text));
            Assert.AreEqual(1, page.Query(className: "book__heading").ToList().Count);
        }

        [Test]
        public void TheFirstSentenceNeverStopsInTheMiddleOfASpeech()
        {
            Assert.AreEqual("It snows.", BookText.FirstSentence("It snows. Nobody has seen that."));
            Assert.AreEqual("It snows", BookText.FirstSentence("It snows"));
            Assert.AreEqual("\u201CStop! Not there,\u201D says Wren.", BookText.FirstSentence("\u201CStop! Not there,\u201D says Wren. She is right."));
            Assert.AreEqual("\"Stop!\" says Wren.", BookText.FirstSentence("\"Stop!\" says Wren. She is right."));
            Assert.AreEqual("\u201CIt is over.\u201D", BookText.FirstSentence("\u201CIt is over.\u201D Nobody moves."));
            Assert.AreEqual("It snows.", BookText.FirstSentence("It snows.\n\nNobody has seen that."));
            Assert.AreEqual("", BookText.FirstSentence(""));
        }

        [Test]
        public void EveryActBeginsWithASentenceShortEnoughForTheBoard()
        {
            foreach (var act in StoryTexts.Acts)
            {
                string first = BookText.FirstSentence(act.Value.opening);
                Assert.That(first.Length, Is.InRange(10, 200), $"act {act.Key}: {first}");
                Assert.AreEqual(0, first.Count(c => c == '"') % 2, first);
                Assert.AreEqual(first.Count(c => c == '\u201C'), first.Count(c => c == '\u201D'), first);
                StringAssert.DoesNotContain("\n", first);
            }
        }
    }
}
