using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Save;

namespace Pachari.Game
{
    /// <summary>
    /// The camp this player hosts: the supplies put aside, who is ready, the weekend giant and the one fight that can go
    /// on at a time. Saved with the host's profile. A player on their own keeps the same book, so they can stock up early.
    /// </summary>
    public sealed partial class Raids
    {
        private const int MostGiftLines = 24;
        // A giver has one gift on its way to a camp at a time, but an older one can come once more after a broken line.
        private const int MostAnswers = 200;
        private const int OwedForGiants = 8;
        private const float FightBoardSeconds = .25f, QuietBoardSeconds = 1f, AloneBoardSeconds = 60f;

        private readonly Dictionary<(string boss, string item), int> stock = new();
        private readonly List<RaidGiftLine> gifts = new();
        private readonly Dictionary<ulong, RaidReadyMessage> ready = new();
        private readonly List<RaidAnsweredGift> answered = new();
        private readonly List<RaidGiantPart> giantParts = new();
        private readonly List<RaidOwedLine> owed = new();
        private int giantWeekend, giantId;
        private bool giantSupplied, giantDown, openForTesting;
        private string chosenBoss = RaidCatalog.Bosses[0].Id;
        private RaidSuppliesInUse inUse = new();
        private RaidBattle battle;
        private RaidFightLine lastFight = new();
        private float boardAge;

        /// <summary>Development builds: raids are open on any day in the camp this player hosts.</summary>
        public bool OpenForTesting
        {
            get => openForTesting;
            set { openForTesting = value; if (DecidesHere) RefreshBoard(); Changed?.Invoke(); }
        }

        private bool IsOpenHere => openForTesting || RaidCalendar.IsOpen(LocalNow);

        /// <summary>Players came or went. <paramref name="own"/>: this is the player's own camp, or none at all.</summary>
        private void UpdateHostedCamp(bool own)
        {
            foreach (ulong id in ready.Keys.Where(id => !IsHost || !members.ContainsKey(id)).ToList()) ready.Remove(id);
            foreach (ulong id in roles.Keys.Where(id => !IsHost || !members.ContainsKey(id)).ToList()) roles.Remove(id);
            ForgetAbsentDungeoneers();
            ForgetAbsentLevels();
            if (battle == null) return;
            // The host closed the camp or went to someone else's, or everyone else has left it: a raid is cut short, nobody is paid and the supplies
            // come back. (The giant's camp is supplied for the whole weekend and a dungeon takes nothing, so there is nothing to give back.)
            bool alone = !InCamp && !battle.Boss.IsDungeon;
            if (!own || ((members.Count == 0 || alone) && !battle.Boss.IsGiant && battle.State == RaidState.Running))
            {
                battle = null;
                ReturnSupplies();
                return;
            }
            foreach (var fighter in battle.Fighters) if (!members.ContainsKey(fighter.Id)) battle.Leave(fighter.Id);
            if (!InCamp) battle.End(RaidState.Lost, "Everyone else has left the camp.");
        }

        private void TickHost(float deltaSeconds)
        {
            if (deltaSeconds >= HostNapSeconds && battle is { State: RaidState.Running, Boss: { IsGiant: false } })
            {
                // This game stood still for so long that the others have left the fight: it is cut short for everyone, as when the host leaves.
                battle = null;
                ReturnSupplies();
                RefreshBoard();
            }
            int weekend = RaidCalendar.WeekendOf(LocalNow);
            if (battle?.Boss.IsGiant == true && !IsOpenHere) battle.End(RaidState.Lost, "The weekend is over. The giant lies down again.");
            bool newGiant = weekend > giantWeekend && battle?.Boss.IsGiant != true;
            if (newGiant)
            {
                // A new weekend, a new giant. Rewards still owed stay in the book for a while. Counted in giants, not by the
                // date: a clock that was wrong once does not wipe them.
                foreach (var line in owed) line.age++;
                owed.RemoveAll(o => o.age > OwedForGiants);
                giantWeekend = weekend;
                giantId = random.Next(1, int.MaxValue);
                giantParts.Clear();
                giantSupplied = giantDown = false;
                gifts.RemoveAll(g => g.boss == RaidCatalog.Giant.Id && !stock.ContainsKey((g.boss, g.item)));
            }
            if (!IsOpenHere && ready.Count > 0) { ready.Clear(); IsReady = false; }
            if (battle != null)
            {
                battle.Tick(deltaSeconds);
                // Nobody is fighting the giant any more: it keeps its wounds for the next time.
                if (battle.Boss.IsGiant && !battle.Standing.Any()) battle.End(RaidState.Lost, "");
            }
            if (battle != null && battle.State != RaidState.Running) EndFight();
            boardAge += deltaSeconds;
            // Alone nobody else reads the board, and whatever changes it makes a new one: only the clock is left to look at.
            bool refresh = boardAge >= (battle != null ? FightBoardSeconds : InCamp ? QuietBoardSeconds : AloneBoardSeconds)
                || newGiant || Board.open != IsOpenHere;
            if (refresh) RefreshBoard();
            if (refresh && !giantSupplied && IsOpenHere && InCamp && HasSupplies(RaidCatalog.Giant))
            {
                giantSupplied = true;
                foreach (var supply in RaidCatalog.Giant.Supplies) Use(RaidCatalog.Giant, supply);
                RefreshBoard();
                Changed?.Invoke();
            }
        }

