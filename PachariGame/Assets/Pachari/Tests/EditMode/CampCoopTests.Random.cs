using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Online;
using Pachari.Save;
using Pachari.Skills;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>
    /// Thousands of short random evenings in a camp: messages are late, come in any order between different senders (never
    /// from the same one, as with Steam) or are lost with a broken connection; players click twice, change their minds,
    /// leave, crash, and open other profiles. Afterwards nothing may have been made or lost. The seeds are fixed: a failure
    /// names its run, and running it again does the same (only the blows inside a raid roll their own dice).
    /// </summary>
    public partial class CampCoopTests
    {
        // Looking the database up takes longer than a whole run.
        private static SkillDatabase db;
        private static SkillDatabase Db => db != null ? db : db = Database();

        private static SaveData Written(GameSession session) => JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow)));

        /// <summary>One player's game and the last save of it on the disk, with one or two profiles.</summary>
        private abstract class Gamer
        {
            public ulong Id;
            public FakeLobby Lobby;
            public readonly List<SaveData> Disk = new();
            public int Slot;
            public GameSession Session;
            public bool Online => Lobby != null && Lobby.State == LobbyState.InLobby;

            /// <summary>What the game does at the moments it saves by itself, and what is left after it died.</summary>
            public bool Save()
            {
                if (Session == null || Broken?.Invoke() == true) return false;
                Disk[Slot] = Written(Session);
                return true;
            }
            /// <summary>Now and then the disk refuses.</summary>
            public Func<bool> Broken;
            public int Refused;
            public void Break(System.Random random) => Broken = () => { if (random.Next(20) > 0) return false; Refused++; return true; };
            public abstract void Start(Net net);
            public abstract void Stop();
            public abstract void Tick(float seconds);

            public void Open(Net net, int slot)
            {
                Slot = slot;
                Session = GameSession.FromSave(slot, Disk[slot], Db);
                Start(net);
            }

            /// <summary>Closing the profile in good order: ends what is open, then saves, as GameManager does.</summary>
            public void Close(Net net)
            {
                Broken = null; // (a game that closes on a full disk is the same as one that died)
                Stop();
                Save();
                Session = null;
                if (Online) net.Leave(Lobby);
            }

            /// <summary>The game dies: only the disk is left.</summary>
            public void Crash(Net net)
            {
                var session = Session;
                Session = null; // nothing is written any more
                if (Online) net.Leave(Lobby);
                Stop();
                Assert.IsNotNull(session);
            }
        }

        /// <summary>A net that hands out messages one at a time, from a random sender.</summary>
        private sealed class Post
        {
            public readonly Net Net = new() { Slow = true };
            public readonly System.Random Random;
            public Post(int seed) => Random = new System.Random(seed);

            public bool DeliverOne()
            {
                if (Net.Mail.Count == 0) return false;
                var mail = Net.Mail.ToList();
                var (from, to, _) = mail[Random.Next(mail.Count)];
                int first = mail.FindIndex(m => m.from == from && m.to == to);
                string text = mail[first].text;
                mail.RemoveAt(first);
                Net.Mail.Clear();
                foreach (var m in mail) Net.Mail.Enqueue(m);
                Net.Order.FirstOrDefault(o => o.Id == to)?.Receive(from, text);
                return true;
            }

            /// <summary>A connection breaks for a moment: what is on its way between two players is lost, though both stay in the camp.</summary>
            public void Lose(ulong from, ulong to)
            {
                var kept = Net.Mail.Where(m => m.from != from || m.to != to).ToList();
                Net.Mail.Clear();
                foreach (var m in kept) Net.Mail.Enqueue(m);
            }

            /// <summary>Steam passes on nothing to or from someone who is not in the camp any more.</summary>
            public void Forget(ulong id)
            {
                var kept = Net.Mail.Where(m => m.to != id && (m.from != id || Random.Next(2) == 0)).ToList();
                Net.Mail.Clear();
                foreach (var m in kept) Net.Mail.Enqueue(m);
            }
        }

        // Trades ----------------------------------------------------------------------------------------

        private sealed class TradeGamer : Gamer
        {
            public TradeSync Sync;
            public int Finished;

            public override void Start(Net net)
            {
                Lobby = net.Join(Id).lobby;
                Sync = new TradeSync(Lobby);
                Sync.Completed += () => { Finished++; Save(); };
                Sync.SaveRequested += () => Save();
                Sync.SaveNow = Save;
                Sync.SetSession(Session, Db);
            }

            public override void Stop() => Sync.SetSession(null, null);
            public override void Tick(float seconds) => Sync.Tick(seconds);
        }

        private static void Count(Dictionary<string, long> all, string id, long n) => all[id] = (all.TryGetValue(id, out long had) ? had : 0) + n;

        /// <summary>The same as <see cref="Everything"/>, read from the saves without loading them, which takes most of the time of a run.</summary>
        private static Dictionary<string, long> Saved(IEnumerable<SaveData> saves)
        {
            var all = new Dictionary<string, long>();
            foreach (var data in saves)
            {
                Count(all, "gold", data.gold + data.tradeHeldGold + data.tradePendingGold + data.tradePendingFee + data.tradesAside.Sum(h => h.gold + h.fee));
                foreach (var item in data.items.Concat(data.tradeHeldItems).Concat(data.tradePendingItems)) Count(all, item.id, item.count);
                foreach (var held in data.tradesAside) foreach (var item in held.items) Count(all, item.id, item.count);
            }
            return all;
        }

        /// <summary>Everything in these saves, held things included. Gold is listed as an item.</summary>
        private static Dictionary<string, long> Everything(IEnumerable<SaveData> saves)
        {
            var all = new Dictionary<string, long>();
            foreach (var data in saves)
            {
                var session = GameSession.FromSave(0, data, Db);
                Count(all, "gold", session.Gold + session.Trade.OfferedGold + session.Trade.FeeGold);
                foreach (var pair in session.Inventory.All) Count(all, pair.Key, pair.Value);
                foreach (var pair in session.Trade.OfferedItems) Count(all, pair.Key, pair.Value);
                foreach (var pair in session.Trade.Waiting) Count(all, pair.Key, pair.Value);
                foreach (var held in session.Trade.Aside)
                {
                    Count(all, "gold", held.gold + held.fee);
                    foreach (var item in held.items) Count(all, item.id, item.count);
                }
            }
            return all;
        }

        private static SaveData TraderSave(string name)
        {
            var session = GameSession.CreateNew(0, name, DateTime.UtcNow, Db);
            session.AddTestGold(10_000);
            session.Inventory.AddSilently(Bar, 100);
            session.Inventory.AddSilently(Coal, 100);
            return Written(session);
        }

        [Test]
        public void RandomTradesNeverMakeOrLoseAnything()
        {
            const int runs = 2000;
            var fresh = new[] { TraderSave("A"), TraderSave("A2"), TraderSave("B") };
            var before = Everything(fresh);
            CollectionAssert.AreEquivalent(before, Saved(fresh));
            int refused = 0, finished = 0, crashes = 0, switches = 0, held = 0, oneSided = 0;
            for (int run = 0; run < runs; run++)
            {
                var post = new Post(1000 + run);
                var (net, random) = (post.Net, post.Random);
                TradeGamer host = new() { Id = 1 }, guest = new() { Id = 2 };
                host.Disk.AddRange(fresh.Take(2));
                guest.Disk.Add(fresh[2]);
                host.Open(net, 0);
                guest.Open(net, 0);
                var both = new[] { host, guest };
                int steps = random.Next(20, 70);
                bool wild = random.Next(4) > 0; // some runs are calm, so that trades also simply finish
                if (run % 3 == 0) { host.Break(random); guest.Break(random); }
                for (int step = 0; step < steps; step++)
                {
                    var who = both[random.Next(2)];
                    if (who.Session == null) { who.Open(net, who == host && random.Next(3) == 0 ? 1 - who.Slot : who.Slot); continue; }
                    if (!net.Order.Contains(who.Lobby)) { who.Stop(); who.Start(net); continue; }
                    int dice = random.Next(100);
                    if (dice < 50) post.DeliverOne();
                    else if (dice < 96) Click(who, random);
                    else if (!wild) who.Tick(1);
                    else if (dice == 96) { who.Save(); }
                    else if (dice == 97) { crashes++; who.Crash(net); post.Forget(who.Id); }
                    else if (dice == 98)
                    {
                        if (random.Next(2) == 0) { who.Sync.BeforeLeaving(); net.Leave(who.Lobby); }
                        else { if (who == host) switches++; who.Close(net); }
                        post.Forget(who.Id);
                    }
                    else post.Lose(who.Id, 3 - who.Id);
                    // (Not much more: one message arrives every second step, and the last word is said again every 8 seconds.)
                    foreach (var player in both) if (player.Session != null) player.Tick(random.Next(4) == 0 ? 2 : .1f);
                }
                // The evening ends in the same random way for what is on its way; then both come back until all is known.
                if (random.Next(2) == 0) while (post.DeliverOne()) { }
                foreach (var player in both)
                {
                    if (player.Session == null) continue;
                    if (random.Next(3) == 0) player.Crash(net); else player.Close(net);
                }
                static bool IsHeld(SaveData d) => d.tradePendingId.Length > 0 || d.tradesAside.Count > 0;
                if (IsHeld(guest.Disk[0]) || host.Disk.Any(IsHeld)) held++;
                if (host.Finished != guest.Finished) oneSided++; // the host decided it, and only one of them has heard so far
                for (int slot = 0; slot < 2 && host.Disk.Concat(guest.Disk).Any(IsHeld); slot++)
                {
                    var later = new Post(run);
                    host.Open(later.Net, slot);
                    guest.Open(later.Net, 0);
                    for (int i = 0; i < 4; i++) { host.Tick(11); guest.Tick(11); while (later.DeliverOne()) { } }
                    host.Close(later.Net);
                    guest.Close(later.Net);
                }
                refused += host.Refused + guest.Refused;
                string where = $"run {run}";
                var disks = host.Disk.Concat(guest.Disk).ToList();
                foreach (var data in disks) Assert.IsFalse(IsHeld(data), where + ": still held");
                if (disks.SequenceEqual(fresh)) continue;
                var after = Saved(disks);
                if (run % 25 == 0) CollectionAssert.AreEquivalent(Everything(disks), after, where + ": what is loaded is what was saved");
                foreach (string id in before.Keys.Union(after.Keys))
                {
                    long b = before.TryGetValue(id, out long x) ? x : 0, a = after.TryGetValue(id, out x) ? x : 0;
                    if (id != "gold") Assert.AreEqual(b, a, $"{where}: {id}");
                    else Assert.That(a, Is.InRange(b - Fees(disks), b), where + ": gold, less the fees");
                }
                finished += disks.Take(2).Sum(d => d.tradeFinishedIds.Count);
                // (Someone who finished, could not save it and then crashed is told once more, so they count it twice.)
                if (host.Refused + guest.Refused == 0) Assert.AreEqual(host.Finished, guest.Finished, where + ": finished for both or for neither");
            }
            Debug.Log($"{runs} runs: {finished} trades finished, {crashes} crashes, {switches} profiles closed by the host, {held} runs ended with goods held, {refused} saves refused, {oneSided} settled later");
            Assert.Greater(finished, runs / 10);
            Assert.Greater(crashes, runs / 10);
            Assert.Greater(held, runs / 50);
            Assert.Greater(oneSided, 10, "the dangerous moment came up");
        }

        // At most what the fee can be on everything anyone has, for each finished trade.
        private static long Fees(IEnumerable<SaveData> disks)
        {
            long most = TradeRules.Fee(new Dictionary<string, long> { [Bar] = 100, [Coal] = 100 }, Db) + 2;
            return disks.Sum(d => d.tradeFinishedIds.Count) * 2 * most;
        }

        // One thing a player can press now, often twice.
        private static void Click(TradeGamer who, System.Random random)
        {
            var sync = who.Sync;
            for (int times = random.Next(3) == 0 ? 2 : 1; times > 0; times--)
                switch (sync.Stage)
                {
                    case TradeStage.None: sync.Ask(3 - who.Id); break;
                    case TradeStage.Asking: if (random.Next(12) == 0) sync.Cancel(); break;
                    case TradeStage.Asked: sync.Reply(random.Next(12) > 0); break;
                    default:
                        int dice = random.Next(100);
                        if (dice < 60) { if (sync.MyAccepted) { if (random.Next(4) == 0) sync.Unaccept(); } else sync.Accept(); }
                        else if (dice < 78) sync.SetItem(random.Next(2) == 0 ? Bar : Coal, random.Next(0, 60));
                        else if (dice < 88) sync.SetGold(random.Next(0, 3000));
                        else if (dice < 90) sync.Cancel();
                        break;
                }
        }

        // Supplies for raids ----------------------------------------------------------------------------

        private sealed class Supplier : Gamer
        {
            public RaidSync Sync;
            public readonly TestClock Clock = new() { LocalNow = RaidSimulation.ComingSaturday };
            /// <summary>Numbers of the fights that paid this player something.</summary>
            public HashSet<int> Paid;
            public int CutShort;

            public override void Start(Net net)
            {
                var raids = Session.Raids;
                raids.Clock = Clock;
                raids.Mark = new ClockMark(); // the clock of these tests is earlier than the real one
                raids.Settled += () => Save();
                raids.SaveNow = Save;
                int fight = 0;
                raids.FightStarted += () => fight = raids.Fighter.FightId;
                raids.FightEnded += result => { if (result.CutShort) CutShort++; else Paid.Add(fight); };
                Lobby = net.Join(Id).lobby;
                Sync = new RaidSync(Lobby);
                Sync.SetRaids(raids);
            }

            public override void Stop() => Sync.SetRaids(null);
            public override void Tick(float seconds)
            {
                Session.Raids.Tick(seconds);
                Sync.Tick(seconds);
            }
        }

        [Test]
        public void RandomSupplyGiftsAndRaidsNeverMakeOrLoseAnything()
        {
            const int runs = 1500;
            var boss = RaidCatalog.Bosses[0];
            var supplies = boss.Supplies.Select(s => s.ItemId).ToList();
            SaveData Fresh(string name)
            {
                var session = GameSession.CreateNew(0, name, DateTime.UtcNow, Db);
                foreach (string style in RaidFighter.Styles) session.Skills.SetXp(style, XpTable.XpForLevel(boss.MinimumLevel + 5));
                foreach (var supply in boss.Supplies) session.Inventory.Set(supply.ItemId, supply.PerPlayer * 5);
                return Written(session);
            }
            var fresh = new[] { Fresh("A"), Fresh("A2"), Fresh("B") };
            var need = boss.Supplies.ToDictionary(s => s.ItemId, s => (long)s.PerPlayer * 2);
            // Everything of a kind: in banks, held, given to the camps.
            long All(IEnumerable<SaveData> disks, string item) => disks.Sum(d =>
                d.items.Where(e => e.id == item).Sum(e => e.count) + d.tradeHeldItems.Where(e => e.id == item).Sum(e => e.count) +
                d.raidHeldGifts.Where(g => g.item == item).Sum(g => (long)g.count) + d.raidStock.Where(l => l.item == item).Sum(l => (long)l.count) +
                d.raidInUse.stock.Where(l => l.item == item).Sum(l => (long)l.count) +
                // What was won is not part of it: raids give gold, XP, shards and gear, never supplies.
                0L);
            var before = supplies.ToDictionary(i => i, i => All(fresh, i));
            int refused = 0, gifts = 0, crashes = 0, held = 0, raidsUsed = 0, cut = 0, paidRaids = 0;
            for (int run = 0; run < runs; run++)
            {
                var post = new Post(5000 + run);
                var (net, random) = (post.Net, post.Random);
                var paid = new HashSet<int>();
                Supplier host = new() { Id = 1, Paid = paid }, guest = new() { Id = 2, Paid = paid };
                host.Disk.AddRange(fresh.Take(2));
                guest.Disk.Add(fresh[2]);
                host.Open(net, 0);
                guest.Open(net, 0);
                var both = new[] { host, guest };
                bool raiding = run % 3 == 0; // these fill the supplies first and then fight
                if (run % 3 == 1) { host.Break(random); guest.Break(random); }
                if (raiding)
                    foreach (var supply in boss.Supplies) host.Session.Raids.Give(boss, supply.ItemId, supply.PerPlayer * 2);
                int steps = random.Next(20, 60);
                for (int step = 0; step < steps; step++)
                {
                    var who = both[random.Next(2)];
                    if (who.Session == null) { who.Open(net, who == host && random.Next(3) == 0 ? 1 - who.Slot : who.Slot); continue; }
                    if (!net.Order.Contains(who.Lobby)) { who.Stop(); who.Start(net); continue; }
                    var raids = who.Session.Raids;
                    int dice = random.Next(100);
                    if (dice < 50) post.DeliverOne();
                    else if (dice < 94)
                    {
                        for (int times = random.Next(3) == 0 ? 2 : 1; times > 0; times--)
                            if (raids.IsFighting) { if (random.Next(6) == 0) raids.LeaveFight(); }
                            else if (raiding && random.Next(3) > 0) { raids.CloseResult(); raids.SetReady(true); if (who == host) raids.StartRaid(); }
                            else if (raids.Give(boss, supplies[random.Next(supplies.Count)], random.Next(1, 30))) gifts++;
                    }
                    else if (dice < 96) who.Save();
                    else if (dice == 96) { crashes++; who.Crash(net); post.Forget(who.Id); }
                    else if (dice == 97) { net.Leave(who.Lobby); post.Forget(who.Id); }
                    else if (dice == 98) { who.Close(net); post.Forget(who.Id); }
                    else post.Lose(who.Id, 3 - who.Id);
                    float time = random.Next(3) == 0 ? 2 : .5f;
                    foreach (var player in both) if (player.Session != null) player.Tick(time);
                }
                foreach (var player in both)
                {
                    if (player.Session == null) continue;
                    if (random.Next(2) == 0) player.Crash(net); else player.Close(net);
                }
                if (host.Disk.Concat(guest.Disk).Any(d => d.raidHeldGifts.Count > 0)) held++;
                // Each may have hosted: both profiles of the one meet the other in either camp.
                for (int meeting = 0; meeting < 4 && host.Disk.Concat(guest.Disk).Any(d => d.raidHeldGifts.Count > 0); meeting++)
                {
                    var later = new Post(run);
                    if (meeting < 2) host.Open(later.Net, meeting % 2);
                    guest.Open(later.Net, 0);
                    if (meeting >= 2) host.Open(later.Net, meeting % 2);
                    for (int i = 0; i < 5; i++) { host.Tick(6); guest.Tick(6); while (later.DeliverOne()) { } }
                    host.Close(later.Net);
                    guest.Close(later.Net);
                }
                refused += host.Refused + guest.Refused;
                string where = $"run {run}";
                var disks = host.Disk.Concat(guest.Disk).ToList();
                foreach (var data in disks) Assert.IsEmpty(data.raidHeldGifts, where + ": still held");
                // What is gone must be the supplies of whole raids, and at least those that paid someone.
                long used = (before[supplies[0]] - All(disks, supplies[0])) / need[supplies[0]];
                foreach (string item in supplies) Assert.AreEqual(before[item] - used * need[item], All(disks, item), $"{where}: {item}, {used} raids used theirs");
                Assert.GreaterOrEqual(used, paid.Count, where + ": a raid that paid has used its supplies");
                raidsUsed += (int)used;
                paidRaids += paid.Count;
                cut += host.CutShort + guest.CutShort;
            }
            Debug.Log($"{runs} runs: {gifts} gifts, {crashes} crashes, {held} runs ended with a gift held, {refused} saves refused, {raidsUsed} raids used their supplies, {paidRaids} paid, {cut} times a raid was cut short for someone");
            Assert.Greater(gifts, runs);
            Assert.Greater(held, runs / 50);
            Assert.Greater(paidRaids, 10);
            Assert.Greater(cut, 10);
        }
    }
}
