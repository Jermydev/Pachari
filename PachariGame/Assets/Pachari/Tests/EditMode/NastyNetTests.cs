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
using Random = System.Random;

namespace Pachari.Tests
{
    /// <summary>
    /// Evenings in a camp over a connection as bad as a real one can be. This file is the pretend Steam and the pretend
    /// players; the evenings are in NastyNetTests.Evenings.cs.
    /// </summary>
    public partial class NastyNetTests
    {
        private static SkillDatabase db;
        private static SkillDatabase Db => db != null ? db : db = AssetDatabase.LoadAssetAtPath<SkillDatabase>(
            AssetDatabase.GUIDToAssetPath(AssetDatabase.FindAssets("t:SkillDatabase").Single()));

        /// <summary>
        /// Every message takes 50 to 800 ms, each its own time, but never overtakes another one on the same road. Roads stall and
        /// then bring everything at once. A road can break: what is on it is lost, and the last messages may come twice. Who
        /// joined or left reaches every player at their own moment, before or after the messages. A game that died is seen as
        /// gone only after a while.
        /// </summary>
        private sealed class Steam
        {
            private sealed class Room { public ulong Host; public readonly List<ulong> In = new(); public bool Closed; }
            private sealed class Road { public double Last; public int Break; public readonly Queue<string> Delivered = new(); }

            public readonly Random Random;
            public double Now;
            /// <summary>For the calm end of an evening: quick, nothing is lost.</summary>
            public bool Calm;
            public int Lost, Doubled, Breaks;
            public readonly Dictionary<string, (int count, int longest, long letters)> Sent = new();
            public readonly List<string> Errors = new();
            /// <summary>One message in so many comes a second time with something wrong in it; 0 for never.</summary>
            public int Junk;

            /// <summary>To look into one evening: every message as it goes and comes (NASTY_TRACE=file).</summary>
            public Action<string> Trace;

            private readonly SortedDictionary<(double at, long number), Action> events = new();
            private readonly Dictionary<(ulong from, ulong to), Road> roads = new();
            private readonly Dictionary<ulong, Client> alive = new();
            private readonly List<Room> rooms = new();
            private long number;

            public Steam(int seed) => Random = new Random(seed);

            public double Between(double least, double most) => least + Random.NextDouble() * (most - least);
            private double Delay() => Calm ? .05 : Random.Next(8) == 0 ? Between(.3, .8) : Between(.05, .3);

            private void At(double time, Action what) => events.Add((time, ++number), what);

            public void Pass(double seconds)
            {
                Now += seconds;
                while (events.Count > 0)
                {
                    var first = events.First();
                    if (first.Key.at > Now) return;
                    events.Remove(first.Key);
                    first.Value();
                }
            }

            private Road RoadOf(ulong from, ulong to)
            {
                if (!roads.TryGetValue((from, to), out var road)) roads[(from, to)] = road = new Road();
                return road;
            }

            /// <summary>Between these two nothing gets through any more, while both still stand in the camp.</summary>
            public (ulong a, ulong b) Dead;