        /// <summary>
        /// The fight of this camp is over. All of it happens in the same moment, so that the host can't go in between: the
        /// supplies are used up and written down before anyone hears how it ended (nobody may be paid for a raid whose
        /// supplies come back), then everyone hears it, then the host gets their own part.
        /// </summary>
        private void EndFight()
        {
            if (inUse.fight != 0)
            {
                inUse = new RaidSuppliesInUse();
                Settled?.Invoke();
            }
            RefreshBoard();
            lastFight = Board.fight;
            battle = null;
            FightOver?.Invoke();
            SettleIfOver();
            Changed?.Invoke();
        }

        // Choosing and starting -----------------------------------------------------------------

        public void Choose(string bossId)
        {
            if (!DecidesHere || bossId == chosenBoss || RaidCatalog.Find(bossId) is not { IsGiant: false } boss) return;
            if (InCamp && WhyTooHigh(boss).Length > 0) return; // alone supplies can be put aside for any of them
            chosenBoss = bossId;
            ready.Clear();
            IsReady = false;
            RefreshBoard();
            Changed?.Invoke();
        }

        public void HearReady(ulong from, RaidReadyMessage message)
        {
            if (!IsHost || !members.ContainsKey(from) || message == null) return;
            bool going = message.ready && message.boss == chosenBoss && message.kit != null && IsOpenHere &&
                LevelIn(message.kit, message.style) >= RaidCatalog.Find(chosenBoss).MinimumLevel;
            if (going) ready[from] = message; else ready.Remove(from);
            RefreshBoard();
            Changed?.Invoke();
        }

        /// <summary>A player in the fight put on other gear: what counts of their damage goes by that.</summary>
        public void HearGear(ulong from, RaidReadyMessage message)
        {
            if (!DecidesHere || battle == null || message?.kit == null) return;
            battle.UseKit(from, message.kit.MostDamagePerSecond(database, battle.Boss));
        }

        public bool IsFightOn => Board.fight.id != 0 && Board.fight.State == RaidState.Running;

        /// <summary>Why the raid can't start yet; empty when the host can press Start.</summary>
        public string WhyNotStart()
        {
            if (!InCamp) return NeedsCompany;
            if (ClosedReason.Length > 0) return ClosedReason;
            if (!IsOpen) return OnlyWeekends;
            if (IsFightOn) return FightOnReason;
            if (WhyNotTogether(Chosen) is { Length: > 0 } why) return why;
            if (Board.ready.Count < RaidCatalog.MinimumPlayers) return $"At least {RaidCatalog.MinimumPlayers} players have to be ready.";
            if (!HasSupplies(Chosen)) return $"The supplies are not enough yet for {SuppliesFor(Chosen)} players.";
            return "";
        }

