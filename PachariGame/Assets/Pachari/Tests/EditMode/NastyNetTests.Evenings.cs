using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Online;
using Pachari.Save;
using Pachari.Skills;
using UnityEngine;
using Random = System.Random;

namespace Pachari.Tests
{
    public partial class NastyNetTests
    {
        private const float Step = .25f;
        private static readonly string[] Works = { "mining", "woodcutting", "smithing", "cooking", "" };
        private static SaveData[] profiles;
        private static SaveData[] Profiles => profiles ??= Enumerable.Range(0, 6).Select(i => NewProfile("P" + i, 99, i % 2 == 0 ? 80 : 1 + i)).ToArray(); // every second one can brew the strong potions

        /// <summary>One evening: who plays, over which wire, at what time.</summary>
        private sealed class Evening
        {
            public readonly Steam Steam;
            public readonly Ledger Ledger = new();
            public readonly List<Player> Players = new();
            public DateTime Local;
            private readonly Dictionary<string, long> before;
            public readonly string Name;
            /// <summary>What they came for: "" for a bit of everything, else "raid", "giant" or "dungeon".</summary>
            public string Mood = "";

            public Evening(int seed, int players, DateTime start)
            {
                Name = $"evening {seed} with {players}";
                Steam = new Steam(seed);
                if (Environment.GetEnvironmentVariable("NASTY_TRACE") is { Length: > 0 } file)
                {
                    System.IO.File.WriteAllText(file, "");
                    Steam.Trace = line => System.IO.File.AppendAllText(file, line + "\n");
                }
                Local = start;
                for (int i = 0; i < players; i++)
                {
                    // Two of them have a second profile.
                    var disk = i < 2 ? new[] { Profiles[i], Profiles[i + 4] } : new[] { Profiles[i] };
                    Players.Add(new Player(Steam, Ledger, (ulong)(i + 1), disk) { ClockOff = TimeSpan.FromSeconds(Steam.Random.Next(-90, 90)) });
                }
                before = Counted.ToDictionary(c => c, c => Total(Disks, c));
            }

            private const int OldGiant = 77;

            /// <summary>The first player's giant has nearly fallen: everyone but the last did a fair part of it on the days before.</summary>
            public void WoundTheGiant()
            {
                SaveData With(SaveData data, Action<SaveData> change)
                {
                    var copy = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data));
                    change(copy);
                    return copy;
                }
                double pool = RaidCatalog.GiantPool(99);
                double Part(Player p) => p == Players[^1] ? .001 : .9985;
                foreach (var p in Players) p.Disk[0] = With(p.Disk[0], d => d.raidFoughtGiants.Add(new RaidFoughtGiant { giant = OldGiant, damage = pool * Part(p) }));
                Players[0].Disk[0] = With(Players[0].Disk[0], d =>
                {
                    (d.raidGiantId, d.raidGiantWeekend, d.raidGiantSupplied) = (OldGiant, RaidCalendar.WeekendOf(Local), true);
                    // (The last one has a small pool, so that the giant is nearly down all the same.)
                    foreach (var p in Players)
                        d.raidGiantParts.Add(new RaidGiantPart { player = p.Id.ToString(), name = "P", level = 99, pool = p == Players[^1] ? pool * .0015 : pool, damage = pool * Part(p) * (p == Players[^1] ? .1 : 1) });
                });
            }

            /// <summary>If that giant fell, everyone who did a fair part has their reward, once. Not the one who did next to nothing, unless they did their part that evening.</summary>
            public void CheckTheGiant()
            {
                var fought = Players.ToDictionary(p => p, p => p.Disk[0].raidFoughtGiants.Find(g => g.giant == OldGiant));
                bool fell = Ledger.PaidForGiant.Count > 0;
                foreach (var p in Players.Where(p => p != Players[^1]))
                {
                    Assert.AreEqual(fell, fought[p].paid, $"{Name}: the giant's reward for {p.Id}");
                    Assert.AreEqual(fell ? 1 : 0, Ledger.PaidForGiant.TryGetValue(p.Id, out int times) ? times : 0, $"{Name}: how often {p.Id} was paid");
                }
                Assert.IsFalse(Players[0].Disk[0].raidOwed.Any(o => o.giant == OldGiant && o.player != Players[^1].Id.ToString()), Name + ": nothing owed any more");
            }

            public IEnumerable<SaveData> Disks => Players.SelectMany(p => p.Disk);
            private Random Dice => Steam.Random;

            public void Pass(double seconds, Action each = null)
            {
                for (double t = 0; t < seconds; t += Step)
                {
                    Local = Local.AddSeconds(Step);
                    Steam.Pass(Step);
                    foreach (var p in Players) p.Tick(Step, Local);
                    each?.Invoke();
                }
            }

