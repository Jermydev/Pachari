using System.Linq;
using NUnit.Framework;
using Pachari.Items;
using Pachari.UI;

namespace Pachari.Tests
{
    public class BankListingTests
    {
        private static BankEntry E(string id, string name, long count, long value, int type = 0) =>
            new BankEntry(id, name, count, value, type, "T" + type);

        private static BankEntry[] Sample() => new[]
        {
            E("log", "Pine Logs", 250, 1, 0),
            E("ore", "Iron Ore", 1200, 6, 1),
            E("potion", "Tiny Health Potion", 25, 40, 3),
            E("bar", "iron bar", 40, 25, 2),
        };

        private static string Ids(System.Collections.Generic.IEnumerable<BankEntry> list) =>
            string.Join(",", list.Select(e => e.Id));

        [Test]
        public void NewestPutsTheLastArrivalFirst() =>
            Assert.AreEqual("bar,potion,ore,log", Ids(BankListing.Arrange(Sample(), BankSortMode.Newest, "")));

        [Test]
        public void WhatCameIntoTheBankLastStandsFirst()
        {
            var bank = new Inventory();
            foreach (var id in new[] { "log", "ore", "potion" }) bank.Add(id, 5);
            bank.Add("log", 5); // more of the same keeps its slot
            Assert.AreEqual("potion,ore,log", Newest());
            bank.TryRemove("ore", 5);
            bank.Add("ore", 1); // all of it was gone, so it is new again
            Assert.AreEqual("ore,potion,log", Newest());

            string Newest() => Ids(BankListing.Arrange(bank.Slots.Select(id => E(id, id, bank.Count(id), 1)), BankSortMode.Newest, ""));
        }

        [Test]
        public void SortsByNameIgnoringCase() =>
            Assert.AreEqual("bar,ore,log,potion", Ids(BankListing.Arrange(Sample(), BankSortMode.Name, "")));

        [Test]
        public void SortsByValueAndStackValueHighestFirst()
        {
            Assert.AreEqual("potion,bar,ore,log", Ids(BankListing.Arrange(Sample(), BankSortMode.Value, "")));
            // 1200 x 6 = 7200, 25 x 40 = 1000, 40 x 25 = 1000, 250 x 1 = 250; the tie keeps newest first.
            Assert.AreEqual("ore,bar,potion,log", Ids(BankListing.Arrange(Sample(), BankSortMode.StackValue, "")));
        }

        [Test]
        public void SortsByTypeThenName() =>
            Assert.AreEqual("log,ore,bar,potion", Ids(BankListing.Arrange(Sample(), BankSortMode.Type, "")));

        [Test]
        public void SearchMatchesPartOfAName()
        {
            Assert.AreEqual("bar,ore", Ids(BankListing.Arrange(Sample(), BankSortMode.Newest, "IRON")));
            Assert.AreEqual("", Ids(BankListing.Arrange(Sample(), BankSortMode.Newest, "zzz")));
            Assert.AreEqual(4, BankListing.Arrange(Sample(), BankSortMode.Newest, "   ").Count);
        }

        [Test]
        public void SortingNeverChangesTheStoredOrder()
        {
            var bank = new Inventory();
            foreach (var e in Sample()) bank.Add(e.Id, e.Count);
            var before = bank.Slots.ToList();
            var entries = bank.Slots.Select(id => Sample().First(e => e.Id == id));
            BankListing.Arrange(entries, BankSortMode.StackValue, "");
            CollectionAssert.AreEqual(before, bank.Slots.ToList());
        }

        [Test]
        public void SellChoicesOfferEachDifferentAmountOnce()
        {
            Assert.AreEqual("1,10,100,Half,All but 1,All", string.Join(",", BankListing.SellChoices(1200).Select(c => c.Label)));
            CollectionAssert.AreEqual(new long[] { 1, 10, 100, 600, 1199, 1200 }, BankListing.SellChoices(1200).Select(c => c.Amount).ToArray());
            CollectionAssert.AreEqual(new long[] { 1, 2, 3 }, BankListing.SellChoices(3).Select(c => c.Amount).ToArray(),
                "3 owned: 1, all but 1 (2) and all; half (1) repeats 1");
            CollectionAssert.AreEqual(new long[] { 1 }, BankListing.SellChoices(1).Select(c => c.Amount).ToArray());
            Assert.IsEmpty(BankListing.SellChoices(0));
        }

        [Test]
        public void GoldForAmountDoesNotWrapAround()
        {
            Assert.AreEqual(222, BankListing.GoldFor(37, 6));
            Assert.AreEqual(long.MaxValue, BankListing.GoldFor(long.MaxValue / 2, 10));
            Assert.AreEqual(0, BankListing.GoldFor(5, 0));
        }

        [Test]
        public void TypedAmountIsClampedToWhatIsOwned()
        {
            Assert.AreEqual(37, BankListing.ParseAmount("37", 100));
            Assert.AreEqual(100, BankListing.ParseAmount("5,000", 100));
            Assert.AreEqual(100, BankListing.ParseAmount("99999999999999999999999", 100));
            Assert.AreEqual(0, BankListing.ParseAmount("abc", 100));
            Assert.AreEqual(0, BankListing.ParseAmount("", 100));
            Assert.AreEqual(0, BankListing.ParseAmount("0", 100));
            Assert.AreEqual(0, BankListing.ParseAmount("5", 0));
        }

    }
}
