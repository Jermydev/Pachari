using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using Pachari.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>The journal on the real screen: the order of its sets, its search, and that nothing names what was not found.</summary>
    public class JournalTests : PageTests
    {
        private static readonly SearchGroup[] Things = { SearchGroup.Items, SearchGroup.Recipes, SearchGroup.Monsters, SearchGroup.Shop };

        private void Show(string tab) => Call("ShowJournal", Enum.Parse(typeof(MainScreenController).GetNestedType("JournalTab", Hidden), tab));
        private TextField Box => root.Q<TextField>("journal-search");
        private void Type(string text) { Box.value = text; if (Get("searchList") == null) Call("OnSearchTyped"); } // without a frame the change is not told
        private void Choose(ItemSet set) { Set("setShown", set.Id); Set("setGroup", ""); Call("DrawJournal"); }
        private VisualElement Tile(string piece) => root.Q("set-pieces").Q("piece-" + piece);
        private static string[] Texts(VisualElement of) => of.Query<Label>().ToList().Select(l => l.text).ToArray();

        // ---- the order ----

        [Test]
        public void TheSetsStandInTheirFourGroupsAndInAnOrderAPlayerKnows()
        {
            var sets = ItemSetCatalog.Build(database);
            CollectionAssert.AreEqual(new[] { "Gathering", "Crafting", "Gear", "Fights", "Adventure" }, ItemSetCatalog.Groups);
            CollectionAssert.IsOrdered(sets.Select(s => Array.IndexOf(ItemSetCatalog.Groups, s.Group)));
            // Work: skill after skill, as in the menu.
            var menu = database.Skills.OrderBy(s => s.Group).Select(s => s.Id).ToList();
            foreach (string group in new[] { ItemSetCatalog.Gathering, ItemSetCatalog.Crafting })
            {
                var skills = sets.Where(s => s.Group == group && s.Id.Contains('.')).Select(s => menu.IndexOf(s.Id.Split('.')[0])).ToList();
                Assert.IsFalse(skills.Contains(-1));
                CollectionAssert.IsOrdered(skills, group);
            }
            var armor = sets.Where(s => s.Id.StartsWith("armour.")).ToList();
            CollectionAssert.IsOrdered(armor.Select(s => s.Level));
            Assert.AreEqual(armor.Count, sets.Where(s => s.Group == ItemSetCatalog.Gear).TakeWhile(s => s.Id.StartsWith("armour.")).Count(), "armor first, then the gear for work");
            var fights = sets.Where(s => s.Group == ItemSetCatalog.Fights).ToList();
            Assert.AreEqual("monsters", fights[^1].Id);
            CollectionAssert.IsOrdered(fights.Take(fights.Count - 1).Select(s => s.Level));
        }

        [Test]
        public void TheListHasAHeadingForEveryGroupAndAllOfItStaysInPlaceWhateverIsFound()
        {
            var session = Play(1, false);
            string[] Shown() => root.Q("sets-list").Query<Button>().ToList().Select(b => b.name).ToArray();
            Show("Sets");
            CollectionAssert.AreEqual(ItemSetCatalog.Groups, root.Q("sets-list").Query<Label>(className: "sets__heading").ToList().Select(l => l.text));
            var before = Shown();
            CollectionAssert.AreEqual(session.ItemSets.All.Select(s => "set-" + s.Id), before);
            foreach (string piece in session.ItemSets.Find("mining.gems").Pieces) session.Inventory.Add(piece, 1);
            session.ItemSets.Check();
            CollectionAssert.AreEqual(before, Shown());
            Call("CloseFightWindow");
            Set("setShown", "");
            Show("Sets");
            Assert.AreEqual("mining.gems", Get("setShown"), "it opens at the reward that waits");
            Assert.IsNotNull(root.Q("set-claim"));
            Assert.AreEqual("Claim your reward", root.Q<Button>("sets-claim-all").text);
            Assert.AreEqual("Gathering (1)", root.Q<Button>("sets-group-gathering").text);
            Set("setGroup", ItemSetCatalog.Fights);
            Call("DrawJournal");
            Assert.IsEmpty(root.Q("sets-list").Query<Label>(className: "sets__heading").ToList());
            Assert.IsTrue(Shown().All(n => session.ItemSets.Find(n[4..]).Group == ItemSetCatalog.Fights));
        }

        // ---- where it opens ----

        [Test]
        public void WhoIsLookedForOpensAndNobodyElseIsRead()
        {
            var session = Play(10, false);
            TownPeopleTests.ComeTo(session, null);
            var unread = session.People.Met.Where(session.People.HasNews).Select(p => p.Id).ToList();
            Assert.Greater(unread.Count, 2);
            Call("ShowPerson", unread[^1]);
            Assert.IsNotNull(root.Q("person-page"));
            Assert.AreEqual(unread[^1], Get("personShown"));
            CollectionAssert.AreEqual(unread.Take(unread.Count - 1), session.People.Met.Where(session.People.HasNews).Select(p => p.Id));
        }

        [Test]
        public void ItsButtonOpensTheMapThatIsWhole()
        {
            var session = Play(10, false);
            foreach (var each in session.People.Met) session.People.Read(each); // news about people would wait too
            Show("Stories");
            Call("CloseFightWindow");
            void Press() { using var click = ClickEvent.GetPooled(); var row = (VisualElement)Get("journalRow"); click.target = row; row.SendEvent(click); }
            Press();
            Assert.AreEqual("Stories", Get("journalTab").ToString(), "nothing waits: as it was left");
            Call("CloseFightWindow");
            for (int i = 0; i < TreasureMaps.PiecesPerMap; i++) session.Maps.AddPiece();
            Press();
            Assert.AreEqual("Map", Get("journalTab").ToString());
        }

        // ---- what is not found ----

        [Test]
        public void ANewPlayerReadsNoNameOfAPieceThatIsMissing()
        {
            var session = Play(1, false);
            Show("Sets");
            foreach (var set in session.ItemSets.All)
            {
                Choose(set);
                foreach (string piece in set.Pieces)
                {
                    bool known = set.Kind switch { SetKind.Items => session.Finds.IsKnown(database.FindItem(piece)), SetKind.Monsters => session.Finds.IsMet(piece), _ => session.ItemSets.Has(set, piece) };
                    var tile = Tile(piece);
                    var texts = Texts(tile);
                    if (known) { CollectionAssert.DoesNotContain(texts, "???", piece); continue; }
                    CollectionAssert.AreEqual(new[] { "???" }, texts, piece); // and the sign as its picture
                    // On the computer the painted sign for "not found yet" stands there since the new menus. Any other picture would give the piece away.
                    Assert.IsTrue(tile.Query<Image>().ToList().All(i => i.image != null && i.image == Signs.NotFoundYet), piece);
                    Assert.IsTrue(tile.Q<Label>(className: "sets__name").ClassListContains("unknown-name"), piece);
                    if (set.Kind == SetKind.Items) StringAssert.DoesNotContain(database.FindItem(piece).DisplayName, tile.tooltip, piece);
                }
            }
            Show("Recipes");
            foreach (var card in root.Q("secret-recipes").Query<Button>().ToList())
                Assert.AreEqual(1, Texts(card).Count(t => t == "???"), card.name);
        }

        // The item card and the right click ask ItemHover: whatever is marked there would be named after all.
        private static void NothingIsMarked(VisualElement row, string what)
        {
            foreach (var part in row.Query<VisualElement>().ToList().Append(row)) Assert.IsNull(ItemHover.MarkedAt(part, out _), what);
        }

        [Test]
        public void NoItemCardGivesAwayWhatIsUnknown()
        {
            var session = Play(1, false);
            Show("Sets");
            int unknown = 0;
            foreach (var set in session.ItemSets.All)
            {
                Choose(set);
                foreach (string piece in set.Pieces)
                    if (Texts(Tile(piece)).Contains("???")) { NothingIsMarked(Tile(piece), piece); unknown++; }
            }
            Assert.Greater(unknown, 100);
            // One that is found while the journal is open gets its card, and not before.
            Choose(session.ItemSets.Find("woodcutting.main"));
            NothingIsMarked(Tile("oak_logs"), "oak_logs");
            session.Inventory.Add("oak_logs", 1);
            Call("DrawJournal");
            Assert.AreEqual(Tile("oak_logs"), ItemHover.MarkedAt(Tile("oak_logs"), out var item));
            Assert.AreEqual("oak_logs", item.Id);

            Show("Recipes");
            foreach (var card in root.Q("secret-recipes").Query<Button>().ToList()) NothingIsMarked(card, card.name);
            Type("sword");
            foreach (var row in root.Q("journal-found").Query<Button>(className: "search-row").ToList().Where(r => Texts(r).Contains("???"))) NothingIsMarked(row, row.name);
            Call("ShowRecords", "items", null);
            foreach (var row in root.Q("records-overlay").Query<VisualElement>(className: "records-row").ToList().Where(r => Texts(r).Contains("???"))) NothingIsMarked(row, "the page of found items");
        }

        [Test]
        public void WhatIsFoundOnceIsShownForGoodAndAMonsterFromTheFirstMeeting()
        {
            var session = Play(1, false);
            Show("Sets");
            Choose(session.ItemSets.Find("woodcutting.main"));
            CollectionAssert.Contains(Texts(Tile("oak_logs")), "???");
            session.Inventory.Add("oak_logs", 1);
            session.Inventory.TryRemove("oak_logs", 1);
            Call("DrawJournal");
            CollectionAssert.AreEqual(new[] { database.FindItem("oak_logs").DisplayName }, Texts(Tile("oak_logs")));
            var monsters = session.ItemSets.Find("monsters");
            string first = monsters.Pieces[0];
            Choose(monsters);
            CollectionAssert.Contains(Texts(Tile(first)), "???");
            session.Statistics.RecordMonster(first, "melee");
            Call("DrawJournal");
            CollectionAssert.DoesNotContain(Texts(Tile(first)), "???");
            Assert.IsTrue(Tile(first).ClassListContains("sets__piece--missing"), "met, but not beaten");
        }

        [Test]
        public void ThePageOfFoundItemsKeepsTheSameSecret()
        {
            var session = Play(1, false);
            Call("ShowRecords", "items", null);
            var rows = root.Q("records-overlay").Query<VisualElement>(className: "records-row").ToList();
            Assert.AreEqual(40, rows.Count);
            int known = database.AllItems.Count(session.Finds.IsKnown);
            Assert.That(known, Is.InRange(1, 39));
            Assert.AreEqual(40 - known, rows.Count(r => r.Q<Label>(className: "records-name").text == "???"));
        }

        [Test]
        public void WhatAnOldSaveStillTellsOfIsKnownAndStaysKnownWhenItIsSold()
        {
            var old = GameSession.CreateNew(0, "Old", DateTime.UtcNow, database).ToSaveData(DateTime.UtcNow);
            old.items.Add(new ItemCountEntry { id = "oak_logs", count = 3 }); // held, but never written down
            old.equipment.Add(new EquipmentEntry { skillId = "melee", slot = EquipmentSlot.Tool, itemId = "copper_sword" });
            old.soldLately.Add(new Sale { itemId = "iron_ore", amount = 1, gold = 1, when = DateTime.UtcNow.Ticks });
            old.tradeHeldItems.Add(new ItemCountEntry { id = "copper_ore", count = 1 });
            old.combatRecords.Add(new ItemCountEntry { id = "goblin_scout", count = 1 });
            foreach (string id in new[] { "oak_logs", "copper_sword", "iron_ore", "copper_ore" }) old.statistics.foundItemIds.Remove(id);
            var session = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(old)), database);
            session.Inventory.Set("oak_logs", 0);
            session.Inventory.Set("copper_ore", 0);
            foreach (string id in new[] { "oak_logs", "copper_sword", "iron_ore", "copper_ore" }) Assert.IsTrue(session.Finds.IsKnown(database.FindItem(id)), id);
            Assert.IsFalse(session.Finds.IsKnown(database.FindItem("cobalt_ore")));
            Assert.IsTrue(session.Finds.IsMet("goblin_scout"));
            Assert.IsFalse(session.Finds.IsMet("crystal_golem"));
        }

        // ---- the search ----

        [Test]
        public void TheSearchFindsWhatIsUnknownButNeverNamesOrShowsIt()
        {
            var session = Play(99, false); // every recipe is open, and nothing was made
            var search = new EverythingSearch(session, database);
            foreach (var entry in search.All.Where(e => e.IsHidden))
            {
                Assert.AreEqual("???", entry.Name);
                Assert.IsNull(entry.Icon, entry.HiddenName);
                StringAssert.DoesNotContain(entry.HiddenName, entry.Note.Split(',')[0], entry.HiddenName);
            }
            foreach (var item in database.AllItems.Where(i => i != null && !session.Finds.IsKnown(i)))
            {
                var found = search.Find(item.DisplayName, Things).Groups.Where(g => Things.Contains(g.group)).SelectMany(g => g.entries).ToList();
                Assert.IsTrue(found.Any(e => e.IsHidden), $"{item.Id} is not found at all");
                Assert.IsFalse(found.Any(e => e.Name == item.DisplayName && e.Extra != "outfit"), item.Id); // a dye is called Wheat, too
            }
            session.Inventory.Add("iron_bar", 1);
            var known = new EverythingSearch(session, database).Find("iron bar").Groups.Where(g => Things.Contains(g.group)).Select(g => g.entries[0].Name).ToList();
            CollectionAssert.Contains(known, database.FindItem("iron_bar").DisplayName);
        }

        [Test]
        public void TypingShowsWhatIsFoundAndAnEmptyBoxBringsThePageBack()
        {
            Play(50, true);
            Assert.IsNull(root.Q("header-search"), "the button of the top bar is gone");
            Show("Recipes");
            Assert.IsNotNull(root.Q("secret-recipes"));
            Type("pine");
            Assert.IsNull(root.Q("secret-recipes"));
            Assert.Greater(root.Q("journal-found").Query<Button>(className: "search-row").ToList().Count, 3);
            Assert.AreEqual(1, root.Q("journal-found").Query(className: "search-row--chosen").ToList().Count);
            var box = Box;
            Call("OnJournalChanged"); // something was found meanwhile
            Assert.AreSame(box, Box, "the typing goes on");
            Assert.IsNotNull(root.Q("journal-found"));
            Assert.IsTrue((bool)Call("CloseTopWindow"));
            Assert.AreEqual("", Box.value, "the first step back empties the box");
            Assert.IsNotNull(root.Q("secret-recipes"));
            Type("pine");
            Call("TurnTo", Enum.Parse(typeof(MainScreenController).GetNestedType("JournalTab", Hidden), "Map"));
            Assert.AreEqual("", Box.value);
            Assert.IsNull(root.Q("journal-found"));
            Assert.IsNotNull(root.Q(className: "treasure"));
        }

        [Test]
        public void TheShortcutOpensTheJournalAsItWasLeft()
        {
            Play(50, true);
            Show("Stories");
            Call("CloseFightWindow");
            Assert.IsTrue((bool)Call("RunShortcut", Shortcuts.Search));
            Assert.IsNotNull(Box);
            Assert.IsNotNull(root.Q("story-pages"));
            StringAssert.Contains("(F)", Box.parent[0].tooltip);
        }

        [Test]
        public void OnTheSetsTheSearchBeginsWithTheSets()
        {
            Play(50, true);
            Show("Sets");
            Type("mining");
            Assert.AreEqual("Your journal", root.Q("journal-found").Q<Label>(className: "records-section").text);
            Show("Map");
            Type("mining");
            Assert.AreEqual("Skills", root.Q("journal-found").Q<Label>(className: "records-section").text);
        }

        [Test]
        public void EveryKindOfResultOpensItsPage([Values(false, true)] bool owned)
        {
            var session = Play(99, owned);
            session.Quests.TakeNext();
            foreach (var group in new EverythingSearch(session, database).All.GroupBy(e => (e.Group, e.Extra, e.IsHidden)))
            {
                var entry = group.First();
                Assert.DoesNotThrow(() => Call("OpenFound", entry), $"{entry.Group} {entry.RealName}");
                if (entry.Group == SearchGroup.Journal) Assert.IsNotNull(root.Q("journal-window"), entry.Name);
                if (entry.IsHidden && entry.Group is SearchGroup.Items or SearchGroup.Monsters) Assert.IsNull(root.Q("records-overlay"), entry.RealName);
            }
        }
    }
}
