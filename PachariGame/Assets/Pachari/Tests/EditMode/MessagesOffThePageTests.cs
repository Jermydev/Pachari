using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Skills;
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

        // ---- What a new level brings (NewThings) ----

        private string[] LevelNotes(string skill) => News == null ? new string[0] : News.Query(className: "content-toast").ToList()
            .Select(c => c.Q<Label>(className: "content-toast__title").text + ": " + c.Q<Label>(className: "content-toast__text").text).Where(t => t.StartsWith(skill + " level ")).ToArray();

        [Test]
        public void QuickLevelsOfASkillAreOneMessageAndNotARow()
        {
            Begin();
            var session = (GameSession)Get("currentSession");
            for (int level = 2; level <= 8; level++) session.Skills.SetXp("smithing", XpTable.XpForLevel(level));
            var told = LevelNotes("Smithing");
            Assert.AreEqual(1, told.Length, string.Join(" | ", told));
            StringAssert.StartsWith("Smithing level 8: New: ", told[0]);
            StringAssert.EndsWith(" more", told[0], "what the levels before brought is counted");
            session.Skills.SetXp("melee", XpTable.XpForLevel(5));
            Assert.AreEqual(1, LevelNotes("Smithing").Length, "another skill leaves it alone");
            StringAssert.Contains(NewThings.AttackWords("Heavy Blow"), LevelNotes("Knight").Single());
            Due(10000);
            Assert.IsEmpty(LevelNotes("Smithing"), "it goes by itself");
            session.Skills.SetXp("smithing", XpTable.XpForLevel(9));
            StringAssert.DoesNotContain(" more", LevelNotes("Smithing").Single(), "the next message tells only of its own level");
        }

        /// <summary>The bar shows one line of a message. What guarding is worth and what is new were one line, and its end was cut away.</summary>
        [Test] public void AMessageOfALevelIsReadWholeInTheBar() => Cases.Run(this);
        [Case("defence", 30, 2)]
        [Case("leatherworking", 90, 1)]
        private void AMessageOfALevelIsReadWholeInTheBar(string skill, int level, int messages)
        {
            Begin();
            var session = (GameSession)Get("currentSession");
            session.Skills.SetXp(skill, XpTable.XpForLevel(level - 1));
            foreach (var upgrade in ToolUpgrades.ForSkill(database, skill).Where(u => u.RequiredLevel < level)) session.Tools.Grant(upgrade, database);
            Call("ShowBank");
            News?.Clear();
            session.Skills.SetXp(skill, XpTable.XpForLevel(level));
            string name = database.Get(skill).DisplayName;
            Assert.AreEqual(messages, LevelNotes(name).Length, string.Join(" | ", LevelNotes(name)));
            foreach (string line in LevelNotes(name)) Assert.LessOrEqual(line.Length - $"{name} level {level}: ".Length, NewThings.MostLetters, line);
            session.Skills.SetXp(skill, XpTable.XpForLevel(99));
            Assert.IsNotEmpty(LevelNotes(name));
            foreach (string line in LevelNotes(name)) StringAssert.StartsWith($"{name} level 99: ", line, "the next level goes on with all of them");
        }

        /// <summary>Loading and the time away give their levels before this page hears of them, and the summary tells about those.</summary>
        [Test]
        public void ALoadedGameTellsOfNoLevels()
        {
            Play(60, withGoods: false);
            foreach (var skill in database.Skills) Assert.IsEmpty(LevelNotes(skill.DisplayName));
        }
    }
}
