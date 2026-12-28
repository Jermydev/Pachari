using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>The Gloam Peddler: when he comes, how long he stays, and that nobody misses him because the game was closed.</summary>
    public class TravelingMerchantTests
    {
        private static SkillDatabase Database() => AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");

        private static GameSession Player()
        {
            var session = GameSession.CreateNew(0, "Buyer", DateTime.UtcNow, Database());
            foreach (var skill in Database().Skills) session.Skills.SetXp(skill.Id, XpTable.XpForLevel(40));
            session.AddTestGold(200_000_000);
            return session;
        }

        /// <summary>Saves, waits and loads again, through the same text a save file holds.</summary>
        private static GameSession Reopen(GameSession session, double awaySeconds)
        {
            var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow)));
            data.lastSavedUtcTicks -= TimeSpan.FromSeconds(awaySeconds).Ticks;
            data.clockMarkUtcTicks = data.lastSavedUtcTicks;
            return GameSession.FromSave(0, data, Database());
        }

        private static float WaitForHim(GameSession session)
        {
            float waited = 0;
            while (!session.Merchant.IsPresent && waited < 100_000) { session.Merchant.Tick(1); waited++; }
            return waited;
        }

        [Test]
        public void HeComesAboutOnceAnHourAndStaysAQuarterOfAnHour()
        {
            var session = Player();
            Assert.That(WaitForHim(session), Is.InRange(599, 1201), "The first visit comes in the first session");
            for (int visit = 0; visit < 20; visit++)
            {
                float stayed = 0;
                while (session.Merchant.IsPresent) { session.Merchant.Tick(1); stayed++; }
                Assert.AreEqual(900, stayed);
                Assert.AreEqual(0, session.Merchant.Offers.Count);
                Assert.That(WaitForHim(session), Is.InRange(2699, 5401));
            }
        }

        [Test]
        public void AVisitOutlastsLeavingTheProfile()
        {
            var session = Player();
            session.Merchant.ForceAppear();
            session.Merchant.Tick(300);
            var bought = session.Merchant.Offers.First(o => o.StockRemaining > 1);
            Assert.IsTrue(session.Merchant.TryPurchase(bought.Item.Id, session));
            var before = session.Merchant.Offers.Select(o => (o.Item.Id, o.GoldCost, o.UnitsPerPurchase, o.StockRemaining, o.Rarity, o.Detail)).ToList();

            var later = Reopen(session, 8 * 3600);
            Assert.IsTrue(later.Merchant.IsPresent);
            Assert.AreEqual(600, later.Merchant.SecondsRemaining, .1f, "Only time with the game open counts");
            CollectionAssert.AreEqual(before, later.Merchant.Offers.Select(o => (o.Item.Id, o.GoldCost, o.UnitsPerPurchase, o.StockRemaining, o.Rarity, o.Detail)));
            Assert.IsTrue(later.Merchant.TryPurchase(bought.Item.Id, later), "What was left can still be bought");
            later.Merchant.Tick(601);
            Assert.IsFalse(later.Merchant.IsPresent);
        }

        [Test]
        public void HeWaitsWhenHeComesWhileTheGameIsClosed()
        {
            var session = Player();
            var later = Reopen(session, 8 * 3600);
            Assert.IsFalse(later.Merchant.IsPresent, "Not before the game runs: the time away is counted first");
            later.Merchant.Tick(.1f);
            Assert.IsTrue(later.Merchant.IsPresent);
            Assert.IsTrue(later.Merchant.Waited);
            Assert.AreEqual(TravelingMerchant.VisitDurationSeconds, later.Merchant.SecondsRemaining, "The whole visit is still ahead");
            Assert.Greater(later.Merchant.Offers.Count, 0);
            Assert.IsTrue(Reopen(later, 60).Merchant.Waited);
        }

        [Test]
        public void HeStillWaitsWhenTheGameClosesAgainAtOnce()
        {
            var once = Reopen(Player(), 8 * 3600);
            var twice = Reopen(once, 5);
            twice.Merchant.Tick(.1f);
            Assert.IsTrue(twice.Merchant.IsPresent && twice.Merchant.Waited);
        }

        [Test]
        public void TimeAwayBringsHimNearer()
        {
            var session = Player();
            float before = session.Merchant.SecondsUntilArrival;
            var later = Reopen(session, 300);
            Assert.IsFalse(later.Merchant.IsPresent);
            Assert.AreEqual(before - 300, later.Merchant.SecondsUntilArrival, 5);
        }

        [Test]
        public void ASaveFromBeforeHeWasSavedMeetsHimSoon()
        {
            var data = Player().ToSaveData(DateTime.UtcNow);
            data.version = 14;
            data.merchantSaved = false;
            data.merchantOffers = null;
            var session = GameSession.FromSave(0, data, Database());
            Assert.IsFalse(session.Merchant.IsPresent);
            Assert.That(session.Merchant.SecondsUntilArrival, Is.InRange(1, TravelingMerchant.MaximumFirstArrivalSeconds));
        }

        [Test]
        public void GoodsThatAreNoLongerInTheGameAreLeftOut()
        {
            var session = Player();
            session.Merchant.ForceAppear();
            var data = session.ToSaveData(DateTime.UtcNow);
            int known = data.merchantOffers.Count;
            data.merchantOffers.Add(new MerchantOfferEntry { id = "no_such_thing", cost = 5, units = 1, stock = 1 });
            Assert.AreEqual(known, GameSession.FromSave(0, data, Database()).Merchant.Offers.Count);
        }

        [Test]
        public void TheWordsFollowTheVisit()
        {
            var session = Player();
            var peddler = session.Merchant;
            peddler.ForceAppear();
            Assert.AreEqual("The Gloam Peddler is here", PeddlerWords.Arrival(peddler, false));
            Assert.AreEqual("The Gloam Peddler is still here", PeddlerWords.Arrival(peddler, true));
            StringAssert.StartsWith("He stays for 15 minutes.", PeddlerWords.Stay(peddler));
            peddler.Tick(850);
            StringAssert.StartsWith("He leaves in a minute.", PeddlerWords.Stay(peddler));
            peddler.Tick(30);
            StringAssert.StartsWith("He leaves in less than a minute.", PeddlerWords.Stay(peddler));

            var waiting = Reopen(Player(), 8 * 3600).Merchant;
            waiting.Tick(.1f);
            Assert.AreEqual("The Gloam Peddler waited for you", PeddlerWords.Arrival(waiting, false));

            Assert.AreEqual("14:32", PeddlerWords.Clock(872));
            Assert.AreEqual("0:05", PeddlerWords.Clock(4.2f));
            Assert.AreEqual("He should be here in a few minutes.", PeddlerWords.Coming(200));
            Assert.AreEqual("He should be here in about 10 minutes.", PeddlerWords.Coming(320));
            Assert.AreEqual("He should be here in about 40 minutes.", PeddlerWords.Coming(2500));
            Assert.AreEqual("He should be here in about an hour.", PeddlerWords.Coming(3500));
        }

        [Test]
        public void AVisitIsToldOnceAndTheNextOneAgain()
        {
            Assert.IsFalse(PeddlerTold.Knows("Told once", 900));
            PeddlerTold.Tell("Told once", 899);
            Assert.IsTrue(PeddlerTold.Knows("Told once", 640), "the profile was opened again in the same visit");
            Assert.IsFalse(PeddlerTold.Knows("Told once", 900), "a new visit");
            Assert.IsFalse(PeddlerTold.Knows("Somebody else", 640));
        }

        /// <summary>His charm was only in the cart from Combat level 25 to 35: whoever was past it could never have it, and the list of all items had a gap for good.</summary>
        [Test]
        public void HisCharmWaitsForEverybodyWhoDoesNotHaveIt()
        {
            var state = UnityEngine.Random.state;
            try
            {
                UnityEngine.Random.InitState(7);
                foreach (var (level, sold) in new[] { (24, false), (25, true), (40, true), (99, true) })
                {
                    var session = Player();
                    session.Skills.SetXp("melee", XpTable.XpForLevel(level));
                    foreach (string id in new[] { "ranged", "magic", "defence" }) session.Skills.SetXp(id, 0);
                    Assert.AreEqual(level, session.Combat.CombatLevel);
                    int Seen() => Enumerable.Range(0, 40).Count(_ => { session.Merchant.ForceAppear(); return session.Merchant.Offers.Any(o => o.Item.Id == "gloamward_charm"); });
                    Assert.AreEqual(sold, Seen() > 0, $"Combat level {level}");
                    if (!sold) continue;
                    while (session.Merchant.Offers.All(o => o.Item.Id != "gloamward_charm")) session.Merchant.ForceAppear();
                    Assert.IsTrue(session.Merchant.TryPurchase("gloamward_charm", session));
                    Assert.AreEqual(0, Seen(), "nobody needs a second one");
                }
            }
            finally { UnityEngine.Random.state = state; }
        }

        [Test]
        public void TheMessageNamesASpecialPieceOnlyWhileItIsInTheCart()
        {
            var state = UnityEngine.Random.state;
            try
            {
                UnityEngine.Random.InitState(7);
                var session = Player();
                for (int visit = 0; visit < 200; visit++)
                {
                    session.Merchant.ForceAppear();
                    var best = session.Merchant.BestPiece;
                    Assert.AreEqual(best == GearRarity.Rare, PeddlerWords.Stay(session.Merchant).Contains("a rare piece"));
                    Assert.AreEqual(best == GearRarity.Legendary, PeddlerWords.Stay(session.Merchant).Contains("a legendary piece"));
                    Assert.AreEqual(best >= GearRarity.Rare, PeddlerWords.Invitation(session.Merchant).Contains(" piece"));
                    if (best != GearRarity.Rare) continue;
                    long gold = session.Gold;
                    typeof(GameSession).GetProperty("Gold").SetValue(session, 0L);
                    Assert.AreEqual(GearRarity.None, session.Merchant.BestPiece, "nobody is told of a piece they can not pay");
                    session.AddTestGold(gold);
                    Assert.IsTrue(session.Merchant.TryPurchase(session.Merchant.Offers[0].Item.Id, session));
                    Assert.AreEqual(GearRarity.None, session.Merchant.BestPiece);
                    return;
                }
                Assert.Fail("no rare piece in 200 visits");
            }
            finally { UnityEngine.Random.state = state; }
        }
    }
}