            public void Meet(Player host, params Player[] guests)
            {
                foreach (var p in guests.Prepend(host)) { if (p.Session == null) { if (p.Lobby == null) p.Start(p.Slot); else p.Open(p.Slot); } p.Lobby.Leave(); }
                Pass(1);
                host.Lobby.Host("");
                Pass(1);
                foreach (var p in guests) Assert.IsTrue(p.Lobby.Join(host.Id), Name);
                Pass(2);
            }

            // What people do ----------------------------------------------------------------------------

            /// <param name="wild">How often games die, close, leave and lose their connection: 0 never, 1 often.</param>
            public void Act(Player p, double wild)
            {
                if (p.Session == null)
                {
                    if (Dice.Next(30) > 0) return;
                    int slot = Dice.Next(4) == 0 ? Dice.Next(p.Disk.Count) : p.Slot;
                    if (p.Lobby == null) p.Start(slot); else p.Open(slot);
                    return;
                }
                if (!p.InCamp)
                {
                    if (Dice.Next(8) > 0) return;
                    var camps = Players.Where(o => o != p && Steam.HasRoom(o.Id)).ToList();
                    if (camps.Count > 0 && Dice.Next(8) > 0) p.Lobby.Join(camps[Dice.Next(camps.Count)].Id); else p.Lobby.Host("");
                    return;
                }
                if (Dice.NextDouble() < wild * .012)
                {
                    switch (Dice.Next(6))
                    {
                        case 0: p.Crash(); return;
                        case 1: p.Close(); return;
                        case 2: p.LeaveCamp(); return;
                        case 3: p.Lobby.Leave(); return; // an invitation to another camp was taken
                        default: Steam.Break(p.Id, (ulong)Dice.Next(1, Players.Count + 1)); return;
                    }
                }
                if (Dice.Next(10) > 0) return; // a click every 2 to 3 seconds
                int dice = Dice.Next(100);
                if (p.Trade.Stage != TradeStage.None && dice < 85) { ClickTrade(p); return; }
                if (Mood.Length > 0 && Dice.Next(4) > 0) { ClickFight(p); return; }
                var mates = p.Lobby.Members.Where(m => !m.IsLocal).Select(m => m.Id).ToList();
                if (mates.Count == 0) return;
                ulong mate = mates[Dice.Next(mates.Count)];
                if (dice < 8) { if (p.Chat.Say("Hello " + Dice.Next(1000))) Ledger.Chats++; }
                else if (dice < 12) p.Chat.React("wave");
                else if (dice < 20) p.Skill = Works[Dice.Next(Works.Length)];
                else if (dice < 25) { if (p.Session.Goals.Goals[Dice.Next(3)] is { } goal) p.Session.Goals.RecordAction(Db.Get(goal.SkillId).Actions.First(), Dice.Next(1, 20)); }
                else if (dice < 45) p.Trade.Ask(mate);
                else if (dice < 52) p.Session.Requests.Ask(new[] { "oak_logs", "coal", "iron_bar" }[Dice.Next(3)], Dice.Next(1, 300));
                else if (dice < 54) { if (p.Session.Requests.Own.Count > 0) p.Session.Requests.Remove(p.Session.Requests.Own[0].id); }
                else if (dice < 70)
                {
                    var open = p.Requests?.Open().ToList();
                    if (open?.Count > 0) { var (friend, _, request) = open[Dice.Next(open.Count)]; p.Requests.Give(friend, request.id, Dice.Next(2) == 0 ? 10 : 100000); }
                }
                else ClickFight(p);
            }

            private void ClickTrade(Player p)
            {
                var t = p.Trade;
                for (int times = Dice.Next(3) == 0 ? 2 : 1; times > 0; times--)
                    switch (t.Stage)
                    {
                        case TradeStage.Asking: if (Dice.Next(10) == 0) t.Cancel(); break;
                        case TradeStage.Asked: t.Reply(Dice.Next(8) > 0); break;
                        case TradeStage.Open:
                            int dice = Dice.Next(100);
                            if (t.MissingGold > 0 && Dice.Next(2) == 0) t.PayLeast();
                            else if (dice < 55) { if (t.MyAccepted) { if (Dice.Next(5) == 0) t.Unaccept(); } else t.Accept(); }
                            else if (dice < 62) t.SetItem(Royal, Dice.Next(0, 5));
                            else if (dice < 80) t.SetItem(Counted[Dice.Next(1, 8)], Dice.Next(0, 60));
                            else if (dice < 92) t.SetGold(Dice.Next(0, 3000));
                            else t.Cancel();
                            break;
                    }
            }

