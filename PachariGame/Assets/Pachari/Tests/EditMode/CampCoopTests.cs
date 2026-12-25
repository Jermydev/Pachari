using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Camp;
using Pachari.Game;
using Pachari.Online;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>Playing together in a camp: seats, who trains what, shared XP and working together.</summary>
    public partial class CampCoopTests
    {
        /// <summary>A pretend lobby service; a <see cref="Net"/> of them passes messages around.</summary>
        private sealed class FakeLobby : ILobbyService
        {
            public ulong Id;
            public Net Net;
            public List<LobbyMember> List = new();
            public LobbyState State { get; set; } = LobbyState.Idle;
            public string PlatformName => "";
            public string Status => "";
            public bool IsHost => State == LobbyState.InLobby && Net.Order[0] == this;
            public IReadOnlyList<LobbyMember> Members => List;
            public event Action Changed;
            public event Action<ulong, string> MessageReceived;
            public void Host(string profileName) { }
            public void SetProfileName(string profileName) { }
            public void Leave() { }
            public void OpenInviteDialog() { }
            public void SendToAll(string message) { foreach (var m in List) if (!m.IsLocal) SendTo(m.Id, message); }
            public void SendTo(ulong id, string message) => Net.Mail.Enqueue((Id, id, message));
            public void RaiseChanged() => Changed?.Invoke();
            public void Receive(ulong from, string text) => MessageReceived?.Invoke(from, text);
        }

        private sealed class Net
        {
            public readonly List<FakeLobby> Order = new();
            public readonly Queue<(ulong from, ulong to, string text)> Mail = new();
            /// <summary>Joining and leaving delivers nothing by itself: the test does, message by message.</summary>
            public bool Slow;

            public (FakeLobby lobby, CampSync sync) Join(ulong id)
            {
                var lobby = new FakeLobby { Id = id, Net = this };
                var sync = new CampSync(lobby, s => s == "mining" || s == "woodcutting" || s == "melee");
                Order.Add(lobby);
                lobby.State = LobbyState.InLobby;
                Update();
                return (lobby, sync);
            }

            public void Leave(FakeLobby lobby)
            {
                Order.Remove(lobby);
                lobby.State = LobbyState.Idle;
                lobby.List.Clear();
                lobby.RaiseChanged();
                Update();
            }

            private void Update()
            {
                // Each player lists the others in a different order, as Steam may.
                foreach (var me in Order)
                    me.List = Order.OrderBy(o => o != Order[0]).ThenBy(o => o.Id * 7 % 11 + (o == me ? 0ul : 20ul))
                        .Select(o => new LobbyMember(o.Id, "Player " + o.Id, o == Order[0], o == me)).ToList();
                foreach (var me in Order.ToList()) me.RaiseChanged();
                if (!Slow) Deliver();
            }

            public void Deliver()
            {
                while (Mail.Count > 0)
                {
                    var (from, to, text) = Mail.Dequeue();
                    Order.FirstOrDefault(o => o.Id == to)?.Receive(from, text);
                }
            }
        }

        private static string Seats(CampSync sync) => string.Join(" ", sync.Players.Select(p => CampSeats.Tag(p.Seat) + "=" + p.Id));

        private static SkillDatabase Database() => AssetDatabase.LoadAssetAtPath<SkillDatabase>(
            AssetDatabase.GUIDToAssetPath(AssetDatabase.FindAssets("t:SkillDatabase").Single()));

        [Test]
        public void EveryoneSeesTheSameSeatsAndKeepsTheirsWhenSomeoneLeaves()
        {
            var net = new Net();
            var host = net.Join(50);
            var second = net.Join(9);
            var third = net.Join(30);
            var fourth = net.Join(2);
            foreach (var sync in new[] { host.sync, second.sync, third.sync, fourth.sync })
                Assert.AreEqual("P1=50 P2=9 P3=30 P4=2", Seats(sync));

            net.Leave(second.lobby);
            Assert.AreEqual(0, second.sync.Players.Count);
            foreach (var sync in new[] { host.sync, third.sync, fourth.sync })
                Assert.AreEqual("P1=50 P3=30 P4=2", Seats(sync));

            var late = net.Join(77);
            foreach (var sync in new[] { host.sync, third.sync, fourth.sync, late.sync })
                Assert.AreEqual("P1=50 P2=77 P3=30 P4=2", Seats(sync));
        }

        [Test]
        public void SeatedClassUpdatesWithoutChangingTraining()
        {
            var net = new Net();
            var host = net.Join(1);
            host.sync.SetLocalTraining("mining", 42, "magic");
            var guest = net.Join(2);
            CampPlayer Other() => guest.sync.Players.First(p => p.Id == 1);
            Assert.AreEqual("magic", Other().Style);
            host.sync.SetLocalTraining("mining", 42, "ranged");
            net.Deliver();
            Assert.AreEqual("ranged", Other().Style);
            Assert.AreEqual("mining", Other().SkillId);
            Assert.AreEqual(42, Other().Level);
            host.sync.SetLocalTraining("", 0, "melee");
            net.Deliver();
            Assert.AreEqual("melee", Other().Style);
        }

        [Test]
        public void CampmatesSeeWhatAPlayerWearsAlsoWhenTheyJoinLaterOrItIsTakenOff()
        {
            var net = new Net();
            var host = net.Join(1);
            host.sync.SetLocalLook("straw_hat:moss");
            var guest = net.Join(2);
            net.Deliver();
            string Seen() => guest.sync.Players.First(p => p.Id == 1).Look;
            Assert.AreEqual("straw_hat:moss", Seen());
            Assert.AreEqual("", host.sync.Players.First(p => p.Id == 2).Look);
            Assert.AreEqual("straw_hat:moss", host.sync.Players.First(p => p.Id == 1).Look, "their own seat too");
            host.sync.SetLocalLook(new string('x', 500)); // far longer than any real look: ignored
            net.Deliver();
            Assert.AreEqual("straw_hat:moss", Seen());
            host.sync.SetLocalLook("");
            net.Deliver();
            Assert.AreEqual("", Seen());
        }

        [Test]
        public void CampmatesSeeTheTitleAlsoWhenTheyJoinLaterOrItIsTakenOff()
        {
            var net = new Net();
            var host = net.Join(1);
            host.sync.SetLocalTitle("skill.mining|skill.fishing");
            var guest = net.Join(2);
            net.Deliver();
            string Seen() => guest.sync.Players.First(p => p.Id == 1).Title;
            Assert.AreEqual("skill.mining|skill.fishing", Seen());
            Assert.AreEqual("", host.sync.Players.First(p => p.Id == 2).Title);
            host.sync.SetLocalTitle(new string('x', 500)); // far longer than any real choice: ignored
            net.Deliver();
            Assert.AreEqual("skill.mining|skill.fishing", Seen());
            host.sync.SetLocalTitle("");
            net.Deliver();
            Assert.AreEqual("", Seen());
        }

        [Test]
        public void CampmatesSeeTheCompanionAlsoWhenTheyJoinLaterOrItIsTakenAway()
        {
            var net = new Net();
            var host = net.Join(1);
            host.sync.SetLocalPet("farming:1");
            var guest = net.Join(2);
            net.Deliver();
            string Seen() => guest.sync.Players.First(p => p.Id == 1).Pet;
            Assert.AreEqual("farming:1", Seen());
            Assert.AreEqual("farming:1", host.sync.Players.First(p => p.Id == 1).Pet, "their own seat too");
            Assert.AreEqual("", host.sync.Players.First(p => p.Id == 2).Pet, "an older game says nothing about it");
            int changes = 0;
            guest.sync.Changed += () => changes++;
            host.sync.SetLocalPet("farming:2"); // it has grown
            net.Deliver();
            Assert.AreEqual(("farming:2", 1), (Seen(), changes));
            host.sync.SetLocalPet(new string('x', 500)); // far longer than any real one: ignored
            net.Deliver();
            Assert.AreEqual("farming:2", Seen());
            host.sync.SetLocalPet("");
            net.Deliver();
            Assert.AreEqual("", Seen());
            guest.sync.SetLocalPet("mining:3");
            net.Deliver();
            Assert.AreEqual("mining:3", host.sync.Players.First(p => p.Id == 2).Pet);
            net.Leave(guest.lobby);
            Assert.IsFalse(host.sync.Players.Any(p => p.Pet == "mining:3"), "it goes with its player");
        }

        [Test]
        public void EverybodySeesTheTrophiesOfTheHost()
        {
            var net = new Net();
            var host = net.Join(1);
            host.sync.SetLocalTrophies("skill.mining||raid.mirejaw");
            Assert.AreEqual("skill.mining||raid.mirejaw", host.sync.HostTrophies);
            var guest = net.Join(2);
            guest.sync.SetLocalTrophies("skill.fishing||");
            net.Deliver();
            Assert.AreEqual("skill.mining||raid.mirejaw", guest.sync.HostTrophies, "a guest sees those of the camp, also when they come later");
            Assert.AreEqual("skill.mining||raid.mirejaw", host.sync.HostTrophies);
            int changes = 0;
            guest.sync.Changed += () => changes++;
            host.sync.SetLocalTrophies("");
            net.Deliver();
            Assert.AreEqual(("", 1), (guest.sync.HostTrophies, changes));
            host.sync.SetLocalTrophies(new string('x', 500)); // far longer than any real choice: ignored
            net.Deliver();
            Assert.AreEqual("", guest.sync.HostTrophies);
            net.Leave(guest.lobby);
            Assert.AreEqual("", guest.sync.HostTrophies);
        }

        [Test]
        public void PlayersSeeWhatTheOthersTrainAndOnlyTheHostMovesSeats()
        {
            var net = new Net();
            var host = net.Join(1);
            host.sync.SetLocalTraining("woodcutting", 42);
            var guest = net.Join(2); // joined later: still hears what the host was already doing
            string SkillOf(CampSync sync, ulong id) => sync.Players.First(p => p.Id == id).SkillId;
            Assert.AreEqual("woodcutting", SkillOf(guest.sync, 1));

            guest.sync.SetLocalTraining("mining", 7);
            net.Deliver();
            Assert.AreEqual("mining", SkillOf(host.sync, 2));
            Assert.AreEqual(7, host.sync.Players.First(p => p.Id == 2).Level);

            // Nonsense, strangers and a guest handing out seats are ignored.
            host.lobby.Receive(2, "train:not_a_skill");
            host.lobby.Receive(99, "train:woodcutting");
            host.lobby.Receive(2, "seats:2,1,0,0");
            guest.lobby.Receive(1, "seats:1,1,0,0");
            guest.lobby.Receive(1, "seats:hello");
            Assert.AreEqual("mining", SkillOf(host.sync, 2));
            Assert.AreEqual("P1=1 P2=2", Seats(host.sync));
            Assert.AreEqual("P1=1 P2=2", Seats(guest.sync));

            // A player who goes quiet stops counting, and counts again once heard from.
            host.sync.Tick(CampSync.QuietSeconds + 1);
            Assert.AreEqual("", SkillOf(host.sync, 2));
            guest.sync.Tick(CampSync.RepeatSeconds + 1);
            net.Deliver();
            Assert.AreEqual("mining", SkillOf(host.sync, 2));
        }

        private static (string, int)[] Mates(params (string, int)[] mates) => mates;

        private static SkillXpRates.Item Best(SkillDatabase db, string skillId, int level) => SkillXpRates.BestItem(db.Get(skillId), level);

        [Test] public void PineLogsShareWholeXpRoundedUp() => Cases.Run(this);
        [Case(1, 2)]   // half of pine's 4 XP
        [Case(2, 1)]   // a quarter
        [Case(3, 1)]   // a sixth, 0.67, rounded up
        private void PineLogsShareWholeXpRoundedUp(int campmates, int xpEach)
        {
            var db = Database();
            var skills = new PlayerSkills();
            var camp = new CampTraining(skills, db);
            camp.SetCampmates(Mates(("woodcutting", 99), ("herbalism", 99), ("hunting", 99)).Take(campmates).ToArray());
            CollectionAssert.AreEqual(new[] { (xpEach, 3f) }, camp.SharedItems("woodcutting"));

            for (int i = 0; i < 480; i++) // a minute: twenty trees, paid one at a time
            {
                long before = skills.GetXp("woodcutting");
                camp.Tick(0.125f, "mining");
                Assert.That(skills.GetXp("woodcutting") - before, Is.EqualTo(0).Or.EqualTo(xpEach));
            }
            Assert.AreEqual(20 * xpEach, skills.GetXp("woodcutting"));
            Assert.AreEqual(0, skills.GetXp("mining"), "your own skill is paid by your own work");
        }

        [Test]
        public void SharedXpNeedsYouTrainingSomethingElseAndSkipsCombatAndFarming()
        {
            var skills = new PlayerSkills();
            var camp = new CampTraining(skills, Database());
            void Minute(string active) { for (int i = 0; i < 60; i++) camp.Tick(1f, active); }

            Minute("woodcutting"); // alone
            camp.SetCampmates(Mates(("mining", 10), ("melee", 99), ("farming", 99)));
            Minute("");            // idle
            Minute("farming");     // only crops growing
            Minute("mining");      // the same skill: faster instead
            Assert.AreEqual(0, skills.GetXp("mining"));
            Assert.AreEqual(5, camp.SpeedBonusFor("mining"));
            foreach (var none in new[] { "melee", "farming", "woodcutting", "", null }) Assert.AreEqual(0, camp.SpeedBonusFor(none));

            Minute("woodcutting");
            Assert.Greater(skills.GetXp("mining"), 0);
            Assert.AreEqual(0, skills.GetXp("melee"));
            Assert.AreEqual(0, skills.GetXp("farming"));

            camp.SetCampmates(Mates(("mining", 1), ("mining", 1), ("mining", 1)));
            Assert.AreEqual(5, camp.SpeedBonusFor("mining"), "stays 5% however many join in");
            camp.SetCampmates(Mates());
            Assert.AreEqual(0, camp.SpeedBonusFor("mining"));
        }

        [Test]
        public void WorkingTogetherShortensTheActionButNotCropsAndIsNotSaved()
        {
            var db = Database();
            var session = GameSession.CreateNew(0, "Test", DateTime.UtcNow, db);
            var action = db.Get("mining").Actions.First(a => a.RequiredLevel <= 1);
            float alone = session.Runner.DurationFor(action);
            CollectionAssert.IsEmpty(session.SpeedBonusSources("mining"), "a new player alone has no bonus");
            session.Camp.SetCampmates(Mates(("mining", 1), ("farming", 1)));
            Assert.AreEqual(alone * 0.95f, session.Runner.DurationFor(action), 0.001f);
            CollectionAssert.AreEqual(new[] { "campmate" }, session.SpeedBonusSources("mining"));
            var veteran = Player(db, 99);
            CollectionAssert.AreEqual(new[] { "Mastery" }, veteran.SpeedBonusSources("mining"), "alone at 99 it is Mastery, not a campmate");
            Assert.AreEqual(0, veteran.Camp.SpeedBonusFor("mining"));

            var now = DateTime.UtcNow;
            Assert.IsTrue(session.Farming.TryPlant(0, "wheat", now));
            Assert.AreEqual(session.Farming.GetCrop("wheat").GrowthHours, TimeSpan.FromTicks(session.Farming.GetPlot(0).growthDurationTicks).TotalHours, 0.001);
            Assert.AreEqual(0, session.TeachingLevel, "crops teach nobody");

            var loaded = GameSession.FromSave(0, session.ToSaveData(now), db);
            Assert.AreEqual(alone, loaded.Runner.DurationFor(action), 0.001f, "nothing is left of it after a restart");
        }

        // Exploits ---------------------------------------------------------------------------

        /// <summary>Runs real sessions side by side for a while, each hearing what the others do.</summary>
        private static void PlayTogether(int seconds, params GameSession[] sessions)
        {
            for (int second = 0; second < seconds; second++)
            {
                foreach (var me in sessions)
                    me.Camp.SetCampmates(sessions.Where(s => s != me).Select(s => (s.ActiveSkillId, s.TeachingLevel)).ToArray());
                foreach (var me in sessions)
                {
                    me.Camp.Tick(1f, me.ActiveSkillId);
                    me.Runner.Tick(1f);
                }
            }
        }

        private static GameSession Player(SkillDatabase db, int level)
        {
            var session = GameSession.CreateNew(0, "Level " + level, DateTime.UtcNow, db).WithoutPetLuck();
            foreach (var skill in db.Skills) session.Skills.SetXp(skill.Id, XpTable.XpForLevel(level));
            return session;
        }

        [Test]
        public void ALowLevelOnTheCheapestTreeCannotFeedAHighLevel()
        {
            var db = Database();
            var low = Player(db, 1);
            var high = Player(db, 95);
            var pine = db.Get("woodcutting").Actions.Single(a => a.RequiredLevel <= 1);
            var ore = db.Get("mining").Actions.OrderByDescending(a => a.RequiredLevel).First(a => a.RequiredLevel <= 95);
            Assert.IsTrue(low.Runner.TryStart(pine));
            Assert.IsTrue(high.Runner.TryStart(ore));
            long highBefore = high.Skills.GetXp("woodcutting"), lowBefore = low.Skills.GetXp("mining");
            PlayTogether(3600, low, high);

            // Half of the best the low level could do themselves (plus rounding), however good the high level is.
            long highGot = high.Skills.GetXp("woodcutting") - highBefore;
            Assert.That(highGot, Is.InRange(1000, 5 * 3600));
            Assert.Less(highGot, Best(db, "woodcutting", 95).XpPerSecond * 3600 * 0.5 / 100, "nowhere near half of level 95 speed");

            // And the level 1 is not rocketed by level 95 ore.
            Assert.Less(low.Skills.GetXp("mining") - lowBefore, 5 * 3600);
            Assert.Less(low.Skills.GetLevel("mining"), 20);
        }

        [Test] public void ALevel99OnTheCheapestItemTeachesYourBestUnlockedItemInEverySkill() => Cases.Run(this);
        private void ALevel99OnTheCheapestItemTeachesYourBestUnlockedItemInEverySkill([Values(1, 20, 60, 95, 99)] int level)
        {
            var db = Database();
            var taught = new List<string>();
            foreach (var skill in db.Skills.Where(s => CampTraining.IsShared(s.Id)))
            {
                var master = Player(db, 99);
                var rod = skill.EquipmentItems.Where(i => i != null && i.IsFishingRod).OrderBy(i => i.ToolTier).FirstOrDefault();
                if (rod != null) Assert.IsTrue(master.Equipment.Restore(skill.Id, Pachari.Items.EquipmentSlot.Tool, rod.Id, db, 99));
                var cheapest = skill.Actions.OrderBy(a => a.RequiredLevel).First(a => master.Runner.HasTool(a));
                foreach (var ingredient in cheapest.Ingredients) master.Inventory.Add(ingredient.item.Id, 10L * ingredient.quantity);
                Assert.IsTrue(master.Runner.TryStart(cheapest), cheapest.Id);
                Assert.AreEqual(0, master.TeachingLevel, "not until something is finished");
                master.Runner.Tick(master.Runner.CurrentDuration + 0.01);
                Assert.AreEqual(99, master.TeachingLevel);

                var you = Player(db, level);
                you.Camp.SetCampmates(Mates((master.ActiveSkillId, master.TeachingLevel)));
                var best = Best(db, skill.Id, level);
                Assert.IsFalse(best.IsNone, skill.Id);
                CollectionAssert.AreEqual(new[] { ((int)Math.Ceiling(best.Xp / 2 - 1e-6), best.Seconds) }, you.Camp.SharedItems(skill.Id), skill.Id);
                taught.Add(skill.Id);
            }
            Assert.AreEqual(11, taught.Count);
            CollectionAssert.DoesNotContain(taught, "farming");
        }

        [Test]
        public void NoMixOfLevelsSharesMoreThanHalfPlusRounding()
        {
            var db = Database();
            int[] levels = { 1, 10, 34, 35, 60, 80, 95, 99 };
            foreach (var skill in db.Skills.Where(s => CampTraining.IsShared(s.Id)))
                foreach (int own in levels)
                {
                    var skills = new PlayerSkills();
                    skills.SetXp(skill.Id, XpTable.XpForLevel(own));
                    var camp = new CampTraining(skills, db);
                    double best = SkillXpRates.BestItem(skill, own).XpPerSecond;
                    foreach (int a in levels)
                        foreach (int b in levels)
                            foreach (int c in levels)
                            {
                                camp.SetCampmates(Mates((skill.Id, a), (skill.Id, b), (skill.Id, c)));
                                double most = best * 0.5, got = 0;
                                foreach (var (xp, seconds) in camp.SharedItems(skill.Id))
                                {
                                    got += xp / (double)seconds;
                                    most += 1.0 / seconds; // rounding up adds less than 1 XP per item
                                }
                                Assert.LessOrEqual(got, most, $"{skill.Id} {own} with {a}, {b}, {c}");
                            }
                }
        }

        [Test]
        public void ThreeMaxedFriendsCannotPowerLevelANewPlayer()
        {
            var db = Database();
            var helped = new PlayerSkills();
            var camp = new CampTraining(helped, db);
            camp.SetCampmates(Mates(("woodcutting", 99), ("woodcutting", 99), ("woodcutting", 99)));
            // The same time spent chopping alone, at the best tree for the level throughout.
            var alone = new PlayerSkills();
            for (int second = 0; second < 3 * 24 * 3600; second += 3)
            {
                camp.Tick(3f, "mining");
                alone.AddXp("woodcutting", (long)Math.Ceiling(Best(db, "woodcutting", alone.GetLevel("woodcutting")).XpPerSecond * 3));
            }
            Assert.Less(helped.GetXp("woodcutting"), alone.GetXp("woodcutting") * 0.55);
            Assert.Less(helped.GetLevel("woodcutting"), alone.GetLevel("woodcutting"));
            Assert.Greater(helped.GetLevel("woodcutting"), 10);
        }

        [Test]
        public void StartingACraftOverAndOverTeachesNobody()
        {
            var db = Database();
            var cheat = Player(db, 99);
            var friend = Player(db, 1);
            var pine = db.Get("woodcutting").Actions.Single(a => a.RequiredLevel <= 1);
            var dig = db.Get("mining").Actions.First(a => a.RequiredLevel <= 1);
            Assert.IsTrue(friend.Runner.TryStart(dig));
            for (int i = 0; i < 300; i++)
            {
                cheat.Runner.TryStart(pine); // starts over before it can finish
                PlayTogether(2, cheat, friend);
            }
            Assert.AreEqual(0, cheat.Inventory.Count(pine.Item.Id));
            Assert.AreEqual(0, friend.Skills.GetXp("woodcutting"));
            Assert.AreEqual(0, friend.Camp.SpeedBonusFor("woodcutting"));

            PlayTogether(60, cheat, friend); // letting it finish counts
            Assert.Greater(friend.Skills.GetXp("woodcutting"), 0);
        }

        [Test]
        public void HoppingBetweenSkillsEarnsNothingExtraAndMaxedSkillsStayMaxed()
        {
            var db = Database();
            var skills = new PlayerSkills();
            skills.SetXp("hunting", XpTable.MaxXp);
            var camp = new CampTraining(skills, db);
            for (int i = 0; i < 4800; i++) // ten minutes, half of them taught woodcutting
            {
                camp.SetCampmates(i % 2 == 0 ? Mates(("woodcutting", 99)) : Mates(("hunting", 99)));
                camp.Tick(0.125f, i % 3 == 0 ? "mining" : "cooking");
            }
            Assert.AreEqual(100 * 2, skills.GetXp("woodcutting"), "five minutes is a hundred pine trees");
            Assert.AreEqual(XpTable.MaxXp, skills.GetXp("hunting"));
        }

        [Test] public void AMadeUpLevelNeverBeatsYourOwn() => Cases.Run(this);
        [Case("train:woodcutting:99", true)]
        [Case("train:woodcutting:2000000000", true)]
        [Case("train:woodcutting:99999999999999", false)]
        [Case("train:woodcutting:-50", false)]
        [Case("train:woodcutting:1.5", false)]
        [Case("train:woodcutting:lots", false)]
        [Case("train:woodcutting", false)]
        [Case("train:woodcutting:", false)]
        private void AMadeUpLevelNeverBeatsYourOwn(string message, bool teaches)
        {
            var net = new Net();
            var host = net.Join(1);
            net.Join(2);
            host.lobby.Receive(2, message);
            var camp = new CampTraining(new PlayerSkills(), Database());
            camp.SetCampmates(host.sync.Players.Where(p => !p.IsLocal).Select(p => (p.SkillId, p.Level)).ToArray());
            CollectionAssert.AreEqual(teaches ? new[] { (2, 3f) } : new (int, float)[0], camp.SharedItems("woodcutting"));
        }

        [Test]
        public void SeatColoursAreWhiteBlueRedGreen()
        {
            Assert.AreEqual("P1 P2 P3 P4", string.Join(" ", Enumerable.Range(0, CampSeats.Count).Select(CampSeats.Tag)));
            var white = CampSeats.Color(0); var blue = CampSeats.Color(1); var red = CampSeats.Color(2); var green = CampSeats.Color(3);
            Assert.Greater(Math.Min(white.r, Math.Min(white.g, white.b)), 0.9f);
            Assert.Greater(blue.b, Math.Max(blue.r, blue.g));
            Assert.Greater(red.r, Math.Max(red.g, red.b));
            Assert.Greater(green.g, Math.Max(green.r, green.b));
        }

        [Test]
        public void SharedXpNeverCountsRelicsOrOtherOneOffRecipes()
        {
            var db = Database();
            foreach (var skill in db.Skills.Where(s => CampTraining.IsShared(s.Id)))
                foreach (int level in new[] { 5, 25, 50, 75, 99 })
                {
                    // The best of the recipes anyone makes again and again, worked out here by hand.
                    double normal = skill.Actions
                        .Where(a => a != null && a.RequiredLevel <= level && !a.IsOneOff && !a.CatchesFromTool)
                        .Select(a => a.Xp / (double)a.Duration).DefaultIfEmpty(0).Max();
                    double shared = SkillXpRates.BestItem(skill, level).XpPerSecond;
                    if (!skill.Actions.Any(a => a != null && a.CatchesFromTool))
                        Assert.AreEqual(normal, shared, 1e-9, $"{skill.Id} {level}");
                    // A campmate who shares gets at most half of what normal work at that level pays.
                    var own = new PlayerSkills();
                    own.SetXp(skill.Id, XpTable.XpForLevel(level));
                    var camp = new CampTraining(own, db);
                    camp.SetCampmates(Mates((skill.Id, level)));
                    foreach (var (xp, seconds) in camp.SharedItems(skill.Id))
                        Assert.LessOrEqual(xp / (double)seconds, shared * 0.5 + 1.0 / seconds + 1e-9, $"{skill.Id} {level}");
                }
            // The Smithing relics are 20 to 50 times a normal craft: they are the one-offs this is about.
            var relic = db.FindAction("smithing.elite_veinheart");
            Assert.IsTrue(relic.IsOneOff);
            Assert.Less(SkillXpRates.BestItem(db.Get("smithing"), 25).XpPerSecond, relic.Xp / (double)relic.Duration / 10);
        }
    }
}
