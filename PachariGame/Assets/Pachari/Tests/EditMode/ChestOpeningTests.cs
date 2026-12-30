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
    /// <summary>A chest from the front opens, its finds come out toward the player, and then the window with all of them stands over it.</summary>
    public class ChestOpeningTests : PageTests
    {
        private static readonly List<ChestPlan.Place> Lines = Enumerable.Range(0, 12).Select(i => new ChestPlan.Place(100f + i % 2 * 200f, 200f + i / 2 * 60f, 50f)).ToList();

        [TestCase(new[] { 0, 0, 1 }, false, 2320)]
        [TestCase(new[] { 0, 2 }, true, 1430)]
        [TestCase(new[] { 0, 0, 0, 0, 0, 1, 2, 3 }, false, 2516)]
        public void ItTakesAsLongAsTheExampleTheOwnerChose(int[] ranks, bool quick, int end) => Assert.AreEqual(end, new ChestPlan(ranks, quick, Lines).End, 2);

        [Test]
        public void EveryFindComesOutAndEndsInItsLine([Values(1, 2, 3, 4, 7, 9, 10)] int count, [Values(0, 1, 2, 3)] int best, [Values] bool quick)
        {
            var plan = new ChestPlan(Enumerable.Range(0, count).Select(i => i == count - 1 ? best : 0).ToArray(), quick, Lines);
            Assert.LessOrEqual(plan.End, quick ? 2000 : 2800, "nobody waits long");
            Assert.IsTrue(plan.LidAt < plan.BestAt && plan.BestAt < plan.End && plan.LidAt < plan.WindowAt && plan.WindowAt < plan.End, $"{plan.LidAt} {plan.BestAt} {plan.WindowAt} {plan.End}");
            for (int row = 0; row < count; row++)
            {
                int find = plan.FindOf(row);
                float Item(ChestValue value, float at) => plan.Read(ChestPart.Item, find, value, at);
                Assert.AreEqual(0f, Item(ChestValue.Alpha, plan.LidAt), "nothing is seen before the lid is up");
                Assert.IsTrue(Enumerable.Range(0, plan.End).Any(t => Item(ChestValue.Alpha, t) >= 1f && Item(ChestValue.Front, t) >= 1f), "it comes out of the chest");
                Assert.AreEqual(Lines[row].X, ChestPlan.MiddleX + Item(ChestValue.X, plan.End), .01f);
                Assert.AreEqual(Lines[row].Y, ChestPlan.MiddleY + Item(ChestValue.Y, plan.End), .01f);
                Assert.AreEqual(Lines[row].Size, ChestPlan.FindSize * Item(ChestValue.Scale, plan.End), .01f);
                Assert.AreEqual((0f, 1f, 1f), (Item(ChestValue.Alpha, plan.End), plan.Read(ChestPart.Row, row, ChestValue.Front, plan.End), plan.Read(ChestPart.Row, row, ChestValue.Alpha, plan.End)), "the picture of the line takes over");
                // It never jumps: from one hundredth of a second to the next it goes a small way only.
                for (int t = plan.LidAt; t < plan.End; t += 10)
                    if (Item(ChestValue.Alpha, t) > 0f && Item(ChestValue.Alpha, t + 10) > 0f)
                        Assert.Less(new Vector2(Item(ChestValue.X, t + 10) - Item(ChestValue.X, t), Item(ChestValue.Y, t + 10) - Item(ChestValue.Y, t)).magnitude, 70f, $"find {find} at {t}");
            }
            Assert.AreEqual((1f, 1f, 1f, 1f), (plan.Read(ChestPart.Window, ChestValue.Alpha, plan.End), plan.Read(ChestPart.Window, ChestValue.Scale, plan.End), plan.Read(ChestPart.Buttons, ChestValue.Alpha, plan.End), plan.Read(ChestPart.Open, ChestValue.Alpha, plan.End)));
            Assert.AreEqual(best > 0 && (!quick || best > 1), plan.AllSparks.Count > 0, "light flies out of what is rare");
            Assert.AreEqual((90f, 0f), (plan.Read(ChestPart.Keyhole, ChestValue.Turn, plan.LidAt), plan.Read(ChestPart.Keyhole, ChestValue.Turn, plan.WindowAt)), "the lock is open before the lid moves, and has turned back when the window comes");
        }

        [Test]
        public void EveryKindWithALineHasItsThreePicturesAndEveryPictureALine()
        {
            Assert.IsTrue(ChestPictures.Lines.ContainsKey("chest"), "the plain one is always there");
            foreach (var (kind, at) in ChestPictures.Lines)
            {
                Assert.That(at.Length, Is.InRange(6, 7), kind);
                Assert.IsTrue(0f < at[0] && at[0] < at[1] && at[1] < at[2] && at[2] <= 1f, $"{kind}: the hinge, the front wall and the feet stand below each other");
                // What turns lies on the front wall, which does not move. Without it only light comes out, somewhere below the hinge.
                Assert.IsTrue(at[4] > (at[5] > 0f ? at[1] : at[0]) && at[4] < at[2] && at[3] > 0f && at[3] < 1f, $"{kind}: the place of the lock");
                Assert.IsTrue(at[5] == 0f || at[5] >= .05f && at[4] - at[5] / 2f >= at[0] && at[4] + at[5] / 2f <= at[2] && at[3] - at[5] / 2f >= 0f && at[3] + at[5] / 2f <= 1f, $"{kind}: what turns is on the chest");
                if (at.Length > 6) Assert.IsTrue(at[6] > 0f && at[6] <= 1f, $"{kind}: how far it stretches");
                if (kind != "chest") Assert.IsNotNull(database.FindItem(kind), $"{kind} is no item");
                foreach (string step in new[] { "closed", "half", "open" })
                {
                    var picture = Resources.Load<Texture2D>($"Pachari/Chests/{kind}_{step}");
                    Assert.IsNotNull(picture, $"{kind}_{step}");
                    Assert.AreEqual(picture.width, picture.height, $"{kind}_{step} is a square");
                    Assert.AreEqual(TextureFormat.BC7, picture.format, $"{kind}_{step} is compressed: there are many of them");
                    Assert.IsFalse(picture.isReadable, $"{kind}_{step} is in memory only once");
                }
            }
            foreach (var picture in Resources.LoadAll<Texture2D>("Pachari/Chests"))
                Assert.IsTrue(ChestPictures.Lines.ContainsKey(picture.name.Substring(0, picture.name.LastIndexOf('_'))), picture.name + " has no line in chests.txt");
        }

        private VisualElement Window => root.Q("chest-window");
        private ChestOpeningView View => root.Q<ChestOpeningView>();
        private void Show(int width = 1920, int height = 1080)
        {
            root.style.position = Position.Absolute;
            (root.style.width, root.style.height) = (width, height);
            for (int i = 0; i < 3; i++) Picture(50);
        }

        private static void Press(Button button)
        {
            using var press = NavigationSubmitEvent.GetPooled();
            press.target = button;
            button.SendEvent(press);
        }

        // An opening with so many different things in it, the dearest ones first.
        private ChestOpening Of(ItemDefinition chest, int kinds, int count = 1)
        {
            var opening = new ChestOpening { Opened = chest, Count = count };
            foreach (var item in database.AllItems.Where(i => i.Icon != null && i.GearRarity != GearRarity.None).OrderByDescending(i => i.GearRarity).Take(kinds / 2)) opening.Gear.Add(item);
            foreach (var item in database.AllItems.Where(i => i.Icon != null && i.GearRarity == GearRarity.None).OrderByDescending(i => i.DisplayName.Length).Take(kinds - opening.Gear.Count)) opening.Finds.Add((item, 1234));
            return opening;
        }

        [Test]
        public void TheFirstClickShowsEverythingAndTheNextOneCloses()
        {
            var session = Play(60, false);
            var chest = database.Dungeons.First(d => d.Chest != null).Chest;
            session.Inventory.Set(chest.Id, 3);
            bool effects = GameSettings.ScreenEffects;
            try
            {
                GameSettings.ScreenEffects = true;
                Show();
                Call("OpenFromBank", chest.Id, 1);
                Show();
                Assert.IsTrue(View.IsPlaying);
                Assert.AreEqual(0f, Window.Q(className: "chest-got").resolvedStyle.opacity, "nothing is told before the lid is up");
                Press(Window.Q<Button>("chest-good"));
                Assert.IsNotNull(Window, "it only jumps to the end");
                Assert.IsFalse(View.IsPlaying);
                Show();
                Assert.AreEqual((1f, 1f), (Window.Q(className: "chest-got").resolvedStyle.opacity, Window.Q(className: "chest-got__buttons").resolvedStyle.opacity));
                Press(Window.Q<Button>("chest-again"));
                Assert.IsTrue(View.IsPlaying);
                View.Finish();
                Show();
                Assert.AreEqual(1, Window.Query(className: "chest-got").ToList().Count, "the old window is gone");
                Assert.AreEqual(1, session.Inventory.Count(chest.Id));
                Press(Window.Q<Button>("chest-good"));
                Assert.IsNull(Window);
            }
            finally { GameSettings.ScreenEffects = effects; }
        }

        /// <summary>The screen knows 256 steps of "half clear". Where the large lights end on the dark ground, one step must not be seen as a round edge.</summary>
        [Test]
        public void TheLargeLightsEndSoftly()
        {
            var session = Play(60, false);
            var chest = database.Dungeons.First(d => d.Chest != null).Chest;
            session.Inventory.Set(chest.Id, 3);
            Call("ShowChestOpening", Of(chest, 4));
            var lights = View.Query<VisualElement>().ToList().Select(e => e.resolvedStyle.backgroundImage.texture).Where(t => t != null && t.name.StartsWith("chest light ")).Distinct().ToList();
            foreach (string kind in new[] { "Chest", "Flash", "Rays" })
            {
                var light = lights.SingleOrDefault(t => t.name == "chest light " + kind);
                Assert.IsNotNull(light, kind);
                float off = light.GetPixels().Where(p => p.a * p.r < .02f).Max(p => Mathf.Abs(Mathf.Round(p.a * 255f) / 255f - p.a) * p.r);
                Assert.Less(off, .0005f, kind);
            }
        }

        /// <summary>In the first picture nothing has a time yet. The light of a rare find must not tell it before the chest is there, and a window that goes stays where it was.</summary>
        [Test]
        public void NothingIsSeenBeforeItBegins()
        {
            var session = Play(60, false);
            var chest = database.Dungeons.First(d => d.Chest != null).Chest;
            session.Inventory.Set(chest.Id, 3);
            bool effects = GameSettings.ScreenEffects;
            try
            {
                GameSettings.ScreenEffects = true;
                Show();
                Call("ShowChestOpening", Of(chest, 4));
                Picture(0);
                Assert.IsEmpty(View.Query<VisualElement>().ToList().Where(IsSeen).Select(e => $"{e.name} {string.Join(".", e.GetClasses())} {e.worldBound}"));
                View.Finish();
                Show();
                var gone = Window.Q(className: "chest-got");
                var place = gone.worldBound.center;
                Press(Window.Q<Button>("chest-again"));
                Picture(0);
                Assert.IsNotNull(gone.panel, "it fades away");
                Assert.Less((gone.worldBound.center - place).magnitude, 2f, "it does not jump");
                Assert.AreEqual(2, Window.Query(className: "chest-got").ToList().Count);
            }
            finally { GameSettings.ScreenEffects = effects; }

            static bool IsSeen(VisualElement element)
            {
                var style = element.resolvedStyle;
                if (style.backgroundImage.texture == null && style.backgroundImage.sprite == null && style.borderLeftWidth == 0f && style.backgroundColor.a == 0f && element is not Image { image: not null }) return false;
                if (style.visibility == Visibility.Hidden) return false;
                for (var e = element; e != null; e = e.hierarchy.parent) if (e.resolvedStyle.opacity == 0f || e.resolvedStyle.display == DisplayStyle.None) return false;
                return true;
            }
        }

        [Test]
        public void ItPlaysToTheEndByItself([Values(1, 3, 8, 13)] int kinds)
        {
            Play(60, false);
            bool effects = GameSettings.ScreenEffects;
            try
            {
                GameSettings.ScreenEffects = true;
                Show();
                Call("ShowChestOpening", Of(database.Dungeons.First(d => d.Chest != null).Chest, kinds));
                int pictures = 0, seen = 0;
                while (View.IsPlaying && pictures++ < 300)
                {
                    Picture(20);
                    if (Window.Query<Image>().ToList().Any(i => i.parent.parent != null && !i.ClassListContains("chest-got__picture") && i.resolvedStyle.visibility == Visibility.Visible && i.resolvedStyle.width == ChestPlan.FindSize)) seen++;
                }
                Assert.That(pictures, Is.InRange(90, 160), "about two and a half seconds");
                Assert.Greater(seen, 40, "the finds fly");
                Show();
                foreach (var find in Window.Query(className: "chest-got__slot").ToList()) Assert.AreEqual(1f, find.resolvedStyle.opacity);
                Assert.IsEmpty(Window.Query<Image>().ToList().Where(i => i.resolvedStyle.width == ChestPlan.FindSize), "nothing is left in the air");
            }
            finally { GameSettings.ScreenEffects = effects; }
        }

        /// <summary>The window holds one thing and thirteen, in every size of the letters: every name can be read, and the buttons are there.</summary>
        [Test]
        public void EverythingFits([Values(1, 3, 4, 10, 13)] int kinds, [Values(100, 125, 140)] int text, [Values(1080, 1200, 830)] int height)
        {
            bool effects = GameSettings.ScreenEffects;
            try
            {
                GameSettings.ScreenEffects = false;
                Play(60, false);
                TextAt(text);
                var chest = database.Dungeons.First(d => d.Chest != null).Chest;
                Show(1920, height);
                Call("ShowChestOpening", Of(chest, kinds, 30));
                Show(1920, height);
                var got = Window.Q(className: "chest-got");
                Assert.IsTrue(got.worldBound.yMin >= 0f && got.worldBound.yMax <= height && got.worldBound.xMin >= 0f, $"{got.worldBound}");
                foreach (var button in got.Query<Button>().ToList()) Assert.IsTrue(button.worldBound.yMax < got.worldBound.yMax && button.worldBound.xMax < got.worldBound.xMax, button.name);
                var lines = got.Query(className: "chest-got__find").ToList();
                Assert.AreEqual(kinds, lines.Count);
                for (int i = 0; i < lines.Count; i++)
                {
                    foreach (var words in lines[i].Query<Label>().ToList())
                    {
                        float need = words.MeasureTextSize(words.text, words.contentRect.width, VisualElement.MeasureMode.Exactly, 0, VisualElement.MeasureMode.Undefined).y;
                        Assert.LessOrEqual(need, words.contentRect.height + 1.5f, words.text);
                        Assert.LessOrEqual(words.worldBound.yMax, lines[i].worldBound.yMax + 1.5f, words.text);
                    }
                    for (int k = 0; k < i; k++) Assert.IsFalse(lines[k].worldBound.Overlaps(new Rect(lines[i].worldBound.x + 1f, lines[i].worldBound.y + 1f, lines[i].worldBound.width - 2f, lines[i].worldBound.height - 2f)));
                }
                if (kinds <= 10 && text == 100) Assert.LessOrEqual(got.Q<ScrollView>().verticalScroller.highValue, 1f, "ten are seen without scrolling");
            }
            finally { GameSettings.ScreenEffects = effects; }
        }
    }
}
