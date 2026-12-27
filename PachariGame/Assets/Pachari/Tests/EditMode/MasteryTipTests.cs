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
    /// <summary>The Mastery window: the card over a step says all that the step gives, and "Your bonuses now" is what the game really adds.</summary>
    public class MasteryTipTests : PageTests
    {
        private VisualElement Window => root.Q("skill-mastery-modal");
        private VisualElement Tip => Window.Q("mastery-tip");
        private bool IsUp => Tip.style.display == DisplayStyle.Flex;
        private Button Step(int level) => Window.Q<Button>("mastery-step-" + level);
        private static string WordsOf(VisualElement place) => string.Join("\n", place.Query<TextElement>().ToList().Select(t => t.text));

        /// <summary>The rows of "Your bonuses now": "+14% XP", "4% faster".</summary>
        internal static List<string> ListIn(VisualElement window) =>
            window.Query(className: "mastery-bonus").ToList().Select(r => r.Q<Label>(className: "mastery-bonus__number").text + " " + r.Q<Label>(className: "mastery-bonus__words").text).ToList();

        private void Point<T>(VisualElement at) where T : PointerEventBase<T>, new()
        {
            using var e = PointerEventBase<T>.GetPooled(new Event { type = EventType.MouseMove, mousePosition = at.worldBound.center });
            e.target = at;
            at.SendEvent(e);
        }

        private void LayOut() { for (int i = 0; i < 4; i++) root.panel.GetType().GetMethod("ValidateLayout").Invoke(root.panel, null); }

        private GameSession At(string skill, int level, int pick)
        {
            var session = Play(1, false);
            session.Skills.SetXp(skill, XpTable.XpForLevel(level));
            if (pick > 0) foreach (var choice in MasteryChoiceCatalog.ForSkill(skill).Where(session.Choices.IsOpen)) Assert.IsTrue(session.Choices.Choose(choice, pick));
            Call("Select", database.Get(skill));
            Call("ShowMasteryOf", database.Get(skill));
            Due(50); // or hundreds of pages stay in memory
            return session;
        }

        [Test]
        public void TheListIsWhatTheGameReallyAdds()
        {
            foreach (var skill in database.Skills.Where(s => s != null))
                foreach (int pick in new[] { 0, 1, 2 })
                {
                    string id = skill.Id;
                    var session = At(id, 1, 0);
                    CollectionAssert.IsEmpty(ListIn(Window), id);
                    // What a fight pays more is asked for a class; Defense counts for each of them.
                    string style = id == "defence" ? "melee" : id;
                    int Others() => session.SpeedBonusParts(id).Where(p => p.source != "Mastery").Sum(p => p.percent); // woodcutting gets faster by itself, too
                    Dictionary<GearPerk, int> Real()
                    {
                        var luck = session.LuckFor(id);
                        return new()
                        {
                            [GearPerk.Xp] = session.ExtraXpBonusPercent(id), [GearPerk.Speed] = session.ExtraActionSpeedBonusPercent(id) - Others(), [GearPerk.Yield] = session.ExtraYieldBonusPercent(id),
                            [GearPerk.Save] = luck.SavePercent, [GearPerk.Double] = luck.DoublePercent, [GearPerk.Again] = luck.AgainPercent, [GearPerk.Insight] = luck.InsightPercent,
                            [GearPerk.EnemyGold] = session.LevelGoals.EnemyGoldFor(style), [GearPerk.Gold] = session.Choices.Sum(id, GearPerk.Gold),
                        };
                    }
                    var before = Real();
                    var road = MasteryRoad.For(database, id).Select(s => s.Level).ToList();
                    foreach (int level in road.SelectMany(l => new[] { l - 1, l }))
                    {
                        session.Skills.SetXp(id, XpTable.XpForLevel(level));
                        if (pick > 0) foreach (var choice in MasteryChoiceCatalog.ForSkill(id).Where(session.Choices.IsOpen).ToList()) Assert.IsTrue(session.Choices.Choose(choice, pick));
                        Call("ShowMasteryOf", skill);
                        Due(50);
                        var real = Real().Select(p => (perk: p.Key, amount: p.Value - before[p.Key])).Where(p => p.amount != 0).ToList();
                        var wanted = real.Select(p => { var (number, words) = MasteryRoad.Parts(p.perk, p.amount, id); return $"{number} {words}"; }).ToList();
                        CollectionAssert.AreEquivalent(wanted, ListIn(Window), $"{id} {level}, choice {pick}");
                        foreach (var picture in Window.Query<Image>(className: "mastery-bonus__picture").ToList()) Assert.IsNotNull(picture.image, $"{id} {level}");
                        Assert.AreEqual(wanted.Count, Window.Query<Image>(className: "mastery-bonus__picture").ToList().Select(p => p.image).Distinct().Count(), $"{id} {level}, choice {pick}: a picture is there twice");
                    }
                }
        }

        [Test]
        public void ABonusReadsTheSameInTwoParts()
        {
            Assert.AreEqual(("+14%", "XP"), MasteryRoad.Parts(GearPerk.Xp, 14, "mining"));
            Assert.AreEqual(("4%", "Fish bite sooner"), MasteryRoad.Parts(GearPerk.Speed, 4, "fishing"));
            Assert.AreEqual(("+3%", "gold from enemies"), MasteryRoad.Parts(GearPerk.EnemyGold, 3, "melee"));
        }

        [Test]
        public void WhatWasChosenHasTheSamePictureAsOnTheRoad()
        {
            At("farming", 86, 2);
            var road = Step(85).Q<Image>(className: "mastery-step__picture").image;
            var row = Window.Query(className: "mastery-bonus").ToList().Single(r => WordsOf(r).Contains("double XP"));
            Assert.AreSame(road, row.Q<Image>(className: "mastery-bonus__picture").image);
        }

        [Test]
        public void ANewPlayerReadsOneSentence()
        {
            At("cooking", 1, 0);
            Assert.AreEqual("Your bonuses now\nNothing yet. The first reward comes at level 10.", WordsOf(Window.Q("skill-mastery-bonuses")));
        }

        /// <summary>Every step of every road, reached or not: the words of the panel, inside the window, never over the step.</summary>
        [Test] public void TheCardSaysAllThatTheStepGives() => Cases.Run(this);
        [Case(1920, 1080, 100, 1f)]
        [Case(1920, 1080, 140, 1f)]
        [Case(1600, 900, 100, 0.8f)] // 1280 x 720 with the largest buttons
        [Case(1600, 900, 140, 0.8f)]
        [Case(1516, 947, 125, 0.84f)] // a Steam Deck
        private void TheCardSaysAllThatTheStepGives(int width, int height, int text, float pixels)
        {
            PixelsPerPoint(pixels);
            root.style.position = Position.Absolute;
            (root.style.width, root.style.height) = (width, height);
            TextAt(text);
            LayOut();
            var wrong = new List<string>();
            foreach (var skill in database.Skills.Where(s => s != null))
                foreach (var (level, pick) in new[] { (1, 0), (64, 0), (99, 2) })
                {
                    var session = At(skill.Id, level, pick);
                    root.Q("main-screen").style.display = DisplayStyle.Flex;
                    root.Q("profile-screen").style.display = DisplayStyle.None;
                    LayOut();
                    var panel = Window.Q(className: "modal__panel").worldBound;
                    foreach (var step in MasteryRoad.For(database, skill.Id))
                    {
                        string where = $"{skill.Id} {level}, step {step.Level}";
                        Point<PointerEnterEvent>(Step(step.Level));
                        LayOut();
                        if (!IsUp) { wrong.Add($"{where}: no card"); continue; }
                        string card = WordsOf(Tip);
                        var box = Tip.worldBound;
                        if (box.xMin < panel.xMin || box.yMin < panel.yMin || box.xMax > panel.xMax || box.yMax > panel.yMax) wrong.Add($"{where}: the card {box} leaves the window {panel}");
                        if (box.Overlaps(Step(step.Level).worldBound)) wrong.Add($"{where}: the card {box} lies over the step {Step(step.Level).worldBound}");
                        if (Tip.Children().Last().worldBound.yMax > box.yMax) wrong.Add($"{where}: the card is too small");
                        foreach (var label in Tip.Query<TextElement>().ToList())
                        {
                            var need = label.MeasureTextSize(label.text, label.contentRect.width + 1f, VisualElement.MeasureMode.Exactly, 0, VisualElement.MeasureMode.Undefined);
                            if (need.y > label.contentRect.height + 1.5f) wrong.Add($"{where}: \"{label.text}\" needs {need}, has {label.contentRect.size}");
                        }
                        foreach (var (perk, amount) in step.Bonuses) if (!card.Contains(GearPerks.Sentence(perk, amount, skill.Id))) wrong.Add($"{where}: {perk} is missing");
                        if (step.Choice is { } choice)
                        {
                            foreach (var option in new[] { choice.First, choice.Second }) if (!card.Contains(option.Name) || !card.Contains(option.Text(skill.Id))) wrong.Add($"{where}: {option.Name} is missing");
                            if (card.Contains("Your choice") != (session.Choices.PickOf(choice) != 0)) wrong.Add($"{where}: which one was taken");
                        }
                        Point<PointerLeaveEvent>(Step(step.Level));
                        if (IsUp) wrong.Add($"{where}: the card stays");
                        // The panel below says it in the same words.
                        Call("ShowMasteryStep", step.Level);
                        Due(20);
                        foreach (string kind in new[] { "mastery-detail__title", "mastery-detail__state", "mastery-detail__caption", "mastery-reward__text--thing", "mastery-card__name", "mastery-card__text" })
                            foreach (var words in Window.Query<Label>(className: kind).ToList())
                                if (!card.Contains(words.text)) wrong.Add($"{where}: the panel says \"{words.text}\"");
                    }
                }
            Assert.IsEmpty(wrong, string.Join("\n", wrong.Distinct().Take(40)));
        }

        [Test]
        public void ASecretRecipeKeepsItsSecret()
        {
            foreach (var goal in LevelGoalCatalog.All.Where(g => g.RecipeId != null))
            {
                string made = database.FindAction(goal.RecipeId).Item.DisplayName;
                foreach (int level in new[] { goal.Level - 1, goal.Level })
                {
                    At(goal.SkillId, level, 0);
                    Point<PointerEnterEvent>(Step(goal.Level));
                    Assert.AreEqual(level == goal.Level, WordsOf(Tip).Contains(made), $"{goal.SkillId} {level}");
                    Assert.AreEqual(level < goal.Level, WordsOf(Tip).Contains("A secret recipe"), $"{goal.SkillId} {level}");
                }
            }
        }

        [Test]
        public void ItOpensForTheControllerAndTheArrowKeysAndClosesWithAClick()
        {
            At("cooking", 45, 1);
            LayOut();
            var pad = (PadNavigator)Get("pad");
            pad.SetActive(true);
            pad.Go(Step(30));
            Assert.IsTrue(IsUp);
            StringAssert.Contains("Level 30", WordsOf(Tip));
            pad.Go(Step(40));
            StringAssert.Contains("Level 40", WordsOf(Tip));
            // A level comes: the steps are made anew and the card goes on.
            var session = (GameSession)Get("currentSession");
            session.Skills.SetXp("cooking", XpTable.XpForLevel(46));
            Call("TickMastery");
            Assert.IsTrue(IsUp);
            StringAssert.Contains("Level 40", WordsOf(Tip));
            // A shows the step below, where the card would hide it.
            Call("ShowMasteryStep", 40);
            Assert.IsFalse(IsUp);
            pad.Go(Step(30));
            Assert.IsTrue(IsUp);
            pad.Go(root.Q("skill-mastery-close"));
            Assert.IsFalse(IsUp);
            pad.Go(Step(30));
            Call("CloseSkillMastery");
            Assert.IsFalse(IsUp);
            pad.SetActive(false);

            Call("ShowMasteryOf", database.Get("cooking"));
            LayOut();
            using (var key = KeyDownEvent.GetPooled('\0', KeyCode.RightArrow, EventModifiers.None)) { key.target = Step(10); Step(10).SendEvent(key); }
            Step(20).Focus();
            Assert.IsTrue(IsUp, "with the arrow keys");
            StringAssert.Contains("Level 20", WordsOf(Tip));
            StringAssert.Contains("Your choice", WordsOf(Tip));
            Step(20).Blur();
            Assert.IsFalse(IsUp);
        }

        [Test]
        public void TheCardStandsUnderTheStepOrBesideIt()
        {
            var window = new Rect(100f, 50f, 1400f, 800f);
            var step = new Rect(700f, 200f, 140f, 190f);
            var under = ItemCardPlace.Under(step, new Vector2(400f, 300f), window);
            Assert.AreEqual(new Vector2(570f, 394f), under);
            var beside = ItemCardPlace.Under(step, new Vector2(400f, 500f), window);
            Assert.GreaterOrEqual(beside.x, step.xMax);
            var last = ItemCardPlace.Under(new Rect(1340f, 200f, 140f, 190f), new Vector2(400f, 500f), window);
            Assert.LessOrEqual(last.x + 400f, 1340f);
        }
    }
}
