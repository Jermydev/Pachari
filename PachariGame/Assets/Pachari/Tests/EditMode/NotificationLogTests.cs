using System;
using System.Linq;
using NUnit.Framework;
using Pachari.UI;

namespace Pachari.Tests
{
    public class NotificationLogTests
    {
        private static readonly DateTime Noon = new(2026, 12, 15, 12, 0, 0);

        [Test]
        public void RepeatsStayOnOneLineThatMovesToTheTop()
        {
            var log = new NotificationLog();
            for (int i = 0; i < 500; i++) log.AddItem("pine_logs", "Pine Logs", 2, Noon.AddSeconds(i * 3));
            log.AddMessage("Out of materials", Noon.AddHours(1));
            log.AddItem("stone", "Stone", 1, Noon.AddHours(2));
            CollectionAssert.AreEqual(new[] { "Stone", "Out of materials", "Pine Logs" }, log.Entries.Select(e => e.Text));
            Assert.AreEqual(1000, log.Entries[2].Amount);

            log.AddMessage("Out of materials", Noon.AddHours(3));
            log.AddItem("pine_logs", "Pine Logs", 5, Noon.AddHours(4));
            CollectionAssert.AreEqual(new[] { "Pine Logs", "Out of materials", "Stone" }, log.Entries.Select(e => e.Text));
            Assert.AreEqual(1005, log.Entries[0].Amount);
            Assert.AreEqual(Noon.AddHours(4), log.Entries[0].When);
            Assert.AreEqual(2, log.Entries[1].Times);
        }

        [Test]
        public void RemovingOneLineLeavesTheOthersAndItStartsOverIfItPopsUpAgain()
        {
            var log = new NotificationLog();
            log.AddItem("stone", "Stone", 10, Noon);
            log.AddMessage("Bank full", Noon);
            log.AddItem("pine_logs", "Pine Logs", 3, Noon);
            log.Remove(log.Entries[2]);
            CollectionAssert.AreEqual(new[] { "Pine Logs", "Bank full" }, log.Entries.Select(e => e.Text));
            log.Remove(null);
            Assert.AreEqual(2, log.Entries.Count);
            log.AddItem("stone", "Stone", 1, Noon);
            Assert.AreEqual(1, log.Entries[0].Amount);
        }

        [Test]
        public void OnlyEventsAreMarkedForGold()
        {
            var log = new NotificationLog();
            log.AddItem("stone", "Stone", 1, Noon);
            log.AddMessage("Bank full", Noon);
            log.AddEvent("The traveling merchant has arrived", Noon);
            log.AddEvent("The traveling merchant has arrived", Noon.AddHours(1));
            CollectionAssert.AreEqual(new[] { true, false, false }, log.Entries.Select(e => e.IsEvent));
            Assert.AreEqual(2, log.Entries[0].Times);
        }

        [Test]
        public void TheOldestLineGoesWhenTheListIsFullAndEmptyOnesAreIgnored()
        {
            var log = new NotificationLog();
            log.AddMessage("", Noon);
            log.AddItem("stone", "Stone", 0, Noon);
            Assert.AreEqual(0, log.Entries.Count);
            for (int i = 0; i < NotificationLog.MaxEntries + 5; i++) log.AddMessage("Message " + i, Noon.AddMinutes(i));
            Assert.AreEqual(NotificationLog.MaxEntries, log.Entries.Count);
            Assert.AreEqual("Message 54", log.Entries[0].Text);
            Assert.AreEqual("Message 5", log.Entries[log.Entries.Count - 1].Text);
            log.Clear();
            Assert.AreEqual(0, log.Entries.Count);
        }
    }
}