            private void ClickFight(Player p)
            {
                var raids = p.Raids;
                if (Dice.Next(6) == 0) p.Session.Combat.SetStance(RaidFighter.Styles[Dice.Next(3)], (Stance)Dice.Next(3));
                if (raids.IsFighting)
                {
                    if (Dice.Next(9) == 0) Assert.AreEqual(raids.Fighter.Style, raids.UseStyle(RaidFighter.Styles[Dice.Next(3)]) ? raids.Style : raids.Fighter.Style, "the class stays");
                    if (Dice.Next(60) == 0) raids.LeaveFight();
                    return;
                }
                raids.CloseResult();
                string what = Mood.Length > 0 && Dice.Next(6) > 0 ? Mood : new[] { "raid", "giant", "dungeon" }[Dice.Next(3)];
                var boss = what == "giant" ? RaidCatalog.Giant : RaidCatalog.Bosses[0];
                int dice = Dice.Next(100);
                if (what == "dungeon")
                {
                    if (dice < 60) raids.SetReadyForDungeon(true);
                    else if (dice < 65) raids.ChooseDungeon(raids.Dungeons.ElementAt(Dice.Next(raids.Dungeons.Count)).Id);
                    else if (p.Lobby.IsHost) raids.StartDungeon();
                }
                else if (dice < 40) raids.Give(boss, boss.Supplies[Dice.Next(boss.Supplies.Count)].ItemId, Dice.Next(20, 200));
                else if (what == "giant") raids.JoinGiant();
                else if (dice < 70) raids.SetReady(true);
                else if (p.Lobby.IsHost) p.StartRaid();
            }

            /// <summary>For a minute nobody touches anything and the connection is good: whatever was cut off has to find its way again by itself.</summary>
            public void QuietMinute()
            {
                Steam.Calm = true;
                Pass(75);
                foreach (var a in Players.Where(p => p.Session != null && p.InCamp))
                {
                    Player Here(ulong id) => Players.Find(p => p.Id == id && p.Session != null && p.InCamp && a.Lobby.Members.Any(m => m.Id == id) && p.Lobby.Members.Any(m => m.Id == a.Id));
                    Assert.AreEqual("", a.Problem, $"{Name}: {a.Id}, versions");
                    foreach (var gift in a.Session.Requests.Held)
                        Assert.IsFalse(Players.Any(p => Here(p.Id) != null && p.Session.ProfileId == gift.asker), $"{Name}: {a.Id} still holds a gift for someone who is here");
                    if (a.Raids.HeldGifts.Any(g => a.Lobby.Members.Any(m => m.IsHost && Here(m.Id)?.Session.ProfileId == g.camp))) Assert.Fail($"{Name}: {a.Id} still holds supplies for this camp");
                    if (a.Session.Trade.HasPending && a.Trade.Stage == TradeStage.None)
                        Assert.IsNull(Players.Find(p => Here(p.Id) != null && p.Id.ToString() == a.Session.Trade.PendingHost && a.Session.Trade.PendingId.StartsWith("t" + p.Session.ProfileId)), $"{Name}: {a.Id} still waits for the end of a trade");
                    foreach (var old in a.Session.Trade.Aside)
                        Assert.IsNull(Players.Find(p => Here(p.Id) != null && p.Id.ToString() == old.host && old.id.StartsWith("t" + p.Session.ProfileId)), $"{Name}: {a.Id} still waits for the end of an older trade");
                    if (a.Trade.Stage == TradeStage.None) continue;
                    var b = Here(a.Trade.PartnerId);
                    Assert.IsNotNull(b, $"{Name}: {a.Id} trades with someone who is gone");
                    Assert.AreEqual((TradeStage.Open, TradeStage.Open, a.Id), (a.Trade.Stage, b.Trade.Stage, b.Trade.PartnerId), $"{Name}: the window of {a.Id}");
                    Assert.AreEqual(a.Trade.Mine.ToString(), b.Trade.Theirs.ToString(), $"{Name}: what {a.Id} offers is what {b.Id} sees");
                    Assert.AreEqual((a.Trade.MyAlchemy, a.Trade.TheirAlchemy), (b.Trade.TheirAlchemy, b.Trade.MyAlchemy), $"{Name}: the levels in Alchemy, as {a.Id} and {b.Id} see them");
                    Assert.AreEqual(a.Trade.MyAccepted, b.Trade.TheirAccepted, $"{Name}: {a.Id} has accepted, as {b.Id} sees it");
                    Assert.IsFalse(a.Trade.MyAccepted && b.Trade.MyAccepted, $"{Name}: both have accepted and nothing happens");
                }
                foreach (var a in Players.Where(p => p.Session != null && p.InCamp && p.Lobby.IsHost))
                    foreach (var b in Players.Where(p => p != a && p.Session != null && p.InCamp && p.Lobby.Members.Any(m => m.Id == a.Id && m.IsHost)))
                    {
                        Assert.AreEqual(Seats(a), Seats(b), Name + ": seats and what everyone does");
                        Assert.AreEqual(RequestSync.Describe(a.Session.Requests.Own), RequestSync.Describe(b.Requests.Open().Where(o => o.id == a.Id).Select(o => o.request)), Name + ": the board");
                        Assert.AreEqual(RequestSync.Describe(b.Session.Requests.Own), RequestSync.Describe(a.Requests.Open().Where(o => o.id == b.Id).Select(o => o.request)), Name + ": the board");
                    }
                Steam.Calm = false;
            }

