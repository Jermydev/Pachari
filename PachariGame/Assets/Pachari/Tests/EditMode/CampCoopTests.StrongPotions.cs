using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Online;
using Pachari.Skills;

namespace Pachari.Tests
{
    /// <summary>
    /// Strong health potions between friends: who cannot brew them pays at least 70 percent of the shop price, and both games say the same.
    /// Everything else is traded as before.
    /// </summary>
    public partial class CampCoopTests
    {
        private const string Grand = "grand_health_potion", Royal = "royal_health_potion", Medium = "medium_health_potion";

        private static void Brews(GameSession session, int level) => session.Skills.SetXp(Cauldrons.SkillId, XpTable.XpForLevel(level));
        private static long Least(string potion, long count) => (long)Math.Ceiling(ShopCatalog.PotionPrice(Database(), Database().FindItem(potion)).Value * .7) * count;

        // A host who only looks on, a brewer with potions and a friend with gold.
        private static (Net net, Trader brewer, Trader friend) BrewerAndFriend(int friendBrews, long gold = 1_000_000, int brewerBrews = 80)
        {
            var net = new Net();
            JoinTrader(net, 1);
            Trader brewer = JoinTrader(net, 2, 0), friend = JoinTrader(net, 3, gold);
            Brews(brewer.Session, brewerBrews);
            Brews(friend.Session, friendBrews);
            foreach (string potion in new[] { Grand, Royal, Medium }) brewer.Session.Inventory.AddSilently(potion, 100);
            return (net, brewer, friend);
        }

        [Test]
        public void AStrongPotionCannotBeGivenToAFriendWhoCannotBrewIt([Values(true, false)] bool friendAsks)
        {
            var (net, brewer, friend) = BrewerAndFriend(65);
            var before = Totals(brewer, friend);
            if (friendAsks) StartTrade(net, friend, brewer); else StartTrade(net, brewer, friend);
            Assert.AreEqual((65, 80, 80, 65), (friend.Sync.MyAlchemy, friend.Sync.TheirAlchemy, brewer.Sync.MyAlchemy, brewer.Sync.TheirAlchemy));
            Assert.IsTrue(brewer.Sync.SetItem(Grand, 10));
            net.Deliver();
            long least = Least(Grand, 10);
            Assert.AreEqual(least, friend.Sync.MissingGold);
            Assert.AreEqual($"You cannot brew Grand Health Potions yet, so Player 2 cannot give them away. Pay at least {least:N0} gold for them.", friend.Sync.WhyNotAccept());
            Assert.AreEqual($"Player 3 cannot brew Grand Health Potions yet and pays you at least {least:N0} gold for them.", brewer.Sync.WhyNotAccept());
            Assert.IsFalse(friend.Sync.Accept() || brewer.Sync.Accept());

            // One gold less is not enough, for either of them.
            Assert.IsTrue(friend.Sync.SetGold(least - 1));
            net.Deliver();
            Assert.IsFalse(friend.Sync.Accept() || brewer.Sync.Accept());

            Assert.IsTrue(friend.Sync.PayLeast());
            net.Deliver();
            Assert.AreEqual((least, 0L), (friend.Sync.Mine.Gold, friend.Sync.MissingGold));
            Assert.IsNull(friend.Sync.WhyNotAccept());
            Assert.IsNull(brewer.Sync.WhyNotAccept());
            long fee = friend.Sync.FeePreview, had = friend.Session.Gold + least;
            Assert.AreEqual(TradeRules.Fee(brewer.Sync.Mine.Items, Database()), fee, "the fee stays as it is");
            Both(net, brewer, friend);
            Assert.AreEqual((10L, 90L), (friend.Session.Inventory.Count(Grand), brewer.Session.Inventory.Count(Grand)));
            Assert.AreEqual((had - least - fee, least), (friend.Session.Gold, brewer.Session.Gold), "the gold goes to the friend");
            AssertSameItems(before.items, Totals(brewer, friend).items);
        }

        [Test]
        public void EverythingElseIsStillAGift()
        {
            // Who can brew it gets it for nothing, and so does everybody the weaker kinds.
            foreach (var (level, potion) in new[] { (66, Grand), (1, Medium) })
            {
                var (net, brewer, friend) = BrewerAndFriend(level);
                StartTrade(net, brewer, friend);
                Assert.IsTrue(brewer.Sync.SetItem(potion, 50));
                net.Deliver();
                Assert.AreEqual(0, friend.Sync.MissingGold, potion);
                Both(net, brewer, friend);
                Assert.AreEqual(50, friend.Session.Inventory.Count(potion));
            }
        }

        [Test]
        public void TheGoldCannotComeStraightBack()
        {
            var (net, brewer, friend) = BrewerAndFriend(1);
            brewer.Session.AddTestGold(1_000_000);
            StartTrade(net, brewer, friend);
            brewer.Sync.SetItem(Grand, 1);
            net.Deliver();
            friend.Sync.PayLeast();
            net.Deliver();
            brewer.Sync.SetGold(500);
            net.Deliver();
            Assert.AreEqual(500, friend.Sync.MissingGold);
            Assert.IsFalse(friend.Sync.Accept() || brewer.Sync.Accept());
            friend.Sync.PayLeast();
            net.Deliver();
            Both(net, brewer, friend);
            Assert.AreEqual(Least(Grand, 1), brewer.Session.Gold - 1_000_000);
        }

