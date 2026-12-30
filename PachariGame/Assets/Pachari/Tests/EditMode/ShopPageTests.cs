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
    /// <summary>The shop on the real screen: four groups, calm cards, rows that open. Nothing it sells may be out of reach, and every price is as before.</summary>
    public class ShopPageTests : PageTests
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private readonly Dictionary<string, int> rowsBefore = new();
        private GameSession session;

        [SetUp]
        public void AsOnANewComputer()
        {
            rowsBefore.Clear();
            foreach (string key in Keys().Where(PlayerPrefs.HasKey)) { rowsBefore[key] = PlayerPrefs.GetInt(key); PlayerPrefs.DeleteKey(key); }
        }

        [TearDown]
        public void PutTheRowsBack()
        {
            foreach (string key in Keys())
                if (rowsBefore.TryGetValue(key, out int open)) PlayerPrefs.SetInt(key, open); else PlayerPrefs.DeleteKey(key);
        }

        private IEnumerable<string> Keys() => ShopTabs.All(database).SelectMany(t => new[] { t.Key + ".upgrades", t.Key + ".space" }).Select(k => MainScreenController.ShopRowKey + k).Append("pachari.settings.show-everything");

        private void Begin(int level, long gold)
        {
            session = Play(level, false);
            if (gold > 0) session.GiveGold(gold);
            root.Q("profile-screen").style.display = DisplayStyle.None;
            Call("ShowShop");
        }

        private VisualElement List => root.Q("shop-list");
        private static void Press(Button button)
        {
            Assert.IsNotNull(button);
            using var press = NavigationSubmitEvent.GetPooled();
            press.target = button;
            button.SendEvent(press);
        }

        private void OpenTab(string key)
        {
            Press(root.Q<Button>("shop-group-" + ShopGroups.Of(ShopTabs.Find(database, key)).ToString().ToLowerInvariant()));
            Press(root.Q<Button>("shop-tab-" + key));
        }

        private void OpenRows()
        {
            foreach (var row in List.Query<Button>(className: "shop-fold__head").ToList())
                if (!row.parent.ClassListContains("shop-fold--open")) Press(row);
        }

        private bool Says(string text) => List.Query<Label>().Where(l => l.text == text).ToList().Count > 0;

        [Test]
        public void EverythingTheShopSellsIsReachedByItsTabs([Values(0, 1_000_000_000)] int gold)
        {
            Begin(99, gold);
            var offers = new HashSet<string>(ShopCatalog.GetOffers(database).Select(o => o.Item.Id));
            var upgrades = new HashSet<string>(ToolUpgrades.All(database).Select(u => u.Id));
            foreach (var tab in ShopTabs.All(database))
            {
                OpenTab(tab.Key);
                OpenRows();
                foreach (var offer in tab.Offers) if (Says(offer.Item.DisplayName)) offers.Remove(offer.Item.Id);
                foreach (var upgrade in tab.Upgrades) if (Says(upgrade.DisplayName)) upgrades.Remove(upgrade.Id);
            }
            Assert.IsEmpty(offers);
            Assert.IsEmpty(upgrades);
            Assert.IsTrue(Wardrobe.Items.All(l => Says(l.Name)), "the outfits are the last tab");
            Assert.IsNotNull(root.Q<Button>("shop-sold-lately"));
        }

        [Test]
        public void WithoutGoldThereIsNoButtonToBuyAndTheHeadSaysWhatTheCheapestCosts()
        {
            Begin(1, 0);
            foreach (var tab in ShopTabs.All(database).Where(t => t.Kind != ShopTabKind.Outfits))
            {
                OpenTab(tab.Key);
                OpenRows();
                Assert.IsEmpty(List.Query<Button>().Where(b => b.text.StartsWith("Buy")).ToList().Select(b => b.text), tab.Key);
                Assert.IsNull(root.Q("shop-set"), tab.Key);
            }
            OpenTab("woodcutting");
            Assert.IsTrue(Says("1,000 gold"));
            Assert.AreEqual("You have 0 gold. The cheapest thing here costs 1,000 gold.", root.Q<Label>("shop-line").text);
            Assert.AreEqual(0, root.Query(className: "shop-dot").ToList().Count);
        }

        [Test]
        public void ShowEverythingOpensAllGroupsOfTheOpenShopAtOnce()
        {
            Begin(20, 1_000_000);
            OpenTab("woodcutting");
            Assert.IsNull(root.Q("shop-tab-smithing"));
            Assert.IsNotNull(root.Q("shop-group-crafting"));
            root.Q<Toggle>("settings-show-everything").value = true;
            foreach (var tab in ShopTabs.All(database)) Assert.IsNotNull(root.Q("shop-tab-" + tab.Key), tab.Key);
            Assert.IsNull(root.Q("shop-group-crafting"), "no groups to click");
            Assert.IsTrue(List.Query<Button>(className: "shop-fold__head").ToList().All(row => row.parent.ClassListContains("shop-fold--open")));
            root.Q<Toggle>("settings-show-everything").value = false;
            Assert.IsNull(root.Q("shop-tab-smithing"));
            Assert.IsNotNull(root.Q("shop-group-crafting"));
        }

        [Test]
        public void ACardBuysForItsPriceAndThenSaysOwned()
        {
            Begin(20, 1_000_000);
            OpenTab("woodcutting");
            var offer = ShopTabs.Find(database, "woodcutting").Gear[0];
            long price = session.ShopPrice(offer.GoldCost), before = session.Gold;
            VisualElement Card() => List.Query(className: "shop-card").Where(c => c.Q<Label>(className: "shop-card__name").text == offer.Item.DisplayName).First();
            Assert.AreEqual($"Buy for {price:N0} gold", Card().Q<Button>().text);
            Press(Card().Q<Button>());
            Assert.AreEqual(1, session.Inventory.Count(offer.Item.Id));
            Assert.AreEqual(before - price, session.Gold);
            Assert.IsNull(Card().Q<Button>());
            Assert.AreEqual("Owned", Card().Q<Label>(className: "shop-price").text);
            StringAssert.Contains(offer.Item.DisplayName, root.Q<Label>("shop-status").text);
        }

        [Test]
        public void SeveralPotionsAreBoughtAtOnceAndOnlyWhatCanBePaidHasAButton()
        {
            Begin(20, 0);
            var offer = ShopTabs.Find(database, ShopTabs.PotionsKey).Potions[0];
            long price = session.ShopPrice(offer.GoldCost);
            session.GiveGold(price * 10);
            OpenTab(ShopTabs.PotionsKey);
            VisualElement Card() => List.Query(className: "shop-card").Where(c => c.Q<Label>(className: "shop-card__name").text == offer.Item.DisplayName).First();
            var buttons = Card().Query<Button>().ToList();
            Assert.AreEqual(2, buttons.Count, "1 and 10 packs");
            long before = session.Inventory.Count(offer.Item.Id); // everybody begins with a few
            Press(buttons[1]);
            Assert.AreEqual(0, session.Gold);
            Assert.AreEqual(10 * offer.UnitsPerPurchase, session.Inventory.Count(offer.Item.Id) - before);
            Assert.AreEqual(0, Card().Query<Button>().ToList().Count);
        }

        [Test]
        public void TheRowsOfUpgradesAndBankSpaceRememberWhatThePlayerChose()
        {
            Begin(1, 0);
            OpenTab("woodcutting");
            bool IsOpen(string kind) => root.Q("shop-row-" + kind).parent.ClassListContains("shop-fold--open");
            Assert.IsFalse(IsOpen("upgrades"));
            Assert.IsFalse(IsOpen("space"));
            StringAssert.Contains("requires Woodcutting level", root.Q("shop-row-space").Q<Label>(className: "shop-fold__note").text);
            Press(root.Q<Button>("shop-row-space"));
            Assert.IsTrue(IsOpen("space"));
            Call("ShowShop");
            Assert.IsTrue(IsOpen("space"), "on the next visit too");

            Begin(20, 1_000_000);
            OpenTab("mining");
            Assert.IsTrue(IsOpen("space"), "something in it can be bought");
            StringAssert.Contains("you can buy", root.Q("shop-row-space").Q<Label>(className: "shop-fold__note").text);
            Press(root.Q<Button>("shop-row-space"));
            Call("ShowShop");
            Assert.IsFalse(IsOpen("space"), "folded by hand");
        }

        /// <summary>A link to one tab leaves the news of the others alone, also that of the tab the shop would have opened on.</summary>
        [Test]
        public void ALinkIntoTheShopMarksOnlyItsOwnTabAsLookedAt()
        {
            session = Play(20, false);
            root.Q("profile-screen").style.display = DisplayStyle.None;
            session.GiveGold(1_000_000);
            Call("Select", database.Get("woodcutting"));
            var offer = ShopTabs.Find(database, "mining").Gear[0];
            Call("OpenShopAt", new SearchEntry { Group = SearchGroup.Shop, Id = offer.Item.Id, Name = offer.Item.DisplayName, Extra = "mining" });
            Assert.IsNull(root.Q("shop-tab-mining").Q(className: "shop-dot"), "this one is open");
            Assert.IsNotNull(root.Q("shop-tab-woodcutting").Q(className: "shop-dot"), "nobody saw this one");
        }

        [Test]
        public void ADotLeadsToWhatCanBeBoughtUntilItWasLookedAt()
        {
            Begin(20, 0);
            OpenTab("woodcutting");
            session.GiveGold(1_000_000);
            Call("RefreshGoldShopIfNeeded");
            Assert.IsNull(root.Q("shop-tab-woodcutting").Q(className: "shop-dot"), "the open tab");
            Assert.IsNotNull(root.Q("shop-tab-mining").Q(className: "shop-dot"));
            Assert.IsNotNull(root.Q("shop-group-crafting").Q(className: "shop-dot"));
            OpenTab("mining");
            OpenTab("woodcutting");
            Assert.IsNull(root.Q("shop-tab-mining").Q(className: "shop-dot"), "looked at");
        }

        [Test]
        public void TheShopOpensOnTheSkillOneComesFromElseOnTheLastTab()
        {
            Begin(20, 0);
            OpenTab("cooking");
            Call("ShowBank");
            Call("ShowShop");
            Assert.AreEqual("cooking", Get("shopSelectedCategory"));
            Call("Select", database.Get("fishing"));
            Call("ShowShop");
            Assert.AreEqual("fishing", Get("shopSelectedCategory"));
            Assert.IsTrue(root.Q("shop-group-gathering").ClassListContains("shop-category--selected"));
        }

        [Test]
        public void EveryLinkIntoTheShopShowsItsGoods()
        {
            Begin(1, 0);
            foreach (var entry in new EverythingSearch(session, database).All.Where(e => e.Group == SearchGroup.Shop))
            {
                Call("OpenShopAt", entry);
                string upgrade = ToolUpgrades.Find(database, entry.Id)?.DisplayName;
                // Bank space is a page of its own: its name stands on the tab.
                bool isPage = root.Q("shop-view").Query<TextElement>().Where(t => t.text == entry.RealName).ToList().Count > 0 && entry.Id == "bankspace";
                Assert.IsTrue(isPage || Says(entry.RealName) || upgrade != null && Says(upgrade), $"{entry.Name}: on the page that opens");
            }
        }

        [Test]
        public void TheShopFitsAtFourSizes()
        {
            Begin(20, 4_000);
            var wrong = new List<string>();
            foreach (var (size, text) in new[] { (new Vector2(1920, 1080), 100), (new Vector2(1820, 1138), 100), (new Vector2(1600, 900), 100), (new Vector2(1600, 900), 140) })
            {
                typeof(VisualElement).GetMethod("SetSize", Any).Invoke(root.panel.visualTree, new object[] { size });
                TextAt(text);
                foreach (string key in new[] { "woodcutting", "farming", "melee", ShopTabs.EverythingKey, ShopTabs.PotionsKey, ShopTabs.BankSpaceKey })
                {
                    OpenTab(key);
                    for (int i = 0; i < 3; i++) Picture(100);
                    string at = $"{size.x}x{size.y}, text {text}, {key}: ";
                    var page = root.Q("shop-view").worldBound;
                    foreach (var part in root.Q("shop-view").Query<VisualElement>().Where(e => e is Button || e is Label || e.ClassListContains("shop-card")).ToList())
                        if (part.worldBound.width > 1f && LivelyTouches.IsShown(part) && (part.worldBound.xMax > page.xMax + 1f || part.worldBound.xMin < page.xMin - 1f)) wrong.Add(at + (part is TextElement t ? t.text : "a card") + " stands out");
                    var cards = List.Query(className: "shop-card").ToList();
                    if (cards.Count >= 3 && Mathf.Abs(cards[0].worldBound.y - cards[2].worldBound.y) > 1f) wrong.Add(at + "three cards do not stand in a row");
                    foreach (var card in cards)
                        foreach (var inside in card.Query<TextElement>().ToList())
                            if (inside.worldBound.width > 1f && (inside.worldBound.xMax > card.worldBound.xMax + 1f || inside.worldBound.yMax > card.worldBound.yMax + 1f)) wrong.Add(at + $"\"{inside.text}\" stands out of its card");
                }
            }
            Assert.IsEmpty(wrong, string.Join("\n", wrong.Distinct()));
        }
    }
}