        public bool StartRaid()
        {
            if (!IsHost) return false;
            RefreshBoard();
            if (WhyNotStart().Length > 0) return false;
            var boss = RaidCatalog.Find(chosenBoss);
            inUse = new RaidSuppliesInUse { fight = NextFightId(), gifts = gifts.FindAll(g => g.boss == boss.Id) };
            foreach (var supply in boss.Supplies)
            {
                int had = stock.TryGetValue((boss.Id, supply.ItemId), out int n) ? n : 0;
                Use(boss, supply);
                int left = stock.TryGetValue((boss.Id, supply.ItemId), out n) ? n : 0;
                if (had > left) inUse.stock.Add(new RaidStockLine { boss = boss.Id, item = supply.ItemId, count = had - left });
            }
            gifts.RemoveAll(g => g.boss == boss.Id);
            battle = new RaidBattle(inUse.fight, boss, ready.Select(r =>
                (r.Key, NameOf(r.Key), r.Value.kit.BestLevel, r.Value.style, r.Value.kit.MostDamagePerSecond(database, boss))), random);
            battle.UseRoles(RoleHere);
            ready.Clear();
            RefreshBoard();
            TickFight(0);
            Changed?.Invoke();
            return true;
        }

        private int NextFightId() => random.Next(1, int.MaxValue);

        /// <summary>The raid was cut short: what it took goes back to the camp's supplies, next to anything given meanwhile.</summary>
        private void ReturnSupplies()
        {
            if (inUse.fight == 0) return;
            foreach (var line in inUse.stock) stock[(line.boss, line.item)] = (stock.TryGetValue((line.boss, line.item), out int had) ? had : 0) + line.count;
            foreach (var line in inUse.gifts)
            {
                var same = gifts.Find(g => g.boss == line.boss && g.item == line.item && g.name == line.name);
                if (same != null) same.count += line.count; else gifts.Add(line);
            }
            inUse = new RaidSuppliesInUse();
            Settled?.Invoke();
        }

        private void Use(RaidBoss boss, RaidSupply supply)
        {
            var key = (boss.Id, supply.ItemId);
            int left = (stock.TryGetValue(key, out int had) ? had : 0) - Needed(boss, supply);
            if (left > 0) stock[key] = left; else stock.Remove(key);
        }

        public void HearReport(ulong from, RaidReport report)
        {
            if (!DecidesHere || battle == null || !members.ContainsKey(from)) return;
            battle.Hear(from, report);
            if (battle.State != RaidState.Running) EndFight();
        }

        // Supplies ------------------------------------------------------------------------------

        /// <summary>For how many players the supplies have to be: for everyone who is ready, at least two. The giant takes some for everyone in the camp.</summary>
        public int SuppliesFor(RaidBoss boss) =>
            Math.Clamp(boss.IsGiant ? PlayersInCamp : Board.ready.Count, RaidCatalog.MinimumPlayers, RaidCatalog.MaximumPlayers);

        public int Needed(RaidBoss boss, RaidSupply supply) => supply.PerPlayer * SuppliesFor(boss);

        public int Stocked(RaidBoss boss, string itemId) => Board.stock.Find(l => l.boss == boss.Id && l.item == itemId)?.count ?? 0;

        public bool HasSupplies(RaidBoss boss) =>
            (boss.IsGiant && Board.giant.supplied) || boss.Supplies.All(s => Stocked(boss, s.ItemId) >= Needed(boss, s));

        /// <summary>How many more of this the camp can take: enough for a full camp, whoever is there now.</summary>
        public int RoomFor(RaidBoss boss, string itemId)
        {
            if (boss.IsGiant && (Board.giant.supplied || Board.giant.down)) return 0;
            int perPlayer = boss.Supplies.FirstOrDefault(s => s.ItemId == itemId).PerPlayer;
            return Math.Max(0, perPlayer * RaidCatalog.MaximumPlayers - Stocked(boss, itemId));
        }

        /// <summary>Puts a gift with the supplies and says how many were taken.</summary>
        private int Accept(ulong from, RaidGiftMessage gift)
        {
            var boss = RaidCatalog.Find(gift.boss);
            if (boss == null || gift.count <= 0) return 0;
            int taken = Math.Min(gift.count, RoomFor(boss, gift.item));
            if (taken <= 0) return 0;
            var key = (boss.Id, gift.item);
            stock[key] = (stock.TryGetValue(key, out int had) ? had : 0) + taken;
            string name = NameOf(from);
            var line = gifts.Find(g => g.boss == boss.Id && g.item == gift.item && g.name == name);
            if (line == null) gifts.Insert(0, line = new RaidGiftLine { boss = boss.Id, item = gift.item, name = name });
            line.count += taken;
            if (gifts.Count > MostGiftLines) gifts.RemoveAt(gifts.Count - 1);
            RefreshBoard();
            Changed?.Invoke();
            return taken;
        }