            // The end -----------------------------------------------------------------------------------

            private static bool IsHeld(SaveData d) => d.tradePendingId.Length > 0 || d.tradesAside.Count > 0 || d.campHeldGifts.Count > 0 || d.raidHeldGifts.Count > 0;

            /// <summary>Everyone goes home, some by a crash. Then they all meet in every mixture until nothing is held any more, and everything is counted.</summary>
            public void Settle()
            {
                foreach (var p in Players) { if (p.Session == null) continue; if (Dice.Next(3) == 0) p.Crash(); else p.Close(); }
                Pass(30);
                CheckSameOrLess("before the last meetings");
                MeetUntilNothingIsHeld();
                foreach (var p in Players)
                    for (int slot = 0; slot < p.Disk.Count; slot++)
                    {
                        Assert.IsEmpty(p.Disk[slot].tradePendingId, $"{Name}: trade still held by {p.Id}");
                        Assert.IsEmpty(p.Disk[slot].tradesAside, $"{Name}: older trade still held by {p.Id}");
                        Assert.IsEmpty(p.Disk[slot].campHeldGifts, $"{Name}: gift still held by {p.Id}");
                        Assert.IsEmpty(p.Disk[slot].raidHeldGifts, $"{Name}: supplies still held by {p.Id}");
                    }
                CheckCounts();
            }

            /// <summary>Only the profile that decided a trade can settle it, so every profile meets every other one.</summary>
            public void MeetUntilNothingIsHeld()
            {
                Steam.Calm = true;
                for (int round = 0; round < 2 && Disks.Any(IsHeld); round++)
                    foreach (var host in Players)
                        foreach (int hostSlot in Enumerable.Range(0, host.Disk.Count))
                            foreach (int slot in new[] { 0, 1 })
                            {
                                if (!Disks.Any(IsHeld)) continue;
                                foreach (var p in Players) p.Slot = p == host ? hostSlot : Math.Min(slot, p.Disk.Count - 1);
                                Meet(host, Players.Where(p => p != host).ToArray());
                                Pass(25);
                                foreach (var p in Players) p.Close();
                            }
            }

            // Held things may be in two books until both have met, so only what can be used now is counted here.
            private void CheckSameOrLess(string when)
            {
                foreach (string what in Counted)
                {
                    if (RaidCatalog.Giant.Supplies.Any(s => s.ItemId == what)) continue;
                    long usable = Disks.Sum(d => what == "gold" ? d.gold : d.items.Where(e => e.id == what).Sum(e => e.count));
                    Assert.LessOrEqual(usable, before[what] + (Ledger.Change.TryGetValue(what, out long n) ? Math.Max(n, 0) : 0), $"{Name}, {when}: {what}");
                }
            }

            public void CheckCounts()
            {
                foreach (string what in Counted)
                {
                    long now = Total(Disks, what), due = before[what] + (Ledger.Change.TryGetValue(what, out long n) ? n : 0);
                    int perPlayer = RaidCatalog.Giant.Supplies.FirstOrDefault(s => s.ItemId == what).PerPlayer;
                    if (perPlayer > 0)
                    {
                        // The giant takes supplies for two to four players, once for each camp it came to.
                        int camps = Ledger.SuppliedGiants.Count(g => g != OldGiant);
                        Assert.That(due - now, Is.InRange(camps * 2 * perPlayer, camps * 4 * perPlayer), $"{Name}: {what}, {camps} camps");
                        Assert.AreEqual(0, (due - now) % perPlayer, $"{Name}: {what}");
                    }
                    else Assert.AreEqual(due, now, $"{Name}: {what}");
                }
            }

