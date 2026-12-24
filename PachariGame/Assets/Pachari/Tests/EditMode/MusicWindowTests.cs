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