            private void Send(Client from, ulong to, string text)
            {
                if (Dead == (from.Id, to) || Dead == (to, from.Id)) { Lost++; return; }
                int cut = text.IndexOfAny(new[] { ':', '|' });
                string kind = cut < 0 ? text : text.Substring(0, cut + 1);
                if (text.StartsWith("req:") || text.StartsWith("trade:") || text.StartsWith("chat:")) kind = text.Split('|')[0];
                Sent.TryGetValue(kind, out var so);
                Sent[kind] = (so.count + 1, Math.Max(so.longest, text.Length), so.letters + text.Length);
                if (Junk > 0 && Random.Next(Junk) == 0 && alive.TryGetValue(to, out var victim))
                {
                    string wrong = Spoil(text);
                    At(Now + Delay(), () => { if (!victim.IsDead) victim.Arrive(from.Id, wrong); });
                }

                Trace?.Invoke($"{Now:0.00} {from.Id}>{to} {text}");
                var road = RoadOf(from.Id, to);
                if (!Calm && Random.Next(150) == 0) road.Last = Math.Max(road.Last, Now) + Between(1, 4); // it stalls, then all comes at once
                road.Last = Math.Max(road.Last, Now + Delay());
                int unbroken = road.Break;
                alive.TryGetValue(to, out var target);
                At(road.Last, () =>
                {
                    // Lost with a broken road, or with the game it was sent to.
                    if (road.Break != unbroken || target == null || target.IsDead) { Lost++; Trace?.Invoke($"{Now:0.00} LOST {from.Id}>{to} {text}"); return; }
                    Trace?.Invoke($"{Now:0.00} at {to} from {from.Id}: {text}");
                    road.Delivered.Enqueue(text);
                    if (road.Delivered.Count > 3) road.Delivered.Dequeue();
                    target.Arrive(from.Id, text);
                });
            }

            private static readonly string[] Wrongs = { "", "-1", "0", "99999999999999999999", "2147483647", "-2147483648", "NaN", "1e308", "null", "|", "||||||", ":", ",", "*", "{}", "[]", "\"", "{\"fight\":null}", "x", "\u0000", "💥", "<color=red>", "1", "2" };

            /// <summary>The same message with a piece cut out, put in, doubled or replaced.</summary>
            private string Spoil(string text)
            {
                for (int times = Random.Next(1, 4); times > 0 && text.Length > 0; times--)
                {
                    int at = Random.Next(text.Length), length = Math.Min(Random.Next(1, 12), text.Length - at);
                    string wrong = Wrongs[Random.Next(Wrongs.Length)];
                    switch (Random.Next(6))
                    {
                        case 0: text = text.Substring(0, at); break;
                        case 1: text = text.Remove(at, length); break;
                        case 2: text = text.Insert(at, wrong); break;
                        case 3: text = text.Insert(at, text.Substring(at, length)); break;
                        default:
                            // A whole field, as somebody would who wants to cheat.
                            var parts = text.Split('|', ',', ':');
                            string part = parts[Random.Next(parts.Length)];
                            if (part.Length > 0) text = text.Substring(0, text.IndexOf(part, StringComparison.Ordinal)) + wrong + text.Substring(text.IndexOf(part, StringComparison.Ordinal) + part.Length);
                            break;
                    }
                }
                return text;
            }

            /// <summary>The connection between two players breaks and comes back at once.</summary>
            public void Break(ulong a, ulong b)
            {
                Breaks++;
                foreach (var (from, to) in new[] { (a, b), (b, a) })
                {
                    var road = RoadOf(from, to);
                    road.Break++;
                    var again = road.Delivered.ToList();
                    road.Delivered.Clear();
                    if (Random.Next(2) == 0 || !alive.TryGetValue(to, out var target)) continue;
                    foreach (string text in again.Skip(Random.Next(3)))
                    {
                        road.Last = Math.Max(road.Last, Now + Delay());
                        At(road.Last, () => { if (!target.IsDead) { Doubled++; target.Arrive(from, text); } });
                    }
                }
            }

            private void Tell(Room room, ulong about, bool joined)
            {
                foreach (ulong id in room.In.ToList())
                    if (id != about && alive.TryGetValue(id, out var client))
                        At(Now + Delay(), () => client.HearMember(room, about, joined));
            }

            private void Remove(Room room, ulong id)
            {
                if (!room.In.Remove(id)) return;
                if (id == room.Host) room.Closed = true;
                Tell(room, id, false);
            }

            public bool HasRoom(ulong host) => rooms.Any(r => !r.Closed && r.Host == host && r.In.Count is > 0 and < 4);

            /// <summary>One running game as Steam sees it, with the rules of SteamLobbyService.</summary>
            public sealed class Client : ILobbyService
            {
                private readonly Steam steam;
                private readonly LobbyInbox inbox;
                private readonly List<LobbyMember> members = new();
                private Room room;

