using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Online;
using Pachari.Save;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>
    /// Guests see the host's town and give goods to it: never more than their share, never gold, and whatever breaks on the way, every
    /// piece is either in the guest's bank, held for the host, or counted in the host's town.
    /// </summary>
    public class TownGiftTests
    {
        private static SkillDatabase Db() => AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
        internal const string House = "blacksmith";

        // ---- A small camp on which every message can be lost ----

        internal sealed class Wire : ILobbyService
        {
            public ulong Id;
            public Camp Camp;
            public List<LobbyMember> List = new();
            public LobbyState State { get; set; } = LobbyState.InLobby;
            public string PlatformName => "";
            public string Status => "";
            public bool IsHost => List.Any(m => m.IsLocal && m.IsHost);
            public IReadOnlyList<LobbyMember> Members => List;
            public event Action Changed;
            public event Action<ulong, string> MessageReceived;
            public void Host(string profileName) { }
            public void SetProfileName(string profileName) { }
            public void Leave() { }
            public void OpenInviteDialog() { }
            public void SendToAll(string message) { foreach (var m in List.ToList()) if (!m.IsLocal) SendTo(m.Id, message); }
            public void SendTo(ulong id, string message) => Camp.Mail.Enqueue((Id, id, message));
            public void RaiseChanged() => Changed?.Invoke();
            public void Hear(ulong from, string text) => MessageReceived?.Invoke(from, text);
        }

        internal sealed class Camp
        {
            public readonly List<Player> Here = new();
            public readonly Queue<(ulong from, ulong to, string text)> Mail = new();
            /// <summary>Whether this message gets lost.</summary>
            public Func<string, bool> Lost = _ => false;
            /// <summary>This player still has the game from before arrows were single shots: it says 1 with "who" and "town", and only understands 1.</summary>
            public Player Old;
            public readonly List<string> Said = new();
            /// <summary>This player's game stands still: what comes waits for it.</summary>
            public Player Frozen;
            private readonly List<(ulong from, string text)> unread = new();

            /// <summary>It goes on, with one long frame.</summary>
            public void Wake(float slept, bool messagesFirst)
            {
                var player = Frozen;
                Frozen = null;
                if (!messagesFirst) player.Sync.Tick(slept);
                foreach (var (from, text) in unread) player.Lobby.Hear(from, text);
                unread.Clear();
                if (messagesFirst) player.Sync.Tick(slept);
            }

            public void Update()
            {
                foreach (var player in Here)
                {
                    player.Lobby.List = Here.Select((p, i) => new LobbyMember(p.Id, "P" + p.Id, i == 0, p == player)).ToList();
                    player.Lobby.State = LobbyState.InLobby;
                }
                foreach (var player in Here.ToList()) player.Lobby.RaiseChanged();
            }

            public void Leave(Player player)
            {
                Here.Remove(player);
                player.Lobby.List = new List<LobbyMember>();
                player.Lobby.State = LobbyState.Idle;
                player.Lobby.RaiseChanged();
                Update();
            }

            public void Deliver()
            {
                while (Mail.Count > 0)
                {
                    var (from, to, text) = Mail.Dequeue();
                    Said.Add(text);
                    if (Lost(text)) continue;
                    if (Old != null && (from == Old.Id || to == Old.Id) && (text.StartsWith("build:who|") || text.StartsWith("build:town|")))
                        text = (from == Old.Id ? text.Replace("|2|", "|1|") : text.Replace("|2|", "|9|"));
                    if (Frozen?.Id == to) unread.Add((from, text)); else Here.FirstOrDefault(p => p.Id == to)?.Lobby.Hear(from, text);
                }
            }

            public void Play(float seconds)
            {
                for (float t = 0; t < seconds; t += .5f)
                {
                    foreach (var player in Here.ToList()) if (player != Frozen) player.Sync.Tick(.5f);
                    Deliver();
                }
            }
        }

        /// <summary>One game with its disk: a crash loses everything since the last save.</summary>
        internal sealed class Player
        {
            public ulong Id;
            public Wire Lobby;
            public TownGiftSync Sync;
            public GameSession Session;
            public string Disk;
            public bool DiskFull;
            public readonly List<string> Told = new();

            public bool Save()
            {
                if (DiskFull) return false;
                Disk = JsonUtility.ToJson(Session.ToSaveData(DateTime.UtcNow));
                return true;
            }

            public void Start(Camp camp)
            {
                if (Session == null || Disk != null) Session = Disk == null ? GameSession.CreateNew(0, "P" + Id, DateTime.UtcNow, Db()).WithoutPetLuck() : GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(Disk), Db());
                Session.TownGifts.SaveNow = Save;
                Session.TownGifts.Told += Told.Add;
                Lobby = new Wire { Id = Id, Camp = camp };
                Sync = new TownGiftSync(Lobby);
                Sync.Told += Told.Add;
                Sync.SetSession(Session);
                camp.Here.Add(this);
                camp.Update();
            }

            public void Crash(Camp camp)
            {
                camp.Leave(this);
                Sync.Dispose();
            }

            public HostNeed Need(string item, string building = House) => Sync.Host?.NeedsOf(building).FirstOrDefault(n => n.Item == item);
            public long Held(string item) => Session.TownGifts.Held.Where(g => g.item == item).Sum(g => g.count);
        }

        internal static Player NewPlayer(Camp camp, ulong id)
        {
            var player = new Player { Id = id };
            player.Start(camp);
            return player;
        }

        /// <summary>A host whose blacksmith can go to level 2, and what that asks for first.</summary>
        internal static Player NewHost(Camp camp, out string item, out long count, out int need)
        {
            var host = NewPlayer(camp, 1);
            host.Session.Town.SetLevel(TownConditions.Hall, 2);
            host.Session.Town.SetLevel(House, 1);
            host.Save();
            Assert.IsTrue(TownConditions.MayRise(host.Session, House));
            var needs = host.Session.Town.NextNeeds(House);
            (item, count, need) = (needs[1].ItemId, needs[1].Count, 1);
            return host;
        }

        // ---- The rule: a quarter of the goods and all of the gold come from the host ----

        [Test]
        public void GuestsNeverGiveMoreThanThreeQuartersOfAnyNeedAndNeverGold()
        {
            foreach (var (count, most) in new[] { (1L, 0L), (2, 1), (3, 2), (4, 3), (5, 3), (7, 5), (8, 6), (10, 7), (99, 74), (100, 75), (101, 75), (1_000_000, 750_000) })
                Assert.AreEqual(most, TownState.MostFromGuests(new TownNeed("stone", count)), $"{count}");
            Assert.AreEqual(0, TownState.MostFromGuests(new TownNeed(null, 1000)));
            foreach (var building in TownCatalog.Buildings)
                for (int level = 1; level <= TownCatalog.MaxLevel; level++)
                {
                    var town = new TownState();
                    town.SetLevel(building.Id, level - 1);
                    var needs = town.NextNeeds(building.Id);
                    for (int i = 0; i < needs.Count; i++)
                    {
                        long most = TownState.MostFromGuests(needs[i]);
                        Assert.AreEqual(most, town.GiveFromGuest(building.Id, i, long.MaxValue));
                        Assert.AreEqual(0, town.GiveFromGuest(building.Id, i, 1), "not one more");
                        long own = town.Remaining(building.Id, i);
                        Assert.GreaterOrEqual(own * 100, needs[i].Count * TownState.HostPercent, $"{building.Id} {level} {i}");
                    }
                    Assert.AreEqual(level - 1, town.GetLevel(building.Id), "guests alone finish nothing");
                    for (int i = 0; i < needs.Count; i++) town.Give(building.Id, i, long.MaxValue);
                    Assert.AreEqual(level, town.GetLevel(building.Id));
                    Assert.AreEqual(0, town.GivenByGuests(building.Id, 1), "the next level starts anew");
                }
        }

        [Test]
        public void WhatTheHostGaveFirstLeavesLessForGuests()
        {
            var town = new TownState();
            town.SetLevel(House, 1);
            long count = town.NextNeeds(House)[1].Count, most = TownState.MostFromGuests(town.NextNeeds(House)[1]);
            town.Give(House, 1, count - most);
            Assert.AreEqual(most, town.RoomForGuests(House, 1), "a quarter from the host: the rest may come from guests");
            town.Give(House, 1, 1);
            Assert.AreEqual(most - 1, town.RoomForGuests(House, 1));
            town.GiveFromGuest(House, 1, 2);
            Assert.AreEqual((most - 3, 2L), (town.RoomForGuests(House, 1), town.GivenByGuests(House, 1)));
            Assert.AreEqual(0, town.GiveFromGuest(House, 1, -5));
            Assert.AreEqual(0, town.GiveFromGuest(House, 9, 5));
            Assert.AreEqual(0, town.GiveFromGuest("castle", 0, 5));
        }

        [Test]
        public void TheSharesAreSavedAndAnOldSaveCountsEverythingAsTheHosts()
        {
            var session = GameSession.CreateNew(0, "Host", DateTime.UtcNow, Db());
            session.Town.SetLevel(House, 1);
            session.Town.Give(House, 1, 3);
            session.Town.GiveFromGuest(House, 1, 5);
            var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow)));
            var loaded = GameSession.FromSave(0, data, Db());
            Assert.AreEqual((8L, 5L), (loaded.Town.Given(House, 1), loaded.Town.GivenByGuests(House, 1)));
            data.townDonations = data.townDonations.Select(d => new TownDonationEntry { building = d.building, need = d.need, amount = d.amount, of = d.of }).ToList();
            data.townHeldGifts = null;
            data.townTakenGifts = null;
            loaded = GameSession.FromSave(0, data, Db());
            Assert.AreEqual((8L, 0L), (loaded.Town.Given(House, 1), loaded.Town.GivenByGuests(House, 1)));
        }

        // ---- Giving ----

        [Test]
        public void AGuestSeesTheHostsTownAndWhatItWants()
        {
            var camp = new Camp();
            var host = NewHost(camp, out string item, out long count, out _);
            host.Session.Town.Give(House, 1, 2);
            var guest = NewPlayer(camp, 2);
            camp.Play(12);
            Assert.IsNull(host.Sync.Host, "the host is nobody's guest");
            Assert.AreEqual("P1", guest.Sync.Host.Name);
            foreach (var building in TownCatalog.Buildings) Assert.AreEqual(host.Session.Town.GetLevel(building.Id), guest.Sync.Host.Levels.GetLevel(building.Id), building.Id);
            var need = guest.Need(item);
            Assert.AreEqual((count, 2L, host.Session.Town.RoomForGuests(House, 1)), (need.Count, need.Given, need.Room));
            Assert.AreEqual(0, guest.Need("").Room, "gold is the host's part");
            Assert.IsFalse(guest.Sync.Give(guest.Need(""), 100));
            foreach (var building in TownCatalog.Buildings)
                Assert.AreEqual(!TownConditions.MayRise(host.Session, building.Id), guest.Sync.Host.Waiting.Contains(building.Id), building.Id);
            Assert.AreEqual(0, guest.Session.Town.GetLevel(House), "their own town is not touched");
            camp.Leave(guest);
            Assert.IsNull(guest.Sync.Host);
        }

        [Test]
        public void NothingLeavesTheBankBeforeTheHostSaysYes()
        {
            var camp = new Camp();
            var host = NewHost(camp, out string item, out _, out _);
            var guest = NewPlayer(camp, 2);
            guest.Session.Inventory.Add(item, 5);
            camp.Play(12);
            camp.Lost = text => text.StartsWith("build:ok");
            Assert.IsTrue(guest.Sync.Give(guest.Need(item), 5));
            Assert.IsFalse(guest.Sync.Give(guest.Need(item), 5), "one after the other");
            camp.Play(30);
            Assert.AreEqual((5L, 0L, 0L), (guest.Session.Inventory.Count(item), guest.Held(item), host.Session.Town.Given(House, 1)));
            Assert.IsTrue(guest.Told.Single().Contains("did not answer"));
            Assert.IsFalse(guest.Sync.IsGiving(House, item));

            camp.Lost = _ => false;
            Assert.IsTrue(guest.Sync.Give(guest.Need(item), 5));
            camp.Play(5);
            Assert.AreEqual((0L, 0L, 5L, 5L), (guest.Session.Inventory.Count(item), guest.Held(item), host.Session.Town.Given(House, 1), host.Session.Town.GivenByGuests(House, 1)));
            StringAssert.Contains("P2 gave 5", host.Told.Single());
            StringAssert.Contains("You gave 5", guest.Told.Last());
            Assert.AreEqual(5, guest.Need(item).Given, "and the guest sees it there");
        }

        [Test]
        public void TwoGuestsWhoGiveAtOnceNeverGiveTooMuch()
        {
            var camp = new Camp();
            var host = NewHost(camp, out string item, out long count, out _);
            var one = NewPlayer(camp, 2);
            var two = NewPlayer(camp, 3);
            foreach (var guest in new[] { one, two }) guest.Session.Inventory.Add(item, count);
            camp.Play(12);
            Assert.IsTrue(one.Sync.Give(one.Need(item), count));
            Assert.IsTrue(two.Sync.Give(two.Need(item), count));
            camp.Play(20);
            long most = TownState.MostFromGuests(host.Session.Town.NextNeeds(House)[1]);
            Assert.AreEqual(most, host.Session.Town.Given(House, 1));
            Assert.AreEqual(count * 2, most + one.Session.Inventory.Count(item) + two.Session.Inventory.Count(item) + one.Held(item) + two.Held(item));
            Assert.AreEqual(0, one.Held(item) + two.Held(item));
            Assert.AreEqual(count, two.Session.Inventory.Count(item), "whoever came second keeps theirs");
            Assert.IsTrue(two.Told.Any(t => t.Contains("The rest is up to P1")), string.Join("; ", two.Told));
            Assert.AreEqual(0, one.Need(item).Room);
        }

        [Test]
        public void QuickGiftsDoNotFloodTheCamp()
        {
            var camp = new Camp();
            var host = NewHost(camp, out _, out _, out _);
            var guest = NewPlayer(camp, 2);
            void Frames(int count) { for (int i = 0; i < count; i++) { foreach (var player in camp.Here.ToList()) player.Sync.Tick(1f / 60f); camp.Deliver(); } }
            int Count(string word) => camp.Said.Count(t => t.StartsWith($"build:{word}|2|{host.Session.ProfileId}"));

            // Somebody arrives: the host says who it is when the camp changes and at their first word, not in every frame between.
            Frames(120);
            Assert.That(Count("who"), Is.InRange(1, 2));
            Assert.That(Count("town"), Is.InRange(1, 4));

            var needs = guest.Sync.Host.Needs.Where(n => !n.IsGold && n.Room > 0).Select(n => (n.Building, n.Item)).Take(4).ToList();
            Assert.AreEqual(4, needs.Count);
            foreach (var (_, item) in needs) guest.Session.Inventory.Add(item, 3);
            camp.Said.Clear();
            foreach (var (building, item) in needs)
            {
                Assert.IsTrue(guest.Sync.Give(guest.Need(item, building), 1), item);
                Frames(6);
            }
            Frames(114);
            Assert.AreEqual(4, camp.Said.Count(t => t.StartsWith("build:took")));
            Assert.AreEqual(0, Count("who"), "nobody asked who the host is");
            Assert.That(Count("town"), Is.InRange(1, 3), "all gifts together");
            foreach (var (building, item) in needs) Assert.AreEqual(1, guest.Need(item, building).Given, "and the guest sees them");
            Frames(600);
            Assert.AreEqual(1, Count("who"), "the regular word still goes out");
        }

        [Test]
        public void WhenTheHostFillsItInTheMeantimeTheRestComesBack()
        {
            var camp = new Camp();
            var host = NewHost(camp, out string item, out long count, out _);
            var guest = NewPlayer(camp, 2);
            guest.Session.Inventory.Add(item, 5);
            camp.Play(12);
            camp.Lost = text => { if (text.StartsWith("build:yours")) host.Session.Town.Give(House, 1, count - 2 - host.Session.Town.Given(House, 1)); return false; };
            guest.Sync.Give(guest.Need(item), 5);
            camp.Play(10);
            Assert.AreEqual((3L, 0L, count), (guest.Session.Inventory.Count(item), guest.Held(item), host.Session.Town.Given(House, 1)));
            StringAssert.Contains("3 came back to you", guest.Told.Last());
        }

        [Test]
        public void AGiftForALevelThatIsBuiltByNowComesBackWhole()
        {
            var camp = new Camp();
            var host = NewHost(camp, out string item, out _, out _);
            var guest = NewPlayer(camp, 2);
            guest.Session.Inventory.Add(item, 5);
            camp.Play(12);
            camp.Lost = text => { if (text.StartsWith("build:yours")) host.Session.Town.SetLevel(House, 2); return false; };
            guest.Sync.Give(guest.Need(item), 5);
            camp.Play(10);
            Assert.AreEqual((5L, 0L), (guest.Session.Inventory.Count(item), guest.Held(item)));
            StringAssert.Contains("doesn't need this anymore", guest.Told.Last());
        }

        [Test]
        public void AGiftCanFinishTheLevelOnceTheHostHasDoneTheirPart()
        {
            var camp = new Camp();
            var host = NewHost(camp, out string item, out long count, out _);
            var guest = NewPlayer(camp, 2);
            guest.Session.Inventory.Add(item, count);
            var needs = host.Session.Town.NextNeeds(House);
            for (int i = 0; i < needs.Count; i++) if (i != 1) host.Session.Town.Give(House, i, long.MaxValue);
            host.Session.Town.Give(House, 1, count - TownState.MostFromGuests(needs[1]));
            camp.Play(12);
            guest.Sync.Give(guest.Need(item), count);
            camp.Play(12);
            Assert.AreEqual(2, host.Session.Town.GetLevel(House));
            Assert.AreEqual(2, guest.Sync.Host.Levels.GetLevel(House));
            Assert.AreEqual(count - TownState.MostFromGuests(needs[1]), guest.Session.Inventory.Count(item));
        }

        [Test]
        public void LockedThingsAndRuinsThatWaitTakeNothing()
        {
            var camp = new Camp();
            var host = NewHost(camp, out string item, out _, out _);
            var guest = NewPlayer(camp, 2);
            guest.Session.Inventory.Add(item, 5);
            guest.Session.Inventory.Marks.SetLocked(item, true);
            camp.Play(12);
            Assert.IsFalse(guest.Sync.Give(guest.Need(item), 5));
            host.Session.Town.SetLevel(TownConditions.Hall, 1); // the blacksmith is as high as the hall now
            Assert.AreEqual(0, host.Session.TownGifts.WouldTake(House, 2, item, 5, 0, out string why));
            Assert.AreEqual(TownGifts.Waits, why);
            camp.Play(12);
            Assert.IsNull(guest.Need(item));
            Assert.IsTrue(guest.Sync.Host.Waiting.Contains(House));
        }

        // ---- Lost messages, crashes, coming back ----

        /// <summary>Every kind of message of a gift gets lost once, or for good until the two meet again.</summary>
        [Test]
        public void ALostMessageNeitherLosesNorDoublesAnything()
        {
            foreach (string verb in new[] { "give", "ok", "yours", "took", "done" })
                foreach (bool leaves in new[] { false, true })
                {
                    var camp = new Camp();
                    var host = NewHost(camp, out string item, out _, out _);
                    var guest = NewPlayer(camp, 2);
                    guest.Session.Inventory.Add(item, 5);
                    guest.Save();
                    camp.Play(12);
                    bool lost = false;
                    camp.Lost = text => text.StartsWith("build:" + verb) && (leaves || !lost) && (lost = true);
                    guest.Sync.Give(guest.Need(item), 5);
                    camp.Play(3);
                    Assert.IsTrue(lost, verb);
                    if (leaves)
                    {
                        // The connection breaks here. Both games go on, and later they meet again.
                        camp.Leave(guest);
                        long there = host.Session.Town.Given(House, 1), held = guest.Held(item), bank = guest.Session.Inventory.Count(item);
                        Assert.AreEqual(5, verb == "took" || verb == "done" ? there + bank : held + bank, $"{verb}: nothing is lost");
                        camp.Lost = _ => false;
                        camp.Here.Add(guest);
                        camp.Update();
                    }
                    camp.Play(20);
                    long given = host.Session.Town.Given(House, 1);
                    Assert.AreEqual(5, given + guest.Session.Inventory.Count(item), $"{verb} {leaves}");
                    Assert.AreEqual(0, guest.Held(item), $"{verb} {leaves}");
                    Assert.AreEqual(leaves && verb is "give" or "ok" ? leaves ? 0 : 5 : 5, given, $"{verb} {leaves}: only what the host said yes to and the guest heard");
                }
        }

        /// <summary>Either game dies after any number of messages and starts again from its disk.</summary>
        [Test]
        public void AGameThatDiesAtAnyMomentNeitherLosesNorDoublesAnything()
        {
            foreach (bool hostDies in new[] { false, true })
                for (int after = 1; after <= 6; after++)
                {
                    var camp = new Camp();
                    var host = NewHost(camp, out string item, out _, out _);
                    var guest = NewPlayer(camp, 2);
                    guest.Session.Inventory.Add(item, 5);
                    guest.Save();
                    camp.Play(12);
                    int seen = 0;
                    var gift = new[] { "give", "ok", "yours", "took", "done" };
                    camp.Lost = text => gift.Any(v => text.StartsWith("build:" + v + "|")) && ++seen >= after; // from here on nothing of it arrives
                    guest.Sync.Give(guest.Need(item), 5);
                    camp.Play(2);
                    var dead = hostDies ? host : guest;
                    var alive = hostDies ? guest : host;
                    dead.Crash(camp);
                    camp.Leave(alive);
                    camp.Lost = _ => false;
                    camp.Mail.Clear();
                    if (hostDies) { host.Start(camp); camp.Here.Add(guest); camp.Update(); }
                    else { camp.Here.Add(host); guest.Start(camp); }
                    camp.Play(25);
                    Assert.AreEqual(5, host.Session.Town.Given(House, 1) + guest.Session.Inventory.Count(item) + guest.Held(item), $"host dies: {hostDies}, after {after}");
                    Assert.AreEqual(0, guest.Held(item), $"host dies: {hostDies}, after {after}");
                }
        }

        /// <summary>One of the two games stands still after any number of messages, and goes on where it was. Meanwhile the host's town may be gone from the guest's page.</summary>
        [Test]
        public void AGameThatStandsStillAtAnyMomentNeitherLosesNorDoublesAnything()
        {
            foreach (int nap in new[] { 10, 40, 90 })
                foreach (bool hostSleeps in new[] { false, true })
                    foreach (bool messagesFirst in new[] { false, true })
                        for (int after = 0; after <= 5; after++)
                        {
                            var camp = new Camp();
                            var host = NewHost(camp, out string item, out _, out _);
                            var guest = NewPlayer(camp, 2);
                            guest.Session.Inventory.Add(item, 5);
                            guest.Save();
                            camp.Play(12);
                            var gift = new[] { "give", "ok", "yours", "took", "done" };
                            int seen = 0;
                            void Sleep() => camp.Frozen = hostSleeps ? host : guest;
                            camp.Lost = text => { if (gift.Any(v => text.StartsWith("build:" + v + "|")) && ++seen == after) Sleep(); return false; };
                            guest.Sync.Give(guest.Need(item), 5);
                            if (after == 0) Sleep();
                            string who = $"{(hostSleeps ? "host" : "guest")}, {nap} seconds after {after} messages";
                            for (int second = 0; second < nap; second++)
                            {
                                camp.Play(1);
                                Assert.LessOrEqual(host.Session.Town.Given(House, 1) + guest.Session.Inventory.Count(item), 5, who);
                            }
                            Assert.IsNotNull(camp.Frozen, who);
                            camp.Wake(nap, messagesFirst);
                            camp.Play(25);
                            Assert.AreEqual((5L, 0L), (host.Session.Town.Given(House, 1) + guest.Session.Inventory.Count(item), guest.Held(item)), who);
                        }
        }

        /// <summary>Evenings with everything at once: lost messages, games that die, players who leave and come back, and a host who gives too.</summary>
        [Test]
        public void OnBadEveningsEveryPieceIsStillThere()
        {
            for (int seed = 1; seed <= 25; seed++)
            {
                var random = new System.Random(seed);
                var camp = new Camp();
                var host = NewHost(camp, out string item, out long count, out _);
                host.Session.Inventory.Add(item, 40);
                host.Save();
                var guests = new[] { NewPlayer(camp, 2), NewPlayer(camp, 3) };
                foreach (var guest in guests) { guest.Session.Inventory.Add(item, count); guest.Save(); }
                long all = 40 + count * 2;
                camp.Lost = _ => random.Next(100) < 12;
                for (int step = 0; step < 60; step++)
                {
                    var guest = guests[random.Next(2)];
                    bool here = camp.Here.Contains(guest);
                    switch (random.Next(8))
                    {
                        case 0 when here: guest.Crash(camp); break;
                        case 1 when here: guest.Save(); camp.Leave(guest); break;
                        case 2:
                            host.Crash(camp);
                            var others = camp.Here.ToList();
                            camp.Here.Clear();
                            host.Start(camp);
                            camp.Here.AddRange(others);
                            camp.Update();
                            break;
                        case 3: host.Session.DonateToTown(House, 1, random.Next(1, 4)); host.Save(); break;
                        default: if (!here) guest.Start(camp); else if (guest.Need(item) is { } need) guest.Sync.Give(need, random.Next(1, 60)); break;
                    }
                    camp.Play(random.Next(1, 8) / 2f);
                    Assert.LessOrEqual(host.Session.Town.GivenByGuests(House, 1), TownState.MostFromGuests(host.Session.Town.NextNeeds(House)[1]), $"seed {seed}");
                }
                camp.Lost = _ => false;
                foreach (var guest in guests) if (!camp.Here.Contains(guest)) guest.Start(camp);
                camp.Play(40);
                Assert.AreEqual(0, guests.Sum(g => g.Held(item)), $"seed {seed}: everything has arrived");
                Assert.AreEqual(all, host.Session.Town.Given(House, 1) + host.Session.Inventory.Count(item) + guests.Sum(g => g.Session.Inventory.Count(item)), $"seed {seed}");
                Assert.Greater(host.Session.Town.GivenByGuests(House, 1), 0, $"seed {seed}: and something was given");
            }
        }

        [Test]
        public void AFullDiskOnEitherSideOnlyMakesTheGiftWait()
        {
            var camp = new Camp();
            var host = NewHost(camp, out string item, out _, out _);
            var guest = NewPlayer(camp, 2);
            guest.Session.Inventory.Add(item, 5);
            camp.Play(12);
            guest.DiskFull = true;
            guest.Sync.Give(guest.Need(item), 5);
            camp.Play(6);
            Assert.AreEqual((5L, 0L, 0L), (guest.Session.Inventory.Count(item), guest.Held(item), host.Session.Town.Given(House, 1)));
            guest.DiskFull = false;
            host.DiskFull = true;
            guest.Sync.Give(guest.Need(item), 5);
            camp.Play(20);
            Assert.AreEqual((0L, 5L), (guest.Session.Inventory.Count(item), guest.Held(item)), "no answer before it is saved");
            host.DiskFull = false;
            camp.Play(10);
            Assert.AreEqual((0L, 0L, 5L), (guest.Session.Inventory.Count(item), guest.Held(item), host.Session.Town.Given(House, 1)));
        }

        /// <summary>
        /// After a sleep the profile is opened again from memory, also when it could not be written down (GameManager.PlayTimeAsleep).
        /// The request board keeps its gifts in the same way.
        /// </summary>
        [Test]
        public void AfterASleepNobodyIsToldAboutAGiftThatIsNotOnTheDisk([Values] bool forAWish)
        {
            var session = NewHost(new Camp(), out string item, out _, out _).Session;
            session.AddTestGold(1000);
            Assert.IsTrue(session.Requests.Ask("oak_logs", 5));
            string wish = session.Requests.Own[0].id;
            bool diskFull = true;
            CampTakenGift Receive(GameSession game)
            {
                game.TownGifts.SaveNow = game.Requests.SaveNow = () => !diskFull;
                return forAWish ? game.Requests.Receive("gift1", wish, "oak_logs", 5) : game.TownGifts.Receive("gift1", "P2", House, 2, item, 5);
            }
            Assert.IsNull(Receive(session), "it is not written down");
            var awake = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow))), Db());
            Assert.IsNull(Receive(awake), "it still is not");
            diskFull = false;
            Assert.AreEqual(5, Receive(awake)?.count);
            Assert.AreEqual(5, forAWish ? awake.Inventory.Count("oak_logs") : awake.Town.Given(House, 1), "and it counts once");
        }

        [Test]
        public void AGiftWaitsForItsOwnHostAndGoesToNobodyElse()
        {
            var camp = new Camp();
            var host = NewHost(camp, out string item, out _, out _);
            var guest = NewPlayer(camp, 2);
            guest.Session.Inventory.Add(item, 5);
            camp.Play(12);
            camp.Lost = text => text.StartsWith("build:yours");
            guest.Sync.Give(guest.Need(item), 5);
            camp.Play(3);
            camp.Leave(guest);
            Assert.AreEqual(5, guest.Held(item));
            guest.Save();

            var elsewhere = new Camp();
            var other = NewHost(elsewhere, out _, out _, out _);
            other.Id = 9; other.Lobby.Id = 9;
            guest.Start(elsewhere);
            elsewhere.Play(30);
            Assert.AreEqual((5L, 0L), (guest.Held(item), other.Session.Town.Given(House, 1)));
            elsewhere.Leave(guest);
            guest.Save();

            camp.Lost = _ => false;
            guest.Start(camp);
            camp.Play(20);
            Assert.AreEqual((0L, 5L), (guest.Held(item), host.Session.Town.Given(House, 1)));
        }

        // ---- Other versions, nonsense ----

        [Test]
        public void OldAndNewGamesInOneCampLeaveEachOtherAlone()
        {
            // An old host never says how its town stands.
            var camp = new Camp();
            var host = NewHost(camp, out string item, out _, out _);
            var guest = NewPlayer(camp, 2);
            guest.Session.Inventory.Add(item, 5);
            camp.Lost = text => text.StartsWith("build:town");
            camp.Play(30);
            Assert.IsNull(guest.Sync.Host);
            // One that says it in another way is not understood, and one that says nonsense is not believed.
            foreach (string text in new[] { "build:town|1|abc|inn=1|", "build:town|2|abc", "build:town|2||inn=1|", "build:", "build:yours|a|b|c", "build:took|x|y|z|w", "build:ok|x|y|5", "build:give|x|y|blacksmith|2|stone|x", null, "" })
                guest.Lobby.Hear(1, text);
            Assert.IsNull(guest.Sync.Host);
            guest.Lobby.Hear(1, "build:town|2|abc|inn=99,castle=4,blacksmith=xw|blacksmith*stone*10*20*5,blacksmith*stone*10*2*9,castle*stone*10*1*1,blacksmith**10*0*10,blacksmith*<b>*5*0*5,blacksmith*stone*10*2*6");
            Assert.AreEqual(TownCatalog.MaxLevel, guest.Sync.Host.Levels.GetLevel("inn"));
            CollectionAssert.AreEqual(new[] { "/10/0", "stone/10/6" }, guest.Sync.Host.Needs.Select(n => $"{n.Item}/{n.Count}/{n.Room}"));
            Assert.IsNull(host.Sync.Host);

            // Only the host's word counts, and only for its own gifts.
            guest.Lobby.Hear(7, "build:town|2|zzz|inn=3|");
            Assert.AreEqual("abc", guest.Sync.Host.Profile);
            long before = host.Session.Town.Given(House, 1);
            host.Lobby.Hear(2, $"build:yours|g1|{host.Session.ProfileId}|{House}|2|{item}|99999999999");
            host.Lobby.Hear(2, $"build:yours|g2|{host.Session.ProfileId}|{House}|2|{item}|-4");
            host.Lobby.Hear(2, $"build:yours|g3|somebody|{House}|2|{item}|4");
            Assert.AreEqual(before, host.Session.Town.Given(House, 1));
            host.Lobby.Hear(2, $"build:yours|g4|{host.Session.ProfileId}|{House}|2|{item}|4");
            host.Lobby.Hear(2, $"build:yours|g4|{host.Session.ProfileId}|{House}|2|{item}|4");
            Assert.AreEqual(before + 4, host.Session.Town.Given(House, 1), "the same gift counts once");
        }

        /// <summary>An arrow of the old game is worth ten of the new one, so nothing may be given between the two; and nothing may get lost by that.</summary>
        [Test]
        public void NothingIsGivenBetweenAnOldAndANewGameUntilBothAreNew([Values(false, true)] bool hostIsOld)
        {
            var camp = new Camp();
            var host = NewHost(camp, out string item, out _, out _);
            var guest = NewPlayer(camp, 2);
            guest.Session.Inventory.Add(item, 10);
            camp.Play(12);
            // A gift that was on its way when one of the two got the new game.
            camp.Lost = text => text.StartsWith("build:yours");
            Assert.IsTrue(guest.Sync.Give(guest.Need(item), 4));
            camp.Play(2);
            Assert.AreEqual((6L, 4L), (guest.Session.Inventory.Count(item), guest.Held(item)));
            guest.Save();
            host.Save();
            guest.Crash(camp);
            host.Crash(camp);
            camp.Lost = _ => false;
            host.Start(camp);
            guest.Start(camp);
            camp.Old = hostIsOld ? host : guest;
            camp.Said.Clear();
            camp.Play(60);
            Assert.IsNull(guest.Sync.Host, "the guest sees their own town");
            Assert.IsTrue(guest.Sync.IsWaiting(guest.Session.TownGifts.Held.Single()));
            Assert.AreEqual((6L, 4L, 0L), (guest.Session.Inventory.Count(item), guest.Held(item), host.Session.Town.Given(House, 1)));
            Assert.IsTrue(camp.Said.All(t => t.StartsWith("build:who|") || t.StartsWith("build:town|")), "nothing is offered or handed over");

            // Said all the same: nothing of it counts, and nobody gets an answer.
            camp.Said.Clear();
            string to = host.Session.ProfileId;
            foreach (string text in new[] { $"build:give|x1|{to}|{House}|2|{item}|3", $"build:yours|x2|{to}|{House}|2|{item}|3", "build:done|x2" }) host.Lobby.Hear(2, text);
            string gift = guest.Session.TownGifts.Held.Single().id;
            foreach (string text in new[] { $"build:ok|{gift}|{to}|4", $"build:no|{gift}|{to}|full", $"build:took|{gift}|{to}|4|" }) guest.Lobby.Hear(1, text);
            camp.Deliver();
            Assert.IsEmpty(camp.Said);
            Assert.AreEqual((6L, 4L, 0L), (guest.Session.Inventory.Count(item), guest.Held(item), host.Session.Town.Given(House, 1)));

            // Both have the new game: the gift arrives, once.
            camp.Old = null;
            camp.Play(30);
            Assert.AreEqual((6L, 0L, 4L), (guest.Session.Inventory.Count(item), guest.Held(item), host.Session.Town.Given(House, 1)));
            Assert.IsNotNull(guest.Sync.Host);
        }

        [Test]
        public void AHostWhoFallsSilentOrStepsDownIsNotShownAnyMore()
        {
            var camp = new Camp();
            NewHost(camp, out _, out _, out _);
            var guest = NewPlayer(camp, 2);
            camp.Play(12);
            Assert.IsNotNull(guest.Sync.Host);
            camp.Lost = text => text.StartsWith("build:town");
            camp.Play(TownGiftSync.QuietSeconds + 5);
            Assert.IsNull(guest.Sync.Host);
            camp.Lost = _ => false;
            camp.Play(12);
            Assert.IsNotNull(guest.Sync.Host);
            camp.Leave(camp.Here[0]);
            Assert.IsNull(guest.Sync.Host, "alone, and the own town is back");
        }
    }
}
