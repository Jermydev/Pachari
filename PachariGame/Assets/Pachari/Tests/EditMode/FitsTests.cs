using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Online;
using Pachari.Skills;
using Pachari.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>
    /// Every place is seen whole on every computer screen and with every size of text: no word is cut off, nothing stands out of its
    /// window or lies over something else, and nothing has to be scrolled that is not a long list.
    /// </summary>
    public class FitsTests : PageTests
    {
        /// <summary>The page in its own units: 1920x1080 and 1280x720, then the Steam Deck, and both again with "Text and button size" at its largest.</summary>
        private static readonly (Vector2 size, float larger)[] Pages = { (new(1920, 1080), 1f), (new(1821, 1138), 1f), (new(1600, 900), 1.2f), (new(1517, 948), 1.2f) };

        private readonly List<string> wrong = new();

        private bool everything;

        [SetUp]
        public void Begin()
        {
            wrong.Clear();
            everything = GameSettings.ShowEverything;
        }

        [TearDown]
        public void SendTheFriendsAway()
        {
            GameSettings.ShowEverything = everything;
            if (!TestParty.IsOn) return;
            TestParty.Empty();
            OnlineServices.Register(new OfflineLobby());
        }

        /// <summary>Each page size with each size of text.</summary>
        private IEnumerable<string> EverySize()
        {
            var setSize = typeof(VisualElement).GetMethod("SetSize", Hidden);
            foreach (var (size, larger) in Pages)
                foreach (int percent in GameSettings.TextPercents)
                {
                    PixelsPerPoint(larger);
                    setSize.Invoke(root.panel.visualTree, new object[] { size });
                    TextAt(percent);
                    yield return $"{size.x}x{size.y}, {percent}%";
                }
        }

        private void Frames() { for (int i = 0; i < 4; i++) Picture(300); }

        /// <summary>What hides this part, for the message of a test that wants to see it.</summary>
        private static string HiddenBy(VisualElement e)
        {
            if (e == null) return "it is not there";
            for (; e != null; e = e.parent) if (e.resolvedStyle.display == DisplayStyle.None || e.resolvedStyle.visibility == Visibility.Hidden) return "hidden with " + (e.name.Length > 0 ? e.name : string.Join(".", e.GetClasses()));
            return "seen";
        }

        private static bool IsSeen(VisualElement e)
        {
            for (; e != null; e = e.parent) if (e.resolvedStyle.display == DisplayStyle.None || e.resolvedStyle.visibility == Visibility.Hidden) return false;
            return true;
        }

        private static bool Meet(Rect a, Rect b) => Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin) > 2f && Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin) > 2f;

        /// <summary>Every word and button of this part is whole, inside of it and clear of the others. What a long list scrolls away does not count.</summary>
        private void LookOver(string where, VisualElement part, params string[] mayBeShortened)
        {
            var all = part.worldBound;
            var page = root.worldBound;
            if (all.xMin < page.xMin - 1f || all.xMax > page.xMax + 1f || all.yMin < page.yMin - 1f || all.yMax > page.yMax + 1f) wrong.Add($"{where}: {part.name} ends outside of the screen, {all}");
            var seen = part.Query<VisualElement>().Where(e => (e is Button || e is TextElement { text: { Length: > 0 } }) && IsSeen(e) && e.GetFirstAncestorOfType<Scroller>() == null).ToList();
            foreach (var e in seen)
            {
                string which = e is TextElement { text: { Length: > 0 } } said ? said.text.Replace('\n', ' ') : e.name;
                var box = e.worldBound;
                if (box.xMin < all.xMin - 1f || box.xMax > all.xMax + 1f || box.yMin < all.yMin - 1f || box.yMax > all.yMax + 1f) wrong.Add($"{where}: stands out: {which}");
                // A button with a picture says its word in a part of its own; one sign alone is always whole.
                bool isWord = !e.Query<TextElement>().ToList().Any(t => t != e);
                if (isWord && e is TextElement { text: { Length: > 1 } } text && !mayBeShortened.Any(e.ClassListContains))
                {
                    bool wraps = text.resolvedStyle.whiteSpace is WhiteSpace.Normal or WhiteSpace.PreWrap;
                    var need = text.MeasureTextSize(text.text, text.contentRect.width + 1f, wraps ? VisualElement.MeasureMode.Exactly : VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined);
                    if (need.y > text.contentRect.height + 2f || !wraps && need.x > text.contentRect.width + 1.5f) wrong.Add($"{where}: cut off: {which}");
                }
                foreach (var other in seen)
                    if (other != e && !other.Contains(e) && !e.Contains(other) && Meet(box, other.worldBound)) wrong.Add($"{where}: {which} lies over something");
            }
        }

        private static bool Scrolls(ScrollView view) => view.contentContainer.layout.height > view.contentViewport.layout.height + 1f;

        private void AllFits() => Assert.IsEmpty(wrong, string.Join("\n", wrong.Distinct()));

        [Test]
        public void TheCampTasksAndTheChatOfFourAreSeenWhole()
        {
            var session = Play(60, false);
            session.Fire.SawPrologue();
            root.Q("profile-screen").style.display = DisplayStyle.None;
            TestParty.Fill(session, database);
            foreach (string where in EverySize())
            {
                Call("ShowCamp");
                Frames();
                root.Q("camp-chat").style.display = DisplayStyle.Flex; // its messages come with the running game, which is not here
                Set("chatDirty", false);
                Call("RefreshCampTalk");
                Call("RefreshCampGoals");
                VisualElement tasks = root.Q("camp-goals-panel"), talk = root.Q("camp-talk-panel"), ask = root.Q("camp-ask");
                // The longest a task can say.
                tasks.Query<Label>(className: "camp-goal__name").Last().text = "Finish 400 leatherworking jobs";
                foreach (var own in tasks.Query<Label>(className: "camp-goal__own").ToList()) own.text = "Your part: 100 / 120 to get the reward";
                ask.Q<Label>(className: "camp-party__text").text = "You can hand something in to Tobin, Old Marta and the Blacksmith.";
                ask.style.display = DisplayStyle.Flex;
                Frames();
                Assert.AreEqual("seen, seen", $"{HiddenBy(talk)}, {HiddenBy(talk.Q(className: "camp-chat__reactions"))}", where);
                LookOver(where, tasks);
                LookOver(where, talk, "camp-mate__name");
                LookOver(where, ask);
                if (Scrolls(root.Q("camp-view").Q<ScrollView>(className: "camp-talk__scroll"))) wrong.Add($"{where}: trading has to be scrolled");
                if (Meet(tasks.worldBound, talk.worldBound)) wrong.Add($"{where}: the tasks lie over the chat");
                if (talk.worldBound.yMax > root.Q("camp-view").worldBound.yMax) wrong.Add($"{where}: the chat ends below the page");
                foreach (var button in talk.Query<Button>(className: "camp-chat__reaction").ToList()) Assert.IsNotEmpty(button.tooltip, where);
            }
            AllFits();
        }

        [Test]
        public void TheLastActionGivesWayToTheTimeUntilTheGoal()
        {
            var session = Play(60, true);
            session.Fire.SawPrologue();
            root.Q("profile-screen").style.display = DisplayStyle.None;
            GameSettings.ShowEverything = true; // otherwise the large card says it all
            var skill = database.Get("hunting");
            var action = skill.Actions.Last(a => a != null && a.RequiredLevel <= 60 && session.Runner.TryStart(a)); // some need a better rod
            Call("Select", skill);
            var used = database.FindItem("oak_logs");
            var made = database.HealingItems.OrderByDescending(i => i.DisplayName.Length).First();
            var changes = new Dictionary<string, ActionResourceDelta> { [used.Id] = new(1, 0), [made.Id] = new(0, 2) };
            foreach (string where in EverySize())
            {
                Frames();
                Set("resourceChangeFlushTimer", 9f); // shown at once
                Call("OnActionResourcesChanged", action, 1, changes);
                Frames();
                VisualElement row = root.Q("resource-change-row"), time = root.Q("forecast-eta"), pin = time.parent.Q(className: "goal-pin");
                Assert.AreEqual("seen, seen", $"{HiddenBy(row)}, {HiddenBy(pin)}", where);
                if (time.parent.worldBound.xMax > row.worldBound.xMin) wrong.Add($"{where}: the time to the goal ends at {time.parent.worldBound.xMax}, the last action begins at {row.worldBound.xMin}");
                if (time.worldBound.xMax > pin.worldBound.xMin + 1f) wrong.Add($"{where}: the button lies over the time");
                LookOver(where, row);
                var (name, below) = (root.Q<Label>("forecast-current-action"), root.Q(className: "skill-forecast__last"));
                if (below != null && IsSeen(below) && name.MeasureTextSize(name.text, name.contentRect.width, VisualElement.MeasureMode.Exactly, 0, VisualElement.MeasureMode.Undefined).y > name.layout.height + 2f)
                    wrong.Add($"{where}: the name of the action lies on the line below");
                var words = row.Query<Label>().Where(l => IsSeen(l) && l.text.Length > 0).ToList().Select(l => l.text).ToList();
                Assert.IsTrue(words.Any(w => w.StartsWith("+2")) && words.Any(w => w.StartsWith("−1")), where + ": the numbers stay");
                if (where == "1920x1080, 100%") CollectionAssert.AreEqual(new[] { "−1 " + used.DisplayName, "+2 " + made.DisplayName, $"{session.Inventory.Count(made.Id):N0} in bank" }.OrderBy(w => w), words.OrderBy(w => w), "nothing is missing where there is room");
                if (words.All(w => !w.EndsWith("in bank"))) StringAssert.Contains("in bank", string.Join("|", row.Query(className: "resource-change-entry").ToList().Select(e => e.tooltip)), where);
            }
            AllFits();
        }

        [Test]
        public void TheWatersAndTheCatchLeaveEachOtherRoom()
        {
            Play(60, false).Fire.SawPrologue();
            root.Q("profile-screen").style.display = DisplayStyle.None;
            foreach (string where in EverySize())
            {
                Call("Select", database.Get("fishing"));
                Frames();
                VisualElement waters = root.Q(className: "water-shelf"), front = root.Q(className: "water-front"), table = root.Q(className: "water-catch");
                Assert.IsTrue(IsSeen(waters) && IsSeen(front) && IsSeen(table), where);
                LookOver(where, root.Q(className: "fishing--place"));
                if (front.worldBound.yMin < waters.worldBound.yMax - 1f || table.worldBound.yMin < front.worldBound.yMax - 1f) wrong.Add($"{where}: they lie over each other, {waters.worldBound}, {front.worldBound}, {table.worldBound}");
            }
            AllFits();
        }

        [Test]
        public void EveryRodInTheMenuIsOnThePage()
        {
            var session = Play(99, true); // with all of them
            session.Fire.SawPrologue();
            root.Q("profile-screen").style.display = DisplayStyle.None;
            foreach (string where in EverySize())
            {
                Call("Select", database.Get("fishing"));
                Frames();
                root.Q<ScrollView>("skill-detail").scrollOffset = Vector2.zero;
                Picture(0);
                Call("OpenRodMenu");
                Frames();
                var menu = root.Q(className: "fishing-menu");
                var rows = menu.Query(className: "fishing-menu__row").ToList();
                Assert.Greater(rows.Count, 8, where);
                var (page, box) = (root.Q("skill-detail").worldBound, menu.worldBound);
                if (box.yMax > page.yMax + 1f || box.xMax > page.xMax + 1f) wrong.Add($"{where}: the menu ends at {box.max}, the page at {page.max}");
                LookOver(where, menu);
                int columns = rows.Select(r => Mathf.RoundToInt(r.worldBound.x)).Distinct().Count();
                if (where == "1920x1080, 100%") Assert.AreEqual((2, 960f), (columns, menu.layout.width), "beside each other, so that nothing has to be scrolled");
                Call("CloseFishingMenu");
            }
            AllFits();
        }

        [Test]
        public void ThePartyPageKeepsItsWordsInsideOfItsBoxes()
        {
            var session = Play(99, true);
            session.Fire.SawPrologue();
            root.Q("profile-screen").style.display = DisplayStyle.None;
            TestParty.Fill(session, database);
            foreach (string name in new[] { "Dungeon", "Bosses", "Ranged big" }) session.GearSets.SaveNew("melee", name);
            session.Equipment.Restore("ranged", EquipmentSlot.Tool, "oak_bow", database, 99); // without arrows: then a note stands there as well
            session.Equipment.Restore("magic", EquipmentSlot.Tool, "oak_staff", database, 99);
            // Each class has something else to choose: a weapon, three kinds of points or six elements.
            foreach (string size in EverySize())
            foreach (string style in RaidFighter.Styles)
            {
                string where = size + ", " + style;
                Assert.IsTrue(session.Raids.UseStyle(style), where);
                Call("OpenParty");
                Frames();
                var page = root.Q("raid-view");
                Assert.IsTrue(IsSeen(page), where);
                // A long name and what somebody is may be shortened: the click on the seat shows them.
                foreach (var seat in page.Query(className: "party-seat").ToList()) LookOver(where + ", seat", seat, "party-seat__name");
                LookOver(where + ", own part", page.Q(className: "party-own"));
                foreach (string box in new[] { "party-seats", "party-own" })
                    if (page.Q(className: box).worldBound.yMax > page.worldBound.yMax + 1f) wrong.Add($"{where}: {box} ends below the page");
                foreach (var column in page.Query(className: "raid__column").ToList().Where(IsSeen))
                    if (column.worldBound.height < 90f) wrong.Add($"{where}: only {column.worldBound.height} left for {string.Join(" ", column.GetClasses())}");
                if (size == "1920x1080, 100%") Assert.AreSame(page.Q(className: "party-own__style"), page.Q(className: "raid__potions").parent, "as it always was");
            }
            AllFits();
        }

        [Test]
        public void TheSettingsTheGoalsAndStopAfterAreSeenWhole()
        {
            var session = Play(60, true);
            session.Fire.SawPrologue();
            root.Q("profile-screen").style.display = DisplayStyle.None;
            session.Pins.Pin(GoalKind.Level, "leatherworking", 99);
            GameSettings.ShowEverything = true; // the button of the bar: otherwise it is on the large card
            var skill = database.Get("hunting");
            Assert.IsNotNull(skill.Actions.Last(a => a != null && a.RequiredLevel <= 60 && session.Runner.TryStart(a)));
            Call("Select", skill);
            foreach (string where in EverySize())
            {
                Frames();
                var stop = root.Q<Button>("stop-after");
                Assert.AreEqual("seen", HiddenBy(stop), where);
                foreach (string goal in new[] { "123,456 of 1,000,000", "4,280 of 10,000" }) // a player can type any amount
                {
                    stop.Q<Label>(className: "stop-after__state").text = goal;
                    Frames();
                    LookOver(where, stop);
                    Rect button = stop.worldBound, bar = stop.parent.worldBound;
                    if (button.xMin < bar.xMin - 1f || button.xMax > bar.xMax + 1f) wrong.Add($"{where}: the button of Stop after stands out of the bar with {goal}");
                }
                foreach (bool withPad in new[] { false, true })
                {
                    root.EnableInClassList("pad-on", withPad);
                    Call("ShowSetting", new object[] { null });
                    Frames();
                    var settings = root.Q("sound-panel").worldBound;
                    if (settings.yMax > root.worldBound.yMax) wrong.Add($"{where}: the settings end at {settings.yMax}, the screen at {root.worldBound.yMax}");
                    Call("SetSoundPanelOpen", false);
                }
                root.RemoveFromClassList("pad-on");
                Call("SetGoalsOpen", true);
                Frames();
                LookOver(where, root.Q("goal-box"));
                Call("SetGoalsOpen", false);
            }
            AllFits();
        }

        private const string Crushing = "Your Mage armor is far too weak here: one blow can take all your health. Click Mage again to change anyway.\n\n";

        private static T Of<T>(object view, string field) => (T)view.GetType().GetField(field, Hidden).GetValue(view);

        [Test]
        public void AFightInTheTowerAndInARaidIsSeenWhole()
        {
            var session = Play(99, true);
            session.Fire.SawPrologue();
            root.Q("profile-screen").style.display = DisplayStyle.None;
            foreach (string name in new[] { "Dungeon", "Bosses", "Ranged big" }) session.GearSets.SaveNew("melee", name);
            Assert.IsTrue(session.Tower.Enter());
            foreach (string where in EverySize())
            {
                Call("ShowTower");
                Fight(where, root.Q("tower-view"), Get("towerView"), Of<VisualElement>(Get("towerView"), "climbPage"), "Your Ranger hits it harder.");
                Call("OpenParty");
                var view = Get("raidView");
                foreach (string page in new[] { "lobbyPage", "dungeonPage", "partyBar" }) Of<VisualElement>(view, page).style.display = DisplayStyle.None;
                var fight = Of<VisualElement>(view, "fightPage");
                fight.style.display = DisplayStyle.Flex;
                RaidView.PlaceNote(Of<Label>(view, "ownNote"), Of<VisualElement>(view, "ownColumn"), Of<VisualElement>(view, "ownNoteBelow"));
                var rows = fight.Query(className: "raid-player").ToList();
                var says = new[] { ("Thimble", "Knight · Hunter · 28,300 damage"), ("Soot", "Knight · Protector · 129,682 damage"), ("Al", "Mage · 5 damage"), ("Sir Ember", "Ranger · Hunter · 30,656 damage") };
                for (int i = 0; i < rows.Count; i++)
                {
                    rows[i].style.display = DisplayStyle.Flex;
                    (rows[i].Q<Label>(className: "raid-player__name").text, rows[i].Q<Label>(className: "raid-player__state").text) = says[i % says.Length];
                }
                Frames();
                RaidView.MakeEven(rows.Select(r => r.Q<Label>(className: "raid-player__state")).ToList());
                Frames();
                LookOver($"{where}, {root.Q("raid-view").name}, players", fight.Q(className: "raid__column--group"));
                var heights = rows.Select(r => Mathf.Round(r.worldBound.height)).Distinct().ToList();
                if (heights.Max() - heights.Min() > 1f) wrong.Add($"{where}: the players in the raid are {string.Join(", ", rows.Select(r => $"{r.worldBound.height:0}"))} high");
                foreach (var row in rows) (row.Q<Label>(className: "raid-player__name").text, row.Q<Label>(className: "raid-player__state").text, row.Q<Label>(className: "raid-player__state").style.minHeight) = ("Morwenna the Brave, Keeper of the Drowned Bell", "", 0f);
                Fight(where, root.Q("raid-view"), view, fight, "The Tide Rises: Every 20 seconds a wave takes a third of your health, less for everyone behind a Protector. "
                    + "A shield helps you as a Knight.\n\nIt is weak to slashing, lightning and wind now. Your Ranger hits it harder.");
            }
            AllFits();
        }

        // The longest that each line can say.
        private void Fight(string where, VisualElement view, object code, VisualElement page, string advice)
        {
            Assert.IsTrue(IsSeen(page), where);
            foreach (var (name, text) in new[] { ("ownName", "Wanderer of the North"), ("ownHits", "Your last hit: 12,480\nIts last hit on you: 1,284 (crushing)"),
                         ("ownBrews", "Elixir of the Deep and Warding Brew wait."), ("ownNote", Crushing + advice) })
            {
                var label = Of<Label>(code, name);
                label.text = text;
                label.style.display = DisplayStyle.Flex;
            }
            var potions = Of<SupplyText>(code, "ownPotions");
            potions.Show("Superior Health Potion: 1,284 left, used below 50% health", new[] { new Supply(Supply.Potions, 100_000), new Supply("Arrows", 200_000) }, ((GameSession)Get("currentSession")).Combat, "ranged", inGroup: true);
            potions.style.display = DisplayStyle.Flex;
            Frames();
            var own = page.Q(className: "raid__column--own");
            LookOver($"{where}, {view.name}", own);
            LookOver($"{where}, {view.name}, others", page.Q(className: "raid__column--group"));
            var note = Of<Label>(code, "ownNote");
            LookOver($"{where}, {view.name}, note", note.parent);
            if (own.worldBound.yMax > view.worldBound.yMax + 1f) wrong.Add($"{where}: {view.name} ends below the page");
            float picture = page.Q(className: "raid-fight__scene").worldBound.height;
            if (picture < 120f) wrong.Add($"{where}, {view.name}: only {picture} left for the enemy");
            if (where == "1920x1080, 100%") Assert.AreSame(own, note.parent, "as it always was");
        }

        [Test]
        public void TheGateOfTheTowerIsSeenWhole()
        {
            Play(99, true).Fire.SawPrologue();
            root.Q("profile-screen").style.display = DisplayStyle.None;
            foreach (string where in EverySize())
            {
                Call("ShowTower");
                var view = root.Q("tower-view");
                foreach (var name in view.Query(className: "raid__column--supplies").First().Query<Label>(className: "raid-supply__name").ToList()) name.text = "Ranger of the White Stag"; // the number stands on the shelf below the picture
                foreach (string style in new[] { "ranged", "magic" }) view.Q<Button>("tower-style-" + style).text = (style == "magic" ? "Mage" : "Ranger") + "\nweak armor";
                Frames();
                foreach (var column in view.Query(className: "raid__column").ToList().Where(IsSeen)) LookOver(where, column);
            }
            AllFits();
        }

        [Test]
        public void WhatARaidCameToIsSeenWhole()
        {
            var session = Play(99, true);
            session.Fire.SawPrologue();
            root.Q("profile-screen").style.display = DisplayStyle.None;
            foreach (string where in EverySize())
            {
                Call("OpenParty");
                var view = Get("raidView");
                foreach (string other in new[] { "lobbyPage", "dungeonPage", "partyBar" }) Of<VisualElement>(view, other).style.display = DisplayStyle.None;
                var page = Of<VisualElement>(view, "resultPage");
                page.style.display = DisplayStyle.Flex;
                foreach (var (name, text) in new[] { ("resultTitle", "The Walking Mountain is beaten"), ("resultReason", "You did less than 50% of an even part, so you get a part of the reward."),
                             ("resultPay", "1,248,000 gold\n1,284,000 Knight XP\n240,000 Defence XP\nA trophy for your camp: +2% gathering and crafting XP (not Farming)\nThe map to Starfall Summit"),
                             ("resultWaits", "1 × Worldheart Chestplate waits until a slot in your bank is free."),
                             ("resultGroup", "Wanderer of the North: 12,480,000 damage\nMorwenna the Brave: 11,480,000 damage\nSoot: 9,480,000 damage\nTobin the Quick: 2,480,000 damage, gave up") })
                    Of<Label>(view, name).text = text;
                // On a computer the four stand there as figures. The list with their names is only on the phone.
                Of<Label>(view, "resultGroup").style.display = DisplayStyle.None;
                var fought = new RaidResult { Boss = RaidCatalog.Bosses[0], Won = true, Left = true };
                foreach (var (player, damage, gone) in new[] { ("Wanderer of the North", 12_480_000, false), ("Morwenna the Brave", 11_480_000, false), ("Soot", 9_480_000, false), ("Tobin the Quick", 2_480_000, true) })
                    fought.Group.Add(new RaidFighterLine { player = player, name = player, style = "melee", damage = damage, health = 400, maximum = 500, gone = gone });
                view.GetType().GetMethod("ShowResultParty", Hidden).Invoke(view, new object[] { fought });
                var loot = Of<VisualElement>(view, "resultLoot");
                loot.Clear();
                foreach (string thing in new[] { "25 × Mountain Heart Shard", "3 × Superior Health Potion", "1 × Worldheart Chestplate", "The Walking Mountain trophy" })
                {
                    var item = RaidView.Add(loot, RaidView.Box("raid-result__item"));
                    item.Add(RaidView.Picture("raid-result__icon"));
                    RaidView.Add(item, RaidView.Text("raid__copy")).text = thing;
                }
                Frames();
                LookOver(where, page.Q(className: "raid-result"), "raid-party__name");
                if (page.Q(className: "raid-result").worldBound.yMax > page.worldBound.yMax + 1f) wrong.Add($"{where}: it ends below the page");
            }
            AllFits();
        }

        [Test]
        public void TheChosenRecipeKeepsItsRoomWhileOtherWorkGoesOn()
        {
            var session = Play(99, true);
            session.Fire.SawPrologue();
            root.Q("profile-screen").style.display = DisplayStyle.None;
            var skill = database.Get("smithing");
            var recipes = skill.Actions.Where(a => a != null && a.Item != null && a.IsUnlocked(session.Skills)).OrderByDescending(a => a.Ingredients.Count).ToList();
            Call("Select", skill);
            Assert.IsTrue(session.Runner.TryStart(recipes[1]));
            foreach (string where in EverySize())
            {
                Call("SelectCraftingRecipe", recipes[0]);
                session.Runner.Tick(.1f); // the time is written anew as the work goes on
                Frames();
                VisualElement active = root.Q("crafting-active-panel"), page = root.Q<ScrollView>("skill-detail").contentViewport;
                Assert.IsTrue(IsSeen(active), where);
                LookOver(where, active);
                if (active.worldBound.yMax > page.worldBound.yMax + 1f) wrong.Add($"{where}: the running work ends below the page, {active.worldBound} in {page.worldBound}, with {root.Q("crafting-words").worldBound}");
                float words = root.Q<ScrollView>("crafting-words").contentViewport.layout.height;
                if (words < 200f) wrong.Add($"{where}: only {words} left for the words of the recipe");
            }
            AllFits();
        }

        [Test]
        public void TheLargeCardKeepsItsWordsAboveItsButtons()
        {
            var session = Play(99, true);
            session.Fire.SawPrologue();
            root.Q("profile-screen").style.display = DisplayStyle.None;
            foreach (string where in EverySize())
                foreach (string id in new[] { "woodcutting", "hunting" })
                {
                    var skill = database.Get(id);
                    Call("Select", skill);
                    session.Runner.TryStart(skill.Actions.Where(a => a != null).OrderByDescending(a => a.ChanceDrops.Count + a.Byproducts.Count).First());
                    Call("RefreshGatherCard");
                    root.Q<Button>("gather-stop-after").text = "Stop after: 4,280 of 10,000";
                    Frames();
                    var card = root.Q("gather-panel");
                    LookOver($"{where}, {id}", card);
                    if (card.worldBound.yMax > card.parent.worldBound.yMax + 1f) wrong.Add($"{where}, {id}: the card ends below the page");
                }
            AllFits();
        }

        [Test]
        public void TheGoldInTheShopAndInTheTownIsSaidWhole()
        {
            var session = TownConditionTests.Opened(Play(10, false));
            session.Fire.SawPrologue();
            root.Q("profile-screen").style.display = DisplayStyle.None;
            foreach (string where in EverySize())
            {
                Call("ShowShop");
                var bar = root.Q(className: "shop-view").Q(className: "side-view__header");
                bar.Q<Label>(className: "shop-line").text = "You can buy 12 things here. The next one costs 1,250,000 gold, and you have 12,480,350.";
                var peddler = bar.Q<Button>(className: "shop-merchant-button");
                peddler.text = "The Gloam Peddler is here · See his wares";
                peddler.style.display = DisplayStyle.Flex;
                Frames();
                // The note hangs over the lower edge of the head. It lies on nothing else and is seen whole.
                var note = bar.Q<Label>(className: "shop-line");
                LookOver(where, note);
                var beside = root.Q(className: "shop-view").Query<Button>().ToList().Where(b => IsSeen(b) && Meet(b.worldBound, note.worldBound)).Select(b => b.text).ToList();
                if (beside.Count > 0) wrong.Add($"{where}: the note lies over {string.Join(", ", beside)}");
                note.style.display = DisplayStyle.None;
                LookOver(where, bar);
                note.style.display = StyleKeyword.Null;
                Call("ShowTown");
                ((TownView)Get("town")).Select("apothecary");
                Call("RefreshTownRebuild");
                var need = root.Q("town-rebuild").Query(className: "town-need__line").ToList().First(IsSeen);
                need.Q<Label>(className: "town-need__amount").text = "400,000 / 800,000";
                Frames();
                LookOver(where, need);
            }
            AllFits();
        }
    }
}