                public readonly ulong Id;
                public bool IsDead { get; private set; }
                /// <summary>What this game says is changed on its way out (a game of another version).</summary>
                public Func<string, string> Speaks;
                /// <summary>The game stands still: what comes waits for it.</summary>
                public bool IsFrozen { get; private set; }
                private readonly Queue<Action> unread = new();

                public Client(Steam steam, ulong id)
                {
                    this.steam = steam;
                    Id = id;
                    inbox = new LobbyInbox(m => members.Any(x => x.Id == m), () => MessageReceived, e => steam.Errors.Add($"{Id}: {e}"));
                    steam.alive[id] = this;
                }

                public LobbyState State { get; private set; } = LobbyState.Idle;
                public string PlatformName => "Player " + Id;
                public string Status => "";
                public bool IsHost => State == LobbyState.InLobby && room.Host == Id;
                public IReadOnlyList<LobbyMember> Members => members;
                public event Action Changed;
                public event Action<ulong, string> MessageReceived;
                public void SetProfileName(string profileName) { }
                public void OpenInviteDialog() { }

                private void Raise() { try { Changed?.Invoke(); } catch (Exception e) { steam.Errors.Add($"{Id}: {e}"); } }

                public void Host(string profileName)
                {
                    if (State != LobbyState.Idle) return;
                    Forgotten();
                    steam.rooms.Add(room = new Room { Host = Id });
                    Enter();
                }

                public bool Join(ulong host)
                {
                    var target = steam.rooms.FindLast(r => !r.Closed && r.Host == host && (r.In.Count < 4 || r.In.Contains(Id)));
                    if (State != LobbyState.Idle || target == null) return false;
                    if (!target.In.Contains(Id)) Forgotten();
                    room = target;
                    Enter();
                    return true;
                }

                // A game that died still stands in its old camp until Steam notices; opening or joining another one ends that.
                private void Forgotten() { foreach (var old in steam.rooms.Where(r => r.In.Contains(Id)).ToList()) steam.Remove(old, Id); }

                private void Enter()
                {
                    steam.Trace?.Invoke($"{steam.Now:0.00} {Id} is in the camp of {room.Host}");
                    if (!room.In.Contains(Id)) room.In.Add(Id);
                    State = LobbyState.InLobby;
                    members.Clear();
                    foreach (ulong id in room.In) members.Add(Member(id));
                    Sort();
                    steam.Tell(room, Id, true);
                    Raise();
                    inbox.MembersChanged();
                }

                private LobbyMember Member(ulong id) => new(id, "Player " + id, id == room.Host, id == Id);
                // The host first, the others in an order of one's own.
                private void Sort() => members.Sort((a, b) => a.IsHost != b.IsHost ? b.IsHost.CompareTo(a.IsHost) : (a.Id * 7 % (11 + Id)).CompareTo(b.Id * 7 % (11 + Id)));

                public void HearMember(object from, ulong about, bool joined)
                {
                    if (IsFrozen) { unread.Enqueue(() => HearMember(from, about, joined)); return; }
                    if (IsDead || State != LobbyState.InLobby || from != room) return;
                    if (!joined && about == room.Host) { Leave(); return; } // the camp is the host's
                    bool known = members.Any(m => m.Id == about);
                    // News can be old: what counts is who is in it now.
                    bool here = room.In.Contains(about);
                    if (here && !known) { members.Add(Member(about)); Sort(); }
                    else if (!here && known) members.RemoveAll(m => m.Id == about);
                    Raise();
                    inbox.MembersChanged();
                }

                public void Leave()
                {
                    if (State != LobbyState.InLobby) return;
                    steam.Trace?.Invoke($"{steam.Now:0.00} {Id} leaves");
                    var old = room;
                    room = null;
                    members.Clear();
                    inbox.Clear();
                    State = LobbyState.Idle;
                    Raise();
                    steam.Remove(old, Id);
                }