            /// <summary>After all that everyone is in one camp again, and everything works for everybody.</summary>
            /// <summary>Everyone can give a friend something, bring supplies and go on a raid, whatever is still held from before.</summary>
            public void CheckGiftsAndRaids()
            {
                Steam.Calm = true;
                foreach (var p in Players) p.Slot = 0;
                Meet(Players[0], Players.Skip(1).ToArray());
                Pass(20);
                var boss = Players[0].Raids.Chosen;
                for (int i = 0; i < Players.Count; i++)
                {
                    Player a = Players[i], b = Players[(i + 1) % Players.Count];
                    foreach (var old in b.Session.Requests.Own.ToList()) b.Session.Requests.Remove(old.id);
                    Assert.IsTrue(b.Session.Requests.Ask("coal", 5), Name);
                    Pass(12);
                    long had = b.Session.Inventory.Count("coal");
                    a.Session.Inventory.Add("coal", 5);
                    Assert.IsTrue(a.Requests.Give(b.Id, b.Session.Requests.Own.Single().id, 5), $"{Name}: {a.Id} gives to {b.Id}");
                    Pass(12);
                    Assert.AreEqual(had + 5, b.Session.Inventory.Count("coal"), $"{Name}: {a.Id} gave to {b.Id}");
                    foreach (var supply in boss.Supplies)
                    {
                        int part = Math.Min(a.Raids.RoomFor(boss, supply.ItemId), i == Players.Count - 1 ? int.MaxValue : 1);
                        if (part <= 0) continue;
                        int stocked = a.Raids.Stocked(boss, supply.ItemId);
                        a.Session.Inventory.Add(supply.ItemId, part);
                        Assert.IsTrue(a.Raids.Give(boss, supply.ItemId, part), $"{Name}: {a.Id} brings supplies");
                        Pass(3);
                        Assert.AreEqual(stocked + part, a.Raids.Stocked(boss, supply.ItemId), $"{Name}: {a.Id} brought supplies");
                    }
                }
                foreach (var p in Players) Assert.IsTrue(p.Raids.SetReady(true), $"{Name}: {p.Id} goes along: {p.Raids.WhyNotReady(boss)}");
                Pass(3);
                Assert.AreEqual("", Players[0].Raids.WhyNotStart(), Name);
                Players[0].StartRaid();
                Pass(3);
                foreach (var p in Players) Assert.IsTrue(p.Raids.IsFighting, $"{Name}: {p.Id} is in the raid");
                foreach (var p in Players) p.Close();
            }

            public void CheckThatAllWorks()
            {
                Steam.Calm = true;
                foreach (var p in Players) { p.Slot = 0; }
                Meet(Players[0], Players.Skip(1).ToArray());
                for (int i = 0; i < Players.Count; i++) Players[i].Skill = Works[i];
                Pass(20);
                foreach (var p in Players)
                {
                    Assert.AreEqual("", p.Problem, Name);
                    Assert.AreEqual(Players.Count, p.Camp.Players.Count, Name);
                    Assert.AreEqual(Seats(Players[0]), Seats(p), Name + ": seats and what everyone does");
                    Assert.AreEqual(Players.Count - 1, Players.Count(o => o != p && p.Cards.Of(o.Id) != null), Name + ": cards");
                    Assert.AreEqual(Players[0].Raids.Board.camp, p.Raids.Board.camp, Name);
                    p.Lines.Clear();
                }
                foreach (var p in Players) { Assert.IsTrue(p.Chat.Say("good night"), Name); Pass(1); }
                foreach (var p in Players) Assert.AreEqual(Players.Count, p.Lines.Count(l => l.EndsWith("good night")), Name);
                for (int i = 0; i < Players.Count; i++)
                {
                    Player a = Players[i], b = Players[(i + 1) % Players.Count];
                    Pass(31); // a request that came to nothing is not repeated at once
                    Assert.IsTrue(a.Trade.Ask(b.Id), $"{Name}: {a.Id} asks {b.Id}, {a.Trade.Stage}, fights {a.Raids.IsFighting}, held '{a.Session.Trade.PendingId}' by {a.Session.Trade.PendingHost}, profiles {string.Join(" ", Players.Select(p => p.Id + "=" + p.Session.ProfileId))}");
                    Pass(1);
                    b.Trade.Reply(true);
                    Pass(1);
                    Assert.AreEqual((TradeStage.Open, TradeStage.Open), (a.Trade.Stage, b.Trade.Stage),
                        $"{Name}: {a.Id} and {b.Id}; {a.Told.LastOrDefault()}; {b.Told.LastOrDefault()}; held '{b.Session.Trade.PendingId}' by {b.Session.Trade.PendingHost}, fights {b.Raids.IsFighting}");
                    Assert.IsTrue(a.Trade.SetGold(7), Name);
                    Pass(1);
                    Assert.IsTrue(a.Trade.Accept() && b.Trade.Accept(), Name);
                    Pass(1);
                    Assert.AreEqual((TradeStage.None, false, false), (b.Trade.Stage, a.Session.Trade.HasPending, b.Session.Trade.HasPending), Name);
                }
                foreach (var p in Players) p.Close();
            }