        /// <summary>
        /// A guest sends supplies that have left their bank. The same gift asked again, also after a restart of either game,
        /// gets the same answer and counts once. A gift for another profile's camp gets no answer: this one cannot know.
        /// </summary>
        public void HearGift(ulong from, RaidGiftMessage gift)
        {
            if (!IsHost || !members.ContainsKey(from) || gift == null || gift.camp != session.ProfileId ||
                string.IsNullOrEmpty(gift.giver) || gift.giver.Length > 40 || ClosedReason.Length > 0) return;
            var answer = answered.Find(a => a.giver == gift.giver && a.gift == gift.gift);
            if (answer == null)
            {
                int taken = Accept(from, gift);
                answered.Add(answer = new RaidAnsweredGift { giver = gift.giver, gift = gift.gift, count = taken });
                if (answered.Count > MostAnswers) answered.RemoveAt(0);
            }
            // Written down here before the giver hears it. If that fails they get no answer, keep waiting and ask again.
            if (!answer.saved && !(answer.saved = SaveFirst())) return;
            Send?.Invoke(from, "gave", new RaidGiftMessage { gift = answer.gift, camp = gift.camp, giver = gift.giver, boss = gift.boss, item = gift.item, count = answer.count });
        }

        // The weekend giant -----------------------------------------------------------------------

        // The giant's health is everyone's part together, less everything done. Someone new adds health, never undoes work.
        private double GiantMaximum => giantParts.Sum(p => p.pool);
        private double GiantHealth => Math.Max(0, GiantMaximum - giantParts.Sum(p => p.damage));

        public void HearGiant(ulong from, RaidReadyMessage message)
        {
            if (!IsHost || !members.ContainsKey(from) || message?.kit == null || !IsOpenHere || giantDown || !giantSupplied || ClosedReason.Length > 0) return;
            int level = message.kit.BestLevel;
            if (level < RaidCatalog.GiantMinimumLevel || (battle != null && !battle.Boss.IsGiant)) return;
            string player = from.ToString();
            var part = giantParts.Find(p => p.player == player);
            if (part == null) giantParts.Add(part = new RaidGiantPart { player = player, level = level, pool = RaidCatalog.GiantPool(level) });
            part.name = NameOf(from);
            battle ??= new RaidBattle(NextFightId(), RaidCatalog.Giant, GiantHealth, GiantMaximum, OnGiantHit);
            battle.SetGiantHealth(GiantHealth, GiantMaximum);
            battle.Join(from, part.name, level, message.style, message.kit.MostDamagePerSecond(database, RaidCatalog.Giant));
            ready.Remove(from);
            RefreshBoard();
            Changed?.Invoke();
        }

        private void OnGiantHit(RaidBattle.Fighter fighter, double damage)
        {
            string player = fighter.Id.ToString();
            var part = giantParts.Find(p => p.player == player);
            if (part == null || giantDown) return;
            part.damage += damage;
            battle.SetGiantHealth(GiantHealth, GiantMaximum);
            if (battle.Health > 0) return;
            giantDown = true;
            foreach (var helper in giantParts)
                if (helper.damage >= helper.pool * RaidCatalog.FairPart)
                    owed.Add(new RaidOwedLine { player = helper.player, giant = giantId, level = helper.level });
            Settled?.Invoke();
        }

        public void HearPaid(ulong from, RaidPaidMessage message)
        {
            if (!DecidesHere || message == null) return;
            string player = from.ToString();
            if (owed.RemoveAll(o => o.player == player && o.giant == message.giant) > 0) RefreshBoard();
        }

        // The board -------------------------------------------------------------------------------