                /// <summary>The game dies. The others see it 2 to 25 seconds later, unless it is back before.</summary>
                public void Die()
                {
                    IsDead = true;
                    steam.Trace?.Invoke($"{steam.Now:0.00} {Id} DIES");
                    if (steam.alive.TryGetValue(Id, out var now) && now == this) steam.alive.Remove(Id);
                    var old = room;
                    if (old != null)
                        steam.At(steam.Now + steam.Between(2, 25), () => { if (!steam.alive.TryGetValue(Id, out var back) || back.room != old) steam.Remove(old, Id); });
                }

                public void SendToAll(string message) { foreach (var m in members.ToList()) if (!m.IsLocal) SendTo(m.Id, message); }
                public void SendTo(ulong id, string message)
                {
                    if (IsDead || State != LobbyState.InLobby || string.IsNullOrEmpty(message)) return;
                    message = Speaks == null ? message : Speaks(message);
                    if (message != null) steam.Send(this, id, message);
                }
                public void Arrive(ulong from, string text)
                {
                    if (IsFrozen) unread.Enqueue(() => Arrive(from, text));
                    else if (State == LobbyState.InLobby) inbox.Receive(from, text);
                }
                public void Freeze() => IsFrozen = true;
                public void Wake()
                {
                    IsFrozen = false;
                    while (unread.Count > 0) unread.Dequeue()();
                }
                public void Tick(float seconds) => inbox.Tick(seconds);
            }
        }

        private sealed class HandClock : IRaidClock { public DateTime LocalNow { get; set; } }

        /// <summary>What came into the world or left it by the rules: rewards, fees, supplies that were used up.</summary>
        private sealed class Ledger
        {
            public readonly Dictionary<string, long> Change = new();
            public int PaidPotions, Trades, Gifts, Raids, Dungeons, Giants, CutShort, Crashes, Chats, StruckBack;
            /// <summary>Every giant a camp brought the supplies for, and wrote that down.</summary>
            public readonly HashSet<int> SuppliedGiants = new();
            /// <summary>How often each player was paid for a giant.</summary>
            public readonly Dictionary<ulong, int> PaidForGiant = new();
            public void Add(string what, long count) => Change[what] = (Change.TryGetValue(what, out long n) ? n : 0) + count;
        }

        /// <summary>One player: the whole game behind the camp screen, wired as GameManager does it, and the saves on their disk.</summary>
        private sealed class Player
        {
            public readonly ulong Id;
            public readonly List<SaveData> Disk = new();
            public int Slot, Version = VersionSync.Current;
            public bool IsOld; // from before versions, boards, cards and moments
            public Func<string, string> Speaks;
            public TimeSpan ClockOff;
            public GameSession Session;
            public Steam.Client Lobby;
            public TradeSync Trade;
            public RequestSync Requests;
            public CampSync Camp;
            public VersionSync Versions;
            public ChatSync Chat;
            public CardSync Cards;
            private CampGoalSync goals;
            private TownShareSync town;
            private RaidSync raidLink;
            private FindSync finds;
            private MomentSync moments;
            private readonly Steam steam;
            private readonly Ledger ledger;
            private readonly HandClock clock = new();
            private readonly Dictionary<int, (RaidBoss boss, int players)> started = new();
            private readonly HashSet<(int slot, int fight)> paid = new();
            private double hitSoFar, mostASecond;
            /// <summary>Seconds each profile played outside of fights with the camp, now and as its disk knows it: so long its brew has worked.</summary>
            private readonly Dictionary<int, double> worked = new(), workedOnDisk = new();
            private float sinceSave;
            public readonly List<string> Lines = new(), Told = new();
            public string Skill = "";

            public Raids Raids => Session.Raids;
            public bool InCamp => Lobby != null && Lobby.State == LobbyState.InLobby;

            public Player(Steam steam, Ledger ledger, ulong id, params SaveData[] disk)
            {
                this.steam = steam; this.ledger = ledger; Id = id;
                Disk.AddRange(disk);
            }

