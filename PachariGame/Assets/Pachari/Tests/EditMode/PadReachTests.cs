using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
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
        public void EveryBuildingOfTheTown()
        {
            Begin(99);
            Call("ShowTown");
            var town = (TownView)Get("town");
            foreach (var building in TownCatalog.Buildings) Look("town, " + building.Id, () => town.Select(building.Id));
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
            var tab = typeof(MainScreenController).GetNestedType("JournalTab", Hidden);
            foreach (var each in Enum.GetValues(tab)) Look("journal, " + each, () => Call("ShowJournal", each));
            Look("the key of Pachari", () => Call("ShowPachari"));
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true; // closing it throws a picture away, see TearDown
            Call("ClosePachari");
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = false;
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

        // ---- the walk ---------------------------------------------------------------------------

        // With some of everything, not all: a bank of a thousand items takes minutes to walk through.
        private void Begin(int level)
        {
            var session = Play(level, false);
            if (level > 1)
            {
                session.GiveGold(1_000_000_000);
                int i = 0;
                foreach (var item in database.AllItems) if (i++ % 25 == 0) session.Inventory.Set(item.Id, 500);
                foreach (string item in BankItems) session.Inventory.Set(item, 500);
            }
            root.style.position = Position.Absolute;
            (root.style.width, root.style.height) = (DeckScreen.x, DeckScreen.y); // whatever the size of the window the tests run in
            root.Q("profile-screen").style.display = DisplayStyle.None; // it goes when the game manager opens a profile, which sleeps here
            pad = (PadNavigator)Get("pad");
            Call("OnPadPlatform");
        }

        private void LayOut()
        {
            var validate = root.panel.GetType().GetMethod("ValidateLayout");
            for (int i = 0; i < 3; i++) validate.Invoke(root.panel, null); // a page can still move when it hears how large it is
        }

        private void Look(string page, Action open, VisualElement only = null)
        {
            Call("CloseEverythingOpen");
            open();
            LayOut();
            pad.SetActive(true);
            pad.GoToStart();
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
        private static bool HearsClicks(VisualElement element)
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
