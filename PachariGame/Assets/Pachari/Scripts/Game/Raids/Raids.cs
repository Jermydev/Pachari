using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>
    /// One profile's raids: the trophies they won and their own part in a fight. The camp they host (supplies, who is
    /// ready, the weekend giant, the fight itself) is in Raids.Host.cs.
    ///
    /// The host decides everything the camp shares and sends it round as a <see cref="RaidBoard"/>; guests ask. Each
    /// player's own game runs their hits, health and potions (<see cref="RaidFighter"/>) and reports the damage.
    /// Pachari.Online.RaidSync carries the messages.
    /// </summary>
    public sealed partial class Raids
    {
        private const float AskAgainSeconds = 3f;

        private readonly GameSession session;
        private readonly SkillDatabase database;
        private readonly Action<long> awardGold;
        private readonly Random random;

        private readonly Dictionary<ulong, string> members = new();
        private ulong hostId, localId;

        private readonly HashSet<string> trophies = new(StringComparer.Ordinal);
        private readonly List<RaidFoughtGiant> foughtGiants = new();
        // The player's state when they last stopped at the giant. After a minute's rest they are fit again.
        private (int health, float pause) wounds;
        private float rest;
        private int xpLevel;
        private double xpPerDamage;
        private string style;
        private int noticedWeekend, settledFight, leftFight, unheardReady;
        // The bosses, dungeons or giant this profile itself said it wants to fight in this camp. The board only knows the
        // player, who may have opened another profile since: that one is not in the fight.
        private readonly HashSet<string> asked = new(StringComparer.Ordinal);
        private double sinceBoard, giantXp;
        private readonly List<RaidHeldGift> heldGifts = new();
        private bool gearChanged;

        public IRaidClock Clock { get; set; } = new SystemRaidClock();

        /// <summary>At least one campmate is in the lobby.</summary>
        public bool InCamp { get; private set; }
        public bool IsHost { get; private set; }
        public int PlayersInCamp => Math.Max(1, members.Count);
        /// <summary>The players in the lobby by id, the local one included; empty outside one.</summary>
        public IReadOnlyDictionary<ulong, string> Members => members;
        /// <summary>The local player's id in messages and on the board.</summary>
        public string LocalKey => localId.ToString();
        /// <summary>Who decides when a fight starts, for the others to read.</summary>
        public string HostName => NameOf(hostId);
        /// <summary>What everyone sees: the host's word, or the player's own book while they are alone.</summary>
        public RaidBoard Board { get; private set; } = new();
        /// <summary>The local player's part in the running fight; null when they are not in one.</summary>
        public RaidFighter Fighter { get; private set; }
        /// <summary>The player is in a fight: their skilling and normal fighting wait.</summary>
        public bool IsFighting => Fighter != null;
        /// <summary>What the last fight came to, until the player closes it.</summary>
        public RaidResult Result { get; private set; }
        public bool IsReady { get; private set; }
        /// <summary>The style the player starts a raid with, or fights with now.</summary>
        public string Style => Fighter?.Style ?? style ?? session.CampStyle;
        /// <summary>A gift is on its way to this camp's host.</summary>
        public bool IsGiving => !DecidesHere && heldGifts.Exists(g => g.camp == Board.camp);

        /// <summary>Raised when something on the raid page changed (not for every hit).</summary>
        public event Action Changed;
        /// <summary>Raids opened this weekend: once, while playing or the first time the profile is opened.</summary>
        public event Action Opened;
        /// <summary>The player's own fight begins, also when they come back to the giant.</summary>
        public event Action FightStarted;
        /// <summary>The player took part in a raid or a giant: once for each, however often they come back to the giant.</summary>
        public event Action<RaidBoss> Joined;
        /// <summary>The player won a raid, or got the reward for a giant: once for each.</summary>
        public event Action<RaidBoss> Won;
        /// <summary>Something went from one player's game to another's, or was paid: both should save now, so a crash can't double or lose it.</summary>
        public event Action Settled;
        /// <summary>Saves and says whether that worked, for what must be on the disk before another player hears of it.</summary>
        public Func<bool> SaveNow { get; set; }
        /// <summary>Says why raids are closed for this camp; empty while they are open.</summary>
        public Func<string> WhyClosed { get; set; }

        private bool SaveFirst()
        {
            if (SaveNow != null) return SaveNow();
            Settled?.Invoke();
            return true;
        }

        // Only a matter between several players: alone nobody can have another version.
        private string ClosedReason => InCamp ? WhyClosed?.Invoke() ?? "" : "";
        public event Action<RaidResult> FightEnded;
        /// <summary>As the host: a fight is over and the board says how. Everyone has to hear it at once, in case the host goes.</summary>
        public event Action FightOver;
        /// <summary>A line for the player: a gift arrived, the host said no.</summary>
        public event Action<string> Told;

        /// <summary>Sends a message of a kind to one player, or to everyone with 0. Set by the lobby link.</summary>
        public Action<ulong, string, object> Send { get; set; }

        public Raids(GameSession session, SkillDatabase database, Action<long> awardGold, Random random = null)
        {
            this.session = session; this.database = database; this.awardGold = awardGold;
            this.random = random ?? new Random();
            session.Equipment.Changed += _ => gearChanged = true;
            // A long fight with the giant gives levels on the way, and the host allows for damage by level.
            session.Skills.XpChanged += (skill, before, now) => { if (before != now) gearChanged = true; };
            RefreshBoard();
        }

        // Camp ----------------------------------------------------------------------------------

        /// <summary>Who is in the camp, the local player included; nobody outside one.</summary>
        public void SetCamp(bool isHost, ulong localPlayer, ulong host, IReadOnlyList<(ulong id, string name)> everyone)
        {
            everyone ??= Array.Empty<(ulong, string)>();
            bool inCamp = everyone.Count >= RaidCatalog.MinimumPlayers;
            bool otherCamp = host != hostId || !inCamp || isHost != IsHost, wasGiving = IsGiving;
            members.Clear();
            foreach (var (id, name) in everyone) members[id] = name;
            (localId, hostId, InCamp, IsHost) = (localPlayer, host, inCamp, inCamp && isHost);

            UpdateHostedCamp(isHost || everyone.Count == 0);
            if (otherCamp)
            {
                if (wasGiving) Told?.Invoke("The camp closed before it answered. The supplies you gave are held until you meet again.");
                IsReady = false;
                asked.Clear();
                ForgetDungeon();
                // As a guest the fight went with the host: no reward, no loss.
                if (Fighter != null && battle == null) CutShort("The camp has closed, so the fight is over. You lost nothing.");
                if (!DecidesHere) Board = new RaidBoard(); // the new host tells
            }
            if (DecidesHere) RefreshBoard();
            Changed?.Invoke();
        }

        /// <summary>The player's own book counts: they host the camp, or are alone.</summary>
        private bool DecidesHere => IsHost || !InCamp;

        private string NameOf(ulong id) =>
            members.TryGetValue(id, out string name) && !string.IsNullOrWhiteSpace(name) ? name
            : id == localId ? session.ProfileName : "Player";

        // Time ----------------------------------------------------------------------------------

        /// <summary>The latest time seen on the clock: weekends and giants go by it, so a clock put back changes nothing.</summary>
        public ClockMark Mark { get; set; } = new();
        private DateTime LocalNow => Mark.ObserveLocal(Clock.LocalNow);

        /// <summary>Whether raids are open, by the host's clock.</summary>
        public bool IsOpen => Board.open;

        /// <summary>Until the raids open or close, counted on from the host's last word.</summary>
        public TimeSpan UntilChange => TimeSpan.FromSeconds(Math.Max(0, Board.untilChange - sinceBoard));

        public void Tick(float deltaSeconds)
        {
            if (deltaSeconds <= 0) return;
            sinceBoard += deltaSeconds;
            NoticeOpening();
            if (DecidesHere) TickHost(deltaSeconds);
            TickFight(deltaSeconds);
            TickHeldGifts(deltaSeconds);
            TickDungeon(deltaSeconds);
            if (!gearChanged) return;
            gearChanged = false;
            if (IsReadyForDungeon) TellDungeon();
            // The host goes by the gear worn now.
            if (IsReady) TellReady();
            else if (Fighter != null) Tell("gear", Card(Fighter.Boss.Id, true), HearGear);
        }

        private void NoticeOpening()
        {
            if (!RaidCalendar.IsOpen(LocalNow)) return;
            int weekend = RaidCalendar.WeekendOf(LocalNow);
            if (weekend <= noticedWeekend) return;
            noticedWeekend = weekend;
            Opened?.Invoke();
        }

        /// <summary>To the host, or straight into the own book when that is the player.</summary>
        private void Tell<T>(string kind, T message, Action<ulong, T> hear)
        {
            if (DecidesHere) hear(localId, message);
            else Send?.Invoke(hostId, kind, message);
        }

        // Getting ready -------------------------------------------------------------------------

        public RaidBoss Chosen => RaidCatalog.Find(Board.boss) ?? RaidCatalog.Bosses[0];
        /// <summary>The player's highest fighting style: raids go by this level.</summary>
        public int BestLevel => session.Combat.BestStyleLevel;

        /// <summary>Whether the player has a weapon for this style.</summary>
        public bool CanUse(string styleId) => session.Combat.CanFightWith(styleId);

        /// <summary>Changing to this style in the fight that runs would let one blow take all health: the page asks first.</summary>
        public bool IsRiskyChange(string styleId) =>
            Fighter is { IsDown: false } && Fighter.Style != styleId && CanUse(styleId) && session.Combat.CanBeCrushed(Fighter.Boss, styleId);

        /// <summary>The style to change to for more damage: the one the boss is weak to, but never one in which a blow can take all health. Null when there is none.</summary>
        public string AdvisedStyle(RaidBoss boss, string weak) =>
            weak != null && weak != Style && CanUse(weak) && !session.Combat.CanBeCrushed(boss, weak) ? weak : null;

        /// <summary>Picks the style to start with, or changes style in the fight.</summary>
        public bool UseStyle(string styleId)
        {
            if (Array.IndexOf(RaidFighter.Styles, styleId) < 0 || !CanUse(styleId)) return false;
            if (Fighter != null && Fighter.Style != styleId && !Fighter.SwitchTo(styleId)) return false;
            style = styleId;
            Changed?.Invoke();
            return true;
        }

        private const string NeedsCompany = "Raids need 2 to 4 players in the camp. Nobody can beat these bosses alone.";
        private const string InTheTower = "You are in the Endless Tower. Leave it first.";
        private const string OnlyWeekends = "Raids are open on Saturday and Sunday.";

        /// <summary>Why the player can't go along to this boss now; empty when they can.</summary>
        public string WhyNotReady(RaidBoss boss)
        {
            if (!InCamp) return NeedsCompany;
            if (ClosedReason.Length > 0) return ClosedReason;
            if (!IsOpen) return OnlyWeekends;
            if (Fighter != null) return "You are in a fight.";
            if (session.Tower.IsRunning) return InTheTower;
            return BestLevel >= boss.MinimumLevel ? ""
                : $"You need level {boss.MinimumLevel} in Melee, Ranged or Magic. Your best is {BestLevel}.";
        }

        /// <summary>Says the player wants to go along (or not any more).</summary>
        public bool SetReady(bool value)
        {
            if (value == IsReady) return true;
            if (value && WhyNotReady(Chosen).Length > 0) return false;
            IsReady = value;
            if (value) asked.Add(Chosen.Id);
            TellReady();
            Changed?.Invoke();
            return true;
        }

        private void TellReady() => Tell("ready", Card(Board.boss, IsReady), HearReady);

        private RaidReadyMessage Card(string boss, bool ready) => new()
        {
            boss = boss, ready = ready, style = Style, kit = RaidKit.Of(session.Skills, session.Equipment)
        };

        // Supplies, as a giver --------------------------------------------------------------------

        /// <summary>
        /// Gives to the camp from the player's own bank. The items leave it at once and are held, saved, until the host says
        /// how many it took; the rest comes back. That way a game that dies in between can neither double nor lose them.
        /// </summary>
        /// <param name="alsoInUse">The player said yes to giving the potions or arrows in their slot.</param>
        public bool Give(RaidBoss boss, string itemId, int count, bool alsoInUse = false)
        {
            if (session.Inventory.IsLocked(itemId)) { Told?.Invoke(TradeRules.LockedMessage(database.FindItem(itemId)?.DisplayName ?? "That item")); return false; }
            if (!alsoInUse && session.IsInUse(itemId)) return false;
            count = (int)Math.Min(Math.Min(count, RoomFor(boss, itemId)), session.Inventory.Count(itemId));
            if (count <= 0) return false;
            if (DecidesHere)
            {
                int taken = Accept(localId, new RaidGiftMessage { boss = boss.Id, item = itemId, count = count });
                return taken > 0 && session.Inventory.TryRemove(itemId, taken);
            }
            if (ClosedReason.Length > 0) { Told?.Invoke(ClosedReason); return false; }
            // One at a time, and only once the host has said which camp this is.
            if (IsGiving || string.IsNullOrEmpty(Board.camp) || !session.Inventory.TryRemove(itemId, count)) return false;
            var held = new RaidHeldGift
            {
                gift = random.Next(1, int.MaxValue), camp = Board.camp, host = NameOf(hostId), boss = boss.Id, item = itemId, count = count
            };
            heldGifts.Add(held);
            if (!SaveFirst()) // on the disk before the host hears of it, or not at all
            {
                heldGifts.Remove(held);
                session.Trade.GiveBack(itemId, count);
                Told?.Invoke("Your game could not be saved, so nothing was given. Check that your disk is not full.");
                Changed?.Invoke();
                return false;
            }
            TickHeldGifts(0);
            Changed?.Invoke();
            return true;
        }

        // Asks the camp a gift was for, again and again while it is there. Any other time the gift waits.
        private void TickHeldGifts(float deltaSeconds)
        {
            for (int i = heldGifts.Count - 1; i >= 0; i--)
            {
                var held = heldGifts[i];
                if (!DecidesHere && held.camp == Board.camp)
                {
                    if ((held.sinceAsked += deltaSeconds) < AskAgainSeconds || ClosedReason.Length > 0) continue;
                    held.sinceAsked = 0;
                    Send?.Invoke(hostId, "give", new RaidGiftMessage
                    {
                        gift = held.gift, camp = held.camp, giver = session.ProfileId, boss = held.boss, item = held.item, count = held.count
                    });
                    continue;
                }
                if (held.wait.Tick(deltaSeconds, LocalNow)) Changed?.Invoke();
                if (!held.wait.IsOver) continue;
                heldGifts.RemoveAt(i);
                session.Trade.GiveBack(held.item, held.count);
                Told?.Invoke($"{held.host} never took the {ItemName(held.item)} you gave, so it is back in your bank.");
                Settled?.Invoke();
                Changed?.Invoke();
            }
        }

        private string ItemName(string id) =>
            (database.FindItem(id) ?? (ReplacedItems.TryGet(id, out var now) ? database.FindItem(now.id) : null))?.DisplayName ?? id;

        /// <summary>The supplies on their way to camps that are not here now, for the player to read; empty when there are none.</summary>
        public string HeldText => string.Join("\n", heldGifts.Where(g => DecidesHere || g.camp != Board.camp).Select(g =>
            $"Held for {g.host}'s camp: {g.count:N0} {ItemName(g.item)}. The camp was gone before it answered. Meet {g.host} there again to settle it. " +
            $"Otherwise it comes back after {g.wait.DaysLeft} more day{(g.wait.DaysLeft == 1 ? "" : "s")} of play."));

        /// <summary>What is held for camps that have not answered.</summary>
        public IReadOnlyList<RaidHeldGift> HeldGifts => heldGifts;

        /// <summary>As a guest: the host took this many. The rest goes back to the bank.</summary>
        public void HearGave(RaidGiftMessage answer)
        {
            if (DecidesHere || answer == null) return;
            var gift = heldGifts.Find(g => g.gift == answer.gift && g.camp == answer.camp);
            if (gift == null) return;
            heldGifts.Remove(gift);
            int taken = Math.Clamp(answer.count, 0, gift.count);
            session.Trade.GiveBack(gift.item, gift.count - taken);
            Told?.Invoke(taken == 0 ? $"The camp has enough {ItemName(gift.item)}." : $"You gave {taken:N0} {ItemName(gift.item)} to the camp.");
            Settled?.Invoke();
            Changed?.Invoke();
        }

        // The fight, as this player ---------------------------------------------------------------

        private void TickFight(float deltaSeconds)
        {
            var fight = Board.fight;
            var boss = fight.id != 0 ? FindBoss(fight.boss) : null; // looked up only when there is a fight: this runs every frame
            var line = boss != null ? fight.Find(LocalKey) : null;
            if (Fighter == null && line != null && !line.gone && fight.State == RaidState.Running && InCamp && asked.Contains(boss.Id)
                && fight.id != settledFight && fight.id != leftFight)
            {
                Fighter = new RaidFighter(session, database, boss, fight.id, Style, random, boss.IsGiant && rest > 0 ? wounds : ((int, float)?)null)
                {
                    Group = GroupOf(fight)
                };
                restedWaves = 0;
                if (boss.IsDungeon) IsReadyForDungeon = false;
                else if (!boss.IsGiant) Joined?.Invoke(boss);
                else if (FoughtGiant(Board.giant.id) == null)
                {
                    foughtGiants.Add(new RaidFoughtGiant { giant = Board.giant.id });
                    if (foughtGiants.Count > 60) foughtGiants.RemoveAt(0);
                    Joined?.Invoke(boss);
                }
                Result = null;
                IsReady = false;
                FightStarted?.Invoke();
                Changed?.Invoke();
            }
            if (Fighter == null)
            {
                rest = Math.Max(0, rest - deltaSeconds);
                wounds.pause = Math.Max(0, wounds.pause - deltaSeconds);
                CollectGiant();
                return;
            }
            if (line == null || fight.id != Fighter.FightId) { CutShort("The fight is over. You lost nothing."); return; }
            if (fight.State != RaidState.Running) { Settle(fight, line); return; }
            if (line.gone && !Fighter.IsDown)
            {
                // The host didn't hear from this game for too long.
                if (!boss.IsGiant) Fighter.GiveUp();
                else { StopAtGiant(); Changed?.Invoke(); return; }
            }

            double elapsed = FightElapsed;
            if (boss.IsDungeon) deltaSeconds = RestBetweenWaves(boss, fight.phase, deltaSeconds);
            if (elapsed >= 0 && deltaSeconds > 0)
            {
                double before = Fighter.Damage;
                Fighter.Tick(deltaSeconds, new RaidMoment(boss.Foe(fight.phase, BestLevel), RaidCatalog.DamageTaken(fight.Temper),
                    RaidCatalog.BlowStrength(boss, fight.Temper, elapsed, fight.fighters.Count), boss.EnemyNumber(fight.phase, fight.health, fight.maximum), boss.FoeHealthLeft(fight.phase, fight.health, fight.maximum)));
                if (boss.IsGiant && fight.counting && Fighter.Damage > before) GiantHit(Fighter.Damage - before);
            }
            if (battle == null) return;
            battle.Hear(localId, Report());
            if (battle.State != RaidState.Running) EndFight();
        }

        /// <summary>
        /// The board says that the player's fight is over: they get what it came to now, not with the next frame. The camp may
        /// be closed by then, and that would end the fight with nothing.
        /// </summary>
        private void SettleIfOver()
        {
            var fight = Board.fight;
            if (Fighter != null && fight.id == Fighter.FightId && fight.State != RaidState.Running && fight.Find(LocalKey) is { } line) Settle(fight, line);
        }

        /// <summary>Seconds since the first blow of the fight on the board; below zero while everyone gets in place.</summary>
        public double FightElapsed => battle?.Elapsed ?? Board.fight.elapsed + sinceBoard;

        /// <summary>What the host should know about this player's part; null when they are not in a fight.</summary>
        public RaidReport Report() => Fighter == null ? null : new RaidReport
        {
            fight = Fighter.FightId, stint = Fighter.Stint, style = Fighter.Style, damage = Fighter.Damage,
            health = Fighter.Health, maximum = Fighter.MaximumHealth, pause = Fighter.PauseLeft
        };

        /// <summary>The player stops fighting. In a raid that is the same as falling; at the giant they can come back.</summary>
        public void LeaveFight()
        {
            if (Fighter == null) return;
            var report = Report();
            report.left = true;
            Fighter.HasLeft = !Fighter.IsDown;
            Tell("hit", report, HearReport);
            if (Fighter == null) return; // the last one standing: that was the end of it
            if (Fighter.Boss.IsGiant)
            {
                leftFight = Fighter.FightId;
                StopAtGiant();
            }
            else Fighter.GiveUp();
            if (DecidesHere) RefreshBoard();
            Changed?.Invoke();
        }

        /// <summary>Stepping out heals nothing at once: a fallen player keeps waiting, a wounded one needs as long to rest.</summary>
        private void StopAtGiant()
        {
            wounds = (Fighter.Health, Fighter.PauseLeft);
            rest = Fighter.IsDown ? Fighter.PauseLeft : RaidCatalog.GiantPauseSeconds;
            Fighter = null;
        }

        private void Settle(RaidFightLine fight, RaidFighterLine line)
        {
            var me = Fighter;
            if (me.Boss.IsGiant) StopAtGiant();
            Fighter = null;
            settledFight = fight.id;
            if (me.Boss.IsDungeon) { SettleDungeon(me, fight, line); return; }
            bool won = fight.State == RaidState.Won;
            if (me.Boss.IsGiant)
            {
                // Its reward comes from the host's book (CollectGiant). A giant that still stands pays nothing yet.
                if (!won && fight.reason.Length > 0) Told?.Invoke(fight.reason);
                Changed?.Invoke();
                return;
            }
            // The host's count decides, but never more than this game saw itself.
            double damage = Math.Min(line.damage, me.Damage);
            var result = new RaidResult
            {
                Boss = me.Boss, Won = won, Reason = fight.reason, Left = me.HasLeft, Damage = damage, PotionsUsed = me.PotionsUsed,
                Group = fight.fighters.ToList()
            };
            double share = RaidRewards.Share(won, damage, me.Boss.HealthPerPlayer);
            RaidRewards.Roll(result, share, BestLevel, me.DamageWith, database, random, me.PartStanding);
            Pay(result, won && share >= 1);
        }

        private void Pay(RaidResult result, bool trophy)
        {
            if (result.Gold > 0) awardGold?.Invoke(result.Gold);
            foreach (var (skillId, xp) in result.Xp) session.Skills.AddXp(skillId, xp);
            foreach (var (item, count) in result.Loot)
                if (!session.Inventory.Add(item.Id, count)) session.Combat.RestoreLoot(item, count); // waits for a free slot
            // Gear is the cherry on top: only for a win the player really fought in.
            if (trophy || (result.Won && result.Boss.IsGiant))
                if (!result.Boss.IsDungeon && session.FindGear(result.Boss.IsGiant ? GearFinds.GiantWin : GearFinds.RaidBossWin, GearFinds.AnyWork, fight: true) is { } gear)
                    result.Loot.Add((gear, 1));
            result.NewTrophy = trophy && trophies.Add(result.Boss.Id);
            Result = result;
            if (result.Won && !result.Boss.IsDungeon && (result.Damage > 0 || result.Boss.IsGiant)) Won?.Invoke(result.Boss);
            FightEnded?.Invoke(result);
            Settled?.Invoke();
            Changed?.Invoke();
        }

        private void CutShort(string reason)
        {
            var boss = Fighter.Boss;
            if (boss.IsGiant) StopAtGiant();
            Fighter = null;
            Result = new RaidResult { Boss = boss, CutShort = true, Reason = reason };
            FightEnded?.Invoke(Result);
            Changed?.Invoke();
        }

        public void CloseResult()
        {
            Result = null;
            Changed?.Invoke();
        }

        // The weekend giant, as a fighter ---------------------------------------------------------

        /// <summary>Why the player can't join the giant's fight now; empty when they can.</summary>
        public string WhyNotGiant()
        {
            if (!InCamp) return "The giant can only be fought with 2 or more players in the camp.";
            if (ClosedReason.Length > 0) return ClosedReason;
            if (!IsOpen) return "The giant walks the valley on Saturday and Sunday.";
            if (Board.giant.down) return "The giant has fallen. A new one comes next weekend.";
            if (IsFightOn && Board.fight.boss != RaidCatalog.Giant.Id) return FightOnReason;
            if (!Board.giant.supplied) return "The camp has to bring the supplies first.";
            return WhyNotReady(RaidCatalog.Giant);
        }

        public bool JoinGiant()
        {
            if (WhyNotGiant().Length > 0) return false;
            SetReady(false);
            leftFight = 0;
            asked.Add(RaidCatalog.Giant.Id);
            Tell("giant", Card(RaidCatalog.Giant.Id, true), HearGiant);
            TickFight(0);
            return true;
        }

        private RaidFoughtGiant FoughtGiant(int id) => foughtGiants.Find(g => g.giant == id);

        private void GiantHit(double damage)
        {
            if (FoughtGiant(Board.giant.id) is { } fought) fought.damage += damage;
            if (xpLevel != BestLevel)
            {
                xpLevel = BestLevel;
                xpPerDamage = RaidRewards.GiantXpPerDamage(database, xpLevel);
            }
            giantXp += damage * xpPerDamage;
            if (giantXp < 100) return;
            long whole = (long)giantXp;
            giantXp -= whole;
            var (weapon, guard) = GuardRules.Shared(session.Combat.StanceOf(Fighter.Style), whole);
            session.Skills.AddXp(Fighter.Style, (long)weapon);
            session.Skills.AddXp("defence", (long)guard);
        }

        /// <summary>The reward for a giant that fell, also if the player had gone by then: the host keeps it for them.</summary>
        private void CollectGiant()
        {
            if (!InCamp || Result != null || Board.owed.Count == 0) return;
            // Lines for giants fought with another of the player's profiles wait for that one, and hold up nothing else.
            var mine = Board.owed.Find(o => o.player == LocalKey && MayCollect(o));
            if (mine == null) return;
            var fought = FoughtGiant(mine.giant);
            int level = OwedLevel(mine);
            if (!fought.paid)
            {
                fought.paid = true;
                var result = new RaidResult { Boss = RaidCatalog.Giant, Reason = $"{RaidCatalog.Giant.Name} has fallen. This is your reward." };
                RaidRewards.RollGiant(result, level, database, random);
                Pay(result, true);
            }
            if (!DecidesHere) Board.owed.Remove(mine); // until the host's next word
            Tell("paid", new RaidPaidMessage { giant = mine.giant }, HearPaid);
        }

        private int OwedLevel(RaidOwedLine line) => Math.Clamp(line.level, 1, BestLevel);

        // A little less damage than the host asks for is enough: the last hits may be missing after a crash.
        private bool MayCollect(RaidOwedLine line) => FoughtGiant(line.giant) is { } fought &&
            (fought.paid || fought.damage >= RaidCatalog.GiantPool(OwedLevel(line)) * RaidCatalog.FairPart * .8);

        // Trophies and gear -----------------------------------------------------------------------

        /// <summary>Each trophy gives a little more XP in gathering and crafting. Never in farming or combat.</summary>
        public int XpBonusFor(string skillId) => CampTraining.IsShared(skillId) ? trophies.Count * RaidCatalog.TrophyXpPercent : 0;

        public int TrophyCount => trophies.Count;
        public bool HasTrophy(string bossId) => trophies.Contains(bossId);

        public bool CanMake(string gearId) => WhyNotMake(gearId) == null;

        /// <summary>Why this piece cannot be made from shards now, in words; null when it can. It needs no camp and no open raid.</summary>
        public string WhyNotMake(string gearId)
        {
            if (RaidCatalog.ForGear(gearId) is not { } boss || database.FindItem(gearId) == null) return "This is not raid gear.";
            long have = session.Inventory.Count(boss.ShardId);
            if (have < RaidCatalog.ShardsForGear) return $"This takes {RaidCatalog.ShardsForGear} shards. You have {have:N0}.";
            return session.Inventory.IsLocked(boss.ShardId) ? "These shards are locked. Unlock them in the bank first." : null;
        }

        /// <summary>Makes a piece of raid gear from the boss's shards, so bad luck with drops ends some day.</summary>
        public bool Make(string gearId)
        {
            if (!CanMake(gearId)) return false;
            string shard = RaidCatalog.ForGear(gearId).ShardId;
            // First the shards: the last ones free their own slot.
            if (!session.Inventory.TryRemove(shard, RaidCatalog.ShardsForGear)) return false;
            if (!session.Inventory.Add(gearId, 1))
            {
                session.Inventory.PutBack(shard, RaidCatalog.ShardsForGear);
                Told?.Invoke("Your bank is full. Free a slot first.");
                return false;
            }
            Changed?.Invoke();
            return true;
        }

        /// <summary>As a guest: the host's word on everything.</summary>
        public void HearBoard(RaidBoard board)
        {
            if (DecidesHere || board?.fight?.fighters == null || board.giant?.parts == null || board.ready == null ||
                board.stock == null || board.gifts == null || board.owed == null || RaidCatalog.Find(board.boss) == null) return;
            if (double.IsNaN(board.untilChange) || board.untilChange < 0) board.untilChange = 0;
            if (board.boss != Board.boss || !board.open) IsReady = false; // another boss: say it again if you still want to
            var dungeonBefore = Board.dungeon;
            if (board.dungeon?.ready == null || board.dungeon.cannot == null) board.dungeon = new RaidDungeonLine();
            board.roles ??= new List<RaidRoleLine>();
            Board = board;
            sinceBoard = 0;
            SettleIfOver();
            HearDungeonLine(dungeonBefore);
            if (RoleOf(LocalKey) != Role) TellRole(); // the host doesn't know, or not yet
            // The host doesn't know: tell it again.
            bool heard = !IsReady || board.ready.Contains(LocalKey);
            unheardReady = heard ? 0 : unheardReady + 1;
            if (unheardReady >= 3) { unheardReady = 0; TellReady(); }
            Changed?.Invoke();
        }

        // Save ------------------------------------------------------------------------------------

        public void Save(SaveData data)
        {
            data.raidTrophies.AddRange(trophies);
            data.raidNoticedWeekend = noticedWeekend;
            data.raidRole = Role;
            data.raidFoughtGiants.AddRange(foughtGiants);
            data.raidHeldGifts.AddRange(heldGifts);
            SaveHost(data);
        }

        public void Restore(SaveData data)
        {
            foreach (string id in data.raidTrophies ?? new()) if (RaidCatalog.Find(id) != null) trophies.Add(id);
            Role = GroupRoles.Known(data.raidRole);
            // A weekend saved far ahead came from a wrong clock: take it as corrected.
            int thisWeekend = RaidCalendar.WeekendOf(LocalNow);
            noticedWeekend = data.raidNoticedWeekend > thisWeekend + 7 ? thisWeekend : data.raidNoticedWeekend;
            foughtGiants.AddRange((data.raidFoughtGiants ?? new()).Where(g => g != null));
            foreach (var held in data.raidHeldGifts ?? new())
                if (held != null && held.count > 0 && !string.IsNullOrEmpty(held.camp) && !string.IsNullOrEmpty(held.item))
                {
                    // An item that was renamed or retired meanwhile keeps its old name here: the host may have answered for that
                    // one. What comes back goes through the trade vault, which knows what it is now.
                    held.wait ??= new HeldWait();
                    held.sinceAsked = float.MaxValue;
                    heldGifts.Add(held);
                }
            RestoreHost(data);
            RefreshBoard();
        }
    }
}