            public string Problem => Versions?.Problem ?? "";

            /// <summary>Starts the game and opens a profile.</summary>
            public void Start(int slot)
            {
                Lobby = new Steam.Client(steam, Id) { Speaks = Speaks };
                Camp = new CampSync(Lobby, id => Db.Get(id) != null);
                goals = new CampGoalSync(Lobby);
                town = new TownShareSync(Lobby);
                raidLink = new RaidSync(Lobby);
                Trade = new TradeSync(Lobby);
                Chat = new ChatSync(Lobby);
                Chat.LineReceived += line => Lines.Add(line.From + ": " + line.Text);
                finds = new FindSync(Lobby);
                Trade.Completed += () => Save();
                Trade.SaveRequested += () => Save();
                Trade.SaveNow = Save;
                Trade.Notice += Told.Add;
                Trade.WhyClosed = () => Problem;
                if (!IsOld)
                {
                    Requests = new RequestSync(Lobby) { IsMuted = Chat.IsMuted };
                    Requests.Got += (_, _, _) => ledger.Gifts++;
                    Cards = new CardSync(Lobby);
                    moments = new MomentSync(Lobby) { IsMuted = Chat.IsMuted };
                    Versions = new VersionSync(Lobby, Version);
                }
                Open(slot);
            }

            public void Open(int slot)
            {
                Slot = slot;
                var session = GameSession.FromSave(slot, Disk[slot], Db);
                var raids = session.Raids;
                raids.Clock = clock;
                raids.Mark = new ClockMark();
                raids.SaveNow = Save;
                raids.WhyClosed = () => Problem;
                raids.IsTrading = () => Trade.Stage != TradeStage.None;
                raids.Settled += () => Save();
                raids.Told += Told.Add;
                raids.FightStarted += () => { if (Trade.Stage != TradeStage.None) Trade.Cancel(); };
                raids.FightStarted += () =>
                {
                    mostASecond = RaidKit.Of(session.Skills, session.Equipment).MostDamagePerSecond(Db, raids.Fighter.Boss);
                    raids.Fighter.Struck += (strike, _) => { if (strike == RaidStrike.StruckBack) ledger.StruckBack++; };
                };
                raids.FightEnded += result =>
                {
                    if (Session != session) Fail("paid into a closed profile");
                    if (result.CutShort) { ledger.CutShort++; return; }
                    if (!result.Boss.IsGiant && !paid.Add((Slot, raids.Board.fight.id))) Fail("paid twice for one fight");
                    // The last hits can still be on their way. More than that is only missing when the host did not count it.
                    if (!result.Boss.IsGiant && result.Damage < hitSoFar - mostASecond * (OnTheirWay + MayMiss)) Fail($"did {hitSoFar:N0} damage and {result.Damage:N0} counted");
                    if (result.Boss.IsDungeon) ledger.Dungeons++; else if (result.Boss.IsGiant) ledger.Giants++; else ledger.Raids++;
                    if (result.Boss.IsGiant) ledger.PaidForGiant[Id] = (ledger.PaidForGiant.TryGetValue(Id, out int paid) ? paid : 0) + 1;
                    ledger.Add("gold", result.Gold);
                    foreach (var (item, count) in result.Loot) ledger.Add(item.Id, count);
                };
                raids.FightOver += () =>
                {
                    if (!started.Remove(raids.Board.fight.id, out var raid)) return;
                    foreach (var supply in raid.boss.Supplies) ledger.Add(supply.ItemId, -supply.PerPlayer * raid.players);
                };
                session.Trade.TradeFinished += offer =>
                {
                    ledger.Trades++;
                    ledger.Add("gold", -TradeRules.Fee(offer.Items, Db));
                    // Nobody's Alchemy changes on these evenings. (A trade that was cut off is settled later, when what was paid is gone from the window.)
                    long least = TradeRules.LeastGold(offer, session.Skills.GetLevel(Cauldrons.SkillId), Db);
                    if (least == 0 || Trade.Stage != TradeStage.Open) return;
                    if (Trade.Mine.Gold >= least) ledger.PaidPotions++; else Fail($"got {offer} for {Trade.Mine.Gold} instead of {least} gold");
                };
                session.Requests.SaveNow = Save;
                session.Requests.Told += Told.Add;
                Session = session;
                Link(session);
            }

