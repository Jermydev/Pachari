using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using Pachari.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>The Mastery window: one road with every reward of a skill, what all of them give now, and choosing a bonus on it.</summary>
    public class MasteryRoadTests : PageTests
    {
        private static readonly int[] Work = { 10, 20, 30, 40, 50, 60, 70, 85, 99 }, Fight = { 25, 50, 75, 99 };

        [TearDown] public void AComputerAgain() { Set("phoneLayout", false); root.RemoveFromClassList("phone"); }

        private GameSession At(string skill, int level)
        {
            var session = Play(1, false);
            session.Skills.SetXp(skill, XpTable.XpForLevel(level));
            Call("Select", database.Get(skill));
            return session;
        }
        private VisualElement Window => root.Q("skill-mastery-modal");
        private List<Button> Steps => Window.Query<Button>(className: "mastery-step").ToList();
        private string Shown => Steps.Single(s => s.ClassListContains("mastery-step--shown")).name;
        private string Words => string.Join("\n", Window.Query<TextElement>().ToList().Select(t => t.text));
        private Button Card(int tier, int which) => Window.Q<Button>($"choice-{tier}-{which}");

        // A click as the game hears it.
        private void Click(Button button)
        {
            using var press = NavigationSubmitEvent.GetPooled();
            press.target = button;
            button.SendEvent(press);
        }

        [Test]
        public void EveryRewardIsOnTheRoadOnceAndInOrderOfLevel()
        {
            Assert.AreEqual(17, database.Skills.Count(s => s != null));
            foreach (var skill in database.Skills.Where(s => s != null))
            {
                var road = MasteryRoad.For(database, skill.Id);
                CollectionAssert.AreEqual(skill.Group == SkillGroup.Combat ? Fight : Work, road.Select(s => s.Level), skill.Id);
                CollectionAssert.AreEquivalent(LevelGoalCatalog.ForSkill(skill.Id), road.Where(s => s.Goal != null).Select(s => s.Goal), skill.Id);
                CollectionAssert.AreEquivalent(SkillMasteryCatalog.ForSkill(database, skill.Id).Select(m => m.Id), road.Where(s => s.Milestone != null).Select(s => s.Milestone.Id), skill.Id);
                CollectionAssert.AreEquivalent(MasteryChoiceCatalog.ForSkill(skill.Id), road.Where(s => s.Choice != null).Select(s => s.Choice), skill.Id);
                foreach (var step in road)
                {
                    Assert.AreEqual(step.Level, step.Goal?.Level ?? step.Milestone.RequiredLevel);
                    Assert.AreEqual((step.Goal?.Amount ?? 0) + (step.Milestone == null ? 0 : step.Milestone.XpBonusPercent + step.Milestone.SpeedBonusPercent + step.Milestone.YieldBonusPercent),
                        step.Bonuses.Sum(b => b.amount), $"{skill.Id} {step.Level}");
                }
            }
        }

        [Test]
        public void YouHaveNowIsWhatTheGameReallyAdds()
        {
            foreach (var skill in database.Skills.Where(s => s != null))
                foreach (int pick in new[] { 0, 1, 2 })
                {
                    var session = Play(1, false);
                    int xp = session.ExtraXpBonusPercent(skill.Id), speed = session.ExtraActionSpeedBonusPercent(skill.Id), more = session.ExtraYieldBonusPercent(skill.Id);
                    session.Skills.SetXp(skill.Id, XpTable.XpForLevel(71)); // below 72, where Woodcutting gets faster by itself
                    if (pick > 0) foreach (var choice in MasteryChoiceCatalog.ForSkill(skill.Id).Where(session.Choices.IsOpen)) Assert.IsTrue(session.Choices.Choose(choice, pick));
                    var have = MasteryRoad.Have(session, skill.Id);
                    int Of(GearPerk perk) => have.Where(b => b.perk == perk).Sum(b => b.amount);
                    string name = $"{skill.Id}, choice {pick}";
                    Assert.AreEqual(session.ExtraXpBonusPercent(skill.Id) - xp, Of(GearPerk.Xp), name);
                    Assert.AreEqual(session.ExtraActionSpeedBonusPercent(skill.Id) - speed, Of(GearPerk.Speed), name);
                    Assert.AreEqual(session.ExtraYieldBonusPercent(skill.Id) - more, Of(GearPerk.Yield), name);
                    Assert.AreEqual(session.LevelGoals.Sum(skill.Id, GearPerk.EnemyGold), Of(GearPerk.EnemyGold), name);
                    var given = MasteryRoad.For(database, skill.Id).Where(s => s.IsReached(session)).ToList();
                    int chosen = given.Sum(s => s.Choice?.Option(session.Choices.PickOf(s.Choice))?.Amount ?? 0);
                    Assert.AreEqual(given.Sum(s => s.Bonuses.Sum(b => b.amount)) + chosen, have.Sum(b => b.amount), name + ": nothing is missing or twice");
                }
        }

        [Test]
        public void TheWindowOpensOnAnOpenChoiceElseOnTheNextReward()
        {
            At("smithing", 1);
            Call("ShowSkillMastery");
            Assert.AreEqual("mastery-step-10", Shown);
            StringAssert.Contains("Nothing yet. The first reward comes at level 10.", Words);
            Assert.AreEqual("NEXT REWARD: LEVEL 10", ((Label)Get("nextGoalCaption")).text);

            var session = At("smithing", 61);
            Call("ShowSkillMastery");
            Assert.AreEqual("mastery-step-20", Shown);
            Assert.AreEqual("2", ((Label)Get("masteryMark")).text, "both open choices are on the button");
            Click(Card(2, 2));
            Assert.AreEqual(2, session.Choices.PickOf(MasteryChoiceCatalog.Find("smithing", 2)));
            Assert.AreEqual("mastery-step-20", Shown, "it stays where the choice was made");
            Assert.AreEqual("1", ((Label)Get("masteryMark")).text);
            Click(Steps.Single(s => s.name == "mastery-step-60"));
            Click(Card(4, 1));
            Assert.AreEqual(DisplayStyle.None, ((Label)Get("masteryMark")).style.display.value);
            CollectionAssert.AreEqual(new[] { "+14% XP", "4% faster", "11% more items" }, MasteryTipTests.ListIn(Window));

            Call("ShowSkillMastery");
            Assert.AreEqual("mastery-step-70", Shown);
            StringAssert.Contains("Level 70: your next reward", Words);
            StringAssert.Contains("9 levels to go", Words);

            At("smithing", 99);
            foreach (int tier in new[] { 2, 4, 5 }) ((GameSession)Get("currentSession")).Choices.Choose(MasteryChoiceCatalog.Find("smithing", tier), 1);
            Call("ShowSkillMastery");
            Assert.AreEqual("mastery-step-99", Shown, "with everything reached the last one");
        }

        [Test]
        public void ChangingAskedOnceAndPaidWithTheSecondClick()
        {
            var session = At("mining", 20);
            var choice = MasteryChoiceCatalog.Find("mining", 2);
            Call("ShowSkillMastery");
            Click(Card(2, 1));
            Assert.AreEqual(1, session.Choices.PickOf(choice));
            session.AddTestGold(choice.ChangeCost);
            Call("TickMastery"); // the window looks at the gold about once a second
            long gold = session.Gold;
            StringAssert.Contains("Change for 10,000 gold", Words);
            Click(Card(2, 2));
            Assert.AreEqual((1, gold), (session.Choices.PickOf(choice), session.Gold), "the first click only asks");
            StringAssert.Contains("Click again to pay 10,000 gold", Words);
            Click(Card(2, 1));
            Assert.AreEqual((1, gold), (session.Choices.PickOf(choice), session.Gold), "the one that is taken does nothing");
            Click(Card(2, 2));
            Assert.AreEqual((2, gold - choice.ChangeCost), (session.Choices.PickOf(choice), session.Gold));

            // Looked at before it is reached: nothing to click.
            Click(Steps.Single(s => s.name == "mastery-step-60"));
            Assert.IsFalse(Card(4, 1).enabledSelf || Card(4, 2).enabledSelf);
        }

        [Test]
        public void TheChoiceThatWasTakenIsPlainAndSoIsWhatAChangeCosts()
        {
            var session = At("mining", 61);
            var choice = MasteryChoiceCatalog.Find("mining", 4);
            session.AddTestGold(choice.ChangeCost - 1 - session.Gold);
            Call("ShowSkillMastery");
            Click(Steps.Single(s => s.name == "mastery-step-60"));
            StringAssert.Contains("You can change it later for 100,000 gold.", Words, "said before the first choice");
            Assert.IsNotNull(Steps.Single(s => s.name == "mastery-step-60").Q(className: "mastery-question"));
            Click(Card(4, 1));
            string Of(int which) => string.Join("\n", Card(4, which).Query<TextElement>().ToList().Select(t => t.text));
            StringAssert.Contains("Your choice", Of(1));
            Assert.IsNotNull(Card(4, 1).Q(className: "mastery-tick"));
            StringAssert.DoesNotContain("Your choice", Of(2));
            Assert.IsNull(Card(4, 2).Q(className: "mastery-tick"));
            // The road shows what was taken in place of the question.
            var step = Steps.Single(s => s.name == "mastery-step-60");
            Assert.IsNull(step.Q(className: "mastery-question"));
            Assert.AreSame(MasterySigns.Of(choice.First, "mining", database), step.Q<Image>(className: "mastery-step__picture").image);
            Assert.AreEqual(choice.First.Name, step.Q<Label>(className: "mastery-step__name").text);

            // One coin short: grey, and it says why.
            Assert.IsFalse(Card(4, 2).enabledSelf);
            StringAssert.Contains("Change for 100,000 gold", Of(2));
            StringAssert.Contains("You have 99,999 gold. You need 1 more.", Of(2));
            // The gold comes while the window is open.
            session.AddTestGold(1);
            Call("TickMastery");
            Assert.IsTrue(Card(4, 2).enabledSelf);
            StringAssert.DoesNotContain("You need", Of(2));
            Click(Card(4, 2));
            Click(Card(4, 2));
            Assert.AreEqual((2, 0L), (session.Choices.PickOf(choice), session.Gold));
        }

        [Test]
        public void TheRoadFillsWithTheLevelsAndEveryDyeHasItsCloth()
        {
            At("mining", 45);
            Call("ShowSkillMastery");
            // In the order of the road: full up to 40, halfway to 50, empty after it.
            var fills = Window.Query(className: "mastery-road__fill").ToList().Select(f => f.style.width.value.value).ToList();
            Assert.AreEqual(9, fills.Count);
            Assert.That(fills.Take(4), Is.All.EqualTo(100f));
            Assert.That(fills[4], Is.InRange(40f, 60f));
            Assert.That(fills.Skip(5), Is.All.EqualTo(0f));

            var cloths = new HashSet<Texture>();
            foreach (var goal in LevelGoalCatalog.All.Where(g => g.LookId != null))
            {
                At(goal.SkillId, goal.Level);
                Call("ShowMasteryOf", database.Get(goal.SkillId));
                var picture = Steps.Single(s => s.name == "mastery-step-" + goal.Level).Q<Image>(className: "mastery-step__picture");
                Assert.AreEqual("cloth " + goal.LookId, picture.image.name);
                Assert.IsTrue(cloths.Add(picture.image));
            }
        }

        [Test]
        public void NoPictureComesTwiceOnARoadAndTheSkillsOwnIconNever()
        {
            foreach (var skill in database.Skills.Where(s => s != null))
                foreach (int pick in new[] { 0, 1, 2 })
                {
                    var session = At(skill.Id, pick == 0 ? 1 : 99);
                    foreach (var choice in MasteryChoiceCatalog.ForSkill(skill.Id)) if (pick > 0) Assert.IsTrue(session.Choices.Choose(choice, pick));
                    Call("ShowMasteryOf", skill);
                    var road = MasteryRoad.For(database, skill.Id);
                    var shown = Steps.Select(s => s.Q(className: "mastery-step__picture")).ToList();
                    Assert.AreEqual(road.Count, shown.Count);
                    var pictures = new List<string>();
                    for (int i = 0; i < road.Count; i++)
                    {
                        string where = $"{skill.Id} {road[i].Level}, choice {pick}";
                        bool asks = pick == 0 && road[i].Choice != null;
                        if (!asks && skill.Id != "smithing") Assert.AreNotSame(database.FindItem("coal").Icon, (shown[i] as Image)?.image, where + ": coal is for the smith");
                        Assert.AreEqual(asks, shown[i].ClassListContains("mastery-question"), where);
                        if (asks) continue;
                        var picture = ((Image)shown[i]).image;
                        Assert.IsNotNull(picture, where);
                        Assert.AreNotSame(skill.Icon, picture, where);
                        Assert.IsFalse(pictures.Contains(picture.name), $"{where}: {picture.name} is there twice");
                        pictures.Add(picture.name);
                    }
                    if (pick != 0) TestContext.WriteLine($"{skill.Id}, choice {pick}: {string.Join(", ", road.Select((s, i) => s.Level + " " + pictures[i]))}");
                    Assert.AreEqual(1, Window.Query(className: "mastery-step__crown").ToList().Count);
                }
        }

        [Test]
        public void ASecretRecipeHasNoNameBeforeItsLevel()
        {
            foreach (var goal in LevelGoalCatalog.All.Where(g => g.RecipeId != null))
            {
                string made = database.FindAction(goal.RecipeId).Item.DisplayName, step = "mastery-step-" + goal.Level;
                At(goal.SkillId, goal.Level - 1);
                Call("ShowSkillMastery");
                Click(Steps.Single(s => s.name == step));
                StringAssert.Contains("A secret recipe", Words);
                StringAssert.DoesNotContain(made, Words);
                StringAssert.DoesNotContain(made, ((Label)Get("nextGoalText")).text);
                At(goal.SkillId, goal.Level);
                Call("ShowSkillMastery");
                Click(Steps.Single(s => s.name == step));
                StringAssert.Contains($"Secret recipe: {made}", Words);
            }
        }

        [Test]
        public void FightingHasFourStepsAndEveryBonusHasAPicture()
        {
            foreach (string id in CombatSkills.Ids)
            {
                At(id, 72);
                Call("ShowMasteryOf", database.Get(id));
                Assert.AreEqual(4, Steps.Count, id);
                Assert.IsNull(Window.Q(className: "mastery-card"), id);
                StringAssert.Contains($"{database.Get(id).DisplayName} Mastery", Words);
                Assert.AreEqual(id == "defence", Words.Contains("The gold comes in every fight."), id);
            }
            foreach (var choice in MasteryChoiceCatalog.All)
                foreach (var option in new[] { choice.First, choice.Second })
                    Assert.IsNotNull(MasterySigns.Of(option, choice.SkillId, database), $"{choice.Id} {option.Name}");
        }

        /// <summary>Nothing is cut off and nothing lies over something else, on every size of screen and of letters. What gives way is the lower part, which scrolls.</summary>
        [Test] public void EverythingFits() => Cases.Run(this);
        [Case(1920, 1080, 100, 1f)]
        [Case(1920, 1080, 140, 1f)]
        [Case(1600, 900, 100, 0.8f)] // 1280 x 720 with the largest buttons
        [Case(1600, 900, 140, 0.8f)]
        [Case(1516, 947, 125, 0.84f)] // a Steam Deck
        [Case(1164, 537, 100, 2f)] // a phone
        [Case(970, 448, 100, 2.4f)]
        private void EverythingFits(int width, int height, int text, float pixels)
        {
            PixelsPerPoint(pixels);
            root.style.position = Position.Absolute;
            (root.style.width, root.style.height) = (width, height);
            TextAt(text);
            LayOut(); // a new size asks which layout it is, so the phone comes after it
            bool phone = height < 600;
            if (phone) { Set("phoneLayout", true); root.AddToClassList("phone"); }
            var wrong = new List<string>();
            foreach (var (skill, level) in new[] { ("smithing", 61), ("alchemy", 74), ("mining", 1), ("weaving", 99), ("defence", 60) })
            {
                At(skill, level);
                LayOut(); // the new size of the window would choose the layout itself
                if (phone) { Set("phoneLayout", true); root.AddToClassList("phone"); }
                root.Q("main-screen").style.display = DisplayStyle.Flex;
                root.Q("profile-screen").style.display = DisplayStyle.None;
                Call("ShowMasteryOf", database.Get(skill));
                LayOut();
                var panel = Window.Q(className: "modal__panel").worldBound;
                if (panel.xMin < 0f || panel.yMin < 0f || panel.xMax > width || panel.yMax > height) wrong.Add($"{skill}: the window {panel}");
                var list = Window.Q<ScrollView>("skill-mastery-list");
                if (list.contentViewport.worldBound.height < (phone ? 180f : 220f)) wrong.Add($"{skill}: only {list.contentViewport.worldBound.height} for what a step gives");
                foreach (var step in Steps.Select(s => s.name).ToList())
                {
                    Call("ShowMasteryStep", int.Parse(step.Substring("mastery-step-".Length)));
                    LayOut();
                    foreach (var label in Window.Query<TextElement>().ToList().Where(l => l.text.Length > 0 && l.worldBound.width > 0f && l.resolvedStyle.display == DisplayStyle.Flex))
                    {
                        var inner = label.contentRect;
                        bool wraps = label.resolvedStyle.whiteSpace == WhiteSpace.Normal;
                        var need = label.MeasureTextSize(label.text, inner.width + 1f, wraps ? VisualElement.MeasureMode.Exactly : VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined);
                        if (need.x > inner.width + 1.5f || need.y > inner.height + 1.5f) wrong.Add($"{skill}, {step}: \"{label.text}\" needs {need}, has {inner.size}");
                        if (label.worldBound.xMin < panel.xMin - 1f || label.worldBound.xMax > panel.xMax + 1f) wrong.Add($"{skill}, {step}: \"{label.text}\" is outside");
                    }
                }
                var bonuses = Window.Q("skill-mastery-bonuses");
                if (!phone && bonuses.Children().Last().worldBound.yMax > bonuses.worldBound.yMax - 4f) wrong.Add($"{skill}: the list of bonuses needs {bonuses.Children().Last().worldBound.yMax - bonuses.worldBound.yMax} more");
                var discs = Window.Query(className: "mastery-step__disc").ToList();
                for (int i = 1; i < discs.Count; i++) if (discs[i].worldBound.Overlaps(discs[i - 1].worldBound)) wrong.Add($"{skill}: step {i} lies over the one before");
                foreach (var you in Window.Query(className: "mastery-step__you").ToList().Where(y => y.resolvedStyle.display == DisplayStyle.Flex))
                    if (discs.Any(d => d.worldBound.Overlaps(you.worldBound)) && level >= 10) wrong.Add($"{skill}: \"You\" lies over a step");
            }
            Assert.IsEmpty(wrong, string.Join("\n", wrong.Distinct()));
        }

        private void LayOut() { for (int i = 0; i < 4; i++) root.panel.GetType().GetMethod("ValidateLayout").Invoke(root.panel, null); }
    }
}
