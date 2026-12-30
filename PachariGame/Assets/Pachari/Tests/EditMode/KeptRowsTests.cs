using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.UI;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>The Quest Board is filled again up to once a second: its cards stay the same elements and only get new numbers.</summary>
    public class KeptRowsTests
    {
        private readonly KeptRows rows = new();
        private ScrollView list;
        private int made;

        [SetUp] public void SetUp() { list = new ScrollView(); made = 0; }

        private VisualElement Made(string id) { made++; return new Label(id); }

        private void Show(params string[] idsAndShapes) => rows.Show(list, idsAndShapes.Select(s => new KeptRows.Row(s.Split(':')[0], s, () => (Made(s.Split(':')[0]), null))).ToList());

        private string Texts => string.Join(" ", list.Children().Cast<Label>().Select(l => l.text));

        [Test]
        public void ARowOfTheSameShapeStaysAndOnlyGetsItsNumbers()
        {
            int number = 1;
            List<KeptRows.Row> Rows() => new() { new KeptRows.Row("goods", "running", () => { made++; var label = new Label(); return (label, () => label.text = $"{number} in the bank"); }) };
            rows.Show(list, Rows());
            var first = (Label)list[0];
            Assert.AreEqual("1 in the bank", first.text);
            number = 2;
            rows.Show(list, Rows());
            Assert.AreSame(first, list[0]);
            Assert.AreEqual(("2 in the bank", 1, 1), (first.text, made, list.childCount));
        }

        [Test]
        public void OnlyTheRowThatChangedIsMadeAgain()
        {
            Show("a:1", "b:1", "c:1");
            var (a, b, c) = (list[0], list[1], list[2]);
            Show("a:1", "b:2", "c:1");
            Assert.AreEqual("a b c", Texts);
            Assert.AreEqual(4, made);
            Assert.IsTrue(list[0] == a && list[1] != b && list[2] == c);
        }

        [Test]
        public void RowsComeGoAndChangePlaces()
        {
            Show("a", "b", "c");
            var c = list[2];
            Show("b", "c");
            Assert.AreEqual("b c", Texts);
            Show("c", "new", "b");
            Assert.AreEqual("c new b", Texts);
            Assert.AreSame(c, list[0]);
            Assert.AreEqual(4, made);
            Show();
            Assert.AreEqual(0, list.childCount);
            Show("c");
            Assert.AreEqual(5, made, "what was taken away is not kept for later");
        }

        /// <summary>A row that is seen has its new numbers at once, wherever it stands and however many others are still to be made.</summary>
        [Test]
        public void WhileOthersAreStillToComeNoRowShowsOldNumbers()
        {
            int number = 1;
            KeptRows.Row Numbered(string id) => new(id, "", () => { made++; var label = new Label(); return (label, () => label.text = $"{id}{number}"); });
            rows.Show(list, new[] { "a", "y", "z" }.Select(Numbered).ToList());
            var last = list[2];
            number = 2;
            var many = new[] { "a", "b", "c", "d", "e", "y", "z" }.Select(Numbered).ToList();
            rows.Show(list, many, 2);
            Assert.AreEqual("a2 b2 c2 y2 z2", string.Join(" ", list.Children().OfType<Label>().Select(l => l.text)));
            Assert.AreEqual(5, made);
            rows.Show(list, many);
            Assert.AreEqual("a2 b2 c2 d2 e2 y2 z2", Texts, "nothing is left of the room for the others");
            Assert.AreSame(last, list[6]);
            Assert.AreEqual(7, made);
        }

        [Test]
        public void WhatAnotherTabDrewIsTakenAway()
        {
            Show("a", "b");
            list.Clear();
            list.Add(new Label("companions"));
            Show("a", "b");
            Assert.AreEqual("a b", Texts);
            Assert.AreEqual(4, made);
        }
    }
}