            private static string Seats(Player p) => string.Join(" ", p.Camp.Players.Select(x => $"{x.Seat}={x.Id} {x.SkillId} {x.Level}"));
        }

        private static (Ledger ledger, Steam steam) Play(int seed, int players, double minutes, double wild, DateTime start, string mood = "")
        {
            var evening = new Evening(seed, players, start) { Mood = mood };
            if (mood == "giant") evening.WoundTheGiant();
            foreach (var p in evening.Players) p.Start(0);
            evening.Meet(evening.Players[0], evening.Players.Skip(1).ToArray());
            for (int part = 0; part < 6; part++)
            {
                evening.Pass(minutes * 10, () => { foreach (var p in evening.Players) evening.Act(p, wild); });
                evening.QuietMinute();
            }
            evening.Settle();
            evening.CheckThatAllWorks();
            evening.CheckCounts();
            if (mood == "giant") evening.CheckTheGiant();
            CollectionAssert.IsEmpty(evening.Steam.Errors.Distinct(), evening.Name);
            return (evening.Ledger, evening.Steam);
        }

        private static readonly DateTime Saturday = new(2026, 12, 19, 20, 0, 0), SundayNight = new(2026, 12, 20, 23, 54, 0);

        /// <summary>For a long night: NASTY_RUNS=500 plays that many evenings (and NASTY_FIRST the first seed).</summary>
        private static int Number(string name, int otherwise) => int.TryParse(Environment.GetEnvironmentVariable(name), out int n) ? n : otherwise;

        [Test]
        public void WildEveningsMakeAndLoseNothingAndEverythingWorksAfterwards()
        {
            int runs = Number("NASTY_RUNS", 12), first = Number("NASTY_FIRST", 1);
            var sum = new Dictionary<string, long>();
            void Add(string what, long n) => sum[what] = (sum.TryGetValue(what, out long had) ? had : 0) + n;
            var longest = new Dictionary<string, int>();
            var failed = new StringBuilder();
            for (int seed = first; seed < first + runs; seed++)
                try
                {
                    string mood = new[] { "", "raid", "giant", "dungeon" }[seed % 4];
                    var (l, s) = Play(seed, 2 + seed / 4 % 3, 12, mood.Length > 0 ? .25 : seed % 8 == 0 ? .2 : 1, seed % 5 == 0 ? SundayNight : Saturday, mood);
                    Add("trades", l.Trades); Add("paid potions", l.PaidPotions); Add("gifts", l.Gifts); Add("raids", l.Raids); Add("dungeons", l.Dungeons); Add("giants", l.Giants); Add("struck back", l.StruckBack); Add("cut short", l.CutShort);
                    Add("crashes", l.Crashes); Add("chat", l.Chats); Add("breaks", s.Breaks); Add("lost", s.Lost); Add("doubled", s.Doubled);
                    foreach (var pair in s.Sent) longest[pair.Key] = Math.Max(longest.TryGetValue(pair.Key, out int n) ? n : 0, pair.Value.longest);
                }
                catch (Exception e) { failed.AppendLine($"SEED {seed}: {e.Message.Trim()}\n{string.Join("\n", (e.StackTrace ?? "").Split('\n').Where(l => l.Contains("Nasty")).Take(4))}"); }
            Debug.Log($"NASTY {runs} evenings: " + string.Join(", ", sum.Select(p => $"{p.Value} {p.Key}")) + "\nlongest: " + string.Join(", ", longest.OrderByDescending(p => p.Value).Select(p => $"{p.Key} {p.Value}")));
            Assert.IsEmpty(failed.ToString());
            if (runs < 12) return; // too few for a bit of everything
            foreach (string what in new[] { "trades", "paid potions", "gifts", "raids", "dungeons", "giants", "struck back", "crashes", "lost", "doubled" }) Assert.Greater(sum[what], 0, what);
        }

        /// <summary>
        /// Whole fights over a bad line, everyone in another stance, with hits back: what each game saw itself is what the host counted, every side
        /// hears the same end, and the XP comes once, shared as the player stood.
        /// </summary>
        [Test] public void LongFightsInEveryStanceCountOnceAndTheSameForAll() => Cases.Run(this);
        private void LongFightsInEveryStanceCountOnceAndTheSameForAll([Values(2, 3, 4)] int players, [Values("nightmaw", "mirejaw", "dungeon.void_citadel", "dungeon.spiritwood_hollow")] string fight)
        {
            var (evening, boss) = InAFight(players * 31 + fight.Length, players, fight, StanceIn);
            var host = evening.Players[0];
            var before = evening.Players.ToDictionary(p => p, XpOf);
            evening.Pass(6);
            var saw = new Dictionary<Player, double>();
            // What a player wears adds to the XP of the weapon and to that of Defense, not always the same.
            var adds = evening.Players.ToDictionary(p => p, p => (weapon: More(p, p.Raids.Fighter.Style), guard: More(p, "defence")));
            for (int second = 0; second < 1200 && evening.Players.Any(p => p.Raids.IsFighting); second++)
            {
                if (second % 40 == 7) evening.Steam.Break(1, (ulong)evening.Steam.Random.Next(2, players + 1));
                evening.Pass(1, () => { foreach (var p in evening.Players) if (p.Raids.Fighter is { } me) saw[p] = me.Damage; });
            }
            var all = host.Raids.Result;
            Assert.IsTrue(all.Won, $"{evening.Name}: {all.Reason}");
            foreach (var p in evening.Players)
            {
                var result = p.Raids.Result;
                string who = $"{evening.Name}: {p.Id} {StanceIn(p)}";
                Assert.IsFalse(result.CutShort, who);
                Assert.AreEqual(string.Join(" ", all.Group.Select(g => $"{g.player}={g.damage:0}")), string.Join(" ", result.Group.Select(g => $"{g.player}={g.damage:0}")), who);
                Assert.GreaterOrEqual(result.Damage, saw[p] * .97 - 900, $"{who}: all but the last hits. Did {saw[p]:N0}");
                double even = all.Group.Sum(g => g.damage) / boss.HealthPerPlayer;
                Assert.That(even, Is.EqualTo(players).Within(boss.IsDungeon ? 4 : 3).Percent, "together they did the health of the boss and no more"); // the last hit can be larger than what is left, and a dungeon boss has less health
                var paid = CombatSkills.Ids.ToDictionary(id => id, id => result.Xp.Where(x => x.skillId == id).Sum(x => x.xp));
                foreach (string style in RaidFighter.Styles) Assert.AreEqual(paid[style], p.Session.Skills.GetXp(style) - before[p][style], $"{who}: {style}, once");
                long guard = p.Session.Skills.GetXp("defence") - before[p]["defence"];
                if (StanceIn(p) == Stance.Attack) Assert.AreEqual(paid["defence"], guard, who); else Assert.Greater(guard, paid["defence"], who + ": something for every blow withstood");
                if (!boss.IsDungeon) Assert.That(paid["defence"] / (double)RaidFighter.Styles.Sum(s => paid[s]), Is.EqualTo(GuardRules.DefenceXpPercent(StanceIn(p)) * adds[p].guard / (GuardRules.StyleXpPercent(StanceIn(p)) * adds[p].weapon)).Within(1).Percent, who);
                p.Close();
            }
            CollectionAssert.IsEmpty(evening.Steam.Errors.Distinct(), evening.Name);
        }

        /// <summary>
        /// Everyone changes the stance all the time and tries to change the class, somebody leaves and somebody's game dies and comes back: the XP of a raid is shared by the damage
        /// that was done in each stance, to the point, and comes once. Whose game died has no fight any more, and nothing for it.
        /// </summary>
        [Test]
        public void AFightWithChangesLeavingAndACrashPaysWhatWasDoneInEachStance([Values(4, 8)] int seed)
        {
            var (evening, _) = InAFight(seed, 4, "mirejaw", StanceIn);
            Player leaves = evening.Players[1], dies = evening.Players[3];
            var dice = new Random(seed);
            var before = evening.Players.ToDictionary(p => p, XpOf);
            var did = evening.Players.ToDictionary(p => p, _ => new Dictionary<string, double>());
            var had = new Dictionary<Player, double>();
            evening.Pass(6);
            for (int second = 0; second < 1300 && evening.Players.Any(p => p.Session != null && p.Raids.IsFighting); second++)
            {
                if (second == 60) leaves.Raids.LeaveFight();
                if (second == 90) dies.Crash();
                if (second == 100) { dies.Start(0); dies.Lobby.Join(evening.Players[0].Id); }
                foreach (var p in evening.Players.Where(p => p.Session != null && p.Raids.IsFighting))
                {
                    if (dice.Next(15) == 0) p.Session.Combat.SetStance(p.Raids.Fighter.Style, (Stance)dice.Next(3));
                    if (dice.Next(40) == 0) p.Raids.UseStyle(RaidFighter.Styles[dice.Next(3)]);
                }
                evening.Pass(1, () =>
                {
                    foreach (var p in evening.Players.Where(p => p != dies && p.Raids.Fighter != null))
                    {
                        var me = p.Raids.Fighter;
                        double damage = me.Damage - had.GetValueOrDefault(p);
                        had[p] = me.Damage;
                        var stance = p.Session.Combat.StanceOf(me.Style);
                        did[p][me.Style] = did[p].GetValueOrDefault(me.Style) + damage * GuardRules.StyleXpPercent(stance) * More(p, me.Style);
                        did[p]["defence"] = did[p].GetValueOrDefault("defence") + damage * GuardRules.DefenceXpPercent(stance) * More(p, "defence");
                    }
                });
            }
            Assert.IsNull(dies.Raids.Result, "it knows of no fight");
            foreach (var p in evening.Players.Where(p => p != dies))
            {
                var result = p.Raids.Result;
                string who = $"{evening.Name}: {p.Id}";
                Assert.IsTrue(result.Won, who + result.Reason);
                Assert.AreEqual(p == leaves, result.Left, who);
                double all = result.Xp.Sum(x => x.xp), due = did[p].Values.Sum();
                foreach (string id in CombatSkills.Ids)
                {
                    long paid = result.Xp.Where(x => x.skillId == id).Sum(x => x.xp), more = p.Session.Skills.GetXp(id) - before[p][id];
                    Assert.That(paid / all, Is.EqualTo(did[p].GetValueOrDefault(id) / due).Within(.01), $"{who}: {id}"); // the last hits come after the last look
                    if (id != "defence") Assert.AreEqual(paid, more, $"{who}: {id}, once"); else Assert.GreaterOrEqual(more, paid, who);
                }
            }
            foreach (var p in evening.Players) p.Close();
            CollectionAssert.IsEmpty(evening.Steam.Errors.Distinct(), evening.Name);
        }

        /// <summary>The XP goes by what was done in each stance, not by the last one.</summary>
        [Test]
        public void AnotherStanceAtTheLastMomentDoesNotChangeWhatAFightPays([Values("nightmaw", "dungeon.void_citadel")] string fight)
        {
            // Two at this level run out of time now and then, and a lost fight pays something else: only one that is won says something here.
            Evening evening = null;
            bool changed = false;
            for (int seed = 5; seed < 25 && (evening == null || evening.Players.Any(p => !p.Raids.Result.Won)); seed++)
            {
                foreach (var p in evening?.Players ?? new List<Player>()) p.Close();
                (evening, changed) = GuardAtTheEnd(seed, fight);
            }
            Assert.IsTrue(changed);
            foreach (var p in evening.Players)
            {
                var result = p.Raids.Result;
                Assert.IsTrue(result.Won, result.Reason);
                double weapon = result.Xp.Where(x => x.skillId != "defence").Sum(x => x.xp), defence = result.Xp.Where(x => x.skillId == "defence").Sum(x => x.xp);
                Assert.That(defence / weapon, Is.InRange(.3, .5), $"{p.Id}: {defence:N0} for {weapon:N0}, a third as in Attack; in Guard it is four times as much");
                p.Close();
            }
        }

        // Fought in Attack, and all of them change to Guard when the enemy is nearly beaten.
        private static (Evening evening, bool changed) GuardAtTheEnd(int seed, string fight)
        {
            var (evening, _) = InAFight(seed, 2, fight, _ => Stance.Attack);
            bool changed = false;
            for (int second = 0; second < 1200 && evening.Players.Any(p => p.Raids.IsFighting); second++)
            {
                evening.Pass(1);
                var line = evening.Players[0].Raids.Board.fight;
                if (changed || line.health > line.maximum * .04) continue;
                changed = true;
                foreach (var p in evening.Players) foreach (string style in RaidFighter.Styles) p.Session.Combat.SetStance(style, Stance.Guard);
            }
            return (evening, changed);
        }

        // Everyone in one camp, with what the fight needs, and the fight has begun.
        private static (Evening evening, RaidBoss boss) InAFight(int seed, int players, string fight, Func<Player, Stance> stanceOf)
        {
            var evening = new Evening(seed, players, Saturday);
            foreach (var p in evening.Players) p.Start(0);
            var host = evening.Players[0];
            evening.Meet(host, evening.Players.Skip(1).ToArray());
            evening.Pass(15);
            var boss = host.Raids.FindBoss(fight);
            if (boss.IsDungeon) host.Raids.ChooseDungeon(fight);
            else
            {
                host.Raids.Choose(fight);
                foreach (var supply in boss.Supplies)
                {
                    host.Session.Inventory.Add(supply.ItemId, supply.PerPlayer * players);
                    host.Raids.Give(boss, supply.ItemId, supply.PerPlayer * players, true);
                }
            }
            evening.Pass(10);
            foreach (var p in evening.Players)
            {
                foreach (string style in RaidFighter.Styles) p.Session.Combat.SetStance(style, stanceOf(p));
                foreach (string id in CombatSkills.Ids) p.Session.Skills.SetXp(id, XpTable.XpForLevel(98)); // at 99 no XP is counted any more, so the Duskwyrm (99) is not fought here
                if (boss.IsDungeon) DungeonSimulation.Open(p.Session, boss.Dungeon.Id);
                Assert.IsTrue(boss.IsDungeon ? p.Raids.SetReadyForDungeon(true) : p.Raids.SetReady(true), $"{evening.Name}: {(boss.IsDungeon ? p.Raids.WhyNotDungeon(boss) : p.Raids.WhyNotReady(boss))}");
            }
            evening.Pass(10);
            Assert.IsTrue(boss.IsDungeon ? host.Raids.StartDungeon() : host.StartRaid(), evening.Name + host.Raids.WhyNotStart());
            return (evening, boss);
        }

        /// <summary>What the XP of a skill is multiplied by in the fight this player is in.</summary>
        private static double More(Player p, string skill) => 1 + p.Session.Combat.XpBonusElsewhere(skill, p.Raids.Fighter.Style) / 100.0;

        private static Dictionary<string, long> XpOf(Player p) => CombatSkills.Ids.ToDictionary(id => id, id => p.Session.Skills.GetXp(id));

        private static Stance StanceIn(Player p) => (Stance)((p.Id + 1) % 3);
    }
}