            public bool StartRaid()
            {
                var boss = Raids.Chosen;
                int players = Math.Max(2, Raids.Board.ready.Count);
                if (!Raids.StartRaid()) return false;
                started[Raids.Board.fight.id] = (boss, Raids.Board.fight.fighters.Count);
                Assert.GreaterOrEqual(players, 2);
                return true;
            }

            public bool Save()
            {
                if (Session == null) return false;
                Disk[Slot] = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(Session.ToSaveData(DateTime.UtcNow)));
                workedOnDisk[Slot] = worked.GetValueOrDefault(Slot);
                double brewLeft = BrewSeconds - workedOnDisk[Slot];
                if (brewLeft > 60 && Math.Abs(Disk[Slot].fightBrewSeconds - brewLeft) > 1) Fail($"the brew has {Disk[Slot].fightBrewSeconds:0} s left and should have {brewLeft:0}");
                if (Disk[Slot].raidGiantSupplied) ledger.SuppliedGiants.Add(Disk[Slot].raidGiantId);
                sinceSave = 0;
                return true;
            }

            private void Link(GameSession session)
            {
                goals.SetGoals(session?.Goals);
                town.SetTown(session?.Town);
                raidLink.SetRaids(session?.Raids);
                Trade.SetSession(session, Db);
                Requests?.SetSession(session, Db);
                Cards?.SetSession(session, Db);
                moments?.SetSession(session, Db);
            }

            private double napLeft;
            private float napped;
            private bool readsFirst;
            public bool IsFrozen => napLeft > 0;
            /// <summary>So many seconds of hits may be missing because this player's camp stood still.</summary>
            public double MayMiss;

            /// <summary>The game stands still for so long, and then goes on with one long frame.</summary>
            /// <param name="messagesFirst">Whether it reads what came meanwhile before that frame, or after it. Unity promises neither.</param>
            public void Freeze(double seconds, bool messagesFirst)
            {
                (napLeft, napped, readsFirst) = (seconds, 0, messagesFirst);
                Lobby.Freeze();
                steam.Trace?.Invoke($"{steam.Now:0.00} {Id} STANDS STILL for {seconds}");
            }

            public void Tick(float seconds, DateTime localNow)
            {
                if (Session == null) return;
                if (!IsFrozen) { TickAwake(seconds, localNow); return; }
                napped += seconds;
                if ((napLeft -= seconds) > 0) return;
                steam.Trace?.Invoke($"{steam.Now:0.00} {Id} WAKES");
                if (readsFirst) Lobby.Wake();
                if (Session != null && napped < SleepWatch.ShortestSeconds) TickAwake(napped, localNow);
                else if (Session != null)
                {
                    // GameManager.PlayTimeAsleep: the profile is closed and opened again, and the camp stays.
                    clock.LocalNow = localNow + ClockOff;
                    Link(null);
                    Save();
                    Session = null;
                    Open(Slot);
                }
                if (!readsFirst) Lobby.Wake();
            }

