using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Online;
using Pachari.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>
    /// Every place is seen whole on every computer screen and with every size of text: no word is cut off, nothing stands out of its
    /// window or lies over something else, and nothing has to be scrolled that is not a long list.
    /// </summary>
    public class FitsTests : PageTests
    {
        /// <summary>The page in its own units: 1920x1080 and 1280x720, then the Steam Deck, and both again with "Text and button size" at its largest.</summary>
        private static readonly (Vector2 size, float larger)[] Pages = { (new(1920, 1080), 1f), (new(1821, 1138), 1f), (new(1600, 900), 1.2f), (new(1517, 948), 1.2f) };

        private readonly List<string> wrong = new();

        [SetUp]
        public void Begin() => wrong.Clear();

        [TearDown]
        public void SendTheFriendsAway()
        {
            if (!TestParty.IsOn) return;
            TestParty.Empty();
            OnlineServices.Register(new OfflineLobby());
        }

        /// <summary>Each page size with each size of text.</summary>
        private IEnumerable<string> EverySize()
        {
            var setSize = typeof(VisualElement).GetMethod("SetSize", Hidden);
            foreach (var (size, larger) in Pages)
                foreach (int percent in GameSettings.TextPercents)
                {
                    PixelsPerPoint(larger);
                    setSize.Invoke(root.panel.visualTree, new object[] { size });
                    TextAt(percent);
                    yield return $"{size.x}x{size.y}, {percent}%";
                }
        }

        private void Frames() { for (int i = 0; i < 4; i++) Picture(300); }

        private static bool IsSeen(VisualElement e)
        {
            for (; e != null; e = e.parent) if (e.resolvedStyle.display == DisplayStyle.None || e.resolvedStyle.visibility == Visibility.Hidden) return false;
            return true;
        }

        private static bool Meet(Rect a, Rect b) => Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin) > 2f && Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin) > 2f;

        /// <summary>Every word and button of this part is whole, inside of it and clear of the others. What a long list scrolls away does not count.</summary>
        private void LookOver(string where, VisualElement part, params string[] mayBeShortened)
        {
            var all = part.worldBound;
            var page = root.worldBound;
            if (all.xMin < page.xMin - 1f || all.xMax > page.xMax + 1f || all.yMin < page.yMin - 1f || all.yMax > page.yMax + 1f) wrong.Add($"{where}: {part.name} ends outside of the screen, {all}");
            var seen = part.Query<VisualElement>().Where(e => (e is Button || e is TextElement { text: { Length: > 0 } }) && IsSeen(e) && e.GetFirstAncestorOfType<Scroller>() == null).ToList();
            foreach (var e in seen)
            {
                string which = e is TextElement { text: { Length: > 0 } } said ? said.text.Replace('\n', ' ') : e.name;
                var box = e.worldBound;
                if (box.xMin < all.xMin - 1f || box.xMax > all.xMax + 1f || box.yMin < all.yMin - 1f || box.yMax > all.yMax + 1f) wrong.Add($"{where}: stands out: {which}");
                if (e is TextElement { text: { Length: > 0 } } text && !mayBeShortened.Any(e.ClassListContains))
                {
                    bool wraps = text.resolvedStyle.whiteSpace is WhiteSpace.Normal or WhiteSpace.PreWrap;
                    var need = text.MeasureTextSize(text.text, text.contentRect.width, wraps ? VisualElement.MeasureMode.Exactly : VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined);
                    if (need.y > text.contentRect.height + 2f || !wraps && need.x > text.contentRect.width + 1.5f) wrong.Add($"{where}: cut off: {which}");
                }
                foreach (var other in seen)
                    if (other != e && !other.Contains(e) && !e.Contains(other) && Meet(box, other.worldBound)) wrong.Add($"{where}: {which} lies over something");
            }
        }

        private static bool Scrolls(ScrollView view) => view.contentContainer.layout.height > view.contentViewport.layout.height + 1f;

        private void AllFits() => CollectionAssert.IsEmpty(wrong.Distinct());

        [Test]
        public void TheCampTasksAndTheChatOfFourAreSeenWhole()
        {
            var session = Play(60, false);
            session.Fire.SawPrologue();
            root.Q("profile-screen").style.display = DisplayStyle.None;
            TestParty.Fill(session, database);
            foreach (string where in EverySize())
            {
                Call("ShowCamp");
                Call("RefreshCampTalk");
                Call("RefreshCampGoals");
                VisualElement tasks = root.Q("camp-goals-panel"), talk = root.Q("camp-talk-panel"), ask = root.Q("camp-ask");
                // The longest a task can say.
                tasks.Query<Label>(className: "camp-goal__name").Last().text = "Finish 400 leatherworking jobs";
                foreach (var own in tasks.Query<Label>(className: "camp-goal__own").ToList()) own.text = "Your part: 100 / 120 to get the reward";
                ask.Q<Label>(className: "camp-party__text").text = "You can hand something in to Tobin, Old Marta and the Blacksmith.";
                ask.style.display = DisplayStyle.Flex;
                Frames();
                Assert.IsTrue(IsSeen(talk) && IsSeen(talk.Q(className: "camp-chat__reactions")), where);
                LookOver(where, tasks);
                LookOver(where, talk, "camp-mate__name");
                LookOver(where, ask);
                if (Scrolls(root.Q("camp-view").Q<ScrollView>(className: "camp-talk__scroll"))) wrong.Add($"{where}: trading has to be scrolled");
                if (Meet(tasks.worldBound, talk.worldBound)) wrong.Add($"{where}: the tasks lie over the chat");
                if (talk.worldBound.yMax > root.Q("camp-view").worldBound.yMax) wrong.Add($"{where}: the chat ends below the page");
                foreach (var button in talk.Query<Button>(className: "camp-chat__reaction").ToList()) Assert.IsNotEmpty(button.tooltip, where);
            }
            AllFits();
        }
    }
}