        [Test]
        public void BothGamesAgreeWhateverIsOffered()
        {
            var random = new System.Random(17);
            var db = Database();
            string[] goods = { Grand, Royal, Medium, "large_health_potion", "stoneskin_draught", Bar };
            TradeOffer Any()
            {
                var offer = new TradeOffer { Gold = random.Next(3) == 0 ? 0 : random.Next(0, 200_000) };
                foreach (string id in goods) if (random.Next(3) == 0) offer.Items[id] = random.Next(1, 30);
                return offer;
            }
            for (int i = 0; i < 500; i++)
            {
                TradeOffer a = Any(), b = Any();
                int brewsA = random.Next(1, 99), brewsB = random.Next(1, 99);
                long missingA = TradeRules.MissingGold(a, brewsA, b, brewsB, db), missingB = TradeRules.MissingGold(b, brewsB, a, brewsA, db);
                Assert.GreaterOrEqual(Math.Min(missingA, missingB), 0);
                // Paying what is missing, in turns, always ends: nobody can be stuck in front of two buttons.
                for (int turn = 0; turn < 4; turn++)
                {
                    a.Gold += TradeRules.MissingGold(a, brewsA, b, brewsB, db);
                    b.Gold += TradeRules.MissingGold(b, brewsB, a, brewsA, db);
                }
                Assert.AreEqual((0L, 0L), (TradeRules.MissingGold(a, brewsA, b, brewsB, db), TradeRules.MissingGold(b, brewsB, a, brewsA, db)), $"{a} and {b}, Alchemy {brewsA} and {brewsB}");
                Assert.GreaterOrEqual(a.Gold, TradeRules.LeastGold(b, brewsA, db));
                Assert.GreaterOrEqual(b.Gold, TradeRules.LeastGold(a, brewsB, db));
            }
        }

        [Test]
        public void TheLevelAtTheStartCountsForTheWholeTrade()
        {
            var (net, brewer, friend) = BrewerAndFriend(65);
            StartTrade(net, brewer, friend);
            brewer.Sync.SetItem(Grand, 5);
            net.Deliver();
            Brews(friend.Session, 70); // a cauldron was emptied
            Assert.AreEqual((Least(Grand, 5), false, false), (friend.Sync.MissingGold, friend.Sync.WhyNotAccept() == null, brewer.Sync.WhyNotAccept() == null), "both still say the same");
            friend.Sync.Cancel();
            net.Deliver();
            StartTrade(net, friend, brewer);
            brewer.Sync.SetItem(Grand, 5);
            net.Deliver();
            Assert.IsNull(friend.Sync.WhyNotAccept());
            Assert.IsNull(brewer.Sync.WhyNotAccept());
        }

        [Test] public void ATradeForGoldThatBreaksOffGivesEverythingBack() => Cases.Run(this);
        private void ATradeForGoldThatBreaksOffGivesEverythingBack([Values(0, 1, 2)] int moment)
        {
            var (net, brewer, friend) = BrewerAndFriend(1);
            var before = Totals(brewer, friend);
            StartTrade(net, brewer, friend);
            brewer.Sync.SetItem(Royal, 3);
            net.Deliver();
            friend.Sync.PayLeast();
            net.Deliver();
            if (moment > 0) Assert.IsTrue(friend.Sync.Accept(), friend.LastNote);
            net.Deliver();
            if (moment == 1) brewer.Sync.Cancel(); else net.Leave(brewer.Lobby);
            net.Deliver();
            for (int i = 0; i < 20; i++) { friend.Sync.Tick(1); net.Deliver(); }
            Assert.AreEqual((TradeStage.None, 0), (friend.Sync.Stage, friend.Completed + brewer.Completed));
            Assert.AreEqual((1_000_000L, 0L), (friend.Session.Gold, friend.Session.Inventory.Count(Royal)));
            AssertSameItems(before.items, Totals(brewer, friend).items);
            Assert.AreEqual(before.gold, Totals(brewer, friend).gold);
        }

        [Test]
        public void TheRequestBoardIsNoWayAround()
        {
            var net = new Net();
            Giver mira = JoinGiver(net, 1, gold: 1_000_000), robin = JoinGiver(net, 2);
            robin.Session.Inventory.AddSilently(Grand, 50);
            Assert.AreEqual("You cannot brew Grand Health Potions yet, so nobody can give them away. Trade for them and pay your friend.", mira.Board.WhyNotAsk(Grand, 5));
            Assert.IsFalse(mira.Board.Ask(Grand, 5));

            // A wish from before this rule: the gift comes back and nothing is lost.
            Brews(mira.Session, 66);
            Assert.IsTrue(mira.Board.Ask(Grand, 5), "who can brew them may ask");
            Brews(mira.Session, 65);
            Pass(net, 1, mira, robin);
            Assert.IsTrue(robin.Sync.Give(1, Wish(robin).id, 5));
            Pass(net, 3, mira, robin);
            Assert.AreEqual((0L, 50L, 0, 1_000_000L), (mira.Has(Grand), robin.Session.Inventory.Count(Grand), robin.Board.Held.Count, mira.Session.Gold));
            Assert.AreEqual("Player 1 cannot brew Grand Health Potions yet, so you cannot give them away. They are back in your bank. Trade them for gold instead.", robin.Told.Last());

            Brews(mira.Session, 66);
            Assert.IsTrue(robin.Sync.Give(1, Wish(robin).id, 5));
            Pass(net, 3, mira, robin);
            Assert.AreEqual((5L, 45L), (mira.Session.Inventory.Count(Grand), robin.Session.Inventory.Count(Grand)));
        }
    }
}
