using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Audio;
using Pachari.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>The time bar and the volume sliders of the music window and the settings. How a song jumps is heard only in the running game.</summary>
    public class MusicWindowTests : PageTests
    {
        private static readonly string[] Volumes = { "master-volume", "music-volume", "sfx-volume", "ui-volume" };
        private float volume;

        [SetUp] public void Begin() { volume = MusicPlayer.Volume; Play(10, false); Call("ShowMusic"); }
        [TearDown] public void PutBack() => MusicPlayer.Volume = volume;

        private Slider Place => root.Q("music-window").Q<Slider>("music-place");
        private Slider Loud => root.Q("music-window").Q<Slider>("music-window-volume");
        private static string Sign(Slider slider) => slider.Q("slider-tip").Q<Label>().text;

        [TearDown]
        public void AComputerAgain() { Set("phoneLayout", false); root.RemoveFromClassList("phone"); root.AddToClassList("computer"); }

        /// <summary>The list is longer than the window. Every song can be reached, and nothing is cut off, on every size of screen and of letters.</summary>
        [Test] public void EverySongCanBeReachedAndNothingIsCutOff() => Cases.Run(this);
        [Case(1920, 1080, 100, 1f)]
        [Case(1920, 1080, 140, 1f)]
        [Case(1920, 1080, 100, 2f / 3f)] // a screen of 1280 x 720
        [Case(1920, 1080, 140, 2f / 3f)]
        [Case(1600, 900, 100, 0.8f)] // the same with the largest buttons
        [Case(1600, 900, 140, 0.8f)]
        [Case(1164, 537, 100, 2f)] // a phone
        [Case(970, 448, 100, 2.4f)] // and with its largest size
        private void EverySongCanBeReachedAndNothingIsCutOff(int width, int height, int text, float pixels)
        {
            PixelsPerPoint(pixels);
            root.style.position = Position.Absolute;
            (root.style.width, root.style.height) = (width, height);
            root.Q("main-screen").style.display = DisplayStyle.Flex;
            root.Q("profile-screen").style.display = DisplayStyle.None;
            TextAt(text);
            LayOut();
            bool phone = height < 600;
            if (phone) { Set("phoneLayout", true); root.AddToClassList("phone"); root.RemoveFromClassList("computer"); }
            Call("ShowMusic");
            LayOut();

            var panel = root.Q("music-window").Q(className: "music-panel");
            var list = panel.Q<ScrollView>("music-list");
            var rows = list.Query(className: "music-row").ToList();
            Assert.AreEqual(SongBook.All.Count, rows.Count);
            var room = panel.worldBound;
            Assert.IsTrue(room.xMin >= 0f && room.yMin >= 0f && room.xMax <= width && room.yMax <= height, $"the window {room}");
            var seen = list.contentViewport.worldBound;
            Assert.GreaterOrEqual(seen.height / rows[0].layout.height, phone ? 6f : 9f, "that many songs at once");
            var wrong = new List<string>();
            foreach (var part in panel.Children())
            {
                if (part.worldBound.xMin < room.xMin || part.worldBound.xMax > room.xMax || part.worldBound.yMax > room.yMax) wrong.Add($"{string.Join(".", part.GetClasses())} at {part.worldBound} is not inside {room}");
                foreach (var other in panel.Children().TakeWhile(o => o != part))
                    if (Rect.MinMaxRect(part.worldBound.xMin + 1f, part.worldBound.yMin + 1f, part.worldBound.xMax - 1f, part.worldBound.yMax - 1f).Overlaps(other.worldBound)) wrong.Add($"{part.GetClasses().Last()} and {other.GetClasses().Last()} lie on each other");
            }
            foreach (var row in rows)
            {
                list.ScrollTo(row);
                LayOut();
                if (row.worldBound.yMin < seen.yMin - 1f || row.worldBound.yMax > seen.yMax + 1f || row.worldBound.xMax > seen.xMax + 1f) wrong.Add($"{row.Q<Label>().text} cannot be scrolled into view");
                foreach (var label in row.Query<TextElement>().ToList().Where(l => l.text.Length > 0))
                {
                    var need = label.MeasureTextSize(label.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined);
                    if (need.x > label.contentRect.width + 1f || need.y > label.contentRect.height + 1f) wrong.Add($"{label.text}: needs {need}, has {label.contentRect.size}");
                }
            }
            Assert.IsEmpty(wrong, string.Join("\n", wrong));
        }

        private void LayOut() { for (int i = 0; i < 4; i++) root.panel.GetType().GetMethod("ValidateLayout").Invoke(root.panel, null); }

        [Test]
        public void EveryVolumeSliderSaysItsPercent()
        {
            foreach (var slider in Volumes.Select(name => root.Q<Slider>(name)).Append(Loud))
            {
                Assert.AreEqual(1, slider.Query("slider-tip").ToList().Count, slider.name);
                Assert.AreEqual("unity-dragger", slider.Q("slider-tip").parent.name, "it goes along with the handle");
            }
            Assert.IsFalse(Loud.ClassListContains("slider--told"), "only while it moves");
            Assert.AreEqual(("0%  off", "1%", "35%", "99%", "100%  max"), (SliderTip.Percent(0f), SliderTip.Percent(.01f), SliderTip.Percent(.35f), SliderTip.Percent(.99f), SliderTip.Percent(1f)));
        }

        [Test]
        public void TheVolumeOfTheWindowIsThatOfTheSettings()
        {
            Loud.value = .35f;
            Assert.AreEqual("35%", Sign(Loud));
            Assert.IsTrue(Loud.ClassListContains("slider--told"));
            Assert.AreEqual(.35f, root.Q<Slider>("music-volume").value, 1e-4f);
            Assert.AreEqual(.35f, MusicPlayer.Volume, 1e-4f);
        }

        [Test]
        public void TheTimeBarIsASliderThatAClickAndAControllerCanMove()
        {
            Assert.AreEqual((0f, 1f, 0f), (Place.lowValue, Place.highValue, Place.pageSize), "a click anywhere goes there");
            Assert.IsTrue(Place.focusable);
            Assert.IsFalse(Place.enabledSelf, "nothing plays in a test, so there is nothing to move in");
            Assert.DoesNotThrow(() => MusicPlayer.Seek(30f), "without a song nothing happens");
        }

        [Test]
        public void ASliderTellsOnceWhenItIsLetGoAndAtEveryStepOfTheKeys()
        {
            var slider = new Slider(0f, 1f);
            root.Add(slider);
            var told = new List<float>();
            var tip = SliderTip.On(slider, SliderTip.Percent, told.Add);
            void Send<T>(Func<Event, T> make, EventType type) where T : EventBase { using var e = make(new Event { type = type, button = 0 }); e.target = slider; slider.SendEvent(e); }
            slider.value = .2f;
            slider.value = .25f;
            CollectionAssert.AreEqual(new[] { .2f, .25f }, told);
            Send(PointerDownEvent.GetPooled, EventType.MouseDown);
            Assert.IsTrue(tip.IsHeld);
            slider.value = .5f;
            slider.value = .7f;
            Assert.AreEqual(2, told.Count, "nothing while it is held");
            Assert.AreEqual("70%", Sign(slider));
            Send(PointerUpEvent.GetPooled, EventType.MouseUp);
            Assert.IsFalse(tip.IsHeld);
            Assert.AreEqual(3, told.Count);
            Assert.AreEqual(.7f, told[2], .11f, "a click in the corner of an empty slider may move it");
            slider.RemoveFromHierarchy();
        }
    }
}
