using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>
    /// A page is opened and the picture that does it takes long, as at the first opening or on a busy PC. The next one does what is due before it
    /// lays out the page (ElementDisplay.OnceLaidOut), and still everything has to end up in its place.
    /// </summary>
    public class SlowPictureTests : PageTests
    {
        private ScrollView Skill => root.Q<ScrollView>("skill-detail");

        private void Begin()
        {
            Play(99, true).Fire.SawPrologue();
            root.Q("profile-screen").style.display = DisplayStyle.None;
            typeof(VisualElement).GetMethod("SetSize", Hidden | System.Reflection.BindingFlags.Public).Invoke(root.panel.visualTree, new object[] { new Vector2(1600f, 900f) });
            Pictures(0);
        }

        private void Pictures(int slow)
        {
            Picture(slow);
            for (int i = 0; i < 40; i++) Picture(16);
        }

        [Test]
        public void ASkillOpensWhereItWasLeft([Values(16, 200)] int milliseconds)
        {
            Begin();
            Call("Select", database.Get("mining"));
            Pictures(16);
            float end = Skill.verticalScroller.highValue;
            Assert.Greater(end, 60f, "there is something to scroll");
            Skill.scrollOffset = new Vector2(0f, end);
            Pictures(16);
            Call("Select", database.Get("fishing"));
            Pictures(16);
            Call("Select", database.Get("mining"));
            Pictures(milliseconds);
            Assert.AreEqual(end, Skill.scrollOffset.y, 1f);
        }

        [Test]
        public void WhatWasSearchedForIsInSight([Values(16, 200)] int milliseconds)
        {
            Begin();
            var last = database.Get("mining").Actions.Last(a => a != null);
            Call("OpenFound", new SearchEntry { Group = SearchGroup.Recipes, Id = last.Id, Extra = "mining", Name = last.DisplayName });
            Pictures(milliseconds);
            var lit = root.Q(className: "search-found");
            Assert.IsNotNull(lit);
            Assert.IsTrue(lit.GetFirstAncestorOfType<ScrollView>().contentViewport.worldBound.Contains(lit.worldBound.center));
        }
    }
}
