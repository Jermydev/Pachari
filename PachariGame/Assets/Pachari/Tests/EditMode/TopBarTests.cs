using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Pachari.Game;
using Pachari.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>The top bar under the mouse: whatever can be clicked there gets a frame and its picture moves, and nothing else moves with it.</summary>
    public class TopBarTests : PageTests
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private VisualElement Wallet => root.Q(className: "gold-wallet");
        private bool effects;

        [SetUp] public void RememberEffects() => effects = GameSettings.ScreenEffects;
        [TearDown] public void PutEffectsBack() => GameSettings.ScreenEffects = effects;

        private void LayOut() { for (int i = 0; i < 3; i++) root.panel.GetType().GetMethod("ValidateLayout").Invoke(root.panel, null); }

        private List<VisualElement> Begin(bool moving)
        {
            Play(60, false).Fire.SawPrologue();
            GameSettings.ScreenEffects = moving;
            Call("ApplyScreenEffects");
            typeof(VisualElement).GetMethod("SetSize", Any).Invoke(root.panel.visualTree, new object[] { new Vector2(1920f, 1080f) });
            root.Q("profile-screen").style.display = DisplayStyle.None;
            for (int i = 0; i < 20; i++) Picture(50);
            var all = root.Q("header").Query().Where(e => UiFeel.IsClickable(e) && LivelyTouches.IsShown(e) && e.layout.width > 1f).ToList();
            Assert.GreaterOrEqual(all.Count, 12, string.Join(", ", all.Select(Name)));
            foreach (string known in new[] { "Camp", "Town", "nav-combat", "Bank", "Quests", "Shop", "Journal", "Party", "Peddler", "goal-fold", "total-level-badge", "header-pachari", "header-more" })
                CollectionAssert.Contains(all.Select(Name), known);
            return all;
        }

        private static string Name(VisualElement e) => string.IsNullOrEmpty(e.name) ? e.Q<Label>(className: "nav-tile__name")?.text ?? e.GetType().Name : e.name;

        private static void Mark(VisualElement e, string state, bool on)
        {
            var property = typeof(VisualElement).GetProperty("pseudoStates", Any);
            int one = Convert.ToInt32(Enum.Parse(property.PropertyType, state)), now = Convert.ToInt32(property.GetValue(e));
            property.SetValue(e, Enum.ToObject(property.PropertyType, on ? now | one : now & ~one));
        }

        // How everything in a button is turned, lifted and lit. What its words say may change at any time.
        private static string Pose(VisualElement of) => string.Join("\n", of.Query().ToList().Select(e =>
            $"{e.resolvedStyle.scale} {e.resolvedStyle.translate} {e.resolvedStyle.rotate} {e.resolvedStyle.opacity} {(e as Image)?.uv}"));

        private static void Mouse<T>(VisualElement over) where T : PointerEventBase<T>, new()
        {
            using var told = PointerEventBase<T>.GetPooled();
            told.target = over;
            over.SendEvent(told);
        }

        [Test]
        public void WhatCanBeClickedHasAFrameUnderTheMouseAndForTheKeyboard()
        {
            var all = Begin(false); // the frame stays without the screen effects
            (Background, Color) Behind(VisualElement e) { LayOut(); return (e.resolvedStyle.backgroundImage, e.resolvedStyle.backgroundColor); } // a frame, or light on the wood
            foreach (var thing in all)
            {
                if (thing.ClassListContains("skill-row--selected")) continue; // it has its frame all the time
                var before = Behind(thing);
                Mark(thing, "Hover", true);
                var under = Behind(thing);
                Mark(thing, "Hover", false);
                Assert.AreNotEqual(before, under, Name(thing));
                root.AddToClassList("feel-keys");
                Mark(thing, "Focus", true);
                Assert.AreEqual(under, Behind(thing), Name(thing) + " with the keyboard");
                Mark(thing, "Focus", false);
                root.RemoveFromClassList("feel-keys");
                Assert.AreEqual(before, Behind(thing), Name(thing));
            }
            var plain = Behind(Wallet);
            Mark(Wallet, "Hover", true);
            Assert.AreEqual(plain, Behind(Wallet), "a frame means: this can be clicked");
            Mark(Wallet, "Hover", false);
        }

        [Test]
        public void AMessageCardHasAFrameUnderTheMouseAndStaysAsLongAsBefore()
        {
            Begin(true);
            var card = (VisualElement)Call("ShowContentToast", null, "A message", "Click it.", null);
            for (int i = 0; i < 20; i++) Picture(50);
            var (place, before) = (card.worldBound, card.resolvedStyle.unityBackgroundImageTintColor);
            Mark(card, "Hover", true);
            Mouse<PointerEnterEvent>(card);
            Picture(50);
            Assert.AreNotEqual(before, card.resolvedStyle.unityBackgroundImageTintColor);
            Assert.AreEqual(place, card.worldBound);
            for (int i = 0; i < 16; i++) Picture(500);
            Assert.IsNull(card.panel, "nine seconds, also under the mouse");
        }

        [Test]
        public void EveryPictureMovesUnderTheMouseAndNothingElse([Values(true, false)] bool moving)
        {
            var all = Begin(moving).Append(Wallet).ToList();
            foreach (var thing in all)
            {
                var places = all.Select(e => e.worldBound).ToList();
                string still = Pose(thing);
                Mouse<PointerEnterEvent>(thing);
                var poses = new HashSet<string>();
                for (int i = 0; i < 16; i++)
                {
                    Picture(80);
                    poses.Add(Pose(thing));
                    CollectionAssert.AreEqual(places, all.Select(e => e.worldBound), Name(thing) + ": a button jumped");
                }
                Mouse<PointerLeaveEvent>(thing);
                if (moving) Assert.Greater(poses.Count, 1, Name(thing) + " stands still");
                else Assert.AreEqual(still, poses.Single(), Name(thing) + " moves without the screen effects");
                for (int i = 0; i < 8; i++) Picture(80);
                Assert.AreEqual(still, Pose(thing), Name(thing) + " does not come to rest");
            }
        }
    }
}
