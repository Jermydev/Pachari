using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Pachari.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>
    /// A long evening of somebody without a controller, with clicks, arrow keys, Tab, Enter and Escape in any order: nothing meant for a
    /// controller may show, an arrow key never leaves the page or a text box, and no press ends in an error.
    /// </summary>
    public class MouseAndKeysTests : PageTests
    {
        private const BindingFlags Any = Hidden | BindingFlags.Public;
        private static readonly string[] Pages = { "ShowCamp", "ShowTown", "ShowBank", "ShowQuests", "ShowShop", "ShowTower", "ShowMerchant" };
        // Buttons that end the evening, change this computer or the profile.
        private static readonly string[] LeftAlone = { "small window", "quit", "folder", "delete", "leave game", "main menu", "profile", "full screen", "reset", "language" };
        private PadNavigator pad;
        private string last = "";

        [Test]
        public void ALongEveningWithoutAController([Values(1, 2)] int seed)
        {
            var errors = new List<string>();
            void Hear(string text, string stack, LogType type)
            {
                // Pictures drawn at run time are thrown away as in the open game, which the editor does not like.
                if (type is LogType.Error or LogType.Exception or LogType.Assert && !text.StartsWith("Destroy may not be called from edit mode")) errors.Add($"{last}: {text}");
            }
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
            Application.logMessageReceived += Hear;
            try { Evening(new System.Random(seed), seed % 2 == 0 ? 99 : 40); }
            finally { Application.logMessageReceived -= Hear; }
            Assert.IsEmpty(string.Join("\n", errors.Distinct()));
        }

        private void Evening(System.Random dice, int level)
        {
            var session = Play(level, false);
            session.GiveGold(1_000_000_000);
            int n = 0;
            foreach (var item in database.AllItems) if (n++ % 12 == 0) session.Inventory.Set(item.Id, 500);
            typeof(VisualElement).GetMethod("SetSize", Any).Invoke(root.panel.visualTree, new object[] { new Vector2(1920, 1080) });
            root.Q("profile-screen").style.display = DisplayStyle.None; // it goes when the game manager opens a profile, which sleeps here
            ((UiFeel)Get("feel")).Moving = false;
            pad = (PadNavigator)Get("pad");
            pad.IsPadMoving = () => false;
            var skills = database.Skills.Where(s => s != null).ToList();
            int typing = 0;
            for (int step = 0; step < 1000; step++)
            {
                int roll = dice.Next(100);
                var at = (VisualElement)root.focusController.focusedElement;
                if (step % 40 == 0) { if (dice.Next(2) == 0) Call(last = Pages[dice.Next(Pages.Length)]); else Call("Select", skills[dice.Next(skills.Count)]); }
                else if (roll < 45)
                {
                    var way = (NavigationMoveEvent.Direction)(1 + dice.Next(4));
                    last = $"arrow {way} on {Name(at)}";
                    string page = Page();
                    bool typed = pad.IsTyping;
                    if (typed) typing++;
                    Send(NavigationMoveEvent.GetPooled(way));
                    LayOut();
                    if (typed) Assert.IsTrue(pad.IsTyping, last + ": the arrow keys belong to the text");
                    Assert.AreEqual(page, Page(), last);
                }
                else if (roll < 55) { last = "Tab on " + Name(at); Send(NavigationMoveEvent.GetPooled(NavigationMoveEvent.Direction.Next)); }
                else if (roll < 65) { if (at != null && !IsLeftAlone(at)) { last = "Enter on " + Name(at); Send(NavigationSubmitEvent.GetPooled()); } }
                else if (roll < 90) ClickSomething(dice);
                else
                {
                    last = "Escape";
                    Send(KeyDownEvent.GetPooled('\0', KeyCode.Escape, EventModifiers.None));
                    Send(KeyUpEvent.GetPooled('\0', KeyCode.Escape, EventModifiers.None));
                }
                Settle();
                Assert.IsFalse(pad.Active || root.ClassListContains("pad-on") || IsShown((VisualElement)Get("padHints")), last + ": there is no controller");
            }
            Assert.Greater(typing, 0, "nobody wrote anything");
        }

        private void ClickSomething(System.Random dice)
        {
            var spots = Everything(root).Where(e => PadNavigator.IsSpot(e) && !IsLeftAlone(e) && pad.CanReach(e)).ToList();
            if (spots.Count == 0) { Call("CloseEverythingOpen"); return; }
            var spot = spots[dice.Next(spots.Count)];
            last = "click on " + Name(spot);
            if (spot is TextField or Toggle or DropdownField or Slider or SliderInt) spot.Focus(); else PadNavigator.Click(spot);
        }

        // As the keys arrive in the game: at the innermost thing that has the focus.
        private void Send(EventBase evt)
        {
            using (evt)
            {
                evt.target = (VisualElement)typeof(FocusController).GetMethod("GetLeafFocusedElement", Any).Invoke(root.focusController, null) ?? root;
                root.panel.visualTree.SendEvent(evt);
            }
        }

        private void LayOut()
        {
            for (int i = 0; i < 2; i++) root.panel.GetType().GetMethod("ValidateLayout").Invoke(root.panel, null);
        }

        private void Settle()
        {
            LayOut();
            root.panel.GetType().GetMethod("TickSchedulingUpdaters", Any).Invoke(root.panel, null);
            LayOut();
            Call("TickPad", .1f);
        }

        /// <summary>What is open: everything with a name, without the boxes that follow the focus.</summary>
        private string Page() => string.Join(",", Everything(root).Select(e => e.name).Where(n => !string.IsNullOrEmpty(n) && !n.StartsWith("unity") && !n.Contains("feel") && !n.Contains("hover") && !n.Contains("tooltip")));

        private static IEnumerable<VisualElement> Everything(VisualElement element)
        {
            for (int i = 0; i < element.hierarchy.childCount; i++)
            {
                var child = element.hierarchy[i];
                if (child is Scroller || !child.enabledSelf || !IsShown(child) || child.name.Contains("tooltip")) continue;
                yield return child;
                if (child is not (TextField or Toggle or Slider or SliderInt or DropdownField or Button)) foreach (var inside in Everything(child)) yield return inside;
            }
        }

        private static bool IsShown(VisualElement element) => element.resolvedStyle.display != DisplayStyle.None && element.worldBound.width > 1f;
        private static bool IsLeftAlone(VisualElement element) { string name = Name(element).ToLowerInvariant(); return LeftAlone.Any(name.Contains); }
        private static string Name(VisualElement element) => element == null ? "nothing" : $"{element.name} .{string.Join(".", element.GetClasses().Where(c => !c.StartsWith("unity")).Take(3))} \"{(element as TextElement)?.text}\"";
    }
}
