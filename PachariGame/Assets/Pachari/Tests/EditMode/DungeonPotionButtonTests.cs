using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using Pachari.UI;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>The button of a dungeon's card on the real page: it puts in what stands on it. The way to the shop is only there when the bank has nothing that is enough.</summary>
    public class DungeonPotionButtonTests : PageTests
    {
        private const string Weakest = "tiny_health_potion";
        private CombatPanel Panel => (CombatPanel)Get("combatPanel");
        private static readonly string[] Styles = RaidFighter.Styles;
        private GameSession session;
        private DungeonDefinition dungeon;
        private ItemDefinition enough;
        private string style;
        private VisualElement Card => root.Query(className: "dungeon-card").ToList().Single(Shows); // looked up each time: a new level builds the cards anew
        private Button ToSlot => Card.Q<Button>("dungeon-slot");
        private Button ToShop => Card.Q<Button>("dungeon-potions");
        private Label Bring => Card.Q<Label>("dungeon-bring");
        private static bool Shows(VisualElement element) => element.style.display != DisplayStyle.None;
        private string InSlot => session.Equipment.GetItemId("combat", EquipmentSlot.Potion);

        private static void Click(VisualElement button)
        {
            using var press = NavigationSubmitEvent.GetPooled();
            press.target = button;
            button.SendEvent(press);
        }

        /// <summary>The card of a dungeon where the weakest kind is not enough.</summary>
        /// <param name="better">How many of the kind that is enough lie in the bank.</param>
        private void Open(string fightsAs, string worn, long better)
        {
            style = fightsAs;
            (dungeon, enough) = DungeonPotionTests.Hard(database, style, 1).Single();
            session = DungeonPotionTests.Fighter(database, dungeon, worn, (Weakest, 5000), (enough.Id, better));
            Call("Bind", session);
            Call("Select", database.Get(style));
            Panel.ShowDungeons();
            Click(root.Query<Button>(className: "dungeon-tab").ToList()[database.Dungeons.Where(d => d != null).ToList().IndexOf(dungeon)]);
            Wait();
        }

        // Until the card knows how safe it is there and what is enough. Both buttons at once would be one too many.
        private void Wait()
        {
            for (int pictures = 0; pictures < 5000; pictures++)
            {
                Panel.UpdateAnimation(0, .1f);
                Assert.IsFalse(Shows(ToSlot) && Shows(ToShop), "one button at a time");
                if (Bring.text.Contains(CombatManager.TryingOutText)) { Assert.IsFalse(Shows(ToSlot) || Shows(ToShop), "nothing is offered before it is known"); continue; }
                if (Shows(ToSlot) || Shows(ToShop) || !Bring.ClassListContains("dungeon-bring--bad")) return;
            }
            Assert.Fail($"the card never knew: {Bring.text}");
        }

        [Test] public void TheButtonPutsInWhatStandsOnIt() => Cases.Run(this);
        private void TheButtonPutsInWhatStandsOnIt([ValueSource(nameof(Styles))] string fightsAs)
        {
            Open(fightsAs, Weakest, 5000);
            Assert.IsTrue(Shows(ToSlot), Bring.text);
            StringAssert.Contains(enough.DisplayName, ToSlot.text);
            StringAssert.Contains($"Put your {enough.DisplayName}s in the potion slot.", Bring.text);
            Click(ToSlot);
            Assert.AreEqual(enough.Id, InSlot);
            Assert.AreEqual(5000, session.Inventory.Count(enough.Id));
            Wait();
            Assert.IsFalse(Shows(ToSlot) || Shows(ToShop), Bring.text);
            Assert.IsFalse(Bring.ClassListContains("dungeon-bring--bad"), Bring.text);
        }

        [Test]
        public void WithNothingInTheBankThereIsTheWayToTheShopAsBefore()
        {
            Open("melee", Weakest, 0);
            Assert.IsTrue(Shows(ToShop), Bring.text);
            Assert.IsFalse(Shows(ToSlot));
        }

        [Test]
        public void WithAnEmptySlotTheKindOfTheBankIsOffered()
        {
            Open("melee", null, 5000);
            Assert.IsTrue(Shows(ToSlot), Bring.text);
            Click(ToSlot);
            Assert.AreEqual(enough.Id, InSlot);
        }

        /// <summary>The kind was sold or given away meanwhile, and the page has not been drawn since: then nothing happens to the slot.</summary>
        [Test]
        public void WhatIsGoneMeanwhileDoesNotGoIn()
        {
            Open("melee", Weakest, 1);
            Assert.IsTrue(Shows(ToSlot), Bring.text);
            session.Inventory.Set(enough.Id, 0);
            Click(ToSlot);
            Assert.AreEqual(Weakest, InSlot);
        }
    }
}
