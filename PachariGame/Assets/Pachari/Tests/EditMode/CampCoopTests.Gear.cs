using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Online;

namespace Pachari.Tests
{
    /// <summary>Special gear with friends: the fee for trading it, and the news of a legendary find.</summary>
    public partial class CampCoopTests
    {
        private static ItemDefinition Piece(GearRarity rarity) => Database().AllItems.First(i => i.GearRarity == rarity);

        [Test]
        public void SpecialGearHasAFixedFeeOnTopOfTheNormalOne()
        {
            var db = Database();
            long Fee(params (string id, long count)[] items) => TradeRules.Fee(items.ToDictionary(i => i.id, i => i.count), db);
            Assert.AreEqual(100_000, Fee((Piece(GearRarity.Uncommon).Id, 1)));
            Assert.AreEqual(1_500_000, Fee((Piece(GearRarity.Rare).Id, 1)));
            Assert.AreEqual(15_000_000, Fee((Piece(GearRarity.Legendary).Id, 1)));
            Assert.AreEqual(30_000_000 + Fee(("iron_bar", 1000)), Fee((Piece(GearRarity.Legendary).Id, 2), ("iron_bar", 1000)));
        }

        [Test]
        public void TheReceiverPaysForALegendaryAndTheGoldLeavesTheGame()
        {
            var net = new Net();
            Trader giver = JoinTrader(net, 1), taker = JoinTrader(net, 2, 20_000_000);
            string id = Piece(GearRarity.Legendary).Id;
            giver.Session.Inventory.AddSilently(id, 1);
            var before = Totals(giver, taker);
            StartTrade(net, giver, taker);
            Assert.IsTrue(giver.Sync.SetItem(id, 1));
            net.Deliver();
            Assert.AreEqual(15_000_000, giver.Sync.TheirFeePreview, "the giver sees it too");
            Assert.AreEqual(15_000_000, taker.Sync.FeePreview);
            Both(net, giver, taker);
            Assert.AreEqual(1, taker.Session.Inventory.Count(id));
            var after = Totals(giver, taker);
            AssertSameItems(before.items, after.items);
            Assert.AreEqual(before.gold - 15_000_000, after.gold);
        }

        [Test]
        public void SomeoneWhoCannotPayTheFeeCannotAccept()
        {
            var net = new Net();
            Trader giver = JoinTrader(net, 1), taker = JoinTrader(net, 2, 14_999_000);
            string id = Piece(GearRarity.Legendary).Id;
            giver.Session.Inventory.AddSilently(id, 1);
            StartTrade(net, giver, taker);
            giver.Sync.SetItem(id, 1);
            net.Deliver();
            Assert.IsNotNull(taker.Sync.WhyNotAccept());
            Assert.IsFalse(taker.Sync.Accept());
        }

        private static (Talker talker, FindSync finds) JoinFinder(Net net, ulong id)
        {
            var talker = JoinTalker(net, id);
            var finds = new FindSync(talker.Lobby) { NameOfLegendary = i => Database().FindItem(i) is { GearRarity: GearRarity.Legendary } item ? item.DisplayName : null };
            finds.Found += talker.Chat.AddNews;
            return (talker, finds);
        }

        [Test]
        public void EveryoneInTheCampReadsAboutALegendaryFind()
        {
            var net = new Net();
            var all = new[] { JoinFinder(net, 1), JoinFinder(net, 2), JoinFinder(net, 3) };
            var item = Piece(GearRarity.Legendary);
            all[1].finds.Tell(item.Id);
            net.Deliver();
            foreach (var (talker, _) in all)
            {
                Assert.AreEqual(1, talker.Lines.Count);
                Assert.AreEqual(2ul, talker.Lines[0].From);
                StringAssert.Contains(item.DisplayName, talker.Lines[0].Text);
            }
            all[0].finds.Tell(item.Id); // the host finds one
            net.Deliver();
            Assert.IsTrue(all.All(p => p.talker.Lines.Count == 2 && p.talker.Lines[1].From == 1ul));
        }

        [Test]
        public void MadeUpFindsAndFindsForSomeoneElseAreNotPassedOn()
        {
            var net = new Net();
            var all = new[] { JoinFinder(net, 1), JoinFinder(net, 2), JoinFinder(net, 3) };
            var legendary = Piece(GearRarity.Legendary);
            all[1].talker.Lobby.SendTo(1, "find:got|" + Piece(GearRarity.Rare).Id);
            all[1].talker.Lobby.SendTo(1, "find:got|nonsense");
            all[1].talker.Lobby.SendTo(3, $"find:news|3|{legendary.Id}"); // only the host is believed
            all[1].talker.Lobby.SendTo(1, $"find:news|3|{legendary.Id}");
            net.Deliver();
            Assert.IsTrue(all.All(p => p.talker.Lines.Count == 0));
            for (int i = 0; i < 5; i++) all[1].finds.Tell(legendary.Id);
            net.Deliver();
            Assert.AreEqual(1, all[0].talker.Lines.Count, "one every few seconds");
            all[0].finds.Tick(FindSync.SecondsBetween + 1);
            all[1].finds.Tell(legendary.Id);
            net.Deliver();
            Assert.AreEqual(2, all[0].talker.Lines.Count);
        }
    }
}
