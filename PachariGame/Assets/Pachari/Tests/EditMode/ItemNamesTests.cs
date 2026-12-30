using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>
    /// Wherever a page names an item by itself, or with a number, its picture is there and the mouse gets the item card. A sentence is
    /// something else. If this fails for a new place, use ItemHover.MarkRow (it has a picture) or ItemChip.Of (it has none).
    /// </summary>
    public class ItemNamesTests : PageTests
    {
        /// <summary>What names an item and needs no card, and why.</summary>
        private static readonly (string style, string why)[] NotNeeded =
        {
            ("item-window__name", "the window of that very item"), ("equipment-tooltip", "the item card itself"), ("item-toast", "goes away by itself"),
            ("content-toast", "goes away by itself"), ("resource-changes", "goes away by itself"), ("archives-title", "the page of that very item"),
            ("item-window__heading", "the window of that very item"),
            ("water__rod", "which rod a water needs: all rods lie on the page below with their pictures, and the name has the card"),
        };

        private void LayOut() { for (int i = 0; i < 3; i++) root.panel.GetType().GetMethod("ValidateLayout").Invoke(root.panel, null); }

        [Test]
        public void WhateverNamesAnItemShowsItsPictureAndItsCard()
        {
            var session = Play(60, true);
            session.Fire.SawPrologue();
            TownConditionTests.Opened(session);
            root.Q("profile-screen").style.display = DisplayStyle.None;
            foreach (string item in new[] { "oak_logs", "copper_ore" }) session.Requests.Ask(item, 50);

            var names = database.AllItems.Where(i => i != null).Select(i => i.DisplayName).ToHashSet();
            var number = new Regex(@"^(?:[+×x\d.,%\s]+)?(.+?)(?:\s*[:·(×].*)?$", RegexOptions.Singleline);
            var pages = database.Skills.Select(s => ("skill " + s.Id, (Action)(() => Call("Select", s)))).ToList();
            foreach (string page in new[] { "ShowBank", "ShowShop", "ShowQuests", "ShowTower", "ShowMerchant", "ShowContracts", "ShowGearSets", "OpenParty" }) pages.Add((page, () => Call(page)));
            pages.Add(("contract rewards", () => Call("ShowContracts", true)));
            pages.Add(("dungeons", () => Call("OpenParty", true, null)));
            pages.Add(("requests", () => Call("ShowRequests", null, 10)));
            pages.Add(("found items", () => Call("ShowRecords", "items", null)));
            foreach (string id in new[] { "oak_logs", "bronze_sword", "minor_health_potion" }) pages.Add(("item " + id, () => Call("ShowItemInfo", database.FindItem(id), false)));
            foreach (string house in new[] { "town_hall", "apothecary" })
                pages.Add(("town " + house, () => { Call("ShowTown"); ((TownView)Get("town")).Select(house); Call("RefreshTownRebuild"); }));

            var wrong = new SortedSet<string>();
            int seen = 0;
            foreach (var (page, open) in pages)
            {
                Call("CloseEverythingOpen");
                open();
                for (int i = 0; i < 5; i++) Picture(50);
                LayOut();
                foreach (var label in root.Query<TextElement>().ToList())
                {
                    if (string.IsNullOrEmpty(label.text) || label.worldBound.width < 2f || !LivelyTouches.IsShown(label)) continue;
                    string words = Regex.Replace(label.text, "<[^>]+>", "").Trim();
                    if (!names.Contains(words) && !names.Contains(number.Match(words).Groups[1].Value)) continue;
                    if (NotNeeded.Any(n => Around(label).Any(e => e.ClassListContains(n.style)))) continue;
                    seen++;
                    string where = $"{page}: \"{words}\" .{string.Join(".", label.GetClasses())}";
                    var marked = ItemHover.MarkedAt(label, out _);
                    if (marked == null) wrong.Add(where + " has no item card");
                    else if (!ItemHover.WholeOf(marked).Query().ToList().Any(e => e is Image { image: not null } || !e.resolvedStyle.backgroundImage.IsEmpty() && e.name != label.name && e.childCount == 0))
                        wrong.Add(where + " has no picture");
                }
            }
            Assert.Greater(seen, 100, "it finds names at all");
            Assert.IsEmpty(wrong, string.Join("\n", wrong));
        }

        private static IEnumerable<VisualElement> Around(VisualElement e) { for (; e != null; e = e.parent) yield return e; }
    }
}