        private void RefreshBoard()
        {
            boardAge = 0;
            sinceBoard = 0;
            Board = new RaidBoard
            {
                camp = session.ProfileId, open = IsOpenHere, untilChange = RaidCalendar.UntilChange(LocalNow).TotalSeconds, boss = chosenBoss,
                ready = ready.Keys.Select(id => id.ToString()).ToList(), gifts = gifts.ToList(), owed = owed.ToList(),
                stock = StockLines().ToList(), dungeon = DungeonLine(), roles = RoleLines(), levels = levels.Values.ToList(),
                giant = new RaidGiantLine
                {
                    id = giantId, health = GiantHealth, maximum = GiantMaximum, supplied = giantSupplied, down = giantDown, parts = giantParts.ToList()
                },
                fight = battle == null ? lastFight : new RaidFightLine
                {
                    id = battle.Id, boss = battle.Boss.Id, phase = battle.Phase, temper = (int)battle.Temper, state = (int)battle.State,
                    reason = battle.Reason, health = battle.Health, maximum = battle.MaximumHealth, elapsed = battle.Elapsed,
                    recovering = battle.IsRecovering, counting = battle.HitsCount,
                    fighters = battle.Fighters.Select(f => new RaidFighterLine
                    {
                        player = f.Id.ToString(), name = f.Name, style = f.Style, role = f.Role, health = f.Health, maximum = f.MaximumHealth,
                        damage = f.Damage, pause = f.Pause, gone = f.IsOut
                    }).ToList()
                }
            };
        }

        private IEnumerable<RaidStockLine> StockLines() =>
            stock.Select(s => new RaidStockLine { boss = s.Key.boss, item = s.Key.item, count = s.Value });

        private void SaveHost(SaveData data)
        {
            data.raidBoss = chosenBoss;
            data.raidStock.AddRange(StockLines());
            data.raidGifts.AddRange(gifts);
            data.raidGiantWeekend = giantWeekend;
            data.raidGiantId = giantId;
            data.raidGiantSupplied = giantSupplied;
            data.raidGiantDown = giantDown;
            data.raidGiantParts.AddRange(giantParts);
            data.raidOwed.AddRange(owed);
            data.raidAnsweredGifts.AddRange(answered);
            data.raidInUse = inUse;
        }

        // Supplies from a save, as the bosses ask for them now.
        private static IEnumerable<RaidStockLine> Stock(List<RaidStockLine> lines)
        {
            foreach (var line in lines ?? new())
            {
                if (line == null) continue;
                (string item, int count) = (line.item, line.count);
                if (RaidCatalog.BringUpToDate(line.boss, ref item, ref count)) yield return new RaidStockLine { boss = line.boss, item = item, count = count };
            }
        }

        private static IEnumerable<RaidGiftLine> Gifts(List<RaidGiftLine> lines)
        {
            foreach (var line in lines ?? new())
            {
                if (line == null) continue;
                (string item, int count) = (line.item, line.count);
                if (RaidCatalog.BringUpToDate(line.boss, ref item, ref count)) yield return new RaidGiftLine { boss = line.boss, name = line.name, item = item, count = count };
            }
        }

        private void RestoreHost(SaveData data)
        {
            if (RaidCatalog.Find(data.raidBoss) is { IsGiant: false }) chosenBoss = data.raidBoss;
            foreach (var line in Stock(data.raidStock)) stock[(line.boss, line.item)] = (stock.TryGetValue((line.boss, line.item), out int had) ? had : 0) + line.count;
            gifts.AddRange(Gifts(data.raidGifts));
            // The game closed or died in the middle of a raid.
            if (data.raidInUse is { fight: not 0 } cut)
            {
                inUse = new RaidSuppliesInUse { fight = cut.fight };
                inUse.stock.AddRange(Stock(cut.stock));
                inUse.gifts.AddRange(Gifts(cut.gifts));
                ReturnSupplies();
            }
            giantWeekend = data.raidGiantWeekend > RaidCalendar.WeekendOf(LocalNow) + 7 ? RaidCalendar.WeekendOf(LocalNow) : data.raidGiantWeekend;
            giantId = data.raidGiantId;
            giantSupplied = data.raidGiantSupplied;
            giantDown = data.raidGiantDown;
            giantParts.AddRange((data.raidGiantParts ?? new()).Where(p => p != null && p.pool > 0 && p.damage >= 0));
            owed.AddRange((data.raidOwed ?? new()).Where(o => o != null));
            answered.AddRange((data.raidAnsweredGifts ?? new()).Where(a => a != null && !string.IsNullOrEmpty(a.giver)));
        }
    }
}
