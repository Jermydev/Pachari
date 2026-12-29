using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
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
    /// Walks every page of the real screen, as large as on a Steam Deck, with the stick alone: from where the controller begins to
    /// everything it can get to. Whatever a mouse could click there has to be among it, and there has to be a way back.
    /// When this fails for something new: give it a class of UiFeel.ClickableClasses (or make it a Button), or, for the name of an
    /// item, use MakeItemLink. If the same thing has a button elsewhere on the page, say so in NotNeeded.
    /// </summary>
    public class PadReachTests : PageTests
    {
        private static readonly Vector2 DeckScreen = new(1516, 947); // 1280 x 800 with the larger text of a Deck
        private const float DeckScale = 1280f / 1516f;
        private static readonly Vector2[] Ways = { Vector2.down, Vector2.up, Vector2.left, Vector2.right };

        /// <summary>What hears a click but is no place for the controller, and why nothing is lost.</summary>
        private static readonly (Predicate<VisualElement> which, string why)[] NotNeeded =
        {
            (e => e.GetClasses().Any(c => c is "records-shade" or "modal" or "modal__panel"), "a click beside a window closes it: B does"),
            (e => e.name == "skill-list", "closes the menu of the phone after a skill was picked"),
            (e => e.name == "town-stage", "a click between the buildings chooses none"),
            (e => (e.name ?? "").StartsWith("camp-trophy_"), "opens what the button Trophies opens"),
            (e => (e.name ?? "").StartsWith("camp-pet"), "opens the tab Companions of the quest board"),
            (e => e is FireLitFigure, "a player at the fire: the sign with the name does the same"),
            (e => e.ClassListContains("party-seat--free"), "nobody sits there to look at"),
            (e => e.ClassListContains("quest-part__icon"), "the name of the item beside it does the same"),
            (e => e.ClassListContains("town-need__picture"), "the name of the item beside it does the same"),
            (e => e.ClassListContains("town-need__source"), "the name of the item beside it does the same"),
            (e => e.ClassListContains("content-toast"), "goes away by itself, and every one leads to a page that has its own way"),
        };

        private static readonly string[] BankItems = { "pine_logs", "bronze_sword", "minor_health_potion", "cooked_minnow" };
        private PadNavigator pad;

        // ---- the pages --------------------------------------------------------------------------

        [Test]
        public void EverySkillPage([Values(1, 99)] int level)
        {
            Begin(level);
            foreach (var skill in database.Skills) Look(skill.Id, () => Call("Select", skill));
        }

        /// <summary>The pages that grow with the new animals (NewAnimals), and every area of the hunt.</summary>
        [Test]
        public void ThePagesOfTheNewAnimals([Values(1, 99)] int level)
        {
            bool before = NewAnimals.IsOn;
            NewAnimals.IsOn = true;
            try
            {
                Begin(level);
                foreach (string id in new[] { "cooking", "alchemy", "weaving", "hunting" }) Look(id, () => Call("Select", database.Get(id)));
                foreach (string area in GatherAreas.Of("hunting")) Look("the hunt, " + area, () => { Call("Select", database.Get("hunting")); Call("OpenArea", area); });
            }
            finally { NewAnimals.IsOn = before; }
        }

        [Test]
        public void TheMainPages([Values(1, 99)] int level)
        {
            Begin(level);
            foreach (string page in new[] { "ShowCamp", "ShowTown", "ShowBank", "ShowQuests", "ShowShop", "ShowTower", "ShowMerchant" }) Look(page, () => Call(page));
            Look("the party", () => Call("OpenParty"));
            Look("the party's dungeons", () => Call("OpenParty", true, null));
            var tab = typeof(MainScreenController).GetNestedType("BoardTab", Hidden);
            foreach (var each in Enum.GetValues(tab)) Look("quest board, " + each, () => Call("OpenBoardTab", each));
            Call("ShowQuests");
            foreach (QuestJournalView view in Enum.GetValues(typeof(QuestJournalView))) Look("quests, " + view, () => Call("SetQuestView", view));
        }

        [Test]
        public void ChoosingAFight([Values(1, 99)] int level)
        {
            Begin(level);
            Call("Select", database.Get("ranged"));
            var panel = (CombatPanel)Get("combatPanel");
            if (level == 1) { Look("the classes", () => Call("ShowCombatPage")); Call("Select", database.Get("ranged")); }
            Look("the places", panel.ShowCombat);
            Look("the enemies of a place", () => panel.ShowArea(BeginnerGuide.FirstAreaId));
            Look("the dungeons", panel.ShowDungeons);
        }

        [Test]
        public void EveryBuildingOfTheTown()
        {
            Begin(99);
            Call("ShowTown");
            var town = (TownView)Get("town");
            foreach (var building in TownCatalog.Buildings) Look("town, " + building.Id, () => town.Select(building.Id));
            // With people and their quests: one after the other, and two side by side.
            TownPeopleTests.ComeTo((GameSession)Get("currentSession"), "quest.act1.bows-for-the-wall");
            foreach (string building in new[] { "blacksmith", "market", "inn" }) Look("a visit, " + building, () => { town.Select(null); town.Select(building); });
        }

        [Test]
        public void EveryTabOfTheShop()
        {
            Begin(99);
            Call("ShowShop");
            foreach (var each in ShopTabs.All(database))
                Look("shop, " + each.Key, () => { Set("shopSelectedCategory", each.Key); Call("RefreshShopView"); });
        }

        [Test]
        public void AnItemOfTheBank()
        {
            Begin(99);
            Call("ShowBank");
            foreach (string item in BankItems)
                Look("bank, " + item, () => Call("ShowBankItem", item));
        }

        [Test]
        public void EveryWindow()
        {
            Begin(99);
            Call("Select", database.Get("mining"));
            var pine = database.FindItem("pine_logs");
            Look("an item", () => Call("ShowItemInfo", pine, false));
            Look("search", () => { Call("ShowSearch"); ((TextField)Get("searchField")).value = "pine"; Call("DrawSearch"); });
            Look("music", () => Call("ShowMusic"));
            foreach (string page in new[] { "you", "skills", "titles", "monster" }) Look("records, " + page, () => Call("ShowRecords", page, null));
            Look("help", () => Call("ShowHelp", "next", false));
            Look("all help", () => Call("ShowHelpTopics"));
            Look("gear sets", () => Call("ShowGearSets"));
            Look("sold lately", () => Call("ShowSoldLately"));
            Look("spare gear", () => Call("ShowSpareGear"));
            Look("shortcuts", () => Call("ShowShortcuts"));
            Look("trophies", () => Call("ShowTrophies"));
            Look("requests", () => Call("ShowRequests", null, 10));
            Look("friends", () => Call("ShowFriends"));
            Look("the player", () => Call("ShowFriend", 0UL));
            Look("mastery", () => Call("ShowSkillMastery"));
            Look("bonuses", () => Call("ShowBonuses"));
            Look("gear for a slot", () => Call("OpenSkillEquipmentPicker", EquipmentSlot.Helmet));
            Look("contracts", () => Call("ShowContracts", false));
            Look("the rewards of contracts", () => Call("ShowContracts", true));
            Look("special attacks", () => Call("ShowSpecials", "melee", true));
            Look("a tab for an item", () => Call("ShowMoveItem", "pine_logs", new[] { "pine_logs", "bronze_sword" }));
            Look("a night at the fire", () => Call("ReadFire", ((GameSession)Get("currentSession")).Fire.All[0]));
            Call("CloseActEnding");
            Look("a legendary find", () => Call("ShowLegendary", database.AllItems.First(i => i.GearRarity == GearRarity.Legendary)));
            Call("CloseGearMoment");
            Look("a question", () => Call("AskFirst", "Really?", "It cannot be taken back.", "No", "Yes", (Action)(() => { })));
            pad.GoToStart();
            Assert.AreEqual("No", ((Button)pad.Current).text, "A pressed twice by mistake must not take anything away");
            Call("CloseLeaveQuestion");
            var session = (GameSession)Get("currentSession");
            string chest = database.Dungeons.First(d => d.ChestDrops.Count > 0 && d.Chest != null).Chest.Id;
            session.Inventory.Set(chest, 2);
            Look("a chest", () => Call("ShowChestOpening", session.Open(chest)));
            pad.GoToStart();
            Assert.AreEqual("chest-good", pad.Current.name);
            Call("CloseFightWindow");
            var fall = root.Q("death-modal");
            Look("after a fall", () => { Call("ShowFallAdvice", 0L, "melee"); fall.style.display = DisplayStyle.Flex; });
            pad.GoToStart();
            Assert.AreEqual("death-close", pad.Current.name);
            fall.style.display = DisplayStyle.None;
            var language = root.Q("language-first-run-modal");
            Look("the first choice of a language", () => language.style.display = DisplayStyle.Flex);
            pad.GoToStart();
            Assert.AreEqual("language-first-run-confirm", pad.Current.name);
            language.style.display = DisplayStyle.None;
            var tab = typeof(MainScreenController).GetNestedType("JournalTab", Hidden);
            foreach (var each in Enum.GetValues(tab)) Look("journal, " + each, () => Call("ShowJournal", each));
            Look("the key of Pachari", () => Call("ShowPachari"));
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true; // closing it throws a picture away, see TearDown
            Call("ClosePachari");
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = false;
        }

        [Test]
        public void ABeginnerTipOverTheBank([Values(690f, 805f)] float left)
        {
            Begin(99);
            var tip = (VisualElement)Get("guideBox");
            Look("a tip", () =>
            {
                Call("ShowBank");
                tip.style.display = DisplayStyle.Flex;
                (tip.style.left, tip.style.top, tip.style.width) = (left, 320f, 300f);
                tip.BringToFront();
            });
            tip.style.display = DisplayStyle.None;
        }

        [Test]
        public void EveryMenu()
        {
            Begin(99);
            Call("Select", database.Get("mining"));
            foreach (var (open, menu) in new[] { ("SetMoreMenuOpen", "headerMoreMenu"), ("SetGoalsOpen", "goalPanel"), ("SetSoundPanelOpen", "soundPanel"),
                ("SetNotificationsOpen", "notificationsPanel"), ("SetCompletionOpen", "completionPanel") })
                Look(open, () => Call(open, true), (VisualElement)Get(menu)); // part of the page lies under it until B closes it
            Look("the gear drawer", () => Call("ToggleEquipmentDrawer"));
        }

        // ---- pressing and going back ------------------------------------------------------------

        [Test]
        public void ADropOfAnEnemyOpensItsWindowAndBackLeadsToItAgain()
        {
            Begin(90);
            Open(() => { Call("Select", database.Get("melee")); ((CombatPanel)Get("combatPanel")).ShowArea(BeginnerGuide.FirstAreaId); });
            var chip = Shown("drop-chip");
            pad.Go(chip);
            Press();
            Assert.IsNotNull(Get("itemInfoWindow"));
            Assert.IsTrue(((VisualElement)Get("itemInfoWindow")).Contains(pad.Current), "the controller is in the window now");
            Back();
            Assert.IsNull(Get("itemInfoWindow"));
            Assert.AreSame(chip, pad.Current);
        }

        [Test]
        public void AnItemOfTheBankLeadsToItsButtonsAndBack()
        {
            Begin(90);
            Open(() => Call("ShowBank"));
            var slot = Shown("bank-slot");
            var part = root.Q("bank-item");
            pad.Go(slot);
            Press();
            Assert.IsTrue(part.Contains(pad.Current), "else the way there leads through the whole bank");
            pad.Move(Vector2.up); // down on the screen
            Back();
            Assert.IsTrue(pad.Current.ClassListContains("bank-slot"));
        }

        /// <summary>The stick gets to the button under "Enter the dungeon", A puts the potion in, and then it stands on the way in: the button is gone.</summary>
        [Test]
        public void ThePotionForADungeonIsPutInWithTheController()
        {
            Begin(99);
            var (dungeon, enough) = DungeonPotionTests.Hard(database, "melee", 1).Single();
            var session = DungeonPotionTests.Fighter(database, dungeon, "tiny_health_potion", ("tiny_health_potion", 5000), (enough.Id, 5000));
            session.Fire.SawPrologue();
            Call("Bind", session);
            var panel = (CombatPanel)Get("combatPanel");
            Open(() => { Call("Select", database.Get("melee")); panel.ShowDungeons(); });
            pad.Go(root.Query<Button>(className: "dungeon-tab").ToList()[database.Dungeons.Where(d => d != null).ToList().IndexOf(dungeon)]);
            Press();
            Button Slot() => root.Query<Button>("dungeon-slot").ToList().FirstOrDefault(b => pad.CanReach(b));
            for (int i = 0; i < 5000 && Slot() == null; i++) { panel.UpdateAnimation(0, .1f); LayOut(); }
            var slot = Slot();
            Assert.IsNotNull(slot, "the card offers it");
            var enter = slot.parent.Q(className: "dungeon-start");
            pad.Go(enter);
            for (int i = 0; i < 3 && pad.Current != slot; i++) pad.Move(Vector2.up); // down on the screen
            Assert.AreSame(slot, pad.Current);
            Press();
            Assert.AreEqual(enough.Id, session.Equipment.GetItemId("combat", EquipmentSlot.Potion));
            Assert.AreSame(enter, pad.Current);
        }

        [Test]
        public void AMenuTakesTheControllerInAndBackLeadsToItsButton()
        {
            Begin(90);
            Open(() => Call("Select", database.Get("mining")));
            var more = (VisualElement)Get("headerMoreButton");
            var menu = (VisualElement)Get("headerMoreMenu");
            pad.Go((VisualElement)Get("goalFold"));
            Press();
            Assert.IsTrue(((VisualElement)Get("goalPanel")).Contains(pad.Current));
            Assert.IsFalse(pad.Current.ClassListContains("help-mark"), "not on the question mark");
            Back();
            pad.Go(more);
            Press();
            Assert.IsTrue(menu.Contains(pad.Current));
            for (int i = 0; i < 20; i++) pad.Move(Vector2.up);
            Assert.IsTrue(menu.Contains(pad.Current), "the page under it is not in the way");
            pad.Go(root.Q("header-music"));
            Press();
            Assert.IsNotNull(Get("musicWindow"));
            Assert.IsTrue(((VisualElement)Get("musicWindow")).Contains(pad.Current));
            Back();
            Assert.AreSame(more, pad.Current, "the menu is closed, so back to where it was opened");
            Press();
            pad.Go(root.Q("sound-button"));
            Press();
            Assert.IsTrue(((VisualElement)Get("soundPanel")).Contains(pad.Current), "from one menu into the next");
            Back();
            Assert.AreSame(more, pad.Current);
        }

        // A picture runs what is due and lays out the page after that. When the rest of a picture took long, that was too early to go in.
        [Test] public void TheControllerGoesIntoWhatItOpenedAlsoWhenAPictureTakesLong() => Cases.Run(this);
        private void TheControllerGoesIntoWhatItOpenedAlsoWhenAPictureTakesLong([Values("settings", "rods", "an item of the bank", "the page before")] string what)
        {
            Begin(90);
            Open(() => { if (what == "an item of the bank") Call("ShowBank"); else Call("Select", database.Get("fishing")); });
            Func<VisualElement> inside;
            switch (what)
            {
                case "settings": Call("DoPadAction", PadAction.Settings); inside = () => (VisualElement)Get("soundPanel"); break;
                case "the page before": pad.Go((VisualElement)Call("SkillRowNow")); Call("DoPadAction", PadAction.PreviousPage); inside = () => (VisualElement)Call("PageNow"); break;
                default:
                    pad.Go(what == "rods" ? (VisualElement)Get("fishingRodPicker") : Shown("bank-slot"));
                    Send(NavigationSubmitEvent.GetPooled(), pad.Current);
                    inside = () => what == "rods" ? (VisualElement)Get("fishingMenu") : root.Q("bank-item");
                    break;
            }
            for (int i = 0; i < 8; i++)
            {
                Later(35);
                RunWhatIsDue();
                LayOut();
                pad.Tick(.035f);
            }
            Assert.IsTrue(inside().Contains(pad.Current), Name(pad.Current));
        }

        [Test]
        public void TheShoulderButtonsGoThroughEveryTabOfTheJournal()
        {
            Begin(90);
            ((GameSession)Get("currentSession")).Quests.TakeNext();
            var tab = typeof(MainScreenController).GetNestedType("JournalTab", Hidden);
            Open(() => Call("ShowJournal", Enum.Parse(tab, "Map")));
            foreach (string name in new[] { "journal-sets", "journal-stories", "journal-people", "journal-recipes", "journal-map" })
            {
                Call("DoPadAction", PadAction.NextTab);
                Settle();
                Assert.AreEqual(name, pad.Current.name);
                Assert.IsTrue(pad.Current.ClassListContains("records-selected"), name);
            }
        }

        [Test]
        public void TheStickGoesDownTheSettingsLineByLine()
        {
            Begin(90);
            Open(() => Call("SetSoundPanelOpen", true));
            var panel = (VisualElement)Get("soundPanel");
            Assert.Less(panel.worldBound.yMax, ((VisualElement)Get("padHints")).worldBound.yMin, "the bar with the buttons does not lie over the last line");
            pad.GoIntoMenu(panel);
            Settle();
            var seen = new HashSet<VisualElement>();
            while (seen.Add(pad.Current)) pad.Move(Vector2.up); // down on the screen
            var lines = Everything(panel).Where(e => e is Toggle or DropdownField && e.enabledInHierarchy && e.worldBound.width > 1f).ToList();
            Assert.Greater(lines.Count, 15);
            CollectionAssert.IsEmpty(lines.Where(e => !seen.Contains(e)).Select(Name));
        }

        // Also the one at the top, which stands right under the buttons of the top bar.
        [Test]
        public void FromASkillTheStickGoesOntoItsPageAndNotIntoTheTopBar()
        {
            Begin(1);
            foreach (string id in new[] { "woodcutting", "mining", "herbalism" })
            {
                Open(() => Call("Select", database.Get(id)));
                pad.Go((VisualElement)Call("SkillRowNow"));
                pad.Move(Vector2.right);
                Assert.IsTrue(root.Q("skill-detail").Contains(pad.Current), $"{id}: {Name(pad.Current)}");
            }
            pad.Go(root.Q("next-goal"));
            pad.Move(Vector2.down); // up on the screen
            Assert.IsTrue(root.Q("header").Contains(pad.Current), "the way up still leads there");
            var before = pad.Current;
            pad.Move(Vector2.right);
            Assert.IsTrue(root.Q("header").Contains(pad.Current) && pad.Current != before, "and in the bar one goes from button to button");
        }

        [Test]
        public void WhatAQuestLeadsToIsWhereTheControllerStands()
        {
            Begin(1);
            var session = (GameSession)Get("currentSession");
            Open(() => Call("ShowQuests"));
            var stone = session.Quests.Definitions.Single(q => q.Id == "quest.mining.first-vein").Parts[0];
            Call("OpenFound", NextSteps.PartGoal(session, database, stone).Value.link);
            Later(100);
            Settle();
            Assert.IsTrue(pad.Current.ClassListContains("search-found"), Name(pad.Current));
            Assert.AreEqual("Stone", pad.Current.Query<Label>().Where(l => l.text == "Stone").First()?.text, "not the sand, which is the first card");
        }

        [Test]
        public void TheFirstPressOnlyShowsThePlaceWhereOneBegins()
        {
            Begin(90);
            Open(() => Call("ShowShop"));
            var begin = root.Q("shop-tab-mining");
            begin.AddToClassList(PadNavigator.StartClass);
            var fresh = new PadNavigator(root) { IsPadMoving = () => true };
            Send(NavigationMoveEvent.GetPooled(NavigationMoveEvent.Direction.Down), root);
            Assert.AreSame(begin, fresh.Current);
        }

        [Test]
        public void AMessageThatComesAndGoesDoesNotPushTheControllerAway([Values("content-toast", "records-panel")] string kind)
        {
            Begin(90);
            Open(() => Call("ShowShop"));
            pad.Go(root.Q("shop-tab-mining"));
            var over = new VisualElement();
            over.AddToClassList(kind);
            over.style.position = Position.Absolute;
            (over.style.left, over.style.top, over.style.width, over.style.height) = (0f, 0f, DeckScreen.x, DeckScreen.y);
            root.Add(over);
            LayOut();
            Assert.AreEqual(kind == "content-toast", pad.CanReach(pad.Current));
        }

        [Test]
        public void ALongStoryIsReadWithTheStick()
        {
            Begin(90);
            Open(() => Call("ReadFire", ((GameSession)Get("currentSession")).Fire.All[7]));
            var text = root.Q("act-ending").Q<ScrollView>();
            Assert.AreEqual(0f, text.scrollOffset.y);
            Assert.IsTrue(pad.Move(Vector2.up), "down on the screen");
            Assert.Greater(text.scrollOffset.y, 100f);
            for (int i = 0; i < 20 && pad.Move(Vector2.up); i++) { }
            Assert.IsFalse(pad.Move(Vector2.up), "the end");
            Assert.IsTrue(pad.Move(Vector2.down));
            Call("CloseActEnding");
        }

        [Test] public void APersonHasALargePictureAndTheWholeTextInItsOrder() => Cases.Run(this);
        private void APersonHasALargePictureAndTheWholeTextInItsOrder([Values("wren", "ashe", "hild", "you", "kester")] string id)
        {
            Begin(1);
            var session = (GameSession)Get("currentSession");
            TownPeopleTests.ComeTo(session, null);
            foreach (var each in session.People.Met) session.People.Read(each); // or it opens at somebody new
            Set("personShown", id);
            Open(() => Call("ShowJournal", JournalTab("People")));
            LayOut();
            var page = root.Q<ScrollView>("person-page");
            var person = session.People.Met.Single(p => p.Id == id);
            var pictures = page.Query(className: "person__picture").ToList();
            Assert.AreEqual(person.Portrait == PeoplePages.NoPortrait ? 0 : person.Portraits.Count, pictures.Count);
            foreach (var picture in pictures)
            {
                Assert.AreEqual(280f, picture.layout.width, 1f);
                Assert.AreEqual(280f, picture.layout.height, 1f);
                Assert.LessOrEqual(picture.worldBound.xMax, page.contentViewport.worldBound.xMax, "not cut off");
            }
            var texts = page.Query<Label>(className: "stories__text").ToList();
            CollectionAssert.AreEqual(person.Texts.SelectMany(t => BookText.Paragraphs(t)).Select(t => t.Contains('*') ? BookText.Marked(t) : t), texts.Select(l => l.text), "every paragraph once, in its order");
            var bottom = pictures.Count == 1 ? pictures[0].worldBound.yMax : 0f;
            if (pictures.Count == 1)
            {
                Assert.IsNotEmpty(page.Q(className: "person__beside").Query<Label>(className: "stories__text").ToList(), "the text begins beside the picture");
                Assert.LessOrEqual(page.Q(className: "person__beside").Query<Label>(className: "stories__text").Last().worldBound.yMax, bottom + 14f);
            }
            page.scrollOffset = new Vector2(0f, 99999f);
            LayOut();
            Assert.LessOrEqual(texts[^1].worldBound.yMax, page.contentViewport.worldBound.yMax + 2f, "it scrolls to the end");
            Call("CloseEverythingOpen");
        }

        private object JournalTab(string name) => Enum.Parse(Get("journalTab").GetType(), name);

        [Test]
        public void TheFlintIsStruckWithAController()
        {
            Begin(1);
            var stone = new Func<FlintStone>(() => (FlintStone)Get("flint"));
            LayOut();
            Open(() => { Call("ShowQuests"); Call("ShowBeginning"); });
            Assert.IsNotNull(stone());
            Assert.AreEqual("act-ending-close", pad.Current?.name);
            var texts = root.Q<ScrollView>("act-ending-texts");
            var close = root.Q<Button>("act-ending-close");
            Call("PressActButton");
            Arrive(texts);
            Assert.IsNotNull(stone(), "it goes down to the flint, not past it");
            Assert.Greater(texts.scrollOffset.y, 50f);
            Call("LookAtFlint", texts, close);
            LayOut();
            Assert.AreEqual(Visibility.Hidden, close.resolvedStyle.visibility);
            Assert.IsTrue(pad.CanReach(stone()));
            Settle();
            Assert.AreEqual("flint", pad.Current?.name, "the place moves to the flint by itself");
            Press();
            Assert.AreEqual(1, stone().Struck, "A strikes it");
            for (int i = 0; i < 40; i++) Call("LookAtFlint", texts, close);
            LayOut();
            Assert.AreEqual(Visibility.Visible, close.resolvedStyle.visibility, "whoever does not strike reads on");
            Call("PressActButton");
            Assert.IsNull(stone());
            Call("CloseActEnding");
        }

        // The text moves softly; this waits until it stands.
        private void Arrive(ScrollView texts)
        {
            float before;
            int still = 0;
            for (int i = 0; i < 60 && still < 3; i++)
            {
                before = texts.scrollOffset.y;
                Settle();
                still = Mathf.Abs(texts.scrollOffset.y - before) < .5f ? still + 1 : 0;
            }
        }

        [Test]
        public void TheButtonOfALongPageGoesDownPageByPageBeforeItCloses([Values(false, true)] bool withTheSpaceBar)
        {
            Begin(90);
            var fire = ((GameSession)Get("currentSession")).Fire;
            var page = fire.All.Where(p => StoryFlints.Before(p.Title, p.Text) == null && fire.Following(p) == null).OrderByDescending(p => p.Text.Length).First();
            Open(() => Call("ReadFire", page));
            Settle();
            var texts = root.Q<ScrollView>("act-ending-texts");
            var close = root.Q<Button>("act-ending-close");
            float window = texts.contentViewport.layout.height, most = texts.contentContainer.layout.height - window;
            Assert.Greater(most, window * .2f, "a page that is longer than the window");
            string last = page.IsNight ? "Back to the fire" : "Close";
            void Turn()
            {
                if (!withTheSpaceBar) { Call("PressActButton"); return; }
                void Key(EventBase e) { using (e) { e.target = close; close.SendEvent(e); } }
                Key(KeyDownEvent.GetPooled((char)0, KeyCode.Space, EventModifiers.None));
                Key(KeyDownEvent.GetPooled((char)0, KeyCode.Space, EventModifiers.None)); // it repeats while it is held
                Key(KeyUpEvent.GetPooled((char)0, KeyCode.Space, EventModifiers.None));
            }
            int turns = 0;
            for (; texts.scrollOffset.y < most - 12f; turns++)
            {
                Assert.Less(turns, 20);
                Assert.AreEqual("Read on", close.text, "there is more below");
                float before = texts.scrollOffset.y;
                Turn();
                Arrive(texts);
                Assert.IsNotNull(root.Q("act-ending"), "never closed before the end of the text");
                Assert.Greater(texts.scrollOffset.y, before);
                Assert.Less(texts.scrollOffset.y - before, window, "and no line is passed over");
            }
            Assert.Greater(turns, 0);
            Assert.AreEqual(last, close.text);
            Turn();
            Assert.IsNull(root.Q("act-ending"));
            Assert.IsTrue(fire.WasSeen(page));
        }

        [Test]
        public void ThePrologueIsTurnedAndSkippedWithAController()
        {
            Begin(1, prologue: true);
            LayOut();
            Open(() => { if (root.Q("act-ending") == null) Call("ShowPrologue"); });
            Assert.AreEqual("act-ending-close", pad.Current?.name);
            Assert.IsTrue(pad.CanReach(root.Q("prologue-skip")));
            Assert.IsTrue(pad.Move(Vector2.up), "down on the screen");
            Assert.AreEqual("prologue-skip", pad.Current.name);
            Call("SkipPrologue");
        }

        [Test]
        public void TheBoxOfAnItemClosesWithItsCard()
        {
            Begin(90);
            Open(() => Call("ShowShop"));
            var box = (VisualElement)Get("equipmentTooltip");
            pad.Go(Shown("shop-card__top"));
            Assert.AreEqual(DisplayStyle.Flex, box.style.display.value);
            pad.Go(root.Q("shop-tab-mining"));
            Assert.AreEqual(DisplayStyle.None, box.style.display.value);
            var card = Shown("shop-card__top");
            pad.Go(card);
            Assert.AreEqual(DisplayStyle.Flex, box.style.display.value);
            Set("shopSelectedCategory", "mining"); // another tab: this card is gone without having been left
            Call("RefreshShopView");
            Assert.IsNull(card.panel);
            Call("TickPad", 0f);
            Assert.AreEqual(DisplayStyle.None, box.style.display.value);
        }

        [Test]
        public void TheRightClickIsOnlySpokenOfWhenThereIsOne()
        {
            Begin(90);
            Open(() => Call("ShowBank"));
            var line = (VisualElement)Get("tooltipMore");
            pad.Go(Shown("bank-slot"));
            Assert.AreEqual(DisplayStyle.None, line.style.display.value);
            pad.SetActive(false); // the mouse moved
            Assert.AreEqual(DisplayStyle.Flex, line.style.display.value);
        }

        private bool BarSaysDrink => ((VisualElement)Get("padHints")).Query<Label>().ToList().Any(l => l.text == "Drink");

        [Test]
        public void ThePotionHasAButtonAsLongAsAFightRuns()
        {
            Begin(90);
            var session = (GameSession)Get("currentSession");
            Open(() => Call("ShowBank")); // on any page, as with the key
            var combat = session.Combat;
            var potion = database.FindItem(session.Equipment.GetItemId("combat", EquipmentSlot.Potion));
            session.Inventory.Set(potion.Id, 10);
            long Left() => session.Inventory.Count(potion.Id);
            void Hurt() => typeof(CombatManager).GetField("playerHealth", Hidden).SetValue(combat, combat.PlayerMaximumHealth / 2);

            Call("TickPad", 0f);
            Assert.IsFalse(BarSaysDrink, "no fight");
            Hurt();
            Call("DoPadAction", PadAction.Drink);
            Assert.AreEqual(10, Left(), "the stick pressed in by accident");

            var area = database.CombatAreas[0];
            Assert.IsTrue(combat.StartAreaCombat(area, area.Enemies[0], "melee"));
            Call("TickPad", 0f);
            Assert.IsTrue(BarSaysDrink);
            typeof(CombatManager).GetField("playerHealth", Hidden).SetValue(combat, combat.PlayerMaximumHealth);
            Call("DoPadAction", PadAction.Drink);
            Assert.AreEqual(10, Left(), "a full player wastes nothing");
            Hurt();
            Call("DoPadAction", PadAction.Drink);
            Assert.AreEqual(9, Left());
            Hurt();
            Call("DoPadAction", PadAction.Drink);
            Assert.AreEqual(9, Left(), "the same wait between two potions");

            session.Inventory.Set(potion.Id, 0);
            foreach (var other in database.AllItems.Where(i => i.HealingAmount > 0)) session.Inventory.Set(other.Id, 0);
            Call("TickPad", 0f);
            Assert.IsFalse(BarSaysDrink, "nothing left to drink");
        }

        [Test]
        public void TheNameSignsAtTheFireComeToRest()
        {
            Begin(90);
            Open(() => Call("ShowCamp"));
            var camp = (CampView)Get("camp");
            var names = new[] { "Tour", "Mira", "Tom", "Juniper" };
            camp.SetMembers(names.Select((name, seat) => new Pachari.Camp.CampMember(name, seat == 0, seat)).ToList());
            LayOut();
            var signs = root.Query(className: "camp-tag").ToList().Where(s => s.layout.width > 1f).ToList();
            Assert.AreEqual(4, signs.Count);
            // A sign beside a panel was pushed to and fro for ever: at each place its width was rounded another way.
            var moves = new Dictionary<VisualElement, int>();
            foreach (var sign in signs) sign.RegisterCallback<GeometryChangedEvent>(_ => moves[sign] = moves.GetValueOrDefault(sign) + 1);
            for (float right = 200f; right < 420f; right += .7f)
            {
                moves.Clear();
                camp.KeepClear(300f + right / 3f, right);
                LayOut();
                Assert.That(moves.Values, Is.All.LessThanOrEqualTo(3), $"with {right} to keep clear on the right");
            }
        }

        private void Open(Action page)
        {
            page();
            LayOut();
            pad.IsPadMoving = () => true;
            pad.SetActive(true);
            pad.GoToStart();
            Later(300); // the first press only shows the place
        }

        private VisualElement Shown(string className) => root.Query(className: className).ToList().First(e => e.enabledInHierarchy && pad.CanReach(e));

        private void Press()
        {
            // A press right after something opened by itself only shows the place, and on a busy PC what a press opened counts as that too.
            var tooSoon = typeof(PadNavigator).GetProperty("IsTooSoon", Hidden);
            while ((bool)tooSoon.GetValue(pad)) Later(20);
            Send(NavigationSubmitEvent.GetPooled(), pad.Current);
            Settle();
        }

        private void Back()
        {
            Call("DoPadAction", PadAction.Back);
            Settle();
        }

        private static void Send(EventBase evt, VisualElement to)
        {
            using (evt)
            {
                evt.target = to;
                to.SendEvent(evt);
            }
        }

        // What waits for the next pictures (the controller goes into a window once that has been laid out), without a running game.
        private void Settle()
        {
            for (int i = 0; i < 4; i++) // into a menu it takes twice two steps (PadNavigator.OnceLaidOut)
            {
                LayOut();
                Later(35);
                RunWhatIsDue();
            }
            LayOut();
            pad.Tick(1f);
        }

        private void RunWhatIsDue() => root.panel.GetType().GetMethod("TickSchedulingUpdaters", Any).Invoke(root.panel, null);

        // ---- with friends: the three made-up players of development builds -----------------------------

        private RaidSync raidLink;
        private VersionSync version;
        private TradeSync trade, friend;

        [TearDown]
        public void SendTheFriendsAway()
        {
            if (!TestParty.IsOn) return;
            Set("tradeLink", null);
            TestParty.Empty();
            foreach (var link in new IDisposable[] { raidLink, version, trade, friend }) link?.Dispose();
            (raidLink, version, trade, friend) = (null, null, null, null);
            OnlineServices.Register(new OfflineLobby());
        }

        private GameSession Together()
        {
            TestParty.Empty(); // the last Play Mode may have left one behind
            Begin(90);
            var session = (GameSession)Get("currentSession");
            session.Raids.SaveNow = () => true;
            TestParty.Fill(session, database);
            raidLink = new RaidSync(OnlineServices.Lobby);
            version = new VersionSync(OnlineServices.Lobby);
            session.Raids.WhyClosed = () => version.Problem;
            raidLink.SetRaids(session.Raids);
            Pass(5);
            return session;
        }

        private void Pass(double seconds, Func<bool> until = null)
        {
            var session = (GameSession)Get("currentSession");
            for (double t = 0; t < seconds && until?.Invoke() != true; t += .1)
            {
                session.Raids.Tick(.1f);
                raidLink.Tick(.1f);
                version.Tick(.1f);
                trade?.Tick(.1f);
                friend?.Tick(.1f);
                TestParty.Tick(session, .1f);
            }
        }

        [Test]
        public void AFriendWhoWantsToTrade()
        {
            var session = Together();
            var names = ((System.Collections.IList)typeof(TestParty).GetField("lobbies", Hidden).GetValue(null)).Cast<ILobbyService>().ToList();
            trade = new TradeSync(OnlineServices.Lobby);
            trade.SetSession(session, database);
            friend = new TradeSync(names[1]);
            var brewer = TestParty.MakePlayer("Brewer", 90, database);
            brewer.GiveGold(1_000_000);
            friend.SetSession(brewer, database);
            Set("tradeLink", trade);
            Pass(5);
            Open(() => Call("ShowBank"));
            var slot = Shown("bank-slot");
            pad.Go(slot);

            void Ask()
            {
                Assert.IsTrue(friend.Ask(1));
                Pass(5, () => trade.Stage == TradeStage.Asked);
                Call("RefreshTradeCall");
                LayOut();
                pad.Tick(1f);
            }
            Ask();
            var call = root.Q("trade-call");
            Assert.AreSame(slot, pad.Current, "the call takes no press that was on its way");
            Look("a call for a trade", null, call, keep: true);
            pad.Go(slot);
            Back();
            Assert.AreEqual("trade-call-open", pad.Current.name, "back leads to the call from anywhere on the page");
            Back();
            Pass(5, () => friend.Stage == TradeStage.None);
            Call("RefreshTradeCall");
            Settle();
            Assert.AreEqual(TradeStage.None, friend.Stage, "and there it means not now");
            Assert.IsTrue(pad.Current.ClassListContains("bank-slot"));

            Pass(90); // the same friend may not ask again at once
            session.Skills.SetXp("alchemy", 0); // cannot brew what the friend will give: then there is the least gold to pay
            Ask();
            Back();
            Press();
            Pass(5, () => trade.Stage == TradeStage.Open && friend.Stage == TradeStage.Open);
            Assert.AreEqual(TradeStage.Open, trade.Stage);
            string potion = brewer.Equipment.GetItemId("combat", EquipmentSlot.Potion);
            Assert.IsTrue(friend.SetItem(potion, 5));
            Assert.IsTrue(trade.SetItem("pine_logs", 10));
            Pass(5, () => trade.Theirs.Items.Count > 0);
            Call("RefreshCampTrade");
            Assert.Greater(trade.MissingGold, 0);
            Look("a trade", null, (VisualElement)Get("tradeWindow"), keep: true);
            pad.Go((VisualElement)Get("tradeLeast"));
            Press();
            Pass(2);
            Call("RefreshCampTrade");
            Settle();
            Assert.AreEqual(0, trade.MissingGold);
            Assert.AreSame(Get("tradeGoldField"), pad.Current, "the button Pay is gone: on to the gold beside it");
            pad.Go(Shown("camp-trade__small"));
            Back();
            Assert.AreSame(Get("tradeCancel"), pad.Current, "back shows the way out and does not take it");
            Assert.AreEqual(TradeStage.Open, trade.Stage);
        }

        [Test]
        public void ARaidAndADungeonWithFriends()
        {
            var session = Together();
            var raids = session.Raids;
            Look("the party with friends", () => Call("OpenParty", false, null));
            Look("dungeons with friends", () => Call("OpenParty", true, null));
            var view = (RaidView)Get("raidView");
            foreach (string tab in new[] { "party-tab-raids", "party-tab-dungeons" }) // the shoulder buttons go from one to the other
            {
                Call("DoPadAction", PadAction.NextTab);
                Settle();
                Assert.AreEqual(tab, pad.Current.name);
                Assert.IsTrue(pad.Current.ClassListContains("party-tab--on"));
            }

            void Fight(string what)
            {
                Pass(5, () => raids.FightElapsed > 0);
                view.Refresh();
                Look(what, null, view.Element, keep: true);
                Call("TickPad", 0f);
                Assert.IsTrue(BarSaysDrink, what);
                pad.GoToStart();
                Assert.AreEqual("special-slot-1", pad.Current.name, "it begins where a press by mistake does no harm, not on Give up");
                raids.LeaveFight();
                Pass(3600, () => raids.Result != null);
                view.Refresh();
                Look(what + " is over", null, view.Element, keep: true);
                pad.GoToStart();
                Assert.AreEqual("raid-result-close", pad.Current.name);
                raids.CloseResult();
                Pass(5);
            }
            Assert.IsTrue(raids.SetReady(true), raids.WhyNotReady(raids.Chosen));
            Pass(90, () => raids.Board.ready.Count == 4 && raids.WhyNotStart() == "");
            Assert.IsTrue(raids.StartRaid(), raids.WhyNotStart());
            Fight("a raid");
            Assert.IsTrue(raids.SetReadyForDungeon(true), raids.WhyNotDungeon(raids.ChosenDungeon));
            Pass(90, () => raids.Board.dungeon.ready.Count == 4 && raids.WhyNotStartDungeon() == "");
            Assert.IsTrue(raids.StartDungeon(), raids.WhyNotStartDungeon());
            Fight("a dungeon together");
        }

        // ---- the walk ---------------------------------------------------------------------------

        // With some of everything, not all: a bank of a thousand items takes minutes to walk through.
        private void Begin(int level, bool prologue = false)
        {
            var session = Play(level, false);
            if (!prologue) session.Fire.SawPrologue(); // it opens by itself in a new game
            if (level > 1)
            {
                session.GiveGold(1_000_000_000);
                int i = 0;
                foreach (var item in database.AllItems) if (i++ % 25 == 0) session.Inventory.Set(item.Id, 500);
                foreach (string item in BankItems) session.Inventory.Set(item, 500);
            }
            // A Deck, whatever the size of the window the tests run in. The scale counts too: places are rounded to whole pixels.
            typeof(VisualElement).GetMethod("SetSize", Any).Invoke(root.panel.visualTree, new object[] { DeckScreen });
            root.panel.GetType().GetProperty("scale", Any).SetValue(root.panel, DeckScale);
            root.Q("profile-screen").style.display = DisplayStyle.None; // it goes when the game manager opens a profile, which sleeps here
            ((UiFeel)Get("feel")).Moving = false; // menus close at once instead of fading out
            pad = (PadNavigator)Get("pad");
            pad.Clock = () => (float)PageTime;
            Call("OnPadPlatform");
        }

        private void LayOut()
        {
            var validate = root.panel.GetType().GetMethod("ValidateLayout");
            for (int i = 0; i < 3; i++) validate.Invoke(root.panel, null); // a page can still move when it hears how large it is
        }

        private void Look(string page, Action open, VisualElement only = null, bool keep = false)
        {
            if (!keep) Call("CloseEverythingOpen");
            open?.Invoke();
            LayOut();
            pad.SetActive(true);
            pad.GoToStart();
            if (only != null && !keep) { pad.GoIntoMenu(only); Settle(); }
            Assert.IsNotNull(pad.Current, $"{page}: the controller finds no place to begin");
            var start = pad.Current;
            var ways = new Dictionary<VisualElement, List<VisualElement>> { [start] = new() };
            Walk(ways);
            // Lists stand differently the second time round, so what was missed gets another chance.
            if (Missed(ways, start, only).Any()) Walk(ways);
            var wrong = Missed(ways, start, only).ToList();
            if (wrong.Count > 0) Assert.Fail($"{page} (from {Name(start)}, {ways.Count} places):\n{string.Join("\n", wrong)}");
        }

        private IEnumerable<string> Missed(Dictionary<VisualElement, List<VisualElement>> ways, VisualElement start, VisualElement only)
        {
            var back = new HashSet<VisualElement> { start };
            while (ways.Any(w => !back.Contains(w.Key) && w.Value.Any(back.Contains)))
                foreach (var way in ways) if (way.Value.Any(back.Contains)) back.Add(way.Key);
            foreach (var trap in ways.Keys.Where(e => !back.Contains(e))) yield return "no way back from " + Name(trap);
            foreach (var element in Everything(only ?? root))
            {
                if (element == root || ways.ContainsKey(element) || !IsClicked(element) || NotNeeded.Any(n => n.which(element)) || !pad.CanReach(element)) continue;
                yield return (PadNavigator.IsSpot(element) ? "no way to " : "not known to the controller: ") + Name(element);
            }
        }

        // Each place and where the four directions lead from it.
        private void Walk(Dictionary<VisualElement, List<VisualElement>> ways)
        {
            var todo = new Queue<VisualElement>(ways.Keys.Reverse());
            while (todo.Count > 0)
            {
                var at = todo.Dequeue();
                foreach (var way in Ways)
                {
                    if (way.x != 0f && at is Slider or SliderInt) continue; // moves the slider
                    pad.Go(at);
                    if (!pad.Move(way) || pad.Current == null || pad.Current == at) continue;
                    ways[at].Add(pad.Current);
                    if (ways.TryAdd(pad.Current, new())) todo.Enqueue(pad.Current);
                }
            }
        }

        private static IEnumerable<VisualElement> Everything(VisualElement element)
        {
            for (int i = 0; i < element.hierarchy.childCount; i++)
            {
                var child = element.hierarchy[i];
                if (child is Scroller || !child.enabledSelf || child.resolvedStyle.display == DisplayStyle.None || child.resolvedStyle.visibility == Visibility.Hidden) continue;
                yield return child;
                if (child is not (TextField or Toggle or Slider or SliderInt or DropdownField)) foreach (var inside in Everything(child)) yield return inside;
            }
        }

        private static bool IsClicked(VisualElement element) => element.worldBound.width > 1f && (element is Button || PadNavigator.IsSpot(element) || HearsClicks(element));

        private const BindingFlags Any = Hidden | BindingFlags.Public;
        private static readonly PropertyInfo EventType = typeof(VisualElement).Assembly.GetType("UnityEngine.UIElements.EventCallbackInternal").GetProperty("eventType", Any);

        /// <summary>Whether a click on exactly this is listened to. UI Toolkit has no question for it, so this looks into its list.</summary>
        internal static bool HearsClicks(VisualElement element)
        {
            var all = typeof(CallbackEventHandler).GetField("m_CallbackRegistry", Any).GetValue(element);
            foreach (string phase in new[] { "m_TrickleDownCallbacks", "m_BubbleUpCallbacks" })
            {
                var list = In(In(all, phase), "m_Callbacks");
                if (list == null) continue;
                var entries = (Array)In(list, "m_Array");
                for (int i = 0; i < (int)In(list, "m_Count"); i++) if ((Type)EventType.GetValue(entries.GetValue(i)) == typeof(ClickEvent)) return true;
            }
            return false;
        }

        private static object In(object owner, string field) => owner?.GetType().GetField(field, Any).GetValue(owner);

        [Test]
        public void AClickThatNobodyToldTheControllerAboutIsNoticed()
        {
            var element = new VisualElement();
            Assert.IsFalse(HearsClicks(element));
            element.RegisterCallback<PointerEnterEvent>(_ => { });
            Assert.IsFalse(HearsClicks(element));
            element.RegisterCallback<ClickEvent>(_ => { });
            Assert.IsTrue(HearsClicks(element));
            Assert.IsFalse(PadNavigator.IsSpot(element));
        }

        private static string Name(VisualElement element)
        {
            string text = string.Join(" ", element.Query<TextElement>().ToList().Select(t => t.text).Where(t => !string.IsNullOrWhiteSpace(t)).Take(3)).Replace("\n", " ");
            return $"{(string.IsNullOrEmpty(element.name) ? "." + string.Join(".", element.GetClasses().Where(c => !c.StartsWith("unity-"))) : "#" + element.name)} \"{text}\" at {element.worldBound}";
        }
    }
}
