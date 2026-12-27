using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Online;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>Friends with another version of the game, messages that make no sense, and how much is sent.</summary>
    public partial class NastyNetTests
    {
        // How a game of another version talks.
        private static void MakeStranger(Player p, string kind)
        {
            switch (kind)
            {
                case "older":
                    p.Version = VersionSync.Current - 1;
                    p.Speaks = text => text.StartsWith("req:list|") ? "req:list|1|" + text.Split(new[] { '|' }, 3)[2] : text.StartsWith("req:ok") || text.StartsWith("req:yours") ? null : text;
                    break;
                case "newer":
                    int said = 0;
                    p.Version = VersionSync.Current + 1;
                    p.Speaks = text => text.StartsWith("ver:") ? text : ++said % 7 == 0 ? "picnic:1|two|{\"three\":[4]}"
                        : text.EndsWith("}") ? text.Substring(0, text.Length - 1) + ",\"mood\":\"new\",\"lines\":[1,2]}" : text + "|more:1";
                    break;
                default: p.IsOld = true; break; // from before there were numbers
            }
        }

        [Test] public void AFriendWithAnotherVersionIsNamedAndNothingBreaks() => Cases.Run(this);
        private void AFriendWithAnotherVersionIsNamedAndNothingBreaks([Values("older", "newer", "ancient")] string kind, [Values(1, 3)] int stranger, [Values(1, 2, 3)] int seed)
        {
            var evening = new Evening(seed * 100 + stranger, 3, Saturday);
            var odd = evening.Players[stranger - 1];
            MakeStranger(odd, kind);
            foreach (var p in evening.Players) p.Start(0);
            evening.Meet(evening.Players[0], evening.Players.Skip(1).ToArray());
            int trades = evening.Ledger.Trades, fights = 0;
            foreach (var p in evening.Players) p.Raids.FightStarted += () => fights++;
            evening.Pass(400, () =>
            {
                foreach (var p in evening.Players) if (p.Session != null && p.InCamp) evening.Act(p, 0);
                foreach (var p in evening.Players) if (p != odd && p.InCamp) Assert.AreNotEqual("", p.Problem, "closed the whole time");
            });
            Assert.AreEqual((trades, 0), (evening.Ledger.Trades, fights), "nothing that could get lost between two different games");
            foreach (var p in evening.Players.Where(p => p != odd))
            {
                StringAssert.Contains(kind == "newer" ? "You have an older version" : kind == "ancient" ? $"Player {odd.Id}'s game does not answer" : $"Player {odd.Id} has an older version", p.Problem);
                Assert.IsFalse(p.Trade.Ask(odd.Id));
                StringAssert.Contains("version", p.Raids.WhyNotDungeon(p.Raids.ChosenDungeon));
                Assert.Greater(p.Lines.Count(l => l.StartsWith(odd.Id + ": ")), 0, "they can still talk");
                Assert.AreEqual(3, p.Camp.Players.Count);
            }
            // The two with the same version go on alone.
            var two = evening.Players.Where(p => p != odd).ToArray();
            odd.Close();
            evening.Pass(2);
            foreach (var p in two) p.Lobby.Leave();
            evening.Pass(2);
            evening.Meet(two[0], two[1]);
            evening.Pass(20);
            Assert.AreEqual(("", ""), (two[0].Problem, two[1].Problem));
            evening.Pass(31);
            Assert.IsTrue(two[0].Trade.Ask(two[1].Id));
            evening.Pass(3);
            two[1].Trade.Reply(true);
            evening.Pass(3);
            Assert.AreEqual(TradeStage.Open, two[0].Trade.Stage);
            foreach (var p in two) p.Close();
            evening.CheckCounts();
            CollectionAssert.IsEmpty(evening.Steam.Errors.Distinct());
        }

        /// <summary>Wrong messages in every place. Somebody who cheats may give away what they do not have, so nothing is counted here: but no game stops, and no number goes below zero.</summary>
        [Test]
        public void MessagesThatMakeNoSenseStopNobody()
        {
            for (int seed = Number("NASTY_FIRST", 1); seed < Number("NASTY_FIRST", 1) + Number("NASTY_RUNS", 12) / 2; seed++)
            {
                var evening = new Evening(seed, 2 + seed % 3, Saturday) { Mood = new[] { "", "raid", "giant", "dungeon" }[seed % 4] };
                evening.Steam.Junk = 3;
                if (evening.Mood == "giant") evening.WoundTheGiant();
                foreach (var p in evening.Players) p.Start(0);
                evening.Meet(evening.Players[0], evening.Players.Skip(1).ToArray());
                evening.Pass(600, () =>
                {
                    foreach (var p in evening.Players)
                    {
                        evening.Act(p, .2);
                        if (p.Session == null) continue;
                        Assert.IsTrue(p.Session.Gold >= 0 && p.Session.Trade.OfferedGold >= 0, evening.Name);
                        Assert.IsFalse(p.Session.Inventory.All.Any(i => i.Value <= 0), evening.Name);
                    }
                });
                evening.Steam.Junk = 0;
                foreach (var p in evening.Players) p.Close();
                evening.Pass(30);
                evening.CheckThatAllWorks(); // also while something is still held for a friend who is not there
                evening.CheckGiftsAndRaids();
                evening.MeetUntilNothingIsHeld();
                evening.CheckThatAllWorks();
                CollectionAssert.IsEmpty(evening.Steam.Errors.Distinct().Take(5), evening.Name);
            }
        }

        /// <summary>Steam takes messages of up to 512 KB and about 256 KB a second to one friend. The camp stays far below.</summary>
        [Test] public void FourPlayersInAFightSendLittle() => Cases.Run(this);
        private void FourPlayersInAFightSendLittle([Values("", "raid", "dungeon")] string mood)
        {
            var evening = new Evening(5, 4, Saturday) { Mood = mood };
            foreach (var p in evening.Players) p.Start(0);
            evening.Meet(evening.Players[0], evening.Players.Skip(1).ToArray());
            evening.Steam.Sent.Clear();
            const int seconds = 900;
            evening.Pass(seconds, () => { foreach (var p in evening.Players) if (p.InCamp) evening.Act(p, 0); });
            var sent = evening.Steam.Sent;
            double perSecond = sent.Values.Sum(s => s.count) / (double)seconds / 4, letters = sent.Values.Sum(s => s.letters) / (double)seconds / 4;
            Debug.Log($"TRAFFIC {mood}: {perSecond:0.0} messages and {letters:0} letters a second from each player to all others; " +
                string.Join(", ", sent.OrderByDescending(s => s.Value.letters).Take(12).Select(s => $"{s.Key} {s.Value.count}x {s.Value.longest}")));
            Assert.Less(perSecond, 15);
            Assert.Less(letters, 10_000);
            Assert.Less(sent.Values.Max(s => s.longest), 20_000);
        }
    }
}
