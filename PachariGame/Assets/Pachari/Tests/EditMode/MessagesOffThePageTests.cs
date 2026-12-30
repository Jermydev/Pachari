using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>
    /// A claimed reward brings levels, and their news lay for nine seconds over the button Claim reward of the next card and took the click.
    /// Pages with buttons down to the lower right corner have their messages in the bottom bar.
    /// </summary>
    public class MessagesOffThePageTests : PageTests
    {
        private VisualElement Stack => (VisualElement)Get("itemToastStack");
        private VisualElement News => (VisualElement)Get("contentToastStack");

        private void Begin()
        {
            if (Stack == null) Set("itemToastStack", root.Q("item-toast-stack") ?? new VisualElement());
            Call("Bind", GameSession.CreateNew(0, "Reader", System.DateTime.UtcNow, database).WithoutPetLuck());
        }

        [Test] public void NewsLiesInTheBottomBarAndNotOverTheButtons() => Cases.Run(this);
        [Case("ShowQuests")]
        [Case("ShowTown")]
        [Case("ShowBank")]
        [Case("ShowShop")]
        private void NewsLiesInTheBottomBarAndNotOverTheButtons(string page)
        {
            Begin();
            Call(page);
            Call("ShowContentToast", null, "Cooking level 5", "New: a pie", null);
            Assert.AreSame(Stack, News.parent, page);
            Assert.IsTrue(News.ClassListContains("content-toast-stack--bar"));
            Assert.IsFalse(Stack.ClassListContains("item-toast-stack--header"), "the bar decides the place alone");
        }

        [Test]
        public void ItMovesAlongWhenThePageChanges()
        {
            Begin();
            Call("Select", database.Get("woodcutting"));
            Call("ShowContentToast", null, "Cooking level 5", "New: a pie", null);
            Assert.AreNotSame(Stack, News.parent, "beside a skill it has its place at the right");
            Call("ShowQuests");
            Assert.AreSame(Stack, News.parent);
            Assert.AreEqual(1, News.Children().Count(c => c.ClassListContains("content-toast")), "the same card, once");
            Call("Select", database.Get("woodcutting"));
            Assert.AreNotSame(Stack, News.parent);
            Assert.IsFalse(News.ClassListContains("content-toast-stack--bar"));
        }
    }
}
