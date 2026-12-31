using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Camp;
using Pachari.Game;
using Pachari.Save;
using Pachari.Skills;
using Pachari.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>One companion sits beside each player at the camp: the one they chose. It is only for show.</summary>
    public class CampPetTests
    {
        private static Companion Pet(string skill) => CompanionCatalog.ForSkill(skill);

        private static Companions With(params string[] skills)
        {
            var pets = new Companions(new PlayerSkills(), () => 1.0);
            foreach (string skill in skills) pets.Add(Pet(skill));
            return pets;
        }

        private static Companions Again(Companions pets, Action<SaveData> change = null)
        {
            var data = new SaveData();
            pets.Save(data);
            change?.Invoke(data);
            var back = new Companions(new PlayerSkills(), () => 1.0);
            back.Restore(data);
            return back;
        }

        // ---- who sits there ---------------------------------------------------------------------

        [Test]
        public void TheNewestOneSitsThereUntilThePlayerChooses()
        {
            var pets = With();
            Assert.AreEqual(((Companion)null, ""), (pets.AtCamp, pets.CampText));
            pets.Add(Pet("mining"));
            Assert.AreSame(Pet("mining"), pets.AtCamp);
            pets.Add(Pet("cooking"));
            Assert.AreSame(Pet("cooking"), pets.AtCamp);
            Assert.AreSame(Pet("cooking"), Again(pets).AtCamp);
            pets.ToggleAtCamp(Pet("mining"));
            pets.Add(Pet("farming"));
            Assert.AreSame(Pet("mining"), pets.AtCamp, "a new one takes no chosen place");
            Assert.AreEqual("mining:1", pets.CampText);
        }

        [Test]
        public void TheChoiceIsKeptAndASecondClickTakesItAway()
        {
            var pets = With("mining", "cooking", "farming");
            int changes = 0;
            pets.Changed += () => changes++;
            pets.ToggleAtCamp(Pet("cooking"));
            Assert.AreSame(Pet("cooking"), Again(pets).AtCamp);
            pets.ToggleAtCamp(Pet("cooking"));
            Assert.IsNull(pets.AtCamp);
            Assert.IsNull(Again(pets).AtCamp, "nobody, also after the next start");
            Assert.AreEqual("", Again(pets).CampText);
            pets.ToggleAtCamp(Pet("farming"));
            Assert.AreSame(Pet("farming"), Again(pets).AtCamp);
            Assert.AreEqual(3, changes);
            pets.ToggleAtCamp(Pet("magic"));
            pets.ToggleAtCamp(null);
            Assert.AreEqual((Pet("farming"), 3), (pets.AtCamp, changes), "one that was not found cannot come");
        }

        [Test]
        public void AnOldSaveOrAnOddOneShowsTheNewest()
        {
            foreach (string saved in new[] { null, "", "pet.nonsense", "pet.magic" })
                Assert.AreSame(Pet("cooking"), Again(With("mining", "cooking"), data => data.companionAtCamp = saved).AtCamp, saved);
            Assert.IsNull(Again(With(), data => data.companionAtCamp = "pet.mining").AtCamp);
        }

        [Test]
        public void NoBonusHangsOnTheChoice()
        {
            var pets = With("mining", "cooking", "farming");
            string Bonuses() => string.Join(" ", CompanionCatalog.All.Select(p => $"{p.SkillId}:{pets.XpBonusFor(p.SkillId)}/{pets.SpeedBonusFor(p.SkillId)}/{pets.HelperIn(p.SkillId)?.Id}"));
            string before = Bonuses();
            StringAssert.Contains($"mining:{Companions.XpPercent}/{Companions.SpeedPercent}/", before);
            foreach (string skill in new[] { "mining", "cooking", "cooking", "farming" })
            {
                pets.ToggleAtCamp(Pet(skill));
                Assert.AreEqual(before, Bonuses(), skill);
                pets.Grow("mining", 60);
            }
            Assert.AreEqual(240.0, pets.GrowthSeconds("pet.mining"), "and they all go on growing");
        }

        [Test]
        public void WhatAnotherPlayerSendsIsReadWithCare()
        {
            var grown = With("hunting");
            grown.Grow("hunting", CompanionGrowth.GrownHours * 3600);
            Assert.AreEqual((Pet("hunting"), CompanionGrowth.Grown), Companions.ReadCampText(grown.CampText));
            foreach (string text in new[] { null, "", ":", "hunting", "hunting:0", "hunting:4", "hunting:x", "dragon:1", "hunting:1:2", "<b>rude</b>:1" })
                Assert.AreEqual(((Companion)null, 0), Companions.ReadCampText(text), text);
            foreach (var pet in CompanionCatalog.All) Assert.Less(pet.SkillId.Length + 2, Companions.LongestCampText);
        }

        // ---- at the fire ------------------------------------------------------------------------

        private static CampMember At(int seat, string pet) => new("Player " + seat, seat == 0, seat, id: seat == 0 ? 0 : (ulong)(10 + seat), pet: pet);
        private static List<VisualElement> Seen(CampProps props) => props.Behind.Children().Concat(props.Front.Children()).ToList();

        [Test]
        public void EachPlayerHasOneAndItComesAndGoesWithThem()
        {
            var props = new CampProps();
            var clicked = new List<ulong>();
            props.PetClicked = clicked.Add;
            props.SetPets(new[] { At(0, "farming:1") });
            var own = Seen(props).Single();
            Assert.AreEqual("camp-pet.farming", own.name);
            Assert.AreSame(CompanionArt.Icon(Pet("farming")), own.Query<Image>().Last().image);

            props.SetPets(new[] { At(0, "farming:1"), At(1, "hunting:3"), At(2, ""), At(3, "farming:2") });
            Assert.AreEqual((2, 1), (props.Behind.childCount, props.Front.childCount), "at the back behind the flame, in front before it, and none for whoever shows none");
            CollectionAssert.Contains(Seen(props), own, "the first one goes on with what it does");
            var fox = Seen(props).Single(e => e.name == "camp-pet.hunting");
            Assert.AreSame(CompanionArt.Icon(Pet("hunting"), CompanionGrowth.Grown), fox.Query<Image>().Last().image);
            StringAssert.Contains("the fox", fox.tooltip, "it is called as it has grown");

            props.SetPets(new[] { At(0, "farming:1"), At(3, "farming:2") });
            Assert.AreEqual(2, Seen(props).Count, "it leaves with its player");
            props.SetPets(new[] { At(0, "") });
            Assert.IsEmpty(Seen(props));
        }

        [Test]
        public void TheyMoveOnlyWithBackgroundMotion()
        {
            var props = new CampProps();
            props.SetPets(new[] { At(0, "farming:1") });
            var picture = Seen(props).Single().Query<Image>().Last().parent; // with its light
            (Vector3, float) Drawn() => (picture.style.scale.value.value, picture.style.translate.value.y.value);
            var still = Drawn();
            Assert.Less(still.Item1.x, 0f, "on the left it looks to the right");
            var seen = new HashSet<(Vector3, float)>();
            for (int i = 0; i < 300; i++) { props.Move(1f / 30f, true); seen.Add(Drawn()); }
            Assert.Greater(seen.Count, 10);
            props.Move(0f, false);
            Assert.AreEqual(still, Drawn());
        }

        /// <summary>The log hides their feet, never the head; the one that flies is in the air behind it.</summary>
        [Test]
        public void TheyStandBehindTheEndOfTheLog()
        {
            var layout = CampLayout.Parse(AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Pachari/Art/Camp/camp_large_layout.json").text);
            foreach (var pet in CompanionCatalog.All)
            foreach (int stage in new[] { CompanionGrowth.Small, CompanionGrowth.Young, CompanionGrowth.Grown })
            for (int seat = 0; seat < 4; seat++)
            {
                var props = new CampProps();
                props.SetPets(new[] { At(seat, pet.SkillId + ":" + stage) });
                props.Arrange(layout.Width, layout.Height, 1f);
                var at = Place(Seen(props).Single());
                float hidden = (at.yMax - CampLogs.EdgeAt(at.center.x, seat)) / at.height;
                string which = $"{pet.Name}, seat {seat}, stage {stage}";
                if (pet.SkillId == "magic") Assert.That(hidden, Is.InRange(0f, .08f), which);
                else Assert.That(hidden, Is.InRange(.2f, .32f), which);
            }
        }

        private static Rect Place(VisualElement e) => new(e.style.left.value.value, e.style.top.value.value, e.style.width.value.value, e.style.height.value.value);

        /// <summary>The places by the numbers of the picture: beside the own player, clear of the flame, the trophies, the other players and the signs.</summary>
        [Test]
        public void EachSitsCloseToItsPlayerAndCoversNothing()
        {
            var layout = CampLayout.Parse(AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Pachari/Art/Camp/camp_large_layout.json").text);
            var props = new CampProps();
            props.SetTrophies("skill.mining|skill.fishing|skill.cooking", AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset"));
            var trophies = Seen(props);
            Assert.AreEqual(3, trophies.Count);
            foreach (int stage in new[] { CompanionGrowth.Small, CompanionGrowth.Young, CompanionGrowth.Grown })
            {
                props.SetPets(Enumerable.Range(0, 4).Select(i => At(i, "hunting:" + stage)).ToList());
                props.Arrange(layout.Width, layout.Height, 1f);
                var flame = new Rect(layout.fire[0] * layout.Width - 26f, 0f, 52f, layout.fire[1] * layout.Height);
                var pets = Seen(props).Except(trophies).ToList();
                Assert.AreEqual(4, pets.Count);
                foreach (var pet in pets)
                {
                    var at = Place(pet);
                    var own = layout.seats.OrderBy(s => (Player(s).center - at.center).magnitude).First();
                    string which = $"seat {own.index}, stage {stage}";
                    Assert.Less(Mathf.Abs(Player(own).center.x - at.center.x), 48f, which + ": close beside its player");
                    Assert.IsFalse(at.Overlaps(flame), which + ": the flame");
                    foreach (var trophy in trophies) Assert.IsFalse(at.Overlaps(Place(trophy)), which + ": " + trophy.name);
                    foreach (var seat in layout.seats)
                    {
                        if (seat.index != own.index) Assert.IsFalse(at.Overlaps(Player(seat)), $"{which}: player {seat.index}");
                        // In front the sign hangs 26 texels under the seat, at the back its end is at the head of the player.
                        float y = seat.pos[1] * layout.Height, x = Player(seat).center.x;
                        var sign = seat.front ? new Rect(x - 45f, y + 26f, 90f, 40f) : new Rect(x - 45f, 0f, 90f, Player(seat).yMin);
                        Assert.IsFalse(at.Overlaps(sign), $"{which}: the sign of {seat.index}");
                    }
                }
            }

            // A figure is drawn 77 texels large, and the player in it has an empty edge around.
            Rect Player(CampLayout.Seat seat)
            {
                float size = layout.figure.size * .8f, x = seat.pos[0] * layout.Width, y = seat.pos[1] * layout.Height;
                if (seat.front) x += Mathf.Sign(layout.fire[0] * layout.Width - x) * 10f;
                float top = y - (seat.front ? .74f : .68f) * size + 1f;
                return Rect.MinMaxRect(x - size * .3f, top + size * .1f, x + size * .3f, top + size * .9f);
            }
        }
    }

    /// <summary>On the real page: choosing, and what is drawn over what.</summary>
    public class CampPetPageTests : PageTests
    {
        [Test]
        public void TheLogsAreDrawnOverThemAndThePlayersOverTheLogs()
        {
            Play(40, false);
            Call("ShowCamp");
            var stage = root.Q("camp-stage");
            int At(string name) => stage.IndexOf(stage.Q(name));
            var players = stage.Children().Select((e, i) => (e, i)).Where(p => p.e is FireLitFigure).Select(p => p.i).ToList();
            Assert.AreEqual(4, players.Count);
            var order = new[] { At("camp-props-behind"), At("camp-logs-back"), players[0], players[1], At("camp-props-front"), At("camp-logs-front"), players[2], players[3] };
            CollectionAssert.IsOrdered(order, string.Join(" ", order));
            Assert.GreaterOrEqual(order[0], 0);
        }

        [Test]
        public void AClickOnOneOpensThePageOfTheCompanions()
        {
            var session = Play(40, false);
            session.Companions.Add(CompanionCatalog.ForSkill("mining"));
            Call("ShowCamp");
            var stage = root.Q("camp-stage");
            Assert.IsEmpty(root.Query<Button>(className: "pets__one").ToList());
            var pet = stage.Q("camp-pet.mining");
            using (var click = ClickEvent.GetPooled()) { click.target = pet; pet.SendEvent(click); }
            Assert.AreEqual(CompanionCatalog.All.Count, root.Query<Button>(className: "pets__one").ToList().Count);
        }

        [Test]
        public void ThePlayerChoosesOnThePageOfTheCompanions()
        {
            var session = Play(40, false);
            foreach (string skill in new[] { "mining", "farming" }) session.Companions.Add(CompanionCatalog.ForSkill(skill));
            var tab = Enum.Parse(typeof(MainScreenController).GetNestedType("BoardTab", Hidden), "Companions");
            Call("OpenBoardTab", tab);
            // All of them stand on shelves; the one that is chosen there stands large beside them, with its button.
            string Shown() => string.Join(", ", root.Query<Button>(className: "pet-card__camp").ToList().Select(b => $"{b.name} {b.text}"));
            Assert.AreEqual(CompanionCatalog.All.Count, root.Query<Button>(className: "pets__one").ToList().Count);
            Assert.AreEqual("camp-choice-farming At your camp", Shown(), "it opens at the one that sits at the fire");
            Press("pet-cooking");
            Assert.AreEqual("", Shown(), "only for those that were found");
            Press("pet-mining");
            Assert.AreEqual("camp-choice-mining Show at the camp", Shown());
            string AtFire() { Call("RefreshCamp"); return string.Join(", ", root.Q("camp-stage").Query<VisualElement>().Where(e => (e.name ?? "").StartsWith("camp-pet.")).ToList().Select(e => e.name)); }
            Assert.AreEqual("camp-pet.farming", AtFire());

            Press("camp-choice-mining");
            Assert.AreEqual("camp-choice-mining At your camp", Shown());
            Assert.AreEqual("camp-pet.mining", AtFire());
            Press("camp-choice-mining");
            Assert.AreEqual("camp-choice-mining Show at the camp", Shown());
            Assert.AreEqual("", AtFire());

            void Press(string name)
            {
                using (var submit = NavigationSubmitEvent.GetPooled()) { var button = root.Q<Button>(name); submit.target = button; button.SendEvent(submit); }
                Call("RefreshQuestView");
            }
        }
    }
}