            private void TickAwake(float seconds, DateTime localNow)
            {
                clock.LocalNow = localNow + ClockOff;
                Lobby.Tick(seconds);
                string style = Session.CampStyle;
                string skill = Raids.IsFighting ? "" : Skill;
                Camp.SetLocalTraining(skill, skill.Length > 0 ? Session.Skills.GetLevel(skill) : 0, style, Session.Skills.GetLevel(style));
                Camp.Tick(seconds);
                goals.Tick(seconds);
                town.Tick(seconds);
                Versions?.Tick(seconds);
                Raids.Tick(seconds);
                hitSoFar = Raids.Fighter?.Damage ?? hitSoFar;
                Session.TickAlchemy(seconds, false);
                if (!Raids.IsFighting) worked[Slot] = worked.GetValueOrDefault(Slot) + seconds;
                raidLink.Tick(seconds);
                Trade.Tick(seconds);
                Chat.Tick(seconds);
                finds.Tick(seconds);
                Requests?.Tick(seconds);
                Cards?.Tick(seconds);
                moments?.Tick(seconds);
                Session.Trade.Tick();
                // (Saved at once: the real game writes it within half a minute, but this way the book below always knows.)
                if (Raids.InCamp && Raids.IsHost && Raids.Board.giant.supplied && ledger.SuppliedGiants.Add(Raids.Board.giant.id)) Save();
                if ((sinceSave += seconds) >= 30) Save();
            }

            /// <summary>The profile is closed as GameManager does it: linked off, saved, and out of the camp.</summary>
            public void Close()
            {
                if (Session == null) return;
                Link(null);
                Save();
                Session = null;
                Lobby.Leave();
            }

            /// <summary>The button "Leave camp" or "Close camp".</summary>
            public void LeaveCamp()
            {
                Trade.BeforeLeaving();
                Lobby.Leave();
            }

            /// <summary>The game dies: only the disk is left.</summary>
            public void Crash()
            {
                ledger.Crashes++;
                worked[Slot] = workedOnDisk.GetValueOrDefault(Slot);
                Session = null;
                Lobby.Die();
                Lobby = null;
            }

            /// <summary>So many seconds of hits may be missing in what the host counted.</summary>
            private const double OnTheirWay = 8;
            private void Fail(string what) => steam.Errors.Add($"{Id}: {what}");
        }

        // Counting ------------------------------------------------------------------------------------------

        /// <summary>The things these evenings move around. Nothing else in the game makes or uses them here, except where the ledger says so.</summary>
        private static readonly string[] Counted = new[] { "gold", "iron_bar", "coal", "oak_logs", Royal }
            .Concat(RaidCatalog.Bosses[0].Supplies.Select(s => s.ItemId)).Concat(RaidCatalog.Giant.Supplies.Select(s => s.ItemId)).ToArray();

        /// <summary>Everything of one kind in these saves: in the bank, offered, held, waiting, given, and with the camp.</summary>
        private static long Total(IEnumerable<SaveData> disks, string what) => disks.Sum(d =>
        {
            if (what == "gold") return d.gold + d.tradeHeldGold + d.tradePendingGold + d.tradePendingFee + d.tradesAside.Sum(h => h.gold + h.fee);
            return d.items.Concat(d.tradeHeldItems).Concat(d.tradePendingItems).Concat(d.tradesAside.SelectMany(h => h.items)).Where(e => e.id == what).Sum(e => e.count)
                + d.campHeldGifts.Where(g => g.item == what).Sum(g => (long)g.count) + d.raidHeldGifts.Where(g => g.item == what).Sum(g => (long)g.count)
                + d.raidStock.Concat(d.raidInUse.stock).Where(l => l.item == what).Sum(l => (long)l.count);
        });

        private const string Royal = "royal_health_potion";
        private static readonly double BrewSeconds = BrewCatalog.Of("brew_of_heroes").Seconds * ActiveBrews.MostBottles;

        private static SaveData NewProfile(string name, int level, int alchemy)
        {
            var session = RaidSimulation.Crafted(Db, level);
            session.AddTestGold(50_000);
            session.Skills.SetXp(Cauldrons.SkillId, XpTable.XpForLevel(alchemy));
            for (int i = 0; i < ActiveBrews.MostBottles; i++) session.Brews.Drink(BrewCatalog.Of("brew_of_heroes"));
            foreach (string item in Counted.Skip(1)) session.Inventory.AddSilently(item, 600);
            var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow)));
            data.profileName = name;
            return data;
        }
    }
}
